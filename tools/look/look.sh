#!/usr/bin/env bash
# Draw one look page into a picture with a private, silent, headless Chrome.
#   tools/look/look.sh tools/look/shore.html?hour=21.5 /tmp/shore.jpg [width height]
set -eu
if [ $# -lt 2 ]; then echo "usage: look.sh <page.html[?hour=17&eye=x,y,z&at=x,y,z&time=3]> <out.jpg> [w h]" >&2; exit 2; fi
page="${1%%\?*}"; query=""; [ "$page" != "$1" ] && query="?${1#*\?}"
[ -f "$page" ] || page="$(dirname "$(readlink -f "$0")")/$page"
[ -f "$page" ] || { echo "look: no such page: ${1%%\?*}" >&2; exit 2; }

out="$2"; width="${3:-1280}"; height="${4:-720}"
if [ -n "$query" ]; then query="$query&w=$width&h=$height"; else query="?w=$width&h=$height"; fi
# Not in /tmp: that is memory on this PC.
mkdir -p /storage/tmp-wildbrush
work="$(mktemp -d /storage/tmp-wildbrush/wblook.XXXXXX)"
trap 'rm -rf "$work"' EXIT

# The binary itself, not the google-chrome-stable wrapper: that one adds the user's own flags.
nice -n 10 timeout 40 /opt/google/chrome/chrome --disable-extensions --disable-component-update --headless=new --mute-audio --no-first-run --no-default-browser-check \
  --user-data-dir="$work/profile" --allow-file-access-from-files --use-angle=gl --ignore-gpu-blocklist \
  --hide-scrollbars --force-device-scale-factor=1 --window-size="$width,$((height + 200))" --virtual-time-budget=4000 \
  --enable-logging=stderr --screenshot="$work/shot.png" "file://$(readlink -f "$page")$query" \
  >"$work/log" 2>&1 || { tail -20 "$work/log" >&2; echo "look: Chrome failed or took too long" >&2; exit 1; }

# Shader and script errors: show them, and still write the picture, which carries the whole message.
failed=0
if grep -qE 'LOOK-ERROR|Uncaught' "$work/log"; then failed=1; grep -E -A30 'LOOK-ERROR|Uncaught' "$work/log" | head -40 >&2; fi
ffmpeg -nostdin -loglevel error -y -i "$work/shot.png" -vf "crop=$width:$height:0:0" -q:v 3 "$out"
echo "look: $out"
exit $failed
