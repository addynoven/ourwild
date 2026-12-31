// Four players at one table for 20 seconds, 10 frames a second each: how long a frame takes and how many are lost.
//   node try.mjs 127.0.0.1:8787        (or ws://host:port, wss://host)
import { randomBytes } from "node:crypto";
import { setTimeout as sleep } from "node:timers/promises";
import WebSocket from "ws";

const PLAYERS = 4;
const SECONDS = 20;
const PER_SECOND = 10;
const HERE = 1;

const given = process.argv[2];
if (!given) {
  console.error("usage: node try.mjs <address>");
  process.exit(2);
}
const url = new URL(given.includes("://") ? given : `ws://${given}`);
url.pathname = "/play";

const delays = [];
const players = [];

function sit(word, name) {
  const ws = new WebSocket(url);
  players.push(ws);
  return new Promise((resolve, reject) => {
    const fail = (why) => reject(new Error(why));
    const timer = setTimeout(() => fail("no answer"), 5000);
    ws.on("error", (error) => fail(error.message));
    ws.on("close", () => fail("closed"));
    ws.on("open", () => ws.send(JSON.stringify({ ...word, v: 1, name, key: randomBytes(16).toString("hex") })));
    ws.on("message", (data, isBinary) => {
      if (isBinary) {
        // from, kind, then the time it was sent
        delays.push(performance.now() - data.readDoubleLE(2));
        return;
      }
      const message = JSON.parse(data.toString());
      if (message.is === "no") fail(`refused: ${message.why}`);
      if (message.is !== "in") return;
      clearTimeout(timer);
      resolve({ ws, code: message.code });
    });
  });
}

try {
  const host = await sit({ do: "start" }, "Try 1");
  const table = [host];
  for (let i = 2; i <= PLAYERS; i++) table.push(await sit({ do: "join", code: host.code }, `Try ${i}`));

  console.log(`${PLAYERS} players in one room, sending for ${SECONDS} s ...`);
  let sent = 0;
  const begin = performance.now();
  for (let tick = 0; tick < SECONDS * PER_SECOND; tick++) {
    await sleep(Math.max(0, begin + (tick * 1000) / PER_SECOND - performance.now()));
    for (const { ws } of table) {
      if (ws.readyState !== WebSocket.OPEN) continue;
      const frame = Buffer.alloc(40);
      frame[0] = 255;
      frame[1] = HERE;
      frame.writeDoubleLE(performance.now(), 2);
      ws.send(frame);
      sent++;
    }
  }
  await sleep(2000);

  const expected = SECONDS * PER_SECOND * PLAYERS * (PLAYERS - 1);
  delays.sort((a, b) => a - b);
  const ms = (x) => (x === undefined ? "-" : `${x.toFixed(1)} ms`);
  console.log(`frames sent ${sent}, received ${delays.length} of ${expected}`);
  console.log(`delay: middle ${ms(delays[Math.floor(delays.length / 2)])}, worst ${ms(delays.at(-1))}`);
  console.log(`loss: ${(((expected - delays.length) / expected) * 100).toFixed(2)} %`);
  host.ws.send(JSON.stringify({ do: "close" }));
} catch (error) {
  console.error(`failed: ${error.message}`);
  process.exitCode = 1;
} finally {
  await sleep(200);
  for (const ws of players) ws.terminate();
}
