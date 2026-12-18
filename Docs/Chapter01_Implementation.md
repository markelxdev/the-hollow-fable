# Capítulo I (P00 → Atrio → P01 → Atrio): implementación

Fuentes: `Docs/THE_HOLLOW_FABLE_V3.txt` (canon), `Docs/Chapter01/THE_HOLLOW_FABLE_Prompt_P00_P01_Claude_Code.txt` (especificación),
`Docs/Chapter01/THE_HOLLOW_FABLE_P00_P01_Layout.json` (contrato espacial) y su visualización `Docs/Chapter01/THE_HOLLOW_FABLE_P00_P01_Planos.pdf`.
La especificación pide ejecutar sus bloques A–H **uno por vez**. Este documento cierra el **bloque A** (auditoría y contrato de estado).

## Bloque A — estado

Hecho en este incremento:
- `FableRuntimeState.presentationShown`: la apertura de un cuadro es un estado propio, separado de estar desbloqueado.
- `FableProgressionService.PendingPresentation` / `MarkPresentationShown`: P02 queda elegible al reparar P01 y se presenta
  **una sola vez**, al llegar a salvo al Atrio (`AtriumIntro.PresentOpenedFrames`). P01 lo sigue presentando el diálogo de Maevra.
- `FramePortal`: el cuadro P02 abierto pero no jugable muestra «Fin del capítulo disponible / End of available chapter»
  y no cruza; se puede seguir explorando P00, P01 y el Atrio.

Pruebas: compilación del proyecto en batch (ver informe de entrega). **Runtime no ejecutado** en este incremento, por petición
expresa: el recorrido `-hfCapture` existente ya comprueba P00 → Atrio → P01 abierto → P02 sellado y no se ha vuelto a lanzar.

## Matriz existente / falta / choque

| Sistema (spec §11) | En el repo | Estado |
|---|---|---|
| GameSession (servicio único de sesión) | `Core/Services/GameSession.cs` | Existe |
| SaveService versionado, atómico (tmp→replace + .bak), migraciones | `Core/Services/SaveService.cs` (v4) | Existe |
| SceneTransition | `Core/Services/SceneTransition.cs` | Existe |
| FableProgression (desbloqueo deducido de reparaciones) | `Fables/FableProgressionService.cs` | Existe; ampliado con la presentación |
| bossResolved / resolutionCommitted / visited | `FableRuntimeState` (`conclusionActed` ≙ rito/cuerda) | Existe |
| presentationShown (P02) | — | **Añadido** |
| discovered / variant / lastSafeSpawn por región | `SaveData.sceneName` + `shrineId` (un único último santuario) | Falta por región |
| Santuarios SANT_* con IDs del JSON | `arena_shrine`, `chapel_shrine`, `atrium_shrine`, `valle_shrine` | **Choque de IDs**: renombrar en el bloque B (los guardados antiguos llevan los nombres viejos: migrar) |
| Gates/flags (C_GATE_BELL, V_BRIDGE_OPEN…) | `SaveData.flags` (lista de strings), `ShortcutGate`, `FableBell` | Existe el mecanismo; faltan los IDs del capítulo |
| Interacción | `World/Interactable.cs`, `PlayerInteractor` | Existe |
| Jefes persistentes | `BossEncounter` + `SaveData.bosses` | Existe (Sacristán, Rey) |
| Depósito de Ecos al morir | `GameSession.OnPlayerDeath` / `EchoRemnant` | Existe |
| HP / estamina / maná, 4 rangos, Ecos | `Combat/*`, `Progression/*` | Existe |
| Escudo como recogida (C_SHIELD) | — | Falta (el escudo está desde el inicio) |
| DialogueResolver, diario, registros (logs) | `Inscription.cs` (texto suelto) | Falta |
| EncounterCoordinator, IA de procesión/campanas | `AI/EnemyBrain`, `Perception` | Parcial |
| NavMesh | paquete `com.unity.ai.navigation` instalado, sin uso | Falta |
| Ascensor, palancas | — | Falta |
| NPC Osric, aldeana, vendedor, pastor, Nym, ovejas | Maevra (texto), mercader duende | Falta |
| Escenas | `SilentChapel`, `AtrioDeLasFabulas`, `ValleDeLasCampanas` (+ `PrototypeArena` dentro de P00) | Existen; geometría **no** sigue el JSON |
| Importador de layout editor-only | — | Falta (bloque B) |
| Tests EditMode/PlayMode | `com.unity.test-framework` instalado; sin asmdef ni tests. QA real = `AutoCapture` (`-hfCapture`) | Choque de forma: se mantiene `AutoCapture` como suite |

Choques de canon a vigilar: `PrototypeArena` forma parte de P00 pero no aparece en el JSON (decidir en B si se
retira o se convierte en C00–C02); escenas con nombres distintos a las rutas sugeridas (se conservan: la spec dice adaptar).

## Bloque B — blockout

`Editor/HollowFableBuilder.Layout.cs` (editor-only), dentro de `BuildAll`:
1. **Valida** el JSON (menú *Hollow Fable ▸ Layout capítulo I ▸ Validar (dry run)*, no toca escenas): IDs únicos de zonas,
   anclas y spawns; enlaces a zonas existentes; anclas en la huella de su zona; spawns y llegadas de portal sobre una zona
   o un enlace. Con errores no genera nada.
2. **Genera** `Scenes/Blockout/{P00_SilentChapel,ATR_Atrium,P01_BellValley}_Blockout.unity` con las coordenadas del JSON
   tal cual (metros, X este, Z norte): losa y muros por zona con hueco donde llega un pasillo; pasillos con barandilla
   fuera de las zonas; rampas ≤30°; torre T0–T3; gates; anclas con su ID (`LevelMarker`), santuarios reales `SANT_*`
   y los 12 spawns seguros. Piedra neutra en juego; colores por rol solo como gizmos del editor.
3. **Recorre** cada enlace y la escalera de la torre sin Play (rayos cada 0,5 m): suelo a su cota, pendiente ≤40° y,
   a 1 m de altura, nada corta el paso salvo el gate declarado. Informe en `Logs/layout_report.txt`.
   Último resultado: **41/41 OK** (40 enlaces + 3 tramos de escalera).

