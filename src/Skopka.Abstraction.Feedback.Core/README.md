# Skopka.Abstraction.Feedback.Core

Provides a framework-independent `FeedbackRunner` for operations returning `Skopka.Abstraction.OperationResult.OperationResult`. It tracks concurrent activity, publishes localized messages, reports progress, supports optional confirmation and retries, and offers allow, per-key queue, and per-key deduplication policies.

```csharp
var runner = new FeedbackRunner();
runner.Changed += () => Console.WriteLine(runner.IsBusy);
runner.Message += message => Console.WriteLine(message.Text);
runner.Progress += progress => Console.WriteLine(progress.Fraction);
var result = await runner.RunAsync("save", async ct => {
    runner.ReportProgress("save", 0.5, "Half done");
    return await SaveAsync(ct); // returns OperationResult
}, code => translations[code], ConcurrencyMode.Deduplicate,
    cancellationToken: cancellationToken);
```

Import `Skopka.Abstraction.Feedback`. Supply a localization function for `success`, `error`, and each application error code; error messages and details are never displayed by this library. Exceptions are rethrown after a generic localized error event. Events execute on the calling thread, and consumers must marshal updates to the UI thread. `Fraction` is 0–1 or null for indeterminate progress. Progress text is supplied by the caller and must be safe and localized.

Use `Info`, `Success`, `Warning`, `Error`, or `Show(text, status)` to publish already-localized messages independently of operations. `Show(result, localize)` displays localized codes from an existing result. `ExecuteAsync` is an alias for `RunAsync`.

`attempts` defaults to one and includes the initial attempt. Both failure results and exceptions are retried; enable retries only for safe-to-repeat operations. Cancellation is not retried. A confirmation callback returning false cancels the call with `OperationCanceledException`. `Queue` serializes calls sharing a key; waiting calls can cancel. `Deduplicate` shares the first caller's operation, options, and cancellation token. Later callers can cancel their own wait, but cannot cancel the underlying work; the first caller's token can cancel the shared work. Queue entries are released after their final user. Dispose or unsubscribe UI observers when no longer needed.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
