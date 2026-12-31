import { randomInt } from "node:crypto";
import type { Connection } from "./connection.js";
import type { Settings } from "./settings.js";

const LETTERS = "ABCDEFGHJKMNPQRSTUVWXYZ";
const CODE_LENGTH = 5;
const SEATS = 4;
const ALL = 255;
const HERE = 1;

export interface Seat {
  readonly room: Room;
  readonly slot: number;
  readonly key: string;
  name: string;
  line: Connection | null;
  timer?: NodeJS.Timeout;
}

export interface Room {
  readonly code: string;
  readonly seats: (Seat | undefined)[];
}

/** The rooms and places at the table, all in memory. */
export class Rooms {
  private readonly rooms = new Map<string, Room>();

  constructor(private readonly settings: Settings) {}

  get count(): number {
    return this.rooms.size;
  }

  get players(): number {
    let n = 0;
    for (const room of this.rooms.values()) for (const seat of room.seats) if (seat?.line) n++;
    return n;
  }

  start(line: Connection, name: string, key: string): void {
    if (this.rooms.size >= this.settings.maxRooms) return line.json({ is: "no", why: "busy" });
    let code: string;
    do code = Array.from({ length: CODE_LENGTH }, () => LETTERS[randomInt(LETTERS.length)]).join("");
    while (this.rooms.has(code));
    const room: Room = { code, seats: new Array(SEATS).fill(undefined) };
    this.rooms.set(code, room);
    const seat: Seat = { room, slot: 0, key, name, line };
    room.seats[0] = seat;
    line.seat = seat;
    this.welcome(line, seat);
    this.log("room opened");
  }

  /** False when there is no such room. */
  join(line: Connection, code: string, name: string, key: string): boolean {
    const room = this.rooms.get(code.toUpperCase());
    if (!room) return false;
    let seat = room.seats.find((s) => s?.key === key);
    const again = seat !== undefined;
    if (seat) {
      const old = seat.line;
      if (old) {
        old.seat = null;
        old.end(1000);
      }
      clearTimeout(seat.timer);
      seat.name = name;
      seat.line = line;
    } else {
      const slot = room.seats.indexOf(undefined);
      if (slot < 0) {
        line.json({ is: "no", why: "full" });
        return true;
      }
      seat = { room, slot, key, name, line };
      room.seats[slot] = seat;
    }
    line.seat = seat;
    this.welcome(line, seat);
    this.tell(room, seat, { is: "came", slot: seat.slot, name, again });
    this.log("player came");
    return true;
  }

  /** The connection is gone, the place is kept for a while. */
  lost(line: Connection): void {
    const seat = line.seat;
    if (!seat) return;
    line.seat = null;
    seat.line = null;
    this.tell(seat.room, seat, { is: "away", slot: seat.slot });
    const host = seat.slot === 0;
    seat.timer = setTimeout(
      () => (host ? this.close(seat.room) : this.free(seat)),
      host ? this.settings.hostAway : this.settings.guestAway,
    );
    seat.timer.unref();
    this.log("player away");
  }

  leave(line: Connection): void {
    const seat = line.seat;
    if (!seat) return;
    if (seat.slot === 0) return this.close(seat.room);
    line.seat = null;
    this.free(seat);
  }

  close(room: Room): void {
    this.rooms.delete(room.code);
    for (const seat of room.seats) {
      if (!seat) continue;
      clearTimeout(seat.timer);
      if (!seat.line) continue;
      seat.line.seat = null;
      seat.line.json({ is: "closed", why: "host left" });
    }
    room.seats.fill(undefined);
    this.log("room closed");
  }

  /** Forgets everything, for a stopping server. */
  clear(): void {
    for (const room of this.rooms.values())
      for (const seat of room.seats) {
        if (!seat) continue;
        clearTimeout(seat.timer);
        if (seat.line) seat.line.seat = null;
      }
    this.rooms.clear();
  }

  /** A binary frame: the first byte says for whom, and leaves saying from whom. */
  pass(from: Seat, frame: Buffer): void {
    if (frame.length === 0) return;
    const to = frame[0]!;
    const host = from.slot === 0;
    const here = frame.length > 1 && frame[1] === HERE;
    if (!host && to !== 0 && !here) return;

    // A copy of its own: what waits for a slow receiver must not hold on to the whole read buffer.
    const out = Buffer.allocUnsafeSlow(frame.length);
    frame.copy(out);
    out[0] = from.slot;
    for (const seat of from.room.seats) {
      if (!seat?.line || seat === from) continue;
      if (to === ALL || to === seat.slot) seat.line.send(out);
    }
  }

  private free(seat: Seat): void {
    clearTimeout(seat.timer);
    seat.line = null;
    seat.room.seats[seat.slot] = undefined;
    this.tell(seat.room, seat, { is: "left", slot: seat.slot });
    this.log("player left");
  }

  private welcome(line: Connection, seat: Seat): void {
    const players = seat.room.seats.flatMap((s) => (s ? [{ slot: s.slot, name: s.name, here: s.line !== null }] : []));
    line.json({ is: "in", code: seat.room.code, slot: seat.slot, host: 0, players });
  }

  private tell(room: Room, except: Seat, message: object): void {
    for (const seat of room.seats) if (seat && seat !== except) seat.line?.json(message);
  }

  // Counts only: never a code, a name or a key.
  private log(what: string): void {
    this.settings.log(`${new Date().toISOString()} ${what} rooms=${this.count} players=${this.players}`);
  }
}
