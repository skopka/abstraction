using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Skopka.Abstraction.Notifications;

namespace Skopka.Abstraction.Notifications.SignalR;

/// <summary>An authenticated, server-to-client invalidation channel. No recipient is accepted from clients.</summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        var user = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(user))
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, user);
        await base.OnConnectedAsync();
        // Cover changes between the initial HTTP fetch and group membership, including reconnects.
        await Clients.Caller.SendAsync("notificationsChanged", Context.ConnectionAborted);
    }
}

/// <summary>Publishes invalidations only to SignalR connections belonging to the notified user.</summary>
public sealed class SignalRNotificationObserver(IHubContext<NotificationHub> hub) : INotificationObserver
{
    /// <inheritdoc />
    public Task ChangedAsync(string userId, CancellationToken cancellationToken = default) =>
        hub.Clients.Group(userId).SendAsync("notificationsChanged", cancellationToken);
}

/// <summary>SignalR registration and endpoint helpers.</summary>
public static class NotificationSignalRExtensions
{
    /// <summary>Registers SignalR and the notification observer.</summary>
    public static IServiceCollection AddSkopkaNotificationSignalR(this IServiceCollection services)
    {
        services.AddSignalR();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INotificationObserver, SignalRNotificationObserver>());
        return services;
    }
    /// <summary>Maps the authenticated invalidation hub.</summary>
    public static HubEndpointConventionBuilder MapSkopkaNotificationHub(this IEndpointRouteBuilder endpoints, string pattern = "/notifications/hub") =>
        endpoints.MapHub<NotificationHub>(pattern).RequireAuthorization();
}
