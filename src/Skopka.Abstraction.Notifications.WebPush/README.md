# Skopka.Abstraction.Notifications.WebPush

.NET 10 channel implementing `INotificationChannel`.

`new WebPushChannel(pushServiceClient, vapidAuthentication, resolveSubscription)` encrypts a JSON notification using Lib.Net.Http.WebPush and VAPID. Store subscription keys and VAPID private key securely. Disable redirects and restrict subscriptions and network egress to trusted push service destinations; HTTPS alone does not prevent SSRF.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

Use the optional `createMessage` factory to keep an existing service worker payload, TTL and Topic. The optional `onExpired` callback runs only for HTTP 404 and 410 with the resolved subscription and status. Revoke only the matching subscription. Callback errors propagate to the dispatcher.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
