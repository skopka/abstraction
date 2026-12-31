// Run from the repository root after dotnet publish -o artifacts/site.
const {chromium} = require('../../web/feedback/node_modules/playwright');
const {spawn} = require('node:child_process');
const path = require('node:path');
const assert = require('node:assert/strict');

async function check() {
  const cwd = path.resolve('artifacts/site');
  const app = spawn('dotnet',['LocalDemo.dll'], {cwd, stdio:['ignore','pipe','inherit'],windowsHide:true});
  let browser;
  try {
    const url = await new Promise((resolve,reject) => {
      const timer = setTimeout(()=>reject(Error('LocalDemo startup timeout')),20000);
      app.on('exit',code=>{clearTimeout(timer);reject(Error('LocalDemo exit '+code))});
      app.stdout.on('data',data=>{
        const match = data.toString().match(/http:\/\/127\.0\.0\.1:\d+/);
        if(match){clearTimeout(timer);resolve(match[0]);}
      });
    });
    browser = await chromium.launch({executablePath:process.env.BROWSER_EXECUTABLE || undefined});
    const page = await browser.newPage({viewport:{width:1140,height:740}});
    const errors=[];
    page.setDefaultTimeout(7500);
    page.on('pageerror',e=>errors.push(e.message));
    page.on('response',r=>{if(r.status()>=400) errors.push(r.url()+' '+r.status())});
    await page.goto(url);
    const react = await page.request.get(new URL('/_content/Skopka.Abstraction.Feedback.Web/index.js',url).href);
    assert.equal(react.status(), 200);
    assert.match(await react.text(), /export function useFeedback/);
    await page.getByRole('button',{name:'Уведомления (2)'}).click();
    await page.getByText('Новый комментарий').waitFor();
    await page.click('#save');
    await page.getByText('Сохраняем…').waitFor();
    await page.getByText('Настройки сохранены').waitFor();
    await page.screenshot({path:'artifacts/demo-wide.png'});
    await page.getByText('Прочитать все').click();
    await page.getByRole('button',{name:'Уведомления (0)'}).click();
    await page.getByRole('button',{name:'Закрыть'}).click();
    await page.setViewportSize({width:360,height:740});
    await page.click('#fail');
    await page.getByText('Повторить',{exact:true}).waitFor();
    await page.screenshot({path:'artifacts/demo-mobile.png'});
    await page.getByText('Повторить',{exact:true}).click();
    await page.getByText('Настройки сохранены').waitFor();
    await page.click('#progress');
    await page.getByText('Загрузка завершена').waitFor();
    assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth),false);
    assert.deepEqual(errors,[]);
    console.log('PASS packaged assets, inbox, CSRF, read-all, busy, retry, progress, mobile layout');
  } finally {app.kill();await browser?.close();}
}
check().catch(error=>{console.error(error);process.exitCode=1;});
