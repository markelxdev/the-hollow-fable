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

Gates en estado de prueba (`FlagGate`: desaparece con el flag; menú contextual *Test: abrir*):
C_GATE_BELL, C_BOSS_DEFEATED, C_RITE_DONE, V_GATE_FIELD, V_BRIDGE_OPEN (lado V06), V_TOWER_GATE, V_BOSS_DEFEATED,
V_ROPE_RELEASED, H_LATER_STAIR, H_LATER_WING (estos dos sin mecanismo: siempre cerrados).
Atajos de un solo lado (`ShortcutGate`, se abre solo desde la zona de origen): C_GATE_SHORTCUT (desde C04) y
V_BRIDGE_OPEN (desde V-S2). Nieblas C/V_BOSS_FOG = triggers de las anclas, no bloqueos. V_TOWER_ASCENT = escalera
siempre transitable. Ascensor (`Lift`) T0 ↔ T3, detenido hasta V_LIFT_OPEN.

Escenas **fuera de la build**: las jugables actuales (`SilentChapel`, `AtrioDeLasFabulas`, `ValleDeLasCampanas`) no
cambian hasta que C–F lleven su contenido a esta geometría. Por eso tampoco se renombran aún los santuarios del guardado
(`chapel_shrine`…): se hará con migración v4→v5 cuando se cambie de escena.

Para probarlo a pie: abrir una escena de `Scenes/Blockout` y pulsar Play.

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

Sin comprobar (no se ha abierto el juego): la cámara en pasillos estrechos y rampas, el ascensor arrastrando al jugador,
y las esquinas exteriores de los pasillos inclinados, donde puede quedar una rendija junto a la barandilla.

## Plan de los bloques siguientes

- **C — P00 jugable** sobre ese blockout: escudo recogible, campana menor (C_GATE_BELL), atajo C04, élite C05, Sacristán.
- **D — Atrio**: mesa, libro, Nym/forja, patio, galería de la Tierra (P01 en 79,0,29; P02/P03 marcos).
- **E / F — Valle**: zonas bajas, luego torre y Rey; la cuerda llama a `CommitResolution("P01")`, que ya deja P02 elegible.
- **G / H** — arte, narrativa, QA.
