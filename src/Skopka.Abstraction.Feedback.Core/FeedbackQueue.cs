namespace Skopka.Abstraction.Feedback;

/// <summary>One UI subscription with a bounded FIFO, coalescing of identical adjacent messages,
/// a dismissible error, and the most recently reported operation progress. Dispose when the view closes.</summary>
public sealed class FeedbackQueue : IDisposable
{
    private readonly FeedbackRunner runner;
    private readonly TimeProvider time;
    private readonly TimeSpan duration;
    private readonly int capacity;
    private readonly object gate = new();
    private readonly Queue<FeedbackMessage> pending = new();
    private ITimer? timer;
    private long revision;
    private bool disposed;
    private FeedbackProgress? progress;
    private FeedbackMessage? current;

    /// <summary>Create one subscription per host. Success, information and warnings default to six seconds.</summary>
    public FeedbackQueue(FeedbackRunner runner, TimeSpan? duration = null, int capacity = 32, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(runner);
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        this.duration = duration ?? TimeSpan.FromSeconds(6);
        if (this.duration <= TimeSpan.Zero || this.duration > TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(duration));
        this.runner = runner;
        this.capacity = capacity;
        time = clock ?? TimeProvider.System;
        runner.Changed += OnActivity;
        runner.Message += OnMessage;
        runner.Progress += OnProgress;
    }

    /// <summary>Raised on the calling thread. Marshal updates to the UI thread.</summary>
    public event Action? Changed;
    /// <summary>Currently displayed message.</summary>
    public FeedbackMessage? Current
    {
        get
        {
            lock (gate)
                return current;
        }
    }
    /// <summary>Latest progress while busy.</summary>
    public FeedbackProgress? Progress
    {
        get
        {
            lock (gate)
                return progress;
        }
    }
    /// <summary>Whether the runner is executing an operation.</summary>
    public bool IsBusy => runner.IsBusy;

    private void OnActivity()
    {
        lock (gate)
        {
            if (disposed)
                return;
            if (!runner.IsBusy)
                progress = null;
        }
        Changed?.Invoke();
    }

    private void OnProgress(FeedbackProgress value)
    {
        lock (gate)
        {
            if (disposed)
                return;
            progress = value;
        }
        Changed?.Invoke();
    }

    private void OnMessage(FeedbackMessage message)
    {
        lock (gate)
        {
            if (disposed || (pending.Count == 0 ? current : pending.Last()) == message)
                return;
            if (pending.Count >= capacity)
                pending.Dequeue();
            pending.Enqueue(message);
            if (current != null)
                return;
            Advance();
        }
        Changed?.Invoke();
    }

    private void Advance()
    {
        long version = ++revision;
        timer?.Dispose();
        timer = null;
        current = pending.TryDequeue(out var next) ? next : null;
        if (current is { Status: not FeedbackStatus.Error })
            timer = time.CreateTimer(_ => Dismiss(version), null, duration, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Dismiss the visible message and advance to the next.</summary>
    public void Dismiss() => Dismiss(null);

    private void Dismiss(long? version)
    {
        lock (gate)
        {
            if (disposed || current == null || version.HasValue && revision != version)
                return;
            Advance();
        }
        Changed?.Invoke();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            runner.Changed -= OnActivity;
            runner.Message -= OnMessage;
            runner.Progress -= OnProgress;
            timer?.Dispose();
            pending.Clear();
            current = null;
            progress = null;
            Changed = null;
        }
    }
}
