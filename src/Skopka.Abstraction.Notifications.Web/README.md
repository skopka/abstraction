# Notifications Web

Serve Razor static web assets and import `/_content/Skopka.Abstraction.Notifications.Web/notifications.js`; include the adjacent `notifications.css`. Call `mountNotifications(element, { baseUrl, text, connection, pageSize })`. `text` overrides visible labels; `connection` is an optional configured SignalR connection. Call `destroy()` when removing the component. Customize CSS classes and `--sk-notifications-background`, `--sk-notifications-color`, and `--sk-notifications-border`. The component calls the authenticated JSON API and keeps notification content in text nodes. The API can also be used without JavaScript.

The preferences form edits channel and category lists, quiet hours, and an IANA or platform-supported time zone. Override every label through the corresponding keys in `text` (see the module defaults). The panel closes with Escape and returns focus to the bell. Supply a connected SignalR client as `connection`; the host starts and stops that connection. `destroy()` removes the component and detaches its listener. Groups reflect `groupKey` within each page. The host can override the CSS classes and properties to match its design.

The unread-only filter resets pagination. Dates use the browser locale or the optional `locale` setting. Only same-origin local links are rendered; priority labels and all other labels can be localized via `text`. The panel supports narrow screens and `--sk-notifications-focus` overrides its focus outline. Failed reads clear displayed inbox data; host applications should still handle reauthentication.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
