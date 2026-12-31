// The WebSocket tables and "who leads" of docs/adventure-valley.md, section 2.
import { after, afterEach, before, test } from "node:test";
import assert from "node:assert/strict";
import { key, serve, sleep } from "./helpers.mjs";

let server;
before(async () => (server = await serve(8932)));
after(() => server.stop());
afterEach(() => server.hangUp());

const texts = (messages) => messages.filter((m) => !Buffer.isBuffer(m));
const frames = (messages) => messages.filter(Buffer.isBuffer).map((b) => [...b]);

test("entering: the first leads and gets the time away, the next ones do not", async () => {
  const { code, key: owner } = await server.valley({ version: 7 });
  await sleep(2100);
  const ana = await server.enter(code, "Ana", owner);
  const { away, ...first } = ana.in;
  assert.deepEqual(first,
    { is: "in", slot: 0, lead: 0, turn: 1, passed: 7, players: [{ slot: 0, name: "Ana", here: true }] });
  assert.ok(away >= 2 && away < 10, `away ${away}`);
  const ben = await server.enter(code, "Ben");
  assert.deepEqual([ben.in.slot, ben.in.lead, ben.in.turn, ben.in.away], [1, 0, 1, 0]);
  assert.deepEqual(ben.in.players, [{ slot: 0, name: "Ana", here: true }, { slot: 1, name: "Ben", here: true }]);
  assert.deepEqual(await ana.next(), { is: "came", slot: 1, name: "Ben" });
  ben.say({ do: "leave" });
  assert.deepEqual(await ana.next(), { is: "gone", slot: 1 });
});

test("four are members for good; a fifth is turned away", async () => {
  const { code, games } = await server.full(4);
  assert.deepEqual(games.map((g) => g.in.slot), [0, 1, 2, 3]);
  assert.equal((await server.enter(code, "Eve")).in.why, "full");
  games[2].say({ do: "leave" });
  await games[0].until("gone");
  assert.equal((await server.enter(code, "Eve")).in.why, "full");
  const cam = await server.enter(code, "Cam", games[2].key);
  assert.deepEqual([cam.in.is, cam.in.slot], ["in", 2]);
});

test("text a game may send", async () => {
  const { code } = await server.valley();
  const game = await server.line(code);
  for (const [sent, why] of [
    ["{", "bad"],
    [{ do: "dance" }, "bad"],
    [{ do: "enter", v: 1, name: "Ben", key: key() }, "version"],
    [{ do: "enter", v: 2, name: "  ", key: key() }, "name"],
    [{ do: "enter", v: 2, name: "Ben", key: "short" }, "bad"],
    [{ do: "quiet" }, "bad"],
  ]) {
    game.say(sent);
    assert.deepEqual(await game.next(), { is: "no", why }, JSON.stringify(sent));
  }
  game.say({ do: "ping", t: 123 });
  assert.deepEqual(await game.next(), { is: "pong", t: 123 });
});

test("signal: passed on with the right from, dropped when invalid, and never counts as hearing the leader", async () => {
  const { code, games: [ana, ben, cam] } = await server.full(3);
  const stranger = await server.line(code);
  const max = "o" + "x".repeat(7999);

  // Before enter: dropped without an answer.
  stranger.say({ do: "signal", to: 0, line: 1, s: "o1" });
  assert.deepEqual(await stranger.drain(), []);

  // Valid signal: forwarded only to target with sender's real slot.
  ben.say({ do: "signal", to: 2, line: 7, s: max });
  assert.deepEqual(await ben.drain(), []);
  assert.deepEqual(await ana.drain(), []);
  assert.deepEqual(await cam.drain(), [{ is: "signal", from: 1, line: 7, s: max }]);

  // Dropped without answer: seat not in, to oneself, too long, unknown fields, bad shape.
  for (const bad of [
    { do: "signal", to: 3, line: 1, s: "o" },
    { do: "signal", to: 4, line: 1, s: "o" },
    { do: "signal", to: -1, line: 1, s: "o" },
    { do: "signal", to: 1, line: 1, s: "o" },
    { do: "signal", to: 2, line: 1, s: "o" + "x".repeat(8000) },
    { do: "signal", to: 2, line: 1, s: "" },
    { do: "signal", to: 2, line: 1.5, s: "o" },
    { do: "signal", to: 2, line: -1, s: "o" },
    { do: "signal", to: 2, line: 1, s: "o", extra: true },
    { do: "signal", to: 2, line: 1, s: "o", from: 0 },
  ]) {
    ben.say(bad);
  }
  assert.deepEqual(await ben.drain(), []);
  assert.deepEqual(await ana.drain(), []);
  assert.deepEqual(await cam.drain(), []);

  // Does not count as hearing from the leader.
  const turn = ana.in.turn;
  await sleep(600);
  ana.say({ do: "signal", to: 1, line: 2, s: "o2" });
  await sleep(600);
  assert.deepEqual(await ben.drain(), [{ is: "signal", from: 0, line: 2, s: "o2" }]);
  ben.quiet(turn);
  assert.deepEqual(await ben.until("leads"), { is: "leads", slot: 1, turn: turn + 1, passed: 100 });
});

