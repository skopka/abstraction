# Feedback and Notifications

Version `0.3.1` for .NET 10, Apache 2.0. Install the core library with `dotnet add package Skopka.Abstraction --version 0.3.1`. The source build instructions below use a local feed.

**Feedback** belongs to an action and disappears with the view. **Notifications**
stores an event for an authorized recipient. A save can show a brief success
without writing to the inbox. An account change can also create a separate security event.

## Build and run locally

Run at repository root with the SDK from global.json. The demo references all 19 NuGet packages.
It checks the packed components and uses a loopback-only server with synthetic data.
Its fixed demo identity must never be deployed.

```sh
dotnet restore
dotnet test -c Release
dotnet pack -c Release -p:Version=0.3.1 -o artifacts/nuget
dotnet restore samples/LocalDemo --source artifacts/nuget --source https://api.nuget.org/v3/index.json
dotnet run --no-restore --project samples/LocalDemo -- --check
dotnet run --no-restore --project samples/LocalDemo
```

For a smaller consumer use the two core packages or the meta-package.
A complete console example is in [samples/Console](../samples/Console/Program.cs).

```csharp
using Skopka.Abstraction.Feedback;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.OperationResult;

var feedback = new FeedbackRunner();
feedback.Message += item => Console.WriteLine(item.Text);
await feedback.ExecuteAsync("settings",
    ct => Task.FromResult(OperationResultFactory.Success()),
    code => code == "success" ? "Saved" : "Could not save",
    ConcurrencyMode.Deduplicate);

var store = new InMemoryNotificationStore();
var inbox = new NotificationCenter(store);
var item = await inbox.SendAsync("alice", "New reply", "Open the thread",
    new NotificationOptions(Link: "/threads/42", SpaceId: "home", GroupKey: "Support"));
Console.WriteLine((await inbox.ListAsync("alice")).UnreadCount);
await inbox.MarkReadAsync("alice", item.Id);
Console.WriteLine((await inbox.ListAsync("alice")).UnreadCount);
```

## Feedback

| Package | Responsibility |
| --- | --- |
| Skopka.Abstraction.Feedback.Core | Runner, queue, progress, OperationResult mapping |
| Skopka.Abstraction.Feedback.Web | JavaScript module and stylesheet served as static web assets |
| Skopka.Abstraction.Feedback.Blazor | Interactive FeedbackHost and FeedbackIndicator |
| Skopka.Abstraction.Feedback.Maui | Native ContentView and ActivityIndicator |
| @skopka/feedback-react | React 18+ hook, plain module and TypeScript definitions |

Create a runner per window or circuit. Never share it among users. Call `Success`,
`Info`, `Warning`, `Error` or `Show(result, localize)` for known outcomes.
The localizer receives codes only. Supply a fallback for unknown codes. Avoid
passing exception text, user secrets or provider diagnostics to the UI.
`ReportProgress(key, 0.5, "Halfway")` accepts a fraction or null for unknown duration.
The .NET host displays the latest progress while work is active. The queue
coalesces adjacent duplicates, holds 32 pending entries, and drops the oldest pending
entry on overflow. Errors stay until dismissed. Other messages default to six seconds.

`ExecuteAsync` and `RunAsync` accept a confirmation callback and a cancellation token.
A declined confirmation throws OperationCanceledException. Exceptions propagate after
a localized failure. One attempt is the default. Increase attempts only for idempotent
operations. `Allow` permits parallel work, `Queue` serializes calls per key and
`Deduplicate` shares the first caller's operation and token. Other callers can cancel
their own wait. Scope keys to the resource and operation.

In interactive Blazor render `<FeedbackHost Runner="@runner" BusyText="Saving…" CloseText="Close" />`
and include the application's scoped CSS bundle. In MAUI attach
`new Skopka.Abstraction.Feedback.Maui.FeedbackHost(runner)` to a page on the UI thread.
Dispose the host when removing it.

### Browser and React

Serve the Web packages through ASP.NET Core static web assets. Link each stylesheet
next to its JavaScript module. Place the following module in a separate file for CSP.
The host supplies #feedback, #center and a native #settings form.

```js
import {createFeedback, guardForm, trackNavigation} from '/_content/Skopka.Abstraction.Feedback.Web/feedback.js';
import {mountNotifications} from '/_content/Skopka.Abstraction.Notifications.Web/notifications.js';
const ui = createFeedback(document.querySelector('#feedback'), {position:'bottom-end'});
const guard = guardForm(document.querySelector('#settings'), {presenter: ui, loading:'Saving…'});
const stop = trackNavigation(ui);
const center = mountNotifications(document.querySelector('#center'));
// On view removal invoke stop(), guard.dispose(), center.destroy(), ui.dispose().
```

