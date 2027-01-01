// The shared valley (docs/adventure-valley.md, section 2). One Durable Object for each valley; this Worker
// only finds it and keeps the limits by place. No accounts, no logs, no address kept.
import { cleanName, cleanTitle, newCode, readCode, readKey, sha256 } from "./text";
import type { ValleyObject } from "./valley";

export { ValleyObject } from "./valley";

export interface Env {
  VALLEY: DurableObjectNamespace<ValleyObject>;
  LIMIT_NEW: RateLimit;
  LIMIT_GUESS: RateLimit;
}

const refusal = (status: number, error: string) => Response.json({ error }, { status });

const ALLOWED_ORIGINS = ["https://addynoven.github.io"];

function allowed(origin: string): boolean {
  if (ALLOWED_ORIGINS.includes(origin)) return true;
  return /^http:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(origin);
}

/** Where a request comes from, only to tell places apart. An IPv6 home has a whole /64. */
function place(request: Request): string {
  const ip = request.headers.get("CF-Connecting-IP") ?? "unknown";
  return ip.includes(":") ? ip.split(":").slice(0, 4).join(":") : ip;
}

// Places that guessed too often, for a minute, in memory only and as a hash that means nothing elsewhere.
let salt: string | undefined;
const shut = new Map<string, number>();

async function hidden(request: Request): Promise<string> {
  salt ??= crypto.randomUUID();
  return sha256(salt + place(request));
}

/** A refusal on a WebSocket: a game can only read why from a message. */
function refuseSocket(why: string): Response {
  const [theirs, ours] = Object.values(new WebSocketPair());
  ours.accept();
  ours.send(JSON.stringify({ is: "no", why }));
  ours.close(1008);
  return new Response(null, { status: 101, webSocket: theirs });
}

async function create(request: Request, env: Env, query: URLSearchParams): Promise<Response> {
  const key = readKey(request.headers.get("Authorization")?.replace(/^Bearer /, ""));
  const name = cleanName(query.get("name"));
  if (!key || !name) return refusal(400, "bad");
  if (!(await env.LIMIT_NEW.limit({ key: place(request) })).success) return refusal(429, "too-many");
  const hash = await sha256(key);
  for (let tries = 0; tries < 3; tries++) {
    const code = newCode();
    if (await env.VALLEY.getByName(code).create(name, hash, cleanTitle(query.get("title")))) {
      return Response.json({ code }, { status: 201 });
    }
  }
  return refusal(503, "busy");
}

async function route(request: Request, env: Env): Promise<Response> {
  const url = new URL(request.url);
  const [root, raw, what, extra] = url.pathname.split("/").slice(1);
  if (root !== "valley" || extra !== undefined) return refusal(404, "nothing-here");
  if (!raw) return request.method === "POST" ? create(request, env, url.searchParams) : refusal(404, "nothing-here");

  const method = request.method;
  const socket = what === "play" && request.headers.get("Upgrade")?.toLowerCase() === "websocket";
  const known = socket
    || (!what && method === "GET")
    || ((what === "land" || what === "state") && (method === "GET" || method === "PUT"));
  if (!known) return refusal(404, "nothing-here");

  const who = await hidden(request);
  if ((shut.get(who) ?? 0) > Date.now()) return socket ? refuseSocket("rate") : refusal(429, "too-many");

  const code = readCode(raw);
  if (code) {
    const response = await env.VALLEY.getByName(code).fetch(request);
    if (response.headers.get("X-No-Valley") === null) return response;
  }
  if (!(await env.LIMIT_GUESS.limit({ key: place(request) })).success) {
    for (const [other, until] of shut) if (until <= Date.now()) shut.delete(other);
    shut.set(who, Date.now() + 60_000);
    return socket ? refuseSocket("rate") : refusal(429, "too-many");
  }
  return socket ? refuseSocket("code") : refusal(404, "unknown");
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const origin = request.headers.get("Origin");
    const ours = origin !== null && allowed(origin);
    let response: Response;
    // Refuse foreign pages (including WebSocket upgrades) before any limit or Durable Object is touched.
    if (origin !== null && !ours) response = refusal(403, "not-for-you");
    else if (request.method === "OPTIONS") response = new Response(null, { status: 204 });
    else {
      try {
        response = await route(request, env);
      } catch {
        // A used-up daily allowance ends up here. Nothing of the request is written anywhere.
        console.error("valley request failed");
        response = refusal(503, "busy");
      }
    }
    if (response.status === 101) return response;
    response = new Response(response.body, response);
    response.headers.set("Vary", "Origin");
    if (ours) {
      response.headers.set("Access-Control-Allow-Origin", origin);
      response.headers.set("Access-Control-Allow-Methods", "GET, POST, PUT");
      response.headers.set("Access-Control-Allow-Headers", "Authorization, Content-Type");
      response.headers.set("Access-Control-Max-Age", "86400");
    }
    return response;
  },
};
