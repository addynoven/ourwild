#!/usr/bin/env bash
# Always the same twelve pictures of a Linux build, and one sheet of them. Silent, and off the screen.
#   tools/shots.sh Builds/next /tmp/shots-next
# PROOF=1 takes instead the ten pictures of the adventure's proof spot, with their frame times in proof.log;
# STANDINS=1 puts plain shapes where models are missing.
# ADVENTURE=77 takes instead the places of that adventure map, with frame times in adventure.log (WITHOUT=parts,left,out).
# STAGE=all or names takes instead every new model in the game's light.
# TOWER=1 adds the toolbar and the bay lighthouse, inside and out, and a few close views (toolbar-*, tower-*,
# extra-*, life-*, not on the sheet). The game is held to four threads and 30 frames a second.
set -eu
[ $# -eq 2 ] || { echo "usage: shots.sh <build folder> <picture folder>" >&2; exit 2; }
game="$(readlink -f "$1")/Wildbrush.x86_64"
[ -x "$game" ] || { echo "shots: no game at $game" >&2; exit 2; }
mkdir -p "$2"
out="$(readlink -f "$2")"
rm -f "$out"/[01][0-9]-*.png "$out"/tower-*.png "$out"/toolbar-*.png "$out"/extra-*.png "$out"/life-*.png "$out/sheet.jpg"

# No sound server to talk to, and the game mutes itself as well. gamescope draws into memory, no window.
run() {
  PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
    taskset -c 0-3 nice -n 10 timeout "${LONGEST:-240}" gamescope --backend headless -W 1600 -H 900 -w 1600 -h 900 -- \
    "$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$out/$1.log" -shots "$out" $2 \
    </dev/null >"$out/$1-gamescope.log" 2>&1 || echo "shots: the $1 run did not end cleanly, see $out/$1.log" >&2
}
if [ -n "${ADVENTURE:-}" ]; then
  run adventure "-adventure $ADVENTURE ${WITHOUT:+-without $WITHOUT}"
  grep -a "^adventure \|model missing\|Exception\|left out" "$out/adventure.log" | sort | uniq -c | sort -rn | head -60 || true
  exit
fi
if [ -n "${STAGE:-}" ]; then
  run stage "-proof -stage $STAGE"
  grep -a "^stage \|model missing\|Exception" "$out/stage.log" | head -200 || true
  exit
fi
if [ -n "${PROOF:-}" ]; then
  extra="-proof"
  [ -n "${STANDINS:-}" ] && extra="$extra -standins"
  rm -f "$out"/[01][0-9]-*.png
  run proof "$extra"
  count=$(find "$out" -maxdepth 1 -name '[01][0-9]-*.png' | wc -l)
  ffmpeg -nostdin -loglevel error -y -pattern_type glob -i "$out/[01][0-9]-*.png" \
    -vf "scale=640:360,tile=2x5:padding=4:color=black" -frames:v 1 -q:v 3 "$out/sheet.jpg"
  grep -a "^proof \|model missing" "$out/proof.log" || true
  echo "shots: $count of 10 pictures, sheet in $out/sheet.jpg"
  [ "$count" -eq 10 ]
  exit
fi
run coast ""
run bay -bay
if [ -n "${TOWER:-}" ]; then run tower "-bay -tower"; run extra -extra; run life "-bay -life"; fi

count=$(find "$out" -maxdepth 1 -name '[01][0-9]-*.png' | wc -l)
ffmpeg -nostdin -loglevel error -y -pattern_type glob -i "$out/[01][0-9]-*.png" \
  -vf "scale=640:360,tile=3x4:padding=4:color=black" -frames:v 1 -q:v 3 "$out/sheet.jpg"
echo "shots: $count of 12 pictures, sheet in $out/sheet.jpg"
[ "$count" -eq 12 ]
