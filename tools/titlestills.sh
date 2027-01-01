#!/usr/bin/env bash
# The title's still pictures for the browser and phones, from views taken with `-titleviews <folder> -wordless`:
#   tools/titlestills.sh <views folder> <8 chosen names, such as 06.0-a 08.0-b ...>
# The chosen ones become title-1..8.jpg in the web template and in Resources/Title, and their hours, read from
# the names, go into TitleRules.PictureHours and index.html.
set -euo pipefail

[ $# -eq 9 ] || { echo "use: tools/titlestills.sh <views folder> <8 chosen names>" >&2; exit 2; }
views=$1
shift
root=$(cd "$(dirname "$0")/.." && pwd)
web=$root/Assets/WebGLTemplates/Wildbrush
res=$root/Assets/Wildbrush/Features/Adventure/Play/Title/Resources/Title
rules=$root/Assets/Wildbrush/Features/Adventure/Play/Title/TitleRules.cs
page=$web/index.html

# All is looked at before anything is changed.
files=() hours=()
for name in "$@"; do
  name=${name%.jpg}
  file=$views/$name.jpg
  [ -f "$file" ] || { echo "not there: $file" >&2; exit 1; }
  [[ $name =~ ^([0-9]{1,2}(\.[0-9]+)?)- ]] || { echo "no hour in the name: $name (such as 06.0-a)" >&2; exit 1; }
  hour=$(awk -v h="${BASH_REMATCH[1]}" 'BEGIN { if (h + 0 >= 24) exit 1; printf "%g", h }') || { echo "no such hour: $name" >&2; exit 1; }
  [ "$(stat -c %s "$file")" -lt 200000 ] || { echo "200 kB or more: $file" >&2; exit 1; }
  files+=("$file")
  hours+=("$hour")
done
grep -q 'float\[\] PictureHours = {' "$rules" || { echo "PictureHours is not in $rules" >&2; exit 1; }
grep -q 'var hours = \[' "$page" || { echo "the hours are not in $page" >&2; exit 1; }

# A new picture takes over the import settings of the first, with a number of its own.
meta() {
  [ -f "$1/title-$2.jpg.meta" ] || sed "s/^guid: .*/guid: $(od -An -N16 -tx1 /dev/urandom | tr -d ' \n')/" \
    "$1/title-1.jpg.meta" > "$1/title-$2.jpg.meta"
}

for i in {1..8}; do
  for folder in "$web" "$res"; do
    cp "${files[i - 1]}" "$folder/title-$i.jpg"
    meta "$folder" "$i"
  done
done

sharp=$(printf '%sf, ' "${hours[@]}")
plain=$(printf '%s, ' "${hours[@]}")
sed -i "s/float\[\] PictureHours = {[^}]*}/float[] PictureHours = { ${sharp%, } }/" "$rules"
sed -i "s/var hours = \[[^]]*\]/var hours = [${plain%, }]/" "$page"
echo "title-1..8 are in place, hours ${plain%, }. Look at them and commit Assets."
