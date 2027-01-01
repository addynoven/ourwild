#!/usr/bin/env bash
# The scenes for the ad from a Linux build, a clip each, by themselves. Silent, and off the screen.
#   tools/adfilm.sh <build folder> <output folder> [seed] [scene]
# Out: NN-scene.mp4 (1920x1080, 30 frames, H.264, AAC when there is sound) and adfilm.json, which says per scene
# what was kept and why one failed. Another seed gives another take. The run stops after 40 minutes.
# With a scene, only that one is filmed; the clips of the others stay. Exit 0 only when every scene asked was kept.
set -eu
[ $# -ge 2 ] && [ $# -le 4 ] || { echo "usage: adfilm.sh <build folder> <output folder> [seed] [scene]" >&2; exit 2; }
game="$(readlink -f "$1")/Ourwild.x86_64"
[ -x "$game" ] || { echo "adfilm: no game at $game" >&2; exit 2; }
seed="${3:-1}"
case "$seed" in ''|*[!0-9]*) echo "adfilm: the seed is a number, not $seed" >&2; exit 2 ;; esac
out="$(readlink -m "$2")"
case "$out/" in /tmp/*) echo "adfilm: not in /tmp, that is memory and small" >&2; exit 2 ;; esac
mkdir -p "$out"
only=()
if [ -n "${4:-}" ]; then
  only=(-only "$4")
  rm -f "$out"/[0-9][0-9]-"$4".mp4*
else
  rm -f "$out"/[0-9][0-9]-*.mp4* "$out"/[0-9][0-9]-*.f32
fi
rm -rf "$out/valley"
rm -f "$out/adfilm.json" "$out/adventure.wild" "$out/scripted.world"

# No sound server to talk to. gamescope draws into memory, no window.
PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
  taskset -c 0-3 nice -n 10 timeout 2400 gamescope --backend headless -W 1920 -H 1080 -w 1920 -h 1080 -- \
  "$game" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/adfilm.log" \
  -adfilm "$out" -seed "$seed" "${only[@]}" \
  </dev/null >"$out/adfilm-gamescope.log" 2>&1 || echo "adfilm: the run did not end cleanly, see $out/adfilm.log" >&2

if [ ! -f "$out/adfilm.json" ]; then
  echo "adfilm: no adfilm.json; the end of $out/adfilm.log:" >&2
  tail -n 30 "$out/adfilm.log" >&2 || true
  exit 1
fi
cat "$out/adfilm.json"
echo
echo "adfilm: seed $seed in $out"
grep -q '"done": true' "$out/adfilm.json" && grep -q '"kept": true' "$out/adfilm.json" && ! grep -q '"kept": false' "$out/adfilm.json"
