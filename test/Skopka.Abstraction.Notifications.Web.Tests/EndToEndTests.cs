using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.AspNetCore;
using Skopka.Abstraction.Notifications.SignalR;
using Xunit;

public sealed class EndToEndTests
{
    private static async Task<(WebApplication App, string Address)> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuth>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSkopkaNotifications();
        builder.Services.AddSkopkaNotificationSignalR();
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapSkopkaNotifications();
        app.MapSkopkaNotificationHub();
        app.MapGet("/notifications.js", () => Results.File(Path.Combine(AppContext.BaseDirectory, "notifications.js"), "text/javascript"));
        app.MapGet("/notifications.css", () => Results.File(Path.Combine(AppContext.BaseDirectory, "notifications.css"), "text/css"));
        app.MapGet("/", () => Results.Content("<html><head><meta name='viewport' content='width=device-width, initial-scale=1'><link rel='stylesheet' href='/notifications.css'></head><body><div id='root'></div><script type='module'>import {mountNotifications} from '/notifications.js'; window.center=mountNotifications(document.getElementById('root'), {pageSize:2});</script></body></html>", "text/html"));
        await app.StartAsync();
        return (app, app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
    }

    [Fact]
    public async Task SignalRDeliversOnlyToTargetUser()
    {
        var (app, address) = await StartAsync();
        await using var disposable = app;
        using var alice = await ConnectAsync(address, "alice");
        using var bob = await ConnectAsync(address, "bob");
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<NotificationCenter>().SendAsync("alice", "Hello", "world");
        var message = await ReceiveAsync(alice, TimeSpan.FromSeconds(5));
        Assert.Contains("notificationsChanged", message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReceiveAsync(bob, TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public async Task BrowserCenterWorksWhenPlaywrightIsConfigured()
    {
        if (Environment.GetEnvironmentVariable("SKOPKA_BROWSER_TESTS") != "1")
            return;
        var (app, address) = await StartAsync();
        await using var disposable = app;
        using (var scope = app.Services.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<NotificationCenter>();
            await center.SendAsync("alice", "<img src=x onerror=alert(1)>", "First", new NotificationOptions(GroupKey: "Group <b>", Link: "/safe", Priority: NotificationPriority.High));
            await center.SendAsync("alice", "Second", "Other", new NotificationOptions(GroupKey: "Group <b>", Link: "/safe", Priority: NotificationPriority.High));
            await center.SendAsync("alice", "Third", "Last");
        }
        using var process = Process.Start(new ProcessStartInfo("node", $"\"{Path.Combine(AppContext.BaseDirectory, "browser.cjs")}\" {address}") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.True(process.ExitCode == 0, (await output) + (await errors));
    }

    private static async Task<ClientWebSocket> ConnectAsync(string address, string user)
    {
        var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("X-Test-User", user);
        await socket.ConnectAsync(new Uri(address.Replace("http://", "ws://") + "/notifications/hub"), CancellationToken.None);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, CancellationToken.None);
        // The protocol handshake may arrive before the hub has joined its user group.
        var opening = await ReceiveAsync(socket, TimeSpan.FromSeconds(5));
        if (!opening.Contains("notificationsChanged", StringComparison.Ordinal))
            opening += await ReceiveAsync(socket, TimeSpan.FromSeconds(5));
        Assert.Contains("notificationsChanged", opening);
        return socket;
    }
    private static async Task<string> ReceiveAsync(ClientWebSocket socket, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        var buffer = new byte[8192];
        var result = await socket.ReceiveAsync(buffer, cts.Token);
        return Encoding.UTF8.GetString(buffer, 0, result.Count);
    }
}
