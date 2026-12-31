// One valley: who is in, who leads, and the saves. It passes messages on and does not understand the game.
//
// The object may be put to sleep at any quiet moment, and then everything in memory is gone. So who a line
// belongs to is in its attachment, and the turn and the leader are in storage. Only what may be forgotten
// is kept in memory: when the leader was last heard (after waking: just now) and how fast a line has sent.
import { DurableObject } from "cloudflare:workers";
import type { Env } from "./index";
import { Store, type Meta } from "./store";
import { read, readKey, sha256 } from "./text";

const ALL = 255;
const SEATS = 4;
const READY = 4;
const NOW = 6;
const THINGS = 32;
/** Kinds that only who leads may send: welcome, piece, now, clock, animals. */
const LEADERS = [2, 3, NOW, 7, 33];

const SILENT_AFTER = 1_000;
const MAX_FRAME = 64 * 1024;
const BYTES_A_SECOND = 256 * 1024;
const LEADER_BYTES_A_SECOND = 2 * 1024 * 1024;
const RATE_SECONDS = 10;
/** What a frame costs at least, so that a flood of empty ones is a flood too. */
const FRAME_COST = 32;
/** Lines into one valley, those that never entered too. */
const MOST_LINES = 12;
const MOST_LAND = 6 * 1024 * 1024;
const MOST_STATE = 4 * 1024 * 1024;
const MOST_INT = 2 ** 31 - 1;
const SIGNAL_LIMIT = 120;
const SIGNAL_WINDOW = 10_000;

/** What a line keeps through sleep. */
type Line = {
  /** -1 until it has entered. */
  slot: number;
  /** Who has been in longest without a gap has the smallest. */
  since: number;
  ready: boolean;
  /** Was passed over as a silent leader, until it is heard again. */
  silent: boolean;
  /** While it leads: the version of its last `Now`, and whether there was one this turn. */
  passed: number;
  played: boolean;
  /** Refused or gone: nothing more is read, and its closing changes nothing. */
  dead: boolean;
};

const line = (ws: WebSocket) => ws.deserializeAttachment() as Line;
const keep = (ws: WebSocket, l: Line) => ws.serializeAttachment(l);
const seconds = () => Math.floor(Date.now() / 1000);
const refusal = (status: number, error: string) => Response.json({ error }, { status });

function send(ws: WebSocket, data: string | ArrayBuffer | Uint8Array): void {
  try {
    ws.send(data);
  } catch {
    // Closing under our hands: its close event will tell.
  }
}

const tell = (ws: WebSocket, message: object) => send(ws, JSON.stringify(message));

function close(ws: WebSocket, code: number): void {
  try {
    ws.close(code);
  } catch {
    // Already closed.
  }
}

