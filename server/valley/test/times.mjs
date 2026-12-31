// How long from the leader's end until the last of the other three has heard `leads`. Four games, each
// sending where it is 10 times a second, on one computer. `node test/times.mjs [changes]`
//
// leaves: the leader says `leave`. cut: its socket is destroyed, no close frame. silent: the socket stays
// open and it sends nothing more; the time counts from its last frame, and the others do what a game does:
// after 1 s without the leader they say `quiet`, again every 250 ms.
import { performance } from "node:perf_hooks";
import { serve, sleep } from "./helpers.mjs";

const CHANGES = Number(process.argv[2] ?? 200);
const server = await serve(8933);

/** Makes a game behave: it sends where it is, watches the leader and notes each change. */
function play(game, table) {
  game.turn = game.in.turn;
  game.lead = game.in.lead;
  game.mute = false;
  const beat = () => {
    if (game.mute || game.ws.readyState !== game.ws.OPEN) return;
    game.lastSent = performance.now();
    game.bytes(255, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
  };
  game.beating = setInterval(beat, 100);
  const watch = () => {
    clearTimeout(game.watch);
    game.watch = setTimeout(function quiet() {
      if (game.ws.readyState !== game.ws.OPEN || game.lead === game.in.slot) return;
      game.quiet(game.turn);
      game.watch = setTimeout(quiet, 250);
    }, 1000);
  };
  game.ws.removeAllListeners("message");
  game.ws.on("message", (data, isBinary) => {
    if (isBinary) {
      if (data[0] === game.lead) watch();
      return;
    }
    const message = JSON.parse(data.toString());
    if (message.is !== "leads") return;
    game.lead = message.slot;
    game.turn = message.turn;
    watch();
    if (game.lead === game.in.slot) beat();
    table.heard(game, performance.now());
  });
  watch();
}

function stop(game) {
  clearInterval(game.beating);
  clearTimeout(game.watch);
}

async function measure(how) {
  const { code, games } = await server.full(4);
  const table = { heard: () => {} };
  for (const game of games) play(game, table);
  const seats = [...games];
  const times = [];
  while (times.length < CHANGES) {
    // Anywhere between two beats.
    await sleep(60 + Math.random() * 120);
    const lead = seats[1].lead === seats[1].in.slot ? 1 : seats[0].lead;
    const leader = seats[lead];
    const others = seats.filter((g) => g !== leader);
    const waiting = new Set(others);
    let from;
    const changed = new Promise((resolve, reject) => {
      const give = setTimeout(() => reject(new Error(`${how}: no change after ${times.length}`)), 5000);
      table.heard = (game, at) => {
        if (!waiting.delete(game) || waiting.size > 0) return;
        clearTimeout(give);
        resolve(at);
      };
    });
    if (how === "silent") {
      leader.mute = true;
      from = leader.lastSent;
    } else {
      from = performance.now();
      if (how === "leaves") leader.say({ do: "leave" });
      else leader.ws.terminate();
    }
    times.push((await changed) - from);
    table.heard = () => {};
    if (how === "silent") {
      leader.mute = false;
    } else {
      stop(leader);
      await leader.closed;
      const again = await server.enter(code, `P${lead}`, leader.key);
      again.ready(again.in.lead);
      play(again, table);
      seats[lead] = again;
    }
  }
  seats.forEach(stop);
  server.hangUp();
  times.sort((a, b) => a - b);
  const at = (share) => times[Math.min(times.length - 1, Math.floor(times.length * share))].toFixed(1);
  console.log(`${how.padEnd(6)} changes=${times.length} middle=${at(0.5)} ms p99=${at(0.99)} ms worst=${at(1)} ms`);
}

try {
  for (const how of ["leaves", "cut", "silent"]) await measure(how);
} finally {
  server.hangUp();
  server.stop();
}
