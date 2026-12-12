#!/bin/sh
# Regenera escenas y recursos; opcionalmente build de Windows y QA automática. Unity debe estar cerrado.
# Funciona en Git Bash (Windows), macOS y Linux.
# Uso: sh tools/regenerar.sh [--build] [--qa] [--unity <ruta a Unity>]
set -e
cd "$(dirname "$0")/.."
BUILD=0; QA=0; UNITY=""
while [ $# -gt 0 ]; do
  case "$1" in
    --build) BUILD=1 ;;
    --qa) BUILD=1; QA=1 ;;
    --unity) shift; UNITY="$1" ;;
    *) echo "Opción desconocida: $1" >&2; exit 2 ;;
  esac
  shift
done
if [ -z "$UNITY" ]; then
  for c in "/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe" \
           "/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity" \
           "$HOME/Unity/Hub/Editor/6000.6.12f1/Editor/Unity"; do
    [ -x "$c" ] && UNITY="$c" && break
  done
fi
[ -n "$UNITY" ] || { echo "No encuentro Unity 6000.6.12f1. Pásalo con --unity <ruta>." >&2; exit 1; }
PROJ="$(pwd)"
command -v cygpath >/dev/null 2>&1 && PROJ="$(cygpath -w "$PROJ")"
mkdir -p Logs

unity() { # método, log
  "$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod "$1" -logFile "$2" || true
  if grep -q 'error CS' "$2"; then grep 'error CS' "$2" | head; echo "Errores de compilación (ver $2)" >&2; exit 1; fi
}

unity HollowFable.EditorTools.HollowFableBuilder.BuildAllBatch Logs/regenerar.log
grep -qF '[HollowFable] Prototipo construido.' Logs/regenerar.log || { echo "El constructor no terminó (ver Logs/regenerar.log)" >&2; exit 1; }
echo "Regenerado sin errores."

if [ $BUILD -eq 1 ]; then
  unity HollowFable.EditorTools.HollowFableBuilder.BuildWindows Logs/build.log
  grep -q 'Build: Succeeded' Logs/build.log || { echo "La build falló (ver Logs/build.log)" >&2; exit 1; }
  echo "Build de Windows en Builds/Windows."
fi
if [ $QA -eq 1 ]; then
  rm -rf Logs/qa
  QADIR="$(pwd)/Logs/qa"
  command -v cygpath >/dev/null 2>&1 && QADIR="$(cygpath -w "$QADIR")"
  ./Builds/Windows/TheHollowFable.exe -hfCapture "$QADIR" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
  grep 'QA FALLO' Logs/qa/log.txt || true
  first=$(head -1 Logs/qa/log.txt)
  echo "QA: $first ($(grep -c 'QA OK' Logs/qa/log.txt) OK)"
  [ "$first" = "errores: 0" ] || exit 1
fi