export class ValleyObject extends DurableObject<Env> {
  private readonly store: Store;
  private meta: Meta | null;
  private heardLeader = Date.now();
  private readonly buckets = new WeakMap<WebSocket, { used: number; at: number }>();
  private readonly signals = new WeakMap<WebSocket, number[]>();

  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.store = new Store(ctx.storage);
    this.meta = this.store.meta();
  }

  /** False when the code is taken. */
  create(name: string, hash: string, title: string): boolean {
    if (this.meta) return false;
    this.store.create(title, name, hash, seconds());
    this.meta = this.store.meta();
    return true;
  }

  async fetch(request: Request): Promise<Response> {
    const response = await this.answer(request);
    // A refusal before the body was read would cut the line under a game that is still sending it.
    if (request.body && !request.bodyUsed) await request.body.pipeTo(new WritableStream()).catch(() => {});
    return response;
  }

  private async answer(request: Request): Promise<Response> {
    if (!this.meta) return new Response(null, { status: 404, headers: { "X-No-Valley": "1" } });
    const url = new URL(request.url);
    const what = url.pathname.split("/")[3];
    if (what === "play") return this.open();

    const key = readKey(request.headers.get("Authorization")?.replace(/^Bearer /, ""));
    const hash = key ? await sha256(key) : null;
    const slot = this.store.members().find((m) => m.hash === hash)?.slot;
    if (slot === undefined) return refusal(403, "not-yours");

    if (!what) return this.describe();
    if (what === "land") return request.method === "GET" ? this.getLand() : this.putLand(request, slot);
    return request.method === "GET" ? this.getState() : this.putState(request, slot, url.searchParams);
  }

  // ---- Over HTTP ----

  private describe(): Response {
    const members = this.store.members();
    const here = new Set(this.entered().map((ws) => line(ws).slot));
    return Response.json({
      title: this.meta!.title,
      names: members.map((m) => m.name),
      here: members.map((m) => here.has(m.slot)),
      played: here.size > 0 ? seconds() : this.meta!.played,
    });
  }

  private getLand(): Response {
    if (!this.store.hasLand()) return refusal(404, "empty");
    return new Response(this.store.land(), { headers: { "Content-Type": "application/octet-stream" } });
  }

  private getState(): Response {
    const save = this.store.newest();
    if (!save) return refusal(404, "empty");
    return new Response(this.store.state(save), {
      headers: {
        "Content-Type": "application/octet-stream",
        "X-Turn": String(save.turn),
        "X-Version": String(save.version),
        "X-Saved": String(save.saved),
      },
    });
  }

  private async putLand(request: Request, slot: number): Promise<Response> {
    if (slot !== 0) return refusal(403, "not-yours");
    if (this.store.hasLand()) return refusal(409, "kept");
    const bytes = await body(request, MOST_LAND);
    if (bytes instanceof Response) return bytes;
    // Another may have been quicker while this one was still coming in.
    if (this.store.hasLand()) return refusal(409, "kept");
    this.store.putLand(bytes);
    return Response.json({ size: bytes.length });
  }

  private async putState(request: Request, slot: number, query: URLSearchParams): Promise<Response> {
    const number = (name: string) => {
      const raw = query.get(name) ?? "";
      return /^\d{1,10}$/.test(raw) && Number(raw) <= MOST_INT ? Number(raw) : null;
    };
    const turn = number("turn");
    const version = number("version");
    if (turn === null || version === null) return refusal(400, "bad");
    const bytes = await body(request, MOST_STATE);
    if (bytes instanceof Response) return bytes;

    // Only now, with all of it here, is it asked whether it may be kept: the lead may have moved meanwhile.
    if (!this.store.hasLand()) return refusal(409, "empty");
    const meta = { ...this.meta! };
    const kept = this.store.newest();
    const newer = !kept || turn > kept.turn || (turn === kept.turn && version > kept.version);
    if (!kept) {
      // The first state comes before anybody has come in.
      if (slot !== 0 || turn > meta.turn) return refusal(409, "stale");
    } else {
      const leads = this.leader() !== undefined && meta.lead === slot;
      const same = turn === kept.turn && version === kept.version;
      const present = turn === meta.turn && (newer || same);
      const offered = turn === meta.offer && newer;
      if (!leads || !(present || offered)) return refusal(409, "stale");
      if (!present) {
        meta.passed = version;
        const ws = this.leader()!;
        keep(ws, { ...line(ws), passed: version });
      }
    }
    meta.offer = -1;
    meta.played_turn = Math.max(meta.played_turn, turn);
    meta.played = seconds();
    this.store.putState(bytes, turn, version, meta, meta.played);
    this.meta = meta;
    return Response.json({ turn, version, saved: meta.played });
  }

  // ---- The lines ----

  private open(): Response {
    const open = this.ctx.getWebSockets().filter((ws) => !line(ws).dead);
    if (open.length >= MOST_LINES) {
      const stranger = open.find((ws) => line(ws).slot < 0);
      if (stranger) this.refuse(stranger, "busy", 1013);
    }
    const [theirs, ours] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(ours!);
    keep(ours!, { slot: -1, since: 0, ready: false, silent: false, passed: 0, played: false, dead: false });
    return new Response(null, { status: 101, webSocket: theirs });
  }

  /** The lines that are in. */
  private entered(): WebSocket[] {
    return this.ctx.getWebSockets().filter((ws) => {
      const l = line(ws);
      return l.slot >= 0 && !l.dead && ws.readyState === WebSocket.READY_STATE_OPEN;
    });
  }

  /** Also a line that is closing and has not been reported yet: what it passed on still counts. */
  private leader(): WebSocket | undefined {
    return this.ctx.getWebSockets().find((ws) => {
      const l = line(ws);
      return !l.dead && l.slot === this.meta!.lead;
    });
  }

  webSocketMessage(ws: WebSocket, data: string | ArrayBuffer): void | Promise<void> {
    const l = line(ws);
    if (l.dead || !this.meta) return;
    const size = typeof data === "string" ? new TextEncoder().encode(data).length : data.byteLength;
    if (!this.afford(ws, l, size)) return this.refuse(ws, "rate", 1008);
    if (size > MAX_FRAME) return this.refuse(ws, "size", 1009);
    if (typeof data === "string") return this.obey(ws, l, data);
    if (l.silent) {
      l.silent = false;
      keep(ws, l);
    }
    if (l.slot >= 0) this.pass(ws, l, new Uint8Array(data));
  }

  webSocketClose(ws: WebSocket): void {
    this.gone(ws);
    close(ws, 1000);
  }

  webSocketError(ws: WebSocket): void {
    this.gone(ws);
  }

  private afford(ws: WebSocket, l: Line, bytes: number): boolean {
    const now = Date.now();
    const perSecond = l.slot >= 0 && l.slot === this.meta!.lead ? LEADER_BYTES_A_SECOND : BYTES_A_SECOND;
    const bucket = this.buckets.get(ws) ?? { used: 0, at: now };
    bucket.used = Math.max(0, bucket.used - ((now - bucket.at) / 1000) * perSecond) + Math.max(bytes, FRAME_COST);
    bucket.at = now;
    this.buckets.set(ws, bucket);
    return bucket.used <= perSecond * RATE_SECONDS;
  }

  private allowSignal(ws: WebSocket): boolean {
    const now = Date.now();
    const recent = (this.signals.get(ws) ?? []).filter((t) => now - t < SIGNAL_WINDOW);
    if (recent.length >= SIGNAL_LIMIT) {
      this.signals.set(ws, recent);
      return false;
    }
    recent.push(now);
    this.signals.set(ws, recent);
    return true;
  }

  private obey(ws: WebSocket, l: Line, text: string): void | Promise<void> {
    const message = read(text);
    if (message === "drop") return;
    if (typeof message === "string") return tell(ws, { is: "no", why: message });
    switch (message.do) {
      case "ping":
        return tell(ws, { is: "pong", t: message.t });
      case "leave":
        this.gone(ws);
        return close(ws, 1000);
      case "signal": {
        if (l.slot < 0 || message.to === l.slot) return;
        const other = this.entered().find((s) => line(s).slot === message.to);
        if (!other || !this.allowSignal(ws)) return;
        return tell(other, { is: "signal", from: l.slot, line: message.line, s: message.s });
      }
      case "quiet": {
        if (l.slot < 0 || l.slot === this.meta!.lead || message.turn !== this.meta!.turn) return;
        if (Date.now() - this.heardLeader < SILENT_AFTER) return;
        const old = this.leader();
        if (old) {
          // It has a gap now: the last to be asked again.
          keep(old, { ...line(old), silent: true, since: this.nextSince() });
        }
        return this.handOn(old);
      }
      case "enter":
        if (l.slot >= 0) return tell(ws, { is: "no", why: "bad" });
        // Hashing is the one thing here that takes a moment; nothing is decided before it is done.
        return sha256(message.key).then((hash) => this.enter(ws, message.name, hash));
    }
  }

  private nextSince(): number {
    return this.entered().reduce((most, ws) => Math.max(most, line(ws).since), 0) + 1;
  }

  private enter(ws: WebSocket, name: string, hash: string): void {
    const l = line(ws);
    if (l.dead || l.slot >= 0 || ws.readyState !== WebSocket.READY_STATE_OPEN) return;
    // Lines already closing go first, so that nobody is counted as in who is not.
    for (const other of this.ctx.getWebSockets()) {
      if (line(other).slot >= 0 && other.readyState !== WebSocket.READY_STATE_OPEN) this.gone(other);
    }
    const members = this.store.members();
    let member = members.find((m) => m.hash === hash);
    if (!member) {
      if (!this.store.hasLand() || !this.store.newest()) return this.refuse(ws, "empty", 1008);
      if (members.length >= SEATS) return this.refuse(ws, "full", 1008);
      member = { slot: members.length, hash, name };
      this.store.addMember(member);
      members.push(member);
    } else if (member.name !== name) {
      member.name = name;
      this.store.rename(member.slot, name);
    }

    // The same person on an older line: that one ends first, and hands the lead on if it had it.
    const wasIn = this.entered().length > 0;
    for (const old of this.entered()) {
      if (line(old).slot !== member.slot) continue;
      this.gone(old);
      close(old, 1000);
    }

    const others = this.entered();
    let away = 0;
    const entered: Line = { ...l, slot: member.slot, since: this.nextSince(), passed: 0 };
    if (others.length === 0) {
      const save = this.store.newest();
      const meta = { ...this.meta! };
      meta.turn++;
      meta.lead = member.slot;
      meta.passed = save?.version ?? 0;
      meta.offer = meta.played_turn;
      if (!wasIn && save) away = Math.max(0, seconds() - save.saved);
      this.store.change(meta);
      this.meta = meta;
      entered.passed = meta.passed;
      this.heardLeader = Date.now();
    }
    keep(ws, entered);

    const here = new Set(this.entered().map((s) => line(s).slot));
    const leader = this.leader();
    tell(ws, {
      is: "in",
      slot: member.slot,
      lead: this.meta!.lead,
      turn: this.meta!.turn,
      passed: leader ? line(leader).passed : this.meta!.passed,
      away,
      players: members.map((m) => ({ slot: m.slot, name: m.name, here: here.has(m.slot) })),
    });
    for (const other of others) tell(other, { is: "came", slot: member.slot, name: member.name });
    // A valley whose lines were all cut by the server's own restart may still name a leader who is not there.
    if (!leader) this.handOn(undefined);
  }

  /** A line is gone for good: the others are told and, when it led, the next one leads in this same call. */
  private gone(ws: WebSocket): void {
    const l = line(ws);
    if (l.dead) return;
    keep(ws, { ...l, dead: true });
    if (l.slot < 0 || !this.meta) return;
    const rest = this.entered();
    for (const other of rest) tell(other, { is: "gone", slot: l.slot });
    if (l.slot === this.meta.lead) this.handOn(ws);
  }

  /** The lead moves from `old` to who has been in longest and has the world, or to nobody. */
  private handOn(old: WebSocket | undefined): void {
    const meta = { ...this.meta! };
    if (old) {
      const was = line(old);
      meta.passed = was.passed;
      if (was.played) meta.played_turn = Math.max(meta.played_turn, meta.turn);
      keep(old, { ...was, played: false });
    }
    const next = this.entered()
      .filter((ws) => ws !== old)
      .map((ws) => ({ ws, l: line(ws) }))
      .sort((a, b) => Number(a.l.silent) - Number(b.l.silent) || Number(b.l.ready) - Number(a.l.ready)
        || a.l.since - b.l.since)[0];
    meta.offer = -1;
    if (next) {
      meta.turn++;
      meta.lead = next.l.slot;
      keep(next.ws, { ...next.l, passed: meta.passed, played: false });
      this.heardLeader = Date.now();
    } else {
      meta.lead = -1;
      meta.played = seconds();
    }
    // Written first: the runtime sends nothing until it is safe, so a turn once heard never comes again.
    this.store.change(meta);
    this.meta = meta;
    if (!next) return;
    for (const ws of this.entered()) tell(ws, { is: "leads", slot: meta.lead, turn: meta.turn, passed: meta.passed });
  }

  /** A binary frame: the first byte says for whom, and leaves saying from whom. */
  private pass(ws: WebSocket, from: Line, frame: Uint8Array): void {
    if (frame.length === 0) return;
    const to = frame[0]!;
    const kind = frame[1];
    const leads = from.slot === this.meta!.lead;
    if (leads) this.heardLeader = Date.now();
    else if (kind !== undefined && (LEADERS.includes(kind) || (kind === THINGS && to !== this.meta!.lead))) return;

    if (kind === NOW) {
      if (to !== ALL || frame.length < 10) return;
      const view = new DataView(frame.buffer, frame.byteOffset);
      if (view.getInt32(2, true) !== this.meta!.turn) return;
      keep(ws, { ...from, ready: true, passed: view.getInt32(6, true), played: true });
    } else if (kind === READY && !from.ready) {
      keep(ws, { ...from, ready: true });
    }

    frame[0] = from.slot;
    for (const other of this.entered()) {
      if (other === ws) continue;
      if (to === ALL || to === line(other).slot) send(other, frame);
    }
  }

  private refuse(ws: WebSocket, why: string, code: number): void {
    tell(ws, { is: "no", why });
    this.gone(ws);
    close(ws, code);
  }
}

/** The whole body, or a refusal. One that breaks off half way throws, and nothing of it is kept. */
async function body(request: Request, most: number): Promise<Uint8Array | Response> {
  const declared = request.headers.get("Content-Length");
  const reader = request.body?.getReader();
  const parts: Uint8Array[] = [];
  let length = 0;
  try {
    while (reader) {
      const { done, value } = await reader.read();
      if (done) break;
      length += value.byteLength;
      // What is too much is read to its end and dropped, so that the answer still arrives.
      if (length <= most) parts.push(value);
    }
  } catch {
    return refusal(400, "bad");
  }
  if (length > most) return refusal(413, "too-big");
  if (length === 0 || (declared !== null && Number(declared) !== length)) return refusal(400, "bad");
  const all = new Uint8Array(length);
  let at = 0;
  for (const part of parts) {
    all.set(part, at);
    at += part.byteLength;
  }
  return all;
}
