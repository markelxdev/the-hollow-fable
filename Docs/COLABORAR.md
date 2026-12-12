# Cómo colaborar en The Hollow Fable

Repositorio privado de la organización markelxdev: `https://github.com/markelxdev/the-hollow-fable`. Cada persona trabaja en su rama con su IA
(Claude Code, Codex, Antigravity…), y solo el dueño (MarkelMB) mete cambios en `main`, revisando cada Pull Request.
Las reglas para las IAs están en [AGENTS.md](../AGENTS.md). Claude Code las lee desde `CLAUDE.md` y Antigravity
desde `GEMINI.md`; los dos apuntan a `AGENTS.md`.

## Qué impide que os piséis

1. **Reglas para las IAs** (`AGENTS.md`):
   - una tarea = un Issue = una rama `<nombre>/<tarea>` = un PR;
   - nunca tocar `main` ni ramas ajenas;
   - no editar archivos generados;
   - mirar antes qué está haciendo cada uno.
2. **Bloqueo en cada ordenador** (`.githooks/`, se activa con `tools/setup.sh`):
   - impide el commit en `main`;
   - impide el push a `main`, a ramas de otra persona o de etiquetas;
   - impide subir archivos prohibidos o de más de 50 MB.
3. **Guardia en cada Pull Request** (GitHub Actions). Falla si el PR:
   - no va contra `main`;
   - trae archivos prohibidos;
   - trae archivos generados sin ser del dueño;
   - toca reglas o configuración sin ser el dueño;
   - **toca los mismos archivos que otro PR abierto**, y entonces dice de quién es.
4. **Aviso si alguien empuja a `main`** sin PR: se abre un Issue automáticamente.
5. **Revisión del dueño**: `CODEOWNERS` pide la revisión de MarkelMB en todo. Solo se fusiona con *Squash and merge*,
   y la rama se borra al fusionar.

Límite honesto: con GitHub gratis y repo privado, el servidor no puede *impedir* un push a `main` de alguien que se
salte el bloqueo local a propósito (`--no-verify`). Lo detecta y avisa, y todo se puede revertir. Para un bloqueo
total en el servidor, la organización necesita el plan GitHub Team. Con él, en Settings → Rules se protege `main`:
PR obligatorio, 1 aprobación y la comprobación «Guardia del PR» en verde.

## Para el dueño (MarkelMB): invitar a alguien

1. En el repositorio: **Settings → Collaborators and teams → Add people**, escribe su usuario de GitHub y dale el rol
   **Write**. Ser miembro de la organización no basta: por defecto los miembros solo pueden leer. O desde una terminal:
   `gh api -X PUT repos/markelxdev/the-hollow-fable/collaborators/<usuario> -f permission=push`
2. Crea un Issue por tarea (**Issues → New issue → Tarea**) y asígnaselo. Indica la zona y los archivos, para que
   nadie más los toque a la vez.
3. Cuando abra su PR, revísalo, mira que «Guardia del PR» esté en verde y pulsa **Squash and merge**.
   Después, en tu ordenador, regenera y sube los generados (solo tú puedes):
   ```
   git switch main
   git pull
   git switch -c markel/regenerar
   sh tools/regenerar.sh
   git add -A Assets ProjectSettings
   git commit -m "Regenerar tras #<PR>"
   git push -u origin markel/regenerar
   gh pr create --fill
   ```
   Luego fusiona ese PR.
4. Si dos PR se solapan, fusiona uno y pide al otro que haga `git fetch` y `git rebase origin/main`.

## Para quien colabora: primera vez

1. Acepta la invitación del correo de GitHub (o en `https://github.com/markelxdev/the-hollow-fable/invitations`).
2. Instala:
   - Git (en Windows, *Git for Windows*, que trae Git Bash y `sh`);
   - GitHub CLI (`gh`) y ejecuta `gh auth login`;
   - Unity Hub con **Unity 6000.6.12f1** exacta: otra versión reimporta y cambia archivos.
3. Clona y prepara (sustituye `ana` por tu nombre corto en minúsculas):
   ```
   gh repo clone markelxdev/the-hollow-fable
   cd the-hollow-fable
   sh tools/setup.sh ana
   ```
4. Abre la carpeta en Unity Hub (**Add → carpeta del proyecto**). La primera importación tarda. O regenera desde
   la terminal con Unity cerrado: `sh tools/regenerar.sh`.
5. Abre la carpeta con tu IA (Claude Code, Codex o Antigravity). Las tres leen `AGENTS.md` y siguen las reglas solas.
   Basta con pedirle la tarea: «Haz el Issue #12».

## Cada día

```
git switch main
git pull
git switch -c ana/nombre-de-la-tarea       # o: git switch ana/tarea-que-ya-tenias
# … trabajo con la IA …
git push -u origin ana/nombre-de-la-tarea
gh pr create --fill
```

- Unity no puede estar abierto mientras corre `tools/regenerar.sh`.
- **Antes de `git commit` y de `git pull`: `sh tools/descartar-generados.sh`.** Las escenas, los prefabs y los
  materiales cambian solos al regenerar o al abrir Unity, y solo el dueño los sube (AGENTS.md §3).
  Así ningún PR choca con otro.
- Las escenas, los prefabs y los materiales los genera el constructor: no se tocan a mano en el editor
  (AGENTS.md §3). Para cambiar un nivel, se cambia `Assets/HollowFable/Editor/HollowFableBuilder*.cs`.
- Si la guardia del PR falla, el mensaje dice por qué. Pásaselo a tu IA tal cual.
