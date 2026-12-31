using System.Net;
using Skopka.Abstraction.Notifications.Channels.Internal;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.Webhook;

using System.Net.Http.Json;
/// <summary>POSTs a delivery to an HTTPS endpoint resolved for each user. Configure the client to disable redirects and restrict destinations to trusted hosts.</summary>
public sealed class WebhookChannel(HttpClient client, Func<string, CancellationToken, Task<Uri?>> resolve) : INotificationChannel
{
    public string Name => "webhook";
    public async Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = await resolve(request.Notification.UserId, cancellationToken);
        if (!HttpResult.Secure(uri))
            return DeliveryResult.Failed("No valid HTTPS destination");
        try
        {
            using var response = await client.PostAsJsonAsync(uri, request, cancellationToken);
            return HttpResult.Map(response);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return DeliveryResult.Retry("HTTP request timed out"); }
        catch (HttpRequestException) { return DeliveryResult.Retry("HTTP transport failed"); }
    }
}
