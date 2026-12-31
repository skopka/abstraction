# Skopka.Abstraction.Notifications.Firebase

.NET 10 channel implementing `INotificationChannel`.

`new FirebaseChannel(httpClient, projectId, credential, resolveDeviceToken)` sends an FCM HTTP v1 notification using `GoogleCredential`. Give the credential Firebase Messaging permission, keep it and device tokens secret, and disable redirects on the HttpClient.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

Use an optional `createMessage` factory to return the inner FCM message including its token, platform options and data. The optional `onUnregistered` callback runs only for a 404 with UNREGISTERED in the FCM details. Retire only that token. Use a separate delivery per device.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
