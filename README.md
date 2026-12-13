# THE HOLLOW FABLE — Desarrollo con Claude Code

> **¿Vas a colaborar o eres una IA?** Lee primero [AGENTS.md](AGENTS.md) (reglas obligatorias) y [Docs/COLABORAR.md](Docs/COLABORAR.md) (cómo empezar).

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
2. Abrir `Assets/HollowFable/Scenes/MainMenu.unity` (menú principal) o directamente `PrototypeArena.unity`, y darle a Play.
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
| Esquivar (tocar) / Correr (mantener) | Shift     | Círculo          |
| Saltar (fase D)            | Espacio             | ✕                |
| Ataque ligero              | Clic izquierdo      | R1               |
| Ataque pesado              | Clic derecho        | R2               |
| Parry (con escudo)         | Q                   | L1               |
| Hechizo · arte · sinergia  | F                   | L2               |
| Arma derecha / mano izquierda / una o dos manos | → / ← / ↑ | Cruceta → / ← / ↑ |
| Curarse (frasco)           | R                   | Cuadrado         |
| Interactuar                | E                   | Triángulo        |
| Fijar objetivo             | Botón central       | R3               |
| Mostrar/ocultar controles  | F1                  | SHARE            |
| Menús: elegir / volver     | Intro, Espacio / Esc| ✕ / Círculo      |

## Qué hay implementado

Estado frente al canon V3: incrementos **B** (render limpio y Lucidez eliminada), **C** (cuatro atributos, HUD de tres barras y menú de santuario) y **D** (fábulas P00–P09, P00 jugable de principio a fin y Atrio en greybox) hechos.

- **Combate** con compromiso de animación: estamina, poise (romperla aturde), parry (ventana corta; deja al enemigo vulnerable a un crítico x2), ataque ligero (combo) y pesado, esquiva con i-frames / paso atrás, correr, **curación comprometida** (lenta, interrumpible, el frasco se gasta igual), fijado de objetivo.
- **Progresión de cuatro atributos** (únicos, canon V3): **Vida** (+10 HP), **Fuerza** (+3 % de daño físico de todas las armas), **Resistencia** (+5 estamina) y **Magia** (+5 maná y +3 % de potencia mágica). Valores a nivel 1: 100 HP, 100 estamina y 60 maná. Nivel = 1 + puntos comprados; el siguiente punto cuesta 100 + 50 × puntos ya comprados en Ecos, igual para los cuatro. Las cifras viven en `Resources/ProgressionBalance.asset`; los máximos se calculan, no se guardan.
- **HUD**: arriba a la izquierda, exactamente tres barras (Vida roja, Estamina verde, Maná azul) que se alargan al subir su atributo; debajo, los frascos.
- **Santuarios del Silencio**: al arrodillarte se abre *Descansar | Mejorar atributos | Equipamiento y hechizos | Viajar | Regresar al Atrio | Salir*.
  - *Descansar* restaura los tres recursos y los frascos, guarda y hace reaparecer a los enemigos.
  - *Mejorar atributos* muestra nivel, Ecos, el coste del siguiente punto y las cuatro filas con el valor anterior → nuevo. Cada compra pide confirmación, debita Ecos y guarda.
  - *Viajar* lleva a los santuarios ya tocados de la misma fábula; *Regresar al Atrio* se activa cuando el Atrio está desbloqueado y te deja frente al cuadro de la fábula en la que estabas.
  - *Equipamiento y hechizos* sigue atenuado: aún no hay sistema detrás.
  - El santuario ya no ofrece *Avivar el frasco*, que no está en el canon.
- **Gúmer, el boticario** (duende de `duende.glb`): tiene su caseta contra la muralla sur del Patio, a la derecha de la entrada. Con △/E abres su tienda de pociones, que se pagan con Ecos: *Poción de Ámbar* (rellena un frasco, 60) y *Brebaje Turbio* (vida y estamina al máximo, 90). Te saluda al acercarte, te sigue con la mirada y gesticula al hablar.
- **Fábulas P00 → P09** (canon V3, Parte IV): cada cuadro es un `FableDefinition` (`ScriptableObjects/Fables/P00…P09`, catálogo en `Resources/FableCatalog.asset`) y su progreso vive en `FableRuntimeState`. `FableProgressionService` es la única puerta:
  - P00 está abierto desde el principio; P01 pide P00 reparado y el Atrio desbloqueado; cada fábula siguiente pide la anterior reparada.
  - Vencer al jefe (`bossResolved`), cumplir la conclusión (`conclusionActed`) y la reparación confirmada (`resolutionCommitted`) son tres estados separados que se guardan cada uno al momento. Solo el último abre el cuadro siguiente.
  - `FableSceneGuard` impide entrar en la escena de un cuadro sellado (te devuelve al Atrio, o al Patio si aún no lo tienes).