Gates (`FlagGate`: desaparece cuando se cumple su flag; menú contextual *Test: abrir*): C_GATE_BELL, C_GATE_SHORTCUT,
C_BOSS_DEFEATED, C_RITE_DONE, V_GATE_FIELD, V_BRIDGE_OPEN, V_TOWER_GATE, V_BOSS_DEFEATED, V_ROPE_RELEASED,
H_LATER_STAIR, H_LATER_WING (estos dos, siempre cerrados). Los flags semánticos se traducen al estado del repo en un
solo sitio, `FableProgressionService.Flag`: C/V_BOSS_DEFEATED = `bossResolved`, C_RITE_DONE / V_ROPE_RELEASED =
`conclusionActed`; el resto son flags de la partida. Los atajos son de un solo lado porque su palanca está en el lado
lejano. Nieblas C/V_BOSS_FOG = triggers de las anclas. V_TOWER_ASCENT = escalera siempre transitable. Ascensor (`Lift`)
T0 ↔ T3, detenido hasta V_LIFT_OPEN.

**Son las escenas del juego** desde el bloque C: `SilentChapel` (P00), `AtrioDeLasFabulas` y `ValleDeLasCampanas` (P01)
se generan sobre esta geometría. El Patio (`PrototypeArena`) desaparece: P00 empieza en C00. Guardado v5 con migración:
escena del Patio → Capilla, santuarios antiguos → `SANT_C_01` / `SANT_H_00` / `SANT_V_01`, depósito de Ecos movido
junto al primer santuario de su región (no se pierde).

### Desviaciones respecto al JSON
- **Rampas**: el JSON solo da la cota del centro de cada zona. El recorrido va plano a la cota de cada zona y sube o baja
  entre los dos bordes; si ese tramo no da para ≤30°, la rampa entra en la zona más baja y sobresale de su suelo.
  Pasa en C01→C02, V09→V-S4 (14 m de bajada: rampa de ~33° que acaba en el centro de V-S4) y otros desniveles cortos.
- **Torre**: escalera en zigzag en x 241–247 como dice el JSON, pero en la mitad norte (z 201,5–212,5): la entrada
  oeste cruza x≈244 hacia z≈194. Ascensor en x264 **z206** (no z200): la pasarela de T3 sale al este por z=200.
  La palanca V_LIFT_LEVER queda junto al ascensor. T0 apoya en la losa de V08; S3 (V-S3) es el piso T3.
- **V_BRIDGE_LEVER** (120,4,162) está 1 m fuera de la huella de V-S2 (aviso del validador; se conserva).
- **ARRIVAL_P00** (22,0,35) cae en el pasillo H00→H01, no dentro de una zona; el validador lo admite.
- El pasillo H00→H03 roza la esquina de H06: el muro de H06 queda abierto donde lo toca.

Sin comprobar: la cámara en pasillos estrechos y rampas, el ascensor arrastrando al jugador, y las esquinas exteriores
de los pasillos inclinados, donde puede quedar una rendija junto a la barandilla. No hay plano de muerte bajo el mapa.

## Bloque C — P00 jugable

`Editor/HollowFableBuilder.Chapter.cs` coloca el contenido en las anclas del JSON:
- C00 sarcófago y lápida (C_GRAVE); C01 **escudo** recogible (`Relic` C_SHIELD): sin él no hay parry.
- Registros P00-L01 (Claustro) y P00-L02 (Osario).
- C03 **campana menor** (`FlagSwitch`) → C_GATE_BELL abre la reja hacia C06. C04 **palanca** → C_GATE_SHORTCUT, atajo a S1.
- Enemigos (placeholders con los prefabs del Hueco): CAP01 peregrino en C02 y C06, CAP03 acólitos ×2 en C03,
  CAP06 corista en C06 (Hueco desfigurado), CAP05 **élite único** en C05 (`UniqueEnemy`, C_ELITE_DEFEATED, 350 Ecos).
- C07 **Sacristán Ciego** entre cuatro columnas, con **segunda fase** al 50 % de vida (más rápido, más golpes pesados).
  Su derrota abre C07→C08; la campana funeraria de C08 (rito) abre C09 y revela el marco de salida; cruzarlo confirma P00.
- Santuarios SANT_C_01–03 reales; S3 solo es accesible tras la derrota (está detrás de la reja del jefe).
- Ojos del cielo del antiguo Patio, ahora sobre la Capilla.

Atrio mínimo para cerrar el recorrido (el bloque D lo completa): marcos P00 (H01), P01–P03 (galería de la Tierra), P04
(H06, sellado); mesa con el libro, Maevra, santuario SANT_H_00, la caseta del boticario en la forja menor y el registro
ATR-L01. P01: umbral de retorno en V_RETURN_ENTRY y llegada en V00; el resto del Valle es blockout (bloques E/F).

Pruebas ejecutadas (build de Windows + `-hfCapture`): **0 errores, 70 QA OK**. Incluyen el recorrido completo de P00
(escudo, campana menor y reja, atajo desde el lado correcto, élite único, jefe → reja, rito → salida), el Atrio con
llegadas en las coordenadas del JSON, ida y vuelta a P01, revisita sin duplicados, guardar/cargar y la presentación
única de P02 con «Fin del capítulo disponible».

Pendiente del bloque C: fauna (CAP02 polillas, CAP04 velas andantes), tutoriales en C01, diseño propio de los enemigos
CAP03/05/06 (ahora son el Hueco y el Hueco desfigurado), registro de logs leídos y morir antes y después de cada flag
probado a mano.

Protagonista: vuelve a la locomoción original de Mixamo (petición del usuario); las tomas hechas a mano quedan sin usar.

## Bloque D — Atrio

- **Mesa de los Márgenes** (H00): octogonal de 3,4 m de radio con damero y centro violeta, cuatro velas y una quinta
  que se enciende con P01 reparado (`FlagGate` con `showWhenOpen`). Diez asientos irregulares a 4,6 m, sin nombres;
  se omiten los que chocan con el santuario H-S0, Maevra o el paso al libro. *Desviación*: el JSON pide radio 5 m,
  pero H-S0 (40,0,32) y Maevra (49,0,40) quedan a 5,8 y 6,4 m del centro; el radio 5 se cumple contando los asientos.
- **Libro** (`MarginBook`, borde oeste): pestañas Fábulas, Testimonios, Criaturas, Personajes y Preguntas. Solo muestra
  lo visto: estados de los cuadros (P02–P09 sellados sin nombre), registros leídos (`Inscription.record` → flag
  `LOG:<título>`), jefe y élite vencidos, Maevra y Nym si se les conoce, y «¿Quién dio la orden?» tras P01.
