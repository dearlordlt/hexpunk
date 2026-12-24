#!/usr/bin/env bash
# Runs the built game on a hidden screen, silent, with a script of steps (see View/Shots.cs).
#   Tools/shots.sh 1920 1080 "begin 5;play 40;wait 2;shot /tmp/a.png;quit" [seconds]
set -uo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
exec 9>/tmp/hexpunk-shots.lock; flock 9        # one test run at a time
mkdir -p "$ROOT/Logs" /tmp/hexpunk-test-config    # tests never touch the real saves and settings
timeout "${4:-60}" gamescope --backend headless -W "$1" -H "$2" -r 60 -- env -u WAYLAND_DISPLAY XDG_CONFIG_HOME=/tmp/hexpunk-test-config SDL_AUDIODRIVER=dummy PULSE_SERVER=/nonexistent PIPEWIRE_REMOTE=nonexistent \
  "$ROOT/${HEXPUNK_BUILD:-Builds/Linux}/Hexpunk.x86_64" -screen-width "$1" -screen-height "$2" -logFile "$ROOT/Logs/player.log" -hexscript "$3" >/dev/null 2>&1
echo "exit $?"
grep -E 'HEXPUNK|Exception|Shader error|NullRef' "$ROOT/Logs/player.log" | sort | uniq -c | sort -rn | head -20
