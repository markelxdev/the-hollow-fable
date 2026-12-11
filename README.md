# THE HOLLOW FABLE — Desarrollo con Claude Code

Un action RPG soulslike de fantasía medieval oscura y surrealista con estética auténtica de finales de los 90 (N64 / PS1 / CGI retro).

Documentos de diseño: [GDD](gemini-code-1797028651999.md) · [Dirección artística](gemini-code-1797028659432.md) · [Arquitectura técnica](gemini-code-1797028662526.md)

## Configuración del Proyecto
- **Motor**: Unity 6 (6000.6.12f1, el instalado en este equipo) con URP 17.6. El código es compatible con 2022.3 LTS.
- **Target**: PC (Windows, Mando / Teclado + Ratón)
- **Resolución Retro**: 320x240 interna (configurable a 480 en `RetroCamera`), 16:9 nativo o 4:3 con bandas.
- **Paquetes**: Input System 1.20, Universal RP 17.6, uGUI. Cámara manual (sin Cinemachine).
- **Active Input Handling**: `Both` (lo configura el constructor).

## Cómo empezar
1. Abrir la carpeta con Unity Hub (Unity 6000.6).
2. Abrir `Assets/HollowFable/Scenes/Bootstrap.unity` (título) o directamente `PrototypeArena.unity`, y darle a Play.
3. Si se borra algo generado: menú **Hollow Fable → Construir prototipo** lo regenera todo (texturas, materiales, mallas, armas, prefabs, escenas, URP).
4. Ejecutable: `Builds/Windows/TheHollowFable.exe` (o menú **Hollow Fable → Compilar Windows**).

## Controles

El juego detecta el dispositivo automáticamente:

- **Si hay un mando conectado** (al arrancar o al enchufarlo) todo se muestra con los **botones de PS4**: ✕, Círculo, Cuadrado, Triángulo, L1/R1, L2/R2, L3/R3, OPTIONS, SHARE.
- Al desconectar el último mando, o al usar teclado/ratón, vuelve a mostrar teclas y ratón.
- Cualquier mando (DualShock 4, DualSense, Xbox, genérico) se muestra con la nomenclatura de PS4.
- Panel de controles abajo a la izquierda (F1 / SHARE lo oculta). Los prompts ("△ Descansar") y los menús también usan los glifos del dispositivo activo.

| Acción                     | Teclado + Ratón     | Mando (PS4)      |
|----------------------------|---------------------|------------------|
| Mover                      | WASD                | Stick izquierdo  |
| Cámara                     | Ratón               | Stick derecho    |
| Esquivar (tocar) / Correr (mantener) | Espacio   | ✕                |
| Ataque ligero              | Clic izquierdo      | R1               |
| Ataque pesado              | Clic derecho        | R2               |
| Parry                      | Q                   | L2               |
| Curarse (frasco)           | R                   | Cuadrado         |
| Interactuar                | E                   | Triángulo        |
| Fijar objetivo             | Botón central       | R3               |
| Mostrar/ocultar controles  | F1                  | SHARE            |
| Menús: elegir / volver     | Intro, Espacio / Esc| ✕ / Círculo      |

## Qué hay implementado

**GDD — bucle principal**: Explorar → Observar → Combatir/Evitar → Abrir atajo / Hallar reliquia → Descansar en Santuario → Invertir Ecos → Alterar Lucidez.

- **Lucidez (0–100)** con los cuatro tramos del GDD:
  - 75–100 *Realidad estable*: los enemigos te detectan desde menos distancia.
  - 40–74 *Percepción alterada*: voces (susurros), las estatuas giran la cabeza para seguirte.
  - 15–39 *Desfiguración*: aparecen la **grieta imposible** del patio y los **Huecos desfigurados**, a las estatuas les arden los ojos.
  - 0–14 *Umbral del Sueño*: niebla azul onírica cerrada, geometría que ondula, jitter máximo, enemigos más rápidos y agresivos.
  - Baja al recibir golpes anómalos, al morir (−10) y en la charca onírica; sube con reliquias e invirtiendo Ecos en el santuario.
- **Combate** con compromiso de animación: estamina, poise (romperla aturde), parry (ventana corta; deja al enemigo vulnerable a un crítico x2), ataque ligero (combo) y pesado, esquiva con i-frames / paso atrás, correr, **curación comprometida** (lenta, interrumpible, el frasco se gasta igual), fijado de objetivo.
- **Santuarios**: restauran vida/estamina/frascos, guardan, reaparecen enemigos y abren el menú: *Aferrarse a la vigilia* (Ecos → +Lucidez), *Entregarse al sueño* (−Lucidez), *Avivar el frasco* (+1 frasco).
- **Gúmer, el boticario** (duende de `duende.glb`): tiene su caseta contra la muralla sur del Patio, a la derecha de la entrada. Con △/E abres su tienda de pociones, que se pagan con Ecos: *Poción de Ámbar* (rellena un frasco, 60), *Tónico de Vigilia* (+10 Lucidez, 110) y *Brebaje Turbio* (vida y estamina al máximo, 90). Te saluda al acercarte, te sigue con la mirada y gesticula al hablar.
- **Muerte**: los Ecos quedan en el suelo (recuperables una vez), reapareces en el último santuario.
- **Atajos** (verjas que sólo se abren desde un lado, se guardan), **reliquias** con lore, **IA** con vista/oído, persecución, ataques telegrafiados y correa.