- **Maevra** (`Maevra`): se gira a menos de 5 m y dice M01; con Interactuar, tres respuestas silenciosas que llevan a
  M02 (registra K_PORTALS_REAL) y M03, más «¿Mi nombre?» y «¿Qué debo hacer?». Cerrar no encierra a nadie. Antes de
  P01 repite «El cuadro de las campanas…»; al volver con P01 reparado, sus dos líneas de retorno (una vez).
- **Panel de elección** (`ChoiceMenu`): uno solo para diálogo, libro, forja e inspección de cuadros.
- **Forja menor** (H04): yunque sin herrero, +1 por 150 Ecos (daño ×1,1, una sola vez, guardado como WEAPON_+1).
- **Nym** (30,0,15): la caseta del mercader con sus dos líneas; vende las pociones existentes.
- **Patio** (H05): fuente octogonal pequeña y un muñeco que aguanta golpes y no da Ecos.
- **Cuadros**: inspeccionar P01 muestra «Un camino que no llega a su fin.» con Entrar / Apartarse; P02 sellado dice
  «El camino aún no se ha abierto.». Inspeccionar un cuadro también registra K_PORTALS_REAL.
- Primera llegada: solo el título «El Atrio de las Fábulas»; Maevra ya no recita sola.

Pruebas ejecutadas (build de Windows + `-hfCapture`): **0 errores, 92 QA OK**, con Maevra (saludo, cerrar y repetir,
M02, opcionales), las pestañas del libro, la forja, Nym, el muñeco, inspección y cruce de P01, la vela y las líneas de
retorno tras P01.

Omitido a propósito: lanza, catalizador, hechizo de ascua y resina de Nym (el juego no tiene esos sistemas); el escudo
básico de Nym (el escudo de C01 se puede recoger volviendo a P00); materiales de la forja (no hay sistema de
materiales); Osric y P01-FACT (bloques E/F); voz de Maevra; inglés solo para las líneas nuevas que da la especificación.

## Bloque E — Valle, zonas bajas

- **V00**: título «Valle de las Campanas» con el objetivo «La campana que no calla» (una vez); el libro lo lista en
  Preguntas mientras P01 está en curso.
- **NPC con preguntas** (`DialogueNPC`, mismo panel que Maevra; nunca encierran):
  - Osric (V01) junto al mojón de tres marcas: O01, O02/O03 (registran K_OSRIC_ROAD), O04 antes de reparar y
    repetición «Mira hacia la torre…». OSRIC_MET.
  - Aldeana (V02): A01, A02, A03; «He visto una marca igual» solo con la insignia V_TOKEN → A04, V_TOKEN_SHOWN y 60 Ecos
    una sola vez.
  - Pastor de Hueso (V05): PAST01; «Ya recuerdan dónde dormir» con las ovejas reunidas; «Ahora escuchan mejor» tras reparar.
  - Vendedor de la plaza (caseta del mercader) con su línea.
- **Procesión de V03** (`Procession`): ORACIÓN 12 s → AVISO 1,2 s (la campana se balancea y suena) → MARCHA 10 s.
  Empieza al entrar en la zona, con un toque de demostración la primera vez; con P01 reparado se queda en oración.
  Dos peregrinos hostiles en el ciclo y un orante neutral (`EnemyBrain.passive`: no caza hasta que le pegan).
- **Campanas locales** (`LocalBell`, repetibles con enfriamiento):
  - V_FIELD_BELL fuerza 6 s de oración y abre la reja de los campos para siempre (V_GATE_FIELD).
  - V_LOCAL_BELL (V04) atrae al peregrino a (175,4,148) y retira la serpiente a su nido 8 s.
  - La campana pastoral llama a las ovejas.
  La reacción va en `EnemyBrain.Hold(segundos, destino)`: el golpe en curso termina antes de obedecer.
- **Ovejas** (`Sheep`): caminan al cercado al oír la campana; cada llegada guarda su ID (no cuenta dos veces); con
  las tres, 100 Ecos y SHEEP_REUNITED una sola vez.
- **V04**: Campanero sin Cuello (130/85), peregrino (85/50) y serpiente (170/110) por sectores; cofre con «escama
  sonora» (120 Ecos, persistente).
- **V-S2**: molino de aspas quietas y la palanca que baja el puente V06 (V_BRIDGE_OPEN).
- **V13**: tablilla P01-L03. **V07**: las dos viudas (125/90).
- Insignia de madera V_TOKEN en (137,3,108).

Pruebas ejecutadas (build de Windows + `-hfCapture`): **0 errores, 119 QA OK**, incluidos Osric, la insignia y la
aldeana, el ciclo de la procesión con la campanilla, la campana de campo, las ovejas (premio único), el puente y que
el recorrido no mata al jugador. WalkCheck 41/41.

Omitido o simplificado:
- Enemigos con modelos provisionales (Hueco, Hueco desfigurado); la serpiente es un Hueco desfigurado aplanado y las
  viudas no vuelan.
- Sin arrodillarse visible: en oración se quedan quietos.
- Sin coordinador de atacantes, cono de visión ni investigación.
- Pastor sin defensa si se le ataca. Sin mula VAL05, casas accesibles, cintas ni lana.
- Stock del vendedor = pociones existentes. Escama y material como Ecos.
- Las ovejas atraviesan la cerca (sin colisión) y caminan en línea recta.

## Bloque F — Valle alto, Rey y cuerda

- **Torre**:
  - T0: peregrino, campanero y el cartel «La plataforma se gobierna desde arriba».
  - T1: relieve de la corona, P01-L01 «Orden de la corona» (al leerlo, el hecho queda en el libro), P01-L02 y un orante neutral.
  - T2: campanero y la campana que abre la pasarela para siempre (V_TOWER_GATE, «La pasarela se ha abierto»).
  - T3: palanca del ascensor (V_LIFT_OPEN), movida a (259,26,203.5) para no tapar la salida de la pasarela por z = 200.
- **Rey de los Peregrinos** (prefab de bloques provisional, 4,8 m; corona con campanitas, bastón, ropas triangulares):
  - 1200 PV, 900 Ecos, postura 145; bastón (KING_STAFF 29) y barrido (KING_SWEEP 34).
  - Segunda fase al 50 % (más rápido, más golpes pesados).
  - `KingRite` (KING_CALL): 1,5 s de aviso (2,5 s en fase 2) y luego hasta 2 peregrinos convocados en los marcadores.
    Máximo 4 por intento, sin Ecos, enfriamiento 22 s.
  - BELL_A/BELL_B (`KingBell`, 14 s de espera compartida) cancelan la llamada y tambalean al Rey 1,8 s.
    Fuera de la llamada solo suenan.
  - Al caer, se retiran los convocados y se abre el paso a la cuerda (V_BOSS_DEFEATED). P01 sigue sin reparar.
