// The text frames a game may send. Anything that does not fit is refused, never thrown.
export type FromGame =
  | { do: "start"; name: string; key: string }
  | { do: "join"; name: string; key: string; code: string }
  | { do: "leave" }
  | { do: "close" }
  | { do: "ping"; t: number };

export type Refusal = "version" | "name" | "bad";

const VERSION = 1;
const MAX_NAME = 16;

export function read(text: string): FromGame | Refusal {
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
    case "close":
      return { do: m.do };
    case "ping":
      return typeof m.t === "number" && Number.isFinite(m.t) ? { do: "ping", t: m.t } : "bad";
    case "start":
    case "join": {
      if (m.v !== VERSION) return "version";
      const name = cleanName(m.name);
      if (name === null) return "name";
      if (typeof m.key !== "string" || !/^[0-9a-f]{32}$/i.test(m.key)) return "bad";
      const key = m.key.toLowerCase();
      if (m.do === "start") return { do: "start", name, key };
      return { do: "join", name, key, code: typeof m.code === "string" ? m.code : "" };
    }
    default:
      return "bad";
  }
}

/** 1 to 16 signs after trimming, no control signs and no half of a sign. */
export function cleanName(raw: unknown): string | null {
  if (typeof raw !== "string") return null;
  const name = raw.trim();
  const length = [...name].length;
  return length >= 1 && length <= MAX_NAME && !/[\p{Cc}\p{Cs}]/u.test(name) ? name : null;
}
