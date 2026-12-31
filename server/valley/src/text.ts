// What games send as text, and the small checks on it. Nothing here throws on bad input.

/** Without I, L and O, as in the play server. */
export const LETTERS = "ABCDEFGHJKMNPQRSTUVWXYZ";
const CODE_SHAPE = new RegExp(`^[${LETTERS}]{8}$`);
const VERSION = 2;
const SEATS = 4;
const MOST_INT = 2 ** 31 - 1;
const MAX_SIGNAL = 8_000;
const SIGNAL_KEYS = ["do", "to", "line", "s"];

/** `kfmr-twxb` is `KFMRTWXB`; null when it cannot be a code. */
export function readCode(raw: string): string | null {
  let text: string;
  try {
    text = decodeURIComponent(raw);
  } catch {
    return null;
  }
  const code = text.replace(/[\s-]/g, "").toUpperCase();
  return CODE_SHAPE.test(code) ? code : null;
}

/** Eight letters from a real random source, each drawn evenly. */
export function newCode(): string {
  let code = "";
  while (code.length < 8) {
    for (const byte of crypto.getRandomValues(new Uint8Array(16))) {
      if (byte < 253 && code.length < 8) code += LETTERS[byte % LETTERS.length];
    }
  }
  return code;
}

export function readKey(raw: unknown): string | null {
  return typeof raw === "string" && /^[0-9a-f]{32}$/i.test(raw) ? raw.toLowerCase() : null;
}

export async function sha256(text: string): Promise<string> {
  const bytes = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text));
  return Array.from(new Uint8Array(bytes), (b) => b.toString(16).padStart(2, "0")).join("");
}

/** 1 to 16 signs after trimming, no control signs and no half of a sign. */
export function cleanName(raw: unknown): string | null {
  if (typeof raw !== "string") return null;
  const name = raw.trim();
  const length = [...name].length;
  return length >= 1 && length <= 16 && !/[\p{Cc}\p{Cs}]/u.test(name) ? name : null;
}

/** A valley's title: plain text, at most 40 signs. */
export function cleanTitle(raw: string | null): string {
  const plain = (raw ?? "").normalize("NFC").replace(/\s+/gu, " ").replace(/\p{C}/gu, "").trim();
  return Array.from(plain).slice(0, 40).join("").trim();
}

export type FromGame =
  | { do: "enter"; name: string; key: string }
  | { do: "quiet"; turn: number }
  | { do: "leave" }
  | { do: "ping"; t: number }
  | { do: "signal"; to: number; line: number; s: string };

export function read(text: string): FromGame | "version" | "name" | "bad" | "drop" {
  let raw: unknown;
  try {
    raw = JSON.parse(text);
  } catch {
    return "bad";
  }
  if (typeof raw !== "object" || raw === null) return "bad";
  const m = raw as Record<string, unknown>;
  switch (m.do) {
    case "leave":
      return { do: "leave" };
    case "quiet":
      return Number.isInteger(m.turn) ? { do: "quiet", turn: m.turn as number } : "bad";
    case "ping":
      return Number.isFinite(m.t) ? { do: "ping", t: m.t as number } : "bad";
    case "signal":
      if (!Object.keys(m).every((k) => SIGNAL_KEYS.includes(k))) return "drop";
      if (!Number.isInteger(m.to) || (m.to as number) < 0 || (m.to as number) >= SEATS) return "drop";
      if (!Number.isInteger(m.line) || (m.line as number) < 0 || (m.line as number) > MOST_INT) return "drop";
      if (typeof m.s !== "string" || m.s.length === 0 || m.s.length > MAX_SIGNAL) return "drop";
      return { do: "signal", to: m.to as number, line: m.line as number, s: m.s };
    case "enter": {
      if (m.v !== VERSION) return "version";
      const name = cleanName(m.name);
      if (name === null) return "name";
      const key = readKey(m.key);
      return key === null ? "bad" : { do: "enter", name, key };
    }
    default:
      return "bad";
  }
}
