/** Mount a notification center. Notification text is always rendered as text. */
export function mountNotifications(root, options = {}) {
  const api = new URL(options.baseUrl || '/notifications', location.href);
  if (api.origin !== location.origin || api.search || api.hash || api.username || api.password)
    throw new TypeError('Expected a same-origin inbox API');
  const base = api.href.replace(/\/$/, '');
  const t = {
    bell: 'Notifications',
    empty: 'No notifications',
    read: 'Mark read',
    readAll: 'Mark all read',
    remove: 'Delete',
    previous: 'Previous',
    next: 'Next',
    error: 'Could not load notifications',
    preferences: 'Preferences',
    save: 'Save preferences',
    saved: 'Preferences saved',
    disabledChannels: 'Disabled channels (comma separated)',
    mutedCategories: 'Muted categories (comma separated)',
    quietStart: 'Quiet hours start',
    quietEnd: 'Quiet hours end',
    timeZone: 'Time zone',
    unreadOnly: 'Unread only',
    priority: 'Priority',
    normal: 'Normal',
    high: 'High',
    urgent: 'Urgent',
    ...options.text,
  };
  const size = Math.max(1, Math.min(100, options.pageSize || 30));
  let offset = 0,
    token = null,
    disposed = false,
    generation = 0,
    busy = false,
    unreadCount = 0;
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'sk-notifications-bell';
  button.setAttribute('aria-expanded', 'false');
  const panel = document.createElement('section');
  panel.className = 'sk-notifications-panel';
  panel.hidden = true;
  panel.setAttribute('aria-label', t.bell);
  const status = document.createElement('p');
  status.setAttribute('role', 'status');
  const list = document.createElement('ul');
  list.className = 'sk-notifications-list';
  const controls = document.createElement('div');
  controls.className = 'sk-notifications-controls';
  function action(label, callback, mutation = false) {
    const b = document.createElement('button');
    b.type = 'button';
    b.textContent = label;
    if (mutation) b.dataset.mutation = '';
    b.addEventListener('click', callback);
    return b;
  }
  const all = action(t.readAll, () => mutate('/read-all', 'POST'), true);
  const prev = action(t.previous, () => {
    offset = Math.max(0, offset - size);
    refresh();
  });
  const next = action(t.next, () => {
    offset += size;
    refresh();
  });
  const filterLabel = document.createElement('label'),
    filter = document.createElement('input');
  filter.type = 'checkbox';
  filterLabel.append(filter, document.createTextNode(' ' + t.unreadOnly));
  filter.addEventListener('change', () => {
    offset = 0;
    refresh();
  });
  const form = document.createElement('form');
  form.hidden = true;
  form.className = 'sk-notifications-preferences';
  const fields = {};
  for (const [name, label, type] of [
    ['disabledChannels', t.disabledChannels, 'text'],
    ['mutedCategories', t.mutedCategories, 'text'],
    ['quietStart', t.quietStart, 'time'],
    ['quietEnd', t.quietEnd, 'time'],
    ['timeZoneId', t.timeZone, 'text'],
  ]) {
    const wrapper = document.createElement('label'),
      input = document.createElement('input');
    wrapper.textContent = label;
    input.type = type;
    input.name = name;
    if (name === 'timeZoneId') input.required = true;
    wrapper.append(input);
    form.append(wrapper);
    fields[name] = input;
  }
  const save = document.createElement('button');
  save.type = 'submit';
  save.dataset.mutation = '';
  save.textContent = t.save;
  form.append(save);
  let preferenceGeneration = 0;
  const preferenceStatus = document.createElement('p');
  preferenceStatus.setAttribute('role', 'status');
  preferenceStatus.hidden = true;
  form.append(preferenceStatus);
  const preferences = action(t.preferences, async () => {
    const opening = preferences.getAttribute('aria-expanded') !== 'true';
    const current = ++preferenceGeneration;
    preferences.setAttribute('aria-expanded', String(opening));
    form.hidden = true;
    preferenceStatus.hidden = true;
    preferenceStatus.textContent = '';
    if (!opening) {
      preferences.removeAttribute('aria-busy');
      return;
    }
    preferences.setAttribute('aria-busy', 'true');
    try {
      const p = await (await request(`${base}/preferences`)).json();
      if (disposed || current !== preferenceGeneration) return;
      fields.disabledChannels.value = (p.disabledChannels || []).join(', ');
      fields.mutedCategories.value = (p.mutedCategories || []).join(', ');
      fields.quietStart.value = p.quietStart?.slice(0, 5) || '';
      fields.quietEnd.value = p.quietEnd?.slice(0, 5) || '';
      fields.timeZoneId.value = p.timeZoneId || 'UTC';
      form.hidden = false;
    } catch {
      if (!disposed && current === preferenceGeneration) clearOnError();
    } finally {
      if (current === preferenceGeneration) preferences.removeAttribute('aria-busy');
    }
  });
  preferences.setAttribute('aria-expanded', 'false');
  form.addEventListener('input', () => {
    preferenceStatus.hidden = true;
    preferenceStatus.textContent = '';
  });
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (busy || form.hidden) return;
    const current = preferenceGeneration;
    const names = (value) =>
        value
          .split(',')
          .map((x) => x.trim())
          .filter(Boolean),
      time = (value) => (value ? `${value.slice(0, 5)}:00` : null);
    const body = {
      disabledChannels: names(fields.disabledChannels.value),
      mutedCategories: names(fields.mutedCategories.value),
      quietStart: time(fields.quietStart.value),
      quietEnd: time(fields.quietEnd.value),
      timeZoneId: fields.timeZoneId.value,
    };
    preferences.disabled = true;
    for (const field of Object.values(fields)) field.disabled = true;
    await write(async () => {
      await request(`${base}/preferences`, {
        method: 'PUT',
        headers: { RequestVerificationToken: token, 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
      });
      if (!disposed && current === preferenceGeneration) {
        preferenceStatus.hidden = false;
        preferenceStatus.textContent = t.saved;
      }
    });
    preferences.disabled = false;
    for (const field of Object.values(fields)) field.disabled = false;
  });
  controls.append(all, prev, next, preferences);
  panel.append(status, filterLabel, list, controls, form);
  root.append(button, panel);
  panel.addEventListener('keydown', (event) => {
    if (event.key === 'Escape') {
      panel.hidden = true;
      button.setAttribute('aria-expanded', 'false');
      button.focus();
    }
  });
  button.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') {
      panel.hidden = true;
      button.setAttribute('aria-expanded', 'false');
    }
  });
  button.addEventListener('click', () => {
    panel.hidden = !panel.hidden;
    button.setAttribute('aria-expanded', String(!panel.hidden));
    if (!panel.hidden) refresh();
  });
  async function request(url, init) {
    const r = await fetch(url, { credentials: 'same-origin', redirect: 'error', cache: 'no-store', ...init });
    if (!r.ok) throw new Error(String(r.status));
    return r;
  }
  function clearOnError() {
    preferenceGeneration++;
    preferences.removeAttribute('aria-busy');
    form.reset();
    form.hidden = true;
    preferences.setAttribute('aria-expanded', 'false');
    generation++;
    token = null;
    unreadCount = 0;
    list.replaceChildren();
    button.textContent = t.bell;
    all.disabled = true;
    prev.disabled = true;
    next.disabled = true;
    status.textContent = t.error;
  }
  function safeLink(path) {
    if (
      typeof path !== 'string' ||
      !path.startsWith('/') ||
      path.startsWith('//') ||
      path.includes('\\') ||
      /[\s\u0000-\u001f]/.test(path)
    )
      return null;
    try {
      const url = new URL(path, location.origin);
      return url.origin === location.origin ? url.href : null;
    } catch {
      return null;
    }
  }
  async function refresh() {
    const requestId = ++generation,
      requestedOffset = offset;
    try {
      const data = await (
        await request(`${base}/?offset=${requestedOffset}&limit=${size}&unreadOnly=${filter.checked}`)
      ).json();
      if (disposed || requestId !== generation) return;
      if (requestedOffset > 0 && data.items.length === 0) {
        offset = Math.max(0, requestedOffset - size);
        return refresh();
      }
      unreadCount = data.unreadCount;
      button.textContent = `${t.bell} (${unreadCount})`;
      list.replaceChildren();
      status.textContent = data.items.length ? '' : t.empty;
      const groups = new Map();
      for (const item of data.items) {
        const n = item.notification,
          key = n.groupKey;
        let destination = list;
        const section = JSON.stringify([n.spaceId, key]);
        if (key) {
          if (!groups.has(section)) {
            const group = document.createElement('li'),
              heading = document.createElement('strong'),
              entries = document.createElement('ul');
            heading.textContent = key;
            group.append(heading, entries);
            list.append(group);
            groups.set(section, entries);
          }
          destination = groups.get(section);
        }
        const li = document.createElement('li'),
          heading = document.createElement('strong'),
          message = document.createElement('p'),
          meta = document.createElement('p');
        const link = safeLink(n.link);
        if (link) {
          const a = document.createElement('a');
          a.href = link;
          a.textContent = n.title;
          heading.append(a);
        } else heading.textContent = n.title;
        message.textContent = n.message;
        const priority =
          typeof n.priority === 'number'
            ? [t.normal, t.high, t.urgent][n.priority]
            : { normal: t.normal, high: t.high, urgent: t.urgent }[String(n.priority).toLowerCase()];
        const date = new Date(n.createdAt);
        meta.textContent = `${t.priority}: ${priority || t.normal}`;
        if (!Number.isNaN(date.valueOf())) {
          const time = document.createElement('time');
          time.dateTime = n.createdAt;
          time.textContent = date.toLocaleString(options.locale);
          meta.append(document.createTextNode(' · '), time);
        }
        li.dataset.read = String(!!item.readAt);
        meta.className = 'sk-notifications-meta';
        li.append(heading, message, meta);
        if (!item.readAt)
          li.append(action(t.read, () => mutate(`/${encodeURIComponent(n.id)}/read`, 'POST'), true));
        li.append(action(t.remove, () => mutate(`/${encodeURIComponent(n.id)}`, 'DELETE'), true));
        destination.append(li);
      }
      prev.disabled = offset === 0;
      next.disabled = offset + data.items.length >= data.total;
      all.disabled = busy || unreadCount === 0;
      if (busy) panel.querySelectorAll('[data-mutation]').forEach((x) => (x.disabled = true));
    } catch {
      if (!disposed && requestId === generation) clearOnError();
    }
  }
  async function write(operation) {
    if (busy || disposed) return;
    busy = true;
    panel.querySelectorAll('[data-mutation]').forEach((x) => (x.disabled = true));
    try {
      if (!token) token = (await (await request(`${base}/token`)).json()).token;
      await operation();
    } catch {
      if (!disposed) clearOnError();
    } finally {
      busy = false;
      if (!disposed) {
        panel.querySelectorAll('[data-mutation]').forEach((x) => (x.disabled = false));
        all.disabled = unreadCount === 0;
      }
    }
  }
  async function mutate(path, method) {
    await write(async () => {
      await request(base + path, { method, headers: { RequestVerificationToken: token } });
      await refresh();
    });
  }
  button.textContent = t.bell;
  refresh();
  const changed = () => refresh();
  options.connection?.on('notificationsChanged', changed);
  return {
    refresh,
    destroy() {
      disposed = true;
      generation++;
      options.connection?.off('notificationsChanged', changed);
      button.remove();
      panel.remove();
    },
  };
}
