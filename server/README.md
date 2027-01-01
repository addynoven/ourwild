# Wildbrush's sharing server

One Cloudflare Worker. Worlds are in KV (a world is one file of 2 to 250 KB); what is known about them,
the reports and the daily counters are in D1. No accounts, no cookies, no request logs.

| Call | Does |
|---|---|
| `POST /api/worlds?name=&maker=&first=` | share: body is the world file; answers `id`, `key` |
| `GET /api/worlds/:id` | name, maker, first maker, version, revision |
| `GET /api/worlds/:id/file?rev=n` | the world file |
| `PUT /api/worlds/:id` | update, with `Authorization: Bearer <key>` |
| `DELETE /api/worlds/:id` | delete, with the key |
| `POST /api/worlds/:id/report` | report; 3 places hide the world |
| `POST /api/brushes` | share a brush: body is the recipe (JSON); answers `id`, `key` |
| `GET /api/brushes/:id` | the recipe |
| `DELETE /api/brushes/:id` | delete, with the key |
| `POST /api/brushes/:id/report` | report; 3 places hide the brush |
| `POST /api/count/opened\|stepped\|visited` | the daily counters (`shared` is counted by itself) |

Errors are `{"error": code}`: `unknown`, `hidden`, `wrong-key`, `broken`, `newer`, `too-big`,
`too-many`, `busy`.

## What is checked

At most 256 KB, or 4 MB for a big world (version 9, 1536 m) or a huge one (version 10, 4096 m, of whose land
only the changed chunks are in the file); a gzip that unpacks to at most 4 MB, or 60 MB for a big or huge world,
read as a stream and not kept; the magic number and a version the server knows (8 is refused);
every count and number read to the end of the file (`src/world.ts`, the port of `WorldStore.cs`);
names cut to 40 letters of plain text. Ids are 10 random letters of 62.

**When the game's world format gets a new version, teach `src/world.ts` first and deploy the server
before the game.** Otherwise sharing answers `newer`. To make a fresh test world, run the EditMode test
`Wildbrush.Tests.KeepingTests.WriteTheServersSample`.

## What is kept about people

- Reports: a keyed hash (HMAC) of world + address, deleted after 30 days.
- Sharing cap: a keyed hash of day + address, deleted when the next day's first share comes.
- Counters: only day, name, number.
- The per-minute limit is Cloudflare's rate limiting binding; nothing is stored by us.

## Limits of the free plan

Looked up on 2026-12-30.

| What | Free | When it is used up |
|---|---|---|
| Worker requests ([limits](https://developers.cloudflare.com/workers/platform/limits/#daily-requests)) | 100,000 a day | Cloudflare answers error 1027; the page says there is no connection |
| Worker CPU ([limits](https://developers.cloudflare.com/workers/platform/limits/#cpu-time)) | 10 ms a request | that request fails. Unpacking the largest worlds is the only work near this |
| KV ([pricing](https://developers.cloudflare.com/kv/platform/pricing/)) | 100,000 reads, 1,000 writes, 1,000 deletes a day; 1 GB | sharing (or visiting) answers `busy` until 00:00 UTC |
| D1 ([pricing](https://developers.cloudflare.com/d1/platform/pricing/)) | 5 million rows read, 100,000 written a day; 500 MB a database | `busy` |
| Rate limiting binding ([docs](https://developers.cloudflare.com/workers/runtime-apis/bindings/rate-limit/)) | counts apart in each location, roughly | |

So about **1,000 new or updated shares a day**, and about 15,000 to 50,000 shared worlds in all
(1 GB at 20 to 60 KB each). Nothing is billed on the free plan: it stops, it does not charge.

KV was chosen over R2 because R2 needs an R2 subscription with a checkout step on the account
([get started](https://developers.cloudflare.com/r2/get-started/)), even within its free allowance.

Edge caching: KV keeps a read revision at the edge for an hour and the browser keeps it for a day.
A `workers.dev` address has no other edge cache.

## Local

```sh
npm install
npm run db:local
echo 'HASH_SECRET=anything-for-local' > .dev.vars
npm run dev          # http://127.0.0.1:8787, which the game uses when served from localhost
npm test             # types, then the whole server against wrangler's local mode
```

## Deploy

Run in `server/`. Nothing here switches on anything paid. First set up on 2026-12-30: for a new version
of the server only `npm install` and `npx wrangler deploy` are needed (steps 3 to 5 and 7 are done once).

1. `npm install`
2. `npx wrangler login`
3. `npx wrangler kv namespace create WORLDS` and put the printed id in `wrangler.jsonc`
   in place of `REPLACE_WITH_KV_ID`.
4. `npx wrangler d1 create wildbrush` and put the printed `database_id` in place of `REPLACE_WITH_D1_ID`.
5. `npx wrangler d1 execute DB --remote --file schema.sql`
6. `npx wrangler deploy`, then note the address it prints, `https://wildbrush-share.<subdomain>.workers.dev`.
7. `openssl rand -hex 32 | npx wrangler secret put HASH_SECRET`
8. The address is `SHARE_SERVER` in `Assets/WebGLTemplates/Wildbrush/index.html`
   (now `https://wildbrush-share.wildbrush-share.workers.dev`); after changing it, build the web game
   and publish it. (An already built `index.html` can be edited the same way.)
9. Check: open the published game, share a world, open the link in a private window.

`ALLOWED_ORIGINS` in `wrangler.jsonc` is `https://addynoven.github.io`; localhost is always allowed.

## The owner's command

`admin.mjs` knows worlds only. A brush is removed with
`npx wrangler kv key delete --binding WORLDS brush:<id> --remote`.

```sh
npm run admin -- list              # all worlds, most reported first
npm run admin -- list --hidden
npm run admin -- unhide <id>
npm run admin -- remove <id>
npm run admin -- counts            # opened, stepped, shared, visited by day
```

It uses your wrangler login; the server has no admin door. `--local` works on the test data.
