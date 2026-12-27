#!/bin/bash
# Compile l'appli ; n'affiche que les erreurs.
export PATH="$PATH:/c/Program Files/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
timeout 100 dotnet build src/App/App.csproj -c Release -v q 2>&1 | grep -E "error|Err" | sed 's/\[C:.*//;s/C:.*liquid-windows.//' | sort -u | head -${1:-30}
