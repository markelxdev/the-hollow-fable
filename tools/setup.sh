#!/bin/sh
# Prepara este clon para trabajar (una vez por ordenador). Uso: sh tools/setup.sh ana (Git Bash en Windows)
set -e
cd "$(dirname "$0")/.."
name="$1"
echo "$name" | grep -Eq '^[a-z0-9][a-z0-9-]{1,20}$' || { echo "Uso: ./tools/setup.sh <nombre> (minúsculas, números y guiones)" >&2; exit 1; }
git config core.hooksPath .githooks
git config core.autocrlf false
git config pull.rebase true
git config hf.nombre "$name"
chmod +x .githooks/* tools/*.sh 2>/dev/null || true
echo "Listo. Tus ramas: $name/<tarea>. Bloqueos locales activos (.githooks)."
