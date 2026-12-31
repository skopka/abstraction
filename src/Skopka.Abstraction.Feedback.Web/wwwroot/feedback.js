/** Attach to a dedicated host. Content is always plain text. */
export function createFeedback(
  host,
  {
    duration = 5000,
    maxVisible = 3,
    maxQueued = 32,
    dismissLabel = 'Dismiss',
    retryLabel = 'Retry',
    workingLabel = 'Working…',
    failureLabel = 'Action failed',
    elapsedLabel = (seconds) => seconds + ' s',
    position = 'bottom-end',
  } = {},
) {
  if (
    !host ||
    !Number.isInteger(maxVisible) ||
    maxVisible < 1 ||
    !Number.isInteger(maxQueued) ||
    maxQueued < 1 ||
    !Number.isFinite(duration) ||
    duration < 0 ||
    !['bottom-end', 'bottom-start', 'top-end', 'top-start', 'inline'].includes(position)
  )
    throw new TypeError('Invalid host or options');
  const queue = [],
    items = new Set(),
    running = new Map();
  let disposed = false,
    timer,
    manual = null;
  const region = document.createElement('div');
  region.setAttribute('aria-live', 'polite');
  const activity = document.createElement('div');
  activity.setAttribute('role', 'status');
  activity.hidden = true;
  activity.className = 'sk-feedback-activity';
  const meter = document.createElement('progress'),
    label = document.createElement('span');
  const elapsed = document.createElement('small');
  elapsed.setAttribute('aria-hidden', 'true');
  activity.append(meter, label, elapsed);
  host.dataset.skFeedback = position;
  host.append(activity, region);

  function renderActivity() {
    clearInterval(timer);
    const current = manual || Array.from(running.values()).at(-1);
    activity.hidden = !current;
    host.setAttribute('aria-busy', String(Boolean(current)));
    if (!current) return;
    meter.removeAttribute('value');
    if (current.fraction != null) meter.value = current.fraction;
    label.textContent = current.label;
    meter.setAttribute('aria-label', current.label);
    function tick() {
      const seconds = Math.floor((performance.now() - current.since) / 1000);
      elapsed.textContent = seconds ? elapsedLabel(seconds) : '';
    }
    tick();
    timer = setInterval(tick, 1000);
  }
  function drain() {
    while (!disposed && items.size < maxVisible && queue.length) {
      const { text, status, retry } = queue.shift();
      const item = document.createElement('div');
      item.className = 'sk-feedback sk-feedback--' + status;
      item.setAttribute('role', status === 'error' ? 'alert' : 'status');
      const body = document.createElement('span');
      body.textContent = text;
      item.append(body);
      const entry = { item, timer: null, text, status };
      items.add(entry);
      function remove() {
        if (!items.delete(entry)) return;
        clearTimeout(entry.timer);
        item.remove();
        drain();
      }
      if (retry) {
        const button = document.createElement('button');
        button.type = 'button';
        button.textContent = retryLabel;
        button.addEventListener(
          'click',
          () => {
            remove();
            retry();
          },
          { once: true },
        );
        item.append(button);
      }
      const close = document.createElement('button');
      close.type = 'button';
      close.setAttribute('aria-label', dismissLabel);
      close.textContent = '×';
      close.addEventListener('click', remove);
      item.append(close);
      region.append(item);
      function autoDismiss() {
        clearTimeout(entry.timer);
        if (duration && status !== 'error' && !retry) entry.timer = setTimeout(remove, duration);
      }
      item.addEventListener('focusin', () => clearTimeout(entry.timer));
      item.addEventListener('focusout', autoDismiss);
      item.addEventListener('pointerenter', () => clearTimeout(entry.timer));
      item.addEventListener('pointerleave', autoDismiss);
      autoDismiss();
    }
  }
  function show(text, status = 'information', retry = null) {
    if (disposed) throw new Error('Presenter is disposed');
    if (!['information', 'success', 'warning', 'error'].includes(status))
      throw new TypeError('Invalid status');
    const previous = queue.at(-1) || Array.from(items).at(-1);
    if (!retry && previous && previous.status === status && previous.text === String(text)) return;
    if (queue.length >= maxQueued) queue.shift();
    queue.push({ text: String(text), status, retry });
    drain();
  }
  function busy(active, text = workingLabel, fraction = null) {
    if (disposed) return;
    if (fraction != null && (!Number.isFinite(fraction) || fraction < 0 || fraction > 1))
      throw new RangeError('Expected progress between 0 and 1');
    manual = active ? { label: text, fraction, since: manual?.since ?? performance.now() } : null;
    renderActivity();
  }
  function run(
    key,
    operation,
    { loading = workingLabel, success, failure = failureLabel, retry = false } = {},
  ) {
    if (disposed) throw new Error('Presenter is disposed');
    if (running.has(key)) return running.get(key).promise;
    const state = { label: loading, since: performance.now() };
    state.promise = Promise.resolve()
      .then(operation)
      .then((value) => {
        if (!disposed && success) show(success, 'success');
        return value;
      })
      .catch((error) => {
        if (!disposed && error?.name !== 'AbortError') {
          const repeat = () => run(key, operation, { loading, success, failure, retry }).catch(() => {});
          show(failure, 'error', retry ? repeat : null);
        }
        throw error;
      })
      .finally(() => {
        running.delete(key);
        if (!disposed) renderActivity();
      });
    running.set(key, state);
    renderActivity();
    return state.promise;
  }
  function dispose() {
    if (disposed) return;
    disposed = true;
    clearInterval(timer);
    queue.length = 0;
    for (const entry of items) clearTimeout(entry.timer);
    items.clear();
    activity.remove();
    region.remove();
    host.removeAttribute('aria-busy');
    delete host.dataset.skFeedback;
  }
  return { show, busy, run, dispose };
}