test("signal: at most 120 a line in 10 seconds, more are dropped and the line stays open", async () => {
  const { games: [ana, ben] } = await server.full(2);
  for (let i = 0; i < 125; i++) ana.say({ do: "signal", to: 1, line: i, s: `c${i}` });
  assert.deepEqual(await ana.drain(), []);
  const got = await ben.drain();
  assert.equal(got.length, 120);
  assert.deepEqual([got[0], got[119]],
    [{ is: "signal", from: 0, line: 0, s: "c0" }, { is: "signal", from: 0, line: 119, s: "c119" }]);
  ana.say({ do: "ping", t: 9 });
  assert.deepEqual(await ana.next(), { is: "pong", t: 9 });
});

test("frames: to one, to all, in one order, and only the leader's kinds from the leader", async () => {
  const { games: [ana, ben, cam] } = await server.full(3);
  ben.bytes(255, 1, 42);
  ben.bytes(0, 5, 1);
  ben.bytes(2, 9, 9);
  await ben.drain();
  assert.deepEqual(frames(await ana.drain()), [[1, 1, 42], [1, 5, 1]]);
  assert.deepEqual(frames(await cam.drain()), [[1, 1, 42], [1, 9, 9]]);

  for (const kind of [2, 3, 6, 7, 33]) ben.bytes(255, kind, 1, 0, 0, 0, 9, 0, 0, 0);
  ben.bytes(255, 32, 1);
  ben.bytes(2, 32, 1);
  ben.bytes(0, 32, 0);
  await ben.drain();
  assert.deepEqual(frames(await ana.drain()), [[1, 32, 0]]);
  assert.deepEqual(frames(await cam.drain()), []);

  ana.bytes(255, 2);
  ana.bytes(2, 32, 1);
  await ana.drain();
  assert.deepEqual(frames(await ben.drain()), [[0, 2]]);
  assert.deepEqual(frames(await cam.drain()), [[0, 2], [0, 32, 1]]);

  for (let i = 0; i < 50; i++) (i % 2 ? ben : cam).bytes(255, 1, i);
  await ben.drain();
  await cam.drain();
  ana.bytes(255, 1, 200);
  const seen = frames(await ana.drain()).map((f) => f[2]);
  assert.equal(seen.filter((n) => n < 50).length, 50);
});

test("Now: only with the present turn, to all, and remembered as passed", async () => {
  const { code, games: [ana, ben, cam] } = await server.full(3);
  const turn = ana.in.turn;
  ana.now(turn, 812);
  ana.now(turn - 1, 9999);
  ana.now(turn + 1, 9999);
  await ana.drain();
  assert.equal(frames(await ben.drain()).length, 1);
  ana.say({ do: "leave" });
  const leads = await ben.until("leads");
  assert.deepEqual(leads, { is: "leads", slot: 1, turn: turn + 1, passed: 812 });
  assert.deepEqual(await cam.until("leads"), leads);
  const back = await server.enter(code, "Ana", ana.key);
  assert.deepEqual([back.in.slot, back.in.lead, back.in.turn, back.in.passed], [0, 1, turn + 1, 812]);
});

test("a leader whose line is cut is replaced by who is longest in and ready", async () => {
  const { code, key: owner } = await server.valley();
  const ana = await server.enter(code, "Ana", owner);
  const ben = await server.enter(code, "Ben");
  const cam = await server.enter(code, "Cam");
  cam.ready(0);
  await cam.drain();
  ana.ws.terminate();
  assert.equal((await ben.until("leads")).slot, 2, "Ben has been in longer but is not ready");
  cam.ws.terminate();
  assert.equal((await ben.until("leads")).slot, 1, "nobody ready: the longest in");
});

test("who leaves and comes back counts as new", async () => {
  const { code, games: [ana, ben, cam] } = await server.full(3);
  ben.say({ do: "leave" });
  await ben.closed;
  const again = await server.enter(code, "Ben", ben.key);
  again.ready(0);
  await again.drain();
  ana.say({ do: "leave" });
  assert.equal((await cam.until("leads")).slot, 2);
});

