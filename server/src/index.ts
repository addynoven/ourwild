// Wildbrush's sharing server: worlds in KV, what is known about them in D1. No accounts, no cookies,
// no addresses stored.
import { BadWorld, check } from "./world";
import { brushes } from "./brush";
import { cleanName, hmac, ID_SHAPE, newId, sha256 } from "./text";

export interface Env {
  WORLDS: KVNamespace;
  DB: D1Database;
  LIMIT_WRITE: RateLimit;
  LIMIT_READ: RateLimit;
  /** Apart from the others, so that counting never uses up what sharing may do. */
  LIMIT_COUNT: RateLimit;
  /** A secret, set with `wrangler secret put`: keys the short-lived hashes of addresses. */
  HASH_SECRET: string;
  ALLOWED_ORIGINS: string;
  DAILY_SHARES: string;
}

/** A recipe's or a small world's file. */
const MOST_BYTES = 256 * 1024;
/** A big world's file: sixteen times the land. */
const MOST_BIG_BYTES = 4 * 1024 * 1024;
const REPORTS_TO_HIDE = 3;
const REPORT_DAYS = 30;
const COUNTED = ["opened", "stepped", "visited"];

class Refusal extends Error {
  constructor(public readonly status: number, public readonly code: string) {
    super(code);
  }
}

function allowed(origin: string, env: Env): boolean {
  if (env.ALLOWED_ORIGINS.split(",").includes(origin)) return true;
  return /^http:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(origin);
}

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
  });
}

const today = () => new Date().toISOString().slice(0, 10);

/** Where a request comes from, only to tell places apart. An IPv6 home has a whole /64. */
function place(request: Request): string {
  const ip = request.headers.get("CF-Connecting-IP") ?? "unknown";
  return ip.includes(":") ? ip.split(":").slice(0, 4).join(":") : ip;
}

async function limit(limiter: RateLimit, request: Request): Promise<void> {
  const { success } = await limiter.limit({ key: place(request) });
  if (!success) throw new Refusal(429, "too-many");
}

function secret(env: Env): string {
  if (!env.HASH_SECRET) throw new Refusal(503, "busy");
  return env.HASH_SECRET;
}

/** The day's cap on shares and updates, by a hash that only means something for this one day. */
async function spendShare(request: Request, env: Env): Promise<void> {
  const day = today();
  const who = await hmac(secret(env), `share ${day} ${place(request)}`);
  await env.DB.prepare("DELETE FROM shares WHERE day < ?").bind(day).run();
  const row = await env.DB.prepare(
    "INSERT INTO shares (who, day, n) VALUES (?, ?, 1) ON CONFLICT (who, day) DO UPDATE SET n = n + 1 RETURNING n")
    .bind(who, day).first<{ n: number }>();
  if (row!.n > Number(env.DAILY_SHARES)) throw new Refusal(429, "too-many");
}

async function count(env: Env, what: string): Promise<void> {
  await env.DB.prepare(
    "INSERT INTO counts (day, what, n) VALUES (?, ?, 1) ON CONFLICT (day, what) DO UPDATE SET n = n + 1")
    .bind(today(), what).run();
}

async function body(request: Request): Promise<Uint8Array> {
  if (Number(request.headers.get("Content-Length") ?? 0) > MOST_BIG_BYTES) throw new Refusal(413, "too-big");
  const reader = request.body?.getReader();
  const parts: Uint8Array[] = [];
  let length = 0;
  while (reader) {
    const { done, value } = await reader.read();
    if (done) break;
    length += value.byteLength;
    if (length > MOST_BIG_BYTES) throw new Refusal(413, "too-big");
    parts.push(value);
  }
  const all = new Uint8Array(length);
  let at = 0;
  for (const part of parts) {
    all.set(part, at);
    at += part.byteLength;
  }
  return all;
}

async function checkedWorld(request: Request): Promise<{ bytes: Uint8Array; version: number }> {
  const bytes = await body(request);
  try {
    const read = await check(bytes);
    // Only a big world may be a big file.
    if (bytes.length > MOST_BYTES && !read.big) throw new Refusal(413, "too-big");
    return { bytes, version: read.version };
  } catch (e) {
    if (!(e instanceof BadWorld)) throw e;
    if (bytes.length > MOST_BYTES) throw new Refusal(413, "too-big");
    throw new Refusal(e.problem === "too-big" ? 413 : e.problem === "newer" ? 422 : 400, e.problem);
  }
}

interface Row {
  id: string;
  key_hash: string;
  name: string;
  maker: string;
  first: string;
  version: number;
  rev: number;
  hidden: number;
}

const blob = (id: string, rev: number) => `${id}:${rev}`;

async function find(env: Env, id: string): Promise<Row> {
  const row = ID_SHAPE.test(id)
    ? await env.DB.prepare("SELECT * FROM worlds WHERE id = ?").bind(id).first<Row>()
    : null;
  if (!row) throw new Refusal(404, "unknown");
  return row;
}

async function own(request: Request, env: Env, id: string): Promise<Row> {
  const row = await find(env, id);
  const key = request.headers.get("Authorization")?.replace(/^Bearer /, "") ?? "";
  if ((await sha256(key)) !== row.key_hash) throw new Refusal(403, "wrong-key");
  return row;
}