- **P00 · Capilla del Silencio** (Patio + Capilla): el **Sacristán Ciego** (4,2 m, campana por arma, vista casi nula y oído fino) espera en la nave. Al caer dice «¿Ya... es la última?», deja su campana en el suelo y no vuelve a aparecer. Luego, la **campana funeraria** junto al altar abre un pasaje tras el ábside hacia un marco en la cripta. Cruzarlo confirma la reparación, desbloquea el Atrio y te lleva allí. El códice del atril da la pista.
- **El Atrio de las Fábulas** (greybox): galería de mármol con los diez cuadros (SELLADO con cortina y lazo, ABIERTO, EN CURSO o REPARADO con sello de cera), la Mesa de los Márgenes con el libro, Maevra (cuatro líneas de bienvenida la primera vez) y un santuario. Cruzar un lienzo lo hace ondular unos 0,7 s con sonido de pincel.
- **P01 · Valle de las Campanas** (fragmento): camino, torres de campanas, casas, dos Huecos, santuario y el umbral de retorno al Atrio. La Torre Real está cerrada con un cartel de fin de fragmento: sin el Rey de los Peregrinos, P01 no se puede reparar y P02 sigue sellado.
- **Ojos en el cielo del Patio**: ocho ojos enormes (iris violeta, ámbar y cian) flotan sobre las murallas. Te siguen con la mirada con algo de retraso, hacen sacádicas, parpadean y dilatan la pupila. Son solo ambientación: no cambian nada del juego.
- **Muerte**: los Ecos quedan en el suelo (recuperables una vez), reapareces en el último santuario.
- **Atajos** (verjas que sólo se abren desde un lado, se guardan), **reliquias** con Ecos y lore, **IA** con vista/oído, persecución, ataques telegrafiados y correa. Las estatuas giran la cabeza al acercarte y les arden los ojos de cerca.
- **Guardado** versionado (v4): escritura atómica con copia `.bak`. Una partida antigua se respalda como `.vN.bak` antes de migrarla:
  - v1 → v2: se quita la Lucidez (no era comprable, así que no hay Ecos que devolver);
  - v2 → v3: los Ecos pasan a `PlayerProgression` y los cuatro rangos empiezan en 0 (no había puntos que trasladar);
  - v3 → v4: se añaden `hubUnlocked`, `fables` y `bosses` vacíos (la partida sigue en P00).

  `PlayerProgression` guarda nivel, rangos, Ecos y los recursos actuales (vida, estamina y maná viajan entre escenas).

