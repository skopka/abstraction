import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';
let chromium;
try {
  ({ chromium } = await import(
    process.env.PLAYWRIGHT_MODULE ? pathToFileURL(process.env.PLAYWRIGHT_MODULE).href : 'playwright'
  ));
} catch {}
test('browser: queue, accessible activity, safe text, forms and disposal', { skip: !chromium }, async (t) => {
  let browser;
  try {
    browser = await chromium.launch({
      headless: true,
      ...(process.env.BROWSER_EXECUTABLE ? { executablePath: process.env.BROWSER_EXECUTABLE } : {}),
    });
  } catch (e) {
    t.skip('Browser executable unavailable: ' + e.message.split('\n')[0]);
    return;
  }
  try {
    const page = await browser.newPage();
    await page.setContent('<div id="host"></div><form id="form"><button>Go</button></form>');
    const source = await readFile(new URL('./feedback.js', import.meta.url), 'utf8');
    const result = await page.evaluate(async (source) => {
      const module = await import('data:text/javascript,' + encodeURIComponent(source));
      const host = document.querySelector('#host');
      const f = module.createFeedback(host, { duration: 0, maxVisible: 1, dismissLabel: 'Close' });
      f.show('<b>unsafe</b>', 'error');
      f.show('second', 'success');
      const text = host.querySelector('.sk-feedback span').textContent,
        html = host.querySelector('b') !== null;
      const before = host.querySelectorAll('.sk-feedback').length;
      host.querySelector('button').click();
      const next = host.querySelector('.sk-feedback span').textContent;
      f.busy(true, 'Saving');
      const busy = host.getAttribute('aria-busy') + ':' + host.querySelector('[role=status]').textContent;
      const form = document.querySelector('form');
      const guard = module.guardForm(form);
      const submit = () => form.dispatchEvent(new Event('submit', { cancelable: true }));
      const first = submit(),
        second = submit();
      guard.reset();
      const third = submit();
      guard.dispose();
      f.dispose();
      return { text, html, before, next, busy, first, second, third, children: host.children.length };
    }, source);
    assert.deepEqual(result, {
      text: '<b>unsafe</b>',
      html: false,
      before: 1,
      next: 'second',
      busy: 'true:Saving',
      first: true,
      second: false,
      third: true,
      children: 0,
    });
  } finally {
    await browser.close();
  }
});
test('browser: timed dismiss, confirmation and reduced motion', { skip: !chromium }, async (t) => {
  let browser;
  try {
    browser = await chromium.launch({
      headless: true,
      ...(process.env.BROWSER_EXECUTABLE ? { executablePath: process.env.BROWSER_EXECUTABLE } : {}),
    });
  } catch (e) {
    t.skip('Browser executable unavailable: ' + e.message.split('\n')[0]);
    return;
  }
  try {
    const page = await browser.newPage({ reducedMotion: 'reduce' });
    const source = await readFile(new URL('./feedback.js', import.meta.url), 'utf8');
    await page.setContent('<div id="host"></div><form id="form"></form>');
    const before = await page.evaluate(async (source) => {
      const { createFeedback, guardForm } = await import(
        'data:text/javascript,' + encodeURIComponent(source)
      );
      const host = document.querySelector('#host');
      const f = createFeedback(host, { duration: 30 });
      f.show('one');
      const form = document.querySelector('form');
      const guard = guardForm(form, { confirm: () => false });
      const accepted = form.dispatchEvent(new Event('submit', { cancelable: true }));
      guard.dispose();
      return {
        accepted,
        present: !!host.querySelector('.sk-feedback'),
        reduced: matchMedia('(prefers-reduced-motion: reduce)').matches,
      };
    }, source);
    assert.deepEqual(before, { accepted: false, present: true, reduced: true });
    await page.waitForFunction(() => !document.querySelector('.sk-feedback'));
  } finally {
    await browser.close();
  }
});

test('NuGet and standalone browser entry points match', async () => {
  for (const file of ['index.js', 'feedback.js', 'feedback.css']) {
    const original = await readFile(new URL('./' + file, import.meta.url), 'utf8');
    const hosted = await readFile(new URL('../../src/Skopka.Abstraction.Feedback.Web/wwwroot/' + file, import.meta.url), 'utf8');
    assert.equal(hosted.replaceAll('\r\n', '\n'), original.replaceAll('\r\n', '\n'));
  }
});
