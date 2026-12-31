using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
namespace Skopka.Abstraction.Feedback.Blazor;
/// <summary>Accessible indication of running operations.</summary>
public sealed class FeedbackIndicator : ComponentBase, IDisposable
{
    /// <summary>The runner to observe.</summary>
    [Parameter, EditorRequired] public FeedbackRunner Runner { get; set; } = default!;
    /// <summary>Localized activity text.</summary>
    [Parameter] public string Label { get; set; } = "Working";
    private FeedbackRunner? _subscribed;
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_subscribed, Runner))
            return;
        if (_subscribed is not null)
            _subscribed.Changed -= OnChange;
        _subscribed = Runner;
        if (_subscribed is not null)
            _subscribed.Changed += OnChange;
    }
    private void OnChange() => _ = InvokeAsync(StateHasChanged);
    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        if (!Runner.IsBusy)
            return;
        b.OpenElement(0, "span");
        b.AddAttribute(1, "role", "status");
        b.AddContent(2, Label);
        b.CloseElement();
    }
    public void Dispose()
    {
        if (_subscribed is not null)
            _subscribed.Changed -= OnChange;
    }
}
