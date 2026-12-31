# @skopka/feedback-react

The React adapter requires React 18 or later. Import its stylesheet through your bundler and attach the returned host ref. The presenter ref is populated after React runs the effect; use it in event handlers, not during render.

```jsx
import { useFeedback } from '@skopka/feedback-react';
import '@skopka/feedback-react/feedback.css';
function Example() {
  const [host, presenter] = useFeedback({ dismissLabel: 'Dismiss' });
  return <><div ref={host}/><button onClick={() => presenter.current?.show('Saved', 'success')}>Save</button></>;
}
```

Options are captured on mount. Unmounting disposes the presenter, clears timers and removes its DOM. The package also exports `createFeedback` and `guardForm` for native forms. Supply localized messages and labels; see the Web package README for queue, confirmation, and CSP behavior.

Import `createFeedback`, `guardForm` and `trackNavigation` from
`@skopka/feedback-react/feedback.js` in plain JavaScript. The same ES module and CSS ship in
Skopka.Abstraction.Feedback.Web. The hook reads options when it mounts. Remount to change them.
Use `presenter.current.run("save", save, {success:"Saved",failure:"Failed",retry:true})` for
a shared promise per key. Handle rejection in the caller and only opt into retry for idempotent actions.
Use `busy(true, "Uploading", .5)` then `busy(false)` for known progress. Default position is bottom-end.
Errors remain visible until dismissed. See feedback.d.ts for the full options and methods.

Run `npm ci`, `npx playwright install chromium`, then `npm test` with SKOPKA_BROWSER_TESTS=1
to include the React DOM test in addition to SSR. Set BROWSER_EXECUTABLE for a preinstalled Chromium browser.

## Browser and React from NuGet

Install `dotnet add package Skopka.Abstraction.Feedback.Web --version 0.3.2`. The package serves `feedback.js`, `feedback.css` and the React entry point `index.js` under `/_content/Skopka.Abstraction.Feedback.Web/`. A React host must resolve the bare `react` import using its existing bundler or import map. React itself is a peer dependency. The NuGet package also contains the complete adapter with TypeScript declarations in `react/`. Plain JavaScript needs neither React nor npm.

In a standalone frontend use `npm install https://github.com/skopka/abstraction/releases/download/v0.3.2/skopka-feedback-react-0.3.2.tgz`.

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
