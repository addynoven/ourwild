import assert from "node:assert/strict";
import { test } from "node:test";
import { key, serve, sleep } from "./helpers.mjs";

test("start and join, also in small letters", async (t) => {
  const s = await serve(t);
  const ana = await s.start("  Ana ");
  assert.match(ana.code, /^[ABCDEFGHJKMNPQRSTUVWXYZ]{5}$/);
  assert.deepEqual(ana.hello.players, [{ slot: 0, name: "Ana", here: true }]);
  const ben = await s.join(ana.code.toLowerCase());
  assert.deepEqual(ben.hello, {
    is: "in",
    code: ana.code,
    slot: 1,
    host: 0,
    players: [
      { slot: 0, name: "Ana", here: true },
      { slot: 1, name: "Ben", here: true },
    ],
  });
  assert.deepEqual(await ana.next(), { is: "came", slot: 1, name: "Ben", again: false });
  assert.deepEqual(await s.health(), { ok: true, rooms: 1, players: 2 });
});

test("wrong code, then rate, also for the right one", async (t) => {
  const s = await serve(t, { wrongCodes: 3, wrongCodesWindow: 400 });
  const ana = await s.start();
  const c = await s.connect();
  const join = async (code) => {
    c.say({ do: "join", v: 1, code, name: "Ben", key: key() });
    return c.next();
  };
  for (let i = 0; i < 3; i++) assert.deepEqual(await join("?????"), { is: "no", why: "code" });
  assert.deepEqual(await join(ana.code), { is: "no", why: "rate" });
  await sleep(500);
  assert.equal((await join(ana.code)).is, "in");
});

test("a room holds four", async (t) => {
  const s = await serve(t);
  const ana = await s.start();
  for (let slot = 1; slot < 4; slot++) assert.equal((await s.join(ana.code)).hello.slot, slot);
  assert.deepEqual((await s.join(ana.code)).hello, { is: "no", why: "full" });
});

test("away, back to the same place, and left", async (t) => {
  const s = await serve(t, { guestAway: 500 });
  const ana = await s.start();
  const ben = await s.join(ana.code);
  const cat = await s.join(ana.code, "Cat");
  await ana.drain();

  ben.ws.terminate();
  assert.deepEqual(await ana.next(), { is: "away", slot: 1 });
  const back = await s.join(ana.code, "Ben", ben.key);
  assert.equal(back.hello.slot, 1);
  assert.deepEqual(await ana.next(), { is: "came", slot: 1, name: "Ben", again: true });

  // The same key while the old line is still open: the old one is closed, nobody is away.
  const twice = await s.join(ana.code, "Ben", ben.key);
  assert.equal(twice.hello.slot, 1);
  await back.closed;
  assert.deepEqual(await ana.drain(), [{ is: "came", slot: 1, name: "Ben", again: true }]);

  twice.ws.terminate();
  assert.deepEqual(await ana.next(), { is: "away", slot: 1 });
  assert.deepEqual(await ana.next(), { is: "left", slot: 1 });

  await cat.drain();
  cat.say({ do: "leave" });
  assert.deepEqual(await ana.next(), { is: "left", slot: 2 });
  assert.equal((await s.join(ana.code, "Dee")).hello.slot, 1);
});

test("the host comes back in time, or the room closes", async (t) => {
  const s = await serve(t, { hostAway: 500 });
  const ana = await s.start();
  const ben = await s.join(ana.code);

  ana.ws.terminate();
  assert.deepEqual(await ben.next(), { is: "away", slot: 0 });
  const back = await s.join(ana.code, "Ana", ana.key);
  assert.equal(back.hello.slot, 0);
  assert.equal((await ben.next()).again, true);
  await sleep(700);
  assert.deepEqual(await ben.drain(), []);

  back.ws.terminate();
  assert.equal((await ben.next()).is, "away");
  assert.deepEqual(await ben.next(), { is: "closed", why: "host left" });
  assert.equal((await s.health()).rooms, 0);
});

test("close and leave by the host end the room; a guest cannot close it", async (t) => {
  const s = await serve(t);
  for (const word of ["close", "leave"]) {
    const ana = await s.start();
    const ben = await s.join(ana.code);
    ben.say({ do: "close" });
    assert.deepEqual(await ben.next(), { is: "no", why: "bad" });
    ana.say({ do: word });
    assert.deepEqual(await ben.next(), { is: "closed", why: "host left" });
    assert.equal((await s.health()).rooms, 0);
  }
});

test("binary frames keep their order and say from whom", async (t) => {
  const s = await serve(t);
  const ana = await s.start();
  const ben = await s.join(ana.code);
  await ana.drain();
  for (let i = 0; i < 200; i++) ana.bytes(255, 3, i);
  for (let i = 0; i < 200; i++) assert.deepEqual([...(await ben.next())], [0, 3, i]);
  ben.bytes(0, 5, 9);
  assert.deepEqual([...(await ana.next())], [1, 5, 9]);
});

test("a guest reaches another guest only with Here", async (t) => {
  const s = await serve(t);
  const ana = await s.start();
  const ben = await s.join(ana.code);
  const cat = await s.join(ana.code, "Cat");
  await ana.drain();
  await ben.drain();

  ben.bytes(2, 5); // to Cat
  ben.bytes(255, 8); // to all
  ben.bytes(255, 1); // Here
  await ben.drain();
  assert.deepEqual((await cat.drain()).map((b) => [...b]), [[1, 1]]);
  assert.deepEqual((await ana.drain()).map((b) => [...b]), [[1, 1]]);

  ana.bytes(2, 6);
  await ana.drain();
  assert.deepEqual((await cat.drain()).map((b) => [...b]), [[0, 6]]);
  assert.deepEqual(await ben.drain(), []);
});

test("two rooms side by side hear only themselves", async (t) => {
  const s = await serve(t);
  const ana = await s.start();
  const eve = await s.start("Eve");
  const ben = await s.join(ana.code);
  const fay = await s.join(eve.code, "Fay");
  await ana.drain();
  await eve.drain();
  ana.bytes(255, 1);
  await ana.drain();
  assert.equal((await ben.drain()).length, 1);
  assert.deepEqual(await eve.drain(), []);
  assert.deepEqual(await fay.drain(), []);
});

test("logs hold no code, name or key", async (t) => {
  const s = await serve(t);
  const ana = await s.start("Zebulon");
  await s.join(ana.code, "Quimby");
  const all = s.lines.join("\n");
  assert.match(all, /room opened rooms=1 players=1/);
  for (const secret of [ana.code, ana.key, "Zebulon", "Quimby"]) assert.ok(!all.includes(secret));
});

test("a stopping server tells everyone", async (t) => {
  const s = await serve(t);
  const ana = await s.start();
  const idle = await s.connect();
  const stopped = s.server.stop();
  assert.deepEqual(await ana.next(), { is: "closed", why: "server" });
  assert.deepEqual(await idle.next(), { is: "closed", why: "server" });
  await stopped;
  s.server.stop = async () => {};
});
