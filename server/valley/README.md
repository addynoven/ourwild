# The valley server

Keeps a valley that up to four friends share, and says whose game leads it. The rules are section 2 of
[`docs/adventure-valley.md`](../../docs/adventure-valley.md). A Cloudflare Worker with one SQLite Durable
Object for each valley, hibernating WebSockets. It passes messages on and does not understand the game.

It is online at `https://wildbrush-valley.wildbrush-share.workers.dev` on the Cloudflare Free plan
(WebSocket: `wss://wildbrush-valley.wildbrush-share.workers.dev/valley/CODE/play`).

## Run it on this computer

Node 22 or newer.

```sh
npm install
npm run dev          # http://127.0.0.1:8788, this computer only; data in .wrangler/
npm test             # real sockets against wrangler's local mode, about 40 s
npm run times        # 200 changes of leader each for leaves, cut, silent: about 4 minutes
```

`node test/times.mjs 20` is a short run of the last.

## How long a change of leader takes

200 changes of each kind, four games sending 10 times a second, everything on one computer, from the
leader's end until the last of the other three has heard `leads` (2026-12-31, wrangler 4.177.0):

| the leader | middle | 99 of 100 | worst | asked for |
|---|---|---|---|---|
| leaves | 7.9 ms | 22.1 ms | 27.6 ms | under 50 ms |
| is cut | 7.7 ms | 21.7 ms | 43.2 ms | under 50 ms |
| goes silent, line open | 1039 ms | 1067 ms | 1068 ms | under 1.3 s |

Online, the two ways to Cloudflare and back come on top. A silent leader costs the second of waiting
that the contract asks for; the rest is the same as the others.

## What one hour with four players costs

Today's Free plan limits (read 2026-12-31), for the whole account, reset at 00:00 UTC. Sources:
[Durable Objects pricing](https://developers.cloudflare.com/durable-objects/platform/pricing/),
[Durable Objects limits](https://developers.cloudflare.com/durable-objects/platform/limits/),
[Workers limits](https://developers.cloudflare.com/workers/platform/limits/),
[WebSockets](https://developers.cloudflare.com/durable-objects/best-practices/websockets/),
[lifecycle](https://developers.cloudflare.com/durable-objects/concepts/durable-object-lifecycle/).

The traffic is taken from [`adventure-together.md`](../../docs/adventure-together.md), section 3, on the high
side: each of four sends `Here` 10 times a second (40), the leader also `Animals` 4, `Now` 4 and `Clock`
0.5, the others wishes, bags and their shared things about 1.5 each (4.5): **53 frames a second come in**,
about 191,000 an hour. What goes out is free.

| | one hour | Free a day | hours a day that fit |
|---|---|---|---|
| Durable Object requests (20 frames count as 1) | about 9,600 | 100,000 | **about 10** |
| Duration (awake all hour, 128 MB) | 461 GB-s | 13,000 GB-s | about 28 |
| Rows written (180 states, about 5 rows each) | about 900 | 100,000 | about 110 |
| Rows read | under 10,000 | 5,000,000 | over 500 |
| Worker requests (entering, saving, reading) | about 200 | 100,000 | about 500 |

So **requests are what runs out: about 10 hours a day of four players, all valleys together.** Fewer frames
help one for one (standing still, `Here` is sent once a second). No row is written for a frame, and none
when the object sleeps or wakes. A sleeping or empty valley costs nothing but its storage.

**Storage:** 5 GB for the account, 1 GB for one valley. A valley holds its land (at most 6 MB) and at most
12 states (5 newest, and the last of each of 7 days played) of at most 4 MB: 54 MB at the very most, so
at least 90 such valleys fit. A valley with 1 MB of land and states of 300 KB holds under 5 MB.

When a limit is used up, calls fail until midnight UTC; games already in cannot save.

## Deploying and stopping

1. A Cloudflare account on the Free plan, `npx wrangler login`.
2. `npx wrangler deploy`. The first deploy makes the Durable Object class (`migrations` in `wrangler.jsonc`).
   No secrets and no database to set up. `LIMIT_NEW` and `LIMIT_GUESS` need ids (`7401`, `7402`) that no
   other Worker of the account uses.
3. The game uses `https://wildbrush-valley.wildbrush-share.workers.dev` for HTTP and
   `wss://wildbrush-valley.wildbrush-share.workers.dev/valley/CODE/play` for WebSocket.
4. Leave `observability` off: request logs would hold addresses.

To stop and remove the online server, run `npx wrangler delete --name wildbrush-valley` in this folder.

A deploy cuts every open line; the games come back by themselves and the first one in leads.

## Limits and what is kept

- A frame at most 64 KB. 256 KB a second, the leader 2 MB, each with 10 seconds' room; over it: `rate`.
- 12 lines into one valley, then `busy`.
- By place: 5 new valleys a minute, and after 10 wrong codes in a minute everything with a code is refused
  for a minute. The address goes to Cloudflare's rate limiter and, hashed with a random salt, stays in
  memory for that minute. It is never written.
- Kept for a valley: its title, the members' names, the SHA-256 of their keys, the land and the states.
  Nothing is deleted, and nobody can delete a valley yet.

## What is weak

- **A line that dies without closing** (a phone out of reach) is not noticed until Cloudflare gives it up.
  Its player still shows as here. If it led, the others' `quiet` moves the lead; if it was alone, whoever
  comes next gets no time away and switches after a second.
- **After the object slept**, how fast each line has sent is forgotten, and the leader counts as just heard.
- **Rate limits by place are approximate** and counted for each Cloudflare location apart.
- **Nothing limits the whole**: many places together could make valleys until the storage is full, or
  send until the day's requests are used up.
- **A code is all it takes** to become a member while a valley has a free slot.
- **Members are for good.** A lost key (a new computer) takes a new slot, and there is no way to free one.
- **A state is not looked into**: the leader is believed.
