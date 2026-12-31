using Microsoft.Maui.Controls;
namespace Skopka.Abstraction.Feedback.Maui;

/// <summary>A native indicator driven either by an existing view model or by a feedback runner.</summary>
public sealed class FeedbackIndicator : ActivityIndicator, IDisposable
{
    private FeedbackRunner? _runner;

    /// <summary>Controls both visibility and animation in XAML.</summary>
    public static readonly BindableProperty IsBusyProperty = BindableProperty.Create(
        nameof(IsBusy), typeof(bool), typeof(FeedbackIndicator), false,
        propertyChanged: (target, _, value) =>
        {
            var control = (FeedbackIndicator)target;
            control.IsRunning = control.IsVisible = (bool)value;
        });

    /// <summary>Bind to the view model's busy state when constructed without a runner.</summary>
    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    /// <summary>Creates a hidden indicator for XAML binding.</summary>
    public FeedbackIndicator() => IsVisible = false;

    /// <summary>Creates an indicator observing the supplied runner.</summary>
    public FeedbackIndicator(FeedbackRunner runner) : this()
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _runner.Changed += Update;
        Update();
    }

    private void Update() => Microsoft.Maui.ApplicationModel.MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_runner is { } runner) IsBusy = runner.IsBusy;
    });

    /// <summary>Stops observing the runner and ignores pending UI updates.</summary>
    public void Dispose()
    {
        var runner = Interlocked.Exchange(ref _runner, null);
        if (runner is not null) runner.Changed -= Update;
    }
}
