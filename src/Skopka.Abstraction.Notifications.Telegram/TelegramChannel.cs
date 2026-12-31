using System.Net;
using Skopka.Abstraction.Notifications.Channels.Internal;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.Telegram;

using System.Net.Http.Json;
/// <summary>Sends plain text with the Telegram Bot API. Use a client with redirects disabled.</summary>
public sealed class TelegramChannel(HttpClient client, string botToken, Func<string, CancellationToken, Task<string?>> resolve) : INotificationChannel
{
    public string Name => "telegram";
    public async Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var chat = await resolve(request.Notification.UserId, cancellationToken);
        if (string.IsNullOrWhiteSpace(chat))
            return DeliveryResult.Failed("No Telegram destination");
        if (string.IsNullOrWhiteSpace(botToken) || botToken.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is ':' or '_' or '-')))
            return DeliveryResult.Failed("Invalid bot token");
        try
        {
            using var response = await client.PostAsJsonAsync($"https://api.telegram.org/bot{botToken}/sendMessage", new
            {
                chat_id = chat,
                text = request.Notification.Title + "\n" + request.Notification.Message
            }, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return HttpResult.Map(response);
            using var body = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return body.RootElement.TryGetProperty("ok", out var ok) && ok.ValueKind == System.Text.Json.JsonValueKind.True ? DeliveryResult.Delivered() : DeliveryResult.Failed("Telegram rejected the request");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return DeliveryResult.Retry("Telegram request timed out"); }
        catch (HttpRequestException) { return DeliveryResult.Retry("Telegram transport failed"); }
        catch (System.Text.Json.JsonException) { return DeliveryResult.Retry("Invalid Telegram response"); }
    }
}
