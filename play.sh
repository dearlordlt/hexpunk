#!/usr/bin/env bash
# Starts Hexpunk.
cd "$(dirname "$(readlink -f "$0")")"
[[ -x Builds/Linux/Hexpunk.x86_64 ]] || { echo "Not built yet. Run Tools/build.sh first."; exit 1; }
exec ./Builds/Linux/Hexpunk.x86_64 "$@"
