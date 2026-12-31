# Skopka.Abstraction.Notifications.Email

.NET 10 channel implementing `INotificationChannel`.

`new EmailChannel(options, resolveMailbox)` sends plain text using MailKit SMTP. `EmailOptions` defaults to mandatory STARTTLS; supply host, port, sender and optional credentials from secure configuration. SMTP acceptance does not guarantee delivery.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
