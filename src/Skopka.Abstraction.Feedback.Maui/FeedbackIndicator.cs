using Microsoft.Maui.Controls;
namespace Skopka.Abstraction.Feedback.Maui;
/// <summary>A native activity indicator bound to a feedback runner.</summary>
public sealed class FeedbackIndicator : ActivityIndicator, IDisposable
{
    private readonly FeedbackRunner _runner;
    /// <summary>Creates an indicator observing the supplied runner.</summary>
    public FeedbackIndicator(FeedbackRunner runner)
    {
        _runner = runner;
        _runner.Changed += Update;
        Update();
    }
    private void Update() => Microsoft.Maui.ApplicationModel.MainThread.BeginInvokeOnMainThread(() => { IsRunning = _runner.IsBusy; IsVisible = _runner.IsBusy; });
    /// <summary>Stops observing the runner.</summary>
    public void Dispose() => _runner.Changed -= Update;
}
