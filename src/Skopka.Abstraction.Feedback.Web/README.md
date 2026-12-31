# Skopka.Abstraction.Feedback.Web

Framework-independent ES module and CSS assets are Razor static web assets at `/_content/Skopka.Abstraction.Feedback.Web/feedback.js` and `/_content/Skopka.Abstraction.Feedback.Web/feedback.css`. Enable static web assets in your ASP.NET Core host. The module uses DOM APIs and `textContent`, with no inline scripts, HTML injection, external services, or dynamic code evaluation. Load it as an external module under your site's CSP and serve the stylesheet separately.

```js
import { createFeedback, guardForm } from '/_content/Skopka.Abstraction.Feedback.Web/feedback.js';
const feedback = createFeedback(document.querySelector('#feedback'), {
  duration: 5000, maxVisible: 3, dismissLabel: 'Dismiss'
});
feedback.show('Saved', 'success'); // information, success, warning, error
feedback.busy(true, 'Saving');
feedback.busy(false);
const guard = guardForm(document.querySelector('form'), {
  confirm: () => window.confirm('Continue?')
});
// Call guard.reset() after a failed asynchronous submission.
// On teardown: guard.dispose(); feedback.dispose();
```

`duration: 0` keeps notifications until dismissed. Excess messages wait in FIFO order. Provide translated text and labels. The activity indicator uses `role=status` and `aria-busy`; messages use status or alert roles, and the stylesheet respects reduced motion. The opt-in form guard observes submit events, not direct `form.submit()` calls. Its confirmation callback is synchronous; validate before registering the guard or reset it when a later submit handler cancels the event. Server-side idempotency is still required for duplicate requests.

Use `ui.run(key, operation, {loading, success, failure, retry:true})` for one shared promise per key.
Catch rejected promises in the host. A retry is always explicit. Use a user-approved, idempotent
operation when enabling that button. `ui.busy(true, text, .75)` shows measurable progress,
`ui.busy(false)` ends it. Error messages require dismissal. Other messages stay for five seconds
by default, with a pause while hovered or focused. The default queue holds 32 pending messages.
Configure position with bottom-end, bottom-start, top-end, top-start or inline. Use
`trackNavigation(ui, label)` to opt into same-origin navigation feedback and invoke its returned
cleanup callback before disposing the presenter. Use a dedicated host element for each instance.

## Browser and React from NuGet

Install `dotnet add package Skopka.Abstraction.Feedback.Web --version 0.3.2`. The package serves `feedback.js`, `feedback.css` and the React entry point `index.js` under `/_content/Skopka.Abstraction.Feedback.Web/`. A React host must resolve the bare `react` import using its existing bundler or import map. React itself is a peer dependency. The NuGet package also contains the complete adapter with TypeScript declarations in `react/`. Plain JavaScript needs neither React nor npm.

In a standalone frontend use `npm install https://github.com/skopka/abstraction/releases/download/v0.3.2/skopka-feedback-react-0.3.2.tgz`.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
