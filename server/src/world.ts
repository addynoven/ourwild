// The reader of Assets/Wildbrush/Features/World/WorldStore.cs, ported: it walks a whole world file
// and refuses anything the game would not have written. It reads the file as it unpacks and keeps
// hardly any of it, so that a big world stays well inside a small Worker's memory. When the game's format gets a new version,
// this file must learn it before the new game is published.

export const MAGIC = 0x57494c44; // "WILD"
export const NEWEST = 10;
/** Version 8 belongs to another line of the game: this one refuses it as newer. */
const OTHER_LINE = 8;
/** Version 9 keeps maps tile by tile and may be of a big world. */
const TILED = 9;
/** Version 10 is a huge world: of its land only the chunks that were changed, the rest a plan's. */
const CHUNKED = 10;
const SMALL = 384;
const BIG = 1536;
const HUGE = 4096;
const CHUNK = 128;
/** A chunk's land (two bytes a cell) and its four maps. */
const CHUNK_BYTES = CHUNK * CHUNK * 6;
/** The plans a huge world may be laid by (WorldPlans in Chunks.cs). */
const NEWEST_MAKER = 2;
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
const MOST_PAINTED = 16;
const LONGEST_RECIPE = 8192 * 4;
const MOST_CABINS = 4096;
/** Version 7: the season, names on the map, the generator's code, where one has been. */
const SEASONS = 4;
const MOST_NAMES = 64;
const LONGEST_NAME = 32;
const LONGEST_MADE_FROM = 80;
const PLACE_KINDS = 16;
/** Version 9: the places of a made map (Spots.cs) and the blocks of a kind of game (WorldData.Blocks). */
const MOST_SPOTS = 512;
const SPOT_TYPES = 15;
const MOST_BLOCKS = 64;
const LONGEST_BLOCK_NAME = 32;
const LARGEST_BLOCK = 1 << 20;
/** A square of the walker's memory is 8 m each way. */
const SEEN_CELL = 8;
/** A little more than the largest worlds the format allows: 16 full brushes and 4096 cabins. A huge world shares
 * the big one's limit: it is read as it unpacks, and the limit holds the work a Worker does for one request. */
export const MOST_UNPACKED = 4 * 1024 * 1024;
export const MOST_UNPACKED_BIG = 60 * 1024 * 1024;

export type WorldProblem = "broken" | "newer" | "too-big";

export class BadWorld extends Error {
  constructor(public readonly problem: WorldProblem, what: string) {
    super(what);
  }
}

/** Walks a gzip file as it unpacks, stopping as soon as it grows past the limit. */
class Cursor {
  /** How much may unpack; raised once the header says the world is a big one. */
  most = MOST_UNPACKED;
  private readonly reader: ReadableStreamDefaultReader<Uint8Array>;
  private chunk: Uint8Array = new Uint8Array(0);
  private at = 0;
  private unpacked = 0;

  constructor(packed: Uint8Array) {
    this.reader = new Response(packed).body!.pipeThrough(new DecompressionStream("gzip")).getReader();
  }

  /** The next chunk; false at the end. */
  private async more(): Promise<boolean> {
    let step: ReadableStreamReadResult<Uint8Array>;
    try {
      step = await this.reader.read();
    } catch {
      throw new BadWorld("broken", "not a whole gzip file");
    }
    if (step.done) return false;
    this.unpacked += step.value.byteLength;
    if (this.unpacked > this.most) {
      await this.reader.cancel().catch(() => {});
      throw new BadWorld("too-big", "unpacks to too much");
    }
    this.chunk = step.value;
    this.at = 0;
    return true;
  }

  /** The next so many bytes, kept: only for what is short. */
  private async take(count: number): Promise<Uint8Array> {
    if (this.chunk.byteLength - this.at >= count) return this.chunk.subarray(this.at, (this.at += count));
    const all = new Uint8Array(count);
    for (let have = 0; have < count; ) {
      if (this.at === this.chunk.byteLength && !(await this.more())) throw new BadWorld("broken", "cut short");
      const part = this.chunk.subarray(this.at, this.at + count - have);
      all.set(part, have);
      have += part.byteLength;
      this.at += part.byteLength;
    }
    return all;
  }

