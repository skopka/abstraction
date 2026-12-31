using Microsoft.EntityFrameworkCore;

namespace Skopka.Abstraction.Notifications.EntityFrameworkCore;

/// <summary>Dedicated relational inbox and outbox schema. Create tables or apply host-managed migrations before starting delivery.</summary>
public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    internal DbSet<EventRow> Events => Set<EventRow>();
    internal DbSet<JobRow> Jobs => Set<JobRow>();
    internal DbSet<RulesRow> Rules => Set<RulesRow>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        var events = builder.Entity<EventRow>();
        events.ToTable("SkopkaNotifications");
        events.HasKey(x => x.Id);
        events.Property(x => x.Owner).HasMaxLength(64).IsUnicode(false);
        events.HasIndex(x => new { x.Owner, x.Created, x.Id });
        events.HasIndex(x => new { x.Owner, x.ReadAt });
        var jobs = builder.Entity<JobRow>();
        jobs.ToTable("SkopkaDeliveries");
        jobs.HasKey(x => x.Id);
        jobs.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        jobs.HasIndex(x => new { x.Due, x.Until });
        jobs.Property(x => x.Channel).HasMaxLength(80);
        jobs.HasIndex(x => new { x.EventId, x.Channel }).IsUnique();
        var rules = builder.Entity<RulesRow>();
        rules.ToTable("SkopkaNotificationPreferences");
        rules.HasKey(x => x.Owner);
        rules.Property(x => x.Owner).HasMaxLength(64).IsUnicode(false);
    }
}

internal sealed class EventRow
{
    public Guid Id
    {
        get; set;
    }
    public string Owner { get; set; } = "";
    public string Body { get; set; } = "";
    public long Created
    {
        get; set;
    }
    public long? ReadAt
    {
        get; set;
    }
}

internal sealed class JobRow
{
    public Guid Id
    {
        get; set;
    }
    public Guid EventId
    {
        get; set;
    }
    public EventRow Event { get; set; } = null!;
    public string Channel { get; set; } = "";
    public long? Due
    {
        get; set;
    }
    public long Until
    {
        get; set;
    }
    public Guid Lease
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }
    public DeliveryOutcome? Outcome
    {
        get; set;
    }
    public string? Reason
    {
        get; set;
    }
}

internal sealed class RulesRow
{
    public string Owner { get; set; } = "";
    public string Json { get; set; } = "";
}
