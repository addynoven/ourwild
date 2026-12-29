// The owner's small tool. It goes through wrangler with the owner's login, so the server has no
// admin door and there is no admin password.
//   node admin.mjs list [--hidden]     the worlds, or only the hidden ones
//   node admin.mjs remove <id>         delete a world for good
//   node admin.mjs unhide <id>         show a reported world again and forget its reports
//   node admin.mjs counts              the daily counters of the last 30 days
// Add --local to work on the local test data.
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const args = process.argv.slice(2);
const local = args.includes("--local");
const where = local ? "--local" : "--remote";
const extra = args.includes("--persist-to") ? ["--persist-to", args[args.indexOf("--persist-to") + 1]] : [];
const [command, id] = args.filter((a, i) => !a.startsWith("--") && args[i - 1] !== "--persist-to");

function wrangler(...rest) {
  const bin = fileURLToPath(new URL("node_modules/.bin/wrangler", import.meta.url));
  return execFileSync(bin, [...rest, where, ...extra], {
    cwd: fileURLToPath(new URL(".", import.meta.url)),
    encoding: "utf8",
    stdio: ["ignore", "pipe", "inherit"],
  });
}

const sql = (text) => JSON.parse(wrangler("d1", "execute", "DB", "--json", "--command", text))[0].results;

function needId() {
  // Checked before it goes into a statement.
  if (!/^[0-9A-Za-z]{10}$/.test(id ?? "")) {
    console.error("Give the 10 letters of the world's id.");
    process.exit(1);
  }
}

if (command === "list") {
  console.table(sql(
    "SELECT w.id, w.name, w.maker, w.day, w.hidden, " +
    "(SELECT COUNT(*) FROM reports r WHERE r.world = w.id) AS reports FROM worlds w " +
    (args.includes("--hidden") ? "WHERE w.hidden = 1 " : "") + "ORDER BY reports DESC, w.day DESC"));
} else if (command === "remove") {
  needId();
  const [row] = sql(`SELECT rev FROM worlds WHERE id = '${id}'`);
  if (!row) {
    console.log("No world has that id.");
    process.exit(1);
  }
  sql(`DELETE FROM worlds WHERE id = '${id}'; DELETE FROM reports WHERE world = '${id}'`);
  wrangler("kv", "key", "delete", `${id}:${row.rev}`, "--binding", "WORLDS");
  console.log(`Removed ${id}.`);
} else if (command === "unhide") {
  needId();
  sql(`UPDATE worlds SET hidden = 0 WHERE id = '${id}'; DELETE FROM reports WHERE world = '${id}'`);
  console.log(`${id} is shown again.`);
} else if (command === "counts") {
  console.table(sql("SELECT day, what, n FROM counts WHERE day >= date('now', '-30 days') ORDER BY day, what"));
} else {
  console.log("node admin.mjs list [--hidden] | remove <id> | unhide <id> | counts   [--local]");
  process.exit(1);
}
