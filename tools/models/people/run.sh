#!/usr/bin/env bash
# One friend's model, built in Blender on the Mac (never on this PC).
#   tools/models/people/run.sh <person 0..3> <its source .glb> [shots] [folder for the pictures]
# Persons are in folk.py, their sources in docs/credits/people.md.
# FINE=1 writes the PC's rounder model into People/Fine.
# Shots: line,portrait,face,stand,walk,walkone,run,chop,sit,bend,moves.
set -euo pipefail
person="${1:?person 0..3}"; glb="${2:?source glb}"
shots="${3:-}"
pictures="${4:-/storage/tmp-wildbrush/previews/people}/$person"
root="$(cd "$(dirname "$0")/../../.." && pwd)"; mac=neon@macbook-air; far=wb-models/people
game="$root/Assets/Wildbrush/Features/Adventure/Play/Together/Resources/People"
[ -z "${FINE:-}" ] || { game="$game/Fine"; pictures="$pictures-fine"; far="$far-fine"; }   # FINE=1: the PC's models, beside today's
ssh "$mac" "mkdir -p $far/src && rm -rf $far/out-$person && mkdir $far/out-$person" </dev/null
rsync -a "$root/tools/models/people/build.py" "$root/tools/models/people/folk.py" "$root/tools/models/people/fine.py" \
    "$root/Assets/Wildbrush/Features/Scenery/Models/Resources/Models/Axe.fbx" "$mac:$far/src/"
rsync -a "$glb" "$mac:$far/src/model-$person.glb"
ssh "$mac" "cd $far && PERSON=$person STYLE='${STYLE:-}' FINE='${FINE:-}' nice -n 10 perl -e 'alarm 900; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python-exit-code 1 --python src/build.py -- \"\$PWD/out-$person\" \"\$PWD/src\" '$shots'" </dev/null
mkdir -p "$pictures" "$game"
rsync -a --include='shot-*.png' --exclude='*' "$mac:$far/out-$person/" "$pictures/"
rsync -a --include='*.fbx' --include='Portrait*.png' --exclude='*' "$mac:$far/out-$person/" "$game/"
ls -l "$game"
