using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel;

namespace Skopka.Abstraction.Feedback.Maui;

/// <summary>Native, non-modal feedback view. Add it to the page's layout and dispose it with the page.</summary>
public sealed class FeedbackHost : ContentView, IDisposable
{
    private readonly FeedbackQueue queue;
    private readonly Label busy = new();
    private readonly Label message = new();
    private readonly ActivityIndicator spinner = new();
    private readonly ProgressBar progress = new();
    private readonly Button close;
    private readonly string working;
    private bool disposed;

    /// <summary>Bind the view to the supplied runner and localized labels.</summary>
    public FeedbackHost(FeedbackRunner runner, string busyText = "Working…", string closeText = "Dismiss")
    {
        queue = new(runner);
        working = busyText;
        close = new Button { Text = closeText };
        close.Clicked += Dismiss;
        Content = new VerticalStackLayout { Spacing = 6, Children = { spinner, busy, progress, message, close } };
        queue.Changed += Update;
        Render();
    }

    private void Dismiss(object? sender, EventArgs e) => queue.Dismiss();
    private void Update() => MainThread.BeginInvokeOnMainThread(Render);

    private void Render()
    {
        if (disposed)
            return;
        var item = queue.Current;
        var report = queue.Progress;
        IsVisible = item != null || queue.IsBusy;
        spinner.IsRunning = spinner.IsVisible = queue.IsBusy && report?.Fraction == null;
        progress.IsVisible = queue.IsBusy && report?.Fraction != null;
        progress.Progress = report?.Fraction ?? 0;
        busy.IsVisible = queue.IsBusy;
        busy.Text = report?.Text ?? working;
        message.IsVisible = close.IsVisible = item != null;
        message.Text = item?.Text ?? "";
        message.AutomationId ??= "SkopkaFeedbackMessage";
        message.StyleId = item?.Status.ToString();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        disposed = true;
        close.Clicked -= Dismiss;
        queue.Dispose();
    }
}
