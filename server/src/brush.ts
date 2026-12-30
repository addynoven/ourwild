// Shared brushes: /api/brushes. A brush is settings only, a small JSON recipe; this is the port of
// Assets/Wildbrush/Features/World/BrushFile.cs and refuses anything that one would not read.
// Kept in the same KV store under "brush:<id>"; reports and the daily cap use the worlds' tables.
import type { Env } from "./index";
import { cleanName, hmac, ID_SHAPE, newId, sha256 } from "./text";

export const MOST_LETTERS = 8192;
const REPORTS_TO_HIDE = 3;
const REPORT_DAYS = 30;

export class BadBrush extends Error {}

type Fields = Record<string, unknown>;

// kind: looks, least spacing, smallest, largest, least above water, least from a cabin
const KINDS: Record<string, [number, number, number, number, number, number]> = {
  pine: [12, 2, 1, 24, 0.3, 2.5],
  bush: [3, 1.5, 0.3, 4, 0.25, 1.2],
  fern: [2, 1, 0.2, 2, 0.12, 0.5],
  flower: [1, 0.8, 0.2, 1.5, 0.12, 0.2],
  grass: [4, 0.62, 0, 0, 0.08, 0.3],
  rock: [1, 1.5, 0.1, 4, -2, 1.5],
};
const ICONS = ["tree", "flower", "stones"];
const GROUNDS = ["none", "woods", "meadow", "stones"];
const VOICES = ["piano", "chime", "plop", "bell"];
const ANIMALS = ["deer", "rabbit", "fox", "songbird", "duck", "squirrel", "owl", "butterfly", "firefly"];
export const TINTS = ["none", "snow", "gold", "rust", "rose", "lavender", "sky", "moss", "char"];
const HEADS = ["version", "id", "name", "maker", "icon", "ground", "note", "woods", "attracts", "grows", "after"];
const GROWTH = ["kind", "looks", "spacing", "density", "clump", "gold", "taller", "size", "big", "height", "slope",
  "water", "cabin", "tint"];
const NOT_FOR_GRASS = ["looks", "spacing", "clump", "gold", "size", "big", "height", "slope", "water", "cabin", "tint"];

function need(ok: boolean, what: string): void {
  if (!ok) throw new BadBrush(what);
}

function object(value: unknown, known: string[], at: string): Fields {
  need(typeof value === "object" && value !== null && !Array.isArray(value), `${at}: not an object`);
  for (const key of Object.keys(value as object)) need(known.includes(key), `${at}: unknown field ${key}`);
  return value as Fields;
}

function number(from: Fields, name: string, least: number, most: number, otherwise?: number): number {
  const value = Object.hasOwn(from, name) ? from[name] : otherwise;
  // The game compares in single precision.
  need(typeof value === "number" && Math.fround(value) >= Math.fround(least) && Math.fround(value) <= Math.fround(most),
    `${name}: out of bounds`);
  return value as number;
}

function word(value: unknown, known: string[], name: string): string {
  need(typeof value === "string" && known.includes(value), `${name}: not one of ${known.join(", ")}`);
  return value as string;
}

function list(value: unknown, least: number, most: number, name: string): unknown[] {
  need(Array.isArray(value) && value.length >= least && value.length <= most, `${name}: not a list of the right length`);
  return value as unknown[];
}

function text(from: Fields, name: string, required: boolean): string {
  if (!Object.hasOwn(from, name) && !required) return "";
  const value = from[name];
  need(typeof value === "string" && value.length <= 40, `${name}: not a text of at most 40 letters`);
  const clean = cleanName(value as string);
  need(!required || clean.length > 0, `${name}: is empty`);
  return clean;
}

function span(from: Fields, name: string, least: number, most: number): void {
  if (!Object.hasOwn(from, name)) return;
  const pair = list(from[name], 2, 2, name);
  for (const side of pair)
    need(side === null || (typeof side === "number" && Math.fround(side) >= Math.fround(least) && side <= most),
      `${name}: out of bounds`);
  need(pair[0] === null || pair[1] === null || (pair[0] as number) <= (pair[1] as number), `${name}: least above most`);
}

