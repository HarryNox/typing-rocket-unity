// tako:run node Tools/webgl-check.js http://127.0.0.1:8765/ Screenshots/webgl
// WebGL ビルドをヘッドレス Chromium で開き、タイトル表示・キー入力でのプレイ・集計・結果演出を確かめてスクリーンショットを撮る
// 前もって Build/WebGL をローカルの HTTP サーバーで配信しておく（例: python3 -m http.server 8765 --directory Build/WebGL）
// 必要: playwright-core（NODE_PATH で指定）と Chromium（PLAYWRIGHT_CHROMIUM にパス）
// ?e2e=1 を付けて開くと、ゲームが window.__typingRocket に状態（画面・ガイド・文字数など）を出す
const path = require('node:path');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const { chromium } = require('playwright-core');

const BASE = process.argv[2] || 'http://127.0.0.1:8765/';
const OUT = path.resolve(process.argv[3] || 'Screenshots/webgl');
fs.mkdirSync(OUT, { recursive: true });

(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.PLAYWRIGHT_CHROMIUM || undefined,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
  });
  // Minimal テンプレートは body の余白 8px の中に 960×600 の canvas を置く
  const ctx = await browser.newContext({ viewport: { width: 976, height: 616 } });
  // ローカルのサーバー以外へは一切つながない（unityroom の API などにも送らない）
  const origin = new URL(BASE).origin;
  await ctx.route('**/*', r => (r.request().url().startsWith(origin) ? r.continue() : r.abort()));
  // unityroom のスコア送信（ページと同じオリジンの /gameplay_api/ へ POST）は、ここで受けて記録するだけ（どこにも送らない）
  const sent = [];
  await ctx.route('**/gameplay_api/**', r => {
    const m = new URL(r.request().url()).pathname.match(/^\/gameplay_api\/v1\/scoreboards\/(\d+)\/scores$/);
    sent.push({ board: m ? Number(m[1]) : null, body: r.request().postData() });
    return r.fulfill({ status: 200, contentType: 'application/json', body: '{}' });
  });
  const page = await ctx.newPage();
  const logs = [];
  page.on('console', m => logs.push(`[${m.type()}] ${m.text()}`));
  page.on('pageerror', e => logs.push(`[pageerror] ${e}`));
  const shot = async n => { await page.screenshot({ path: path.join(OUT, n + '.png') }); console.log('shot', n); };
  const state = () => page.evaluate(() => window.__typingRocket || null);
  const waitFor = async (pred, ms = 60000, label = '') => {
    const t0 = Date.now();
    for (;;) {
      const s = await state();
      if (s && pred(s)) return s;
      if (Date.now() - t0 > ms) throw new Error('timeout ' + label + ' ' + JSON.stringify(s));
      await page.waitForTimeout(100);
    }
  };

  await page.goto(BASE + 'index.html?e2e=1');
  await waitFor(s => s.phase === 'Splash' || s.phase === 'Start', 180000, 'boot');
  await page.waitForTimeout(800);
  await shot('01-splash');
  const canvas = page.locator('canvas').first();
  await canvas.click({ position: { x: 480, y: 300 } }); // フォーカス（ロゴもクリックで飛ばせる）
  await waitFor(s => s.phase === 'Start', 10000, 'title');
  await page.waitForTimeout(500);
  await shot('02-title');

  // ボタンの上ではカーソルが指の形（button { cursor: pointer }）、外れると戻る
  const box = await canvas.boundingBox();
  const cursor = () => page.evaluate(() => document.querySelector('canvas').style.cursor);
  await page.mouse.move(box.x + 247, box.y + 249);
  await page.waitForTimeout(300);
  assert.equal(await cursor(), 'pointer');
  await shot('02a-title-hover');
  await page.mouse.move(box.x + 480, box.y + 590);
  await page.waitForTimeout(300);
  assert.equal(await cursor(), '');
  console.log('  cursor: ボタンの上で pointer、外で既定');
  // Tab でボタンにフォーカス（枠が出る）、Enter で押せる
  await page.keyboard.press('Tab');
  await waitFor(x => x.focus === 'time-1', 5000, 'tab focus');
  await page.waitForTimeout(300);
  await shot('02b-title-focus');
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await waitFor(x => x.minutes === 2, 5000, 'enter on focused 2min');
  console.log('  Tab → 1分にフォーカス、Tab + Enter → 2分を選択');
  // 1分を選んで開始（日本語配列でも英語配列でも e.key の文字で判定するので、文字キーを押すだけ）
  await canvas.click({ position: { x: 247, y: 249 } }); // 1分のボタン
  let s = await waitFor(s => s.minutes === 1, 5000, 'select 1min');
  await page.keyboard.press('Space');
  await waitFor(s => s.phase === 'Countdown', 5000, 'countdown');
  await page.waitForTimeout(300);
  await shot('03-countdown');
  s = await waitFor(s => s.phase === 'Play', 6000, 'play');

  let correct = 0, miss = 0;
  for (let n = 0; n < 3; n++) {
    s = await state();
    const no = s.sentenceNo;
    for (const k of s.guide) await page.keyboard.press(k === "'" ? 'Quote' : k);
    correct += s.guide.length;
    await page.keyboard.press('v'); // ミス
    miss += 1;
    const t = await waitFor(x => x.sentenceNo === no + 1 && x.correct === correct && x.miss === miss, 5000, 'next sentence');
    console.log(`  sentence ${n + 1}: typed ${s.guide} → next "${t.text}" correct=${t.correct} miss=${t.miss}`);
    if (n === 0) await shot('04-play');
  }
  // キー配列に依存しない: 判定は e.key（打った文字）で行い、物理キーの位置（e.code）は見ない。
  // 例: JIS 配列で「@」は US 配列の「[」の位置。ここでは次の文字を、わざと別の物理キー（KeyQ）の code で送る
  s = await state();
  await page.evaluate(k => window.dispatchEvent(new KeyboardEvent('keydown', { key: k, code: 'KeyQ', bubbles: true })), s.guide[0]);
  correct += 1;
  await waitFor(x => x.correct === correct && x.miss === miss, 5000, 'key by e.key, not e.code');
  console.log(`  e.key="${s.guide[0]}" / e.code="KeyQ" → 正打鍵として数えた`);
  // 日本語入力がオンのとき（変換中の keydown は key = "Process"）は数えずに案内を出す
  await page.evaluate(() => window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Process', code: 'KeyK', isComposing: true, bubbles: true })));
  await waitFor(x => x.imeWarn === true && x.correct === correct && x.miss === miss, 5000, 'ime warning');
  console.log('  key="Process" → 数えずに日本語入力の案内を表示');
  await page.waitForTimeout(300);
  await shot('05a-ime-warning');
  // 大文字（Shift / CapsLock 相当）も受け付ける
  s = await state();
  await page.keyboard.press('Shift+' + s.guide[0].toUpperCase());
  correct += 1;
  await waitFor(x => x.correct === correct, 5000, 'uppercase');
  await page.waitForTimeout(300);
  await shot('05-play-progress');

  await page.keyboard.press('Enter');
  s = await waitFor(x => x.phase === 'Result', 5000, 'result');
  console.log(`  result: ${s.resultTitle} chars=${s.resultChars} rate=${s.resultRate} miss=${s.resultMiss}`);
  assert.equal(s.resultChars, `${correct} 文字`);
  assert.equal(s.resultMiss, `${miss} 回`);
  await page.waitForTimeout(2500);
  await shot('06-result-flying');
  await waitFor(x => x.panel === true, 15000, 'panel');
  await page.waitForTimeout(300);
  await shot('07-result');
  // 1分のクリアはボード1へ送る（デモ再生では送らない）
  assert.equal(s.resultTitle, 'クリア');
  await waitFor(() => sent.length > 0, 10000, 'score sent');
  assert.deepEqual(sent.map(x => x.board), [1]);
  console.log(`  score: board ${sent[0].board} ${sent[0].body}`);

  for (const demo of ['nolaunch', 'crash80', 'tilt', 'clear']) {
    await page.goto(BASE + `index.html?e2e=1&demo=${demo}`);
    await waitFor(x => x.phase === 'Result', 180000, 'demo ' + demo);
    await waitFor(x => x.panel === true, 20000, 'demo panel ' + demo);
    await page.waitForTimeout(300);
    await shot(`08-demo-${demo}`);
  }

  assert.equal(sent.length, 1, 'デモ再生ではスコアを送らない');
  const errors = logs.filter(l => /\[(error|pageerror)\]/.test(l));
  fs.writeFileSync(path.join(OUT, 'console.log'), logs.join('\n') + '\n');
  console.log(`console: ${logs.length} lines, ${errors.length} errors`);
  errors.forEach(e => console.log('  ' + e));
  await browser.close();
  assert.equal(errors.length, 0, 'ブラウザのコンソールにエラーがない');
  console.log('OK');
})().catch(e => { console.error(e); process.exit(1); });
