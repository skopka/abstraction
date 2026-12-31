using System.Collections.Concurrent;
using Result = Skopka.Abstraction.OperationResult.OperationResult;

namespace Skopka.Abstraction.Feedback;

/// <summary>Presentation-safe feedback, whose message comes from the caller's localization function.</summary>
public sealed record FeedbackMessage(string Code, string Text, FeedbackStatus Status);
/// <summary>Progress for one operation. Fraction is between zero and one, or null when indeterminate.</summary>
public sealed record FeedbackProgress(string Key, double? Fraction, string? Text = null);
/// <summary>Visual importance of a feedback message.</summary>
public enum FeedbackStatus
{
    /// <summary>Neutral message.</summary>
    Information,
    /// <summary>Completed operation.</summary>
    Success,
    /// <summary>Action may be required.</summary>
    Warning,
    /// <summary>Failed operation.</summary>
    Error
}
/// <summary>Handling of simultaneous operations with the same key.</summary>
public enum ConcurrencyMode
{
    /// <summary>Start independent operations immediately.</summary>
    Allow,
    /// <summary>Execute at most one operation at a time for the same key.</summary>
    Queue,
    /// <summary>Share the first active operation for this key.</summary>
    Deduplicate
}

/// <summary>Runs operations and tracks all concurrent work. Exceptions never become user-visible text.</summary>
public sealed class FeedbackRunner
{
    private int _busy;
    private sealed class QueueEntry
    {
        public readonly SemaphoreSlim Gate = new(1, 1); public int Users;
    }
    private readonly Dictionary<string, QueueEntry> _queues = new();
    private readonly object _queueLock = new();
    private readonly ConcurrentDictionary<string, Lazy<Task<Result>>> _inflight = new();
    /// <summary>Whether at least one operation is executing.</summary>
    public bool IsBusy => Volatile.Read(ref _busy) != 0;
    /// <summary>Raised when the number of executing operations changes.</summary>
    public event Action? Changed;
    /// <summary>Raised with localized, presentation-safe messages.</summary>
    public event Action<FeedbackMessage>? Message;
    /// <summary>Reports caller-supplied, presentation-safe progress.</summary>
    public event Action<FeedbackProgress>? Progress;
    /// <summary>Publish progress from an operation; text should already be localized.</summary>
    public void ReportProgress(string key, double? fraction, string? text = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (fraction is double value && (!double.IsFinite(value) || value < 0 || value > 1))
            throw new ArgumentOutOfRangeException(nameof(fraction));
        Raise(Progress, new FeedbackProgress(key, fraction, text));
    }
    // A broken view must not block other subscribers or change an operation's outcome.
    private void Notify()
    {
        foreach (var listener in Delegate.EnumerateInvocationList(Changed))
            try
            {
                listener();
            }
            catch (Exception) { }
    }
    private static void Raise<T>(Action<T>? handlers, T value)
    {
        foreach (var listener in Delegate.EnumerateInvocationList(handlers))
            try
            {
                listener(value);
            }
            catch (Exception) { }
    }
    private void Publish(FeedbackMessage message) => Raise(Message, message);

    /// <summary>Publishes a message supplied and localized by the caller.</summary>
    public void Show(string text, FeedbackStatus status = FeedbackStatus.Information, string code = "") => Publish(new(code, text, status));
    /// <summary>Publishes a success message.</summary>
    public void Success(string text) => Show(text, FeedbackStatus.Success);
    /// <summary>Publishes a warning message.</summary>
    public void Warning(string text) => Show(text, FeedbackStatus.Warning);
    /// <summary>Publishes an error message.</summary>
    public void Error(string text) => Show(text, FeedbackStatus.Error);
    /// <summary>Publishes an informational message.</summary>
    public void Info(string text) => Show(text);
    /// <summary>Publishes a localized success or one localized message per failure code.</summary>
    public void Show(Result result, Func<string, string> localize)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(localize);
        if (result.IsSuccess)
            Publish(new("success", localize("success"), FeedbackStatus.Success));
        else if (result.Errors.Count == 0)
            Error(localize("error"));
        else
            foreach (var error in result.Errors)
                Publish(new(error.Code, localize(error.Code), FeedbackStatus.Error));
    }
    /// <summary>Executes an operation and publishes its result.</summary>
    public Task<Result> ExecuteAsync(string key, Func<CancellationToken, Task<Result>> operation,
        Func<string, string> localize, ConcurrencyMode mode = ConcurrencyMode.Allow, int attempts = 1,
        Func<CancellationToken, Task<bool>>? confirm = null, CancellationToken cancellationToken = default) =>
        RunAsync(key, operation, localize, mode, attempts, confirm, cancellationToken);

    /// <summary>Executes an operation; attempts includes the first call. Cancellation is propagated.</summary>
    /// <remarks>Deduplicated calls share the first caller's operation, options, and cancellation token. Later callers can cancel their own wait. Events run on the calling thread.</remarks>
    public Task<Result> RunAsync(string key, Func<CancellationToken, Task<Result>> operation,
        Func<string, string> localize, ConcurrencyMode mode = ConcurrencyMode.Allow, int attempts = 1,
        Func<CancellationToken, Task<bool>>? confirm = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(localize);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        cancellationToken.ThrowIfCancellationRequested();
        if (mode != ConcurrencyMode.Deduplicate)
            return Execute();
        var lazy = _inflight.GetOrAdd(key, _ => new Lazy<Task<Result>>(Execute, LazyThreadSafetyMode.ExecutionAndPublication));
        var shared = lazy.Value;
        _ = shared.ContinueWith(_ => _inflight.TryRemove(new KeyValuePair<string, Lazy<Task<Result>>>(key, lazy)),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return AwaitShared();
        async Task<Result> AwaitShared()
        {
            try
            {
                return await shared.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            finally { if (shared.IsCompleted) _inflight.TryRemove(new KeyValuePair<string, Lazy<Task<Result>>>(key, lazy)); }
        }
        async Task<Result> Execute()
        {
            QueueEntry? entry = null;
            if (mode == ConcurrencyMode.Queue)
            {
                lock (_queueLock)
                {
                    if (!_queues.TryGetValue(key, out entry))
                        _queues.Add(key, entry = new());
                    entry.Users++;
                }
                try
                {
                    await entry.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch { ReleaseQueue(entry, false); throw; }
            }
            Interlocked.Increment(ref _busy);
            Notify();
            try
            {
                if (confirm != null && !await confirm(cancellationToken).ConfigureAwait(false))
                    throw new OperationCanceledException(cancellationToken);
                for (var i = 0; ; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Result result;
                    try
                    {
                        result = await operation(cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch when (i + 1 < attempts) { continue; }
                    catch { Publish(new("error", localize("error"), FeedbackStatus.Error)); throw; }
                    if (result.IsSuccess)
                    {
                        Show(result, localize);
                        return result;
                    }
                    if (i + 1 < attempts)
                        continue;
                    Show(result, localize);
                    return result;
                }
            }
            finally { Interlocked.Decrement(ref _busy); Notify(); if (entry is not null) ReleaseQueue(entry, true); }
        }
        void ReleaseQueue(QueueEntry entry, bool held)
        {
            lock (_queueLock)
            {
                if (held)
                    entry.Gate.Release();
                if (--entry.Users == 0)
                {
                    _queues.Remove(key);
                    entry.Gate.Dispose();
                }
            }
        }
    }
}
