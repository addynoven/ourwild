#!/usr/bin/env bash
# Still scenes from a Linux build, cut into layers by distance, by themselves. Silent, and off the screen.
#   tools/layers.sh <build folder> <output folder> [seed|-] [place ...] [-- switches]
# Switches, for tuning without a build (give one place): -hour n, -weather mist|rain|wind|after|clear, -moment s,
# -turn degrees and -fov degrees (the upright view), -cuts a,b,c. Rain and wind need a place with friends or a day.
# Places: forest lake cabin hut bay walk autumn fire lighthouse (all when none is given); one run of the game
# each, 20 minutes at most.
# Out: <place>/<wide|upright>/layer-N.png (1 is the sky, the highest the nearest), full.png, stacked.png, the
# pictures and distances (EXR, float metres) behind them, and layers.json. A seed of - keeps each place's own.
# Exit 0 only when every place asked was made.
set -eu
[ $# -ge 2 ] || { echo "usage: layers.sh <build folder> <output folder> [seed|-] [place ...]" >&2; exit 2; }
game="$(readlink -f "$1")/Ourwild.x86_64"
[ -x "$game" ] || { echo "layers: no game at $game" >&2; exit 2; }
out="$(readlink -m "$2")"
case "$out/" in /tmp/*) echo "layers: not in /tmp, that is memory and small" >&2; exit 2 ;; esac
shift 2
seed=()
if [ $# -ge 1 ]; then
  case "$1" in
    -) ;;
    ''|*[!0-9]*) echo "layers: the seed is a number or -, not $1" >&2; exit 2 ;;
    *) seed=(-seed "$1") ;;
  esac
  shift
fi
places=()
while [ $# -gt 0 ] && [ "$1" != -- ]; do places+=("$1"); shift; done
[ $# -eq 0 ] || shift
switches=("$@")
all=false
[ ${#places[@]} -gt 0 ] || all=true
[ ${#places[@]} -gt 0 ] || places=(forest lake cabin hut bay walk autumn fire lighthouse)
mkdir -p "$out"
! $all || rm -f "$out/layers.json"

failed=0
for place in "${places[@]}"; do
  rm -rf "${out:?}/$place" "${out:?}/work/$place"
  # No sound server to talk to. gamescope draws into memory, no window.
  PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
    taskset -c 0-3 nice -n 10 timeout 1200 gamescope --backend headless -W 1920 -H 1080 -w 1920 -h 1080 -- \
    "$game" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/$place.log" \
    -layers "$out" -only "$place" "${seed[@]}" "${switches[@]}" \
    </dev/null >"$out/$place-gamescope.log" 2>&1 || echo "layers: $place did not end cleanly, see $out/$place.log" >&2
  if python3 -I -c 'import json,sys
found=[p for p in json.load(open(sys.argv[1]))["places"] if p["place"]==sys.argv[2]]
if not found: sys.exit("not in layers.json")
p=found[0]
print(p["place"], "ok" if p["ok"] else "FAILED: "+p["why"])
for v in p["views"]:
    print("  %s cuts %s, stack differs max %d mean %.2f, moved %.2f, seam %.2f, holes %d (%.2f%% of the ground), burnt out %.1f%%" % (v["name"], [round(c,1) for c in v["cuts"]], v["diffMax"], v["diffMean"], v["moved"], v["seam"], v["holes"], v["holeShare"]*100, v["burnt"]*100))
sys.exit(0 if p["ok"] else 1)' "$out/layers.json" "$place"; then :; else failed=1; fi
done
echo "layers: in $out"
exit $failed
