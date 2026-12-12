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

## Plan de los bloques siguientes

- **B — Blockout**: `Editor/LevelLayoutImporter.cs` lee el JSON (dry run + validación de IDs únicos y enlaces), genera suelos,
  muros, puertas y marcadores por zona en las tres escenas, torre T0–T3, y renombra santuarios a `SANT_*` con migración v4→v5.
- **C — P00 jugable** sobre ese blockout: escudo recogible, campana menor (C_GATE_BELL), atajo C04, élite C05, Sacristán.
- **D — Atrio**: mesa, libro, Nym/forja, patio, galería de la Tierra (P01 en 79,0,29; P02/P03 marcos).
- **E / F — Valle**: zonas bajas, luego torre y Rey; la cuerda llama a `CommitResolution("P01")`, que ya deja P02 elegible.
- **G / H** — arte, narrativa, QA.
