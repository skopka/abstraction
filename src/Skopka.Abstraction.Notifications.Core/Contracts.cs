namespace Skopka.Abstraction.Notifications;

/// <summary>Urgent delivery bypasses quiet hours, but never a recipient's channel opt-out.</summary>
public enum NotificationPriority
{
    /// <summary>Ordinary notification.</summary>
    Normal,
    /// <summary>Highlighted in the inbox.</summary>
    High,
    /// <summary>Time-sensitive message.</summary>
    Urgent
}

/// <summary>Immutable inbox event. Use a unique user identifier across tenants. Link is a local application path.</summary>
public sealed record Notification(Guid Id, string UserId, string Title, string Message,
    DateTimeOffset CreatedAt, string? SpaceId = null, string? Link = null,
    string Category = "general", NotificationPriority Priority = NotificationPriority.Normal, string? GroupKey = null);

/// <summary>One event and the time it was first read.</summary>
public sealed record InboxItem(Notification Notification, DateTimeOffset? ReadAt);

/// <summary>Page newest first. UnreadCount covers the whole inbox. Total reflects the current filter.</summary>
public sealed record InboxPage(IReadOnlyList<InboxItem> Items, int UnreadCount, int Total);

/// <summary>Preferences for external delivery. Muted items are still visible in the inbox.
/// Quiet hours are local to TimeZoneId, inclusive at start and exclusive at end.</summary>
public sealed record NotificationPreferences(string[]? DisabledChannels = null,
    string[]? MutedCategories = null, TimeOnly? QuietStart = null,
    TimeOnly? QuietEnd = null, string TimeZoneId = "UTC");

/// <summary>Invalidation sent after a committed inbox change. Read fresh data as the authenticated user.</summary>
public interface INotificationObserver
{
    /// <summary>Invalidate this user's inbox.</summary>
    Task ChangedAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>External delivery adapter. Treat DeliveryId as an idempotency key across attempts.</summary>
public interface INotificationChannel
{
    /// <summary>Stable channel name used in preferences and routing.</summary>
    string Name
    {
        get;
    }
    /// <summary>Deliver to the trusted destination resolved from the user's account.</summary>
    Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default);
}

/// <summary>One attempt. Attempt starts at one.</summary>
public sealed record DeliveryRequest(Guid DeliveryId, Notification Notification, int Attempt);

/// <summary>Transport disposition.</summary>
public enum DeliveryOutcome
{
    /// <summary>Permanent error, stop attempts.</summary>
    Failed,
    /// <summary>Transient error.</summary>
    Retry,
    /// <summary>Accepted by the transport.</summary>
    Delivered,
    /// <summary>Disabled by the user.</summary>
    Suppressed
}

/// <summary>Use short diagnostic codes. Do not include recipient details or provider responses.</summary>
public sealed record DeliveryResult(DeliveryOutcome Outcome, string? Reason = null, TimeSpan? RetryAfter = null)
{
    /// <summary>Successful handoff.</summary>
    public static DeliveryResult Delivered() => new(DeliveryOutcome.Delivered);
    /// <summary>Temporary failure with optional minimum wait.</summary>
    public static DeliveryResult Retry(string reason, TimeSpan? retryAfter = null) => new(DeliveryOutcome.Retry, reason, retryAfter);
    /// <summary>Do not retry.</summary>
    public static DeliveryResult Failed(string reason) => new(DeliveryOutcome.Failed, reason);
}

/// <summary>Initial routing, schedule and optional producer idempotency key. No channels means inbox only.
/// Schedule applies to external deliveries only. Use the same nonempty Id when retrying the same event.</summary>
public sealed record NotificationOptions(string[]? Channels = null, DateTimeOffset? DeliverAfter = null,
    Guid? Id = null, string? SpaceId = null, string? Link = null, string Category = "general",
    NotificationPriority Priority = NotificationPriority.Normal, string? GroupKey = null);

/// <summary>Lease used to reject completion by a stale dispatcher.</summary>
public sealed record DeliveryLease(Guid Token, DeliveryRequest Request, string Channel);

/// <summary>Persisted delivery summary. A null outcome indicates a pending first attempt.</summary>
public sealed record DeliveryStatus(Guid Id, string Channel, int Attempts, DeliveryOutcome? Outcome, string? Reason, DateTimeOffset? NextAttempt);

/// <summary>Contract for inbox plus delivery outbox. Implement atomic enqueue and compare-and-swap lease operations.</summary>
public interface INotificationStore
{
    /// <summary>Insert event and deliveries once. Return false for a duplicate id.</summary>
    Task<bool> EnqueueAsync(Notification item, IReadOnlyList<string> channels, DateTimeOffset due, CancellationToken ct);
    /// <summary>Read a single user's event.</summary>
    Task<InboxItem?> FindAsync(string userId, Guid id, CancellationToken ct);
    /// <summary>Read a page within the specified inbox.</summary>
    Task<InboxPage> ListAsync(string userId, int offset, int limit, bool unreadOnly, CancellationToken ct);
    /// <summary>Mark an event or all unread events read. Return affected count.</summary>
    Task<int> ReadAsync(string userId, Guid? id, DateTimeOffset now, CancellationToken ct);
    /// <summary>Remove an event and all associated delivery work.</summary>
    Task<bool> DeleteAsync(string userId, Guid id, CancellationToken ct);
    /// <summary>Read a detached preferences snapshot.</summary>
    Task<NotificationPreferences> GetPreferencesAsync(string userId, CancellationToken ct);
    /// <summary>Replace all preferences.</summary>
    Task SetPreferencesAsync(string userId, NotificationPreferences preferences, CancellationToken ct);
    /// <summary>Reserve one due job or return null if none is available.</summary>
    Task<DeliveryLease?> ClaimAsync(DateTimeOffset now, DateTimeOffset until, CancellationToken ct);
    /// <summary>Commit the outcome for the current lease. Null result defers without consuming an attempt.</summary>
    Task<bool> CompleteAsync(DeliveryLease lease, DeliveryResult? result, DateTimeOffset? next, CancellationToken ct);
    /// <summary>Inspect only deliveries belonging to this user and notification.</summary>
    Task<IReadOnlyList<DeliveryStatus>> DeliveriesAsync(string userId, Guid id, CancellationToken ct);
}
