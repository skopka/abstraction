# Skopka.Abstraction.Notifications.Windows

.NET 10 channel implementing `INotificationChannel`.

`new WindowsChannel(applicationId, localUserId)` shows a toast in the current interactive Windows user session using the Windows Runtime (target `net10.0-windows10.0.19041.0`). The application ID must be registered for toast notifications. The channel is local to the process host; the application must route work to the intended user session. The host must securely bind `localUserId` to the current session; other notification user IDs are rejected. The plain `net10.0` target reports an unsupported result. Windows notification settings must permit toast creation.

A Delivered result indicates provider acceptance, not that a recipient saw the notification. Transient errors produce Retry and permanent provider errors produce Failed. Cancellation is propagated. Retries can produce duplicate notifications; applications should account for this. Destination resolver errors propagate to the caller.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
