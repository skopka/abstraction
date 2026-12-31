using System.Xml.Linq;
using Skopka.Abstraction.Notifications;
#if WINDOWS
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
#endif
namespace Skopka.Abstraction.Notifications.Windows;
/// <summary>Shows a toast in the current Windows user session only for the configured application user ID.</summary>
/// <param name="applicationId">Registered Windows application user model ID.</param>
/// <param name="localUserId">Application user ID associated with this local user session, compared ordinally.</param>
public sealed class WindowsChannel(string applicationId, string localUserId) : INotificationChannel
{
    /// <inheritdoc />
    public string Name => "windows";
    /// <inheritdoc />
    public Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(localUserId) || !string.Equals(request.Notification.UserId, localUserId, StringComparison.Ordinal))
            return Task.FromResult(DeliveryResult.Failed("Notification user does not match local session"));
        if (string.IsNullOrWhiteSpace(applicationId))
            return Task.FromResult(DeliveryResult.Failed("Missing application ID"));
#if WINDOWS
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041)) return Task.FromResult(DeliveryResult.Failed("Windows 10 version 2004 or later is required"));
        var xml = new XElement("toast", new XElement("visual", new XElement("binding", new XAttribute("template", "ToastGeneric"), new XElement("text", request.Notification.Title), new XElement("text", request.Notification.Message)))).ToString(SaveOptions.DisableFormatting);
        try {
            var document = new XmlDocument(); document.LoadXml(xml);
            ToastNotificationManager.CreateToastNotifier(applicationId).Show(new ToastNotification(document));
            return Task.FromResult(DeliveryResult.Delivered());
        }
        catch (System.Runtime.InteropServices.COMException) { return Task.FromResult(DeliveryResult.Failed("Windows toast failed")); }
#else
        return Task.FromResult(DeliveryResult.Failed("Windows-specific target is required"));
#endif
    }
}
