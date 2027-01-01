// The page's copy and paste (clip.js), without a browser:  node --test tools/browser/clip.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';

const clip = createRequire(import.meta.url)('../../Assets/WebGLTemplates/Wildbrush/clip.js');
const later = () => new Promise((ok) => setImmediate(ok));

function page({ write, read, command = false } = {}) {
  const heard = {}, shown = [];
  const node = () => ({
    children: [], on: {}, setAttribute() {}, focus() {}, select() {},
    appendChild(child) { this.children.push(child); },
    addEventListener(name, then) { this.on[name] = then; },
    remove() { const at = shown.indexOf(this); if (at >= 0) shown.splice(at, 1); },
  });
  const document = { createElement: node, execCommand: () => command, body: { appendChild: (n) => shown.push(n) } };
  const window = { addEventListener: (name, then) => { heard[name] = then; } };
  const navigator = write || read ? { clipboard: { writeText: write, readText: read } } : {};
  return { one: clip(window, document, navigator), heard, shown };
}
const yes = () => Promise.resolve(), no = () => Promise.reject(new Error('refused'));

test('copied only after it worked', async () => {
  const { one, shown } = page({ write: yes });
  one.copy('KFMR-TWXB');
  assert.equal(one.copied(), false);
  await later();
  assert.equal(one.copied(), true);
  assert.equal(shown.length, 0);
});

test('refused: the old way', async () => {
  const { one, shown } = page({ write: no, command: true });
  one.copy('words');
  await later();
  assert.equal(one.copied(), true);
  assert.equal(shown.length, 0);
});

test('both refused: a box with the words, and not "copied"', async () => {
  const { one, shown } = page({ write: no });
  one.copy('words');
  await later();
  assert.equal(one.copied(), false);
  assert.equal(one.boxed(), true);
  assert.equal(shown[0].children[1].value, 'words');
});

test('the Paste button reads the clipboard, or asks in a box', async () => {
  const allowed = page({ read: () => Promise.resolve('KFMR-TWXB') });
  allowed.one.paste();
  await later();
  assert.equal(allowed.one.pasted(), 'KFMR-TWXB');
  assert.equal(allowed.one.pasted(), null);
  const refused = page({ read: no });
  refused.one.paste();
  await later();
  const [, area, row] = refused.shown[0].children;
  area.value = 'abcd-efgh';
  row.children[0].on.click();
  assert.equal(refused.one.pasted(), 'abcd-efgh');
  assert.equal(refused.one.boxed(), false);
});

test('Ctrl+V and Cmd+V are kept from the game only while the code is wanted', () => {
  const { one, heard } = page();
  let stopped = 0;
  const key = (more) => heard.keydown({ key: 'v', stopImmediatePropagation: () => stopped++, ...more });
  key({ ctrlKey: true });
  assert.equal(stopped, 0);
  one.wants(true);
  key({ ctrlKey: true });
  key({ metaKey: true });
  key({});
  assert.equal(stopped, 2);
  heard.paste({ clipboardData: { getData: () => 'words' }, preventDefault() {} });
  assert.equal(one.pasted(), 'words');
});
