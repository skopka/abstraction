# Notifications SignalR

Call `AddSkopkaNotificationSignalR()` and `MapSkopkaNotificationHub()`, and configure authentication and authorization. Connections are assigned to a group derived from the authenticated name identifier claim. Use unique stable user IDs across tenants. The server sends only `notificationsChanged`, without notification contents. Clients refresh their authenticated inbox after receiving it. Authentication and authorization remain the host application's responsibility.

Subscribe before connecting. The hub requests a refresh once after group membership is established, including on reconnect, so the first HTTP read cannot race a subscription.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
