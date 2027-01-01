// The gestures of the page, without a browser:  node --test tools/browser/touch.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { readFileSync } from 'node:fs';

const { painter, stick, isTap, forStick, adventureButtons } = createRequire(import.meta.url)('../../Assets/WebGLTemplates/Wildbrush/touch.js');

function hand() {
  const said = [];
  return { said, words: () => said.map((s) => s[0]), brush: painter((word, n) => said.push([word, n])) };
}

test('two fingers coming down one after the other leave no dab', () => {
  const h = hand();
  h.brush.down(1, 100, 100, 0);
  h.brush.move(1, 103, 101, 30);
  h.brush.down(2, 200, 100, 60);
  h.brush.move(2, 260, 100, 80);
  h.brush.up(1, 103, 101);
  h.brush.move(2, 300, 100, 100);
  h.brush.up(2, 300, 100);
  assert.deepEqual([...new Set(h.words())], ['pinch']);
});

test('spreading two fingers zooms and twisting turns', () => {
  const h = hand();
  h.brush.down(1, 100, 100, 0);
  h.brush.down(2, 200, 100, 1);
  h.brush.move(2, 300, 100, 20);
  assert.deepEqual(h.said.at(-1), ['pinch', [50, 0, 2, 0]]);
  h.brush.move(2, 100, 300, 40);
  assert.equal(Math.round(h.said.at(-1)[1][3]), 90);
});

test('one finger paints from where it came down', () => {
  const h = hand();
  h.brush.down(1, 100, 100, 0);
  h.brush.move(1, 130, 100, 20);
  h.brush.move(1, 160, 100, 40);
  h.brush.up(1, 160, 100);
  assert.deepEqual(h.said, [['down', [100, 100]], ['drag', [130, 100]], ['drag', [160, 100]], ['up', [160, 100]]]);
});

test('a tap is one dab and a held finger paints', () => {
  const tapped = hand();
  tapped.brush.down(1, 50, 60, 0);
  tapped.brush.up(1, 50, 60);
  assert.deepEqual(tapped.words(), ['down', 'up']);
  const held = hand();
  held.brush.down(1, 50, 60, 0);
  held.brush.tick(100);
  assert.deepEqual(held.words(), []);
  held.brush.tick(400);
  assert.deepEqual(held.words(), ['down']);
});

test('the stick rests in the middle, walks, and runs far out', () => {
  assert.deepEqual([stick(3, 3, 64).x, stick(3, 3, 64).y], [0, 0]);
  const walk = stick(0, -32, 64);
  assert.deepEqual([walk.x, walk.y, walk.run], [0, 0.5, 0]);
  const run = stick(0, -200, 64);
  assert.deepEqual([run.y, run.run, run.knobY], [1, 1, -64]);
});

test('a short touch that stays put is a tap, a drag or a rest is not', () => {
  assert.ok(isTap(120, 3));
  assert.ok(!isTap(120, 30));
  assert.ok(!isTap(800, 0));
});

test('the stick comes under a thumb in the left lower part only', () => {
  assert.ok(forStick(100, 300, 870, 400));
  assert.ok(!forStick(600, 300, 870, 400));
  assert.ok(!forStick(100, 60, 870, 400));
});

test('the adventure\'s buttons type the keys of the computer', () => {
  const idle = adventureButtons({ act: '', thumbs: [] });
  assert.deepEqual([idle.use, idle.held, idle.extras], ['', '', []]);
  const fishing = adventureButtons({ act: '', fishing: true, rod: true,
    thumbs: [{ key: 'Digit1', name: 'Axe', held: false }, { key: 'Digit2', name: 'Rod', held: true }] });
  assert.equal(fishing.use, 'Draw in');
  assert.equal(fishing.held, 'Rod');
  assert.deepEqual(fishing.extras, [['Stop', 'press Escape'], ['Put back', 'press F']]);
  assert.deepEqual(fishing.tools.map((t) => t.say), ['press Digit1', 'press Digit2']);
  assert.deepEqual(adventureButtons({ act: 'Sow', rod: true, seeds: true }).extras, [['Bait', 'press B'], ['Other seed', 'wheel']]);
  const afloat = adventureButtons({ act: 'Get out', rod: true, boat: 'Cast' });
  assert.deepEqual([afloat.use, afloat.boat, afloat.extras], ['Get out', 'Cast', [['Bait', 'press B']]]);
  assert.deepEqual(adventureButtons({ act: 'Get out', rod: true, boat: 'Draw in' }).extras, [['Stop', 'press Escape']]);
  assert.equal(idle.boat, '');
  assert.deepEqual(idle.books.map((b) => b[0]), ['Bag', 'Map', 'Book', 'Plans']);
});

/** Just enough of a page for wildtouch to build itself in. */
function page() {
  class Node {
    constructor() {
      this.childNodes = []; this.style = {}; this.hidden = false; this.on = {}; this.attributes = {};
      const names = new Set();
      this.classList = { add: (...n) => n.forEach((x) => names.add(x)), remove: (...n) => n.forEach((x) => names.delete(x)),
        toggle: (n, to) => (to ?? !names.has(n)) ? names.add(n) : names.delete(n), contains: (n) => names.has(n) };
    }
    appendChild(child) { this.childNodes.push(child); return child; }
    get lastChild() { return this.childNodes.at(-1); }
    set textContent(words) { this.childNodes = []; this.words = words; }
    get textContent() { return this.words; }
    setAttribute(name, value) { this.attributes[name] = value; }
    addEventListener(type, act) { (this.on[type] ??= []).push(act); }
    fire(type) { (this.on[type] ?? []).forEach((act) => act({ type, pointerId: 1 })); }
    setPointerCapture() {}
    querySelector() { return new Node(); }
    getBoundingClientRect() { return { left: 0, top: 0, width: 800, height: 400, bottom: 400 }; }
    find(label) { return this.attributes['aria-label'] === label ? this : this.childNodes.map((c) => c.find(label)).find(Boolean); }
  }
  return { Node, document: { createElement: () => new Node(), createElementNS: () => new Node() } };
}

test('in an adventure the page holds E and opens bag, map and book', () => {
  const { Node, document } = page(), source = readFileSync(new URL('../../Assets/WebGLTemplates/Wildbrush/touch.js', import.meta.url), 'utf8');
  const root = { document, addEventListener() {} };
  new Function('window', 'document', 'setInterval', source)(root, document, () => {});
  const stage = new Node(), sent = [];
  const touch = root.wildtouch(stage, new Node(), true, 1);
  touch.game((line) => sent.push(line));
  const walking = { mode: 'walk', adventure: true, tools: [], tool: 0, act: 'Warm hands', thumbs: [{ key: 'Digit1', name: 'Axe', held: true }] };
  touch.state(walking);
  const use = stage.find('use');
  use.fire('pointerdown');
  touch.state({ ...walking, act: '' }); // the offer is gone while the finger still holds
  assert.equal(use.hidden, false);
  use.fire('pointerup');
  assert.deepEqual(sent.slice(1), ['key E 1', 'key E 0']);
  for (const label of ['tools', 'bag, map, book and plans']) assert.ok(stage.find(label), label);
  const bag = stage.find('Bag');
  bag.fire('pointerdown');
  bag.fire('pointerup');
  assert.equal(sent.at(-1), 'press I');
});
