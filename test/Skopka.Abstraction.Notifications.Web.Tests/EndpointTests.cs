using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skopka.Abstraction.Notifications.AspNetCore;
using Skopka.Abstraction.Notifications;
using Xunit;

public sealed class EndpointTests
{
    [Fact]
    public async Task AuthenticationAndAntiforgeryAreEnforcedOnLoopback()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuth>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSkopkaNotifications();
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapSkopkaNotifications();
        await app.StartAsync();
        Guid aliceItem;
        using (var scope = app.Services.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<NotificationCenter>();
            aliceItem = (await center.SendAsync("alice", "Private", "hello")).Id;
            await center.SendAsync("bob", "Bob", "hello");
        }
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(address) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/notifications/")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "alice");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/notifications/")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/notifications/read-all", null)).StatusCode);
        var token = await client.GetFromJsonAsync<TokenResponse>("/notifications/token");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token!.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/notifications/read-all", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/notifications/?limit=101")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-User");
        client.DefaultRequestHeaders.Add("X-Test-User", "bob");
        token = await client.GetFromJsonAsync<TokenResponse>("/notifications/token");
        client.DefaultRequestHeaders.Remove("RequestVerificationToken");
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token!.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/notifications/{aliceItem}")).StatusCode);
        var bobList = await client.GetStringAsync("/notifications/");
        Assert.DoesNotContain("Private", bobList);
        await app.StopAsync();
    }
    private sealed record TokenResponse(string Token);
}

public sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Request.Headers["X-Test-User"].ToString();
        if (string.IsNullOrEmpty(user))
            return Task.FromResult(AuthenticateResult.NoResult());
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
