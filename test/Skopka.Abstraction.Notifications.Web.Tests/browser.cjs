const { chromium } = require('playwright');
(async () => {
  const browser = await chromium.launch({
    headless: true,
    executablePath: process.env.PLAYWRIGHT_EXECUTABLE_PATH || undefined,
  });
  try {
    const context = await browser.newContext({
      viewport: { width: 320, height: 700 },
      extraHTTPHeaders: { 'X-Test-User': 'alice' },
    });
    const page = await context.newPage();
    await page.goto(process.argv[2]);
    await page.getByRole('button', { name: 'Notifications (3)' }).click();
    await page.getByText('Group <b>').waitFor();
    await page.getByRole('link', { name: 'Second' }).waitFor();
    if (!(await page.getByRole('link', { name: 'Second' }).getAttribute('href')).endsWith('/safe'))
      throw new Error('Local link missing');
    await page.getByText('Priority: High', { exact: false }).first().waitFor();
    if (!(await page.locator('time').count())) throw new Error('Date missing');
    const bounds = await page.locator('.sk-notifications-panel').boundingBox();
    if (bounds.x < 0 || bounds.x + bounds.width > 320) throw new Error('Panel overflows viewport');
    if (process.env.SKOPKA_SCREENSHOT)
      await page.screenshot({ path: process.env.SKOPKA_SCREENSHOT, fullPage: true });
    await page.getByRole('button', { name: 'Next', exact: true }).click();
    await page.getByText('<img src=x onerror=alert(1)>', { exact: true }).waitFor();
    if (await page.locator('.sk-notifications-panel img').count()) throw new Error('Unescaped HTML');
    await page.getByRole('button', { name: 'Delete' }).click();
    await page.getByText('Third', { exact: true }).waitFor(); // empty last page falls back
    let writes = 0;
    await page.route('**/notifications/*/read', async (route) => {
      writes++;
      await new Promise((resolve) => setTimeout(resolve, 200));
      await route.continue();
    });
    await page
      .getByRole('button', { name: 'Mark read' })
      .first()
      .evaluate((button) => {
        button.click();
        button.click();
      });
    await page.getByRole('button', { name: 'Notifications (1)' }).waitFor();
    if (writes !== 1) throw new Error('Concurrent mutations were not blocked');
    await page.unroute('**/notifications/*/read');
    await page.getByLabel('Unread only').check();
    let releasePrefs;
    const pending = new Promise((resolve) => { releasePrefs = resolve; });
    await page.route('**/notifications/preferences', async (route) => {
      if (route.request().method() === 'GET') await pending;
      await route.continue();
    });
    await page.getByRole('button', { name: 'Preferences', exact: true }).click();
    if (await page.getByLabel('Time zone').isVisible()) throw new Error('Uninitialized form exposed');
    await page.getByRole('button', { name: 'Preferences', exact: true }).click();
    releasePrefs();
    await page.getByRole('button', { name: 'Preferences', exact: true }).click();
    await page.getByLabel('Muted categories (comma separated)').fill('news, updates');
    await page.getByLabel('Quiet hours start').fill('22:15');
    await page.getByLabel('Quiet hours end').fill('07:30');
    const saved = page.waitForResponse(r => r.url().endsWith('/preferences') && r.request().method() === 'PUT');
    await page.getByRole('button', { name: 'Save preferences' }).click();
    const response = await saved;
    if (response.status() !== 204) throw new Error('Preferences HTTP ' + response.status() + ' ' + response.request().postData());
    await page.evaluate(() => window.center.refresh());
    await page.getByText('Preferences saved').waitFor();
    await page.getByRole('button', { name: 'Preferences', exact: true }).click();
    await page.getByRole('button', { name: 'Preferences', exact: true }).click();
    await page.getByLabel('Time zone').waitFor();
    if ((await page.getByLabel('Muted categories (comma separated)').inputValue()) !== 'news, updates')
      throw new Error('Preferences were not persisted');
    if ((await page.getByLabel('Quiet hours start').inputValue()) !== '22:15')
      throw new Error('Quiet hours were not persisted');
    // Force reversed completion order, an unsafe URL, then an authorization failure.
    let requests = 0;
    await page.route('**/notifications/?*', async (route) => {
      const index = ++requests;
      if (index === 1) await new Promise((resolve) => setTimeout(resolve, 300));
      const item = {
        notification: {
          id: '00000000-0000-0000-0000-000000000001',
          title: index === 1 ? 'Old result' : 'New result',
          message: 'safe',
          link: '//evil.example',
          createdAt: '2026-01-01T00:00:00Z',
          priority: 1,
        },
        readAt: null,
      };
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ items: [item], unreadCount: 1, total: 1 }),
      });
    });
    await page.evaluate(() => {
      window.center.refresh();
      window.center.refresh();
    });
    await page.getByText('New result').waitFor();
    await page.waitForTimeout(500);
    if (await page.getByText('Old result').count()) throw new Error('Stale response replaced newer result');
    if (await page.getByRole('link', { name: 'New result' }).count()) throw new Error('Unsafe link rendered');
    await page.unroute('**/notifications/?*');
    await page.route('**/notifications/?*', (route) => route.fulfill({ status: 401, body: '' }));
    await page.evaluate(() => window.center.refresh());
    await page.getByText('Could not load notifications').waitFor();
    if (await page.getByText('New result').count())
      throw new Error('Stale data survived authentication failure');
    await page.unroute('**/notifications/?*');
    await page.keyboard.press('Escape');
    if ((await page.getByRole('button', { name: /Notifications/ }).getAttribute('aria-expanded')) !== 'false')
      throw new Error('Escape did not close');
    await page.evaluate(() => window.center.destroy());
    if (await page.locator('.sk-notifications-bell').count()) throw new Error('Destroy did not remove bell');
    await context.close();
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
