import assert from "node:assert/strict";
import { randomBytes } from "node:crypto";
import { setTimeout as sleep } from "node:timers/promises";
import WebSocket from "ws";
import { startPlayServer } from "../dist/server.js";

export { sleep };
export const key = () => randomBytes(16).toString("hex");

/** A server on a free port, gone when the test is over. */
export async function serve(t, settings = {}) {
  const lines = [];
  const server = await startPlayServer({ port: 0, host: "127.0.0.1" }, { log: (l) => lines.push(l), ...settings });
  const clients = [];
  t.after(async () => {
    for (const c of clients) c.ws.terminate();
    await server.stop();
  });
  return {
    server,
    lines,
    async health() {
      return (await fetch(`http://127.0.0.1:${server.port}/health`)).json();
    },
    async connect(options) {
      const c = await client(server.port, options);
      clients.push(c);
      return c;
    },
    async start(name = "Ana", k = key()) {
      const c = await this.connect();
      c.say({ do: "start", v: 1, name, key: k });
      const hello = await c.next();
      assert.equal(hello.is, "in");
      return Object.assign(c, { code: hello.code, key: k, hello });
    },
    async join(code, name = "Ben", k = key()) {
      const c = await this.connect();
      c.say({ do: "join", v: 1, code, name, key: k });
      const hello = await c.next();
      return Object.assign(c, { code, key: k, hello });
    },
  };
}

async function client(port, options) {
  const ws = new WebSocket(`ws://127.0.0.1:${port}/play`, options);
  const inbox = [];
  const waiting = [];
  ws.on("message", (data, isBinary) => {
    const message = isBinary ? data : JSON.parse(data.toString());
    const take = waiting.shift();
    if (take) take(message);
    else inbox.push(message);
  });
  ws.on("error", () => {});
  const closed = new Promise((resolve) => ws.on("close", (code) => resolve(code)));
  await new Promise((resolve, reject) => {
    ws.once("open", resolve);
    ws.once("error", reject);
  });
  return {
    ws,
    closed,
    say: (message) => ws.send(typeof message === "string" ? message : JSON.stringify(message)),
    bytes: (to, ...payload) => ws.send(Buffer.from([to, ...payload])),
    next(within = 3000) {
      if (inbox.length) return Promise.resolve(inbox.shift());
      return new Promise((resolve, reject) => {
        const take = (message) => {
          clearTimeout(timer);
          resolve(message);
        };
        const timer = setTimeout(() => {
          waiting.splice(waiting.indexOf(take), 1);
          reject(new Error("nothing came"));
        }, within);
        waiting.push(take);
      });
    },
    /** Everything that has come once the server has answered a ping: nothing sent before is still under way. */
    async drain() {
      ws.send(JSON.stringify({ do: "ping", t: -1 }));
      const seen = [];
      for (;;) {
        const message = await this.next();
        if (message.is === "pong" && message.t === -1) return seen;
        seen.push(message);
      }
    },
  };
}
