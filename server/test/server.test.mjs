// The whole server, run by wrangler's local mode and asked over HTTP, with world files the game wrote.
import { after, before, test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync, spawn } from "node:child_process";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { gunzipSync, gzipSync } from "node:zlib";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const wrangler = join(root, "node_modules/.bin/wrangler");
const frozen = join(root, "../Assets/Wildbrush/Tests/EditMode/Frozen");
const world = (name) => readFileSync(join(frozen, `${name}.wild`));
const PORT = 8899;
const URL_ = `http://127.0.0.1:${PORT}`;
const ORIGIN = "http://localhost:8000";
let state, server, log = "";

before(async () => {
  state = mkdtempSync(join(tmpdir(), "wildbrush-server-"));
  execFileSync(wrangler, ["d1", "execute", "DB", "--local", "--persist-to", state, "--file", "schema.sql"],
    { cwd: root, stdio: "ignore" });
  server = spawn(wrangler, ["dev", "--local", "--port", String(PORT), "--persist-to", state,
    "--var", "HASH_SECRET:only-for-tests", "--var", "DAILY_SHARES:6"], { cwd: root, detached: true });
  server.stdout.on("data", (d) => (log += d));
  server.stderr.on("data", (d) => (log += d));
  for (let i = 0; i < 120; i++) {
    try {
      await fetch(URL_);
      return;
    } catch {
      await new Promise((r) => setTimeout(r, 500));
    }
  }
  throw new Error("The server did not start:\n" + log);
});

after(() => {
  try {
    process.kill(-server.pid);
  } catch {}
  rmSync(state, { recursive: true, force: true });
});

// Each pretend visitor has its own address, so one test's requests do not use up another's limits.
let places = 0;
const somewhere = () => `10.0.${Math.floor(places / 250)}.${(places++ % 250) + 1}`;

function call(method, path, { body, key, from = somewhere(), origin = ORIGIN } = {}) {
  const headers = { "CF-Connecting-IP": from };
  if (origin) headers.Origin = origin;
  if (key) headers.Authorization = `Bearer ${key}`;
  return fetch(URL_ + path, { method, body, headers });
}

const share = (bytes = world("every-brush"), query = "", options = {}) =>
  call("POST", `/api/worlds?${query}`, { body: bytes, ...options });
const error = async (response) => [response.status, (await response.json()).error];

test("a good file is shared, described and given back byte for byte", async () => {
  for (const name of ["every-brush", "overlapping", "wide"]) {
    const made = await share(world(name), "name=Quiet%20Lake&maker=Ash");
    assert.equal(made.status, 201, name);
    const { id, key } = await made.json();
    assert.match(id, /^[0-9A-Za-z]{10}$/);
    assert.ok(key.length >= 32);
    const about = await (await call("GET", `/api/worlds/${id}`)).json();
    assert.deepEqual([about.name, about.maker, about.rev], ["Quiet Lake", "Ash", 1]);
    assert.ok(!("key_hash" in about));
    const file = await call("GET", `/api/worlds/${id}/file?rev=1`);
    assert.match(file.headers.get("cache-control"), /max-age=86400/);
    assert.deepEqual(Buffer.from(await file.arrayBuffer()), world(name));
  }
});

test("a world in the game's present format is taken", async () => {
  // Written by KeepingTests.WriteTheServersSample: brushes kept tile by tile, a cabin, a standing place, an hour.
  const bytes = readFileSync(join(root, "test/worlds/painted.wild"));
  assert.equal(gunzipSync(bytes).readInt32LE(4), 4);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.equal((await (await call("GET", `/api/worlds/${id}`)).json()).version, 4);
});