Use `ui.busy(true, "Uploading", .5)` then `ui.busy(false)` for manual progress.
`ui.run("save", save, {success:"Saved",failure:"Could not save",retry:true})`
shares concurrent calls by key, rethrows rejected promises and shows a manual retry button.
The caller handles HTTP error status and cancellation. The native form guard preserves
browser validation, submitter values and CSRF fields. For SPA submissions call reset()
on completion. Server-side idempotency remains necessary. Position options include
top-start, top-end, bottom-start, bottom-end and inline. CSS properties use the prefixes
`--sk-feedback-` and `--sk-notifications-`. Use the host label options for translations.

Build the React tarball with `npm ci` and `npm pack` inside web/feedback.
See the [hook example](../web/feedback/README.md). React and its renderer are provided by the app.

## Inbox and delivery

| Package | Responsibility |
| --- | --- |
| Skopka.Abstraction.Notifications.Core | Memory store, inbox, preferences, delivery queue and dispatcher |
| Skopka.Abstraction.Notifications.EntityFrameworkCore | Relational store and outbox for EF Core 10 |
| Skopka.Abstraction.Notifications.AspNetCore | Authorization, CSRF, HTTP routes, optional hosted dispatcher |
| Skopka.Abstraction.Notifications.SignalR | Authenticated per-user refresh events |
| Skopka.Abstraction.Notifications.Web | Bell, unread count, grouping, filters and settings |
| Skopka.Abstraction.Notifications.Webhook | webhook · HTTPS JSON for a trusted destination |
| Skopka.Abstraction.Notifications.Email | email · MailKit SMTP with STARTTLS by default |
| Skopka.Abstraction.Notifications.Telegram | telegram · Bot API plain text |
| Skopka.Abstraction.Notifications.Firebase | firebase · FCM HTTP v1 and GoogleCredential |
| Skopka.Abstraction.Notifications.WebPush | webpush · encrypted browser subscription using VAPID |
| Skopka.Abstraction.Notifications.Windows | windows · WinRT for the current desktop user |

### Integration with ASP.NET Core

The following host fragment assumes authentication, authorization, a connection string
and an installed Microsoft.EntityFrameworkCore.Sqlite 10.0.16 provider. See each
package README for constructors and the local sample for complete startup code.

```csharp
using Microsoft.EntityFrameworkCore;
using Skopka.Abstraction.Notifications;
using Skopka.Abstraction.Notifications.AspNetCore;
using Skopka.Abstraction.Notifications.EntityFrameworkCore;
using Skopka.Abstraction.Notifications.SignalR;

builder.Services.AddDbContext<NotificationDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddScoped<INotificationStore, EfNotificationStore>();
builder.Services.AddSkopkaNotifications();
builder.Services.AddSkopkaNotificationSignalR();
builder.Services.AddSkopkaNotificationDispatcher();
// Register one INotificationChannel for each enabled transport before Build().
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapSkopkaNotifications();
app.MapSkopkaNotificationHub();
```

Use a dedicated database with host-managed migrations. For a new empty local database
only, use Database.EnsureCreatedAsync. Enable foreign keys. A single transaction
inserts the event and all jobs, independent of the application's own transaction.
If a separate business transaction is retried, supply its stable event GUID through
NotificationOptions.Id. While the event exists, reusing that ID with the same event
returns the original without adding jobs. Reusing an ID with different content or owner
is rejected. The first routing and schedule win. Deletion also removes the deduplication
record. A job already sent cannot be recalled.

### HTTP API and authorization

The default base is `/notifications`. Configure a globally unique, immutable
ClaimTypes.NameIdentifier across tenants. The server derives the recipient from
this claim. SpaceId is grouping metadata. Check workspace access before enqueueing
and again when opening linked resources. Use only root-relative links.
The authenticated API has no arbitrary-recipient send operation.

| Method and suffix | Behavior |
| --- | --- |
| GET / | Page by offset, limit (1–100, default 30), unreadOnly. Includes unreadCount and total |
| GET /token | Obtain anti-forgery cookie and request token |
| POST /{id}/read | First read returns 204, missing or already read returns 404 |
| POST /read-all | Mark all, return affected count |
| DELETE /{id} | Remove the event and outstanding work |
| GET /preferences | Fetch per-user delivery settings |
| PUT /preferences | Replace settings with JSON, invalid input returns 400 |

