using System.Net;
using Skopka.Abstraction.Notifications;
namespace Skopka.Abstraction.Notifications.Email;

using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
/// <summary>SMTP connection and sender settings. Prefer TLS and keep credentials in a secret store.</summary>
public sealed record EmailOptions(string Host, int Port, string From, string? Username = null, string? Password = null, SecureSocketOptions Security = SecureSocketOptions.StartTls);
/// <summary>Sends plain text through SMTP with a user-specific mailbox resolver.</summary>
public sealed class EmailChannel(EmailOptions options, Func<string, CancellationToken, Task<string?>> resolve, Func<EmailOptions, MimeMessage, CancellationToken, Task>? transport = null) : INotificationChannel
{
    public string Name => "email";
    public async Task<DeliveryResult> SendAsync(DeliveryRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var address = await resolve(request.Notification.UserId, cancellationToken);
        if (string.IsNullOrWhiteSpace(address) || !MailboxAddress.TryParse(address, out var to) || !MailboxAddress.TryParse(options.From, out var from))
            return DeliveryResult.Failed("Invalid email address");
        var mail = new MimeMessage();
        mail.From.Add(from);
        mail.To.Add(to);
        mail.Subject = request.Notification.Title;
        mail.Body = new TextPart("plain") { Text = request.Notification.Message };
        try
        {
            await (transport ?? SendSmtpAsync)(options, mail, cancellationToken);
            return DeliveryResult.Delivered();
        }
        catch (MailKit.Net.Smtp.SmtpCommandException e) { var code = (int)e.StatusCode; return code >= 400 && code < 500 ? DeliveryResult.Retry($"SMTP returned {code}") : DeliveryResult.Failed($"SMTP returned {code}"); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return DeliveryResult.Retry("SMTP timed out"); }
        catch (IOException) { return DeliveryResult.Retry("SMTP transport failed"); }
        catch (System.Net.Sockets.SocketException) { return DeliveryResult.Retry("SMTP transport failed"); }
        catch (MailKit.Security.AuthenticationException) { return DeliveryResult.Failed("SMTP authentication failed"); }
    }
    private static async Task SendSmtpAsync(EmailOptions options, MimeMessage mail, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient();
        await client.ConnectAsync(options.Host, options.Port, options.Security, cancellationToken);
        if (!string.IsNullOrEmpty(options.Username))
            await client.AuthenticateAsync(options.Username, options.Password ?? "", cancellationToken);
        await client.SendAsync(mail, cancellationToken);
    }
}
