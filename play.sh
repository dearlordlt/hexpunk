#!/usr/bin/env bash
# Starts Hexpunk.
cd "$(dirname "$(readlink -f "$0")")"
[[ -x Builds/Linux/Hexpunk.x86_64 ]] || { echo "Not built yet. Run Tools/build.sh first."; exit 1; }
# Unity's native Wayland window dies at start on Hyprland + NVIDIA ("Surface already has a fifo"),
# so run through XWayland.
unset WAYLAND_DISPLAY
export SDL_VIDEODRIVER=x11
exec ./Builds/Linux/Hexpunk.x86_64 "$@"
