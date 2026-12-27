#!/bin/bash
# Tests de la logique, sans toucher a l'ecran.
export PATH="$PATH:/c/Program Files/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_UI_LANGUAGE=en
timeout 100 dotnet test tests/Core.Tests/Core.Tests.csproj -v q 2>&1 | grep -E "error|Failed|Passed!|Expected|Actual|Assert" | sed 's/\[C:.*//;s/C:.*liquid-windows.//' | sort -u | head -${1:-30}
