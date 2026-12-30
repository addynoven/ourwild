// The browser checks of a Web build, in a private, muted Chrome, against a sharing server on this computer.
//   node tools/browser/check.mjs Builds/web-next Shots/web [sea | tools | page]
// "tools" (every brush and thing) and "page" (speed, sharing, older worlds, the bay) are the two halves of the whole
// check and may run at the same time, each with its own picture folder.
// With "sea": only the sea brush, what stands in or beside the sea, and the sliders panel.
// Every brush and thing is checked by saving the world as a file and comparing it with the one before.
// Not checked here: climbing the lighthouse (the page cannot say where the walker is), sound, a real mouse.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, statSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import path from 'node:path';

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname), '../..');
const globals = execFileSync('npm', ['root', '-g'], { encoding: 'utf8' }).trim();
const { chromium } = createRequire(path.join(globals, 'x.js'))('playwright');

const [build, out, part] = process.argv.slice(2);
if (!build || !out) { console.error('usage: check.mjs <web build> <picture folder>'); process.exit(2); }
mkdirSync(out, { recursive: true });
mkdirSync('/storage/tmp-wildbrush', { recursive: true });
const work = mkdtempSync('/storage/tmp-wildbrush/web-'); // not /tmp: that is memory on this PC
const PORT = part === 'tools' ? 8792 : 8791, GAME = `http://127.0.0.1:${PORT}/`, SERVER = 'http://127.0.0.1:8787';
const W = 1600, H = 900;
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

let failed = 0;
function result(ok, what) {
  if (!ok) failed++;
  console.log((ok ? 'ok    ' : 'FAIL  ') + what);
}

// ---- the two servers ----

const children = [];
function start(command, args, cwd) {
  const child = spawn(command, args, { cwd, stdio: 'ignore', detached: true });
  children.push(child);
}
function stopAll() {
  for (const child of children) { try { process.kill(-child.pid); } catch {} }
}
async function reach(url) {
  for (let i = 0; i < 120; i++) {
    try { await fetch(url); return; } catch { await sleep(500); }
  }
  throw new Error('no answer from ' + url);
}

// ---- the toolbar, as Toolbar.cs places it (10 buttons, 3 groups) ----

const size = Math.max(30, H / 24);
const bar = (i) => {
  const gap = size * .8, width = 10 * size + 9 * gap;
  return { x: (W - width) / 2 + i * (size + gap), y: H - size * 1.9, s: size };
};
const group = (g) => {
  const s = size * .8, first = bar(0);
  return { x: first.x - (3 - g) * s * 1.9 - size * .5, y: first.y + (size - s) / 2, s };
};
const member = (g, i, n) => {
  const under = group(g), s = under.s, gap = s * .22, width = n * (s + gap) - gap;
  return { x: Math.max(gap, under.x + s / 2 - width / 2) + i * (s + gap), y: bar(0).y - s * 1.5, s };
};
const choice = (i) => {
  const s = size * .9, gap = s * .22, under = bar(8);
  return { x: under.x + size / 2 - s * 1.5 - gap + i * (s + gap), y: under.y - s * 1.35, s };
};
const press = (page, r) => page.mouse.click(r.x + r.s / 2, r.y + r.s / 2, { delay: 120 });

// ---- the page ----

const errors = [];
function watch(page, name) {
  page.on('pageerror', (e) => errors.push(name + ': ' + e.message));
  page.on('console', (m) => {
    if (m.type() === 'error' || /Exception|Shader error/i.test(m.text())) errors.push(name + ': ' + m.text().slice(0, 200));
  });
  page.on('dialog', (d) => d.accept());
}
async function open(page, url) {
  const before = Date.now();
  await page.goto(url);
  await page.locator('#loading').waitFor({ state: 'hidden', timeout: 180000 });
  const took = (Date.now() - before) / 1000;
  await sleep(3000);
  return took;
}
const picture = (page, name) => page.screenshot({ path: path.join(out, name + '.png') });

/** The world as the game would save it to a file, unpacked. */
async function save(page) {
  await page.locator('#share').click();
  const [download] = await Promise.all([page.waitForEvent('download'), page.locator('#save-file').click()]);
  const bytes = readFileSync(await download.path());
  await page.getByRole('button', { name: 'Close' }).click();
  await sleep(500);
  return gunzipSync(bytes);
}

async function drag(page, from, to) {
  await page.mouse.move(from[0], from[1]);
  await sleep(200);
  await page.mouse.down();
  for (let i = 1; i <= 12; i++) {
    await page.mouse.move(from[0] + (to[0] - from[0]) * i / 12, from[1] + (to[1] - from[1]) * i / 12);
    await sleep(60);
  }
  await sleep(300);
  await page.mouse.up();
  await sleep(1200);
}
async function key(page, name) {
  await page.keyboard.press(name, { delay: 120 });
  await sleep(700);
}

