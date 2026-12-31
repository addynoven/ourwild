#!/usr/bin/env bash
# One day of a Linux build, by itself: 12 pictures, a film of 30 to 45 s and day.json. Silent, and off the screen.
#   tools/daily.sh Builds/next /storage/tmp-wildbrush/daily [seed]
# Without a seed it is today's date, so a day is made the same way again. The run stops after 15 minutes.
# Out: pic-NN.jpg, sheet.jpg (all of them), video.mp4 (H.264, yuv420p, AAC when there is sound), day.json.
# Exit 0 only when video, sheet and day.json are there.
set -eu
[ $# -ge 2 ] && [ $# -le 3 ] || { echo "usage: daily.sh <build folder> <output folder> [seed]" >&2; exit 2; }
game="$(readlink -f "$1")/Wildbrush.x86_64"
[ -x "$game" ] || { echo "daily: no game at $game" >&2; exit 2; }
seed="${3:-$(date +%Y%m%d)}"
case "$seed" in ''|*[!0-9]*) echo "daily: the seed is a number, not $seed" >&2; exit 2 ;; esac
out="$(readlink -m "$2")"
case "$out/" in /tmp/*) echo "daily: not in /tmp, that is memory and small" >&2; exit 2 ;; esac
mkdir -p "$out"
rm -rf "$out/clips"
rm -f "$out"/pic-[0-9][0-9].jpg "$out/sheet.jpg" "$out/video.mp4" "$out/day.json" "$out/report.md" "$out/adventure.wild"

# No sound server to talk to. gamescope draws into memory, no window.
PULSE_SERVER=/dev/null PIPEWIRE_REMOTE=/dev/null SDL_AUDIODRIVER=dummy \
  taskset -c 0-3 nice -n 10 timeout 900 gamescope --backend headless -W 1920 -H 1080 -w 1920 -h 1080 -- \
  "$game" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/daily.log" \
  -daily "$out" -seed "$seed" \
  </dev/null >"$out/daily-gamescope.log" 2>&1 || echo "daily: the run did not end cleanly, see $out/daily.log" >&2

if [ ! -f "$out/day.json" ]; then
  echo "daily: no day.json; the end of $out/daily.log:" >&2
  tail -n 30 "$out/daily.log" >&2 || true
  exit 1
fi

failed=0
if [ -s "$out/clips/list.txt" ]; then
  if grep -q '"sound": true' "$out/day.json"; then audio=(-c:a aac -b:a 160k); else audio=(-an); fi
  # At most 12 Mbit/s for under 60 s: well under the 100 MB that X takes.
  taskset -c 0-3 nice -n 10 ffmpeg -hide_banner -loglevel error -y -f concat -safe 0 -i "$out/clips/list.txt" \
    -c:v libx264 -preset medium -crf 20 -maxrate 12M -bufsize 24M -pix_fmt yuv420p -r 30 "${audio[@]}" \
    -t 59 -movflags +faststart "$out/video.mp4" </dev/null || failed=1
else
  echo "daily: no part of the film was kept" >&2
  failed=1
fi
if [ -f "$out/pic-01.jpg" ]; then
  nice -n 10 ffmpeg -hide_banner -loglevel error -y -pattern_type glob -i "$out/pic-*.jpg" \
    -vf "scale=480:270,tile=4x3:padding=4" -frames:v 1 -q:v 3 "$out/sheet.jpg" </dev/null || failed=1
else
  echo "daily: no pictures" >&2
  failed=1
fi
cat "$out/day.json"
echo
echo "daily: seed $seed in $out"
exit "$failed"