test("the same key on a new line ends the old one; a leader who does so is a guest", async () => {
  const { code, games: [ana, ben] } = await server.full(2);
  const again = await server.enter(code, "Ana", ana.key);
  assert.deepEqual([again.in.slot, again.in.lead, again.in.away], [0, 1, 0]);
  assert.equal((await ben.until("leads")).slot, 1);
  await ana.closed;
});

test("a silent leader: quiet switches only after a second without it", async () => {
  const { games: [ana, ben, cam] } = await server.full(3);
  const turn = ana.in.turn;
  ana.bytes(255, 1);
  await ana.drain();
  ben.quiet(turn);
  assert.deepEqual(texts(await ben.drain()), [], "too early");
  await sleep(600);
  ana.bytes(255, 1);
  await sleep(600);
  ben.quiet(turn);
  assert.deepEqual(texts(await ben.drain()), [], "the leader was heard 600 ms ago");
  await sleep(500);
  ana.quiet(turn);
  assert.deepEqual(texts(await ana.drain()), [], "a leader cannot say so");

  // Two at the same moment, and the second with the turn that is already past.
  ben.quiet(turn);
  cam.quiet(turn);
  const leads = await cam.until("leads");
  assert.deepEqual([leads.slot, leads.turn], [1, turn + 1]);
  await sleep(200);
  assert.deepEqual(texts(await cam.drain()), [], "one change, not two");
  assert.deepEqual(texts(await ana.drain()), [leads]);

  // The old leader's Now arrives late: dropped, passed stays.
  await ben.drain();
  ana.now(turn, 9999);
  ana.now(turn + 1, 9999);
  await ana.drain();
  assert.deepEqual(frames(await ben.drain()), []);

  // The new one is silent too: the lead does not go back to the one who was silent.
  await sleep(1100);
  cam.quiet(turn + 1);
  assert.deepEqual(await cam.until("leads"), { is: "leads", slot: 2, turn: turn + 2, passed: 0 + 100 });
});

test("all four leave at the same moment and come back", async () => {
  for (const end of [(g) => g.say({ do: "leave" }), (g) => g.ws.terminate(), (g) => g.ws.close()]) {
    const { code, games } = await server.full(4);
    games[0].now(games[0].in.turn, 500);
    await games[1].drain();
    games.forEach(end);
    await sleep(500);
    const back = [];
    for (const [i, game] of games.entries()) back.push(await server.enter(code, `P${i}`, game.key));
    assert.deepEqual(back.map((g) => g.in.slot), [0, 1, 2, 3]);
    assert.deepEqual(back.map((g) => g.in.lead), [0, 0, 0, 0]);
    assert.ok(back[0].in.turn > games[0].in.turn);
    assert.equal(back[0].in.passed, 100, "what is kept, which is what they load");
    assert.deepEqual(back[3].in.players.map((p) => p.here), [true, true, true, true]);
    server.hangUp();
  }
});

test("a frame over 64 KB and too many bytes a second end the line; the leader may send more", async () => {
  const { games: [ana, ben, cam] } = await server.full(3);
  cam.ws.send(Buffer.alloc(64 * 1024 + 1, 1));
  assert.equal((await cam.until("no")).why, "size");

  const frame = Buffer.alloc(64 * 1024, 1);
  frame[0] = 255;
  for (let i = 0; i < 45; i++) ana.ws.send(frame);
  assert.deepEqual(texts(await ana.drain()).filter((m) => m.is === "no"), [], "3 MB at once is nothing for a leader");
  for (let i = 0; i < 45; i++) ben.ws.send(frame);
  assert.equal((await ben.until("no")).why, "rate");
});

test("after the object has slept, it still knows who is in and who leads", { timeout: 60_000 }, async () => {
  const { code, games: [ana, ben, cam] } = await server.full(3);
  const turn = ana.in.turn;
  ana.now(turn, 321);
  await ana.drain();
  await ben.drain();
  await cam.drain();
  // The runtime puts an object to sleep after 10 quiet seconds.
  await sleep(14_000);
  ben.quiet(turn);
  assert.deepEqual(texts(await ben.drain()), [], "after waking, the leader counts as heard just now");
  await sleep(1100);
  ben.quiet(turn);
  assert.deepEqual(await ben.until("leads"), { is: "leads", slot: 1, turn: turn + 1, passed: 321 });
  await sleep(14_000);
  ben.now(turn + 1, 322);
  assert.equal((await cam.until("leads")).slot, 1);
  ben.say({ do: "leave" });
  assert.deepEqual(await cam.until("leads"), { is: "leads", slot: 2, turn: turn + 2, passed: 322 });
  const eve = await server.enter(code, "Dee");
  assert.deepEqual([eve.in.slot, eve.in.lead], [3, 2]);
});