/** Keep form validation and submitter values intact. Confirm synchronously. */
export function guardForm(form, { confirm: confirmAction, presenter, loading } = {}) {
  let busy = false;
  function reset() {
    if (!busy) return;
    busy = false;
    form.removeAttribute('aria-busy');
    presenter?.busy(false);
  }
  function onSubmit(event) {
    if (event.defaultPrevented) return;
    if (busy || (confirmAction && !confirmAction())) {
      event.preventDefault();
      return;
    }
    busy = true;
    form.setAttribute('aria-busy', 'true');
    presenter?.busy(true, loading);
    queueMicrotask(() => {
      if (event.defaultPrevented) reset();
    });
  }
  form.addEventListener('submit', onSubmit);
  window.addEventListener('pageshow', reset);
  return {
    reset,
    dispose() {
      form.removeEventListener('submit', onSubmit);
      window.removeEventListener('pageshow', reset);
      reset();
    },
  };
}

/** Opt in to progress on normal same-origin document navigations. */
export function trackNavigation(presenter, label = 'Loading…') {
  const events = new AbortController();
  const options = { signal: events.signal };
  let timer;
  function reset() {
    if (timer == null) return;
    clearTimeout(timer);
    timer = null;
    presenter.busy(false);
  }
  window.addEventListener(
    'click',
    (e) => {
      const a = e.target.closest?.('a[href]');
      if (
        !a ||
        e.defaultPrevented ||
        e.button ||
        e.ctrlKey ||
        e.metaKey ||
        e.shiftKey ||
        e.altKey ||
        a.hasAttribute('download') ||
        (a.target && a.target !== '_self') ||
        a.origin !== location.origin ||
        a.href.includes('#')
      )
        return;
      reset();
      presenter.busy(true, label);
      timer = setTimeout(reset, 90000);
    },
    options,
  );
  for (const name of ['pagehide', 'pageshow']) window.addEventListener(name, reset, options);
  window.addEventListener(
    'keydown',
    (e) => {
      if (e.key === 'Escape') reset();
    },
    options,
  );
  return () => {
    events.abort();
    reset();
  };
}
