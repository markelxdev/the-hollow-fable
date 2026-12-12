# THE HOLLOW FABLE — Desarrollo con Claude Code

Un action RPG soulslike de fantasía medieval oscura y surrealista con estética N64 / CGI de finales de los 90: lisa, sin pixelado.

Canon único: [Docs/THE_HOLLOW_FABLE_V3.txt](Docs/THE_HOLLOW_FABLE_V3.txt) · referencias visuales en [Docs/ArtReferences/](Docs/ArtReferences/). Los documentos Gemini anteriores están archivados en `Docs/Legacy/` y ya no mandan.

## Configuración del Proyecto
- **Motor**: Unity 6 (6000.6.12f1, el instalado en este equipo) con URP 17.6. El código es compatible con 2022.3 LTS.
- **Target**: PC (Windows, Mando / Teclado + Ratón)
- **Render**: resolución nativa, MSAA 4×, Forward+ con luces por píxel, sin post-procesado ni downscaling.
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
- Panel de controles abajo a la izquierda (F1 / SHARE lo oculta). Los prompts ("△ Arrodillarse") y los menús también usan los glifos del dispositivo activo.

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

Estado frente al canon V3: incrementos **B** (render limpio y Lucidez eliminada) y **C** (cuatro atributos, HUD de tres barras y menú de santuario) hechos. Pendiente: **D** (fábulas P00–P09 y Atrio).

- **Combate** con compromiso de animación: estamina, poise (romperla aturde), parry (ventana corta; deja al enemigo vulnerable a un crítico x2), ataque ligero (combo) y pesado, esquiva con i-frames / paso atrás, correr, **curación comprometida** (lenta, interrumpible, el frasco se gasta igual), fijado de objetivo.
- **Progresión de cuatro atributos** (únicos, canon V3): **Vida** (+10 HP), **Fuerza** (+3 % de daño físico de todas las armas), **Resistencia** (+5 estamina) y **Magia** (+5 maná y +3 % de potencia mágica). Valores a nivel 1: 100 HP, 100 estamina y 60 maná. Nivel = 1 + puntos comprados; el siguiente punto cuesta 100 + 50 × puntos ya comprados en Ecos, igual para los cuatro. Las cifras viven en `Resources/ProgressionBalance.asset`; los máximos se calculan, no se guardan.
- **HUD**: arriba a la izquierda, exactamente tres barras (Vida roja, Estamina verde, Maná azul) que se alargan al subir su atributo; debajo, los frascos.
- **Santuarios del Silencio**: al arrodillarte se abre *Descansar | Mejorar atributos | Equipamiento y hechizos | Viajar | Regresar al Atrio | Salir*.
  - *Descansar* restaura los tres recursos y los frascos, guarda y hace reaparecer a los enemigos.
  - *Mejorar atributos* muestra nivel, Ecos, el coste del siguiente punto y las cuatro filas con el valor anterior → nuevo. Cada compra pide confirmación, debita Ecos y guarda.
  - *Equipamiento*, *Viajar* y *Regresar al Atrio* aparecen atenuados: no tienen sistema detrás hasta el incremento D.
  - El santuario ya no ofrece *Avivar el frasco*, que no está en el canon.
- **Gúmer, el boticario** (duende de `duende.glb`): tiene su caseta contra la muralla sur del Patio, a la derecha de la entrada. Con △/E abres su tienda de pociones, que se pagan con Ecos: *Poción de Ámbar* (rellena un frasco, 60) y *Brebaje Turbio* (vida y estamina al máximo, 90). Te saluda al acercarte, te sigue con la mirada y gesticula al hablar.
- **Muerte**: los Ecos quedan en el suelo (recuperables una vez), reapareces en el último santuario.
- **Atajos** (verjas que sólo se abren desde un lado, se guardan), **reliquias** con Ecos y lore, **IA** con vista/oído, persecución, ataques telegrafiados y correa. Las estatuas giran la cabeza al acercarte y les arden los ojos de cerca.
- **Guardado** versionado (v3): escritura atómica con copia `.bak`. Una partida antigua se respalda como `.vN.bak` antes de migrarla:
  - v1 → v2: se quita la Lucidez (no era comprable, así que no hay Ecos que devolver);
  - v2 → v3: los Ecos pasan a `PlayerProgression` y los cuatro rangos empiezan en 0 (no había puntos que trasladar).

  `PlayerProgression` guarda nivel, rangos, Ecos y los recursos actuales (vida, estamina y maná viajan entre escenas).