  private async view(count: number): Promise<DataView> {
    const bytes = await this.take(count);
    return new DataView(bytes.buffer, bytes.byteOffset, count);
  }

  async int(): Promise<number> {
    return (await this.view(4)).getInt32(0, true);
  }

  async short16(): Promise<number> {
    return (await this.view(2)).getUint16(0, true);
  }

  async float(least: number, most: number): Promise<number> {
    const value = (await this.view(4)).getFloat32(0, true);
    // Also refuses NaN and the infinities.
    if (!(value >= least && value <= most)) throw new BadWorld("broken", "a number is out of bounds");
    return value;
  }

  async byte(): Promise<number> {
    return (await this.take(1))[0];
  }

  async skip(count: number): Promise<void> {
    while (count > 0) {
      if (this.at === this.chunk.byteLength && !(await this.more())) throw new BadWorld("broken", "cut short");
      const step = Math.min(count, this.chunk.byteLength - this.at);
      this.at += step;
      count -= step;
    }
  }

  async count(most: number): Promise<number> {
    const value = await this.int();
    if (value < 0 || value > most) throw new BadWorld("broken", "a count is out of bounds");
    return value;
  }

  async text(longest: number = LONGEST_RECIPE): Promise<string> {
    const bytes = await this.take(await this.count(longest));
    // A byte order mark counts as a character, as it does in the game.
    return new TextDecoder("utf-8", { ignoreBOM: true }).decode(bytes);
  }

  /** At most so many characters, counted as the game counts them. */
  async short(most: number): Promise<void> {
    if ((await this.text(most * 3)).length > most) throw new BadWorld("broken", "a text is too long");
  }

  async done(): Promise<boolean> {
    while (this.at === this.chunk.byteLength) if (!(await this.more())) return true;
    return false;
  }

  /** Unpack the rest, to tell a bomb from a file that is merely wrong. */
  async drain(): Promise<void> {
    while (await this.more());
  }

  async close(): Promise<void> {
    await this.reader.cancel().catch(() => {});
  }
}

export interface WorldSummary {
  version: number;
  brushes: number;
  cabins: number;
  big: boolean;
}