Mutations require the matching cookie and RequestVerificationToken header. Serve via
HTTPS, retain same-origin policy and avoid shared caching, including auth middleware errors.
Pass a configured SignalR connection to mountNotifications. Subscribe before starting
the connection. On first connect, reconnect and committed changes, notificationsChanged
tells only that user to refresh. SignalR carries no event content. When scaling out,
configure a suitable SignalR backplane. Without SignalR, opening the panel or calling
refresh reloads it. Grouping by space and group key is within the current page.

### Scheduling, reliability and privacy

No external delivery occurs by default. Choose channel names in NotificationOptions.Channels.
Resolve each destination from trusted application data. A minimal routing example follows.

```csharp
await inbox.SetPreferencesAsync("alice", new NotificationPreferences(
    QuietStart: new TimeOnly(22, 0), QuietEnd: new TimeOnly(8, 0), TimeZoneId: "Europe/Moscow"));
var scheduled = await inbox.SendAsync("alice", "Reminder", "Review today's tasks",
    new NotificationOptions(["email"], DeliverAfter: DateTimeOffset.UtcNow.AddMinutes(5)));
var status = await inbox.DeliveriesAsync("alice", scheduled.Id);
```

The inbox is populated immediately. DeliverAfter controls external sending. Current
preferences are rechecked when claiming each job. Muted categories or disabled channels
suppress delivery, including urgent messages. Urgent bypasses quiet hours only.
The hosted worker polls every ten seconds. Alternatively call DispatchAsync yourself.
Defaults are 50 jobs per pass, 30 seconds per attempt, five attempts, ten seconds initial
backoff and exponential growth up to one day. A longer Retry-After wins. Missing channels
are permanent failures. Inspect DeliveriesAsync for terminal states and next attempt.

Delivery is at least once. Leases expire after the configured timeout plus 60 seconds.
Pass the stable DeliveryId to idempotent downstream services. Cancellation and crashes
can leave a job reserved until expiry. Providers must honor cancellation. A successful
handoff does not prove that the recipient read it. The memory store loses state at restart.
Set retention limits, remove delivery records with the account and protect the backing
store and backups. Never log tokens or message bodies. Disable redirects on provider
HTTP clients. Enforce destination allowlists and network egress controls for webhook
and browser subscriptions. HTTPS by itself does not establish a trusted destination.
Keep mail credentials, VAPID keys and service credentials outside source control.
For Windows target net10.0-windows10.0.19041.0 and register the application ID.
The portable target returns a failed result instead of displaying a desktop message.

## Migration and verification

Existing Data, OperationResult and Serialization consumers need no source changes.
The meta-package now references the two Core modules. Consumers needing a minimal
dependency tree may reference the original packages directly. No UI, EF, SMTP or
provider package is installed by the meta-package. No data migration is automated.

For browser tests run npm ci and npx playwright install chromium in web/feedback.
Set SKOPKA_BROWSER_TESTS=1 and NODE_PATH to that directory’s node_modules before
dotnet test. Run npm test in web/feedback. Run dotnet publish samples/LocalDemo
-c Release -o artifacts/site after restoring from the feed, then
`node samples/LocalDemo/check.cjs`. The latter starts and stops its own loopback server.
No provider credentials are needed.

## Browser and React from NuGet

Install `dotnet add package Skopka.Abstraction.Feedback.Web --version 0.3.1`. The package serves `feedback.js`, `feedback.css` and the React entry point `index.js` under `/_content/Skopka.Abstraction.Feedback.Web/`. A React host must resolve the bare `react` import using its existing bundler or import map. React itself is a peer dependency. The NuGet package also contains the complete adapter with TypeScript declarations in `react/`. Plain JavaScript needs neither React nor npm.

In a standalone frontend use `npm install https://github.com/skopka/abstraction/releases/download/v0.3.1/skopka-feedback-react-0.3.1.tgz`.

With an existing MAUI view model, bind `FeedbackIndicator.IsBusy` directly. The parameterless constructor supports XAML. The web inbox now waits for saved preferences before accepting input and preserves the confirmation across inbox refreshes.

The [WebAssembly sample](../samples/BrowserWasm/App.razor) uses the Blazor adapter and both web libraries without a server runtime. Run `dotnet run --project samples/BrowserWasm` with the matching packages available.
