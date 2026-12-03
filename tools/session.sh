#!/bin/bash
# Virex · séances (collab/PROTOCOLE.md). Usage : tools/session.sh start | start --court | start --actualiser | doctor
# Lance l'outil commun tools/Session (même code que sous Windows). Il est compilé une fois, HORS du dépôt, dans le dossier
# d'état du poste, et recompilé seulement quand ses sources changent. Avec --court (hook de Claude Code) : rien n'est compilé
# ni écrit ; si l'outil n'est pas encore compilé, on le dit et on rend 0 pour ne jamais bloquer la séance.
set -u
ici="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
court=0; for a in "$@"; do [ "$a" = "--court" ] && court=1; done
fin() { echo "session : $1"; if [ "$court" = 1 ]; then exit 0; else exit 1; fi; }

if [ -n "${VIREX_SESSION_DIR:-}" ]; then etat="$VIREX_SESSION_DIR"
elif [ "$(uname)" = "Darwin" ]; then etat="$HOME/Library/Application Support/Virex-session"
else etat="$HOME/.local/state/virex-session"; fi

dotnet="$(command -v dotnet || true)"
[ -z "$dotnet" ] && [ -x "$HOME/.dotnet/dotnet" ] && dotnet="$HOME/.dotnet/dotnet"
[ -z "$dotnet" ] && fin "SDK .NET introuvable (ni dans le PATH, ni dans ~/.dotnet)"
"$dotnet" --list-sdks 2>/dev/null | grep -q '^8\.' || fin "SDK .NET 8 absent ($dotnet)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

if command -v shasum >/dev/null; then somme() { shasum -a 256; }; else somme() { sha256sum; }; fi
empreinte="$(cat "$ici"/Session/*.csproj "$ici"/Session/*.cs | somme | cut -c1-16)"
sortie="$etat/outil/$empreinte"
dll="$sortie/bin/Session/release/Virex.Session.dll"
if [ ! -f "$dll" ]; then
  [ "$court" = 1 ] && fin "outil pas encore compilé sur ce poste (lancer une fois : tools/session.sh doctor)"
  mkdir -p "$sortie"
  if ! "$dotnet" build "$ici/Session/Session.csproj" -c Release --artifacts-path "$sortie" -v q > "$sortie/compilation.log" 2>&1 || [ ! -f "$dll" ]; then
    echo "session : compilation de l'outil impossible (journal : $sortie/compilation.log)"; exit 1
  fi
fi
exec "$dotnet" "$dll" "$@"
