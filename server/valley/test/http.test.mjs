// The HTTP table of docs/adventure-valley.md, section 2.
import { after, before, test } from "node:test";
import assert from "node:assert/strict";
import { connect } from "node:net";
import WebSocket from "ws";
import { key, serve, sleep, somewhere } from "./helpers.mjs";

let server;
before(async () => (server = await serve(8931)));
after(() => server.stop());

const refused = async (response) => [response.status, (await response.json()).error];
const bytes = async (response) => Buffer.from(await response.arrayBuffer());

test("a new valley has a code, its maker, and nothing else", async () => {
  const k = key();
  const made = await server.call("POST", "/valley?name=Ana&title=Low%20Meadow", { key: k });
  assert.equal(made.status, 201);
  const { code } = await made.json();
  assert.match(code, /^[ABCDEFGHJKMNPQRSTUVWXYZ]{8}$/);
  const written = `${code.slice(0, 4)}-${code.slice(4)}`.toLowerCase();
  const seen = await (await server.call("GET", `/valley/${written}`, { key: k })).json();
  assert.deepEqual([seen.title, seen.names, seen.here], ["Low Meadow", ["Ana"], [false]]);
  assert.ok(seen.played > 0);
  assert.deepEqual(await refused(await server.call("GET", `/valley/${code}/state`, { key: k })), [404, "empty"]);
  assert.deepEqual(await refused(await server.call("GET", `/valley/${code}/land`, { key: k })), [404, "empty"]);
  assert.deepEqual(await refused(await server.call("GET", `/valley/${code}`, { key: key() })), [403, "not-yours"]);
  assert.deepEqual(await refused(await server.call("GET", `/valley/${code}`)), [403, "not-yours"]);
});

test("what is no valley and no request is refused", async () => {
  assert.deepEqual(await refused(await server.call("POST", "/valley?name=Ana", {})), [400, "bad"]);
  assert.deepEqual(await refused(await server.call("POST", "/valley", { key: key() })), [400, "bad"]);
  assert.deepEqual(await refused(await server.call("GET", "/valley/ZZZZZZZZ", { key: key() })), [404, "unknown"]);
  assert.deepEqual(await refused(await server.call("GET", "/valley/nonsense!", { key: key() })), [404, "unknown"]);
  assert.deepEqual(await refused(await server.call("GET", "/", {})), [404, "nothing-here"]);
});

test("the land is put once, by slot 0, and is at most 6 MB", async () => {
  const k = key();
  const { code } = await (await server.call("POST", "/valley?name=Ana", { key: k })).json();
  const put = (body, who = k) => server.call("PUT", `/valley/${code}/land`, { key: who, body });
  assert.deepEqual(await refused(await server.call("PUT", `/valley/${code}/state?turn=0&version=1`,
    { key: k, body: "s" })), [409, "empty"]);
  assert.deepEqual(await refused(await put(Buffer.alloc(6 * 1024 * 1024 + 1))), [413, "too-big"]);
  assert.deepEqual(await refused(await put(Buffer.alloc(0))), [400, "bad"]);
  const land = Buffer.alloc(6 * 1024 * 1024);
  for (let i = 0; i < land.length; i += 4093) land[i] = i % 251;
  assert.equal((await put(land)).status, 200);
  assert.deepEqual(await refused(await put(Buffer.from("again"))), [409, "kept"]);
  assert.ok((await bytes(await server.call("GET", `/valley/${code}/land`, { key: k }))).equals(land));
});

test("nobody else comes in before the land and a state are there", async () => {
  const k = key();
  const { code } = await (await server.call("POST", "/valley?name=Ana", { key: k })).json();
  assert.equal((await server.enter(code)).in.why, "empty");
  await server.call("PUT", `/valley/${code}/land`, { key: k, body: "land" });
  assert.equal((await server.enter(code)).in.why, "empty");
  await server.call("PUT", `/valley/${code}/state?turn=0&version=3`, { key: k, body: "s" });
  const ben = await server.enter(code);
  assert.deepEqual([ben.in.is, ben.in.slot, ben.in.passed], ["in", 1, 3]);
  server.hangUp();
});

