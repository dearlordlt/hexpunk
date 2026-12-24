#!/usr/bin/env bash
# Builds and runs the rules simulator with the .NET SDK that ships with Unity.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
SDK=(/mnt/saras/Unity/Editors/*/Editor/Data/DotNetSdk/dotnet)
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
"${SDK[-1]}" build -c Release -v q --nologo Sim.csproj | grep -E 'error|Warn|FAILED' || true
exec "${SDK[-1]}" bin/Release/net10.0/Sim.dll "$@"
