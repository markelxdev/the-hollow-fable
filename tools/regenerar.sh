#!/bin/sh
# Regenera escenas y recursos en macOS/Linux. Unity debe estar cerrado. Uso: ./tools/regenerar.sh [ruta a Unity]
set -e
cd "$(dirname "$0")/.."
UNITY="${1:-/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity}"
mkdir -p Logs
"$UNITY" -batchmode -quit -projectPath "$(pwd)" -executeMethod HollowFable.EditorTools.HollowFableBuilder.BuildAllBatch -logFile Logs/regenerar.log || true
if grep -q 'error CS' Logs/regenerar.log; then grep 'error CS' Logs/regenerar.log | head; echo "Errores de compilación" >&2; exit 1; fi
grep -qF '[HollowFable] Prototipo construido.' Logs/regenerar.log || { echo "El constructor no terminó (ver Logs/regenerar.log)" >&2; exit 1; }
echo "Regenerado sin errores."
