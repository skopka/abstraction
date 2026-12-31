import { test } from 'node:test';
import assert from 'node:assert/strict';
let React, renderToString;
try {
  React = await import('react');
  ({ renderToString } = await import('react-dom/server'));
} catch (error) {
  if (error.code !== 'ERR_MODULE_NOT_FOUND') throw error;
}
test('React adapter renders host with real React', { skip: !React || !renderToString }, async () => {
  const { useFeedback } = await import('./index.js');
  function App() {
    const [host, presenter] = useFeedback({ dismissLabel: 'Close' });
    assert.equal(presenter.current, null);
    return React.createElement('div', { ref: host, 'data-feedback-host': true });
  }
  assert.match(renderToString(React.createElement(App)), /data-feedback-host="true"/);
});
