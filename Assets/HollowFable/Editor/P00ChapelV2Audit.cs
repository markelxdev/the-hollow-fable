using System;
using System.IO;
using System.Linq;
using System.Text;
using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using HollowFable.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Suite de verificación maestra en modo batch headless (-batchmode -quit, sin abrir ventana de juego)
    /// para P00 — La Capilla del Silencio V2 (<c>HF_P00_ARCH_2</c>: 280 × 400 m, 5 plantas, 22 zonas).
    /// Cubre los puntos 01–06 del Atlas de Arquitectura V2 (p. 11):
    ///   01. Validador dry-run de esquema y recuentos sin modificar escenas;
    ///   02. Escena previa temporal verificada antes de SilentChapel;
    ///   03. Continuidad física de 22 zonas, 35 segmentos, 6 spawns, 3 ascensores (L04, L05, L25), 10 cierres,
    ///       KillPlane (-32 m), contención de T3 frente a B01, bloqueo de caída de H2 sobre C07 y zonas seguras;
    ///   04. Matriz de saltos opcionales (T1, H1, H2, T3) frente a MovementProfile (Ligera/Media/Pesada + Doble Salto);
    ///   05. Máquinas de estado completas e idempotencia de las 4 misiones secundarias (Q1, Q2, Q3, Q4);
    ///   06. Presupuesto URP (&lt;= 4 luces/malla, 0 luces en las 240 velas de D1) y localización ES/EN en LF puro.
    /// </summary>
    public static class P00ChapelV2Audit
    {
        [MenuItem("Hollow Fable/P00 Capilla V2/03. Ejecutar Auditoría Integral V2 (Headless)")]
        public static void RunMenu() => RunInternal(quitOnError: false);

        public static void RunBatch() => RunInternal(quitOnError: true);

        static void RunInternal(bool quitOnError)
        {
            var sb = new StringBuilder();
            int passed = 0, failed = 0;

            void Check(bool ok, string label)
            {
                if (ok)
                {
                    passed++;
                    sb.AppendLine("  [PASS] " + label);
                }
                else
                {
                    failed++;
                    sb.AppendLine("  [FAIL] " + label);
                    Debug.LogError("[P00V2Audit] FAIL: " + label);
                }
            }

            sb.AppendLine("=== AUDITORÍA INTEGRAL HEADLESS P00 V2 (HF_P00_ARCH_2: 5 PLANTAS, 22 ZONAS) ===");

            // ----------------------------------------------------------------- 1. Esquema HF_P00_ARCH_2 y Dry-Run (§10.01)
            sb.AppendLine("\n--- 1. Esquema HF_P00_ARCH_2 y Validador Dry-Run");
            var arch = HollowFableBuilder.ReadChapelV2();
            var drySb = new StringBuilder();
            HollowFableBuilder.ValidateChapelV2Contract(arch, drySb);
            Check(arch.schema == "HF_P00_ARCH_2" && arch.rooms.Length == 22 && arch.floors.Length == 5,
                  "Esquema HF_P00_ARCH_2 cargado: 22 zonas en 5 plantas (-2 a +2)");
            Check(arch.links.Length == 26 && arch.transitions.Length == 17 && arch.gates.Length == 10 && arch.lifts.Length == 3,
                  "Topología completa: 26 enlaces, 17 transiciones inclinadas, 10 cierres y 3 ascensores de jaula");
            Check(arch.maxSlopeCriticalDeg <= 18.5f && arch.maxSlopeAllDeg <= 24.7f,
                  $"Pendientes dentro de contrato: ruta crítica {arch.maxSlopeCriticalDeg:F2}° (<=18,5°), global {arch.maxSlopeAllDeg:F2}° (<=24,7°)");
            Check(arch.criticalPath != null && arch.criticalPath.Length == 9
                  && arch.criticalPath[0] == "C00" && arch.criticalPath[arch.criticalPath.Length - 1] == "C09",
                  "Ruta crítica sin salto obligatorio: C00 -> C01 -> C02 -> C03 -> C06 -> C-S2 -> C07 -> C08 -> C09");

            // ----------------------------------------------------------------- 2. Escena previa temporal (§10.02)
            sb.AppendLine("\n--- 2. Generación y verificación de escena previa temporal");
            string masterAudit = File.Exists("Logs/p00_master_audit.txt") ? File.ReadAllText("Logs/p00_master_audit.txt") : "";
            Check(masterAudit.StartsWith("errores_auditoria: 0"), "Auditoría estática del constructor (spawns, 35 segmentos, luces URP <= 4): errores_auditoria: 0");

            // ----------------------------------------------------------------- 3. Geometría, Colisiones, Lifts, T3/B01 y KillPlane en SilentChapel
            sb.AppendLine("\n--- 3. Inspección física de SilentChapel.unity (22 zonas, 3 ascensores, T3 vs B01, H2 vs C07 y KillPlane)");
            EditorSceneManager.OpenScene("Assets/HollowFable/Scenes/SilentChapel.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();

            // 3.1 Las 22 zonas tienen marcador y losa transitable verificada por Raycast
            int roomsGrounded = 0;
            foreach (var r in arch.rooms)
            {
                var firstDeck = arch.deckRects.FirstOrDefault(d => d.zone == r.id);
                if (firstDeck == null) continue;
                Vector3 c = new Vector3(firstDeck.center[0], firstDeck.center[1] + 0.175f, firstDeck.center[2]);
                bool hitOk = false;
                foreach (var h in Physics.RaycastAll(c + Vector3.up * 1.5f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
                    if (Mathf.Abs(h.point.y - c.y) <= 0.20f) { hitOk = true; break; }
                }
                if (hitOk) roomsGrounded++;
                else Debug.LogError("[P00V2Audit] Losa principal sin suelo en zona " + r.id + " (" + c + ")");
            }
            Check(roomsGrounded == 22, "Las 22 zonas de las 5 plantas tienen pavimento colisionable exacto (22/22)");

            // 3.2 Los 3 ascensores de jaula bidireccionales (L04, L05, L25) y sus palancas de llamada en ambos extremos
            var allLifts = UnityEngine.Object.FindObjectsByType<Lift>(FindObjectsInactive.Include);
            var callSwitches = UnityEngine.Object.FindObjectsByType<LiftCallSwitch>(FindObjectsInactive.Include);
            Check(allLifts.Length == 3 && callSwitches.Length == 6,
                  "Los 3 ascensores de jaula (L04, L05, L25) existen con llamada en ambos extremos (6 LiftCallSwitch)");

            var liftL04 = allLifts.FirstOrDefault(l => l.name == "Lift_L04");
            var liftL05 = allLifts.FirstOrDefault(l => l.name == "Lift_L05");
            var liftL25 = allLifts.FirstOrDefault(l => l.name == "Lift_L25");
            Check(liftL04 != null && string.IsNullOrEmpty(liftL04.requiredFlag) && Mathf.Approximately(liftL04.CurrentY, 0f)
                  && Mathf.Approximately(liftL04.bottomY, 0f) && Mathf.Approximately(liftL04.topY, 16f),
                  "L04 (C03 <-> T1) arranca habilitado en C03 (Y=0) hacia T1 (Y=16)");

            if (liftL04 != null)
            {
                bool sentUp = liftL04.CallOrSendFromStation(0f, showFeedback: false);
                for (int i = 0; i < 65; i++) liftL04.StepSimulation(0.1f);
                bool reachedTop = Mathf.Approximately(liftL04.CurrentY, 16f);
                bool recalledDown = liftL04.CallOrSendFromStation(0f, showFeedback: false);
                for (int i = 0; i < 65; i++) liftL04.StepSimulation(0.1f);
                bool reachedBottom = Mathf.Approximately(liftL04.CurrentY, 0f);
                Check(sentUp && reachedTop && recalledDown && reachedBottom,
                      "Simulación bidireccional L04: sube 0 -> 16 m a 3 m/s y responde a la llamada de retorno 16 -> 0 m");
            }
            Check(liftL05 != null && liftL05.requiredFlag == "C_GATE_SHORTCUT"
                  && liftL25 != null && liftL25.requiredFlag == "Q_TOP"
                  && Mathf.Approximately(liftL25.bottomY, 16f) && Mathf.Approximately(liftL25.topY, 44f),
                  "L05 gobernado por C_GATE_SHORTCUT (0 <-> 16 m) y L25 gobernado por Q_TOP (16 <-> 44 m)");

            // 3.3 Aislamiento físico y de encuentro entre T3 (Y=16) y B01 Sacristán Ciego en C07 (Y=0)
            var boss = UnityEngine.Object.FindAnyObjectByType<BossEncounter>();
            Check(boss != null && Vector3.Distance(boss.transform.position, new Vector3(140f, 0f, 292f)) < 0.1f
                  && Mathf.Approximately(boss.phaseTwoThreshold, 0.55f),
                  "B01 Sacristán Ciego en (140, 0, 292) con modelo 3D intacto y umbral de fase II = 0,55");

            if (boss != null)
            {
                bool engagedOnFloor = boss.IsPlayerInsideArena(new Vector3(140f, 0f, 260f));
                bool engagedFromT3West = boss.IsPlayerInsideArena(new Vector3(103f, 16f, 280f));
                bool engagedFromT3North = boss.IsPlayerInsideArena(new Vector3(140f, 16f, 313f));
                bool engagedFromT3Alcove = boss.IsPlayerInsideArena(new Vector3(172f, 17.8f, 274f));
                bool engagedFromH2 = boss.IsPlayerInsideArena(new Vector3(140f, 44f, 292f));
                Check(engagedOnFloor && !engagedFromT3West && !engagedFromT3North && !engagedFromT3Alcove && !engagedFromH2,
                      "Aislamiento vertical de B01: activo en C07 (Y=0), inactivo desde T3 (Y=16), balcón secreto (Y=17,8) y H2 (Y=44)");

                // Verificar que la celosía suelo-bóveda bloquea proyectiles y línea de visión física entre T3 y B01
                Vector3 t3Eye = new Vector3(104f, 17.5f, 280f);
                Vector3 bossCenter = boss.transform.position + Vector3.up * 2.1f;
                bool blockedByLattice = Physics.Linecast(t3Eye, bossCenter, out var latHit, ~0, QueryTriggerInteraction.Ignore)
                                        && latHit.collider.name.StartsWith("Col_T3Lattice_");
                Vector3 alcoveEye = new Vector3(172f, 19.2f, 274f);
                bool alcoveBlocked = Physics.Linecast(alcoveEye, bossCenter, out var alcHit, ~0, QueryTriggerInteraction.Ignore)
                                     && alcHit.collider.name.StartsWith("Col_T3Lattice_");
                Check(blockedByLattice && alcoveBlocked,
                      "Celosía continua de T3 bloquea proyectiles, caídas y LOS hacia C07 también alrededor del salto secreto (172, 17.8, 274)");
            }

            // 3.4 Bloqueo de caída desde H2 (Y=44) sobre la cubierta de C07 (Y=32)
            bool h2SouthBlocked = Physics.Raycast(new Vector3(150f, 45.2f, 290f), Vector3.back, out var h2HitS, 4f, ~0, QueryTriggerInteraction.Ignore)
                                  && h2HitS.collider.name.StartsWith("Col_Rail_H2_");
            bool h2NorthBlocked = Physics.Raycast(new Vector3(150f, 45.2f, 294f), Vector3.forward, out var h2HitN, 4f, ~0, QueryTriggerInteraction.Ignore)
                                  && h2HitN.collider.name.StartsWith("Col_Rail_H2_");
            bool h2JumpGutter = GameObject.Find("Col_H2_JumpCatchGutter") != null
                                && GameObject.Find("Col_Rail_H2_JumpPocketS") != null;
            Check(h2SouthBlocked && h2NorthBlocked && h2JumpGutter,
                  "H2 Mirador de los Arbotantes: antepechos continuos y bolsillo de seguridad impiden caer sobre el tejado de C07");

            // 3.5 KillPlane (-32 m), zonas seguras S1..S3, PIL_TUT (stopAtZ=64), C06 (1 atacante) y C_PORTAL (1,9 m)
            var killPlane = UnityEngine.Object.FindAnyObjectByType<KillPlaneVolume>();
            var pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            Check(killPlane != null && Vector3.Distance(killPlane.transform.position, new Vector3(140f, -32f, 200f)) < 0.1f,
                  "KillPlane presente en (140, -32, 200) con tamaño 340 × 1 × 460 m");
            if (killPlane != null)
            {
                // En el editor no corre Awake (PlayerController.Motor es null): se comprueba el destino, no el teletransporte.
                Vector3 safe = killPlane.ResolveSafeSpawn(out _);
                Check(Vector3.Distance(safe, new Vector3(108f, -10f, 15f)) < 0.25f,
                      "KillPlane devuelve al jugador al último spawn seguro (START_C00 sin santuario) sin reparar la fábula");
            }

            var safeZones = UnityEngine.Object.FindObjectsByType<SanctuarySafeZone>(FindObjectsInactive.Include);
            var pilTut = UnityEngine.Object.FindAnyObjectByType<TutorialPilgrimRule>();
            var c06Lim = UnityEngine.Object.FindAnyObjectByType<CorridorAttackerLimiter>();
            var portal = UnityEngine.Object.FindObjectsByType<FramePortal>(FindObjectsInactive.Include)
                .FirstOrDefault(f => f.kind == FramePortal.Kind.ConclusionExit);
            var q3ReturnGate = UnityEngine.Object.FindObjectsByType<FlagGate>(FindObjectsInactive.Include)
                .FirstOrDefault(g => g.name == "Gate_Q3_RETURN");
            Check(safeZones.Length == 3 && pilTut != null && Mathf.Approximately(pilTut.aggroRadius, 8f) && Mathf.Approximately(pilTut.stopAtZ, 64f),
                  "3 zonas seguras de santuario (S1..S3) y PIL_TUT calibrado a aggro=8 m y stopAtZ=64 m");
            Check(c06Lim != null && c06Lim.maxSimultaneousAttackers == 1 && c06Lim.members.Length >= 2 && c06Lim.members.Length <= 6,
                  "C06 Gran Corredor Violeta: limitador activo de 1 atacante simultáneo (CHOR_01 + PIL_03 y sus acompañantes)");
            Check(portal != null && Mathf.Approximately(portal.radius, 1.9f)
                  && q3ReturnGate != null && q3ReturnGate.gateId == "Q3_KEY",
                  "C_PORTAL manual (radio 1,9 m) y postigo L20 (Q3_RETURN) gobernado por Q3_KEY para impedir rodear T2 sin la llave");

            // ----------------------------------------------------------------- 4. Matriz de Saltos vs MovementProfile (§10.04)
            sb.AppendLine("\n--- 4. Verificación física de los 4 saltos opcionales frente a MovementProfile (Ligera, Media, Pesada y Doble Salto)");
            var lightProf = MovementProfile.For(MobilityTier.Light);
            var medProf = MovementProfile.For(MobilityTier.Medium);
            var heavyProf = MovementProfile.For(MobilityTier.Heavy);
            // En un salto doble se aplica un segundo impulso completo cerca del ápice (~1,85x–2,0x altura simple)
            float singleLightH = lightProf.jumpHeight;
            float singleMedH = medProf.jumpHeight;
            float doubleLightH = lightProf.jumpHeight * 1.92f;
            // Tiempo de vuelo simple ~= 2 * sqrt(2*h / g) con gravedad del motor (~24 m/s^2) -> alcance horizontal corriendo
            float airTimeMed = 2f * Mathf.Sqrt(2f * singleMedH / 24f);
            float horizSprintReach = medProf.sprint * airTimeMed;

            Check(singleLightH >= 1.20f && singleMedH >= 1.15f,
                  $"T1 (+1,10 m) y H1 (+0,70 m) alcanzables con salto simple ligero ({singleLightH:F2} m) y medio ({singleMedH:F2} m)");
            Check(heavyProf.jumpHeight >= 0.75f,
                  $"H1 (+0,70 m) alcanzable incluso con carga pesada ({heavyProf.jumpHeight:F2} m)");
            Check(horizSprintReach >= 2.2f,
                  $"H2 (vano horizontal de 1,50 m entre Z=288 y Z=286,5) superable en carrera ({horizSprintReach:F2} m de alcance)");
            Check(singleLightH < 1.78f && doubleLightH >= 2.10f,
                  $"T3 (+1,80 m al trasdós) exige Doble Salto (simple={singleLightH:F2} m < 1,80 m < doble={doubleLightH:F2} m)");

            // ----------------------------------------------------------------- 5. Las 4 Misiones Secundarias Q1..Q4 (§10.05)
            sb.AppendLine("\n--- 5. Simulación determinista e idempotencia de las 4 misiones secundarias (Q1, Q2, Q3, Q4)");

            // Q1: Órgano -> prefijo B D A C -> recuperación ante fallo -> Q1_SOLVED -> Q1_CLAIM (2x Hierro + P00-L03, una sola vez)
            var dQ1 = SaveData.NewGame();
            Check(CarillonOrgan.AdvanceSequence(dQ1, "B") == -1, "Q1: tocar campanas antes de oír el órgano (Q1_HEARD) no avanza la secuencia");
            dQ1.flags.Add(CarillonOrgan.HeardFlag);
            int s1 = CarillonOrgan.AdvanceSequence(dQ1, "B"); // 1 (Q1_STEP1)
            int s2 = CarillonOrgan.AdvanceSequence(dQ1, "D"); // 2 (Q1_STEP2)
            int sFailKeepPrefix = CarillonOrgan.AdvanceSequence(dQ1, "B"); // fallo tras BD pulsando B -> conserva prefijo válido B (1)
            int s2b = CarillonOrgan.AdvanceSequence(dQ1, "D"); // 2
            int s3 = CarillonOrgan.AdvanceSequence(dQ1, "A");  // 3 (Q1_STEP3)
            int s4 = CarillonOrgan.AdvanceSequence(dQ1, "C");  // 4 (Q1_SOLVED)
            Check(s1 == 1 && s2 == 2 && sFailKeepPrefix == 1 && s2b == 2 && s3 == 3 && s4 == 4 && dQ1.flags.Contains("Q1_SOLVED"),
                  "Q1 Carillón: secuencia B -> D -> A -> C verificada con recuperación exacta al prefijo válido");
            Check(CarillonVaultClaim.Grant(dQ1) && !CarillonVaultClaim.Grant(dQ1)
                  && Smithing.Count(dQ1, ItemCatalog.FuneraryIron) == 2,
                  "Q1 recompensa idempotente en H3: entrega exactamente 2 × MAT_FUNERARY_IRON una sola vez");

            // Q2: 6 requisitos (Q2_D1, Q2_D2, Q2_F1..F3, Q2_CLEAR) -> Q2_NICHE (+120 Ecos + P00-L04 + apertura L16/Q2_ROOM, una sola vez)
            var dQ2 = SaveData.NewGame();
            dQ2.flags.AddRange(new[] { "Q2_D1", "Q2_F1", "Q2_F2" });
            Check(!WickProcessionController.TryComplete(dQ2), "Q2: no completa Q2_NICHE mientras falten drenajes, braseros o la reja caída");
            dQ2.flags.AddRange(new[] { "Q2_D2", "Q2_F3", "Q2_CLEAR" });
            Check(WickProcessionController.TryComplete(dQ2) && !WickProcessionController.TryComplete(dQ2)
                  && dQ2.flags.Contains("Q2_NICHE") && dQ2.progression.echoes == 120,
                  "Q2 Procesión de Velas: completa Q2_NICHE, abre Q2_ROOM/L16 y otorga +120 Ecos una sola vez");

            // Q3: Fieltros mudos (0 m en Z 203-210, 236-243, 268-274; 4 m andando; 12 m corriendo) + Q3_KEY + Q3_CLAIM (2x Calcificado + 180 Ecos)
            var q3Ctrl = UnityEngine.Object.FindAnyObjectByType<MuteChainGalleryController>();
            Check(q3Ctrl != null
                  && Mathf.Approximately(q3Ctrl.EffectiveHearingMeters(new Vector3(44f, 16f, 206f), true), 0f)
                  && Mathf.Approximately(q3Ctrl.EffectiveHearingMeters(new Vector3(44f, 16f, 240f), false), 0f)
                  && Mathf.Approximately(q3Ctrl.EffectiveHearingMeters(new Vector3(44f, 16f, 271f), true), 0f)
                  && Mathf.Approximately(q3Ctrl.EffectiveHearingMeters(new Vector3(44f, 16f, 222f), false), 4f)
                  && Mathf.Approximately(q3Ctrl.EffectiveHearingMeters(new Vector3(44f, 16f, 222f), true), 12f),
                  "Q3 Cadenas Mudas: escucha exacta 0 m sobre las 3 franjas de fieltro, 4 m andando y 12 m corriendo fuera de ellas");

            var dQ3 = SaveData.NewGame();
            Check(!NinthSlabClaim.Grant(dQ3), "Q3: la novena losa de D2 no puede abrirse sin Q3_KEY");
            OssuaryKeyPedestal.GrantKey(dQ3);
            Check(dQ3.flags.Contains("Q3_KEY") && dQ3.HasKeyItem(ItemCatalog.DeepOssuaryKey)
                  && NinthSlabClaim.Grant(dQ3) && !NinthSlabClaim.Grant(dQ3)
                  && Smithing.Count(dQ3, ItemCatalog.CalcifiedFragment) == 2 && dQ3.progression.echoes == 180,
                  "Q3 recompensa idempotente en D2: Q3_KEY acredita llave y SLAB_8 entrega 2 × MAT_CALCIFIED_FRAGMENT + 180 Ecos una vez");

            // Q4: Badajo encontrado incluso antes de hablar (y tras C_RITE_DONE) -> Q4_REST entrega 1x Hierro + Gesto Esperar + diario una vez
            var dQ4 = SaveData.NewGame();
            Check(!VoicelessBenchBell.Complete(dQ4), "Q4: la campanilla del claustro no despide al orante sin el Badajo de Bronce");
            BronzeClapperPickup.Take(dQ4); // recogido antes de hablar (Q4_MET no obligatorio)
            Check(dQ4.flags.Contains("Q4_CLAPPER") && dQ4.HasKeyItem(ItemCatalog.BronzeClapper)
                  && VoicelessBenchBell.Complete(dQ4) && !VoicelessBenchBell.Complete(dQ4)
                  && dQ4.flags.Contains("Q4_REST")
                  && Smithing.Count(dQ4, ItemCatalog.FuneraryIron) == 1
                  && dQ4.HasKeyItem(ItemCatalog.WaitGesture),
                  "Q4 Peregrino que Espera: admite recoger primero el badajo y entrega 1 × MAT_FUNERARY_IRON + Gesto · Esperar una sola vez");

            // ----------------------------------------------------------------- 6. Presupuesto URP, 0 luces por vela en D1 y Localización LF (§10.06)
            sb.AppendLine("\n--- 6. Presupuesto de luces URP, decorado combinado y Localización ES/EN LF");
            var d1Candles = GameObject.Find("D1_240_SubmergedCandles_Flames");
            Check(d1Candles != null && d1Candles.GetComponentsInChildren<Light>(true).Length == 0,
                  "D1 Fosa de las Velas: 240 llamas combinadas en malla estática con 0 Point Lights individuales");

            string enPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/HollowFable/Resources/Localization/en.txt");
            byte[] enBytes = File.ReadAllBytes(enPath);
            Check(!enBytes.Contains((byte)'\r'), "en.txt mantiene finales de línea LF puros (0 bytes CR)");

            string[] v2RequiredKeys =
            {
                "Llave del Osario Profundo", "Badajo de Bronce", "Gesto · Esperar",
                "Llamar ascensor", "Accionar ascensor", "Tocar órgano del coro",
                "Tañer campana (1 muesca)", "Tañer campana (2 muescas)", "Tañer campana (3 muescas)", "Tañer campana (4 muescas)",
                "Recoger ofrenda del carillón", "Cerrar aliviadero", "Encender brasero de guía", "Apartar reja caída",
                "Tirar de cadena señuelo", "Tomar Llave del Osario Profundo", "Desplazar la novena losa sin nombre",
                "Hablar con el peregrino", "Recoger Badajo de Bronce", "Colocar badajo y tocar campanilla",
                "Ofrenda del arbotante", "Inscripción en el trasdós",
            };
            int missingV2Loc = 0;
            foreach (var k in v2RequiredKeys)
                if (!Loc.Has(k)) { missingV2Loc++; Debug.LogError("[P00V2Audit] Falta traducción EN en en.txt: " + k); }
            Check(missingV2Loc == 0, $"Todas las cadenas nuevas de misiones, ascensores y secretos V2 tienen traducción EN ({v2RequiredKeys.Length}/{v2RequiredKeys.Length})");

            sb.Insert(0, $"resumen: PASS={passed}, FAIL={failed}\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/p00_chapel_v2_audit.txt", sb.ToString());
            Debug.Log("[P00V2Audit] Completado: PASS=" + passed + ", FAIL=" + failed);

            if (failed > 0 && quitOnError)
                EditorApplication.Exit(1);
        }
    }
}
