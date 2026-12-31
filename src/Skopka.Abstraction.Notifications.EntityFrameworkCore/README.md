# Skopka.Abstraction.Notifications.EntityFrameworkCore

.NET 10 relational inbox, preferences and outbox for Notifications.Core.
Reference your EF Core 10 relational provider separately. Example using Microsoft.EntityFrameworkCore.Sqlite 10.0.16:

```csharp
using Microsoft.EntityFrameworkCore;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.EntityFrameworkCore;

var options = new DbContextOptionsBuilder<NotificationDbContext>()
    .UseSqlite("Data Source=notifications.db;Foreign Keys=True").Options;
await using var db = new NotificationDbContext(options);
await db.Database.EnsureCreatedAsync();
var store = new EfNotificationStore(options);
var center = new NotificationCenter(store);
await center.SendAsync("alice", "Welcome", "You can now receive notifications");
```

Use a dedicated database and provider-managed migrations in deployed environments.
EnsureCreated is only for a new, empty demonstration database. For dependency
injection register AddDbContext&lt;NotificationDbContext&gt; and AddScoped&lt;INotificationStore, EfNotificationStore&gt;
before AddSkopkaNotifications. Each enqueue transaction covers one notification
and all of its channel jobs. It does not enlist the caller's business transaction.
Include all three tables in retention, backup and user-removal policies.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