function growth(value: unknown): void {
  const g = object(value, GROWTH, "grows");
  const kind = word(g.kind, Object.keys(KINDS), "kind");
  const [looks, apart, smallest, largest, above, cabin] = KINDS[kind];
  const grass = kind === "grass";
  number(g, "density", grass ? -1 : 0, 1);
  if (grass) {
    for (const field of NOT_FOR_GRASS) need(!Object.hasOwn(g, field), `${field}: grass has none`);
    number(g, "taller", 0, 1, 0);
    return;
  }
  need(!Object.hasOwn(g, "taller"), "taller: only grass has it");
  need(!Object.hasOwn(g, "gold") || kind === "bush", "gold: only bushes have it");
  need(!Object.hasOwn(g, "big") || kind === "rock", "big: only rocks have it");
  number(g, "gold", 0, 1, 0);
  number(g, "clump", 0, 1, 0);
  number(g, "spacing", apart, 30, apart);
  if (Object.hasOwn(g, "looks")) {
    const chosen = list(g.looks, 1, looks, "looks");
    for (const look of chosen)
      need(Number.isInteger(look) && (look as number) >= 0 && (look as number) < looks, "looks: unknown");
    need(new Set(chosen).size === chosen.length, "looks: twice");
  }
  if (Object.hasOwn(g, "tint")) word(g.tint, TINTS, "tint");
  span(g, "size", smallest, largest);
  span(g, "big", smallest, largest);
  span(g, "height", above, 60);
  span(g, "slope", 0, 10);
  span(g, "water", 0, 30);
  span(g, "cabin", cabin, 60);
}

/** The recipe as it will be kept, with its names cleaned; throws <see BadBrush>. */
export function checkBrush(source: string): string {
  need(source.length <= MOST_LETTERS, "too long");
  let json: unknown;
  try {
    json = JSON.parse(source);
  } catch {
    throw new BadBrush("not JSON");
  }
  const top = object(json, HEADS, "brush");
  need(top.version === 1, "version");
  need(typeof top.id === "string" && /^[a-z0-9-]{1,32}$/.test(top.id), "id");
  const name = text(top, "name", true);
  const maker = text(top, "maker", false);
  const after = text(top, "after", false);
  word(top.icon, ICONS, "icon");
  need(!Object.hasOwn(top, "woods") || typeof top.woods === "boolean", "woods");
  const ground = object(top.ground, ["look", "cover"], "ground");
  word(ground.look, GROUNDS, "look");
  number(ground, "cover", 0, 1, 1);
  const note = object(top.note, ["voice", "step", "volume"], "note");
  word(note.voice, VOICES, "voice");
  need(Number.isInteger(number(note, "step", 0, 20)), "step");
  number(note, "volume", 0, 0.5);
  if (Object.hasOwn(top, "attracts")) for (const animal of list(top.attracts, 0, 16, "attracts")) word(animal, ANIMALS, "attracts");
  for (const one of list(top.grows, 0, 8, "grows")) growth(one);
  const kept: Fields = { ...top, name, maker };
  if (after) kept.after = after;
  else delete kept.after;
  const out = JSON.stringify(kept);
  need(out.length <= MOST_LETTERS, "too long");
  return out;
}

interface Kept {
  recipe: string;
  keyHash: string;
  hidden: boolean;
}

function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
  });
}

const refuse = (status: number, error: string) => json({ error }, status);

function place(request: Request): string {
  const ip = request.headers.get("CF-Connecting-IP") ?? "unknown";
  return ip.includes(":") ? ip.split(":").slice(0, 4).join(":") : ip;
}

