#!/bin/sh
# Deja los archivos generados como están en la rama (descarta lo que cambió al regenerar o al abrir Unity).
# Úsalo antes de git commit y de git pull. Uso: sh tools/descartar-generados.sh
cd "$(dirname "$0")/.."
GEN="Assets/HollowFable/Scenes Assets/HollowFable/Prefabs Assets/HollowFable/ScriptableObjects Assets/HollowFable/Settings Assets/HollowFable/Art/Materials Assets/HollowFable/Art/Textures Assets/HollowFable/Art/Meshes Assets/HollowFable/Resources/FableCatalog.asset Assets/HollowFable/Resources/ProgressionBalance.asset Assets/HollowFable/Resources/Vfx Assets/HollowFable/Resources/Audio/HF_Mixer.mixer ProjectSettings/EditorBuildSettings.asset"
git restore --staged --worktree -- $GEN 2>/dev/null
git clean -fdq -- $GEN
echo "Archivos generados como en la rama. Tus cambios en Editor/ y Scripts/ siguen intactos."
