#!/usr/bin/env bash
# The friends' model, built in Blender on the Mac (never on this PC).
#   tools/models/people/run.sh <folder with hiker.glb> [shots] [folder for the pictures]
# Shots: stand,walk,run,chop,bend,face,moves,colours. A Kimodo take named in CHOP must lie on the Mac in wb-models/people/src/kimo/.
# STYLE=real keeps his own picture instead of the game's flat colours.
# Where hiker.glb comes from: docs/credits/people.md.
set -euo pipefail
pack="${1:?folder with hiker.glb}"
shots="${2:-}"
pictures="${3:-/storage/tmp-wildbrush/previews/people}"
root="$(cd "$(dirname "$0")/../../.." && pwd)"; mac=neon@macbook-air; far=wb-models/people
game="$root/Assets/Wildbrush/Features/Adventure/Play/Together/Resources/People"
ssh "$mac" "mkdir -p $far/src/kimo && rm -rf $far/out && mkdir $far/out" </dev/null
rsync -a "$root/tools/models/people/build.py" "$pack/hiker.glb" \
    "$root/Assets/Wildbrush/Features/Scenery/Models/Resources/Models/Axe.fbx" "$mac:$far/src/"
ssh "$mac" "cd $far && CHOP='${CHOP:-}' STYLE='${STYLE:-}' nice -n 10 perl -e 'alarm 900; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python-exit-code 1 --python src/build.py -- \"\$PWD/out\" \"\$PWD/src\" '$shots'" </dev/null
mkdir -p "$pictures" "$game"
[ "${STYLE:-flat}" = flat ] && rm -f "$game/HikerPicture.jpg"
rsync -a --include='shot-*.png' --exclude='*' "$mac:$far/out/" "$pictures/"
rsync -a --include='Hiker.fbx' --include='HikerPicture.jpg' --exclude='*' "$mac:$far/out/" "$game/"
ls -l "$game"
