// tako:run node Tools/web-reference.js <Web 版のコピーのフォルダ> Screenshots/web
// Web 版（コピーしたもの）を file:// で開き、Unity 版の ScreenshotTests「同じ状態の…」と同じ状態を 960×600 で撮る
// 外部への通信はすべて止める（ランキング API にも送らない）。Web 版のフォルダには何も書き込まない
// 出題順の乱数は Unity 版と同じ mulberry32(12345) にそろえる。CSS のアニメーション（ミスのフラッシュ）は 50ms の時点で止めて撮る
const path = require('node:path');
const fs = require('node:fs');
const { chromium } = require('playwright-core');

const WEB = path.resolve(process.argv[2]);
const OUT = path.resolve(process.argv[3] || 'Screenshots/web');
fs.mkdirSync(OUT, { recursive: true });

(async () => {
  const browser = await chromium.launch({ executablePath: process.env.PLAYWRIGHT_CHROMIUM || undefined });
  const ctx = await browser.newContext({ viewport: { width: 960, height: 600 } });
  await ctx.route(/^https?:/, r => r.abort());
  await ctx.addInitScript(() => {
    let a = 12345 >>> 0;
    Math.random = () => {
      a = (a + 0x6D2B79F5) >>> 0;
      let r = Math.imul(a ^ (a >>> 15), 1 | a);
      r = (r + Math.imul(r ^ (r >>> 7), 61 | r)) ^ r;
      return ((r ^ (r >>> 14)) >>> 0) / 4294967296;
    };
  });
  const page = await ctx.newPage();
  await page.clock.install();
  const shot = async n => { await page.screenshot({ path: path.join(OUT, n + '.png') }); console.log('shot', n); };

  await page.goto('file://' + path.join(WEB, 'index.html'));
  await page.click('#splash');
  const b1 = await page.locator('#time-buttons button[data-min="1"]').boundingBox();
  await page.mouse.move(b1.x + b1.width / 2, b1.y + b1.height / 2);
  await shot('same-title-hover');
  await page.mouse.move(5, 595);
  await page.keyboard.press('Tab');
  await shot('same-title-focus');
  await page.click('#time-buttons button[data-min="1"]');
  await page.mouse.move(5, 595);
  await page.keyboard.press('Space');
  await page.clock.runFor(3000);
  const g = await page.textContent('#s-romaji');
  for (const k of g.slice(0, 5)) await page.keyboard.press(k);
  await page.keyboard.press('v');
  await page.clock.runFor(50);
  await page.evaluate(() => document.getAnimations().forEach(a => { a.pause(); a.currentTime = 50; }));
  await shot('same-play-miss');
  await page.evaluate(() => document.getAnimations().forEach(a => a.finish()));
  await page.clock.runFor(250);
  await shot('same-play-normal');
  console.log('guide', g, 'text', await page.textContent('#s-text'));
  await browser.close();
})().catch(e => { console.error(e); process.exit(1); });
