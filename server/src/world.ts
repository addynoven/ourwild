// The reader of Assets/Wildbrush/Features/World/WorldStore.cs, ported: it walks a whole world file
// and refuses anything the game would not have written. When the game's format gets a new version,
// this file must learn it before the new game is published.

export const MAGIC = 0x57494c44; // "WILD"
export const NEWEST = 7;
const SIZE = 384;
const HALF = SIZE / 2;
const CELLS = SIZE * SIZE;
/** Bytes of maps per cell: height and rivers; version 5 adds sea and cliffs; version 6 has two bytes of
 * height and a map of painted ground. */
const maps = (version: number) => (version >= 6 ? 6 : version >= 5 ? 4 : 2);
const mostThings = (version: number) => (version >= 6 ? 4096 : 256);
/** Pier, boat, lighthouse; version 6 adds rocks, plants, shells and driftwood. */
const thingKinds = (version: number) => (version >= 6 ? 11 : 3);
const SMALLEST_SIZE = 0.2;
const LARGEST_SIZE = 6;
const LONGEST_PIER = 20;
const TILE_CELLS = 32 * 32;
const TILES = (SIZE / 32) ** 2;
const MOST_PAINTED = 16;
const LONGEST_RECIPE = 8192 * 4;
const MOST_CABINS = 4096;
/** Version 7: the season, names on the map, the generator's code, where one has been. */
const SEASONS = 4;
const MOST_NAMES = 64;
const LONGEST_NAME = 32;
const LONGEST_MADE_FROM = 64;
const PLACE_KINDS = 17;
const SEEN_BYTES = (48 * 48) / 8;
/** A little more than the largest world the format allows: 16 full brushes and 4096 cabins. */
export const MOST_UNPACKED = 4 * 1024 * 1024;

export type WorldProblem = "broken" | "newer" | "too-big";

export class BadWorld extends Error {
  constructor(public readonly problem: WorldProblem, what: string) {
    super(what);
  }
}

/** Unpacks a gzip file, stopping as soon as it grows past the limit. */
export async function unpack(packed: Uint8Array, most: number = MOST_UNPACKED): Promise<Uint8Array> {
  const stream = new Response(packed).body!.pipeThrough(new DecompressionStream("gzip"));
  const reader = stream.getReader();
  const parts: Uint8Array[] = [];
  let length = 0;
  for (;;) {
    let step: ReadableStreamReadResult<Uint8Array>;
    try {
      step = await reader.read();
    } catch {
      throw new BadWorld("broken", "not a whole gzip file");
    }
    if (step.done) break;
    length += step.value.byteLength;
    if (length > most) {
      await reader.cancel().catch(() => {});
      throw new BadWorld("too-big", "unpacks to too much");
    }
    parts.push(step.value);
  }
  const all = new Uint8Array(length);
  let at = 0;
  for (const part of parts) {
    all.set(part, at);
    at += part.byteLength;
  }
  return all;
}

class Cursor {
  private at = 0;
  private readonly view: DataView;

  constructor(private readonly data: Uint8Array) {
    this.view = new DataView(data.buffer, data.byteOffset, data.byteLength);
  }

  private take(count: number): number {
    if (count < 0 || this.at + count > this.data.byteLength) throw new BadWorld("broken", "cut short");
    const from = this.at;
    this.at += count;
    return from;
  }

  int(): number {
    return this.view.getInt32(this.take(4), true);
  }

  float(least: number, most: number): number {
    const value = this.view.getFloat32(this.take(4), true);
    // Also refuses NaN and the infinities.
    if (!(value >= least && value <= most)) throw new BadWorld("broken", "a number is out of bounds");
    return value;
  }

  byte(): number {
    return this.data[this.take(1)];
  }

  skip(count: number): void {
    this.take(count);
  }

  count(most: number): number {
    const value = this.int();
    if (value < 0 || value > most) throw new BadWorld("broken", "a count is out of bounds");
    return value;
  }

