import { createServer, type IncomingMessage } from "node:http";
import type { AddressInfo } from "node:net";
import type { Duplex } from "node:stream";
import { WebSocketServer, type WebSocket } from "ws";
import { Connection } from "./connection.js";
import { read } from "./messages.js";
import { Rooms } from "./rooms.js";
import { defaults, type Settings } from "./settings.js";

export interface PlayServer {
  port: number;
  stop(): Promise<void>;
}

export async function startPlayServer(
  at: { port: number; host: string },
  changes: Partial<Settings> = {},
): Promise<PlayServer> {
  const settings: Settings = { ...defaults, ...changes };
  const rooms = new Rooms(settings);
  const lines = new Set<Connection>();
  const perAddress = new Map<string, number>();
  const wrongCodes = new Map<string, number[]>();

  const tcp = new Map<string, number>();

  const http = createServer({ connectionsCheckingInterval: 5_000 }, (request, response) => {
    if (request.method !== "GET" || path(request) !== "/health") {
      response.writeHead(404).end();
      return;
    }
    response.writeHead(200, { "content-type": "application/json" });
    response.end(JSON.stringify({ ok: true, rooms: rooms.count, players: rooms.players }));
  });
  http.headersTimeout = 10_000;
  http.requestTimeout = 10_000;
  http.maxConnections = settings.maxRooms * 5;

  // Every TCP connection, also one that never becomes a WebSocket. Up to twice the limit of
  // players is let in, so that the ones over it can be told "busy"; beyond that the line is just cut.
  http.on("connection", (socket) => {
    const address = socket.remoteAddress ?? "";
    const open = (tcp.get(address) ?? 0) + 1;
    if (open > settings.perAddress * 2) {
      socket.destroy();
      return;
    }
    tcp.set(address, open);
    socket.once("close", () => {
      const left = tcp.get(address)! - 1;
      if (left > 0) tcp.set(address, left);
      else tcp.delete(address);
    });
  });

  const sockets = new WebSocketServer({
    noServer: true,
    clientTracking: false,
    perMessageDeflate: false,
    // Twice the limit, so that a frame a little too big is still told why. Bigger ones ws cuts off itself.
    maxPayload: settings.maxFrame * 2,
    maxFragments: 128,
  });

  http.on("upgrade", (request: IncomingMessage, socket: Duplex, head: Buffer) => {
    socket.on("error", () => socket.destroy());
    const address = request.socket.remoteAddress ?? "";
    if (path(request) !== "/play") {
      socket.destroy();
      return;
    }
    sockets.handleUpgrade(request, socket, head, (ws) => accept(ws, address));
  });

  function accept(ws: WebSocket, address: string): void {
    const line = new Connection(ws, address, settings);
    const open = (perAddress.get(address) ?? 0) + 1;
    perAddress.set(address, open);
    lines.add(line);

    ws.on("error", () => ws.terminate());
    ws.on("close", () => {
      lines.delete(line);
      const left = perAddress.get(address)! - 1;
      if (left > 0) perAddress.set(address, left);
      else perAddress.delete(address);
      rooms.lost(line);
    });
    ws.on("pong", () => (line.lastSeen = Date.now()));
    ws.on("ping", (data) => hear(line, data.length));
    ws.on("message", (data: Buffer, isBinary) => {
      if (!hear(line, data.length)) return;
      if (data.length > settings.maxFrame) return refuse(line, "size", 1009);
      if (!isBinary) return obey(line, data.toString("utf8"));
      if (line.seat) rooms.pass(line.seat, data);
    });

    if (open > settings.perAddress) refuse(line, "busy", 1013);
  }

  function hear(line: Connection, bytes: number): boolean {
    if (line.dead) return false;
    line.lastSeen = Date.now();
    if (line.afford(bytes)) return true;
    refuse(line, "rate", 1008);
    return false;
  }

  function refuse(line: Connection, why: string, code: number): void {
    line.json({ is: "no", why });
    rooms.lost(line);
    line.end(code);
  }

  function obey(line: Connection, text: string): void {
    const message = read(text);
    if (typeof message === "string") return line.json({ is: "no", why: message });
    switch (message.do) {
      case "ping":
        return line.json({ is: "pong", t: message.t });
      case "leave":
        return rooms.leave(line);
      case "close":
        if (line.seat?.slot !== 0) return line.json({ is: "no", why: "bad" });
        return rooms.close(line.seat.room);
      case "start":
        if (line.seat) return line.json({ is: "no", why: "bad" });
        return rooms.start(line, message.name, message.key);
      case "join": {
        if (line.seat) return line.json({ is: "no", why: "bad" });
        const wrong = recent(line.address);
        if (wrong.length >= settings.wrongCodes) return line.json({ is: "no", why: "rate" });
        if (rooms.join(line, message.code, message.name, message.key)) return;
        wrongCodes.set(line.address, [...wrong, Date.now()]);
        return line.json({ is: "no", why: "code" });
      }
    }
  }

  function recent(address: string): number[] {
    const after = Date.now() - settings.wrongCodesWindow;
    return (wrongCodes.get(address) ?? []).filter((t) => t > after);
  }

  const sweep = setInterval(() => {
    const now = Date.now();
    for (const line of lines) {
      if (now - line.lastSeen > settings.silentAfter) line.socket.terminate();
      else if (now - line.lastPing >= settings.pingEvery && line.socket.readyState === line.socket.OPEN) {
        line.lastPing = now;
        line.socket.ping();
      }
    }
    for (const address of wrongCodes.keys()) if (recent(address).length === 0) wrongCodes.delete(address);
  }, settings.sweepEvery);

  try {
    await new Promise<void>((resolve, reject) => {
      http.once("error", reject);
      http.listen(at.port, at.host, () => {
        http.off("error", reject);
        resolve();
      });
    });
  } catch (error) {
    clearInterval(sweep);
    throw error;
  }

  return {
    port: (http.address() as AddressInfo).port,
    async stop() {
      clearInterval(sweep);
      rooms.clear();
      const closed = new Promise<void>((resolve) => http.close(() => resolve()));
      for (const line of lines) {
        line.json({ is: "closed", why: "server" });
        line.end(1001);
      }
      http.closeAllConnections();
      await closed;
    },
  };
}

function path(request: IncomingMessage): string {
  return (request.url ?? "").split("?", 1)[0]!;
}
