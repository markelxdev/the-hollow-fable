#!/bin/bash
# Comprobaciones de cada Pull Request (ver AGENTS.md). Falla con un mensaje claro; no cambia nada.
set -uo pipefail
fail=0
err() { echo "::error::$1"; fail=1; }

GENERATED='^(Assets/HollowFable/(Scenes|Prefabs|ScriptableObjects|Settings|Art/Materials|Art/Textures|Art/Meshes)/|Assets/HollowFable/Resources/(FableCatalog\.asset|ProgressionBalance\.asset|Vfx/)|ProjectSettings/EditorBuildSettings\.asset)'
FORBIDDEN='^(Library|Temp|Obj|Logs|Builds|UserSettings)/|(^|/)\.env$|settings\.local\.json$|^ArtSource/build_knight\.py$|^Docs/ArtReferences/.*\.glb$'
OWNER_ONLY='^(AGENTS\.md|CLAUDE\.md|GEMINI\.md|\.github/|\.githooks/|tools/|Packages/|ProjectSettings/)'

[ "$BASE_REF" = "main" ] || err "El PR debe ir contra main (va contra '$BASE_REF')."
[ "$SAME_REPO" = "true" ] || err "El PR debe venir de una rama de este repositorio, no de un fork."
echo "$HEAD_REF" | grep -Eq '^[a-z0-9][a-z0-9-]*/[a-z0-9._-]+$' || err "Rama '$HEAD_REF': usa <tu-nombre>/<tarea> en minúsculas."

files=$(gh api --paginate "repos/$REPO/pulls/$PR/files" --jq '.[].filename')
echo "Archivos del PR:"; echo "$files" | sed 's/^/  /'

bad=$(echo "$files" | grep -E "$FORBIDDEN" || true)
[ -z "$bad" ] || err "Archivos prohibidos: $(echo $bad)"

big=$(gh api --paginate "repos/$REPO/pulls/$PR/files" --jq '.[] | select(.status != "removed") | .filename' | while IFS= read -r f; do
  [ -f "$f" ] && [ "$(wc -c < "$f")" -gt 52428800 ] && echo "$f"; done)
[ -z "$big" ] || err "Archivos de más de 50 MB: $(echo $big)"

if [ "$AUTHOR" != "$OWNER" ]; then
  own=$(echo "$files" | grep -E "$OWNER_ONLY" | grep -v '^ProjectSettings/EditorBuildSettings\.asset$' || true)
  [ -z "$own" ] || err "Solo el dueño cambia estos archivos (AGENTS.md §2): $(echo $own)"
fi

gen=$(echo "$files" | grep -E "$GENERATED" || true)
src=$(echo "$files" | grep -E '^Assets/HollowFable/(Editor|Scripts)/' || true)
if [ -n "$gen" ] && [ -z "$src" ]; then
  err "Cambia archivos generados sin tocar el constructor ni los scripts. Los generados no se editan a mano: cambia Editor/HollowFableBuilder*.cs y ejecuta tools/regenerar (AGENTS.md §3)."
fi

# Solapes: el mismo archivo (no generado) en otro PR abierto = dos personas pisándose.
mine=$(echo "$files" | grep -Ev "$GENERATED" | sort -u)
for other in $(gh pr list --repo "$REPO" --state open --json number --jq ".[] | select(.number != $PR) | .number"); do
  theirs=$(gh api --paginate "repos/$REPO/pulls/$other/files" --jq '.[].filename' | grep -Ev "$GENERATED" | sort -u)
  both=$(comm -12 <(echo "$mine") <(echo "$theirs") | grep -v '^$' || true)
  if [ -n "$both" ]; then
    who=$(gh pr view "$other" --repo "$REPO" --json author,title --jq '"#\(.title) de @\(.author.login)"')
    err "Se solapa con el PR #$other ($who) en: $(echo $both). Coordinaos: que uno espere al merge del otro y luego haga rebase."
  fi
done

[ $fail -eq 0 ] && echo "Todo en orden."
exit $fail
