#!/usr/bin/env bash
# Two real games in one valley on this computer: one shares it, the other comes in, and both must have the same.
#   tools/pair.sh Builds/next /storage/tmp-wildbrush/pair          both play, the guest leaves
#   tools/pair.sh Builds/next /storage/tmp-wildbrush/pair lead     the leader's game is killed, and more
# Wants the local valley server running: (cd server/valley && npm run dev). Silent, off the screen.
# SERVER=wss://... plays over that one instead.
# Exit 0 only when both are content.
set -eu
[ $# -eq 2 ] || { [ $# -eq 3 ] && [ "$3" = lead ]; } || { echo "usage: pair.sh <build folder> <output folder> [lead]" >&2; exit 2; }
trial="${3:-}"
game="$(readlink -f "$1")/Wildbrush.x86_64"
[ -x "$game" ] || { echo "pair: no game at $game" >&2; exit 2; }
port="${PORT:-8788}"; server="${SERVER:-ws://127.0.0.1:$port}"
mkdir -p "$2"; out="$(readlink -f "$2")"
rm -rf "$out/table" "$out/host" "$out/guest"; mkdir -p "$out/table" "$out/host" "$out/guest"
curl -s -o /dev/null "http${server#ws}/" || { echo "pair: no server at $server; the local one starts with: (cd server/valley && npm run dev)" >&2; exit 1; }
# Each keeps its settings (and the key by which the server knows it) in a folder of its own, not in the player's.
play() { # role seed processors [more arguments of the game]
  local role="$1" seed="$2" on="$3"; shift 3
  XDG_CONFIG_HOME="$out/$role/config" XDG_CACHE_HOME="$out/$role/cache" PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
    taskset -c "$on" nice -n 10 timeout 480 gamescope --backend headless -W 1280 -H 720 -w 1280 -h 720 -- \
    "$game" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/$role/game.log" \
    -adventure "$seed" -pair "$out/$role" -role "$role" -table "$out/table" -server "$server" -fps 30 "$@" \
    </dev/null >"$out/$role/gamescope.log" 2>&1 || true
}
bad=0
told() { # file of one run's report, its title
  echo "== $2"
  [ -f "$1" ] && head -n 40 "$1" || { echo "no report"; bad=1; return; }
  grep -qx 'exit code: 0' "$1" || bad=1
}
if [ -z "$trial" ]; then
  play host 77 0-3 & a=$!
  play guest 5 4-7 & b=$!
  wait $a $b
  told "$out/host/report.md" host
  told "$out/guest/report.md" guest
  exit $bad
fi

# Waits for a word at the table, as long as the game that should say it runs.
await() { # word, process
  until [ -f "$out/table/$1" ]; do
    kill -0 "$2" 2>/dev/null || { echo "pair: a game ended before it said $1" >&2; tail -n 30 "$out"/*/report.md >&2; exit 1; }
    sleep .2
  done
}
play host 77 0-3 -trial lead & a=$!
play guest 5 4-7 -trial lead & b=$!
await host-kill "$a"
kill -9 "$(cat "$out/table/host-pid")"
wait $a || true
cp "$out/host/report.md" "$out/host/report-1.md" 2>/dev/null || true
await guest-made "$b"
play host 77 0-3 -trial lead -turn 2 -back & a=$!
wait $a $b
cp "$out/host/report.md" "$out/host/report-2.md" 2>/dev/null || true
# Some seconds with nobody in, so that there is a time away to tell.
sleep 8
play host 77 0-3 -trial lead -turn 3 -back
[ -f "$out/host/report-1.md" ] && { echo "== Ana, first run (killed: its report has no end)"; head -n 30 "$out/host/report-1.md"; }
told "$out/guest/report.md" Ben
told "$out/host/report-2.md" "Ana, back"
told "$out/host/report.md" "Ana, alone"
if cmp "$out/table/shared.wild" "$out/host/adventure.wild"; then echo "Ana's own adventure.wild: the same bytes as when shared"
else echo "Ana's own adventure.wild was written after sharing" >&2; bad=1; fi
exit $bad