- **Cuerda mayor** (V11): «Liberar la cuerda».
  - Hace la conclusión y confirma la reparación de P01 en el mismo paso (`FableBell.commitNow`).
  - La cuerda desaparece, se abre V12 y el libro registra P01-FACT.
  - P02 queda elegible y se presenta al volver al Atrio.
  - Placa con pictogramas corona → campana → peregrinos.
- **Mecanismo menor**: «Dejar una campana para avisos de la aldea» → BELL_KEEP_RITE (opcional, solo tras la cuerda).
- **V12**: marco de regreso al Atrio, que llega a ARRIVAL_P01 (72,0,29).
- **Revisita**:
  - la procesión de V03 se queda en oración;
  - Osric: «Hace tanto que no oía el viento…» e invitación «¿Vienes al Atrio?» → OSRIC_INVITED. Desaparece del Valle
    y aparece sentado en el patio del Atrio (H05);
  - la aldeana tiene sus dos líneas nuevas, según si vio la insignia.
- `DialogueNPC` admite saludos con varios flags («A+B») y otro verbo («Examinar»).

Pruebas ejecutadas (build de Windows + `-hfCapture`): **0 errores, 142 QA OK**. La reparación de P01 ya no se fuerza:
el recorrido sigue el camino real.
- Campana de T2, palanca del ascensor y orden de la corona.
- La cuerda no se suelta con el Rey en pie.
- Encuentro, llamada cancelada con BELL_A y llamada completa con dos convocados.
- Derrota, liberar la cuerda y mecanismo menor.
- Osric invitado, marco final al Atrio y Osric en el patio.
- Presentación única de P02, vela nueva y líneas de retorno de Maevra.

Omitido o simplificado:
- KING_MARCH, KING_RITE (onda de radio 12 m), KING_DOUBLE y KING_KNEEL: la fase 2 es la genérica.
- Sin las 5 figuras de la procesión visual del patio.
- Sin texto diegético automático al cruzar el arco de T1 (se lee interactuando).
- Sin hechizo de resonancia (no hay sistema de magia ofensiva).
- El vendedor no cambia su línea tras reparar.
- Ascensor sin botones de llamada por piso.

## Bloque G — narrativa, idioma, cargas y medición

- **Prólogo** (spec §03, unos 26 s), en `TitleScreen`:
  - campanada a los 0,8 s;
  - tres láminas **provisionales** dibujadas con rectángulos (procesión, puerta con vela y página en blanco);
  - las cuatro líneas de la narradora como subtítulos ES/EN.
  - «Nueva partida» lo reproduce y al terminar o saltarlo crea la partida.
  - El menú tiene una entrada «Prólogo» para volver a verlo.
  - Se salta con ✕ o ◯ desde los 0,4 s.
- **Pantallas de carga por estado** (`SceneTransition.Caption`). Durante el fundido, como mínimo 1,6 s para leerla:
  - **Capilla del Silencio**: «Allí abajo, una campana espera» o «El agua vuelve a correr».
  - **Valle de las Campanas**: «La campana aún marca el paso» o «El viento se oye sin campana».
  - **Atrio**: las velas encendidas en la mesa.
- **Inglés**: 72 traducciones nuevas (bloques D–G). La línea del pastor se compone con piezas traducidas.
- **QA**: `Loc.Seen` guarda cada texto que se muestra. Al final del recorrido se comprueba:
  - que todos los textos mostrados tengan inglés (los compuestos de piezas ya traducidas no cuentan);
  - que ni esos textos ni `en.txt` contengan nombres que el canon reserva.
- **Rendimiento**: se miden los FPS 3 s en cada escena y se apunta el hardware en el log.
  - Hardware: Ryzen 7 5700X, RTX 4060, 1280×720 en ventana, vSync 1 con monitor de más de 60 Hz.
  - Medido: cripta 110 FPS de media (peor fotograma 28 ms, justo al cargar), Atrio 164, Valle 165.

Pruebas ejecutadas (build de Windows + `-hfCapture`): **0 errores, 148 QA OK**, sin textos sin inglés ni nombres reservados.

Omitido o pendiente:
- No hay ilustraciones ni voz para el prólogo (láminas provisionales y sin VO).
- Falta la toma en juego de 26–32 s (mano sobre la piedra).
- No hay assets finales: el Rey, los peregrinos, Osric y las demás figuras siguen siendo de bloques.
- Los textos que el recorrido no muestra (otros temas de diálogo, por ejemplo) no se comprueban y pueden faltarles traducciones.
- La auditoría de spoilers busca solo nombres concretos, no ideas.

## Bloque H — QA y build

- QA automática ampliada con casos del apartado 13 de la especificación:
  - guardar y cargar entre el Rey y la cuerda, y tras la cuerda (P02 sigue pendiente);
  - repetir la cuerda no da nada otra vez;
  - Osric deja el Valle y aparece una sola vez en el Atrio;
  - muerte con depósito de Ecos que se recupera una vez y una segunda muerte que lo sustituye.
- 33 traducciones más: la revisión estática del constructor del capítulo queda sin frases por traducir.
- Resultado: **0 errores, 155 OK** en un recorrido sin interferencias.
- Informe completo, con casos OK, parciales y no ejecutados, métricas y backlog:
  [Chapter01_QA_Report.md](Chapter01_QA_Report.md).

El capítulo I queda construido hasta P01. Según la especificación, no se desarrolla nada más allá de P01.

## V3.3 — sistemas de equipo y control

Las fases de la V3.3 (equipo, controles, carga, salto, consumibles, herrero) se documentan en
`Docs/V3.3_Auditoria.md`. Fase C: mapa de controles nuevo (◯ esquiva/sprint, ✕ salto, L1 parry, L2 especial,
cruceta de equipo), parry con tiempos de la especificación y L2 con hechizo, arte o sinergia.

## Construcción maestra de P00 y modelos 3D CAP01 / CAP02 / CAP05

