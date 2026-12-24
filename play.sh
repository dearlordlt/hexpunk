#!/usr/bin/env bash
# Starts Hexpunk.
cd "$(dirname "$(readlink -f "$0")")"
# A newer build made while the game was running moves in now.
if [[ -e Builds/Next/ready ]] && ! pgrep -f 'Builds/(Linux|Next)/Hexpunk\.x86_64' >/dev/null; then
  rm -rf Builds/Previous; mv Builds/Linux Builds/Previous && mv Builds/Next Builds/Linux && rm -f Builds/Linux/ready
fi
[[ -x Builds/Linux/Hexpunk.x86_64 ]] || { echo "Not built yet. Run Tools/build.sh first."; exit 1; }
# Unity's native Wayland window dies at start on Hyprland + NVIDIA ("Surface already has a fifo"),
# so run through XWayland.
unset WAYLAND_DISPLAY
export SDL_VIDEODRIVER=x11
exec ./Builds/Linux/Hexpunk.x86_64 "$@"
