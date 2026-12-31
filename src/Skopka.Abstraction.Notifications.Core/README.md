# Skopka.Abstraction.Notifications.Core

A .NET 10 inbox and delivery scheduler with no database or network dependency.

```csharp
using Skopka.Abstraction.Notifications;

var store = new InMemoryNotificationStore();
var center = new NotificationCenter(store);
var item = await center.SendAsync("alice", "New reply", "Open the thread",
    new NotificationOptions(Link: "/threads/42", GroupKey: "Support"));
Console.WriteLine((await center.ListAsync("alice")).UnreadCount);
await center.MarkReadAsync("alice", item.Id);
```

Always authorize the recipient in the host. Use a globally unique account ID.
The default is inbox only. Set Channels to transport names such as `email`
and call `new NotificationDispatcher(store, channels).DispatchAsync()` periodically.
The memory store is non-durable. Use Notifications.EntityFrameworkCore for persistence.
Deliveries are at least once. See the repository guide for retry, schedule and opt-out semantics.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
