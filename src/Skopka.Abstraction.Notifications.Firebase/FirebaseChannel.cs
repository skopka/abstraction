using System.Net;
using Skopka.Abstraction.Notifications.Channels.Internal;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.Firebase;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using Google.Apis.Auth.OAuth2;
/// <summary>Sends FCM HTTP v1 messages using a Google credential and a per-user device token.</summary>
public sealed class FirebaseChannel(HttpClient client, string projectId, GoogleCredential credential, Func<string, CancellationToken, Task<string?>> resolve,
    Func<DeliveryRequest, string, object>? createMessage = null,
    Func<string, CancellationToken, Task>? onUnregistered = null) : INotificationChannel
{
    public string Name => "firebase";
    public async Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = await resolve(request.Notification.UserId, cancellationToken);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(projectId))
            return DeliveryResult.Failed("Missing Firebase destination or project");
        try
        {
            var accessToken = await credential.CreateScoped("https://www.googleapis.com/auth/firebase.messaging").UnderlyingCredential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
            using var message = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(projectId)}/messages:send");
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            message.Content = JsonContent.Create(new
            {
                message = createMessage?.Invoke(request, token) ?? new
                {
                    token,
                    notification = new
                    {
                        title = request.Notification.Title,
                        body = request.Notification.Message
                    }
                }
            });
            using var response = await client.SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound && onUnregistered != null)
            {
                bool unregistered = false;
                try
                {
                    using var body = await System.Text.Json.JsonDocument.ParseAsync(
                        await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                    var root = body.RootElement;
                    unregistered = root.ValueKind == System.Text.Json.JsonValueKind.Object &&
                        root.TryGetProperty("error", out var error) && error.ValueKind == System.Text.Json.JsonValueKind.Object &&
                        error.TryGetProperty("details", out var details) && details.ValueKind == System.Text.Json.JsonValueKind.Array &&
                        details.EnumerateArray().Any(detail => detail.ValueKind == System.Text.Json.JsonValueKind.Object &&
                            detail.TryGetProperty("errorCode", out var code) && code.ValueKind == System.Text.Json.JsonValueKind.String &&
                            code.GetString() == "UNREGISTERED");
                }
                catch (System.Text.Json.JsonException) { /* A generic 404 cannot prove token expiry. */ }
                if (unregistered)
                    await onUnregistered(token, cancellationToken);
            }
            return HttpResult.Map(response);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return DeliveryResult.Retry("Firebase request timed out"); }
        catch (HttpRequestException) { return DeliveryResult.Retry("Firebase transport failed"); }
    }
}