**Dirección artística** (N64 / CGI 90 liso, según el canon y `Docs/ArtReferences/`): materiales `URP/Simple Lit` (Blinn-Phong) con especular suave y sin normal maps. Texturas pequeñas (64–128 px las del mundo, 256 px las de los modelos) con filtrado **trilineal** y mipmaps, nunca Point. Noche saturada:
- cielo pintado (`HollowFable/Sky`) cobalto/violeta con nubes y luna;
- niebla lineal coloreada y ambiente en degradado (`SceneAtmosphere`);
- luz de luna direccional;
- luces puntuales cálidas con parpadeo (`LightFlicker`) en braseros, antorchas, santuario, farol y grieta, más destellos aditivos (`HollowFable/Glow`);
- sombras "blob" de borde suave.

Los personajes usan normales suavizadas. La UI conserva los glifos de píxel en sus marcos. Audio sintetizado (22 kHz) con un dron nocturno.

**Escenas**: `Bootstrap` (título: Continuar / Nueva partida / Salir), `PrototypeArena` (Patio de las Voces: santuario, verja-atajo, plaza con pilares y braseros, charca violeta, reliquia, grieta), `SilentChapel` (Capilla Silenciosa: bancos, antorchas, altar, estatua gigante, cripta secreta sólo accesible por la grieta, con su propio atajo de vuelta).

## Arquitectura (`Assets/HollowFable/`)

```
Art/          Shaders (Sky, Glow, BlobShadow), Textures, Materials, Meshes (generados)
Prefabs/      Jugador, Huecos, Santuario, CasetaMercader, Estatua, Reliquia, Verja, Grieta, Puerta, Brasero…
Scenes/       Bootstrap, PrototypeArena, SilentChapel
ScriptableObjects/Weapons/   EspadaHueca, GarraHueca, GarraDesfigurada (datos separados de la lógica)
Settings/     URP asset + renderer
Editor/       HollowFableBuilder (genera todo), RetroAssetKit (texturas, materiales, mallas), SegmentedModel (modelos importados)
Scripts/
  Core/       Servicios persistentes (GameSession, SaveService, AudioService, SceneTransition,
              ServiceBootstrap), Input (InputRouter, InputDeviceTracker, ControlGlyphs),
              Retro (SceneAtmosphere, LightFlicker, BlobShadow, paleta), CharacterRig/Motor
  Player/     PlayerController, PlayerStates (máquina de estados), PlayerCamera, PlayerInteractor
  Combat/     Damageable (vida/poise), Stamina, Mana, Hitbox, WeaponData
  Progression/ PlayerProgression, PlayerProgressionService, ProgressionBalance
  AI/         EnemyBrain, Perception
  World/      Merchant, Shrine, Relic, ShortcutGate, SceneDoor, WatchingStatue, EchoRemnant, SpawnPoint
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
- reduce la textura a 256 px;
- calcula normales suaves (las caras a más de 55° entre sí conservan la arista);
- los trocea por articulaciones (cabeza, brazos, piernas y torso) para que se animen con `CharacterRig`, igual que los modelos de N64.

El resultado, `*.hfmodel.json`, lo lee el builder. Si cambias un modelo, vuelve a convertirlo y reconstruye:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python ArtSource\convert_model.py -- ArtSource\caballero.glb ArtSource\caballero.hfmodel.json Assets\HollowFable\Art\Textures\T_Caballero.png knight 3200 256 1.85
```

(Para el duende cambia a `duende.glb`, `duende.hfmodel.json`, `T_Duende.png`, `goblin 2200 256 1.2`). El GLB no trae espada: la del caballero se genera por código y va en su mano derecha. Si falta el JSON, el builder usa el caballero procedural de antes.

## Prueba visual automática

```powershell
& ".\Builds\Windows\TheHollowFable.exe" -hfCapture "$env:TEMP\hf_capturas" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Recorre título, arena, prompt y menú del santuario, la pantalla de atributos, la caseta y la tienda del boticario (con primeros planos del duende y del caballero), la iluminación nocturna de la plaza, la grieta y los braseros, y la capilla; guarda 16 capturas y un `log.txt` (errores, dispositivos, input detectado y el **QA de progresión**: base, efecto y coste de cada atributo, compra fallida sin gasto, y guardado/carga de rangos; un fallo cuenta como error) y se cierra. Usa un guardado temporal en esa carpeta.
