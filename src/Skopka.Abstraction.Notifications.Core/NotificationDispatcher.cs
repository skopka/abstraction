namespace Skopka.Abstraction.Notifications;

/// <summary>Bounded delivery attempts and timeout per provider call.</summary>
public sealed record DispatchOptions(int MaxAttempts = 5, int TimeoutSeconds = 30, int InitialDelaySeconds = 10);

/// <summary>Claims due jobs and dispatches them with at-least-once semantics. Use one scope per worker.</summary>
public sealed class NotificationDispatcher
{
    private readonly INotificationStore store;
    private readonly Dictionary<string, INotificationChannel> channels;
    private readonly TimeProvider time;
    private readonly DispatchOptions policy;

    /// <summary>Channel names must be unique, ignoring case.</summary>
    public NotificationDispatcher(INotificationStore store, IEnumerable<INotificationChannel> channels,
        TimeProvider? clock = null, DispatchOptions? options = null)
    {
        this.store = store;
        this.channels = channels.ToDictionary(channel => channel.Name, StringComparer.OrdinalIgnoreCase);
        time = clock ?? TimeProvider.System;
        policy = options ?? new();
        if (policy.MaxAttempts is < 1 or > 32 || policy.TimeoutSeconds is < 1 or > 3600 ||
            policy.InitialDelaySeconds is < 1 or > 86400)
            throw new ArgumentOutOfRangeException(nameof(options));
    }

    /// <summary>Process up to limit leases. The returned count includes deferrals and suppressions.</summary>
    public async Task<int> DispatchAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(limit));
        int count = 0;
        while (count < limit)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = time.GetUtcNow();
            var lease = await store.ClaimAsync(now, now.AddSeconds(policy.TimeoutSeconds + 60), cancellationToken);
            if (lease == null)
                break;
            await ProcessAsync(lease, cancellationToken);
            count++;
        }
        return count;
    }

    private async Task ProcessAsync(DeliveryLease lease, CancellationToken ct)
    {
        var request = lease.Request;
        var item = request.Notification;
        var rules = await store.GetPreferencesAsync(item.UserId, ct);
        DeliveryResult result;
        DateTimeOffset? next = null;
        if (rules.DisabledChannels?.Contains(lease.Channel, StringComparer.OrdinalIgnoreCase) == true ||
            rules.MutedCategories?.Contains(item.Category, StringComparer.OrdinalIgnoreCase) == true)
            result = new(DeliveryOutcome.Suppressed, "opt-out");
        else if (!channels.TryGetValue(lease.Channel, out var channel))
            result = DeliveryResult.Failed("missing-channel");
        else if (item.Priority != NotificationPriority.Urgent && ResumeAt(rules, time.GetUtcNow()) is { } resume)
        {
            await store.CompleteAsync(lease, null, resume, ct);
            return;
        }
        else
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(policy.TimeoutSeconds), time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, ct);
            try
            {
                result = await channel.SendAsync(request, linked.Token).WaitAsync(linked.Token);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception) { result = DeliveryResult.Retry(timeout.IsCancellationRequested ? "timeout" : "transport-error"); }
            if (result.Outcome == DeliveryOutcome.Retry)
            {
                if (request.Attempt >= policy.MaxAttempts)
                    result = DeliveryResult.Failed("attempts-exhausted");
                else
                {
                    var delay = TimeSpan.FromSeconds(Math.Min(86400, policy.InitialDelaySeconds * Math.Pow(2, request.Attempt - 1)));
                    if (result.RetryAfter is { } minimum && minimum > delay)
                        delay = minimum;
                    var now = time.GetUtcNow();
                    next = delay > DateTimeOffset.MaxValue - now ? DateTimeOffset.MaxValue : now + delay;
                }
            }
        }
        await store.CompleteAsync(lease, result, next, ct);
    }

    private static DateTimeOffset? ResumeAt(NotificationPreferences p, DateTimeOffset now)
    {
        if (p.QuietStart is not { } start || p.QuietEnd is not { } end)
            return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(p.TimeZoneId);
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var current = TimeOnly.FromDateTime(local);
        if (!current.IsBetween(start, end))
            return null;
        var target = local.Date.AddDays(current >= end ? 1 : 0).Add(end.ToTimeSpan());
        // Spring-forward may skip the end time. During a repeated hour choose the later instant.
        while (zone.IsInvalidTime(target))
            target = target.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(target) ? zone.GetAmbiguousTimeOffsets(target).Min() : zone.GetUtcOffset(target);
        return new DateTimeOffset(target, offset).ToUniversalTime();
    }
}
