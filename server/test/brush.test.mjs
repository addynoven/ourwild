// Shared brushes, against wrangler's local mode.
import { after, before, test } from "node:test";
import assert from "node:assert/strict";
import { execFileSync, spawn } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const wrangler = join(root, "node_modules/.bin/wrangler");
const PORT = 8898;
const URL_ = `http://127.0.0.1:${PORT}`;
let state, server, log = "";

before(async () => {
  state = mkdtempSync(join(tmpdir(), "wildbrush-brushes-"));
  execFileSync(wrangler, ["d1", "execute", "DB", "--local", "--persist-to", state, "--file", "schema.sql"],
    { cwd: root, stdio: "ignore" });
  server = spawn(wrangler, ["dev", "test/brush-entry.ts", "--local", "--port", String(PORT), "--inspector-port", "9298",
    "--persist-to", state, "--var", "HASH_SECRET:only-for-tests", "--var", "DAILY_SHARES:4"], { cwd: root, detached: true });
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

const good = () => ({
  version: 1, id: "my-abc", name: "  Little   grove ", maker: "", icon: "tree",
  ground: { look: "meadow", cover: 1 }, note: { voice: "chime", step: 11, volume: 0.17 }, after: "Birch grove",
  attracts: ["deer"],
  grows: [{ kind: "pine", density: 0.5, spacing: 3.6, looks: [10, 11], size: [6, 9], tint: "gold" },
    { kind: "grass", density: -0.3 }],
});

let places = 0;
function call(method, path, { body, key, from = `10.1.0.${++places}` } = {}) {
  const headers = { "CF-Connecting-IP": from, Origin: "http://localhost:8000" };
  if (key) headers.Authorization = `Bearer ${key}`;
  return fetch(URL_ + path, { method, body, headers });
}
const share = (recipe = good(), from) =>
  call("POST", "/api/brushes", { body: typeof recipe === "string" ? recipe : JSON.stringify(recipe), from });

test("share, open, report until hidden, delete", async () => {
  const made = await (await share()).json();
  assert.match(made.id, /^[0-9A-Za-z]{10}$/);
  const read = JSON.parse((await (await call("GET", `/api/brushes/${made.id}`)).json()).recipe);
  assert.equal(read.name, "Little grove");
  assert.equal(read.after, "Birch grove");

  assert.equal((await call("DELETE", `/api/brushes/${made.id}`, { key: "no" })).status, 403);
  for (let i = 0; i < 3; i++) assert.equal((await call("POST", `/api/brushes/${made.id}/report`)).status, 200);
  assert.equal((await call("GET", `/api/brushes/${made.id}`)).status, 403);
  assert.equal((await call("DELETE", `/api/brushes/${made.id}`, { key: made.key })).status, 200);
  assert.equal((await call("GET", `/api/brushes/${made.id}`)).status, 404);
});

test("everything that is not a recipe is refused", async () => {
  const bad = [
    "", "{", "[]", "null",
    { ...good(), script: "x" }, { ...good(), version: 2 }, { ...good(), id: "No Good" }, { ...good(), name: " " },
    { ...good(), name: "x".repeat(41) }, { ...good(), icon: "sun" }, { ...good(), attracts: ["dragon"] },
    { ...good(), note: { voice: "chime", step: 1.5, volume: 0.1 } }, { ...good(), note: { voice: "chime", step: 1, volume: 2 } },
    { ...good(), grows: Array(9).fill({ kind: "fern", density: 0.1 }) },
    { ...good(), grows: [{ kind: "cactus", density: 0.1 }] },
    { ...good(), grows: [{ kind: "fern", density: 2 }] },
    { ...good(), grows: [{ kind: "fern", density: 0.1, tint: "#ff00ff" }] },
    { ...good(), grows: [{ kind: "grass", density: 0.1, tint: "gold" }] },
    { ...good(), grows: [{ kind: "pine", density: 0.1, looks: [12] }] },
    { ...good(), grows: [{ kind: "rock", density: 0.1, size: [3, 1] }] },
    { ...good(), grows: [{ kind: "rock", density: 0.1, size: [1, 99] }] },
  ];
  for (const recipe of bad) assert.equal((await share(recipe)).status, 400, JSON.stringify(recipe));
  assert.equal((await share("x".repeat(40000))).status, 413);
});

test("one place may only share so many a day", async () => {
  for (let i = 0; i < 4; i++) assert.equal((await share(good(), "10.9.9.9")).status, 201);
  assert.equal((await share(good(), "10.9.9.9")).status, 429);
});
