#!/usr/bin/env bash
# Two real games in one room on this computer: one opens it, the other comes in, and both must have the same.
#   tools/pair.sh Builds/next /storage/tmp-wildbrush/pair
# Starts the play server on 127.0.0.1 and ends it again. Silent, off the screen. Exit 0 only when both are content.
set -eu
[ $# -eq 2 ] || { echo "usage: pair.sh <build folder> <output folder>" >&2; exit 2; }
game="$(readlink -f "$1")/Wildbrush.x86_64"
[ -x "$game" ] || { echo "pair: no game at $game" >&2; exit 2; }
here="$(cd "$(dirname "$0")/.." && pwd)"
port="${PORT:-18787}"
mkdir -p "$2"; out="$(readlink -f "$2")"
rm -rf "$out/table" "$out/host" "$out/guest"; mkdir -p "$out/table" "$out/host" "$out/guest"
cd "$here/server/play"
[ -d node_modules ] || npm ci --silent
HOST=127.0.0.1 PORT="$port" npm start --silent >"$out/server.log" 2>&1 & server=$!
trap 'pkill -P $server 2>/dev/null; kill $server 2>/dev/null; wait 2>/dev/null' EXIT
for _ in $(seq 60); do curl -fs "http://127.0.0.1:$port/health" >/dev/null 2>&1 && break; sleep .5; done
curl -fs "http://127.0.0.1:$port/health" || { echo "pair: the server does not answer" >&2; cat "$out/server.log" >&2; exit 1; }
echo
# Each keeps its settings (and the key by which the server knows it) in a folder of its own, not in the player's.
play() { # role seed processors
  XDG_CONFIG_HOME="$out/$1/config" XDG_CACHE_HOME="$out/$1/cache" PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
    taskset -c "$3" nice -n 10 timeout 480 gamescope --backend headless -W 1280 -H 720 -w 1280 -h 720 -- \
    "$game" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/$1/game.log" \
    -adventure "$2" -pair "$out/$1" -role "$1" -table "$out/table" -server "ws://127.0.0.1:$port/play" -fps 30 \
    </dev/null >"$out/$1/gamescope.log" 2>&1 || true
}
play host 77 0-3 & a=$!
play guest 5 4-7 & b=$!
wait $a $b
bad=0
for one in host guest; do
  echo "== $one"
  [ -f "$out/$one/report.md" ] && head -n 40 "$out/$one/report.md" || { echo "no report"; tail -n 15 "$out/$one/game.log"; }
  grep -qx 'exit code: 0' "$out/$one/report.md" 2>/dev/null || bad=1
done
exit $bad
