# Skopka.Abstraction.Feedback.Maui

`FeedbackIndicator` is a native `Microsoft.Maui.Controls.ActivityIndicator` that observes a `FeedbackRunner` and marshals state updates to the main thread.

```csharp
var indicator = new Skopka.Abstraction.Feedback.Maui.FeedbackIndicator(runner);
container.Children.Add(indicator);
// When the view is removed:
indicator.Dispose();
```

Set an accessible semantic description in the application's language. The host must initialize MAUI before creating the control. Use Core's `Message` and `Progress` events for application-specific presentation.

Use `new Skopka.Abstraction.Feedback.Maui.FeedbackHost(runner, "Saving…", "Close")`
on the UI thread for progress, a dismissible message queue and a native activity indicator.
Place the view in the desired region of your page and call Dispose when permanently removed.

For an existing view model use `<feedback:FeedbackIndicator IsBusy="{Binding IsBusy}" />` with `xmlns:feedback="clr-namespace:Skopka.Abstraction.Feedback.Maui;assembly=Skopka.Abstraction.Feedback.Maui"`. The parameterless constructor requires no runner.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