- **Modelos 3D exportados con esqueleto desde Blender (`ArtSource/export_mobs.py`)**:
  - `CAP01_Peregrino` (`cap01_peregrino.hfskin.json`, 4 368 triángulos, 1,90 m) sustituye a `Enemigo_Hueco`.
  - `CAP02_Polilla` (`cap02_polilla.hfskin.json`, 2 820 triángulos, `FuneralMoth.cs`) añade fauna neutral ambiental.
  - `CAP05_TumbaErrante` (`cap05_tumba.hfskin.json`, 5 500 triángulos, 2,60 m) sustituye a `Enemigo_HuecoDesfigurado` (élite único de `C05` y enemigo mayor de `C06`).
- **Arquitectura maestra de `P00 — La Capilla del Silencio` (`SilentChapel.unity`)**:
  - Generada íntegramente desde `Docs/Chapter01/THE_HOLLOW_FABLE_P00_Arquitectura_Layout_v1.json` (`HF_P00_ARCH_1`, `120 × 216 m`) mediante `HollowFableBuilder.ChapelArch.cs`, `HollowFableBuilder.ChapelContent.cs` y `RetroAssetKit.Chapel.cs`.
  - 13 estancias (`C00..C09` y `C-S1..C-S3`), 13 enlaces (`L00..L12`), 5 transiciones (`R00`, `R01`, `E04` y `E05` de 15 peldaños con rampa física continua, y `R08`), 78 `wallRuns`, arcos de 6 facetas, bóvedas de cañón de 8 paños, claustro abierto `C02` con árbol-raíz monumental y lámina de agua `CloisterWater`, 3 arcos transversales en `C06`, 116 objetos diegéticos, 5 cierres animados (`FlagGate` suave de 1,5 s y `BossFogGate` en `Z = 142`), 17 anclas + los 4 hallazgos V3.3 (`BuildFindsP00`), 6 spawns seguros y 12 actores (`CAP01–CAP06`, `WalkingWick` y `B01` Sacristán Ciego de `4,2 m` con `RitualDecoyBowl`).
  - Estándar visual N64 / CGI 1996–2001 liso (`URP/Simple Lit`, texturas `RGBA32 Uncompressed` `Bilinear`/`Trilinear`, UVs en metros reales y presupuesto estricto verificado `≤ 4` luces puntuales URP solapadas por malla).
- **Comprobación**: auditoría estática `Logs/p00_master_audit.txt` (`errores_auditoria: 0`), recorrido fotográfico `-hfChapelShots` en dos rondas de autocrítica visual y `sh tools/regenerar.sh --qa` con **0 errores y 248 QA OK** (~165 FPS).

## Anexo P00 — Despertar en sarcófago hueco, Loot orgánico, Armamento e Inventario (SaveData v10)

Fuentes: Anexo de producción P00 v1.0 y su manifiesto legible por máquina `Docs/Chapter01/HF_P00_Loot_Despertar_v1.json`.

- **Nueva Partida orgánica (`SaveData` v10 y migración v5–v9 → v10)**:
  - El Desnombrado empieza a nivel 1 (`100` HP / `100` estamina / `60` maná, `0` Ecos, `0` FF, armadura canónica `10/30` = `33,3 %`, movilidad ligera) **completamente desarmado y sin consumibles ni magia preotorgados** (`right[0] = "-"`, `left[0] = "-"`, `maxFlasks = 0`, `maxManaFlasks = 0`, `selectedConsumable = -1`).
  - `R1/R2` desarmados ejecutan ataques físicos compactos (`6 / 10` de daño base antes de mitigación, sin dibujar malla de arma); `L1` (parry) exige poseer y llevar activo el escudo en la mano izquierda; `□` sin consumibles avisa «No tienes ningún consumible.» sin animación de bebida.
  - **Cero Magia en P00**: eliminados `F_P00_FLAME` (`LLAMA_MENOR`) y las pociones de maná de `P00` y de Nueva Partida (`DryRunValidateP00Loot` y `PickupService` bloquean cualquier `Spell`, `Catalyst`, `ManaFlask` o `Imbuement` en `P00`, sin confiscar hechizos en revisitas desde partidas posteriores a `P00`).
  - Migración automática `v9 → v10`: normaliza IDs equivalentes (`WPN_P00_SHORT_SWORD`, `SHD_P00_WOOD`, `MAT_FUNERARY_IRON`), conserva equipo/frascos/mejoras/hechizos ya poseídos y marca `awakeningComplete = true` y `lidOpened = true` en partidas ya iniciadas.
- **Sarcófago hueco `SARC_C00`, losa `SARC_C00_LID` y cinemática in-engine de despertar (`CryptAwakening.cs`)**:
  - `SARC_C00` `(60, -4, 12)` pasa de caja maciza a cavidad realmente hueca (`1,35 × 0,64 × 2,80 m`, solera `-3,70`, borde `-3,06`, 5 colisionadores compuestos) compatible con el rig actual del protagonista (`1,70 m`, `Desnombrado_170_Capa`, PR `#15`) con más de `0,50 m` de holgura longitudinal y cero clipping.
  - `SARC_C00_LID` es un objeto separado con `BoxCollider` propio que se desliza hacia `-Z` hasta reposar en el suelo sur `(60, -3.90, 8.80)` sin obstruir `START_C00 (60, -4, 15)` ni el paso norte.
  - Secuencia determinista de `12,0 s` sobre el único `PlayerController` real (HUD oculto, encendido progresivo `#B7DDF5` del visor en V a los `4,0 s`, incorporación y paso a `START_C00` `yaw 0°` sin giros bruscos de `180°`, fundido de Cámaras A y B con control de colisión hacia `PlayerCamera`), más salto manteniendo Confirmar con `FinalizeAwakening()` 100 % idempotente.