**Dirección artística** (N64 / CGI 90 liso, según el canon y `Docs/ArtReferences/`): materiales `URP/Simple Lit` (Blinn-Phong) con especular suave y sin normal maps. Texturas pequeñas (64–128 px las del mundo, 256 px las de los modelos) con filtrado **trilineal** y mipmaps, nunca Point. Noche saturada:
- un **perfil de atmósfera** por escena (`AtmosphereProfile`, assets en `ScriptableObjects/Atmosfera/`: Titulo, Patio, Capilla, Atrio, Valle) con los colores medidos en las referencias: cielo, niebla, ambiente en tres tonos, luna, fuego, contorno y sonido de la zona. `SceneAtmosphere` lo aplica;
- cielo pintado procedural (`HollowFable/Sky`, sin texturas): degradado índigo/cobalto, nubes en remolino con interior iluminado y borde lavanda hacia la luna, acentos cobalto, nebulosa, estrellas que titilan (algunas con destello en cruz) y luna con cráteres y halo;
- luz de luna direccional fría y luces puntuales cálidas (#F08440) con parpadeo (`LightFlicker`) que bañan muro y suelo, más destellos aditivos (`HollowFable/Glow`);
- el Desnombrado se separa del fondo con una luz de contorno fría (`RimLight`) que solo toca su capa de render, y la rendija en V del yelmo brilla por emisión;
- sombras "blob" de borde suave.
- texturas pintadas por código a 128 px (Pase 2): piedra en ladrillo cobalto/índigo moteada de verde y magenta con borde superior iluminado; damero de losas hueso/gris con musgo en manchas (Patio, Capilla, título); damero negro/cobalto (Atrio); adoquín redondeado (caminos); musgo; teja de escama verde azulado (`RoofTeal`) y pizarra (`RoofSlate`); rosetón de vidriera rojo y azul emisivo;
- arquitectura de las referencias: torres con tejado cónico y ventanas encendidas, fachada con rosetón sobre la puerta norte del Patio, rosetón en el ábside de la Capilla, antorchas de pared con crepitar 3D, musgo, árboles secos y cadenas; casitas de piedra con pizarra y ventanas cálidas en el Valle.

**Menú principal** (Pase 5): escena `MainMenu` (sustituye a `Bootstrap`) construida en tiempo real: nave de catedral sin techo abierta al cielo cobalto, damero, rosetones con haces de luz, antorchas y braseros, la campana inmóvil en el arco apuntado y el Desnombrado de espaldas en el umbral frente a la luna y las torres. Cámara con deriva lenta (desactivable en Opciones: «Cámara del menú en movimiento»), título en serif dorada del sistema (Georgia/Palatino/Times) con el subtítulo «Un mundo que olvidó cómo terminar», menú Nueva partida / Continuar (deshabilitado sin partida) / Cargar partida / Opciones / Créditos / Salir, tema musical sintetizado de 32 s (`LoopSfx.MenuMusic`), fundido de entrada y salida con la música apagándose. La prueba automática añade `01b`–`01f` y seis comprobaciones QA.

**Interfaz** (Pase 4): tema común `UITheme` con panel 9-slice de oro envejecido `#BA9355` (filete claro, relieve y rombos en las esquinas) sobre fondo `#15131C` → `#08070B`, usado en santuario, tienda, controles, prompts, Ecos, pausa y título. Barras del HUD con los tonos del canon: vida `#861F32`, estamina `#35603C`, maná `#192D8E`, con remates dorados. **Pausa** con OPTIONS / Esc (`PauseMenu`): Reanudar, Opciones y Volver al título; detiene el tiempo. **Opciones** (`OptionsPanel`, también desde el título): idioma, temblor de cámara y volumen general, música, ambiente y efectos, guardados en PlayerPrefs. **Idioma**: español por defecto e inglés completo (`Loc`, tabla en `Resources/Localization/en.txt`, «español || inglés» por línea); la muerte muestra «TU FÁBULA AÚN NO HA TERMINADO» / «YOUR TALE IS NOT YET ENDED». La prueba automática añade `35_ui_pausa`, `36_ui_opciones_en`, `37_ui_santuario_en`, `38_ui_muerte_en` y cinco comprobaciones QA.

**Efectos y sensación de golpe** (Pase 3): partículas aditivas lisas configuradas por código (`VfxService`, shader `HollowFable/Particle`, materiales en `Resources/Vfx`). Impacto con chispas, icor violeta, destello y luz breve; parry con anillo de estrellas del color del visor; motas verde-doradas al curarse; ceniza y motas al morir un enemigo; polvo al esquivar. Cada fuego tiene llama animada y brasas (`AmbientVfx`), y el título, el Patio, la Capilla y el Atrio tienen polvo de estrellas que titila. **Hitstop** (`HitStop`, tiempo real): 35 ms golpe ligero, 55 ms pesado, 50 ms parry, 30 ms al recibir. **Temblor de cámara** desactivable desde el título («Temblor de cámara: Sí/No», `GameSettings`, PlayerPrefs). La prueba automática añade `32_vfx_impacto`, `33_vfx_parry`, `34_vfx_curar` y tres comprobaciones QA.

**Escala**: el Desnombrado mide 2,12 m (canon V3): el modelo de 1,85 m va en un nodo `Escala` intermedio (el avatar humanoide se construye sin escalar), con CharacterController, hitbox, contorno y cámara (altura 1,8, distancia 5,1) a juego.

Los personajes usan normales suavizadas. La UI conserva los glifos de píxel en sus marcos.

**Audio** (sintetizado a 22 kHz, sin assets): mezclador `Resources/Audio/HF_Mixer` creado por el builder (`AudioMixerBuilder`, por reflexión sobre la API interna del editor) con grupos Master → Music, Ambience, SFX y UI, volúmenes expuestos `VolMaster/VolMusic/VolAmbience/VolSFX/VolUI` y snapshots Exterior, Interior y Atrio. Capas en bucle (`AmbientLoops`): dron (Music) y viento (Ambience); fuego en cada brasero y agua en la charca como fuentes 3D (`AmbientEmitter`). Reverberación de piedra (`AudioReverbZone` que sigue al oyente) en la Capilla y el Atrio. Si el mezclador no se pudiera crear, el builder lo avisa y el audio sale sin grupos.

**Escenas**: `MainMenu` (menú principal en 3D: Nueva partida / Continuar / Cargar partida / Opciones / Créditos / Salir), `PrototypeArena` (Patio de las Voces: santuario, verja-atajo, plaza con pilares y braseros, charca violeta, reliquia, grieta), `SilentChapel` (Capilla Silenciosa: bancos, antorchas, altar, estatua gigante, el Sacristán, la campana funeraria, el pasaje y una cripta con el marco de salida y su propio atajo de vuelta), `AtrioDeLasFabulas` y `ValleDeLasCampanas`.

## Arquitectura (`Assets/HollowFable/`)

```
Art/          Shaders (Sky, Glow, SkyEye, Painting, BlobShadow), Textures, Materials, Meshes (generados)
Prefabs/      Jugador, Huecos, Santuario, CasetaMercader, Estatua, Reliquia, Verja, Grieta, Puerta, Brasero…
Scenes/       MainMenu, PrototypeArena, SilentChapel, AtrioDeLasFabulas, ValleDeLasCampanas
ScriptableObjects/Weapons/   EspadaHueca, GarraHueca, GarraDesfigurada, CampanaDelSacristan (datos separados de la lógica)
ScriptableObjects/Fables/    P00…P09 (FableDefinition)
Settings/     URP asset + renderer
Editor/       HollowFableBuilder (+ .Fables: fábulas, Atrio, Valle, jefe, ojos; genera todo), RetroAssetKit (texturas, materiales, mallas), SkinnedModel (personajes con esqueleto)
Scripts/
  Core/       CharacterRig (animación procedural), SpringChains (capa, orejas),
              Servicios persistentes (GameSession, SaveService, AudioService, SceneTransition,
              ServiceBootstrap), Input (InputRouter, InputDeviceTracker, ControlGlyphs),
              Retro (SceneAtmosphere, LightFlicker, BlobShadow, paleta), CharacterRig/Motor
  Player/     PlayerController, PlayerStates (máquina de estados), PlayerCamera, PlayerInteractor
  Combat/     Damageable (vida/poise), Stamina, Mana, Hitbox, WeaponData
  Progression/ PlayerProgression, PlayerProgressionService, ProgressionBalance
  Fables/     FableDefinition, FableCatalog, FableRuntimeState, FableProgressionService
  AI/         EnemyBrain, Perception
  World/      Merchant, Shrine, Relic, ShortcutGate, SceneDoor, WatchingStatue, EchoRemnant, SpawnPoint,
              FramePortal, FableBell, BossEncounter, FableSceneGuard, AtriumIntro, SkyEyes, Inscription
  UI/         PlayerHUD, ControlsHUD, ShrineMenu, ShopMenu, MenuState, TitleScreen, HUDMessages, RetroGUI
```

Los servicios se crean solos al arrancar (`ServiceBootstrap`), así que cualquier escena funciona como punto de entrada.

Para prompts de texto con el botón correcto:

```csharp
string boton = ControlGlyphs.NameFor(InputRouter.Interact, InputDeviceTracker.Current); // "Triángulo" o "E"
```

Para añadir una acción: créala en `InputRouter.cs` con un binding por grupo y añade una fila en `ControlsHUD.Rows`. El glifo PS4 sale solo del binding (`buttonEast` → Círculo, `rightTrigger` → R2…).

## Modelos importados (`ArtSource/`)

**El Desnombrado (protagonista)** viene ya riggeado y animado a mano: `ArtSource/desnombrado_rig.blend` (copia de `Downloads/Desnombrado_Game.blend`), 2,12 m con cuernos, cuerpo de piezas rígidas con atlas de obsidiana y manto de terciopelo de una cara con tres cadenas de cinco huesos. `export_desnombrado.py` lo pasa al juego:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b ArtSource\desnombrado_rig.blend --python ArtSource\export_desnombrado.py
```

- Renombra los huesos a la convención del juego (`LowerArm` → `Forearm`, `UpperLeg`/`LowerLeg` → `Thigh`/`Shin`, `CapeNN.R/C/L` → `Cape0..2_N`), quita `Root` y añade puntas de pie (`Toe.L/R`, sin peso) para que el avatar sepa hacia dónde mira el pie. `UpperChest`, los hombros y las puntas se mapean en el avatar Humanoid.
- Dos mallas: `Cuerpo` (con las hombreras) y `Capa` (el terciopelo, pintado por las dos caras).
- Tomas hechas a mano (**desactivadas** a petición del usuario: el protagonista usa la locomoción original de Mixamo; `HumanoidClips` deja `handClips` a null). El exportador hornea `Idle`, `Walk`, `Run`, `Air` y `Land` (30 fps, in situ, con el manto animado) en `Art/Animations/Desnombrado_Clips.json`, con una autocomprobación de cinemática directa contra Blender (error < 2 mm o falla). `ClipRig` las pone encima de Mixamo en reposo, al ir hacia delante, al caer (más de 0,15 s sin suelo) y al aterrizar (no bloquea el control). Ataques, esquiva, parry, curación, impacto, muerte y la marcha atrás o lateral siguen con Mixamo. Mientras pesan las tomas, la física del manto (`SpringChains`) se apaga. La cadencia sigue a la velocidad; `walkReference` y `runReference` en `ClipRig` (0 = lo medido en Blender: 0,82 y 2,38 m/s) calibran el resbale de los pies, con tope `maxCadence`. `JumpStart` no se usa: el juego no tiene salto.
- Texturas: `T_Caballero.png` (atlas a 1024), `T_CaballeroCapa.png` y `T_Caballero_Emision.png`, una máscara con solo la rendija en V del yelmo, que brilla por emisión (ya no hay visor procedural).

`caballero.glb` (el protagonista anterior) y `duende.glb` (el boticario) vienen de `Desktop/juego rpg`. En `ArtSource/` hay una copia de cada uno, y `rig_characters.py` (Blender 5.3) los prepara para el juego (hoy solo se usa el duende):

- **Limpieza**: suelda las costuras UV (el GLB venía partido en más de 400 trozos) para que la malla sea continua y no se abra al deformarse.
- **Capa separada** del caballero: la detecta como lámina fina por detrás y a los lados, la corta y cierra los huecos de los dos lados. Cuerpo y capa son mallas distintas.
- **Optimización**: reduce cada malla con simetría (caballero: 4.200 triángulos de cuerpo y 1.100 de capa; duende: 4.200) y la exporta indexada. Textura a 256 px y normales suaves (las caras a más de 55° entre sí conservan la arista).
- **Esqueleto** (`Hips`, `Spine`, `Chest`, `Neck`, `Head`, y para cada lado `UpperArm`, `Forearm`, `Hand`, `Thigh`, `Shin` y `Foot`). El caballero tiene además cinco tiras de tres huesos para la capa y el duende dos huesos por oreja. Los pesos del cuerpo salen del calor de Blender, suavizados y limitados a 4 huesos por vértice. Los de la capa se reparten por tiras: rígida en el cuello, cada vez más suelta hacia el bajo.

Por cada personaje deja `<nombre>_rig.blend`, la fuente editable con malla, Armature y grupos de vértices, y `<nombre>.hfskin.json`, que lee el builder (`Editor/SkinnedModel.cs`) para crear la malla con piel y los huesos. Si cambias un modelo o un hueso, vuelve a ejecutarlo y reconstruye. Con `--debug <carpeta>` deja renders de las articulaciones y de una pose de prueba:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python ArtSource\rig_characters.py -- todos
```

**Animaciones de captura (jugador)**: el caballero se mueve con clips de Mixamo copiados a `Art/Animations/Mixamo/` con nombres en castellano:
- Del *Sword And Shield Pack* (`Downloads/Sword and Shield Pack.zip`), estilo espada de una mano: `Reposo`, `Andar`, `Correr`, `AndarAtras`, `CorrerAtras`, `LateralIzq`, `LateralDer` (y su versión corriendo), `Tajo1` (slash, tajo horizontal), `Tajo2` (slash 3, tajo amplio en diagonal), `Tajo3` (attack 3, estocada con zancada), `TajoPesado` (slash 4, de arriba abajo), `Parry` (block), `Curar` (casting 2), `Impacto` y `Muerte`.
- De `Downloads/SOULS`: `Voltereta` y `PasoAtras`.
- Descargados aparte: `Reposo` (Idle, de pie relajado) y `ReposoDesdeGuardia` (Action Idle To Standing Idle). Este último suena cada vez que el caballero se para tras moverse o actuar, y enlaza con el reposo.

`Editor/HumanoidClips.cs` los importa como Humanoid. Todos copian el avatar de `XBot.fbx` (el personaje del pack, en pose T): casi todos los clips vienen sin malla y Unity tomaría su primer fotograma como pose de referencia, lo que torsionaba la espinilla izquierda unos 45° al correr (el pie se veía torcido) y giraba la cabeza. La orientación y la altura van horneadas en la pose, para que el cuerpo baje al rodar o caer. El avance no se hornea: se descarta, así cada clip va en el sitio y el desplazamiento lo pone el controlador. También crea `Caballero_Avatar.asset`, un avatar Humanoid para el esqueleto de Blender cuya pose T sale de girar brazos y piernas hasta su eje ideal.

En juego, `ClipRig` reproduce los clips con un PlayableGraph y lee el mismo contrato que `CharacterRig` (Pose, PoseT, Heavy, Mirror), así que los estados del jugador no cambian:
- **Locomoción**: mezcla reposo, andar y correr en ocho direcciones según la velocidad local real del personaje, con fase común y velocidad de reproducción ajustada para que los pies no patinen. `ClipRig` mide el desvío medio de la cabeza respecto a la marcha y lo quita repartido entre cuello y cabeza (con el avatar de origen correcto ya es de 1–2°).
- **Acciones**: cada pose recorre un tramo de su clip. En los tajos, la carga, el golpe y la recuperación caen en los tramos medidos del clip, así el impacto coincide con la ventana activa del ataque. El ataque ligero encadena un **combo de tres golpes** (`CharacterRig.Combo`): tajo horizontal, tajo en diagonal y una estocada de remate con más carga, zancada (×1,8), alcance y daño (×1,35). Tras el remate vuelve a empezar.

Los enemigos siguen con `CharacterRig`. La captura automática guarda las hojas de estudio `29_hoja_locomocion`, `30_hoja_ataques` (los tres golpes del combo y el pesado) y `31_hoja_acciones`, con cada clip en cuatro momentos, y `22b_hoja_pies` con primeros planos de los pies al correr. También mide la torsión de las espinillas y el giro de cada pie apoyado (QA «pies rectos al correr»).

**Movimiento procedural** (enemigos, o el caballero sin avatar): `CharacterRig` mueve los huesos de forma procedural, con poses de combate y locomoción. Al andar y correr, las rodillas se doblan en la fase de vuelo y los pies compensan para apoyar planos. Los codos van algo flexionados, hombros y cadera giran en sentido contrario, hay balanceo de peso y la cabeza se estabiliza. En reposo, el personaje respira y cambia el peso de pierna. La velocidad se suaviza para que el paso no salte al arrancar o frenar.

`SpringChains` añade el movimiento secundario: la capa tiene inercia y gravedad, choca con cadera, piernas y antebrazos y aletea un poco; las orejas del duende se mecen. El duende además respira, sigue al jugador con cuello y cabeza, tamborilea en el mostrador y gesticula con todo el brazo al hablar. El GLB no trae espada: la del caballero se genera por código y va en el hueso de su mano derecha. Si falta el JSON, el builder usa el caballero procedural de antes.

## Prueba visual automática

```powershell
& ".\Builds\Windows\TheHollowFable.exe" -hfCapture "$env:TEMP\hf_capturas" -screen-width 1280 -screen-height 720 -screen-fullscreen 0
```

Recorre título, arena, prompt y menú del santuario, la pantalla de atributos, la caseta y la tienda del boticario (con primeros planos del duende y del caballero), la iluminación nocturna de la plaza, la grieta y los braseros, los ojos del cielo, la capilla y después **P00 completo**: jefe, campana, pasaje, marco de salida, Atrio, cuadro sellado, entrada y vuelta de P01, y revisita de la Capilla. Guarda 39 capturas (entre ellas un estudio de animación del caballero: andar y correr de lado, de frente y de espaldas, frenada con la capa, reposo, carga, golpe y voltereta) y un `log.txt` con errores, dispositivos, input detectado, el **QA de progresión** (base, efecto y coste de cada atributo, compra fallida sin gasto, guardado y carga de rangos) y el **QA de fábulas** (25 comprobaciones de orden, bloqueos, separación jefe/reparación, Atrio, acceso directo bloqueado y sellos sin duplicar). Un fallo cuenta como error. Después se cierra. Usa un guardado temporal en esa carpeta.
