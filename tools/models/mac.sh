#!/usr/bin/env bash
# Runs a model script in Blender on the Mac (never on this PC) and brings its files back.
#   tools/models/mac.sh <part>      runs tools/models/<part>/build.py
# The script gets one argument, a folder to write into. *.fbx and textures *.png go to
# Assets/Wildbrush/Features/Scenery/Models/Resources/Models/, preview-*.png to /storage/tmp-wildbrush/previews/<part>/.
# At most four run at once: the Mac has 16 GB.
set -euo pipefail
part="${1:?which part}"; [[ "$part" =~ ^[a-z]+$ ]] || { echo "part: small letters only" >&2; exit 2; }
root="$(cd "$(dirname "$0")/../.." && pwd)"; mac=neon@macbook-air; far="wb-models/$part${WB_SUFFIX:+-$WB_SUFFIX}"   # WB_SUFFIX: a folder of one's own when two work on one part
[ -f "$root/tools/models/$part/build.py" ] || { echo "no tools/models/$part/build.py" >&2; exit 2; }
slot=
until [ -n "$slot" ]; do
  for n in 1 2 3 4; do exec 8>"/storage/tmp-wildbrush/mac-slot-$n"; if flock -n 8; then slot=$n; break; fi; done
  [ -n "$slot" ] || sleep 2
done
ssh "$mac" "mkdir -p $far/src $far/out"
rsync -a --delete "$root/tools/models/$part/" "$mac:$far/src/"
[ -d "$root/tools/models/common" ] && rsync -a --delete "$root/tools/models/common/" "$mac:wb-models/common/"
# a part may list other parts whose scripts it imports (one name a line in "uses"); they go beside its src/
if [ -f "$root/tools/models/$part/uses" ]; then for u in $(cat "$root/tools/models/$part/uses"); do rsync -a --delete "$root/tools/models/$u/" "$mac:$far/$u/"; done; fi
# a part may name finished models it works from (one a line in "models"); they go into in/
if [ -f "$root/tools/models/$part/models" ]; then
  ssh "$mac" "rm -rf $far/in && mkdir -p $far/in"
  sed 's/$/.fbx/' "$root/tools/models/$part/models" | rsync -a --files-from=- "$root/Assets/Wildbrush/Features/Scenery/Models/Resources/Models/" "$mac:$far/in/"
fi
rsync -a "$root/tools/models/doubles.py" "$mac:wb-models/common/"   # unstack.py looks for the same pairs
ssh "$mac" "cd $far && rm -rf out && mkdir out && nice -n 10 perl -e 'alarm 900; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python-exit-code 1 --python src/build.py -- \"\$PWD/out\"" </dev/null
# fine* parts make the PC's finer models of the same names: a folder of their own
case "$part" in fine*) sub=ModelsFine ;; *) sub=Models ;; esac
models="$root/Assets/Wildbrush/Features/Scenery/Models/Resources/$sub"; previews="/storage/tmp-wildbrush/previews/$part${WB_SUFFIX:+-$WB_SUFFIX}"
mkdir -p "$models" "$previews"
rsync -a --include='preview-*.png' --exclude='*' "$mac:$far/out/" "$previews/"
rsync -a --exclude='preview-*' --include='*.fbx' --include='*.png' --exclude='*' "$mac:$far/out/" "$models/"
# a plain part may write finer models of its own beside today's, into out/ModelsFine
if ssh "$mac" "test -d $far/out/ModelsFine"; then rsync -a --include='*.fbx' --exclude='*' "$mac:$far/out/ModelsFine/" "$root/Assets/Wildbrush/Features/Scenery/Models/Resources/ModelsFine/"; fi
# what a part's tests read stays beside its scripts
rsync -a --include='*.bin.gz' --exclude='*' "$mac:$far/out/" "$root/tools/models/$part/"
rsync -a --include='*.json' --exclude='*' "$mac:$far/out/" "$previews/"
ls -la "$previews"
