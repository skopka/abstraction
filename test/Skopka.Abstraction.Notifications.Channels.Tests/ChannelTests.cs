using System.Net;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.Webhook;
using Skopka.Abstraction.Notifications.Telegram;
using Skopka.Abstraction.Notifications.Windows;

public class ChannelTests
{
    static DeliveryRequest Request() => new(Guid.NewGuid(), new Notification(Guid.NewGuid(), "user", "title", "message", DateTimeOffset.UtcNow), 1);
    sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request));
        }
    }
    [Theory]
    [InlineData(200, DeliveryOutcome.Delivered)]
    [InlineData(429, DeliveryOutcome.Retry)]
    [InlineData(503, DeliveryOutcome.Retry)]
    [InlineData(400, DeliveryOutcome.Failed)]
    public async Task Webhook_maps_status(int status, DeliveryOutcome expected)
    {
        var client = new HttpClient(new Handler(req => { Assert.Equal("https://example.test/hook", req.RequestUri!.ToString()); return new HttpResponseMessage((HttpStatusCode)status); }));
        var channel = new WebhookChannel(client, (_, _) => Task.FromResult<Uri?>(new Uri("https://example.test/hook")));
        Assert.Equal(expected, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Webhook_rejects_plain_http_without_sending()
    {
        var channel = new WebhookChannel(new HttpClient(new Handler(_ => throw new Exception("must not send"))), (_, _) => Task.FromResult<Uri?>(new Uri("http://example.test")));
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Telegram_sends_plain_text_and_checks_response()
    {
        var client = new HttpClient(new Handler(req => { Assert.Equal("api.telegram.org", req.RequestUri!.Host); return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"ok\":true}") }; }));
        var channel = new TelegramChannel(client, "123:token", (_, _) => Task.FromResult<string?>("42"));
        Assert.Equal(DeliveryOutcome.Delivered, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Cancellation_prevents_send()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var channel = new WebhookChannel(new HttpClient(new Handler(_ => throw new Exception("must not send"))), (_, _) => throw new Exception("must not resolve"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => channel.SendAsync(Request(), cts.Token));
    }
    [Fact]
    public async Task Windows_cancellation_is_propagated()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new WindowsChannel("app", "user").SendAsync(Request(), cts.Token));
    }
    [Fact]
    public async Task Email_rejects_bad_address_without_connecting()
    {
        var channel = new Skopka.Abstraction.Notifications.Email.EmailChannel(new("example.test", 587, "sender@example.test"), (_, _) => Task.FromResult<string?>("not an address"));
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Firebase_uses_scoped_destination_and_bearer()
    {
        using var client = new HttpClient(new Handler(req =>
        {
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.Equal("https://fcm.googleapis.com/v1/projects/project/messages:send", req.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer fake", req.Headers.Authorization?.ToString());
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        var channel = new Skopka.Abstraction.Notifications.Firebase.FirebaseChannel(client, "project",
            Google.Apis.Auth.OAuth2.GoogleCredential.FromAccessToken("fake"),
            (string user, CancellationToken _) => Task.FromResult<string?>(user == "user" ? "token" : null));
        Assert.Equal(DeliveryOutcome.Delivered, (await channel.SendAsync(Request())).Outcome);
    }

    [Theory]
    [InlineData("{\"error\":{\"details\":[{\"errorCode\":\"UNREGISTERED\"}]}}", true)]
    [InlineData("{}", false)]
    [InlineData("Not Found", false)]
    public async Task Firebase_retires_only_confirmed_expired_token(string response, bool shouldRetire)
    {
        string? retired = null;
        using var client = new HttpClient(new Handler(req =>
            new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(response) }));
        var channel = new Skopka.Abstraction.Notifications.Firebase.FirebaseChannel(client, "project",
            Google.Apis.Auth.OAuth2.GoogleCredential.FromAccessToken("fake"),
            (_, _) => Task.FromResult<string?>("device"),
            (_, token) => new { token, data = new { link = "/inbox" } },
            (token, _) => { retired = token; return Task.CompletedTask; });
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
        Assert.Equal(shouldRetire ? "device" : null, retired);
    }

    [Fact]
    public async Task Firebase_rejects_missing_token_without_http()
    {
        var client = new HttpClient(new Handler(_ => throw new Exception("must not send")));
        var channel = new Skopka.Abstraction.Notifications.Firebase.FirebaseChannel(client, "project", Google.Apis.Auth.OAuth2.GoogleCredential.FromAccessToken("fake"), (_, _) => Task.FromResult<string?>(null));
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task WebPush_rejects_insecure_endpoint()
    {
        var channel = new Skopka.Abstraction.Notifications.WebPush.WebPushChannel(new Lib.Net.Http.WebPush.PushServiceClient(), null!, (_, _) => Task.FromResult<Lib.Net.Http.WebPush.PushSubscription?>(new() { Endpoint = "http://example.test" }));
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Transport_timeout_is_retry()
    {
        var channel = new WebhookChannel(new HttpClient(new Handler(_ => throw new HttpRequestException("secret"))), (_, _) => Task.FromResult<Uri?>(new Uri("https://example.test")));
        var result = await channel.SendAsync(Request());
        Assert.Equal(DeliveryOutcome.Retry, result.Outcome);
        Assert.DoesNotContain("secret", result.Reason!);
    }
    [Fact]
    public async Task Email_sends_resolved_message_via_fake_transport()
    {
        MimeKit.MimeMessage? sent = null;
        var channel = new Skopka.Abstraction.Notifications.Email.EmailChannel(new("example.test", 587, "sender@example.test"), (_, _) => Task.FromResult<string?>("recipient@example.test"), (_, message, _) => { sent = message; return Task.CompletedTask; });
        Assert.Equal(DeliveryOutcome.Delivered, (await channel.SendAsync(Request())).Outcome);
        Assert.Equal("recipient@example.test", Assert.Single(sent!.To.Mailboxes).Address);
        Assert.Equal("title", sent.Subject);
        Assert.Equal("message", sent.TextBody);
    }
    [Fact]
    public async Task Email_null_destination_fails_without_transport()
    {
        var channel = new Skopka.Abstraction.Notifications.Email.EmailChannel(new("example.test", 587, "sender@example.test"), (_, _) => Task.FromResult<string?>(null), (_, _, _) => throw new Exception("must not send"));
        Assert.Equal(DeliveryOutcome.Failed, (await channel.SendAsync(Request())).Outcome);
    }
    [Fact]
    public async Task Windows_rejects_another_user()
    {
        var result = await new WindowsChannel("app", "another-user").SendAsync(Request());
        Assert.Equal(DeliveryOutcome.Failed, result.Outcome);
        Assert.Contains("does not match", result.Reason);
    }
    [Theory]
    [InlineData(201)]
    [InlineData(404)]
    [InlineData(410)]
    [InlineData(429)]
    public async Task WebPush_encrypts_and_sends_to_fake_handler(int status)
    {
        static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        static byte[] PublicKey(System.Security.Cryptography.ECParameters p) => new byte[] { 4 }.Concat(p.Q.X!).Concat(p.Q.Y!).ToArray();
        using var subscriber = System.Security.Cryptography.ECDiffieHellman.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        using var vapidKey = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var key = vapidKey.ExportParameters(true);
        using var auth = new Lib.Net.Http.WebPush.Authentication.VapidAuthentication(Encode(PublicKey(key)), Encode(key.D!)) { Subject = "mailto:admin@example.test" };
        var subscription = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = "https://push.example.test/send" };
        subscription.SetKey(Lib.Net.Http.WebPush.PushEncryptionKeyName.P256DH, Encode(PublicKey(subscriber.ExportParameters(false))));
        subscription.SetKey(Lib.Net.Http.WebPush.PushEncryptionKeyName.Auth, Encode(new byte[16]));
        var called = false;
        var http = new HttpClient(new Handler(req => { called = true; Assert.Equal("push.example.test", req.RequestUri!.Host); Assert.NotNull(req.Content); Assert.Equal("event42", Assert.Single(req.Headers.GetValues("Topic"))); return new HttpResponseMessage((HttpStatusCode)status); }));
        var expired = false;
        var channel = new Skopka.Abstraction.Notifications.WebPush.WebPushChannel(new Lib.Net.Http.WebPush.PushServiceClient(http), auth,
            (_, _) => Task.FromResult<Lib.Net.Http.WebPush.PushSubscription?>(subscription),
            _ => new Lib.Net.Http.WebPush.PushMessage("custom") { Topic = "event42" },
            (sub, code, _) => { Assert.Same(subscription, sub); Assert.Equal(status, (int)code); expired = true; return Task.CompletedTask; });
        var result = await channel.SendAsync(Request());
        Assert.Equal(status switch { 201 => DeliveryOutcome.Delivered, 429 => DeliveryOutcome.Retry, _ => DeliveryOutcome.Failed }, result.Outcome);
        Assert.Equal(status is 404 or 410, expired);
        Assert.True(called);
    }
}
