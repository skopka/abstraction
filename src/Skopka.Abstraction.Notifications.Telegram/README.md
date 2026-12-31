# Skopka.Abstraction.Notifications.Telegram

.NET 10 channel implementing `INotificationChannel`.

`new TelegramChannel(httpClient, botToken, resolveChatId)` sends title and message as plain text with the Telegram Bot API. Provide a bot token from a secret store and disable redirects on the HttpClient. Never log the request URI, which contains the token.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
