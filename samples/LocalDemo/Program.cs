using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Skopka.Abstraction.Feedback;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.AspNetCore;
using Skopka.Abstraction.Notifications.EntityFrameworkCore;
using Skopka.Abstraction.Notifications.SignalR;
using Skopka.Abstraction.OperationResult;

// Offline package-consumer check. No real identities, cookies or destinations.
var runner = new FeedbackRunner();
using var queue = new FeedbackQueue(runner);
await runner.ExecuteAsync("save", _ => Task.FromResult(OperationResultFactory.Success()),
    code => code == "success" ? "Saved" : "Failed");
if (queue.Current?.Text != "Saved" || runner.IsBusy) throw new InvalidOperationException("Feedback check failed");

await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
await connection.OpenAsync();
var options = new DbContextOptionsBuilder<NotificationDbContext>().UseSqlite(connection).Options;
await using var db = new NotificationDbContext(options);
await db.Database.EnsureCreatedAsync();
var store = new EfNotificationStore(options);
var center = new NotificationCenter(store);
var created = await center.SendAsync("demo", "New reply", "The first tutorial is ready.", new(Link: "/#start"));
if ((await center.ListAsync("demo")).UnreadCount != 1 || await center.MarkReadAsync("someone-else", created.Id))
    throw new InvalidOperationException("Inbox check failed");
Console.WriteLine("PASS feedback and SQLite inbox from installed packages");
if (args.Contains("--check")) return;

// Local sandbox only. Never copy this demo identity into a deployed application.
var builder = WebApplication.CreateBuilder(Array.Empty<string>());
builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0));
builder.WebHost.UseStaticWebAssets();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
builder.Services.AddAuthorization();
builder.Services.AddSkopkaNotifications();
builder.Services.AddSkopkaNotificationSignalR();
var app = builder.Build();
app.Use(async (http, next) =>
{
    if (http.Request.Host.Host != "127.0.0.1" || http.Connection.RemoteIpAddress is not { } address ||
        !IPAddress.IsLoopback(address))
    {
        http.Response.StatusCode = 403;
        return;
    }
    http.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'";
    http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "demo")], "LocalDemo"));
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapSkopkaNotifications();
app.MapSkopkaNotificationHub();
using (var scope = app.Services.CreateScope())
{
    var demo = scope.ServiceProvider.GetRequiredService<NotificationCenter>();
    await demo.SendAsync("demo", "Запись на занятие", "Завтра в 10:00. Материалы уже доступны.", new(Link: "/#start", GroupKey: "Обучение"));
    await demo.SendAsync("demo", "Новый комментарий", "Мария ответила на ваш вопрос.", new(GroupKey: "Обучение", Priority: NotificationPriority.High));
}
await app.RunAsync();
