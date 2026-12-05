#!/bin/bash
# Virex · séances (collab/PROTOCOLE.md). Usage : tools/session.sh start | start --court | start --actualiser | doctor
# Lance l'outil commun tools/Session (même code que sous Windows). Il est compilé une fois, HORS du dépôt, dans le dossier
# d'état du poste, et recompilé seulement quand ses sources changent. Avec --court (hook de Claude Code) : rien n'est compilé
# ni écrit ; si l'outil n'est pas encore compilé, on le dit et on rend 0 pour ne jamais bloquer la séance.
set -u
ici="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
court=0; doux=0; for a in "$@"; do [ "$a" = "--court" ] && court=1; [ "$a" = "--ouverture" ] && doux=1; done
fin() { echo "session : $1"; if [ "$court" = 1 ] || [ "$doux" = 1 ]; then exit 0; else exit 1; fi; }

# Même dossier d'état que l'outil (Etat.DossierRacine) et que session.ps1 : sous Windows (Git Bash, utilisé par les hooks de
# Claude Code), %LOCALAPPDATA%\Virex-session, pour retrouver l'outil compilé par session.ps1 doctor.
if [ -n "${VIREX_SESSION_DIR:-}" ]; then etat="$VIREX_SESSION_DIR"
else
  case "$(uname -s)" in
    Darwin) etat="$HOME/Library/Application Support/Virex-session" ;;
    MINGW*|MSYS*|CYGWIN*)
      base="${LOCALAPPDATA:-$HOME/AppData/Local}"
      command -v cygpath >/dev/null 2>&1 && base="$(cygpath -u "$base")"
      etat="$base/Virex-session" ;;
    *) etat="$HOME/.local/state/virex-session" ;;
  esac
fi

dotnet="$(command -v dotnet || true)"
[ -z "$dotnet" ] && [ -x "$HOME/.dotnet/dotnet" ] && dotnet="$HOME/.dotnet/dotnet"
[ -z "$dotnet" ] && fin "SDK .NET introuvable (ni dans le PATH, ni dans ~/.dotnet)"
"$dotnet" --list-sdks 2>/dev/null | grep -q '^8\.' || fin "SDK .NET 8 absent ($dotnet)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

if command -v shasum >/dev/null; then somme() { shasum -a 256; }; else somme() { sha256sum; }; fi
# Empreinte identique à session.ps1 : fichiers .cs et .csproj triés par nom, contenus mis bout à bout
empreinte="$(printf '%s\n' "$ici"/Session/*.cs "$ici"/Session/*.csproj | LC_ALL=C sort | while IFS= read -r f; do cat "$f"; done | somme | cut -c1-16)"
sortie="$etat/outil/$empreinte"
dll="$sortie/bin/Session/release/Virex.Session.dll"
if [ ! -f "$dll" ]; then
  [ "$court" = 1 ] && fin "outil pas encore compilé sur ce poste (lancer une fois : tools/session.sh doctor)"
  essai="$sortie.essai-$$"   # chaque compilation dans son dossier : jamais effacer celui d'une autre séance
  mkdir -p "$essai"
  "$dotnet" build "$ici/Session/Session.csproj" -c Release --artifacts-path "$essai" -v q > "$essai/compilation.log" 2>&1 &
  compil=$!
  if [ "$doux" = 1 ]; then   # à l'ouverture d'une séance : jamais plus de 60 s d'attente
    s=0; while kill -0 "$compil" 2>/dev/null && [ "$s" -lt 60 ]; do sleep 1; s=$((s+1)); done
    if kill -0 "$compil" 2>/dev/null; then kill "$compil" 2>/dev/null; rm -rf "$essai"; fin "compilation de l'outil trop longue (lancer à la main : tools/session.sh doctor)"; fi
  fi
  if ! wait "$compil" || [ ! -f "$essai/bin/Session/release/Virex.Session.dll" ]; then
    fin "compilation de l'outil impossible (journal : $essai/compilation.log)"
  fi
  # un verrou de publication abandonné (lanceur tué) est repris après deux minutes
  [ -n "$(find "$sortie.publication" -maxdepth 0 -mmin +2 2>/dev/null)" ] && rmdir "$sortie.publication" 2>/dev/null
  if mkdir "$sortie.publication" 2>/dev/null; then   # une seule séance publie ; les autres gardent leur copie
    [ -f "$dll" ] || { rm -rf "$sortie"; mv "$essai" "$sortie"; }
    rmdir "$sortie.publication"
  fi
  [ -f "$dll" ] || dll="$essai/bin/Session/release/Virex.Session.dll"
  case "$dll" in "$essai"/*) ;; *) rm -rf "$essai" ;; esac
fi
exec "$dotnet" "$dll" "$@"
