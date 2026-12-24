#!/usr/bin/env bash
# Builds and packs a download into Builds/Release:  Tools/release.sh linux|windows|mac
# Windows and Mac need their build support modules in Unity.
set -euo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
sys="${1:?linux, windows or mac}"; version="$(sed -n 's/^  bundleVersion: //p' "$ROOT/ProjectSettings/ProjectSettings.asset")"
UNITY=(/mnt/saras/Unity/Editors/*/Editor/Unity); out="$ROOT/Builds/Release"; name="Hexpunk-$version-$sys"
mkdir -p "$ROOT/Logs" "$out"; rm -rf "${out:?}/$sys" "${out:?}/$name" "$out/$name".*
flatpak run --command="${UNITY[-1]}" com.unity.UnityHub -batchmode -quit -projectPath "$ROOT" -logFile "$ROOT/Logs/release-$sys.log" \
  -executeMethod Hexpunk.EditorTools.Project.BuildLinux -hexrelease "$sys" >/dev/null 2>&1 || { grep -E 'error|HEXPUNK|Exception' "$ROOT/Logs/release-$sys.log" | sort -u | head -20; exit 1; }
grep HEXPUNK "$ROOT/Logs/release-$sys.log"
mkdir "$out/$name"; find "$out/$sys" -mindepth 1 -maxdepth 1 ! -name '*DontShipIt*' ! -name '*DoNotShip*' -exec mv -t "$out/$name" {} +; rm -rf "${out:?}/$sys"
cp "$ROOT/LICENSE" "$out/$name/LICENSE.txt"; cp "$ROOT/CREDITS.md" "$out/$name/CREDITS.txt"
if [[ "$sys" == linux ]]; then
  cat > "$out/$name/hexpunk.sh" <<'S'
#!/usr/bin/env bash
# Starts Hexpunk through X11/XWayland: Unity's native Wayland window can close at start on NVIDIA.
cd "$(dirname "$(readlink -f "$0")")"
unset WAYLAND_DISPLAY
export SDL_VIDEODRIVER=x11
exec ./Hexpunk.x86_64 "$@"
S
  chmod +x "$out/$name/hexpunk.sh" "$out/$name/Hexpunk.x86_64"; tar -C "$out" -czf "$out/$name.tar.gz" --owner=0 --group=0 --numeric-owner "$name"
else
  # Keeps the "may run" marks and links that a Mac app needs.
  (cd "$out" && python3 -I - "$name" <<'P'
import os, stat, sys, zipfile
name = sys.argv[1]
with zipfile.ZipFile(name + ".zip", "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for folder, dirs, files in os.walk(name):
        links = [d for d in dirs if os.path.islink(os.path.join(folder, d))]
        for f in sorted(files + links):
            path = os.path.join(folder, f); mode = os.lstat(path).st_mode
            info = zipfile.ZipInfo.from_file(path) if not stat.S_ISLNK(mode) else zipfile.ZipInfo(path)
            info.create_system = 3; info.external_attr = mode << 16; info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, os.readlink(path) if stat.S_ISLNK(mode) else open(path, "rb").read())
P
  )
fi
ls -lh "$out" | grep "$name\."