/** Use the tool in hand at the first of these places where it does something; then undo and redo it. */
async function tried(page, what, places) {
  const before = await save(page);
  for (const [from, to] of places) {
    await drag(page, from, to ?? from);
    const after = await save(page);
    if (after.equals(before)) continue;
    await key(page, 'Control+z');
    const undone = await save(page);
    await key(page, 'Control+y');
    const redone = await save(page);
    result(undone.equals(before) && redone.equals(after), what + ': changes the world, undo and redo give it back');
    return;
  }
  result(false, what + ': changed nothing at ' + places.length + ' places');
}

const land = [[[520, 420], [640, 450]], [[640, 560], [760, 580]], [[500, 640], [600, 660]], [[800, 350], [900, 380]]];
const water = [[1150, 420], [1250, 520], [1100, 300], [1350, 650], [1050, 600], [1000, 450]].map((p) => [p]);
// Along the shore, for what needs both land and sea.
const shore = [];
for (let x = 700; x <= 1200; x += 50) for (const y of [450, 550, 350]) shore.push([[x, y]]);

/** The sliders panel, as StudioScreen.Shaping.cs places it: its bottom slider takes clicks, clear of the page's buttons. */
async function sliders(page, w, h) {
  await page.setViewportSize({ width: w, height: h });
  await sleep(3000);
  await page.locator('#game').focus();
  await key(page, '1');
  const small = Math.max(11, Math.floor(h / 80)), pad = small * .6, left = w - small * 19 - pad;
  const icon = Math.max(30, h / 24), last = (w - (10 * icon + 9 * icon * .8)) / 2 + 9 * icon * 1.8 + icon / 2;
  const bottom = Math.min(last + icon > left ? h - icon * 3.8 : h - pad, h - 64);
  const y = bottom - pad - small, ends = [left + small * 5.2 + 2, left + small * 13.2 - 2];
  const clip = { x: left, y: bottom - pad - small * 2, width: small * 19, height: small * 2 };
  let free = true;
  for (const x of ends) free &&= await page.evaluate(([x, y]) => document.elementFromPoint(x, y)?.id === 'game', [x, y]);
  const seen = [];
  for (const x of ends) {
    await page.mouse.click(x, y, { delay: 120 });
    await sleep(1000);
    seen.push(await page.screenshot({ clip }));
  }
  result(free && !seen[0].equals(seen[1]), 'sliders take the mouse in a ' + w + ' x ' + h + ' window');
  await picture(page, 'sliders-' + w);
}

async function seaOnly(page) {
  await picture(page, 's1-sea');
  for (const [i, name, places] of [[0, 'pier', shore], [1, 'boat', water]]) {
    await key(page, '9');
    await press(page, choice(i));
    await sleep(500);
    await tried(page, name, places);
  }
  for (const [i, name] of [[6, 'shell'], [7, 'driftwood']]) {
    await press(page, group(2));
    await sleep(500);
    await press(page, member(2, i, 8));
    await sleep(500);
    await tried(page, name, shore);
  }
  await picture(page, 's2-things');
  await sliders(page, W, H);
  await sliders(page, 1000, 600);
}

