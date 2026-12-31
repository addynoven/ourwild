// The browser's side of playing together and of keeping, without a browser:  node --test tools/browser/wire.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { spots } from './adventure.mjs';

/** Run a .jslib the way Emscripten sees it: a `$Name` in it is a variable its functions share. */
function library(file, around) {
  const lib = {};
  const source = readFileSync(new URL('../../Assets/Wildbrush/Features/' + file, import.meta.url), 'utf8');
  const mergeInto = (into, from) => {
    for (const [name, value] of Object.entries(from)) {
      if (name.startsWith('$')) globalThis[name.slice(1)] = value;
      else into[name] = value;
    }
  };
  const names = Object.keys(around);
  new Function('LibraryManager', 'mergeInto', ...names, source)({ library: lib }, mergeInto, ...names.map((n) => around[n]));
  return lib;
}

function wire() {
  const made = [];
  class Socket {
    constructor(address) {
      if (!/^wss?:/.test(address)) throw new Error('bad address');
      this.sent = [];
      made.push(this);
    }
    send(data) { this.sent.push(data); }
    close(code) { this.closed = code ?? true; }
  }
  const heap = new Uint8Array(1024);
  const lib = library('Adventure/Play/Together/BrowserWire.jslib',
    { WebSocket: Socket, HEAPU8: heap, UTF8ToString: (s) => s });
  return { lib, heap, made };
}

test('a line opens, carries text and bytes both ways, and says goodbye', () => {
  const { lib, heap, made } = wire();
  const id = lib.WildWireOpen('wss://example.invalid/room');
  assert.equal(lib.WildWireState(id), 1);
  lib.WildWireSend(id, 0, 0, 1, 1); // not yet open: dropped
  made[0].onopen();
  assert.equal(lib.WildWireState(id), 2);
  heap.set(new TextEncoder().encode('xxhello'), 10);
  lib.WildWireSend(id, 10, 2, 5, 1);
  lib.WildWireSend(id, 10, 0, 2, 0);
  assert.equal(made[0].sent[0], 'hello');
  assert.deepEqual([...made[0].sent[1]], [120, 120]);

  assert.equal(lib.WildWireNext(id), -1);
  made[0].onmessage({ data: 'hi' });
  made[0].onmessage({ data: new Uint8Array([7, 8, 9]).buffer });
  assert.equal(lib.WildWireNext(id), 2);
  assert.equal(lib.WildWireTake(id, 100), 1);
  assert.equal(lib.WildWireNext(id), 3);
  assert.equal(lib.WildWireTake(id, 200), 0);
  assert.deepEqual([...heap.slice(200, 203)], [7, 8, 9]);

  lib.WildWireClose(id);
  assert.equal(made[0].closed, 1000);
  assert.equal(lib.WildWireState(id), 0);
});

test('a cut line, a wrong address and too large a message are all Lost', () => {
  const { lib, made } = wire();
  const cut = lib.WildWireOpen('wss://example.invalid');
  made[0].onclose();
  assert.equal(lib.WildWireState(cut), 3);
  assert.equal(lib.WildWireState(lib.WildWireOpen('nonsense')), 3);
  const big = lib.WildWireOpen('ws://example.invalid');
  made[1].onopen();
  made[1].onmessage({ data: new ArrayBuffer(128 * 1024 + 1) });
  assert.equal(lib.WildWireState(big), 3);
  assert.equal(lib.WildWireNext(big), -1);
});

test('keeping never runs two writes to storage at once, and none is lost', () => {
  const running = [];
  const lib = library('Studio/Web/Page.jslib',
    { FS: { syncfs: (populate, done) => running.push(done) }, window: {}, document: {}, console: { warn() {} } });
  lib.WildFlush();
  lib.WildFlush();
  lib.WildFlush();
  assert.equal(running.length, 1);
  running.shift()(null);
  assert.equal(running.length, 1); // what was asked meanwhile, once
  running.shift()(null);
  assert.equal(running.length, 0);
});

test('the adventure script clicks where the page draws its words', () => {
  assert.deepEqual(spots(1280, 720).goOn, { x: 380, y: 510 });
  assert.deepEqual(spots(1280, 720).setOut, { x: 890, y: 530 });
});
