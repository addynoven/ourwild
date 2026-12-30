#!/usr/bin/env bash
# Make worlds from codes, without Unity.
#   tools/make/make.sh sheets <folder> [seeds]        one picture per kind, 12 seeds each
#   tools/make/make.sh one <code or sentence> <folder>  the world file and its picture
# The build goes to <folder>/.build, so nothing is left in the project.
here="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
if [ "$1" = sheets ]; then out="$2"; else out="$3"; fi
[ -n "$out" ] || { sed -n 2,5p "$here/make.sh"; exit 1; }
mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
nice -n 10 dotnet build "$here/make.csproj" -c Release --artifacts-path "$out/.build" -maxcpucount:2 \
    -nodeReuse:false -p:UseSharedCompilation=false -v:q < /dev/null > "$out/.build.log" 2>&1 || { cat "$out/.build.log"; exit 1; }
exec nice -n 10 dotnet "$out/.build/bin/make/release/make.dll" "$@"
