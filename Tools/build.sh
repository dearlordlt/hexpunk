#!/usr/bin/env bash
# Builds the Linux game without opening a window. Add --setup after changing models, scene or settings.
# --next builds into Builds/Next while someone plays; "touch Builds/Next/ready" lets play.sh move it in.
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
UNITY=(/mnt/saras/Unity/Editors/*/Editor/Unity)
extra=()
for a in "$@"; do
  [[ "$a" == "--setup" ]] && extra+=(-hexsetup)
  [[ "$a" == "--next" ]] && { extra+=(-hexnext); rm -f "$ROOT/Builds/Next/ready"; }
done
mkdir -p "$ROOT/Logs"
flatpak run --command="${UNITY[-1]}" com.unity.UnityHub -batchmode -quit -projectPath "$ROOT" -logFile "$ROOT/Logs/build.log" \
  -executeMethod Hexpunk.EditorTools.Project.BuildLinux "${extra[@]}" >/dev/null 2>&1
code=$?
grep -E 'error CS|Shader error|HEXPUNK|Exception:|another Unity instance' "$ROOT/Logs/build.log" | sort -u | head -40
exit $code
