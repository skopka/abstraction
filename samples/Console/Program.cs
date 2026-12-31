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