test("a world with sea, cliffs and placed things is taken, and its things are checked", async () => {
  // Written by the sea's own code: its ready-made bay, a cliff stroke and a walker in the boat.
  const bytes = readFileSync(join(root, "test/worlds/sea.wild"));
  const unpacked = gunzipSync(bytes);
  assert.equal(unpacked.readInt32LE(4), 5);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.deepEqual(Buffer.from(await (await call("GET", `/api/worlds/${id}/file`)).arrayBuffer()), bytes);

  // The file ends with the things (a kind and four numbers each) and the boat's number.
  const count = unpacked.length - 4 - 3 * 17 - 4;
  assert.equal(unpacked.readInt32LE(count), 3, "three things");
  const changed = (change) => {
    const copy = Buffer.from(unpacked);
    change(copy);
    return gzipSync(copy);
  };
  const bad = {
    "too many things": changed((b) => b.writeInt32LE(257, count)),
    "one more than there are": changed((b) => b.writeInt32LE(4, count)),
    "unknown kind": changed((b) => b.writeUInt8(3, count + 4)),
    "far away": changed((b) => b.writeFloatLE(1e6, count + 5)),
    "no number": changed((b) => b.writeFloatLE(NaN, count + 9)),
    "endless pier": changed((b) => b.writeFloatLE(500, count + 17)),
  };
  for (const [name, file] of Object.entries(bad))
    assert.deepEqual(await error(await share(file)), [400, "broken"], name);
});

test("a version 6 world from the game is taken, and its things are checked", async () => {
  // Written by VersionSixTests.WriteTheServersSixSample: lowered land, painted ground, the eight new things.
  const bytes = readFileSync(join(root, "test/worlds/six.wild"));
  const unpacked = gunzipSync(bytes);
  assert.equal(unpacked.readInt32LE(4), 6);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.equal((await (await call("GET", `/api/worlds/${id}`)).json()).version, 6);

  // The file ends with the things (kind, four numbers, size, seed) and the boat's number.
  const count = unpacked.length - 4 - 8 * 25 - 4;
  assert.equal(unpacked.readInt32LE(count), 8, "eight things");
  const changed = (change) => {
    const copy = Buffer.from(unpacked);
    change(copy);
    return gzipSync(copy);
  };
  const bad = {
    "unknown kind": changed((b) => b.writeUInt8(11, count + 4)),
    "no size": changed((b) => b.writeFloatLE(0, count + 4 + 17)),
    "huge": changed((b) => b.writeFloatLE(100, count + 4 + 17)),
    "too many things": changed((b) => b.writeInt32LE(4097, count)),
  };
  for (const [name, file] of Object.entries(bad))
    assert.deepEqual(await error(await share(file)), [400, "broken"], name);
});

test("a version 7 world with season, names and code is taken, and they are checked", async () => {
  // Written by VersionSevenTests.WriteTheServersSevenSample: winter, two names, a generator's code.
  const bytes = readFileSync(join(root, "test/worlds/seven.wild"));
  const unpacked = gunzipSync(bytes);
  assert.equal(unpacked.readInt32LE(4), 7);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.equal((await (await call("GET", `/api/worlds/${id}`)).json()).version, 7);

  // The file ends with season, count, two names (kind, x, z, text, own), the code and what was seen.
  const code = unpacked.length - 288 - 4 - "isle-7F3A".length;
  const count = code - (14 + "Stillwater".length) - (14 + "Old Landing".length) - 4;
  assert.equal(unpacked.readInt32LE(count), 2, "two names");
  const changed = (change) => {
    const copy = Buffer.from(unpacked);
    change(copy);
    return gzipSync(copy);
  };
  const bad = {
    "unknown season": changed((b) => b.writeUInt8(4, count - 1)),
    "too many names": changed((b) => b.writeInt32LE(65, count)),
    "unknown place": changed((b) => b.writeUInt8(16, count + 4)),
    "name far away": changed((b) => b.writeFloatLE(1e6, count + 5)),
    "name too long": changed((b) => b.writeInt32LE(97, count + 13)),
    "code too long": changed((b) => b.writeInt32LE(241, code)),
    "cut short": gzipSync(unpacked.subarray(0, unpacked.length - 1)),
  };
  for (const [name, file] of Object.entries(bad))
    assert.deepEqual(await error(await share(file)), [400, "broken"], name);

  // The longest code the maker can give, with the mark of a world drawn in since.
  const long = `${"mountain-fountain-4821" + "-fountain".repeat(5) + "-alder"}*`;
  const length = Buffer.alloc(4);
  length.writeInt32LE(long.length);
  const after = unpacked.subarray(code + 4 + "isle-7F3A".length);
  const longest = gzipSync(Buffer.concat([unpacked.subarray(0, code), length, Buffer.from(long), after]));
  assert.equal((await share(longest)).status, 201, `a code of ${long.length} characters`);
});

