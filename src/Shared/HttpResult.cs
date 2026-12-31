using System.Net;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.Channels.Internal;

internal static class HttpResult
{
    public static DeliveryResult Map(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return DeliveryResult.Delivered();
        var code = (int)response.StatusCode;
        TimeSpan? delay = response.Headers.RetryAfter?.Delta;
        if (delay is null && response.Headers.RetryAfter?.Date is { } date)
            delay = date > DateTimeOffset.UtcNow ? date - DateTimeOffset.UtcNow : TimeSpan.Zero;
        return code == 408 || code == 429 || code >= 500 ? DeliveryResult.Retry($"Provider returned HTTP {code}", delay) : DeliveryResult.Failed($"Provider returned HTTP {code}");
    }
    public static bool Secure(Uri? uri) => uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo);
}