test("a state comes from who leads now, is never older, and a second one replaces nothing but itself", async () => {
  const { code, games: [ana, ben] } = await server.full(2);
  const turn = ana.in.turn;
  const put = (who, t, v, body = "state") =>
    server.call("PUT", `/valley/${code}/state?turn=${t}&version=${v}`, { key: who.key, body });
  const get = async () => {
    const response = await server.call("GET", `/valley/${code}/state`, { key: ben.key });
    return [response.headers.get("X-Turn"), response.headers.get("X-Version"), String(await bytes(response))];
  };

  assert.deepEqual(await refused(await put(ben, turn, 200)), [409, "stale"]);
  assert.equal((await put(ana, turn, 200, "two hundred")).status, 200);
  assert.equal((await put(ana, turn, 200, "two hundred, again")).status, 200);
  assert.deepEqual(await get(), [String(turn), "200", "two hundred, again"]);
  assert.deepEqual(await refused(await put(ana, turn, 199)), [409, "stale"]);
  assert.deepEqual(await refused(await put(ana, turn - 1, 999)), [409, "stale"]);
  assert.deepEqual(await refused(await put(ana, turn + 1, 999)), [409, "stale"]);
  assert.deepEqual(await refused(await put(ana, "x", 1)), [400, "bad"]);
  assert.deepEqual(await refused(await put(ana, turn, 300, Buffer.alloc(4 * 1024 * 1024 + 1))), [413, "too-big"]);

  ana.say({ do: "leave" });
  assert.equal((await ben.until("leads")).turn, turn + 1);
  assert.deepEqual(await refused(await put(ana, turn, 300)), [409, "stale"]);
  assert.deepEqual(await refused(await put(ana, turn + 1, 300)), [409, "stale"]);
  const big = Buffer.alloc(4 * 1024 * 1024, 7);
  assert.equal((await put(ben, turn + 1, 200, big)).status, 200);
  assert.ok((await bytes(await server.call("GET", `/valley/${code}/state`, { key: ben.key }))).equals(big));
  server.hangUp();
});

test("a state that breaks off half way leaves the one before", async () => {
  const { code, games: [ana] } = await server.full(1);
  await new Promise((resolve) => {
    const socket = connect(server.port, "127.0.0.1", () => {
      socket.write(`PUT /valley/${code}/state?turn=${ana.in.turn}&version=900 HTTP/1.1\r\nHost: x\r\n`
        + `CF-Connecting-IP: ${somewhere()}\r\nAuthorization: Bearer ${ana.key}\r\nContent-Length: 3000000\r\n\r\n`);
      socket.write(Buffer.alloc(1_500_000, 1), () => setTimeout(() => socket.destroy(), 100));
    });
    socket.on("error", () => {});
    socket.on("close", resolve);
  });
  await sleep(500);
  const kept = await server.call("GET", `/valley/${code}/state`, { key: ana.key });
  assert.deepEqual([kept.headers.get("X-Version"), String(await bytes(kept))], ["100", "first"]);
  server.hangUp();
});

test("the newest five states are kept", async () => {
  const { code, games: [ana] } = await server.full(1);
  for (let v = 101; v < 112; v++) {
    const put = await server.call("PUT", `/valley/${code}/state?turn=${ana.in.turn}&version=${v}`,
      { key: ana.key, body: Buffer.alloc(2_500_000, v) });
    assert.equal(put.status, 200);
  }
  const newest = await server.call("GET", `/valley/${code}/state`, { key: ana.key });
  assert.equal(newest.headers.get("X-Version"), "111");
  assert.ok((await bytes(newest)).equals(Buffer.alloc(2_500_000, 111)));
  server.hangUp();
});

test("after all dropped, the first one back may offer its copy, and only if nobody played since", async () => {
  const { code, games } = await server.full(2);
  const [ana, ben] = games;
  const turn = ana.in.turn;
  ana.now(turn, 140);
  await ben.drain();
  const put = (who, t, v) =>
    server.call("PUT", `/valley/${code}/state?turn=${t}&version=${v}`, { key: who.key, body: `v${v}` });
  assert.equal((await put(ana, turn, 130)).status, 200);
  ana.ws.terminate();
  ben.ws.terminate();
  await sleep(300);

  const back = await server.enter(code, "Ben", ben.key);
  assert.ok(back.in.turn > turn);
  assert.equal(back.in.passed, 130);
  assert.deepEqual(await refused(await put(back, turn, 130)), [409, "stale"]);
  assert.equal((await put(back, turn, 140)).status, 200);
  assert.deepEqual(await refused(await put(back, turn, 141)), [409, "stale"]);
  const guest = await server.enter(code, "Ana", ana.key);
  assert.equal(guest.in.passed, 140);

  // Now they play, all drop, and somebody comes with an older copy of before that.
  back.now(back.in.turn, 150);
  await guest.drain();
  back.ws.terminate();
  guest.ws.terminate();
  await sleep(300);
  const late = await server.enter(code, "Ana", ana.key);
  assert.deepEqual(await refused(await put(late, turn, 999)), [409, "stale"]);
  server.hangUp();
});

