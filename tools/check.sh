#!/usr/bin/env bash
# Compile every Wildbrush assembly without Unity and run the tests that need none.
#   tools/check.sh [--web] [--no-tests] [--only TestMethodOrClass,...]
# Runs from any worktree; several at the same time are fine. See docs/TEAM.md.
here="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
exec nice -n 10 python3 -I "$here/check/check.py" "$@"