async function main() {
  start('python3', ['-I', '-m', 'http.server', String(PORT), '--bind', '127.0.0.1', '--directory', path.resolve(build)], work);
  const server = path.join(root, 'server'), state = path.join(work, 'server');
  if (part !== 'tools') {
  execFileSync('npx', ['wrangler', 'd1', 'execute', 'DB', '--local', '--persist-to', state, '--file', 'schema.sql'],
    { cwd: server, stdio: 'ignore' });
  start('npx', ['wrangler', 'dev', '--local', '--port', '8787', '--persist-to', state, '--var', 'HASH_SECRET:local'], server);
  }
  await reach(GAME);
  if (part !== 'tools') await reach(SERVER);

  const chrome = await chromium.launchPersistentContext(path.join(work, 'profile'), {
    executablePath: '/opt/google/chrome/chrome', headless: true, viewport: { width: W, height: H }, acceptDownloads: true,
    args: ['--mute-audio', '--disable-extensions', '--use-angle=gl', '--enable-gpu', '--ignore-gpu-blocklist']
  });
  try {
    const page = await chrome.newPage();
    watch(page, 'painting');
    const took = await open(page, GAME);
    let bytes = 0;
    const files = path.join(build, 'Build');
    for (const name of readdirSync(files)) bytes += statSync(path.join(files, name)).size;
    result(bytes < 20e6, 'download: ' + (bytes / 1e6).toFixed(1) + ' MB of build files (under 20)');
    result(took < 40, 'loading from this computer: ' + took.toFixed(1) + ' s');
    await picture(page, '01-start');

    // Time stands still, or no two saves would be the same.
    await page.locator('#game').focus();
    await page.keyboard.down('t');
    await sleep(2500);
    await page.keyboard.up('t');
    await sleep(1000);
    const still = await save(page);
    await sleep(2000);
    result(still.equals(await save(page)), 'two saves of an untouched world are the same');

    await key(page, '7'); // sea, down the right side
    for (let i = 0; i < 6; i++) await key(page, ']');
    // Drags must start on the land: the top of the picture is sky.
    await drag(page, [1250, 720], [1250, 420]);
    await drag(page, [1450, 720], [1450, 420]);
    result(!(await save(page)).equals(still), 'sea paints');
    for (let i = 0; i < 4; i++) await key(page, '[');

    if (part === 'sea') { await seaOnly(page); return; }

    if (part !== 'page') {
    const names = ['hills', 'water', 'forest', 'meadow', 'rocks', 'cabin'];
    for (let i = 0; i < names.length; i++) {
      await key(page, String(i + 1));
      await tried(page, names[i], land);
    }
    await key(page, '8');
    await tried(page, 'cliff', land);
    const groups = [['shape', ['raise', 'lower', 'push', 'smooth', 'flatten', 'roughen']],
      ['ground', ['sand', 'grass', 'bare rock', 'natural']]];
    for (let g = 0; g < groups.length; g++) {
      const [, tools] = groups[g];
      for (let i = 0; i < tools.length; i++) {
        await press(page, group(g));
        await sleep(500);
        await press(page, member(g, i, tools.length));
        await sleep(500);
        // Smoothing and returning to nature need something to undo; the cliff and paint strokes before give it.
        await tried(page, tools[i], land);
      }
    }
    await picture(page, '02-brushes');

    const built = ['pier', 'boat', 'lighthouse'], places = [shore, water, water];
    for (let i = 0; i < built.length; i++) {
      await key(page, '9');
      await press(page, choice(i));
      await sleep(500);
      await tried(page, built[i], places[i]);
    }
    const single = ['rock', 'boulder', 'sea stack', 'tree', 'bush', 'plant', 'shell', 'driftwood'];
    const bySea = ['sea stack', 'shell', 'driftwood'];
    for (let i = 0; i < single.length; i++) {
      await press(page, group(2));
      await sleep(500);
      await press(page, member(2, i, single.length));
      await sleep(500);
      await tried(page, single[i], !bySea.includes(single[i]) ? land : single[i] === 'sea stack' ? water : shore);
    }
    await key(page, 'e');
    await tried(page, 'erase', land);
    await picture(page, '03-things');

    const last = await save(page);
    await sleep(2000);
    await page.reload();
    await page.locator('#loading').waitFor({ state: 'hidden', timeout: 180000 });
    await sleep(3000);
    await page.locator('#game').focus();
    const again = await save(page);
    result(again.length === last.length, 'reload keeps the world (' + again.length + ' bytes, before ' + last.length + ')');
    await picture(page, '04-reloaded');

    }
    if (part === 'tools') return;

    const speed = () => page.evaluate(() => new Promise((done) => {
      let frames = 0;
      const from = performance.now();
      (function tick() {
        frames++;
        if (performance.now() - from < 6000) requestAnimationFrame(tick); else done(frames / 6);
      })();
    }));
    const normal = await speed();
    const cdp = await chrome.newCDPSession(page);
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: 4 });
    await sleep(8000);
    const slow = await speed();
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: 1 });
    result(normal > 20 && slow > 8, `frames a second: ${normal.toFixed(0)}, ${slow.toFixed(0)} with a 4 times slower processor`);

    await page.locator('#share').click();
    await page.locator('#share-go').click();
    const link = await page.locator('#share-link').inputValue({ timeout: 30000 });
    result(/\?w=\w{10}$/.test(link), 'share gives a link');
    const visit = await chrome.newPage();
    watch(visit, 'visit');
    await open(visit, link);
    result(!(await visit.locator('#visit-failed').count()), 'the shared world opens');
    await picture(visit, '05-shared');
    await visit.close();

    // Worlds saved by older versions, shared and opened.
    const old = path.join(server, 'test/worlds');
    for (const name of readdirSync(old).filter((n) => n.endsWith('.wild'))) {
      const answer = await fetch(SERVER + '/api/worlds?name=old&maker=&first=', { method: 'POST', body: readFileSync(path.join(old, name)) });
      const made = await answer.json();
      const at = await chrome.newPage();
      watch(at, name);
      await open(at, GAME + '?w=' + made.id);
      result(answer.ok && !(await at.locator('#visit-failed').count()), 'older world ' + name + ' opens');
      await picture(at, '06-old-' + name.replace('.wild', ''));
      await at.close();
    }

    const bay = await chrome.newPage();
    watch(bay, 'bay');
    await open(bay, GAME + '?world=lighthouse-bay');
    await picture(bay, '07-bay');
    await bay.mouse.click(W / 2, H / 2);
    await sleep(3000);
    await bay.keyboard.down('w');
    await sleep(3000);
    await bay.keyboard.up('w');
    await picture(bay, '08-bay-walked');
  } finally {
    await chrome.close();
  }
  result(errors.length === 0, errors.length + ' errors in the console');
  for (const e of errors.slice(0, 20)) console.log('      ' + e);
}

try {
  await main();
} catch (e) {
  failed++;
  console.log('FAIL  stopped: ' + e.message);
} finally {
  stopAll();
  await sleep(1000);
  rmSync(work, { recursive: true, force: true });
}
console.log(failed ? failed + ' checks failed' : 'all checks passed');
process.exit(failed ? 1 : 0);
