import { startPlayServer } from "./server.js";

const host = process.env.HOST || "127.0.0.1";
const server = await startPlayServer({ port: Number(process.env.PORT || 8787), host });
console.log(`${new Date().toISOString()} listening on ${host}:${server.port}`);

for (const signal of ["SIGTERM", "SIGINT"] as const) {
  process.once(signal, () => {
    console.log(`${new Date().toISOString()} stopping`);
    void server.stop().then(() => process.exit(0));
  });
}