async function create(request: Request, env: Env, query: URLSearchParams): Promise<Response> {
  await limit(env.LIMIT_WRITE, request);
  const { bytes, version } = await checkedWorld(request);
  await spendShare(request, env);
  const id = newId();
  const key = newId(32);
  await env.WORLDS.put(blob(id, 1), bytes);
  await env.DB.prepare(
    "INSERT INTO worlds (id, key_hash, name, maker, first, version, rev, hidden, day) VALUES (?, ?, ?, ?, ?, ?, 1, 0, ?)")
    .bind(id, await sha256(key), cleanName(query.get("name")), cleanName(query.get("maker")),
      cleanName(query.get("first")), version, today())
    .run();
  await count(env, "shared");
  return json({ id, key, rev: 1 }, 201);
}

async function update(request: Request, env: Env, id: string, query: URLSearchParams): Promise<Response> {
  await limit(env.LIMIT_WRITE, request);
  const row = await own(request, env, id);
  const { bytes, version } = await checkedWorld(request);
  await spendShare(request, env);
  const rev = row.rev + 1;
  await env.WORLDS.put(blob(id, rev), bytes);
  const keep = (field: "name" | "maker" | "first") =>
    query.has(field) ? cleanName(query.get(field)) : row[field];
  // Whether it is hidden stays: an update must not bring a reported world back.
  await env.DB.prepare("UPDATE worlds SET name = ?, maker = ?, first = ?, version = ?, rev = ?, day = ? WHERE id = ?")
    .bind(keep("name"), keep("maker"), keep("first"), version, rev, today(), id)
    .run();
  await env.WORLDS.delete(blob(id, row.rev));
  return json({ id, rev });
}

async function remove(request: Request, env: Env, id: string): Promise<Response> {
  await limit(env.LIMIT_WRITE, request);
  const row = await own(request, env, id);
  await env.DB.batch([
    env.DB.prepare("DELETE FROM worlds WHERE id = ?").bind(id),
    env.DB.prepare("DELETE FROM reports WHERE world = ?").bind(id),
  ]);
  await env.WORLDS.delete(blob(id, row.rev));
  return json({ id });
}

async function report(request: Request, env: Env, id: string): Promise<Response> {
  await limit(env.LIMIT_WRITE, request);
  await find(env, id);
  const now = Math.floor(Date.now() / 1000);
  const who = await hmac(secret(env), `report ${id} ${place(request)}`);
  await env.DB.batch([
    env.DB.prepare("DELETE FROM reports WHERE at < ?").bind(now - REPORT_DAYS * 86400),
    env.DB.prepare("INSERT OR IGNORE INTO reports (world, who, at) VALUES (?, ?, ?)").bind(id, who, now),
    env.DB.prepare("UPDATE worlds SET hidden = 1 WHERE id = ?1 AND (SELECT COUNT(*) FROM reports WHERE world = ?1) >= ?2")
      .bind(id, REPORTS_TO_HIDE),
  ]);
  return json({ ok: true });
}

async function describe(request: Request, env: Env, id: string): Promise<Response> {
  await limit(env.LIMIT_READ, request);
  const row = await find(env, id);
  if (row.hidden) throw new Refusal(403, "hidden");
  return json({ id, name: row.name, maker: row.maker, first: row.first, version: row.version, rev: row.rev });
}

async function file(request: Request, env: Env, id: string): Promise<Response> {
  await limit(env.LIMIT_READ, request);
  const row = await find(env, id);
  if (row.hidden) throw new Refusal(403, "hidden");
  // One revision never changes, so it may stay at the edge and in the browser.
  const bytes = await env.WORLDS.get(blob(id, row.rev), { type: "arrayBuffer", cacheTtl: 3600 });
  if (!bytes) throw new Refusal(404, "unknown");
  return new Response(bytes, {
    headers: { "Content-Type": "application/octet-stream", "Cache-Control": "public, max-age=86400" },
  });
}

async function route(request: Request, env: Env): Promise<Response> {
  const url = new URL(request.url);
  const method = request.method;
  const [api, kind, id, action, extra] = url.pathname.split("/").slice(1);
  if (api !== "api" || extra !== undefined) throw new Refusal(404, "nothing-here");
  if (kind === "count" && method === "POST" && COUNTED.includes(id) && !action) {
    await limit(env.LIMIT_COUNT, request);
    await count(env, id);
    return new Response(null, { status: 204 });
  }
  if (kind === "brushes") return brushes(request, env, [id, action]);
  if (kind === "worlds") {
    if (!id && method === "POST") return create(request, env, url.searchParams);
    if (id && !action && method === "GET") return describe(request, env, id);
    if (id && !action && method === "PUT") return update(request, env, id, url.searchParams);
    if (id && !action && method === "DELETE") return remove(request, env, id);
    if (id && action === "file" && method === "GET") return file(request, env, id);
    if (id && action === "report" && method === "POST") return report(request, env, id);
  }
  throw new Refusal(404, "nothing-here");
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const origin = request.headers.get("Origin");
    const ours = origin !== null && allowed(origin, env);
    let response: Response;
    if (origin !== null && !ours) response = json({ error: "not-for-you" }, 403);
    else if (request.method === "OPTIONS") response = new Response(null, { status: 204 });
    else {
      try {
        response = await route(request, env);
      } catch (e) {
        if (e instanceof Refusal) response = json({ error: e.code }, e.status);
        else {
          // A used-up daily allowance of KV or D1 ends up here.
          console.error(e instanceof Error ? e.message : e);
          response = json({ error: "busy" }, 503);
        }
      }
    }
    response = new Response(response.body, response);
    response.headers.set("Vary", "Origin");
    if (ours) {
      response.headers.set("Access-Control-Allow-Origin", origin);
      response.headers.set("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE");
      response.headers.set("Access-Control-Allow-Headers", "Authorization, Content-Type");
      response.headers.set("Access-Control-Max-Age", "86400");
    }
    return response;
  },
};
