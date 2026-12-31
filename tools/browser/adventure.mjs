// The adventure in a Web build, in a private, muted Chrome: begin one, walk, find it saved in the browser, load the
// page anew and close the tab, and find it again. Prints times, memory, the longest halts and errors.
//   node tools/browser/adventure.mjs <web build> <picture folder>
// It clicks where the title's words and its "New adventure" sheet stand (TitleScreen.WordAt and Sheet, NewChoice,
// Paper), with a mouse, not under fingers: move those and move `spots`.
// Look at the pictures: that "Go on" shows the walked-in land again is only seen there.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { mkdirSync, mkdtempSync, rmSync, readdirSync, statSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const W = 1280, H = 720, PORT = 8793;
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** Where to click in a window of this size, in pixels of the page. */
export function spots(wide, high) {
  const unit = Math.max(0.7, Math.min(high / 1080, wide / 1770)); // TitleScreen.Unit
  const paper = Math.min(high / 720, wide / 1180); // Paper.Unit
  // The sheet "New adventure" (460 by 560) on the right, the choice 20 inside it.
  const left = wide - (460 + 60) * paper + 20 * paper, top = (high - 560 * paper) / 2 + 20 * paper;
  const at = (x, y) => ({ x: left + x * paper, y: top + y * paper });
  // The first word: "Go on" when an adventure is kept, else "New adventure".
  const first = { x: wide * 0.075 + 190 * unit, y: high * 0.46 + 27 * unit };
  return { goOn: first, newAdventure: first, code: at(60 + 150, 96 + 20), country: at(323, 396), setOut: at(60 + 150, 400 + 28) };
}

let failed = 0;
function result(ok, what) {
  if (!ok) failed++;
  console.log((ok ? 'ok    ' : 'FAIL  ') + what);
}
const note = (what) => console.log('      ' + what);

/** The kept adventure as the browser's storage holds it: its size, when it was written, and a sum of its bytes. */
const kept = (page) => page.evaluate(() => new Promise((done, fail) => {
  const open = indexedDB.open('/idbfs');
  open.onerror = () => fail(open.error);
  open.onsuccess = () => {
    const db = open.result;
    if (!db.objectStoreNames.contains('FILE_DATA')) { db.close(); return done(null); }
    const walk = db.transaction('FILE_DATA').objectStore('FILE_DATA').openCursor();
    walk.onerror = () => fail(walk.error);
    walk.onsuccess = () => {
      const cursor = walk.result;
      if (!cursor) { db.close(); return done(null); }
      if (!String(cursor.key).endsWith('/adventure.wild')) return cursor.continue();
      const bytes = cursor.value.contents;
      let sum = 0;
      for (let i = 0; i < bytes.length; i++) sum = (sum * 31 + bytes[i]) | 0;
      db.close();
      done({ bytes: bytes.length, at: new Date(cursor.value.timestamp).getTime(), sum });
    };
  };
}));

async function until(what, ms) {
  const from = Date.now();
  for (;;) {
    const found = await what();
    if (found) return { found, seconds: (Date.now() - from) / 1000 };
    if (Date.now() - from > ms) return { found: null, seconds: ms / 1000 };
    await sleep(500);
  }
}

const errors = [];
// Before the game's own scripts: hold on to its memory, and note every long wait between two frames.
function watcher() {
  const Memory = WebAssembly.Memory;
  window.wildMemories = [];
  WebAssembly.Memory = function (d) { const m = new Memory(d); window.wildMemories.push(m); return m; };
  WebAssembly.Memory.prototype = Memory.prototype;
  for (const name of ['instantiate', 'instantiateStreaming']) {
    const real = WebAssembly[name];
    WebAssembly[name] = (...args) => real.apply(WebAssembly, args).then((made) => {
      for (const one of Object.values((made.instance || made).exports)) if (one instanceof Memory) window.wildMemories.push(one);
      return made;
    });
  }
  window.wildFrames = [];
  let last = performance.now();
  (function tick(now) {
    if (now > last) window.wildFrames.push(now - last);
    if (window.wildFrames.length > 20000) window.wildFrames.shift();
    last = now || last;
    requestAnimationFrame(tick);
  })(last);
}

async function open(chrome, url, name) {
  const page = await chrome.newPage();
  page.on('pageerror', (e) => errors.push(name + ': ' + e.message));
  page.on('console', (m) => {
    if (m.type() === 'error' || /Exception|Shader error|Could not/i.test(m.text())) errors.push(name + ': ' + m.text().slice(0, 300));
  });
  page.on('dialog', (d) => d.accept());
  await page.addInitScript(watcher);
  const before = Date.now();
  await page.goto(url);
  await page.locator('#loading').waitFor({ state: 'hidden', timeout: 240000 });
  note(name + ': ready after ' + ((Date.now() - before) / 1000).toFixed(1) + ' s');
  await sleep(3000);
  return page;
}

