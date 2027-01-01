#!/usr/bin/env bash
# Many layered scenes by rules, from a Linux build, while the PC is free. Silent, and off the screen.
#   tools/maker.sh <build folder> <output folder> <count | minutes as 30m>
# Scenes and what goes with each: tools/maker_scenes.json. Up to six scenes a start of the game; each start waits
# through the when-free script (WHEN_FREE names it), so do not wrap this one in it. Ctrl-C stops; the same
# command goes on. Needs uv (OpenCV for the sorting).
# Out: kept/<id>/ (layers), look/<id>.jpg (every picture, small), sheet-<time>.jpg (one a run), made.json (table).
here="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
exec uv run --with opencv-python-headless --with numpy python -I -B "$here/maker.py" "$@"
