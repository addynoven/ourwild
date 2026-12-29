#!/usr/bin/env bash
# Always the same twelve pictures of a Linux build, and one sheet of them. Silent, and off the screen.
#   tools/shots.sh Builds/next /tmp/shots-next
# TOWER=1 adds the toolbar and the bay's lighthouse, inside and out (toolbar-*, tower-*, not on the sheet).
set -eu
[ $# -eq 2 ] || { echo "usage: shots.sh <build folder> <picture folder>" >&2; exit 2; }
game="$(readlink -f "$1")/Wildbrush.x86_64"
[ -x "$game" ] || { echo "shots: no game at $game" >&2; exit 2; }
mkdir -p "$2"
out="$(readlink -f "$2")"
rm -f "$out"/[01][0-9]-*.png "$out"/tower-*.png "$out"/toolbar-*.png "$out/sheet.jpg"

# No sound server to talk to, and the game mutes itself as well. gamescope draws into memory, no window.
run() {
  PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
    nice -n 10 timeout 180 gamescope --backend headless -W 1600 -H 900 -w 1600 -h 900 -- \
    "$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$out/$1.log" -shots "$out" $2 \
    </dev/null >"$out/$1-gamescope.log" 2>&1 || echo "shots: the $1 run did not end cleanly, see $out/$1.log" >&2
}
run coast ""
run bay -bay
if [ -n "${TOWER:-}" ]; then run tower "-bay -tower"; fi

count=$(find "$out" -maxdepth 1 -name '[01][0-9]-*.png' | wc -l)
ffmpeg -nostdin -loglevel error -y -pattern_type glob -i "$out/[01][0-9]-*.png" \
  -vf "scale=640:360,tile=3x4:padding=4:color=black" -frames:v 1 -q:v 3 "$out/sheet.jpg"
echo "shots: $count of 12 pictures, sheet in $out/sheet.jpg"
[ "$count" -eq 12 ]
