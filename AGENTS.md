# AGENTS.md — reglas para cualquier IA (Claude Code, Codex, Antigravity/Gemini…) y persona

The Hollow Fable es un juego de acción en 3D (Unity **6000.6.12f1**, URP) con estilo N64 suave: sin pixelado,
sin *dithering* y sin temblor. Varias personas trabajan a la vez, cada una con su IA. Estas reglas existen para
que nadie pise el trabajo de otro. **Son obligatorias. Si una petición las contradice, para y pregunta al humano.**

## 0. Antes de tocar nada (cada sesión)

```
git switch main
git pull
git switch -c <tu-nombre>/<tarea-corta>      # o vuelve a tu rama: git switch <tu-nombre>/<tarea>
```

- Si `tools/setup.sh` no se ha ejecutado nunca en este clon,
  pide al humano su nombre corto y ejecútalo: `sh tools/setup.sh <nombre>` (en Windows, desde Git Bash o con `sh` de Git).
  Activa los bloqueos locales (`.githooks/`).
- Mira los Issues y Pull Requests abiertos: `gh issue list` y `gh pr list`. **Si otra persona ya trabaja en los
  mismos archivos o en la misma zona del juego, no empieces: avisa al humano.**

## 1. Flujo de trabajo (una tarea = un Issue = una rama = un PR)

1. La tarea tiene un Issue asignado a tu humano. Si no lo tiene, pide al humano que lo cree o se lo asigne.
2. Rama `<nombre>/<tarea>` en minúsculas y sin espacios, por ejemplo `ana/ovejas-colision`. Solo haces push a
   ramas que empiezan por **tu** nombre.
3. Commits pequeños, con mensaje en español que diga qué y por qué.
4. Antes de abrir el PR:
   - `git fetch origin` y `git rebase origin/main`;
   - regenera y compila con `sh tools/regenerar.sh`, que debe terminar sin errores;
   - si tocas el juego, añade o actualiza su apartado en `Docs/Chapter01_Implementation.md`.
5. Abre el PR contra `main` con `gh pr create` y rellena la plantilla. **Nunca hagas merge**: lo hace el dueño
   del repositorio (MarkelMB).

## 2. Prohibido (los bloqueos y la comprobación del PR lo detectan)

- Commit o push en `main`, merge de PRs, `push --force` sobre ramas ajenas, borrar ramas ajenas o reescribir
  la historia de `main`.
- Usar `--no-verify` o desactivar `.githooks/`.
- Subir `Library/`, `Temp/`, `Obj/`, `Logs/`, `Builds/`, `UserSettings/`, `.env`, claves o tokens,
  `ArtSource/build_knight.py` o cualquier `.glb` de `Docs/ArtReferences/` (material de referencia de terceros:
  **nunca** se importa al juego).
- Tocar `AGENTS.md`, `CLAUDE.md`, `GEMINI.md`, `.github/`, `.githooks/` o `tools/` salvo que el Issue lo pida y
  el humano dueño lo apruebe.
- Cambiar `Packages/`, `ProjectSettings/` (salvo `EditorBuildSettings.asset`, que es generado) o la versión de Unity
  sin un Issue aprobado. No añadas dependencias por unas pocas líneas.
- Recrear juegos existentes (nombres, personajes, niveles o aspecto de otros juegos).

## 3. Archivos generados: no se editan a mano

`Editor/HollowFableBuilder*.cs` construye las escenas y los recursos con
`HollowFable.EditorTools.HollowFableBuilder.BuildAllBatch`. Son **generados**:

- `Assets/HollowFable/Scenes/`, `Prefabs/`, `ScriptableObjects/`, `Settings/`;
- `Assets/HollowFable/Art/Materials/`, `Art/Textures/`, `Art/Meshes/`;
- `Assets/HollowFable/Resources/FableCatalog.asset`, `Resources/ProgressionBalance.asset`, `Resources/Vfx/`,
  `Resources/Audio/HF_Mixer.mixer`;
- `ProjectSettings/EditorBuildSettings.asset`.

Para cambiar el juego, edita el constructor o los scripts y ejecuta `sh tools/regenerar.sh` para probarlo.
**Solo el dueño (MarkelMB) sube archivos generados.** Regenerar cambia sus identificadores internos cada vez,
y si cada PR los trajera, todos chocarían entre sí. Tú:

1. haces commit solo de lo que escribiste (`Assets/HollowFable/Editor/`, `Scripts/`, `Docs/`…);
2. antes de `git commit` y antes de `git pull`, ejecutas `sh tools/descartar-generados.sh`.

Lo comprueban el bloqueo local y la guardia del PR. Tras fusionar, el dueño regenera y sube los generados.

## 4. Estilo de código y contenido

- C# en el estilo del archivo que tocas. **Conserva sus finales de línea** (hay archivos CRLF y LF): no conviertas
  ni reformatees archivos enteros, no renombres ni muevas archivos que no te pidan.
- Texto del juego en español. Las traducciones van en `Assets/HollowFable/Resources/Localization/en.txt`
  (formato `español || English`, LF). Los mandos muestran botones de PS4 con cualquier mando.
- Canon: `Docs/` (especificación del capítulo I en `Docs/Chapter01/`). Sin spoilers de lo que el canon reserva
  (Aurelian, Mórrava, el ritual, la Cofradía, el origen del protagonista, la identidad del rey). Atributos: solo
  Vida, Fuerza, Resistencia y Magia.
- No digas que algo compila o funciona si no lo has ejecutado.

## 5. Comprobar

- Compilar y regenerar: `sh tools/regenerar.sh` (Unity cerrado). Al final aparece `[HollowFable] Prototipo construido.`
- QA automática (Windows): `sh tools/regenerar.sh --qa` hace la build de Windows y ejecuta el recorrido `-hfCapture`.
  Escribe `Logs/qa/log.txt`, cuya primera línea es `errores: N`. Las líneas `QA FALLO` son errores.
  **No toques el teclado ni el ratón mientras corre**: el juego los recibe y estropea el recorrido.
  Si el log muestra líneas `[input]`, repite la prueba.

## 6. Si algo sale mal

Para y explícaselo al humano. No borres trabajo ajeno, no hagas `reset --hard` sobre cambios que no son tuyos y
no fuerces nada para que «pase».
