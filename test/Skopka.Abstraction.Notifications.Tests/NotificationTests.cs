using Microsoft.EntityFrameworkCore;
using Skopka.Abstraction.Notifications.EntityFrameworkCore;
using Xunit;

namespace Skopka.Abstraction.Notifications.Tests;

public sealed class NotificationTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"notifications-{Guid.NewGuid():N}.sqlite");
    private readonly Clock clock = new();
    private readonly Channel channel = new();

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now = new(2026, 1, 2, 23, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Channel : INotificationChannel
    {
        public string Name => "email";
        public List<DeliveryRequest> Sent { get; } = [];
        public Func<DeliveryRequest, DeliveryResult> Response = _ => DeliveryResult.Delivered();
        public Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
        {
            Sent.Add(request);
            return Task.FromResult(Response(request));
        }
    }

    private sealed class BrokenObserver : INotificationObserver
    {
        public Task ChangedAsync(string userId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException();
    }

    private INotificationStore Create(bool sql)
    {
        if (!sql)
            return new InMemoryNotificationStore();
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False;Foreign Keys=True").Options;
        using var db = new NotificationDbContext(options);
        db.Database.EnsureCreated();
        return new EfNotificationStore(options);
    }

    public void Dispose() => File.Delete(path);

    [Theory, InlineData(false), InlineData(true)]
    public async Task Inbox_Isolated_Deduplicated_Paged(bool sql)
    {
        var store = Create(sql);
        var center = new NotificationCenter(store, [new BrokenObserver()], clock);
        var options = new NotificationOptions(["Email", "EMAIL"], Id: Guid.NewGuid(), Link: "/inbox/1", SpaceId: "home", GroupKey: "chat");
        var first = await center.SendAsync("A", "title", "body", options);
        var same = await center.SendAsync("A", "title", "body", options);
        Assert.Equal(first, same);
        await Assert.ThrowsAsync<InvalidOperationException>(() => center.SendAsync("a", "title", "body", options));
        await Assert.ThrowsAsync<InvalidOperationException>(() => center.SendAsync("A", "changed", "body", options));
        Assert.Single(await center.DeliveriesAsync("A", first.Id));
        Assert.Empty(await center.DeliveriesAsync("a", first.Id));
        Assert.Empty((await center.ListAsync("a")).Items);
        Assert.False(await center.MarkReadAsync("a", first.Id));
        Assert.False(await center.DeleteAsync("a", first.Id));
        clock.Now = clock.Now.AddSeconds(1);
        var second = await center.SendAsync("A", "title2", "body2");
        Assert.Equal(first, Assert.Single((await center.ListAsync("A", 1, 1)).Items).Notification);
        Assert.True(await center.MarkReadAsync("A", first.Id));
        Assert.False(await center.MarkReadAsync("A", first.Id));
        Assert.Equal(second, Assert.Single((await center.ListAsync("A", unreadOnly: true)).Items).Notification);
        Assert.Equal(1, await center.MarkAllReadAsync("A"));
        Assert.Equal(0, (await center.ListAsync("A")).UnreadCount);
        Assert.True(await center.DeleteAsync("A", first.Id));
        Assert.Equal(0, await new NotificationDispatcher(store, [channel], clock).DispatchAsync());
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Preferences_AreRecheckedAtDispatch(bool sql)
    {
        var store = Create(sql);
        var center = new NotificationCenter(store, clock: clock);
        var item = await center.SendAsync("u", "title", "body", new(["email"], Priority: NotificationPriority.Urgent));
        await center.SetPreferencesAsync("u", new(["EMAIL"]));
        var settings = await center.GetPreferencesAsync("u");
        settings.DisabledChannels![0] = "changed";
        Assert.Equal(1, await new NotificationDispatcher(store, [channel], clock).DispatchAsync());
        var status = Assert.Single(await center.DeliveriesAsync("u", item.Id));
        Assert.Equal(DeliveryOutcome.Suppressed, status.Outcome);
        Assert.Equal(0, status.Attempts);
        Assert.Empty(channel.Sent);
        await center.SetPreferencesAsync("u", new(MutedCategories: ["general"]));
        await center.SendAsync("u", "title", "body", new(["email"]));
        await new NotificationDispatcher(store, [channel], clock).DispatchAsync();
        Assert.Empty(channel.Sent);
        Assert.Equal(2, (await center.ListAsync("u")).Total);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task QuietHours_DelayAndRestart(bool sql)
    {
        var store = Create(sql);
        var center = new NotificationCenter(store, clock: clock);
        await center.SetPreferencesAsync("u", new(QuietStart: new(22, 0), QuietEnd: new(8, 0)));
        var item = await center.SendAsync("u", "title", "body", new(["email"]));
        var urgent = await center.SendAsync("u", "urgent", "now", new(["email"], Priority: NotificationPriority.Urgent));
        if (sql)
            store = Create(true);
        var dispatcher = new NotificationDispatcher(store, [channel], clock);
        Assert.Equal(2, await dispatcher.DispatchAsync());
        Assert.Equal(urgent.Id, Assert.Single(channel.Sent).Notification.Id);
        var status = Assert.Single(await center.DeliveriesAsync("u", item.Id));
        Assert.Equal(0, status.Attempts);
        Assert.Equal(clock.Now.AddHours(9), status.NextAttempt);
        clock.Now = clock.Now.AddHours(9);
        Assert.Equal(1, await dispatcher.DispatchAsync());
        Assert.Equal(1, channel.Sent.Last().Attempt);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Retry_StableDeliveryId_AttemptsAndExhaustion(bool sql)
    {
        var store = Create(sql);
        var center = new NotificationCenter(store, clock: clock);
        var dispatcher = new NotificationDispatcher(store, [channel], clock, new(MaxAttempts: 2));
        channel.Response = r => r.Attempt == 1 ? DeliveryResult.Retry("busy", TimeSpan.FromMinutes(3))
            : throw new IOException("sensitive provider message");
        var item = await center.SendAsync("u", "title", "body", new(["email"], clock.Now.AddSeconds(1)));
        Assert.Equal(0, await dispatcher.DispatchAsync());
        clock.Now = clock.Now.AddSeconds(1);
        Assert.Equal(1, await dispatcher.DispatchAsync());
        clock.Now = clock.Now.AddMinutes(2);
        Assert.Equal(0, await dispatcher.DispatchAsync());
        clock.Now = clock.Now.AddMinutes(1);
        Assert.Equal(1, await dispatcher.DispatchAsync());
        Assert.Equal(channel.Sent[0].DeliveryId, channel.Sent[1].DeliveryId);
        var status = Assert.Single(await center.DeliveriesAsync("u", item.Id));
        Assert.Equal(2, status.Attempts);
        Assert.Equal(DeliveryOutcome.Failed, status.Outcome);
        Assert.Equal("attempts-exhausted", status.Reason);
        Assert.Null(status.NextAttempt);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ConcurrentLeases_RejectExpiredOwner(bool sql)
    {
        var store = Create(sql);
        var now = clock.Now;
        await new NotificationCenter(store, clock: clock).SendAsync("u", "title", "body", new(["email"]));
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() =>
            store.ClaimAsync(now, now.AddMinutes(1), default))));
        var old = Assert.Single(results.OfType<DeliveryLease>());
        var current = await store.ClaimAsync(now.AddMinutes(1), now.AddMinutes(2), default);
        Assert.NotNull(current);
        Assert.NotEqual(old.Token, current.Token);
        Assert.False(await store.CompleteAsync(old, DeliveryResult.Delivered(), null, default));
        Assert.True(await store.CompleteAsync(current, DeliveryResult.Delivered(), null, default));
        Assert.Null(await store.ClaimAsync(now.AddDays(1), now.AddDays(2), default));
    }

    [Theory]
    [InlineData("2026-03-08T06:00:00Z", "02:30", "2026-03-08T07:00:00Z")]
    [InlineData("2026-11-01T04:30:00Z", "01:30", "2026-11-01T06:30:00Z")]
    public async Task QuietEnd_BoundsSkippedAndRepeatedHours(string start, string end, string expected)
    {
        var store = Create(false);
        var center = new NotificationCenter(store, clock: clock);
        clock.Now = DateTimeOffset.Parse(start, System.Globalization.CultureInfo.InvariantCulture);
        await center.SetPreferencesAsync("u", new(QuietStart: new(22, 0),
            QuietEnd: TimeOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture), TimeZoneId: "America/New_York"));
        var item = await center.SendAsync("u", "title", "body", new(["email"]));
        await new NotificationDispatcher(store, [channel], clock).DispatchAsync();
        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            Assert.Single(await center.DeliveriesAsync("u", item.Id)).NextAttempt);
        Assert.Empty(channel.Sent);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task SuccessfulRetry_RemovesFailureDiagnostic(bool sql)
    {
        var store = Create(sql);
        var center = new NotificationCenter(store, clock: clock);
        var dispatcher = new NotificationDispatcher(store, [channel], clock);
        var item = await center.SendAsync("u", "t", "m", new(["email"]));
        channel.Response = r => r.Attempt == 1 ? DeliveryResult.Retry("busy") : DeliveryResult.Delivered();
        await dispatcher.DispatchAsync();
        clock.Now = clock.Now.AddHours(1);
        await dispatcher.DispatchAsync();
        var result = Assert.Single(await center.DeliveriesAsync("u", item.Id));
        Assert.Equal(DeliveryOutcome.Delivered, result.Outcome);
        Assert.Null(result.Reason);
        Assert.Null(result.NextAttempt);
    }

    [Fact]
    public async Task ValidationAndCancellation()
    {
        var center = new NotificationCenter(Create(false));
        foreach (var link in new[] { "//example.org", "javascript:void(0)", "/\\other", "/\n123" })
            await Assert.ThrowsAsync<ArgumentException>(() => center.SendAsync("u", "t", "m", new(Link: link)));
        await Assert.ThrowsAsync<ArgumentException>(() => center.SetPreferencesAsync("u", new(QuietEnd: new(1, 0))));
        await Assert.ThrowsAsync<ArgumentException>(() => center.SetPreferencesAsync("u", new(TimeZoneId: "Not/AZone")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => center.SendAsync("u", "t", "m", cancellationToken: new(true)));
        Assert.Empty((await center.ListAsync("u")).Items);
    }
}