test("a big world, kept tile by tile, is taken, and version 8 is refused as newer", async () => {
  // Written by BigWorldTests.WriteTheServersBigSample: maps, a brush, a cabin, a rock and a name far out.
  const bytes = readFileSync(join(root, "test/worlds/big.wild"));
  const unpacked = gunzipSync(bytes);
  assert.deepEqual([unpacked.readInt32LE(4), unpacked.readInt32LE(8)], [9, 1536]);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.equal((await (await call("GET", `/api/worlds/${id}`)).json()).version, 9);
  const other = Buffer.from(unpacked);
  other.writeInt32LE(8, 4);
  assert.deepEqual(await error(await share(gzipSync(other))), [422, "newer"]);
  // The land's first tile: its number lies after the header and the count of tiles.
  const badTile = Buffer.from(unpacked);
  badTile.writeUInt16LE(48 * 48, 20);
  assert.deepEqual(await error(await share(gzipSync(badTile))), [400, "broken"]);
  assert.deepEqual(await error(await share(gzipSync(unpacked.subarray(0, unpacked.length - 1)))), [400, "broken"]);
});

test("a huge world is taken: its changed chunks and what goes with them", async () => {
  // Written by the game's WorldStore: seed 77 of the adventures' plan, two changed chunks, a stroke of paint,
  // one block and where the walker stood.
  const bytes = readFileSync(join(root, "test/worlds/huge.wild"));
  const unpacked = gunzipSync(bytes);
  assert.deepEqual([unpacked.readInt32LE(4), unpacked.readInt32LE(8)], [10, 4096]);
  const made = await share(bytes);
  assert.equal(made.status, 201);
  const { id } = await made.json();
  assert.equal((await (await call("GET", `/api/worlds/${id}`)).json()).version, 10);
  const changed = async (write, expected) => {
    const other = Buffer.from(unpacked);
    write(other);
    assert.deepEqual(await error(await share(gzipSync(other))), expected);
  };
  await changed((b) => b.writeInt32LE(1536, 8), [400, "broken"]); // the size
  await changed((b) => b.writeInt32LE(3, 16), [422, "newer"]); // the plan
  await changed((b) => b.writeInt32LE(1025, 20), [400, "broken"]); // how many chunks
  await changed((b) => b.writeUInt16LE(1024, 24), [400, "broken"]); // the first chunk's number
  assert.deepEqual(await error(await share(gzipSync(unpacked.subarray(0, unpacked.length - 1)))), [400, "broken"]);
});

test("names are cleaned to short plain text", async () => {
  const name = encodeURIComponent("  <b>Fern</b>\u0007\u202e \n  hollow " + "x".repeat(60));
  const { id } = await (await share(undefined, `name=${name}`)).json();
  const about = await (await call("GET", `/api/worlds/${id}`)).json();
  assert.equal(about.name, ("<b>Fern</b> hollow " + "x".repeat(60)).slice(0, 40));
  assert.equal(about.maker, "");
});

test("broken and cut short files are refused", async () => {
  const good = world("every-brush");
  const unpacked = gunzipSync(good);
  const wrongMagic = Buffer.from(unpacked);
  wrongMagic[0] ^= 1;
  const newer = Buffer.from(unpacked);
  newer.writeInt32LE(99, 4);
  const bad = {
    junk: Buffer.from("not a world at all"),
    empty: Buffer.alloc(0),
    "cut gzip": good.subarray(0, good.length >> 1),
    "cut inside": gzipSync(unpacked.subarray(0, unpacked.length - 3)),
    "more after": gzipSync(Buffer.concat([unpacked, Buffer.from([0])])),
    "wrong magic": gzipSync(wrongMagic),
  };
  for (const [name, bytes] of Object.entries(bad))
    assert.deepEqual(await error(await share(bytes)), [400, "broken"], name);
  assert.deepEqual(await error(await share(gzipSync(newer))), [422, "newer"]);
});

test("a bomb and an oversized upload are refused", async () => {
  const bomb = gzipSync(Buffer.alloc(100 * 1024 * 1024), { level: 9 });
  assert.ok(bomb.length < 256 * 1024, `the bomb is small: ${bomb.length}`);
  assert.deepEqual(await error(await share(bomb)), [413, "too-big"]);
  assert.deepEqual(await error(await share(Buffer.alloc(256 * 1024 + 1, 7))), [413, "too-big"]);
});