test("new valleys and wrong codes are limited by place", async () => {
  const from = somewhere();
  const made = [];
  for (let i = 0; i < 8; i++) made.push((await server.call("POST", "/valley?name=Ana", { key: key(), from })).status);
  assert.deepEqual(made.slice(0, 5), [201, 201, 201, 201, 201]);
  assert.equal(made.at(-1), 429);
  assert.equal((await server.call("POST", "/valley?name=Ana", { key: key() })).status, 201);

  const guesser = somewhere();
  const statuses = [];
  for (let i = 0; i < 14; i++) {
    statuses.push((await server.call("GET", "/valley/ZZZZZZZZ", { key: key(), from: guesser })).status);
  }
  assert.deepEqual([statuses[0], statuses.at(-1)], [404, 429]);
  const socket = await server.line("ZZZZZZZZ", guesser);
  assert.deepEqual(await socket.next(), { is: "no", why: "rate" });
});

test("a wrong code on the socket is said so, and nothing is made of it", async () => {
  const game = await server.line("ZZZZ-ZZZZ");
  assert.deepEqual(await game.next(), { is: "no", why: "code" });
  await game.closed;
});

test("CORS and WebSocket origin: allowed, foreign, and missing", async () => {
  const socketStatus = (origin) => new Promise((resolve, reject) => {
    const ws = new WebSocket(`ws://127.0.0.1:${server.port}/valley/ZZZZZZZZ/play`,
      { headers: { "CF-Connecting-IP": somewhere(), ...(origin ? { Origin: origin } : {}) } });
    ws.once("open", () => { ws.close(); resolve(101); });
    ws.once("unexpected-response", (_req, res) => { res.resume(); resolve(res.statusCode); });
    ws.once("error", reject);
  });

  // Allowed origins: OPTIONS (uncounted), HTTP refusal, HTTP success, WebSocket upgrade.
  const preflightFrom = somewhere();
  for (const origin of ["https://addynoven.github.io", "http://localhost:8080", "http://127.0.0.1:8788"]) {
    const preflight = await server.call("OPTIONS", "/valley", { from: preflightFrom, headers: { Origin: origin } });
    assert.equal(preflight.status, 204);
    assert.equal(preflight.headers.get("Vary"), "Origin");
    assert.equal(preflight.headers.get("Access-Control-Allow-Origin"), origin);
    assert.equal(preflight.headers.get("Access-Control-Allow-Methods"), "GET, POST, PUT");
    assert.equal(preflight.headers.get("Access-Control-Allow-Headers"), "Authorization, Content-Type");
    assert.equal(preflight.headers.get("Access-Control-Max-Age"), "86400");
  }
  // Six more preflights must not consume LIMIT_NEW (5/min).
  for (let i = 0; i < 6; i++) {
    assert.equal((await server.call("OPTIONS", "/valley",
      { from: preflightFrom, headers: { Origin: "https://addynoven.github.io" } })).status, 204);
  }
  const created = await server.call("POST", "/valley?name=Ana",
    { key: key(), from: preflightFrom, headers: { Origin: "https://addynoven.github.io" } });
  assert.equal(created.status, 201);
  assert.equal(created.headers.get("Access-Control-Allow-Origin"), "https://addynoven.github.io");
  const missed = await server.call("GET", "/valley/ZZZZZZZZ",
    { key: key(), headers: { Origin: "https://addynoven.github.io" } });
  assert.equal(missed.status, 404);
  assert.equal(missed.headers.get("Vary"), "Origin");
  assert.equal(missed.headers.get("Access-Control-Allow-Origin"), "https://addynoven.github.io");
  assert.equal(await socketStatus("https://addynoven.github.io"), 101);

  // Foreign origins: refused for OPTIONS, HTTP, and WebSocket without ACAO.
  for (const origin of ["https://other.example", "https://addynoven.github.io.other.example"]) {
    const preflight = await server.call("OPTIONS", "/valley", { headers: { Origin: origin } });
    assert.equal(preflight.status, 403);
    assert.equal(preflight.headers.get("Vary"), "Origin");
    assert.equal(preflight.headers.get("Access-Control-Allow-Origin"), null);
    const http = await server.call("GET", "/valley/ZZZZZZZZ", { key: key(), headers: { Origin: origin } });
    assert.deepEqual(await refused(http), [403, "not-for-you"]);
    assert.equal(http.headers.get("Vary"), "Origin");
    assert.equal(http.headers.get("Access-Control-Allow-Origin"), null);
    assert.equal(await socketStatus(origin), 403);
  }

  // Missing origin (the PC game): allowed with Vary: Origin and no ACAO.
  const pc = await server.call("POST", "/valley?name=Ana", { key: key() });
  assert.equal(pc.status, 201);
  assert.equal(pc.headers.get("Vary"), "Origin");
  assert.equal(pc.headers.get("Access-Control-Allow-Origin"), null);
  assert.equal(await socketStatus(null), 101);
});
