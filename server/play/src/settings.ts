// The limits of docs/adventure-together.md, section 2. Tests make them small.
export interface Settings {
  maxRooms: number;
  perAddress: number;
  wrongCodes: number;
  wrongCodesWindow: number;
  maxFrame: number;
  guestBytesPerSecond: number;
  hostBytesPerSecond: number;
  rateSeconds: number;
  maxWaiting: number;
  pingEvery: number;
  silentAfter: number;
  sweepEvery: number;
  hostAway: number;
  guestAway: number;
  log: (line: string) => void;
}

export const defaults: Settings = {
  maxRooms: 500,
  perAddress: 20,
  wrongCodes: 10,
  wrongCodesWindow: 60_000,
  maxFrame: 64 * 1024,
  guestBytesPerSecond: 256 * 1024,
  hostBytesPerSecond: 2 * 1024 * 1024,
  rateSeconds: 10,
  maxWaiting: 8 * 1024 * 1024,
  pingEvery: 15_000,
  silentAfter: 40_000,
  sweepEvery: 1_000,
  hostAway: 3 * 60_000,
  guestAway: 10 * 60_000,
  log: (line) => console.log(line),
};
