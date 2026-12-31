# Skopka.Abstraction.Notifications.Webhook

.NET 10 channel implementing `INotificationChannel`.

`new WebhookChannel(httpClient, resolveEndpoint)` POSTs the `DeliveryRequest` JSON to a per-user HTTPS URI. Supply an HttpClient with redirects disabled. The resolver must allowlist trusted hosts and network destinations; HTTPS validation alone does not prevent SSRF or DNS rebinding. Authenticate requests in the configured HTTP handler. A successful response means acceptance only.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
