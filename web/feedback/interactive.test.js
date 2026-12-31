import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { build } from 'esbuild';
import { chromium } from 'playwright';

test('npm and Razor publish identical static assets', async () => {
  for (const name of ['feedback.js', 'feedback.css']) {
    const source = new URL('./' + name, import.meta.url);
    const razor = new URL('../../src/Skopka.Abstraction.Feedback.Web/wwwroot/' + name, import.meta.url);
    assert.deepEqual(await readFile(source), await readFile(razor));
  }
});

test(
  'React strict mode, deduplication, explicit retry, cleanup, narrow screen',
  { skip: !process.env.SKOPKA_BROWSER_TESTS },
  async () => {
    const bundle = await build({
      write: false,
      bundle: true,
      stdin: {
        resolveDir: process.cwd(),
        loader: 'jsx',
        contents: `
    import React from 'react';
    import {createRoot} from 'react-dom/client';
    import {useFeedback} from '@skopka/feedback-react';
    const root=createRoot(document.getElementById('app'));
    window.closeDemo=()=>root.unmount();
    function App(){
      const [host,ref]=useFeedback({duration:0,retryLabel:'Repeat'});
      React.useEffect(()=>{window.feedback=ref.current},[]);
      return <div ref={host}/>;
    }
    root.render(<React.StrictMode><App/></React.StrictMode>);
  `,
      },
    });
    const browser = await chromium.launch({ executablePath: process.env.BROWSER_EXECUTABLE || undefined });
    try {
      const page = await browser.newPage({ viewport: { width: 320, height: 560 } });
      await page.setContent('<div id="app"></div>');
      await page.addStyleTag({ path: 'feedback.css' });
      await page.addScriptTag({ content: bundle.outputFiles[0].text });
      await page.waitForFunction(() => window.feedback);
      await page.evaluate(() => {
        window.calls = 0;
        const run = () =>
          window.feedback
            .run(
              'save',
              async () => {
                window.calls++;
                if (window.calls === 1) throw Error('private');
              },
              { failure: 'Please try again', retry: true, success: 'Saved' },
            )
            .catch(() => {});
        return Promise.all([run(), run()]);
      });
      assert.equal(await page.evaluate(() => window.calls), 1);
      assert(!(await page.locator('body').innerText()).includes('private'));
      await page.getByText('Repeat').click();
      await page.getByText('Saved').waitFor();
      await page.evaluate(() => window.feedback.busy(true, 'Uploading', 0.35));
      const box = await page.locator('.sk-feedback-activity').boundingBox();
      assert(box.x >= 0 && box.x + box.width <= 320);
      assert.equal(await page.locator('progress').getAttribute('value'), '0.35');
      if (process.env.FEEDBACK_SCREENSHOT) await page.screenshot({ path: process.env.FEEDBACK_SCREENSHOT });
      await page.evaluate(() => window.closeDemo());
      assert.equal(await page.locator('[data-sk-feedback]').count(), 0);
    } finally {
      await browser.close();
    }
  },
);
