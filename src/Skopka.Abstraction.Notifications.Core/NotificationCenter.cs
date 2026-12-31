namespace Skopka.Abstraction.Notifications;

/// <summary>Recipient-scoped inbox. The application must authorize the recipient and any workspace before calling this API.</summary>
public sealed class NotificationCenter(INotificationStore store,
    IEnumerable<INotificationObserver>? observers = null, TimeProvider? clock = null,
    Action<Exception>? observerError = null)
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    private readonly INotificationObserver[] listeners = observers?.ToArray() ?? [];

    /// <summary>Store an inbox item and its delivery jobs atomically. Duplicate IDs return the original event for the same recipient.</summary>
    public async Task<Notification> SendAsync(string userId, string title, string message,
        NotificationOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new();
        ValidateUser(userId);
        Text(title, 256);
        Text(message, 8192, multiline: true);
        Text(options.Category, 80);
        if (options.SpaceId != null)
            Text(options.SpaceId, 256);
        if (options.GroupKey != null)
            Text(options.GroupKey, 128);
        if (!Enum.IsDefined(options.Priority) || options.Id == Guid.Empty)
            throw new ArgumentException("Invalid notification priority or id.");
        if (options.Link is { } path)
        {
            Text(path, 2048);
            if (!path.StartsWith('/') || path.StartsWith("//", StringComparison.Ordinal) ||
                path.Contains('\\') || path.Any(char.IsWhiteSpace))
                throw new ArgumentException("Expected a local application path.");
        }
        var channels = Names(options.Channels);
        var now = time.GetUtcNow();
        var item = new Notification(options.Id ?? Guid.NewGuid(), userId, title, message, now, options.SpaceId,
            options.Link, options.Category, options.Priority, options.GroupKey);
        if (!await store.EnqueueAsync(item, channels, options.DeliverAfter ?? now, cancellationToken))
        {
            var original = await store.FindAsync(userId, item.Id, cancellationToken);
            if (original == null || original.Notification != (item with
            {
                CreatedAt = original.Notification.CreatedAt
            }))
                throw new InvalidOperationException("Notification ID already in use.");
            return original.Notification;
        }
        await NotifyAsync(userId, cancellationToken);
        return item;
    }

    /// <summary>List one page, from 1 to 100 items.</summary>
    public Task<InboxPage> ListAsync(string userId, int offset = 0, int limit = 30, bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (limit is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(limit));
        return store.ListAsync(userId, offset, limit, unreadOnly, cancellationToken);
    }

    /// <summary>Return true only for the first read.</summary>
    public async Task<bool> MarkReadAsync(string userId, Guid id, CancellationToken cancellationToken = default)
        => await ReadAsync(userId, id, cancellationToken) > 0;

    /// <summary>Mark the entire inbox read and return the number of changed items.</summary>
    public Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken = default)
        => ReadAsync(userId, null, cancellationToken);

    private async Task<int> ReadAsync(string userId, Guid? id, CancellationToken ct)
    {
        ValidateUser(userId);
        int count = await store.ReadAsync(userId, id, time.GetUtcNow(), ct);
        if (count > 0)
            await NotifyAsync(userId, ct);
        return count;
    }

    /// <summary>Remove an item, including all queued deliveries. Already sent messages cannot be recalled.</summary>
    public async Task<bool> DeleteAsync(string userId, Guid id, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        bool changed = await store.DeleteAsync(userId, id, cancellationToken);
        if (changed)
            await NotifyAsync(userId, cancellationToken);
        return changed;
    }

    /// <summary>Current delivery policy for this user.</summary>
    public Task<NotificationPreferences> GetPreferencesAsync(string userId, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        return store.GetPreferencesAsync(userId, cancellationToken);
    }

    /// <summary>Replace delivery preferences. Requires a recognized time zone and two distinct quiet-hour boundaries or neither.</summary>
    public async Task SetPreferencesAsync(string userId, NotificationPreferences preferences, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        ArgumentNullException.ThrowIfNull(preferences);
        Text(preferences.TimeZoneId, 128);
        if (preferences.QuietStart.HasValue != preferences.QuietEnd.HasValue ||
            (preferences.QuietStart.HasValue && preferences.QuietStart == preferences.QuietEnd))
            throw new ArgumentException("Invalid quiet hours.");
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(preferences.TimeZoneId);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException("Invalid time zone.", nameof(preferences), e);
        }
        await store.SetPreferencesAsync(userId, preferences with
        {
            DisabledChannels = Names(preferences.DisabledChannels),
            MutedCategories = Names(preferences.MutedCategories)
        }, cancellationToken);
        await NotifyAsync(userId, cancellationToken);
    }

    /// <summary>Inspect the delivery jobs of a single notification.</summary>
    public Task<IReadOnlyList<DeliveryStatus>> DeliveriesAsync(string userId, Guid id, CancellationToken cancellationToken = default)
    {
        ValidateUser(userId);
        return store.DeliveriesAsync(userId, id, cancellationToken);
    }

    private static void ValidateUser(string userId) => Text(userId, 256);
    private static void Text(string value, int max, bool multiline = false)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max ||
            value.Any(ch => char.IsControl(ch) && !(multiline && ch is '\r' or '\n' or '\t')))
            throw new ArgumentException("Empty, oversized or invalid notification field.");
    }

    private static string[] Names(string[]? names)
    {
        if (names == null)
            return [];
        if (names.Length > 64)
            throw new ArgumentException("Too many entries.");
        foreach (string value in names)
            Text(value, 80);
        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private async Task NotifyAsync(string userId, CancellationToken ct)
    {
        // A failed live update must not make a committed insert look like a failed send.
        foreach (var listener in listeners)
        {
            try
            {
                await listener.ChangedAsync(userId, ct);
            }
            catch (Exception e)
            {
                try
                {
                    observerError?.Invoke(e);
                }
                catch (Exception) { /* Observability must not change the result of a committed write. */ }
            }
        }
    }
}
