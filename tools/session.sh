#!/bin/bash
# Virex · séances (collab/PROTOCOLE.md). Usage : tools/session.sh start | start --court | start --actualiser | doctor
# Trouve dotnet dans le PATH ou dans ~/.dotnet, puis lance l'outil commun tools/Session (même code que sous Windows).
set -u
ici="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
dotnet="$(command -v dotnet || true)"
[ -z "$dotnet" ] && [ -x "$HOME/.dotnet/dotnet" ] && dotnet="$HOME/.dotnet/dotnet"
if [ -z "$dotnet" ]; then echo "session : SDK .NET introuvable (ni dans le PATH, ni dans ~/.dotnet)"; exit 0; fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
exec "$dotnet" run --project "$ici/Session" -c Release --verbosity quiet -- "$@"
