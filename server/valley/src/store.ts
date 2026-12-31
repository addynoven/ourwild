// What a valley keeps on disk. No row is written for a frame: only when somebody new comes, when the lead
// changes and when a state is put.

/** A row of SQLite may not be big; files are cut into pieces of this. */
const PIECE = 1024 * 1024;
/** The land is a file like a state, under a number no state gets. */
const LAND = 0;
const NEWEST = 5;
const DAYS = 7;

export type Meta = {
  title: string;
  turn: number;
  /** Slot of who leads, -1 when nobody does. */
  lead: number;
  passed: number;
  /** The last turn in which somebody really played: a `Now` was taken or a state put. */
  played_turn: number;
  /** Whoever came in first to an empty valley may still put a copy of this turn; -1: nobody may. */
  offer: number;
  played: number;
};

export type Member = { slot: number; hash: string; name: string };

export type Save = { id: number; turn: number; version: number; saved: number; size: number };

export class Store {
  private readonly sql: SqlStorage;

  constructor(private readonly storage: DurableObjectStorage) {
    this.sql = storage.sql;
  }

  /** Null for a code nobody made: then nothing is written, and the object leaves no trace. */
  meta(): Meta | null {
    if (this.sql.exec("SELECT 1 FROM sqlite_master WHERE name = 'meta'").toArray().length === 0) return null;
    return this.sql.exec<Meta>("SELECT title, turn, lead, passed, played_turn, offer, played FROM meta").one();
  }

  create(title: string, name: string, hash: string, now: number): void {
    this.storage.transactionSync(() => {
      this.sql.exec(
        "CREATE TABLE meta (id INTEGER PRIMARY KEY, title TEXT, turn INTEGER, lead INTEGER, passed INTEGER, played_turn INTEGER, offer INTEGER, played INTEGER)");
      this.sql.exec("CREATE TABLE members (slot INTEGER PRIMARY KEY, hash TEXT, name TEXT)");
      this.sql.exec("CREATE TABLE saves (id INTEGER PRIMARY KEY, turn INTEGER, version INTEGER, saved INTEGER, size INTEGER)");
      this.sql.exec("CREATE TABLE pieces (save INTEGER, n INTEGER, bytes BLOB, PRIMARY KEY (save, n)) WITHOUT ROWID");
      this.sql.exec("INSERT INTO meta VALUES (1, ?, 0, -1, 0, 0, -1, ?)", title, now);
      this.sql.exec("INSERT INTO members VALUES (0, ?, ?)", hash, name);
    });
  }

  change(meta: Meta): void {
    this.sql.exec(
      "UPDATE meta SET turn = ?, lead = ?, passed = ?, played_turn = ?, offer = ?, played = ? WHERE id = 1",
      meta.turn, meta.lead, meta.passed, meta.played_turn, meta.offer, meta.played);
  }

  members(): Member[] {
    return this.sql.exec<Member>("SELECT slot, hash, name FROM members ORDER BY slot").toArray();
  }

  addMember(member: Member): void {
    this.sql.exec("INSERT INTO members VALUES (?, ?, ?)", member.slot, member.hash, member.name);
  }

  rename(slot: number, name: string): void {
    this.sql.exec("UPDATE members SET name = ? WHERE slot = ?", name, slot);
  }

  hasLand(): boolean {
    return this.sql.exec("SELECT 1 FROM pieces WHERE save = ? AND n = 0", LAND).toArray().length > 0;
  }

  putLand(bytes: Uint8Array): void {
    this.storage.transactionSync(() => this.write(LAND, bytes));
  }

  land(): Uint8Array {
    return this.read(LAND);
  }

  newest(): Save | null {
    return this.sql.exec<Save>("SELECT id, turn, version, saved, size FROM saves ORDER BY id DESC LIMIT 1").toArray()[0]
      ?? null;
  }

  state(save: Save): Uint8Array {
    return this.read(save.id);
  }

  /** Whole or not at all. The same turn and version again takes the place of the one before. */
  putState(bytes: Uint8Array, turn: number, version: number, meta: Meta, now: number): void {
    this.storage.transactionSync(() => {
      const last = this.newest();
      const id = (last?.id ?? LAND) + 1;
      this.write(id, bytes);
      this.sql.exec("INSERT INTO saves VALUES (?, ?, ?, ?, ?)", id, turn, version, now, bytes.length);
      if (last && last.turn === turn && last.version === version) this.drop(last.id);
      this.prune();
      this.change(meta);
    });
  }

  /** The newest 5 stay, and the last one of each of the last 7 days that have one. */
  private prune(): void {
    const all = this.sql.exec<{ id: number; saved: number }>("SELECT id, saved FROM saves ORDER BY id DESC").toArray();
    const days = new Set<number>();
    for (const [at, save] of all.entries()) {
      const day = Math.floor(save.saved / 86_400);
      const lastOfDay = !days.has(day) && days.size < DAYS;
      if (lastOfDay) days.add(day);
      if (at >= NEWEST && !lastOfDay) this.drop(save.id);
    }
  }

  private drop(id: number): void {
    this.sql.exec("DELETE FROM pieces WHERE save = ?", id);
    this.sql.exec("DELETE FROM saves WHERE id = ?", id);
  }

  private write(id: number, bytes: Uint8Array): void {
    for (let n = 0; n * PIECE < bytes.length; n++) {
      this.sql.exec("INSERT INTO pieces VALUES (?, ?, ?)", id, n, bytes.slice(n * PIECE, (n + 1) * PIECE));
    }
  }

  private read(id: number): Uint8Array {
    const pieces = this.sql.exec<{ bytes: ArrayBuffer }>("SELECT bytes FROM pieces WHERE save = ? ORDER BY n", id).toArray();
    const all = new Uint8Array(pieces.reduce((sum, p) => sum + p.bytes.byteLength, 0));
    let at = 0;
    for (const piece of pieces) {
      all.set(new Uint8Array(piece.bytes), at);
      at += piece.bytes.byteLength;
    }
    return all;
  }
}
