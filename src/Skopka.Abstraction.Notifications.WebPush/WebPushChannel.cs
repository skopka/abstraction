using System.Net;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.WebPush;

using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
/// <summary>Sends encrypted Web Push payloads with VAPID. Use a client with redirects disabled and trusted subscription endpoints.</summary>
public sealed class WebPushChannel(PushServiceClient client, VapidAuthentication authentication, Func<string, CancellationToken, Task<PushSubscription?>> resolve,
    Func<DeliveryRequest, PushMessage>? createMessage = null,
    Func<PushSubscription, HttpStatusCode, CancellationToken, Task>? onExpired = null) : INotificationChannel
{
    public string Name => "webpush";
    public async Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var subscription = await resolve(request.Notification.UserId, cancellationToken);
        if (subscription is null || !Uri.TryCreate(subscription.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo))
            return DeliveryResult.Failed("No valid HTTPS push subscription");
        try
        {
            var message = createMessage?.Invoke(request) ?? new PushMessage(JsonSerializer.Serialize(request.Notification));
            await client.RequestPushMessageDeliveryAsync(subscription, message, authentication, cancellationToken);
            return DeliveryResult.Delivered();
        }
        catch (PushServiceClientException e)
        {
            if (onExpired is not null && e.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
                await onExpired(subscription, e.StatusCode, cancellationToken);
            var code = (int)e.StatusCode;
            return code == 408 || code == 429 || code >= 500
                ? DeliveryResult.Retry($"Push service returned HTTP {code}", e.Headers?.RetryAfter?.Delta)
                : DeliveryResult.Failed($"Push service returned HTTP {code}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return DeliveryResult.Retry("Push request timed out"); }
        catch (HttpRequestException) { return DeliveryResult.Retry("Push transport failed"); }
    }
}
