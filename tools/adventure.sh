#!/usr/bin/env bash
# The adventure of a Linux build plays itself (auto), takes its fixed pictures (look) or crosses its map (walk)
# or goes home from the fire again and again (ways),
# or fells a dead tree, every frame a picture (chop).
# Silent, and off the screen. Prints the head of report.md; exit 0 only when no error came.
#   tools/adventure.sh Builds/next /storage/tmp-wildbrush/auto [auto|look|walk|ways|chop|grass]
# grass films the living grass (film-*.jpg, 20 a second).
# FPS=30 keeps the computer cool when speed is not what is looked at. SEED=77 picks the map, WITHOUT=parts,left,out leaves parts out. Every run stops by itself after 10 minutes.
# DREAMY=1 plays in the Dreamy look.
# The folder must not be in /tmp: that is memory and small.
set -eu
[ $# -ge 2 ] && [ $# -le 3 ] || { echo "usage: adventure.sh <build folder> <output folder> [auto|look|walk|ways|chop|grass]" >&2; exit 2; }
game="$(readlink -f "$1")/Ourwild.x86_64"
[ -x "$game" ] || { echo "adventure: no game at $game" >&2; exit 2; }
mode="${3:-auto}"
case "$mode" in auto|look|walk|ways|chop|grass) ;; *) echo "adventure: auto, look, walk, ways, chop or grass, not $mode" >&2; exit 2 ;; esac
mkdir -p "$2"
out="$(readlink -f "$2")"
rm -f "$out"/[0-9][0-9][0-9]-*.jpg "$out"/film-*.jpg "$out/report.md" "$out/adventure.wild"

# No sound server to talk to, and the game mutes itself as well. gamescope draws into memory, no window.
# The 660 s are the game's own 10 minutes and the time to make the map.
PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
  taskset -c 0-3 nice -n 10 timeout 660 gamescope --backend headless -W 1920 -H 1080 -w 1920 -h 1080 -- \
  "$game" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/$mode.log" \
  -adventure "${SEED:-77}" "-$mode" "$out" ${WITHOUT:+-without "$WITHOUT"} ${FPS:+-fps "$FPS"} ${DREAMY:+-dreamy} -cost \
  </dev/null >"$out/$mode-gamescope.log" 2>&1 || echo "adventure: the run did not end cleanly, see $out/$mode.log" >&2

if [ ! -f "$out/report.md" ]; then
  echo "adventure: no report; the end of $out/$mode.log:" >&2
  tail -n 30 "$out/$mode.log" >&2 || true
  exit 1
fi
# The head, and the steps and errors after it.
head -n 60 "$out/report.md"
echo "adventure: $(find "$out" -maxdepth 1 -name '*.jpg' | wc -l) pictures and report.md in $out"
# The game's own exit code does not come through gamescope: the report says it.
grep -qx 'exit code: 0' "$out/report.md"
