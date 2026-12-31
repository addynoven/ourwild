import type { WebSocket } from "ws";
import type { Seat } from "./rooms.js";
import type { Settings } from "./settings.js";

/** What a frame costs at least, so that a flood of empty ones is a flood too. */
const FRAME_COST = 32;

/** One game's line to the server. Nothing here ever writes to a log. */
export class Connection {
  seat: Seat | null = null;
  lastSeen = Date.now();
  lastPing = Date.now();
  /** Refused and on the way out: nothing more is read. */
  dead = false;

  // A bucket that holds `rateSeconds` of the allowed speed: who stays above it that long runs dry.
  private used = 0;
  private usedAt = Date.now();

  constructor(
    readonly socket: WebSocket,
    readonly address: string,
    private readonly settings: Settings,
  ) {}

  /** Counts a received frame; false when the sender has been too fast for too long. */
  afford(bytes: number): boolean {
    const now = Date.now();
    const perSecond = this.seat?.slot === 0 ? this.settings.hostBytesPerSecond : this.settings.guestBytesPerSecond;
    this.used = Math.max(0, this.used - ((now - this.usedAt) / 1000) * perSecond) + Math.max(bytes, FRAME_COST);
    this.usedAt = now;
    return this.used <= perSecond * this.settings.rateSeconds;
  }

  json(message: object): void {
    this.send(JSON.stringify(message), false);
  }

  send(data: string | Buffer, binary = true): void {
    if (this.socket.readyState !== this.socket.OPEN) return;
    if (this.socket.bufferedAmount + Buffer.byteLength(data) > this.settings.maxWaiting) {
      this.socket.terminate();
      return;
    }
    this.socket.send(data, { binary });
  }

  /** Closes, and cuts the line if the other side does not answer. */
  end(code: number): void {
    this.dead = true;
    this.socket.close(code);
    setTimeout(() => this.socket.terminate(), 1_000).unref();
  }
}