/** At most 4 bytes a letter are read, whatever the request says about its length. */
async function body(request: Request): Promise<string | null> {
  const most = MOST_LETTERS * 4;
  if (Number(request.headers.get("Content-Length") ?? 0) > most) return null;
  const reader = request.body?.getReader();
  const decoder = new TextDecoder("utf-8", { fatal: false });
  let read = 0;
  let all = "";
  while (reader) {
    const { done, value } = await reader.read();
    if (done) break;
    read += value.byteLength;
    if (read > most) return null;
    all += decoder.decode(value, { stream: true });
  }
  all += decoder.decode();
  return all.length > MOST_LETTERS ? null : all;
}

async function create(request: Request, env: Env): Promise<Response> {
  const source = await body(request);
  if (source === null) return refuse(413, "too-big");
  let recipe: string;
  try {
    recipe = checkBrush(source);
  } catch (e) {
    if (e instanceof BadBrush) return refuse(400, "broken");
    throw e;
  }
  // The same daily cap as for worlds, in the same count.
  const day = new Date().toISOString().slice(0, 10);
  const who = await hmac(env.HASH_SECRET, `share ${day} ${place(request)}`);
  await env.DB.prepare("DELETE FROM shares WHERE day < ?").bind(day).run();
  const row = await env.DB.prepare(
    "INSERT INTO shares (who, day, n) VALUES (?, ?, 1) ON CONFLICT (who, day) DO UPDATE SET n = n + 1 RETURNING n")
    .bind(who, day).first<{ n: number }>();
  if (row!.n > Number(env.DAILY_SHARES)) return refuse(429, "too-many");
  const id = newId();
  const key = newId(32);
  const kept: Kept = { recipe, keyHash: await sha256(key), hidden: false };
  await env.WORLDS.put(`brush:${id}`, JSON.stringify(kept));
  return json({ id, key }, 201);
}

/** <paramref name="parts"/> are what follows /api/brushes in the path. */
export async function brushes(request: Request, env: Env, parts: (string | undefined)[]): Promise<Response> {
  const [id, action, extra] = parts;
  const method = request.method;
  if (extra !== undefined) return refuse(404, "nothing-here");
  const writing = method !== "GET";
  const { success } = await (writing ? env.LIMIT_WRITE : env.LIMIT_READ).limit({ key: place(request) });
  if (!success) return refuse(429, "too-many");
  if (!env.HASH_SECRET) return refuse(503, "busy");
  if (!id) return method === "POST" ? create(request, env) : refuse(404, "nothing-here");

  const kept = ID_SHAPE.test(id) ? await env.WORLDS.get<Kept>(`brush:${id}`, { type: "json" }) : null;
  if (!kept) return refuse(404, "unknown");
  if (!action && method === "GET") return kept.hidden ? refuse(403, "hidden") : json({ id, recipe: kept.recipe });
  if (!action && method === "DELETE") {
    const key = request.headers.get("Authorization")?.replace(/^Bearer /, "") ?? "";
    if ((await sha256(key)) !== kept.keyHash) return refuse(403, "wrong-key");
    await env.WORLDS.delete(`brush:${id}`);
    await env.DB.prepare("DELETE FROM reports WHERE world = ?").bind(`brush:${id}`).run();
    return json({ id });
  }
  if (action === "report" && method === "POST") {
    const world = `brush:${id}`;
    const now = Math.floor(Date.now() / 1000);
    const who = await hmac(env.HASH_SECRET, `report ${world} ${place(request)}`);
    await env.DB.batch([
      env.DB.prepare("DELETE FROM reports WHERE at < ?").bind(now - REPORT_DAYS * 86400),
      env.DB.prepare("INSERT OR IGNORE INTO reports (world, who, at) VALUES (?, ?, ?)").bind(world, who, now),
    ]);
    const count = await env.DB.prepare("SELECT COUNT(*) AS n FROM reports WHERE world = ?").bind(world)
      .first<{ n: number }>();
    if (count!.n >= REPORTS_TO_HIDE && !kept.hidden)
      await env.WORLDS.put(world, JSON.stringify({ ...kept, hidden: true }));
    return json({ ok: true });
  }
  return refuse(404, "nothing-here");
}