- **Overlay `Loot_P00`, mallas 3D N64 en manos/mundo, `LootGlint` con LOS y `PickupState`**:
  - `HollowFableBuilder.ChapelLoot.cs` importa `HF_P00_Loot_Despertar_v1.json` sobre `SilentChapel` sin alterar muros, cotas, puertas ni actores.
  - Añadido `CORPSE_C00_WAYFARER` en `(64.5, -4, 21)` y los 9 `WorldPickup` orgánicos: `LOOT_C00_SWORD` (`WPN_P00_SHORT_SWORD`, auto-equipada si va desarmado, arte 2M físico `Tajo de despedida`), `C_SHIELD` (paquete atómico `SHD_P00_WOOD` + `CNS_P00_LIFE_FLASK` `3/3`), `C02_CONSUMABLE` (`CNS_P00_LINEN_BANDAGE ×1`, finita `+25` Vida, no recargable en santuario), `LOOT_C02_MOTH_SCALE` (`MAT_RESONANT_SCALE ×1`), `LOOT_C03_DAGGER` (`WPN_P00_VIGIL_DAGGER`, arte 2M `Paso Hendido` y sinergia `Corte Cruzado` a `F3+`), `LOOT_C03_IRON` (`MAT_FUNERARY_IRON ×1`), `LOOT_C04_RAPIER` (`WPN_P00_VIGIL_RAPIER`, meta bloqueada `F2=6 / F1=10`), `LOOT_C05_FRAGMENT` (`MAT_CALCIFIED_FRAGMENT ×1`, habilitado al vencer a `SEP_01` junto con `+1` FF) y `LOOT_CS3_IRON` (`MAT_FUNERARY_IRON ×1`, sumando `2` hierros exactos para `+1` en la Forja del Atrio).
  - Al llegar a salvo al Atrio (`H01`) tras reparar `P00`, `AtriumIntro.CommitP00ArrivalRewards` acredita de forma atómica e idempotente `KEY_P00_RESONANCE` y `KEY_P00_MARGIN_SEAL`.
  - `PlayerEquipmentVisuals.cs` sincroniza en tiempo real las mallas 3D equipadas en mano derecha, escudo/arma izquierda y consumible en uso durante `HealState`.
  - `InventoryMenu.cs` añade inspección completa en Pausa (`Options → Inventario`) por 5 categorías con iconos 2D propios, ficha técnica y asignación a 4 ranuras rápidas de consumibles; `PlayerHUD`, `ShrineMenu` (incluida pista contextual en `C-S2`) y `ControlsHUD` aplican gating real por posesión y textos bilingües ES/EN en `en.txt` (LF).


## Modelos 3D de CAP06 Corista, W01–W03 y G01

- **CAP06 Corista de Espaldas** (`Art/Personajes/CAP06`): FBX de 2,20 m con esqueleto Generic, seis clips y su atlas (extraído del FBX). Prefab propio `Enemigo_Corista` (`HollowFableBuilder.CAP06.cs`) con la IA, el arma y los valores del hueco desfigurado; lo animan `BossClips` igual que al Sacristán. Clips: Idle y Walk; Turn = golpe ligero; Chant = pesado; Silence = tambaleo y caída; Listen sin usar. Sustituye al modelo CAP05 que llevaba en C06.
- La importación de modelos con clips (`ClipModel`, `ClipRigFor`) se comparte ahora entre B01 y CAP06 (`HollowFableBuilder.B01.cs`).
- **Equipo** (`Art/Equipo`): `WPN_P00_SHORT_SWORD` (0,92 m), `WPN_P00_VIGIL_DAGGER` (0,46 m), `WPN_P00_VIGIL_RAPIER` (1,15 m) y `SHD_P00_WOOD` (0,86 × 0,62 m), FBX estáticos de una malla y una textura (Simple Lit mate, doble cara). `HollowFableBuilder.Equipo.cs` los usa en lugar de las piezas de bloques de `BuildP00ItemMesh`, en la mano y en el suelo. Se orientan leyendo la malla: las armas con la punta en +Z y el escudo con la cara exterior en +Z y el extremo ancho arriba. Se anula `KnightProportion`, porque ya vienen a tamaño real para el Desnombrado de 1,70 m. Sin colisionadores ni Rigidbody.
- Comprobado en el editor (batch): las medidas coinciden con la ficha y el Corista tiene los seis clips y su material. Falta verlo en PlayMode: el encaje en la palma y en el antebrazo y los cruces con la capa, y que el Corista mire de espaldas y que sus golpes coincidan con el daño.

## Interfaz: kit visual (HUD, menú de personaje, diálogo y portada)

Kit `Hollow_Fable_Kit_UI`, un poco más retro de lo que pide. Todo sigue en IMGUI a 360 líneas virtuales con escala entera. Las texturas del kit se importan pequeñas, con filtrado bilineal y sin mipmaps, para que se vean suaves como en N64, sin pixelado ni *dithering*:

| Recurso | Tamaño |
|---|---|
| Iconos | 64 px |
| Glifos | 32 px |
| Panel | 128 px |
| Ranuras | 64 px |
| Barras | 256 px |
| Retrato | 256 px |

La configuración está en `HollowFableBuilder.UIKit.cs`, con la marca `hf-uikit-v1-*`. El texto conserva la sombra dura de 1 px.

- **Recursos** (`Resources/UI/`):
  - `Fuentes/`: Cinzel para títulos; Lora y Lora Italic para el cuerpo; Inter. Todas con licencia OFL.
  - `Piezas/`, `Objetos/` (iconos por ID de objeto), `Glifos/` y `Arte/Desnombrado.png`, que es un retrato provisional hasta tener la vista 3D.
- **`UIKit`**: paleta del kit, paneles y filas en nueve cortes, ranuras, barras, rombos e iconos. `UITheme`, `RetroGUI` y `OptionsPanel.MenuRow` lo usan, así que santuario, tienda y opciones heredan el estilo.
- **HUD (vista 07)**:
  - emblema y barras arriba a la izquierda;
  - cruceta con iconos, rombos de posición y el nombre del objeto durante 1,6 s al cambiar;
  - Ecos abajo a la derecha y, arriba a la derecha, el aviso «SHARE Controles · OPTIONS Menú»;
  - aviso de interacción en franja;
  - rombo de fijado;
  - barra del jefe entre la cruceta y los Ecos, granate en la fase II.
- **Guía de controles**: `ControlsHUD` ya no está siempre en pantalla. Se abre centrada con SHARE / F1.
- **Pausa (vista 09)**: Continuar, Equipo, Inventario, Estado, Habilidades, Ajustes y Volver al título, con una ficha lateral (nivel, lugar, Ecos, FF). L1 / R1 entra directamente en las pestañas.
- **Menú de personaje** (`CharacterMenu`): cinco pestañas que se recorren con L1 / R1 (Q / E en teclado).
  - **Equipo** (vista 01):
    - tres ranuras por mano y cuatro accesos rápidos;
    - retrato bajo un arco;
    - ficha con vista previa (daño y carga antes → después) y el motivo si no se puede empuñar;
    - ✕ cambia, □ activa y △ alterna el agarre. `GearService` y `GearValidator` siguen decidiendo.
  - **Inventario** (vista 03): cuadrícula de 6 columnas; L2 / R2 (1 / 2) cambian de categoría; la ficha es la misma que en Equipo.
  - **Estado**: solo lectura. Muestra los cuatro atributos, recursos, carga y la configuración activa.
  - **Habilidades**: una columna por rama. La compra pide confirmación con el foco inicial en Cancelar.
  - **Ajustes**: el panel de opciones de siempre.
  - Volver regresa a la pausa si se entró desde ella.
