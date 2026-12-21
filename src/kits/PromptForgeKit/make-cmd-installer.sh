#!/usr/bin/env bash
# make-cmd-installer.sh — embed the packed kit archive into a self-extracting
# Windows .cmd: on run it decodes the payload next to itself, extracts with the
# builtin tar and runs install.ps1 through pwsh. Run pack.sh first.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
command -v python3 >/dev/null 2>&1 || { echo "python3 is required (manifest version)" >&2; exit 1; }
command -v base64 >/dev/null 2>&1 || { echo "base64 is required" >&2; exit 1; }

VERSION="$(python3 -c "import json; print(json.load(open('$ROOT/manifest.json'))['version'])")"
NAME="prompt-forge-kit-$VERSION"
DIST="$ROOT/dist"
ARCHIVE="$DIST/$NAME.tar.gz"

[[ -f "$ARCHIVE" ]] || { echo "archive not found: $ARCHIVE - run pack.sh first" >&2; exit 1; }

OUT="$DIST/prompt-forge-kit-installer-$VERSION.cmd"

{
cat <<'HEADER'
@echo off
rem prompt-forge-kit self-extracting installer. Payload lines start with "::";
rem the for /f loop strips the colon prefix before decoding. Do not hand-edit
rem the payload. This file must keep CRLF line endings.
setlocal EnableExtensions
pushd "%~dp0"
set "B64FILE=%~dp0pfk_payload.b64"
set "ARCHIVE=prompt-forge-kit-PFKVER.tar.gz"
(for /f "delims=:" %%L in ('findstr /b "::" "%~f0"') do @echo %%L) > "%B64FILE%"
certutil -f -decode "%B64FILE%" "%ARCHIVE%" >nul || (echo base64 decode failed & exit /b 1)
del "%B64FILE%"
tar -xzf "%ARCHIVE%" || (echo extraction failed - tar needs Windows 10 1803+ & exit /b 1)
pwsh -NoProfile -ExecutionPolicy Bypass -File "prompt-forge-kit-PFKVER\install.ps1" || (echo install failed & exit /b 1)
echo Done. Kit landed in homes found on this machine (%USERPROFILE%\.claude\skills, %USERPROFILE%\.qwen\skills).
popd
goto :eof

HEADER
} | sed "s/PFKVER/$VERSION/g" | sed 's/$/\r/' > "$OUT"

base64 -w 76 "$ARCHIVE" | sed 's/^/::/;s/$/\r/' >> "$OUT"

echo "Built $OUT ($(du -h "$OUT" | cut -f1))"
