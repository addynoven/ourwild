# The play server

A room for up to four friends, joined with a five-letter code. The rules are section 2 of
[`docs/adventure-together.md`](../../docs/adventure-together.md). The server only passes messages on:
the game of the host is the truth, nothing is written to disk.

## Why `ws` and not Colyseus

- The contract fixes the wire: plain JSON text frames and `[one byte][payload]` binary frames on `/play`.
- Colyseus brings its own protocol and its own client library; the game would have to speak it.
- Its strengths are server-side game state, state sync and matchmaking. Here the host's game holds the state.
- The game uses .NET's `ClientWebSocket` (and later the browser's `WebSocket`), which speak to `ws` as they are.
- What is left to write (rooms, keys, limits) is small; with Colyseus it would still be ours to write.
- `ws` does the WebSocket protocol: handshake, framing, ping/pong, size limits.
- `ws` has no dependencies of its own.

Credit: [`ws`](https://github.com/websockets/ws) 8, MIT licence.

## Start it on a Mac at home

1. Install Node 22 or newer (`brew install node`, or from nodejs.org).
2. In this folder:

   ```sh
   npm install
   npm start                     # this Mac only: 127.0.0.1:8787
   HOST=0.0.0.0 npm start        # also friends in the same Wi-Fi
   ```

3. `curl http://127.0.0.1:8787/health` answers `{"ok":true,"rooms":0,"players":0}`.
4. Friends at home use `ws://<the Mac's address>:8787/play` (`ipconfig getifaddr en0` shows the address).
   macOS may ask whether `node` may accept connections.

`PORT` (8787) and `HOST` (127.0.0.1) are the only settings. Ctrl-C or SIGTERM tells everyone and stops.
A sleeping Mac ends the game: `caffeinate -i npm start` keeps it awake.

The log has the time, what happened, and the number of rooms and players. No codes, names, keys or game data.

## Try it

```sh
npm test                          # real connections on a free port
node try.mjs 127.0.0.1:8787       # four players, 20 s: delay (middle and worst) and loss
```

## To put it online

It is **not** online. It would need:

- **TLS.** A reverse proxy (Caddy, nginx) or a tunnel in front, so games use `wss://`. It must pass the
  WebSocket upgrade and allow idle connections for more than 40 s.
- **The real address of a player.** Behind a proxy every connection comes from the proxy, so the limits
  "20 connections" and "10 wrong codes a minute" would hit everybody together. The server would have to
  read the address from a header of that one trusted proxy (not built yet).
- **A limit on the whole.** Each limit is per connection or per address. Many addresses together could
  fill 500 rooms, or make receivers that do not read hold up to 8 MB each. Give the process a memory
  limit and set the proxy's limits.
- **Restarting.** A service (systemd, launchd, a container) that starts it again. Rooms are in memory:
  a restart ends them all. One process only; two would not know each other's rooms.
- A host name, a machine with a public address or a tunnel, and somebody who looks at the log.

## How the limits are counted

- Bytes a second: each connection may be 10 seconds' worth ahead of its speed (guest 256 KB/s, host 2 MB/s).
  Faster than that for longer and it gets `rate`. A frame counts at least 32 bytes.
- A frame over 64 KB gets `size`; one over 128 KB is cut off by `ws` (close code 1009) without a word.
- Over 20 connections from one address: `busy`; over 40 the line is cut.
- Over 10 wrong codes in a minute: every `join` from that address gets `rate` until the minute has passed.