- **Diálogo (vista 08)**: `ChoiceMenu.Speak` (Maevra y los PNJ) dibuja una franja inferior a todo lo ancho, con el nombre en Cinzel, la frase en cursiva y las respuestas a la derecha.
- **Portada (vista 10)**: columna a la izquierda con el emblema y el título en Cinzel, sobre la escena 3D de siempre (no se usa la ilustración del kit).
- **Mandos**: `InputRouter` añade `TabPrev` y `TabNext` (L1 / R1), `PagePrev` y `PageNext` (L2 / R2) y `MenuAlt` y `MenuAlt2` (□ / △; X / Y en teclado).
- **Pendiente**: comparación lado a lado de la vista 02, las vistas de accesibilidad y un retrato 3D en lugar del PNG.

## P00 V2 — Arquitectura maestra de 5 plantas y 22 zonas (`HF_P00_ARCH_2`)

Fuentes: `Docs/Chapter01/THE_HOLLOW_FABLE_P00_Arquitectura_Layout_v2.json` (`HF_P00_ARCH_2`) y `Docs/Chapter01/HF_P00_Loot_Despertar_v2.json`.

- **Escala y topología en 5 plantas (`280 × 400 m`, cotas `-20 m` a `+44 m`, `64 m` verticales)**:
  - **Planta -2 (`-20..-10 m`)**: `D1` Fosa de las Velas (`Y = -16`, lámina de agua `+0,12 m`, `240` llamas sumergidas combinadas en 2 mallas estáticas con `0` luces puntuales por vela), `C05` Osario Profundo (`Y = -20` con balcón en U a `Y = -12`, `ST_C`, élite opcional `SEP_01` y `Q4_CLAPPER`) y `D2` Cripta de los Nueve Nombres (`Y = -20`, bóveda de crucería `ribbed_cross` y 9 losas `SLAB_0..8`).
  - **Planta -1 (`-10..0 m`)**: `C00` Cripta del Despertar (`Y = -10`, `SARC_C00` hueco en `(108, -10, 12)`, `START_C00` en `(108, -10, 15)`), `C01` Umbral de las Raíces (`Y = -6`, `SHIELD_CORPSE`, canal de agua, `PIL_TUT` con `aggroRadius = 8 m` y `stopAtZ = 64 m`) y `D0` Cisternas de Raíz (`Y = -8`, cámara lateral `Q2_ROOM` `[36, 54, 52, 74]` y atajo `L16` a `C01`).
  - **Planta 0 (`0..14 m`)**: `C02` Claustro Inundado (`104 × 80 m`, cielo abierto, doble arcada sosteniendo `T1` a `+16 m`, 4 estatuas sin rostro, `42` hongos lunares, `PIL_ORANT`, `Q4_BELL` y `MOTH_01`), `C-S1` Santuario del Claustro (`SANT_C_01` y ascensor `L05`), `C03` Osario Monumental (cubiertas superiores a `Y = 0` + puente central sobre pozo hundido a `Y = -9`, escaleras `ST_A`/`ST_B`, túnel inclinado `L06` hacia `C05`, `96` nichos en 4 filas y `C_BELL` con enfriamiento de señuelo de `8 s`), `C06` Gran Corredor Violeta (`104 × 8 m`, bóveda en X, 3 ventanales con el 3.º roto y oscuro, `CHOR_01` + `PIL_03` limitados a `1` atacante simultáneo), `C-S2` Antesala (`SANT_C_02` a `11 m` de `C_BOSS_FOG`), `C07` Catedral Violeta (`80 × 72 × 32 m`, `ribbed_nave`, 6 pilares octogonales `3 × 26 × 3 m`, 6 vitrales de `6 × 22 m`, `BOWL_1/2` y `B01` en `(140, 0, 292)` con fase II al `55 %` y modelo/clips intactos), `C08` Altar Funerario (`Y = 4`, `C_FINAL_BELL` desplazada al oeste `(132, 4, 348)` para despejar el eje visual `X = 140` del fresco partido hacia el óleo de `C09`), `C-S3` Sacristía Final (`SANT_C_03`) y `C09` Primer Marco (`FRAME_MESH` en `(140, 4, 399)`, `C_PORTAL` manual de `1,9 m` y `RETURN_C09` en `(140, 4, 380)`).
  - **Planta +1 (`14..26 m`)**: `T1` Triforio del Claustro (`open_gallery` a `Y = 16`), `T3` Galerías Colgantes (`shared_nave` a `Y = 16` sobre `C07`, aislada física y perceptualmente de `B01` mediante celosía continua de hierro suelo-bóveda también alrededor del salto secreto del trasdós en `(172, 17.8, 274)`), `C04` Sacristía Alta y Biblioteca (`Y = 16`, `ORGAN`, `LECTERN`, `C_SHORTCUT_LEVER`) y `T2` Galería de las Cadenas Mudas (`28` cadenas colgantes, 3 franjas de fieltro `Z 203–210, 236–243, 268–274`, `CHOR_02/03` y `Q3_KEY`).
  - **Planta +2 (`26..44 m`)**: `H1` Campanario Roto (`open_tower`, escaleras `ST_D..ST_G`, rellanos `Y = 16, 26, 34, 37, 40` y carillón de 4 campanas con muescas `Q1_A..Q1_D`), `H2` Mirador de los Arbotantes (`Y = 44`, antepechos continuos que impiden caer sobre `C07`, salto secreto horizontal con cornisa de seguridad y palanca `Q_TOP` para el ascensor `L25`) y `H3` Bóveda Colgante (`Y = 34`, tras `Q1_SOLVED`).
