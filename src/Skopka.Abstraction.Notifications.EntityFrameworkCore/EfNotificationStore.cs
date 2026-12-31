using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Skopka.Abstraction.Notifications.EntityFrameworkCore;

/// <summary>Relational persistence. Each call uses a separate context. One SaveChanges transaction persists an event and its jobs.</summary>
public sealed class EfNotificationStore(DbContextOptions<NotificationDbContext> options) : INotificationStore
{
    // Do not let a database's case/accent-insensitive collation join different users' inboxes.
    private static string Key(string user) => Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false, true).GetBytes(user)));
    private static DateTimeOffset? Instant(long? ticks) => ticks.HasValue ? new DateTimeOffset(ticks.Value, TimeSpan.Zero) : null;
    private static InboxItem Item(EventRow row) => new(JsonSerializer.Deserialize<Notification>(row.Body)!, Instant(row.ReadAt));

    /// <inheritdoc/>
    public async Task<bool> EnqueueAsync(Notification item, IReadOnlyList<string> channels, DateTimeOffset due, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        db.Events.Add(new EventRow { Id = item.Id, Owner = Key(item.UserId), Body = JsonSerializer.Serialize(item), Created = item.CreatedAt.UtcTicks });
        foreach (var channel in channels)
            db.Jobs.Add(new JobRow { Id = Guid.NewGuid(), EventId = item.Id, Channel = channel, Due = due.UtcTicks });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            if (await db.Events.AsNoTracking().AnyAsync(x => x.Id == item.Id, ct))
                return false;
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<InboxItem?> FindAsync(string userId, Guid id, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        var row = await db.Events.SingleOrDefaultAsync(x => x.Id == id && x.Owner == owner, ct);
        return row == null ? null : Item(row);
    }

    /// <inheritdoc/>
    public async Task<InboxPage> ListAsync(string userId, int offset, int limit, bool unreadOnly, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        var query = db.Events.AsNoTracking().Where(x => x.Owner == owner);
        int unread = await query.CountAsync(x => x.ReadAt == null, ct);
        if (unreadOnly)
            query = query.Where(x => x.ReadAt == null);
        int total = unreadOnly ? unread : await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Created).ThenBy(x => x.Id).Skip(offset).Take(limit).ToArrayAsync(ct);
        return new(rows.Select(Item).ToArray(), unread, total);
    }

    /// <inheritdoc/>
    public async Task<int> ReadAsync(string userId, Guid? id, DateTimeOffset now, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        var query = db.Events.Where(x => x.Owner == owner && x.ReadAt == null);
        if (id.HasValue)
            query = query.Where(x => x.Id == id.Value);
        return await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.ReadAt, now.UtcTicks), ct);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(string userId, Guid id, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        return await db.Events.Where(x => x.Owner == owner && x.Id == id).ExecuteDeleteAsync(ct) == 1;
    }

    /// <inheritdoc/>
    public async Task<NotificationPreferences> GetPreferencesAsync(string userId, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var row = await db.Rules.FindAsync([Key(userId)], ct);
        return row == null ? new() : JsonSerializer.Deserialize<NotificationPreferences>(row.Json)!;
    }

    /// <inheritdoc/>
    public async Task SetPreferencesAsync(string userId, NotificationPreferences preferences, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        string json = JsonSerializer.Serialize(preferences);
        var target = db.Rules.Where(x => x.Owner == owner);
        if (await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.Json, json), ct) != 0)
            return;
        db.Rules.Add(new RulesRow { Owner = owner, Json = json });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.Json, json), ct) == 0)
                throw;
        }
    }

    /// <inheritdoc/>
    public async Task<DeliveryLease?> ClaimAsync(DateTimeOffset now, DateTimeOffset until, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var due = db.Jobs.Where(x => x.Due <= now.UtcTicks && x.Until <= now.UtcTicks);
        while (true)
        {
            var job = await due.AsNoTracking().Include(x => x.Event).OrderBy(x => x.Due).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
            if (job == null)
                return null;
            var token = Guid.NewGuid();
            // The UPDATE rechecks the deadline and state after a concurrent worker's claim or completion.
            int won = await due.Where(x => x.Id == job.Id && x.Lease == job.Lease && x.Attempts == job.Attempts)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Lease, token).SetProperty(x => x.Until, until.UtcTicks), ct);
            if (won == 1)
                return new(token, new(job.Id, Item(job.Event).Notification, job.Attempts + 1), job.Channel);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> CompleteAsync(DeliveryLease lease, DeliveryResult? result, DateTimeOffset? next, CancellationToken ct)
    {
        if (lease.Token == Guid.Empty)
            return false;
        await using var db = new NotificationDbContext(options);
        var target = db.Jobs.Where(x => x.Id == lease.Request.DeliveryId && x.Lease == lease.Token);
        long? due = next?.UtcTicks;
        int changed;
        if (result == null)
            changed = await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.Lease, Guid.Empty)
                .SetProperty(x => x.Until, 0L).SetProperty(x => x.Due, due), ct);
        else
        {
            int increment = result.Outcome == DeliveryOutcome.Suppressed ? 0 : 1;
            changed = await target.ExecuteUpdateAsync(s => s.SetProperty(x => x.Lease, Guid.Empty)
                .SetProperty(x => x.Until, 0L).SetProperty(x => x.Due, due)
                .SetProperty(x => x.Attempts, x => x.Attempts + increment)
                .SetProperty(x => x.Outcome, result.Outcome).SetProperty(x => x.Reason, result.Reason), ct);
        }
        return changed == 1;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DeliveryStatus>> DeliveriesAsync(string userId, Guid id, CancellationToken ct)
    {
        await using var db = new NotificationDbContext(options);
        var owner = Key(userId);
        var rows = await db.Jobs.AsNoTracking().Where(x => x.EventId == id && x.Event.Owner == owner).ToArrayAsync(ct);
        return rows.Select(x => new DeliveryStatus(x.Id, x.Channel, x.Attempts, x.Outcome, x.Reason, Instant(x.Due))).ToArray();
    }
}
