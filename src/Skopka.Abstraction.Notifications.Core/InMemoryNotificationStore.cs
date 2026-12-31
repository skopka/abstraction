namespace Skopka.Abstraction.Notifications;

/// <summary>Thread-safe single-process store for development. Register one instance for the process. Contents are lost on restart.</summary>
public sealed class InMemoryNotificationStore : INotificationStore
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, InboxItem> inbox = [];
    private readonly Dictionary<Guid, Job> jobs = [];
    private readonly Dictionary<string, NotificationPreferences> preferences = new(StringComparer.Ordinal);

    private sealed class Job(Guid itemId, DeliveryStatus status)
    {
        internal readonly Guid ItemId = itemId;
        internal DeliveryStatus Status = status;
        internal Guid Lease;
        internal DateTimeOffset Until;
    }

    private Task<T> Locked<T>(CancellationToken ct, Func<T> action)
    {
        lock (gate)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(action());
        }
    }

    /// <inheritdoc/>
    public Task<bool> EnqueueAsync(Notification item, IReadOnlyList<string> channels, DateTimeOffset due, CancellationToken ct)
        => Locked(ct, () =>
        {
            if (!inbox.TryAdd(item.Id, new(item, null)))
                return false;
            foreach (var channel in channels)
            {
                var id = Guid.NewGuid();
                jobs.Add(id, new Job(item.Id, new(id, channel, 0, null, null, due)));
            }
            return true;
        });

    /// <inheritdoc/>
    public Task<InboxItem?> FindAsync(string userId, Guid id, CancellationToken ct)
        => Locked(ct, () => inbox.TryGetValue(id, out var item) && item.Notification.UserId == userId ? item : null);

    /// <inheritdoc/>
    public Task<InboxPage> ListAsync(string userId, int offset, int limit, bool unreadOnly, CancellationToken ct)
        => Locked(ct, () =>
        {
            var all = inbox.Values.Where(x => x.Notification.UserId == userId);
            var view = all.Where(x => !unreadOnly || x.ReadAt == null);
            var page = view.OrderByDescending(x => x.Notification.CreatedAt).ThenBy(x => x.Notification.Id)
                .Skip(offset).Take(limit).ToArray();
            return new InboxPage(page, all.Count(x => x.ReadAt == null), view.Count());
        });

    /// <inheritdoc/>
    public Task<int> ReadAsync(string userId, Guid? id, DateTimeOffset now, CancellationToken ct)
        => Locked(ct, () =>
        {
            var rows = inbox.Values.Where(x => x.Notification.UserId == userId &&
                x.ReadAt == null && (id == null || x.Notification.Id == id)).ToArray();
            foreach (var x in rows)
                inbox[x.Notification.Id] = x with
                {
                    ReadAt = now
                };
            return rows.Length;
        });

    /// <inheritdoc/>
    public Task<bool> DeleteAsync(string userId, Guid id, CancellationToken ct)
        => Locked(ct, () =>
        {
            if (!inbox.TryGetValue(id, out var item) || item.Notification.UserId != userId)
                return false;
            foreach (var key in jobs.Where(x => x.Value.ItemId == id).Select(x => x.Key).ToArray())
                jobs.Remove(key);
            return inbox.Remove(id);
        });

    private static NotificationPreferences Copy(NotificationPreferences p)
        => p with
        {
            DisabledChannels = p.DisabledChannels?.ToArray(),
            MutedCategories = p.MutedCategories?.ToArray()
        };

    /// <inheritdoc/>
    public Task<NotificationPreferences> GetPreferencesAsync(string userId, CancellationToken ct)
        => Locked(ct, () => preferences.TryGetValue(userId, out var value) ? Copy(value) : new());

    /// <inheritdoc/>
    public Task SetPreferencesAsync(string userId, NotificationPreferences value, CancellationToken ct)
        => Locked(ct, () => preferences[userId] = Copy(value));

    /// <inheritdoc/>
    public Task<DeliveryLease?> ClaimAsync(DateTimeOffset now, DateTimeOffset until, CancellationToken ct)
        => Locked(ct, () =>
        {
            var job = jobs.Values.Where(x => x.Status.NextAttempt <= now && x.Until <= now)
                .MinBy(x => x.Status.NextAttempt);
            if (job == null)
                return null;
            job.Lease = Guid.NewGuid();
            job.Until = until;
            var status = job.Status;
            return new DeliveryLease(job.Lease, new(status.Id, inbox[job.ItemId].Notification, status.Attempts + 1), status.Channel);
        });

    /// <inheritdoc/>
    public Task<bool> CompleteAsync(DeliveryLease lease, DeliveryResult? result, DateTimeOffset? next, CancellationToken ct)
        => Locked(ct, () =>
        {
            if (!jobs.TryGetValue(lease.Request.DeliveryId, out var job) || job.Lease != lease.Token || lease.Token == Guid.Empty)
                return false;
            job.Status = job.Status with
            {
                Attempts = job.Status.Attempts + (result is null || result.Outcome == DeliveryOutcome.Suppressed ? 0 : 1),
                NextAttempt = next,
                Outcome = result?.Outcome ?? job.Status.Outcome,
                Reason = result == null ? job.Status.Reason : result.Reason
            };
            job.Lease = Guid.Empty;
            job.Until = default;
            return true;
        });

    /// <inheritdoc/>
    public Task<IReadOnlyList<DeliveryStatus>> DeliveriesAsync(string userId, Guid id, CancellationToken ct)
        => Locked<IReadOnlyList<DeliveryStatus>>(ct, () =>
            inbox.TryGetValue(id, out var item) && item.Notification.UserId == userId
                ? jobs.Values.Where(x => x.ItemId == id).Select(x => x.Status).ToArray() : []);
}
