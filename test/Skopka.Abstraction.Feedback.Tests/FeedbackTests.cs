using Skopka.Abstraction.Feedback;
using Skopka.Abstraction.OperationResult;
public class FeedbackTests
{
    [Fact]
    public async Task Busy_tracks_overlapping_operations()
    {
        var runner = new FeedbackRunner();
        var release = new TaskCompletionSource();
        var first = runner.RunAsync("a", async _ => { await release.Task; return OperationResultFactory.Success(); }, x => x);
        var second = runner.RunAsync("b", async _ => { await release.Task; return OperationResultFactory.Success(); }, x => x);
        Assert.True(runner.IsBusy);
        release.SetResult();
        await Task.WhenAll(first, second);
        Assert.False(runner.IsBusy);
    }
    [Fact]
    public async Task Failure_uses_localized_code_not_error_message()
    {
        var runner = new FeedbackRunner();
        FeedbackMessage? seen = null;
        runner.Message += m => seen = m;
        await runner.RunAsync("a", _ => Task.FromResult(OperationResultFactory.Fail(new Error("safe", "secret"))), code => "localized:" + code);
        Assert.Equal("localized:safe", seen!.Text);
    }
    [Fact]
    public async Task Dedup_shares_work_and_allows_next_run()
    {
        var runner = new FeedbackRunner();
        var release = new TaskCompletionSource();
        var calls = 0;
        async Task<Skopka.Abstraction.OperationResult.OperationResult> Work(CancellationToken _)
        {
            Interlocked.Increment(ref calls);
            await release.Task;
            return OperationResultFactory.Success();
        }
        var a = runner.RunAsync("key", Work, x => x, ConcurrencyMode.Deduplicate);
        var b = runner.RunAsync("key", Work, x => x, ConcurrencyMode.Deduplicate);
        Assert.Equal(1, calls);
        release.SetResult();
        await Task.WhenAll(a, b);
        await runner.RunAsync("key", Work, x => x, ConcurrencyMode.Deduplicate);
        Assert.Equal(2, calls);
    }
    [Fact]
    public async Task Queue_serializes_same_key()
    {
        var runner = new FeedbackRunner();
        var release = new TaskCompletionSource();
        var calls = 0;
        async Task<Skopka.Abstraction.OperationResult.OperationResult> Work(CancellationToken _)
        {
            Interlocked.Increment(ref calls);
            await release.Task;
            return OperationResultFactory.Success();
        }
        var a = runner.RunAsync("key", Work, x => x, ConcurrencyMode.Queue);
        var b = runner.RunAsync("key", Work, x => x, ConcurrencyMode.Queue);
        Assert.Equal(1, calls);
        release.SetResult();
        await Task.WhenAll(a, b);
        Assert.Equal(2, calls);
    }
    [Fact]
    public async Task Retry_and_confirmation_are_explicit()
    {
        var runner = new FeedbackRunner();
        var calls = 0;
        await runner.RunAsync("key", _ => Task.FromResult(++calls == 1 ? OperationResultFactory.Fail(new Error("x", "x")) : OperationResultFactory.Success()), x => x, attempts: 2);
        Assert.Equal(2, calls);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync("key", _ => throw new Exception(), x => x, confirm: _ => Task.FromResult(false)));
        Assert.False(runner.IsBusy);
    }
    [Fact]
    public async Task Cancellation_cleans_up_busy_state()
    {
        var runner = new FeedbackRunner();
        using var cts = new CancellationTokenSource();
        var run = runner.RunAsync("key", async ct => { await Task.Delay(Timeout.Infinite, ct); return OperationResultFactory.Success(); }, x => x, cancellationToken: cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.False(runner.IsBusy);
    }
    [Fact]
    public void Progress_is_validated_and_forwarded()
    {
        var runner = new FeedbackRunner();
        FeedbackProgress? seen = null;
        runner.Progress += value => seen = value;
        runner.ReportProgress("key", .5, "Half");
        Assert.Equal(.5, seen!.Fraction);
        Assert.Throws<ArgumentOutOfRangeException>(() => runner.ReportProgress("key", double.NaN));
    }
    [Fact]
    public void Direct_messages_and_result_use_safe_text()
    {
        var runner = new FeedbackRunner();
        var messages = new List<FeedbackMessage>();
        runner.Message += messages.Add;
        runner.Info("hello");
        runner.Success("done");
        runner.Warning("careful");
        runner.Error("failed");
        runner.Show(OperationResultFactory.Fail(new Error("code", "secret")), code => "translated:" + code);
        Assert.Equal(new[] { FeedbackStatus.Information, FeedbackStatus.Success, FeedbackStatus.Warning, FeedbackStatus.Error, FeedbackStatus.Error }, messages.Select(x => x.Status));
        Assert.Equal("translated:code", messages[^1].Text);
    }
    [Fact]
    public async Task Cancelling_queued_call_does_not_block_following_calls()
    {
        var runner = new FeedbackRunner();
        var release = new TaskCompletionSource();
        using var cts = new CancellationTokenSource();
        var first = runner.RunAsync("key", async _ => { await release.Task; return OperationResultFactory.Success(); }, x => x, ConcurrencyMode.Queue);
        var cancelled = runner.RunAsync("key", _ => Task.FromResult(OperationResultFactory.Success()), x => x, ConcurrencyMode.Queue, cancellationToken: cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        release.SetResult();
        await first;
        await runner.RunAsync("key", _ => Task.FromResult(OperationResultFactory.Success()), x => x, ConcurrencyMode.Queue);
    }
}
