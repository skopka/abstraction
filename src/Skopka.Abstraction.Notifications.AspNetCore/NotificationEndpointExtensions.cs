using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Skopka.Abstraction.Notifications;

namespace Skopka.Abstraction.Notifications.AspNetCore;

/// <summary>Registers notification services and authenticated HTTP endpoints.</summary>
public static class NotificationEndpointExtensions
{
    /// <summary>Adds default in-memory notification services. Register a persistent store first to override the default.</summary>
    public static IServiceCollection AddSkopkaNotifications(this IServiceCollection services)
    {
        services.AddAntiforgery();
        services.TryAddSingleton<INotificationStore, InMemoryNotificationStore>();
        services.TryAddScoped<NotificationCenter>();
        services.TryAddScoped<NotificationDispatcher>();
        return services;
    }

    /// <summary>Runs a dispatcher periodically, creating a new dependency injection scope for each pass.</summary>
    public static IServiceCollection AddSkopkaNotificationDispatcher(this IServiceCollection services)
    {
        services.AddHostedService<NotificationDispatchService>();
        return services;
    }

    /// <summary>Maps authenticated endpoints. The name identifier claim is the only recipient identity.</summary>
    public static RouteGroupBuilder MapSkopkaNotifications(this IEndpointRouteBuilder endpoints, string prefix = "/notifications")
    {
        var group = endpoints.MapGroup(prefix).RequireAuthorization();
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context);
        });
        group.MapGet("/token", (HttpContext context, IAntiforgery antiforgery) => Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken }));
        group.MapGet("/", async (HttpContext ctx, NotificationCenter center, int? offset, int? limit, bool? unreadOnly, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            if (user is null)
                return Results.Unauthorized();
            if (offset is < 0 || limit is < 1 or > 100)
                return Results.BadRequest();
            return Results.Ok(await center.ListAsync(user, offset ?? 0, limit ?? 30, unreadOnly ?? false, ct));
        });
        group.MapGet("/preferences", async (HttpContext ctx, NotificationCenter center, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            return user is null ? Results.Unauthorized() : Results.Ok(await center.GetPreferencesAsync(user, ct));
        });
        group.MapPost("/{id:guid}/read", async (HttpContext ctx, Guid id, NotificationCenter center, IAntiforgery af, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            if (user is null)
                return Results.Unauthorized();
            if (!await ValidAsync(ctx, af))
                return Results.BadRequest();
            return await center.MarkReadAsync(user, id, ct) ? Results.NoContent() : Results.NotFound();
        });
        group.MapPost("/read-all", async (HttpContext ctx, NotificationCenter center, IAntiforgery af, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            if (user is null)
                return Results.Unauthorized();
            if (!await ValidAsync(ctx, af))
                return Results.BadRequest();
            return Results.Ok(new
            {
                count = await center.MarkAllReadAsync(user, ct)
            });
        });
        group.MapDelete("/{id:guid}", async (HttpContext ctx, Guid id, NotificationCenter center, IAntiforgery af, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            if (user is null)
                return Results.Unauthorized();
            if (!await ValidAsync(ctx, af))
                return Results.BadRequest();
            return await center.DeleteAsync(user, id, ct) ? Results.NoContent() : Results.NotFound();
        });
        group.MapPut("/preferences", async (HttpContext ctx, NotificationPreferences preferences, NotificationCenter center, IAntiforgery af, CancellationToken ct) =>
        {
            var user = UserId(ctx);
            if (user is null)
                return Results.Unauthorized();
            if (!await ValidAsync(ctx, af))
                return Results.BadRequest();
            try
            {
                await center.SetPreferencesAsync(user, preferences, ct);
                return Results.NoContent();
            }
            catch (ArgumentException) { return Results.BadRequest(); }
        });
        return group;
    }

    private static string? UserId(HttpContext ctx) => ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id ? id : null;
    private static async Task<bool> ValidAsync(HttpContext ctx, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(ctx);
            return true;
        }
        catch (AntiforgeryValidationException) { return false; }
    }
}

internal sealed class NotificationDispatchService(IServiceScopeFactory scopes, ILogger<NotificationDispatchService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<NotificationDispatcher>().DispatchAsync(cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Notification dispatch failed ({ErrorType}); retrying next tick.", ex.GetType().Name); }
        }
    }
}