async function press(page, name, ms = 120) {
  await page.keyboard.press(name, { delay: ms });
  await sleep(700);
}
async function click(page, spot) {
  await page.mouse.click(spot.x, spot.y, { delay: 150 });
  await sleep(700);
}
async function walk(page, seconds) {
  await page.keyboard.down('w');
  await sleep(seconds * 1000);
  await page.keyboard.up('w');
}
async function measure(page, when) {
  const seen = await page.evaluate(() => {
    const frames = window.wildFrames.splice(0).sort((a, b) => a - b);
    return {
      wasm: Math.max(0, ...window.wildMemories.map((m) => m.buffer.byteLength)),
      js: performance.memory ? performance.memory.usedJSHeapSize : 0,
      frames: frames.length,
      middle: frames[frames.length >> 1] || 0,
      late: frames[Math.floor(frames.length * .99)] || 0,
      worst: frames[frames.length - 1] || 0
    };
  });
  note(`${when}: game memory ${(seen.wasm / 1e6).toFixed(0)} MB, page ${(seen.js / 1e6).toFixed(0)} MB; frames ${seen.frames}, ` +
    `middle ${seen.middle.toFixed(0)} ms, 1 in 100 over ${seen.late.toFixed(0)} ms, worst ${seen.worst.toFixed(0)} ms`);
}

async function run(chrome, url, out) {
  const spot = spots(W, H), picture = (page, name) => page.screenshot({ path: path.join(out, name + '.png') });
  let page = await open(chrome, url, 'first');
  await page.locator('#game').focus();
  await picture(page, '00-title');
  await click(page, spot.newAdventure);
  await picture(page, '01-new-adventure');
  if (process.env.BIG) await click(page, spot.country); // BIG=1: the 4 km country
  await click(page, spot.code);
  await page.keyboard.type('77', { delay: 150 });
  await press(page, 'Enter');
  const made = await until(() => kept(page), 180000);
  result(made.found, 'a new adventure is in the browser\'s storage after ' + made.seconds.toFixed(1) + ' s');
  if (!made.found) { await picture(page, '02-failed'); return; }
  await sleep(5000);
  await picture(page, '02-begun');
  await measure(page, 'making the land');

  const before = await kept(page);
  await walk(page, 8);
  await sleep(12000); // the next save, in pieces, and its way into storage
  const walked = await kept(page);
  result(walked.sum !== before.sum, 'walking is saved (' + walked.bytes + ' bytes, ' + ((Date.now() - walked.at) / 1000).toFixed(0) + ' s old)');
  await picture(page, '03-walked');
  await walk(page, 30);
  await measure(page, 'walking 30 s with its saves');

  await sleep(8000);
  const last = await kept(page);
  await page.reload();
  await page.locator('#loading').waitFor({ state: 'hidden', timeout: 240000 });
  await sleep(3000);
  const again = await kept(page);
  result(again && again.sum === last.sum, 'loading the page anew keeps it');
  await page.locator('#game').focus();
  await picture(page, '04-title-with-go-on');
  await click(page, spot.goOn);
  await sleep(15000);
  await picture(page, '05-gone-on');
  await measure(page, 'going on');

  // Close the tab in the middle of a walk: what is kept must be only seconds old.
  await walk(page, 10);
  const closed = Date.now();
  await page.close({ runBeforeUnload: false });
  await sleep(1000);
  page = await open(chrome, url, 'after closing');
  const left = await kept(page);
  result(left && closed - left.at < 8000, left ? 'closing the tab lost ' + Math.max(0, (closed - left.at) / 1000).toFixed(1) + ' s' : 'closing the tab lost the adventure');
  await page.close();
}

async function main() {
  const [build, out] = process.argv.slice(2);
  if (!build || !out) { console.error('usage: adventure.mjs <web build> <picture folder>'); process.exit(2); }
  const globals = execFileSync('npm', ['root', '-g'], { encoding: 'utf8' }).trim();
  const { chromium } = createRequire(path.join(globals, 'x.js'))('playwright');
  mkdirSync(out, { recursive: true });
  mkdirSync('/storage/tmp-wildbrush', { recursive: true });
  const work = mkdtempSync('/storage/tmp-wildbrush/adventure-'); // not /tmp: that is memory on this PC
  const server = spawn('python3', ['-I', '-m', 'http.server', String(PORT), '--bind', '127.0.0.1', '--directory', path.resolve(build)],
    { cwd: work, stdio: 'ignore' });
  let chrome;
  try {
    let bytes = 0;
    for (const name of readdirSync(path.join(build, 'Build'))) bytes += statSync(path.join(build, 'Build', name)).size;
    result(bytes < 40e6, 'first download: ' + (bytes / 1e6).toFixed(1) + ' MB of build files (under 40)');
    const url = `http://127.0.0.1:${PORT}/`;
    await until(() => fetch(url).then(() => true, () => false), 30000);
    chrome = await chromium.launchPersistentContext(path.join(work, 'profile'), {
      executablePath: '/opt/google/chrome/chrome', headless: true, viewport: { width: W, height: H },
      args: ['--mute-audio', '--disable-extensions', '--use-angle=gl', '--enable-gpu', '--ignore-gpu-blocklist', '--enable-precise-memory-info']
    });
    await run(chrome, url, out);
    result(errors.length === 0, errors.length + ' errors in the console');
    for (const e of errors.slice(0, 20)) note(e);
  } catch (e) {
    result(false, 'stopped: ' + e.message);
  } finally {
    if (chrome) await chrome.close();
    server.kill();
    rmSync(work, { recursive: true, force: true });
  }
  console.log(failed ? failed + ' checks failed' : 'all checks passed');
  process.exit(failed ? 1 : 0);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await main();