  text(longest: number = LONGEST_RECIPE): string {
    const length = this.count(longest);
    const from = this.take(length);
    // A byte order mark counts as a character, as it does in the game.
    return new TextDecoder("utf-8", { ignoreBOM: true }).decode(this.data.subarray(from, from + length));
  }

  /** At most so many characters, counted as the game counts them. */
  short(most: number): void {
    if (this.text(most * 3).length > most) throw new BadWorld("broken", "a text is too long");
  }

  get done(): boolean {
    return this.at === this.data.byteLength;
  }
}

export interface WorldSummary {
  version: number;
  brushes: number;
  cabins: number;
}

/** Reads an unpacked world to its end, or throws <see BadWorld>. */
export function parse(data: Uint8Array): WorldSummary {
  const from = new Cursor(data);
  if (from.int() !== MAGIC) throw new BadWorld("broken", "not a world");
  const version = from.int();
  if (version > NEWEST) throw new BadWorld("newer", "made with a newer version");
  if (version < 1 || from.int() !== SIZE) throw new BadWorld("broken", "not a world");
  from.int(); // seed
  from.skip(maps(version) * CELLS);
  let brushes = 0;
  if (version >= 4) {
    brushes = from.count(MOST_PAINTED);
    const seen = new Set<string>();
    for (let n = 0; n < brushes; n++) {
      const id = from.text();
      from.text(); // the recipe: the game reads it itself and leaves out one it cannot
      if (seen.has(id)) throw new BadWorld("broken", "a brush is there twice");
      seen.add(id);
      const tiles = from.count(TILES);
      for (let i = 0; i < tiles; i++) {
        if (from.byte() >= TILES) throw new BadWorld("broken", "a bad tile");
        from.skip(TILE_CELLS);
      }
    }
  } else from.skip(3 * CELLS);
  const cabins = from.count(MOST_CABINS);
  for (let i = 0; i < cabins; i++) {
    from.float(-HALF, HALF);
    from.float(-HALF, HALF);
    from.float(-360, 360);
  }
  if (version >= 2 && from.byte() !== 0) {
    from.float(-HALF, HALF); // x
    from.float(-100, 1000); // y
    from.float(-HALF, HALF); // z
    from.float(-1e7, 1e7); // yaw: it keeps counting as one turns
    from.float(-90, 90); // pitch
    from.byte();
  }
  if (version >= 3) {
    from.float(0, 24);
    from.byte();
  }
  if (version >= 5) {
    const things = from.count(mostThings(version));
    for (let i = 0; i < things; i++) {
      if (from.byte() >= thingKinds(version)) throw new BadWorld("broken", "an unknown thing");
      from.float(-HALF, HALF);
      from.float(-HALF, HALF);
      from.float(-99999, 99999);
      from.float(0, LONGEST_PIER + 1);
      if (version >= 6) {
        from.float(Math.fround(SMALLEST_SIZE), LARGEST_SIZE);
        from.int(); // seed
      }
    }
    from.int(); // the boat one sits in: the game ignores a number that names none
  }
  if (version >= 7) {
    if (from.byte() >= SEASONS) throw new BadWorld("broken", "an unknown season");
    const names = from.count(MOST_NAMES);
    for (let i = 0; i < names; i++) {
      if (from.byte() >= PLACE_KINDS) throw new BadWorld("broken", "an unknown place");
      from.float(-HALF, HALF);
      from.float(-HALF, HALF);
      from.short(LONGEST_NAME);
      from.byte(); // typed by the player
    }
    from.short(LONGEST_MADE_FROM);
    from.skip(SEEN_BYTES);
  }
  if (!from.done) throw new BadWorld("broken", "there is more after the end");
  return { version, brushes, cabins };
}

export async function check(packed: Uint8Array): Promise<WorldSummary> {
  return parse(await unpack(packed));
}