**Dirección artística** (`HollowFable/Retro` shader + `RetroCamera`): render a 320x240 con filtrado Point, vertex shading sin normal maps ni shadow maps, jitter de vértices, mapeo afín, color de 15 bits con dither, niebla opaca violeta ritual #30145E → azul onírico #192D8E, sombras "blob", paleta oficial. Texturas pintadas por código a 32/64 px. Modelos segmentados low-poly con animación procedural; el protagonista es `caballero.glb` (ver *Modelos importados*). Audio sintetizado (22 kHz) con dron que se cierra al bajar la Lucidez.

**Escenas**: `Bootstrap` (título: Continuar / Nueva partida / Salir), `PrototypeArena` (Patio de las Voces: santuario, verja-atajo, plaza con pilares, charca onírica, reliquia, grieta imposible), `SilentChapel` (Capilla Silenciosa: bancos, altar, estatua gigante, cripta secreta sólo accesible por la grieta, con su propio atajo de vuelta).

## Arquitectura (`Assets/HollowFable/`)

```
Art/          Shaders (Retro, BlobShadow), Textures, Materials, Meshes (generados)
Prefabs/      Jugador, Huecos, Santuario, CasetaMercader, Estatua, Reliquia, Verja, Grieta, Puerta, Brasero…
Scenes/       Bootstrap, PrototypeArena, SilentChapel
ScriptableObjects/Weapons/   EspadaHueca, GarraHueca, GarraDesfigurada (datos separados de la lógica)
Settings/     URP asset + renderer
Editor/       HollowFableBuilder (genera todo), RetroAssetKit (texturas, materiales, mallas), SegmentedModel (modelos importados)
Scripts/
  Core/       Servicios persistentes (GameSession, SaveService, AudioService, SceneTransition,
              ServiceBootstrap), Input (InputRouter, InputDeviceTracker, ControlGlyphs),
              Lucidity (LucidityDirector), Retro (RetroCamera, BlobShadow, paleta), CharacterRig/Motor
  Player/     PlayerController, PlayerStates (máquina de estados), PlayerCamera, PlayerInteractor
  Combat/     Damageable (vida/poise), Stamina, Hitbox, WeaponData
  AI/         EnemyBrain, Perception
  World/      Merchant, Shrine, Relic, ShortcutGate, SceneDoor, LucidityGate, DreamZone, WatchingStatue, EchoRemnant, SpawnPoint
  UI/         PlayerHUD, ControlsHUD, ShrineMenu, ShopMenu, MenuState, TitleScreen, HUDMessages, RetroGUI
```

Los servicios se crean solos al arrancar (`ServiceBootstrap`), así que cualquier escena funciona como punto de entrada.

Para prompts de texto con el botón correcto:

```csharp
string boton = ControlGlyphs.NameFor(InputRouter.Interact, InputDeviceTracker.Current); // "Triángulo" o "E"
```

Para añadir una acción: créala en `InputRouter.cs` con un binding por grupo y añade una fila en `ControlsHUD.Rows`. El glifo PS4 sale solo del binding (`buttonEast` → Círculo, `rightTrigger` → R2…).

## Modelos importados (`ArtSource/`)

`caballero.glb` (protagonista) y `duende.glb` (el boticario) vienen de `Desktop/juego rpg`. En `ArtSource/` hay una copia de cada uno, y `convert_model.py` los adapta al estilo del juego:

- los reduce a unos 3.200 triángulos (caballero) y 2.200 (duende);
- reduce la textura a 128 px;
- los trocea por articulaciones (cabeza, brazos, piernas y torso) para que se animen con `CharacterRig`, igual que los modelos de N64.

El resultado, `*.hfmodel.json`, lo lee el builder. Si cambias un modelo, vuelve a convertirlo y reconstruye:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python ArtSource\convert_model.py -- ArtSource\caballero.glb ArtSource\caballero.hfmodel.json Assets\HollowFable\Art\Textures\T_Caballero.png knight 3200 128 1.85
```

(Para el duende cambia a `duende.glb`, `duende.hfmodel.json`, `T_Duende.png`, `goblin 2200 128 1.2`). El GLB no trae espada: la del caballero se genera por código y va en su mano derecha. Si falta el JSON, el builder usa el caballero procedural de antes.

## Prueba visual automática

```powershell
& ".\Builds\Windows\TheHollowFable.exe" -hfCapture "$env:TEMP\hf_capturas" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Recorre título, arena, prompt y menú del santuario, la caseta y la tienda del boticario (con primeros planos del duende y del caballero), los cuatro tramos de Lucidez y la capilla; guarda 15 capturas y un `log.txt` (errores, dispositivos e input detectado) y se cierra. Usa un guardado temporal en esa carpeta.
