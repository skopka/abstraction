# Skopka.Abstraction.Feedback.Blazor

`FeedbackIndicator` observes a `FeedbackRunner` and renders a localized status while work is running. Reference the package and add `@using Skopka.Abstraction.Feedback.Blazor`.

```razor
<FeedbackIndicator Runner="@runner" Label="Saving" />
```

Supply the same runner used by your operation. The component switches subscriptions if `Runner` changes, marshals notifications to the renderer, and unsubscribes on disposal. Localize `Label` in the host application. Use Core's `Message` and `Progress` events to build application-specific UI.

For a complete interactive view use `<FeedbackHost Runner="@runner" BusyText="Saving…" CloseText="Close" />`.
Include your application’s generated scoped CSS bundle and enable interactive rendering.
Set the CSS custom properties `--sk-feedback-layer`, `--sk-feedback-surface` and
`--sk-feedback-error` to match the surrounding application. Keep the runner per circuit.
The host queues messages in order, displays progress and keeps errors until dismissed.

Both Blazor Server and WebAssembly are supported. Reference the application stylesheet bundle to enable scoped CSS.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