/** Reads a world to its end, or throws <see BadWorld>. */
async function parse(from: Cursor): Promise<WorldSummary> {
  if ((await from.int()) !== MAGIC) throw new BadWorld("broken", "not a world");
  const version = await from.int();
  if (version > NEWEST || version === OTHER_LINE) throw new BadWorld("newer", "made with a newer version");
  if (version < 1) throw new BadWorld("broken", "not a world");
  const size = await from.int();
  const fits = version === CHUNKED ? size === HUGE : size === SMALL || (version === TILED && size === BIG);
  if (!fits) throw new BadWorld("broken", "not a world");
  if (size >= BIG) from.most = MOST_UNPACKED_BIG;
  const HALF = size / 2;
  const CELLS = size * size;
  const TILES = (size / 32) ** 2;
  await from.int(); // seed
  // The changed chunks of a huge world, each once, in order.
  if (version === CHUNKED) {
    const maker = await from.int();
    if (maker < 0 || maker > NEWEST_MAKER) throw new BadWorld("newer", "made by a newer plan");
    const all = (size / CHUNK) ** 2;
    const changed = await from.count(all);
    for (let i = 0, last = -1; i < changed; i++) {
      const at = await from.short16();
      if (at <= last || at >= all) throw new BadWorld("broken", "a bad chunk");
      last = at;
      await from.skip(CHUNK_BYTES);
    }
  }
  // A tiled map: its tiles that are not empty, each once, in order.
  else if (version === TILED)
    for (let plane = 0; plane < 5; plane++) {
      const tiles = await from.count(TILES);
      for (let i = 0, last = -1; i < tiles; i++) {
        const at = await from.short16();
        if (at <= last || at >= TILES) throw new BadWorld("broken", "a bad tile");
        last = at;
        await from.skip(TILE_CELLS * (plane === 0 ? 2 : 1));
      }
    }
  else await from.skip(maps(version) * CELLS);
  let brushes = 0;
  if (version >= 4) {
    brushes = await from.count(MOST_PAINTED);
    const seen = new Set<string>();
    for (let n = 0; n < brushes; n++) {
      const id = await from.text();
      await from.text(); // the recipe: the game reads it itself and leaves out one it cannot
      if (seen.has(id)) throw new BadWorld("broken", "a brush is there twice");
      seen.add(id);
      const tiles = await from.count(TILES);
      for (let i = 0; i < tiles; i++) {
        if ((version >= TILED ? await from.short16() : await from.byte()) >= TILES) throw new BadWorld("broken", "a bad tile");
        await from.skip(TILE_CELLS);
      }
    }
  } else await from.skip(3 * CELLS);
  const cabins = await from.count(MOST_CABINS);
  for (let i = 0; i < cabins; i++) {
    await from.float(-HALF, HALF);
    await from.float(-HALF, HALF);
    await from.float(-360, 360);
  }
  if (version >= 2 && await from.byte() !== 0) {
    await from.float(-HALF, HALF); // x
    await from.float(-100, 1000); // y
    await from.float(-HALF, HALF); // z
    await from.float(-1e7, 1e7); // yaw: it keeps counting as one turns
    await from.float(-90, 90); // pitch
    await from.byte();
  }
  if (version >= 3) {
    await from.float(0, 24);
    await from.byte();
  }
  if (version >= 5) {
    const things = await from.count(mostThings(version));
    for (let i = 0; i < things; i++) {
      if (await from.byte() >= thingKinds(version)) throw new BadWorld("broken", "an unknown thing");
      await from.float(-HALF, HALF);
      await from.float(-HALF, HALF);
      await from.float(-99999, 99999);
      await from.float(0, LONGEST_PIER + 1);
      if (version >= 6) {
        await from.float(Math.fround(SMALLEST_SIZE), LARGEST_SIZE);
        await from.int(); // seed
      }
    }
    await from.int(); // the boat one sits in: the game ignores a number that names none
  }
  if (version >= 7) {
    if (await from.byte() >= SEASONS) throw new BadWorld("broken", "an unknown season");
    const names = await from.count(MOST_NAMES);
    for (let i = 0; i < names; i++) {
      if (await from.byte() >= PLACE_KINDS) throw new BadWorld("broken", "an unknown place");
      await from.float(-HALF, HALF);
      await from.float(-HALF, HALF);
      await from.short(LONGEST_NAME);
      await from.byte(); // typed by the player
    }
    await from.short(LONGEST_MADE_FROM);
    await from.skip((size / SEEN_CELL) ** 2 / 8);
  }
  // A made map's places, then what a kind of game keeps for itself, each under its name.
  if (version >= TILED) {
    const places = await from.count(MOST_SPOTS);
    for (let i = 0; i < places; i++) {
      if (await from.byte() >= SPOT_TYPES) throw new BadWorld("broken", "an unknown place");
      await from.float(-HALF, HALF);
      await from.float(-HALF, HALF);
      await from.float(-99999, 99999);
      await from.float(0, size);
      await from.int();
    }
    const blocks = await from.count(MOST_BLOCKS);
    for (let i = 0; i < blocks; i++) {
      await from.short(LONGEST_BLOCK_NAME);
      await from.skip(await from.count(LARGEST_BLOCK));
    }
  }
  if (!(await from.done())) throw new BadWorld("broken", "there is more after the end");
  return { version, brushes, cabins, big: size >= BIG };
}

export async function check(packed: Uint8Array): Promise<WorldSummary> {
  const from = new Cursor(packed);
  try {
    return await parse(from);
  } catch (e) {
    if (e instanceof BadWorld && e.problem === "broken") await from.drain();
    throw e;
  } finally {
    await from.close();
  }
}