- **Ascensores, seguridad y 4 misiones secundarias opcionales (`ChapelQuestsV2.cs`)**:
  - **3 ascensores de jaula `5 × 5 m` (`Lift` + `LiftCallSwitch` en ambos extremos)**: `L04` (`C03 ↔ T1`, arranca abajo en `C03`), `L05` (`C-S1 ↔ C04`, habilitado por `C_GATE_SHORTCUT`) y `L25` (`T3 ↔ H2`, habilitado por `Q_TOP`).
  - **`KillPlaneVolume` (`Y = -32 m`) y `SanctuarySafeZone` (`S1_SAFE..S3_SAFE`)**: recuperación segura al último spawn sin reparar la fábula ni perder Ecos en vacío, y exclusión de perseguidores en los 3 santuarios.
  - **`Q1` El Carillón del Oficio Inconcluso (`C04 → H1 → H3`)**: órgano con 4 pulsos de `0,7 s` (`B → D → A → C`, muescas `2, 4, 1, 3`), recuperación al prefijo válido, apertura de `L24` (`Q1_SOLVED`) y entrega única en `Q1_CLAIM` de `2 × MAT_FUNERARY_IRON` + `P00-L03`.
  - **`Q2` La Procesión de las Velas Andantes (`D1 → D0 → C02 → C01`)**: escolta de 5 mechas azules (`WICK_P1..P5`) por 11 tramos de cera, válvulas `Q2_D1/D2` que cortan `JET1/JET2`, reja caída `Q2_CLEAR`, braseros `Q2_F1..F3`, apertura de `Q2_ROOM` y `L16` (`Q2_NICHE`) y entrega única de `+120 Ecos` + `P00-L04`.
  - **`Q3` La Galería de las Cadenas Mudas (`T2 → D1 → D2`)**: sigilo acústico (`0 m` sobre fieltro, `4 m` andando, `12 m` corriendo), señuelos `Q3_LURE1/2` (`2,5 s`, enfriamiento `12 s`), `Llave del Osario Profundo` (`Q3_KEY`, que abre también el postigo `Q3_RETURN` en `L20` y `L17` hacia `D2`) y novena losa `SLAB_8` (`Q3_CLAIM`) con entrega única de `2 × MAT_CALCIFIED_FRAGMENT` + `+180 Ecos`.
  - **`Q4` El Peregrino que Aún Espera (`C02 → C05 → C02`)**: `PIL_ORANT` junto a la campanilla sin voz `Q4_BELL`, `Badajo de Bronce` (`Q4_CLAPPER`) en `C05` (admitido antes o después de hablar y tras `C_RITE_DONE`), hábito doblado al descansar (`Q4_REST`) y entrega única de `1 × MAT_FUNERARY_IRON` + `Gesto · Esperar` + testimonio `Un momento más`.
- **Reubicación íntegra de PR #17 y verificaciones headless**:
  - Despertar en `SARC_C00` `(108, -10, 12)` y los 9 `WorldPickup` orgánicos reubicados en `HF_P00_Loot_Despertar_v2.json` conservando Cero Magia en `P00`, los modelos 3D de `CAP06` Corista y de armamento `W01–W03 / G01`, el protagonista de `1,70 m` y el `B01` Sacristán Ciego.
  - Verificado mediante `sh tools/regenerar.sh --build` y las suites batchmode `P00ChapelV2Audit.RunBatch` y `P00AwakeningLootAudit.RunBatch` sin abrir ventana de juego.

## Combate: jefes y enemigos más duros y variados

- `EnemyBrain` aplica al aparecer `healthScale` (vida y poise), `damageScale` (golpes y poderes) y `sizeScale`
  (cuerpo, alcance, altura del golpe y de los ojos). Por defecto ×1,4 / ×1,3 / ×1,12 para todos los enemigos.
  Copia los ataques del `WeaponData` para no tocar el recurso compartido.
- Variedad para todos: combos encadenados (`comboChance`, `maxCombo`, preparación más corta), estocada que salta
  a media distancia (`lungeChance`), amagos (preparación de duración variable, `feintJitter`) y rodeo lateral
  mientras espera para volver a golpear (`strafes`).
- Poderes (estado `Special`, con aviso y ventana vulnerable al terminar):
  - **Golpe de suelo**: 1 s con el arma en alto; luego hace daño en área (`slamRadius`). Se esquiva alejándose o rodando.
  - **Ráfaga**: abanico de `volleyCount` llamas (`SpellBolt`) a distancia.
  - **Embestida**: carga recta con el golpe pesado activo. Frena al conectar.
- Sacristán Ciego (B01): tamaño ×1,15, vida ×2,2, daño ×1,5, sin combos. Ataques propios (con animación en `BossClips`,
  selector `CharacterRig.Combo`):
  - **Barrido trasero** (Combo 1, clip Sweep + giro de torso y brazo): si el jugador está a su espalda gira 180° en 0,55 s
    y golpea detrás. Aprende: cada golpe recibido por la espalda sube la probabilidad (+0,12, hasta +0,6).
  - **Campanazo** (Combo 2, clip Resonance + brazo del báculo): 0,9 s de preparación, el báculo golpea la campana y sale
    una onda de suelo (`ShockwaveRing`, 9 m/s hasta ~18 m). Rodar no la evita (`DamageInfo.Unblockable`): hay que saltarla.
    En la segunda fase lanza dos ondas seguidas (1 s entre ellas).
  Rey de los Peregrinos: tamaño ×1,25, vida ×1,9, ráfaga y golpe de suelo. Bruto: ×1,2, vida ×1,6, golpe de suelo corto.
- Segunda fase de los jefes (`BossEncounter`): más combos, un golpe más por combo, poderes un 40 % más seguidos
  y dos llamas más por ráfaga.
- Pausa: volver de una pestaña del menú de personaje y cerrar la pausa ya devuelve el control (`PauseMenu.OpenTab`).
- Tope de daño: `Damageable.maxHitFraction` (jugador 0,5). Ningún golpe quita más de media vida máxima; caídas (`Kill`) aparte.
- Animación de ataques del Sacristán (`BossClips.accents`): poses clave anticipación → golpe con sobreimpulso → asentar,
  cabeza que «escucha». Avisos cortos: `windupScale` 0,5, `recoveryScale` 0,7, `feintJitter` 0,2. Barrido trasero con
  enroscado de 0,21 s y giro de 0,39 s; campanazo con aviso de 0,7 s.
- Arma a dos manos (△ / flecha arriba): `TwoHandGrip` (lo añade `PlayerEquipmentVisuals`) lleva la mano izquierda a la
  empuñadura con IK de dos huesos; suelta durante rodar, curar, recoger, tambaleo y muerte.
- Más enemigos: cada enemigo común lleva 2 acompañantes (`Companions` en el constructor, comprobando suelo, pared y hueco).
  Capilla 5 → 15 comunes, Valle 7 → 21. Sin copias de jefes, élites, tutoriales, orantes, centinelas del sigilo ni procesión.
