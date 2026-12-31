// A real server (wrangler's local mode, on 127.0.0.1 only) and games that talk to it over real sockets.
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { mkdtempSync, rmSync } from "node:fs";
import { dirname, join } from "node:path";
import { setTimeout as sleep } from "node:timers/promises";
import { fileURLToPath } from "node:url";
import WebSocket from "ws";

export { sleep };
export const key = () => randomBytes(16).toString("hex");
const root = fileURLToPath(new URL("..", import.meta.url));

export async function serve(port) {
  // Beside the project and not in /tmp, which is memory here.
  const state = mkdtempSync(join(root, ".wrangler-test-"));
  const child = spawn(join(root, "node_modules/.bin/wrangler"),
    ["dev", "--local", "--ip", "127.0.0.1", "--port", String(port), "--inspector-port", String(port + 1000),
      "--persist-to", state],
    { cwd: root, detached: true, env: { ...process.env, WRANGLER_SEND_METRICS: "false" } });
  let log = "";
  child.stdout.on("data", (d) => (log += d));
  child.stderr.on("data", (d) => (log += d));
  const stop = () => {
    try {
      process.kill(-child.pid);
    } catch {}
    rmSync(state, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  };
  for (let i = 0; ; i++) {
    try {
      await fetch(`http://127.0.0.1:${port}/`);
      break;
    } catch {
      if (i > 120) {
        stop();
        throw new Error("The server did not start:\n" + log);
      }
      await sleep(250);
    }
  }
  return new Server(port, stop, () => log);
}

// Each pretend visitor has its own address, so one test's requests do not use up another's limits.
let places = 0;
export const somewhere = () => `10.${process.pid % 200}.${Math.floor(places / 250)}.${(places++ % 250) + 1}`;

class Server {
  constructor(port, stop, log) {
    this.port = port;
    this.stop = stop;
    this.log = log;
    this.games = [];
  }

  call(method, path, { body, key, from = somewhere(), headers = {} } = {}) {
    return fetch(`http://127.0.0.1:${this.port}${path}`, {
      method,
      body,
      headers: { "CF-Connecting-IP": from, ...(key ? { Authorization: `Bearer ${key}` } : {}), ...headers },
    });
  }

  /** A valley with its land and first state, and nobody in it yet. */
  async valley({ version = 100 } = {}) {
    const k = key();
    const made = await this.call("POST", "/valley?name=Ana&title=Low%20Meadow", { key: k });
    assert.equal(made.status, 201);
    const { code } = await made.json();
    assert.equal((await this.call("PUT", `/valley/${code}/land`, { key: k, body: Buffer.from("land") })).status, 200);
    const first = await this.call("PUT", `/valley/${code}/state?turn=0&version=${version}`,
      { key: k, body: Buffer.from("first") });
    assert.equal(first.status, 200);
    return { code, key: k };
  }

  async line(code, from = somewhere()) {
    const ws = new WebSocket(`ws://127.0.0.1:${this.port}/valley/${code}/play`,
      { headers: { "CF-Connecting-IP": from } });
    const game = new Game(ws);
    this.games.push(game);
    await new Promise((resolve, reject) => {
      ws.once("open", resolve);
      ws.once("error", reject);
    });
    return game;
  }

  async enter(code, name = "Ben", k = key()) {
    const game = await this.line(code);
    game.say({ do: "enter", v: 2, name, key: k });
    game.key = k;
    game.in = await game.next();
    return game;
  }

  /** A valley with `n` games in it, each ready, none of them with anything left to read. */
  async full(n = 4, options) {
    const { code, key: owner } = await this.valley(options);
    const games = [];
    for (const [i, name] of ["Ana", "Ben", "Cam", "Dee"].slice(0, n).entries()) {
      games.push(await this.enter(code, name, i === 0 ? owner : key()));
      assert.equal(games[i].in.is, "in");
    }
    for (const game of games.slice(1)) game.ready(games[0].in.slot);
    for (const game of games) await game.drain();
    return { code, games };
  }

  hangUp() {
    for (const game of this.games) game.ws.terminate();
    this.games = [];
  }
}

export class Game {
  constructor(ws) {
    this.ws = ws;
    this.inbox = [];
    this.waiting = [];
    ws.on("message", (data, isBinary) => {
      const message = isBinary ? data : JSON.parse(data.toString());
      const take = this.waiting.shift();
      if (take) take(message);
      else this.inbox.push(message);
    });
    ws.on("error", () => {});
    this.closed = new Promise((resolve) => ws.on("close", resolve));
  }

  say(message) {
    this.ws.send(typeof message === "string" ? message : JSON.stringify(message));
  }

  bytes(to, ...payload) {
    this.ws.send(Buffer.from([to, ...payload]));
  }

  ready(lead) {
    this.bytes(lead, 4);
  }

  now(turn, version) {
    const frame = Buffer.alloc(10);
    frame[0] = 255;
    frame[1] = 6;
    frame.writeInt32LE(turn, 2);
    frame.writeInt32LE(version, 6);
    this.ws.send(frame);
  }

  quiet(turn) {
    this.say({ do: "quiet", turn });
  }

  next(within = 3000) {
    if (this.inbox.length) return Promise.resolve(this.inbox.shift());
    return new Promise((resolve, reject) => {
      const take = (message) => {
        clearTimeout(timer);
        resolve(message);
      };
      const timer = setTimeout(() => {
        this.waiting.splice(this.waiting.indexOf(take), 1);
        reject(new Error("nothing came"));
      }, within);
      this.waiting.push(take);
    });
  }

  /** The next message of this kind; others are read past. */
  async until(is, within = 3000) {
    for (;;) {
      const message = await this.next(within);
      if (message.is === is) return message;
    }
  }

  /** Everything that has come once the server has answered a ping. */
  async drain() {
    this.say({ do: "ping", t: -1 });
    const seen = [];
    for (;;) {
      const message = await this.next();
      if (message.is === "pong" && message.t === -1) return seen;
      seen.push(message);
    }
  }
}
