# Notifications ASP.NET Core

Register authentication and authorization, then call `services.AddSkopkaNotifications()` and `app.MapSkopkaNotifications()`. A persistent store should be registered before the helper. Optionally add `AddSkopkaNotificationDispatcher()` for a ten-second dispatch loop. Configure authentication and authorization middleware in the host. The authenticated `ClaimTypes.NameIdentifier` identifies the inbox. The endpoints require authorization and writes require ASP.NET Core antiforgery: GET `/notifications/token`, preserve its cookie and send its `token` as `RequestVerificationToken`. List via GET `/notifications/?offset=0&limit=30&unreadOnly=false`; GET/PUT `/preferences`; POST `/{id}/read`, POST `/read-all`, DELETE `/{id}`. Limits are 1–100. These JSON endpoints work without JavaScript. Configure antiforgery headers consistently if changing framework defaults. Protect transport with HTTPS.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
