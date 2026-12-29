export const LONGEST_NAME = 40;

/** A name as plain text: no control or invisible characters, single spaces, at most 40 letters. */
export function cleanName(raw: string | null): string {
  const plain = (raw ?? "")
    .normalize("NFC")
    .replace(/\s+/gu, " ")
    .replace(/\p{C}/gu, "")
    .trim();
  return Array.from(plain).slice(0, LONGEST_NAME).join("").trim();
}

const LETTERS = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
export const ID_SHAPE = /^[0-9A-Za-z]{10}$/;

/** Random and not guessable: each letter drawn evenly from 62. */
export function newId(length = 10): string {
  let id = "";
  while (id.length < length) {
    for (const byte of crypto.getRandomValues(new Uint8Array(length * 2))) {
      if (byte < 248 && id.length < length) id += LETTERS[byte % 62];
    }
  }
  return id;
}

export function hex(bytes: ArrayBuffer): string {
  return Array.from(new Uint8Array(bytes), (b) => b.toString(16).padStart(2, "0")).join("");
}

export async function sha256(text: string): Promise<string> {
  return hex(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
}

/** A keyed hash: without the secret, an address cannot be found again by trying them all. */
export async function hmac(secret: string, text: string): Promise<string> {
  const key = await crypto.subtle.importKey(
    "raw", new TextEncoder().encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  return hex(await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(text)));
}