test("only the key holder updates and deletes", async () => {
  const { id, key } = await (await share(undefined, "name=One&maker=Ash")).json();
  const other = world("wide");
  assert.deepEqual(await error(await call("PUT", `/api/worlds/${id}`, { body: other })), [403, "wrong-key"]);
  assert.deepEqual(await error(await call("PUT", `/api/worlds/${id}`, { body: other, key: "wrong" })), [403, "wrong-key"]);
  assert.deepEqual(await error(await call("DELETE", `/api/worlds/${id}`, { key: "wrong" })), [403, "wrong-key"]);

  const updated = await call("PUT", `/api/worlds/${id}?name=Two`, { body: other, key });
  assert.equal((await updated.json()).rev, 2);
  const about = await (await call("GET", `/api/worlds/${id}`)).json();
  assert.deepEqual([about.name, about.maker, about.rev], ["Two", "Ash", 2]);
  assert.deepEqual(Buffer.from(await (await call("GET", `/api/worlds/${id}/file?rev=2`)).arrayBuffer()), other);
  assert.deepEqual(await error(await call("PUT", `/api/worlds/${id}`, { body: Buffer.from("x"), key })), [400, "broken"]);

  assert.equal((await call("DELETE", `/api/worlds/${id}`, { key })).status, 200);
  assert.deepEqual(await error(await call("GET", `/api/worlds/${id}`)), [404, "unknown"]);
  assert.deepEqual(await error(await call("GET", `/api/worlds/${id}/file`)), [404, "unknown"]);
  assert.deepEqual(await error(await call("GET", "/api/worlds/nothing")), [404, "unknown"]);
});

test("three reports from different places hide a world until the owner looks", async () => {
  const { id, key } = await (await share()).json();
  const report = (from) => call("POST", `/api/worlds/${id}/report`, { from });
  for (let i = 0; i < 4; i++) await report("10.9.0.1");
  await report("10.9.0.2");
  assert.equal((await call("GET", `/api/worlds/${id}`)).status, 200);
  await report("10.9.0.3");
  assert.deepEqual(await error(await call("GET", `/api/worlds/${id}`)), [403, "hidden"]);
  assert.deepEqual(await error(await call("GET", `/api/worlds/${id}/file`)), [403, "hidden"]);
  await call("PUT", `/api/worlds/${id}`, { body: world("wide"), key });
  assert.equal((await call("GET", `/api/worlds/${id}`)).status, 403, "an update does not unhide");

  const admin = (...args) => execFileSync(process.execPath,
    ["admin.mjs", ...args, "--local", "--persist-to", state], { cwd: root, encoding: "utf8" });
  assert.match(admin("list", "--hidden"), new RegExp(id));
  admin("unhide", id);
  assert.equal((await call("GET", `/api/worlds/${id}`)).status, 200);
  assert.match(admin("counts"), /shared/);
  admin("remove", id);
  assert.equal((await call("GET", `/api/worlds/${id}`)).status, 404);
});

test("too many shares in a day, and too many requests in a minute", async () => {
  const from = "10.8.0.1";
  for (let i = 0; i < 6; i++) assert.equal((await share(undefined, "", { from })).status, 201, `share ${i}`);
  assert.deepEqual(await error(await share(undefined, "", { from })), [429, "too-many"]);

  const hasty = "10.8.0.2";
  const statuses = [];
  for (let i = 0; i < 90; i++) statuses.push((await call("POST", "/api/count/opened", { from: hasty })).status);
  assert.ok(statuses.includes(204) && statuses.includes(429), statuses.join());
  assert.equal((await share(undefined, "", { from: hasty })).status, 201, "counting does not stop sharing");
});

test("only our site and localhost may ask from a browser", async () => {
  for (const origin of ["https://addynoven.github.io", "http://localhost:8000", "http://127.0.0.1:5000"]) {
    const asked = await call("OPTIONS", "/api/worlds", { origin });
    assert.equal(asked.headers.get("access-control-allow-origin"), origin);
  }
  const other = await share(undefined, "", { origin: "https://example.com" });
  assert.equal(other.status, 403);
  assert.equal(other.headers.get("access-control-allow-origin"), null);
});

test("counters take only the known names", async () => {
  for (const what of ["opened", "stepped", "visited"])
    assert.equal((await call("POST", `/api/count/${what}`)).status, 204);
  assert.equal((await call("POST", "/api/count/shared")).status, 404);
});
