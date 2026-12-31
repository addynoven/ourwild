#!/usr/bin/env bash
# Players made of code against the real play server (Assets/Wildbrush/Tests/EditMode/TogetherReal*.cs).
# Starts server/play on a free port of 127.0.0.1, runs the tests, stops it again in every case.
#   tools/together/run.sh [TestMethodOrClass,...]      without one: all of TogetherRealTests (about 9 minutes)
#   WILDBRUSH_SEED=107 tools/together/run.sh ManyEvenings        that round again
#   NODE_MODULES=<folder>      where ws and tsc are, when server/play has no node_modules (else npm ci fetches them)
set -eu
root="$(cd "$(dirname "$(readlink -f "$0")")/../.." && pwd)"
base="${WILDBRUSH_SCRATCH:-/storage/tmp-wildbrush}"
mkdir -p "$base"
work="$(mktemp -d "$base/together-run.XXXXXX")"
server=""
stop() {
    if [ -n "$server" ]; then
        kill "$server" 2>/dev/null || true
        wait "$server" 2>/dev/null || true
    fi
    rm -rf "$work"
}
trap stop EXIT
trap 'exit 130' INT TERM HUP

# A copy, so that nothing is written into server/play.
cp -r "$root/server/play/src" "$root/server/play/package.json" "$root/server/play/package-lock.json" "$root/server/play/tsconfig.json" "$work/"
modules="${NODE_MODULES:-$root/server/play/node_modules}"
if [ -d "$modules" ]; then
    ln -s "$modules" "$work/node_modules"
else
    (cd "$work" && npm ci --no-audit --no-fund)
fi
(cd "$work" && node node_modules/typescript/bin/tsc)

(cd "$work" && PORT=0 HOST=127.0.0.1 exec node dist/main.js) >"$work/server.log" 2>&1 &
server=$!
port=""
for _ in $(seq 100); do
    port="$(sed -n 's/.* listening on 127\.0\.0\.1:\([0-9]*\)$/\1/p' "$work/server.log")"
    [ -n "$port" ] && break
    kill -0 "$server" 2>/dev/null || break
    sleep 0.1
done
if [ -z "$port" ]; then
    echo "together: the server did not start" >&2
    cat "$work/server.log" >&2
    exit 1
fi

log="${WILDBRUSH_LOG:-$work/figures.log}"
code=0
WILDBRUSH_SERVER="ws://127.0.0.1:$port/play" WILDBRUSH_LOG="$log" "$root/tools/check.sh" --only "${1:-TogetherRealTests}" || code=$?
[ -f "$log" ] && cat "$log"
exit "$code"
