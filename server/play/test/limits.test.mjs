import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { connect } from "node:net";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import WebSocket from "ws";
import { key, serve, sleep } from "./helpers.mjs";

/** A room with a guest, and a second room that must not notice anything. */
async function table(t, settings) {
  const s = await serve(t, settings);
  const ana = await s.start();
  const ben = await s.join(ana.code);
  const eve = await s.start("Eve");
  const fay = await s.join(eve.code, "Fay");
  await ana.drain();
  await eve.drain();
  const untouched = async () => {
    eve.bytes(255, 3);
    assert.deepEqual([...(await fay.next())], [0, 3]);
  };
  return { s, ana, ben, untouched };
}

test("broken JSON and unknown words are refused, the line stays", async (t) => {
  const s = await serve(t);
  const c = await s.connect();
  for (const text of ["{", "null", "7", "[]", '{"do":"dance"}', '{"do":"ping","t":"x"}']) {
    c.say(text);
    assert.deepEqual(await c.next(), { is: "no", why: "bad" }, text);
  }
  c.say({ do: "ping", t: 123 });
  assert.deepEqual(await c.next(), { is: "pong", t: 123 });
});

test("frames before start go nowhere", async (t) => {
  const s = await serve(t);
  const c = await s.connect();
  c.bytes(255, 1);
  c.say({ do: "leave" });
  c.say({ do: "close" });
  assert.deepEqual(await c.drain(), [{ is: "no", why: "bad" }]);
  c.say({ do: "start", v: 1, name: "Ana", key: key() });
  assert.equal((await c.next()).is, "in");
});

test("version, name and key", async (t) => {
  const s = await serve(t);
  const c = await s.connect();
  const start = async (change) => {
    c.say({ do: "start", v: 1, name: "Ana", key: key(), ...change });
    return c.next();
  };
  assert.equal((await start({ v: 2 })).why, "version");
  for (const name of ["", "   ", "a".repeat(17), "a\nb", 5]) assert.equal((await start({ name })).why, "name");
  assert.equal((await start({ key: "abc" })).why, "bad");
  assert.equal((await start({ name: "a".repeat(16) })).is, "in");
});

test("no more rooms than allowed", async (t) => {
  const s = await serve(t, { maxRooms: 2 });
  await s.start();
  await s.start();
  const c = await s.connect();
  c.say({ do: "start", v: 1, name: "Ana", key: key() });
  assert.deepEqual(await c.next(), { is: "no", why: "busy" });
});

test("no more connections from one address than allowed", async (t) => {
  const s = await serve(t, { perAddress: 3 });
  for (let i = 0; i < 3; i++) await s.connect();
  const fourth = await s.connect();
  assert.deepEqual(await fourth.next(), { is: "no", why: "busy" });
  await fourth.closed;
  await (await s.connect()).closed;
});

test("idle plain connections from one address are cut too", async (t) => {
  const s = await serve(t, { perAddress: 2 });
  const open = [];
  t.after(() => open.forEach((socket) => socket.destroy()));
  const dial = async () => {
    const socket = connect(s.server.port, "127.0.0.1");
    open.push(socket);
    socket.on("error", () => {});
    await new Promise((resolve) => socket.once("connect", resolve));
    return socket;
  };
  for (let i = 0; i < 4; i++) await dial();
  const fifth = await dial();
  await new Promise((resolve) => fifth.once("close", resolve));
});

test("a frame too big", async (t) => {
  const { ana, ben, untouched } = await table(t);
  ana.ws.send(Buffer.alloc(64 * 1024, 255));
  assert.equal((await ben.next()).length, 64 * 1024);
  ben.ws.send(Buffer.alloc(64 * 1024 + 1));
  assert.deepEqual(await ben.next(), { is: "no", why: "size" });
  await ben.closed;
  assert.deepEqual(await ana.next(), { is: "away", slot: 1 });
  ana.ws.send(Buffer.alloc(1024 * 1024));
  assert.equal(await ana.closed, 1009);
  await untouched();
});

test("too many bytes a second; the host may send more", async (t) => {
  const { ana, ben, untouched } = await table(t, {
    guestBytesPerSecond: 1000,
    hostBytesPerSecond: 20_000,
    rateSeconds: 2,
  });
  for (let i = 0; i < 10; i++) ana.ws.send(Buffer.alloc(1000, 255));
  for (let i = 0; i < 10; i++) await ben.next();
  for (let i = 0; i < 3; i++) ben.ws.send(Buffer.alloc(1000));
  assert.deepEqual(await ben.next(), { is: "no", why: "rate" });
  await ben.closed;
  await untouched();
});

test("a flood of empty frames counts too", async (t) => {
  const { ben, untouched } = await table(t, { guestBytesPerSecond: 1000, rateSeconds: 1 });
  for (let i = 0; i < 100; i++) ben.ws.send(Buffer.alloc(0));
  assert.deepEqual(await ben.next(), { is: "no", why: "rate" });
  await untouched();
});

test("a silent line is cut, one that answers pings stays", async (t) => {
  const s = await serve(t, { pingEvery: 50, silentAfter: 250, sweepEvery: 20 });
  const alive = await s.connect();
  const dumb = await s.connect({ autoPong: false });
  await dumb.closed;
  await sleep(300);
  assert.equal(alive.ws.readyState, WebSocket.OPEN);
});

test("a receiver who does not read is closed, others are not", async (t) => {
  const { s, ana, ben, untouched } = await table(t, {
    maxWaiting: 256 * 1024,
    hostBytesPerSecond: 1e9,
  });
  const cat = await s.join(ana.code, "Cat");
  await ana.drain();
  cat.ws.pause();
  let away;
  for (let i = 0; i < 2000 && !away; i++) {
    ana.ws.send(Buffer.alloc(32 * 1024, 2)); // to Cat only
    if (i % 20 === 0) away = (await ana.drain()).find((m) => m.is === "away");
  }
  assert.deepEqual(away, { is: "away", slot: 2 });
  ana.bytes(1, 3);
  let got = await ben.next();
  while (!Buffer.isBuffer(got)) got = await ben.next();
  assert.deepEqual([...got], [0, 3]);
  await untouched();
});

test("SIGTERM: everyone is told and the process ends well", async () => {
  const main = fileURLToPath(new URL("../dist/main.js", import.meta.url));
  const child = spawn(process.execPath, [main], { env: { ...process.env, PORT: "0", HOST: "" } });
  const exit = new Promise((resolve) => child.on("exit", resolve));
  try {
    const port = await new Promise((resolve) => {
      child.stdout.on("data", (data) => {
        const found = /listening on 127\.0\.0\.1:(\d+)/.exec(data);
        if (found) resolve(found[1]);
      });
    });
    const ws = new WebSocket(`ws://127.0.0.1:${port}/play`);
    await new Promise((resolve) => ws.once("open", resolve));
    const told = new Promise((resolve) => ws.once("message", (data) => resolve(JSON.parse(data))));
    child.kill("SIGTERM");
    assert.deepEqual(await told, { is: "closed", why: "server" });
    assert.equal(await exit, 0);
  } finally {
    child.kill("SIGKILL");
  }
});
