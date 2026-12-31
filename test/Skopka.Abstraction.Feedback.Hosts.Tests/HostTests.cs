using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Skopka.Abstraction.Feedback.Blazor;
using Skopka.Abstraction.OperationResult;
using Xunit;

namespace Skopka.Abstraction.Feedback.Hosts.Tests;

public sealed class HostTests
{
    [Fact]
    public async Task Queue_CoalescesAndAdvances_WithoutRenderingSensitiveDetails()
    {
        var runner = new FeedbackRunner();
        using var queue = new FeedbackQueue(runner);
        for (int i = 0; i < 2; i++)
            await runner.RunAsync("read", _ => Task.FromResult(OperationResultFactory.Fail(new Error("missing", "sensitive"))), _ => "Missing");
        await runner.RunAsync("write", _ => Task.FromResult(OperationResultFactory.Success()), _ => "Saved");
        Assert.Equal("Missing", queue.Current?.Text);
        queue.Dismiss();
        Assert.Equal("Saved", queue.Current?.Text);
        queue.Dismiss();
        Assert.Null(queue.Current);
        queue.Dispose();
        await runner.RunAsync("write", _ => Task.FromResult(OperationResultFactory.Success()), _ => "Saved");
        Assert.Null(queue.Current);
    }

    [Fact]
    public async Task Blazor_RendersProgressAndEncodesText()
    {
        await using var di = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(di, di.GetRequiredService<ILoggerFactory>());
        var runner = new FeedbackRunner();
        var view = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<FeedbackHost>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { ["Runner"] = runner })));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var work = runner.RunAsync("load", async token =>
        {
            runner.ReportProgress("load", 0.25, "Loading");
            await gate.Task.WaitAsync(token);
            return OperationResultFactory.Success();
        }, _ => "<script>unsafe</script>");
        var running = await renderer.Dispatcher.InvokeAsync(view.ToHtmlString);
        Assert.Contains("0.25", running);
        Assert.Contains("Loading", running);
        gate.SetResult();
        await work;
        var html = await renderer.Dispatcher.InvokeAsync(view.ToHtmlString);
        Assert.DoesNotContain("<progress", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}
