#!/usr/bin/env bash
# The valley's games against the real server: started on 127.0.0.1, and stopped again whatever happens.
#   tools/valley-test.sh
set -eu
here="$(cd "$(dirname "$0")/.." && pwd)"
port="${PORT:-18788}"
cd "$here/server/valley"
[ -d node_modules ] || npm ci --silent
state="$(mktemp -d "$here/server/valley/.wrangler-test-XXXXXX")"
log="$state/server.log"
# A session of its own, so that wrangler and what it starts end together.
WRANGLER_SEND_METRICS=false setsid node_modules/.bin/wrangler dev --local --ip 127.0.0.1 --port "$port" \
  --inspector-port "$((port + 1000))" --persist-to "$state" </dev/null >"$log" 2>&1 & server=$!
trap 'kill -- -$server 2>/dev/null || true; wait 2>/dev/null || true; sleep 1; rm -rf "$state"' EXIT
for _ in $(seq 60); do curl -s -o /dev/null "http://127.0.0.1:$port/" && break; sleep .5; done
curl -s -o /dev/null "http://127.0.0.1:$port/" || { echo "valley-test: the server does not answer" >&2; tail -20 "$log" >&2; exit 1; }
cd "$here"
WILDBRUSH_VALLEY="127.0.0.1:$port" tools/check.sh --only ValleyRealTests
