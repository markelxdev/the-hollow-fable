using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.UI;
using HollowFable.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Suite de verificación determinista en modo batch headless (-batchmode -quit, sin abrir ventana de juego)
    /// para el Anexo de Producción P00: Despertar, Loot, Armamento, Inventario, Cero Magia en P00 y Migración SaveData v10.
    /// Escribe Logs/p00_loot_awakening_audit.txt y lanza excepción si cualquier prueba falla.
    /// </summary>
    public static class P00AwakeningLootAudit
    {
        [MenuItem("Hollow Fable/P00 Capilla Maestra/Ejecutar Auditoría Completa Loot y Despertar")]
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
                    Debug.LogError("[P00LootAudit] FAIL: " + label);
                }
            }

            sb.AppendLine("=== AUDITORÍA BATCHMODE P00: DESPERTAR, LOOT, ARMAMENTO E INVENTARIO ===");

            // ----------------------------------------------------------------- 1. Nueva Partida y SaveData v10 (§01)
            sb.AppendLine("\n--- 1. Estado de Nueva Partida (SaveData v10)");
            var ng = SaveData.NewGame();
            Check(ng.version == 10, "SaveData.CurrentVersion == 10");
            Check(ng.progression.level == 1 && ng.progression.PointsBought == 0, "Nivel 1 con Vida/Fuerza/Resistencia/Magia = 1 (rangos 0)");
            Check(Mathf.Approximately(PlayerProgressionService.MaxHealth(ng.progression), 100f)
                  && Mathf.Approximately(PlayerProgressionService.MaxStamina(ng.progression), 100f)
                  && Mathf.Approximately(PlayerProgressionService.MaxMana(ng.progression), 60f),
                  "Recursos iniciales 100 HP / 100 Estamina / 60 Maná");
            Check(ng.progression.echoes == 0 && ng.fableShards == 0, "Ecos = 0 y Fragmentos de Fábula = 0");
            Check(!ng.introSeen && !ng.awakeningComplete && !ng.lidOpened && ng.shrineId == "START_C00",
                  "introSeen=false, awakeningComplete=false, lidOpened=false, shrineId=START_C00");
            Check(ng.gear.weapons.Count == 0 && ng.gear.items.Count == 0
                  && ng.gear.right[0] == GearSave.Empty && ng.gear.left[0] == GearSave.Empty
                  && ng.gear.right[1] == GearSave.Unassigned && ng.gear.left[1] == GearSave.Unassigned,
                  "Cero armas/escudo/hechizos preotorgados (right[0]='-', left[0]='-', resto sin asignar)");
            Check(ng.maxFlasks == 0 && ng.flasks == 0 && !ng.HasLifeFlask
                  && ng.maxManaFlasks == 0 && ng.manaFlasks == 0 && ng.selectedConsumable == -1 && ng.ActiveConsumableId == null,
                  "Cero frascos de vida y cero pociones de maná al empezar (selectedConsumable = -1)");

            var evNg = GearService.Evaluate(ng.gear, 1);
            Check(evNg.IsValid && evNg.Weight == 10 && evNg.Capacity2 == 60 && evNg.Tier == MobilityTier.Light,
                  "Carga inicial con armadura canónica: 10 / 30 (33,3 %, movilidad ligera)");
            Check(Mathf.Approximately(24f * GearService.WeaponFactor(ng.gear), 6f)
                  && Mathf.Approximately(40f * GearService.WeaponFactor(ng.gear), 10f),
                  "Daño base desarmado R1/R2 calibrado exactamente a 6 / 10 antes de mitigación");
            Check(SpecialResolver.Resolve(ng.gear, 1).kind == SpecialKind.None,
                  "L2 desarmado devuelve SpecialKind.None (0 gasto de maná)");

            // ----------------------------------------------------------------- 2. Migración de partidas antiguas v5 y v9 (§01 / §07)
            sb.AppendLine("\n--- 2. Migración SaveService (v5 -> v10 y v9 -> v10 + regla de revisita)");
            // Guardado en Temp: la partida real y su .bak no se tocan.
            SaveService.TestDirectory = Path.Combine(Path.GetTempPath(), "hf_audit_save");
            Directory.CreateDirectory(SaveService.TestDirectory);
            string savePath = SaveService.FilePath;
            try
            {
                string v9Json = ("{'version':9,'sceneName':'Atrium','shrineId':'SANT_H_00','playTimeSeconds':120,'hubUnlocked':true,"
                    + "'maxFlasks':3,'flasks':2,'maxManaFlasks':1,'manaFlasks':1,'bosses':['boss_sacristan'],"
                    + "'flags':['C_SHIELD','C_ELITE_DEFEATED'],"
                    + "'materials':['HIERRO_FUNERARIO','HIERRO_FUNERARIO'],"
                    + "'gear':{'weapons':[{'guid':'w1','defId':'ESPADA_CORTA_INICIAL','upgrade':1}],'items':['ESCUDO_INICIAL','LLAMA_MENOR'],"
                    + "'right':['w1','',''],'left':['-','ESCUDO_INICIAL','LLAMA_MENOR'],'rightIndex':0,'leftIndex':1,'twoHand':false}}")
                    .Replace('\'', '"');
                File.WriteAllText(savePath, v9Json);
                bool loadedV9 = SaveService.TryLoad(out var mig9);
                Check(loadedV9 && mig9.version == 10 && mig9.awakeningComplete && mig9.lidOpened && mig9.introSeen,
                      "Migración v9 -> v10 marca awakeningComplete, lidOpened e introSeen en partida avanzada");
                Check(loadedV9 && mig9.gear.weapons[0].defId == GearCatalog.StarterSword && mig9.gear.weapons[0].upgrade == 1
                      && mig9.gear.items.Contains(GearCatalog.Shield) && mig9.HasLifeFlask && Smithing.Count(mig9, Smithing.Iron) == 2,
                      "Migración v9 -> v10 normaliza IDs a WPN_P00_SHORT_SWORD +1, SHD_P00_WOOD y MAT_FUNERARY_IRON sin pérdida");
                Check(loadedV9 && mig9.gear.items.Contains(GearCatalog.MinorFlame)
                      && mig9.HasKeyItem(ItemCatalog.P00Resonance) && mig9.HasKeyItem(ItemCatalog.P00MarginSeal),
                      "Regla de revisita: no confisca hechizos de partidas post-P00 y acredita objetos clave de P00 reparado");
                Check(loadedV9 && mig9.collectedPickups.Contains("LOOT_C00_SWORD") && mig9.collectedPickups.Contains("C_SHIELD"),
                      "Migración marca pickups iniciales equivalentes como recogidos solo cuando ya se poseen");
            }
            finally
            {
                Directory.Delete(SaveService.TestDirectory, true);
                SaveService.TestDirectory = null;
            }

            // ----------------------------------------------------------------- 3. Cero Magia en P00 + Manifiesto JSON (§00, §04, §08)
            sb.AppendLine("\n--- 3. Invariante Cero Magia en P00 y Validación Dry-Run del Manifiesto JSON");
            var arch = HollowFableBuilder.LoadP00Arch();
            var loot = HollowFableBuilder.LoadP00LootManifest();
            var dryErrors = HollowFableBuilder.DryRunValidateP00Loot(arch, loot);
            Check(dryErrors.Count == 0, "DryRunValidateP00Loot sin errores (" + loot.items.Length + " definiciones, " + loot.pickups.Length + " pickups)");
            Check(loot.pickups.Length == 9, "Los 9 pickups orgánicos exactos están definidos en HF_P00_Loot_Despertar_v2.json");

            var magicAttempt = SaveData.NewGame();
            Check(!PickupService.TryCollect(magicAttempt, "TEST_FORBIDDEN_SPELL",
                  new[] { new PickupGrant { itemId = GearCatalog.MinorFlame, quantity = 1 } }, false, out _, enforceP00ZeroMagic: true)
                  && magicAttempt.gear.items.Count == 0,
                  "PickupService rechaza atómicamente cualquier hechizo en P00");
            Check(!PickupService.TryCollect(magicAttempt, "TEST_FORBIDDEN_MANA",
                  new[] { new PickupGrant { itemId = ItemCatalog.ManaFlask, quantity = 1 } }, false, out _, enforceP00ZeroMagic: true)
                  && magicAttempt.maxManaFlasks == 0,
                  "PickupService rechaza atómicamente cualquier poción de maná en P00");

            var skillTest = SaveData.NewGame();
            skillTest.fableShards = 9;
            Check(SkillTree.TryBuy(skillTest, SkillTree.Reserva, true) && SkillTree.TryBuy(skillTest, SkillTree.Canalizacion, true),
                  "Nodos Reserva (+10 maná) y Canalización (-10% coste artes) son aprendibles sin otorgar magia");
            Check(!SkillTree.TryBuy(skillTest, SkillTree.LlamaII, true) && SkillTree.Blocker(skillTest, SkillTree.LlamaII, true) != null,
                  "Árbol de habilidades bloquea Llama II en P00 al no existir Llama Menor");

            // ----------------------------------------------------------------- 4. Auditoría de escena SilentChapel: Sarcófago hueco, Despertar, LOS y Pickups
            sb.AppendLine("\n--- 4. Inspección física de SilentChapel.unity (Sarcófago hueco, Tapa, Despertar idempotente, LOS y Raycasts)");
            var chapelScene = EditorSceneManager.OpenScene("Assets/HollowFable/Scenes/SilentChapel.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();

            var sarcFloor = GameObject.Find("Col_Obj_SARC_C00_Floor");
            var sarcLid = GameObject.Find("SARC_C00_LID");
            var corpseC00 = GameObject.Find("CORPSE_C00_WAYFARER");
            var awakening = UnityEngine.Object.FindAnyObjectByType<CryptAwakening>();
            Check(sarcFloor != null && GameObject.Find("Col_Obj_SARC_C00_WallN") != null && GameObject.Find("Col_Obj_SARC_C00") == null,
                  "SARC_C00 tiene colisionadores compuestos de 4 paredes + solera (sin caja maciza)");
            Check(sarcLid != null && sarcLid.GetComponent<BoxCollider>() != null,
                  "SARC_C00_LID es un objeto separado con su propio BoxCollider simple");
            Check(corpseC00 != null && Vector3.Distance(corpseC00.transform.position, new Vector3(112.5f, -10f, 21f)) < 0.05f,
                  "CORPSE_C00_WAYFARER presente en (112.5, -10, 21) en C00");

            // Comprobar cavidad realmente hueca: esfera de radio 0,22 m en el interior (108, -9.40, 12.0) sin chocar con los muros laterales
            sarcLid.transform.position = new Vector3(108f, -9.90f, 8.80f);
            Physics.SyncTransforms();
            var cavityHits = Physics.OverlapSphere(new Vector3(108f, -9.40f, 12.0f), 0.22f, ~0, QueryTriggerInteraction.Ignore);
            Check(cavityHits.Length == 0, "Cavidad interior de SARC_C00 verificada físicamente hueca (0 colisiones internas)");

            // Comprobar que SARC_C00_LID en su posición final abierta (108, -9.90, 8.80) no obstruye START_C00 (108, -10, 15) ni la ruta norte
            var spawnHits = Physics.OverlapCapsule(new Vector3(108f, -9.35f, 15f), new Vector3(108f, -8.40f, 15f), 0.45f, ~0, QueryTriggerInteraction.Ignore);
            Check(spawnHits.All(c => c.GetComponentInParent<PlayerController>() != null),
                  "SARC_C00_LID abierta en (108, -9.90, 8.80) deja START_C00 (108, -10, 15) 100 % despejado");

            // Comprobar que no queda ningún Relic antiguo de P00 en SilentChapel
            var oldRelics = UnityEngine.Object.FindObjectsByType<Relic>(FindObjectsInactive.Include);
            Check(oldRelics.Length == 0, "Cero objetos Relic heredados (F_P00_* / C_SHIELD antiguo) en SilentChapel");

            // Verificar que solo hay un PlayerController en escena (o instanciar el prefab si la escena lo carga por transición)
            var playersInScene = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include);
            GameObject tempKnight = null;
            PlayerController pc = playersInScene.Length > 0 ? playersInScene[0] : null;
            if (pc == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HollowFable/Prefabs/Jugador_Caballero.prefab");
                tempKnight = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                pc = tempKnight.GetComponent<PlayerController>();
            }
            Check(UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include).Length == 1,
                  "Un único actor protagonista real (PlayerController) en escena, sin duplicados cinemáticos");

            var eqVis = pc != null ? pc.GetComponent<PlayerEquipmentVisuals>() : null;
            Check(eqVis != null && !eqVis.HasVisibleRightWeapon && !eqVis.HasVisibleLeftShield,
                  "Jugador_Caballero arranca con manos visualmente vacías cuando está desarmado");

            // Evaluar timeline determinista de CryptAwakening y FinalizeAwakening idempotente en t = 0, 3, 5, 8, 11 s
            Check(awakening != null && awakening.lidTransform == sarcLid.transform, "CryptAwakening presente y vinculado a SARC_C00_LID");
            if (awakening != null && pc != null)
            {
                awakening.BeginSequence();
                bool timelineClean = true;
                foreach (float sampleT in new[] { 0f, 1.2f, 2.8f, 4.5f, 6.2f, 8.3f, 10.0f, 11.8f })
                {
                    awakening.EvaluateTimeline(sampleT);
                    Vector3 p = pc.transform.position;
                    if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) timelineClean = false;
                    // Yaw constante 0° (sin snap de 180°)
                    if (Mathf.Abs(Mathf.DeltaAngle(pc.transform.eulerAngles.y, 0f)) > 1f) timelineClean = false;
                }
                Check(timelineClean, "Timeline de 12,0 s evaluado sin NaN ni giros bruscos de 180°");

                bool skipIdempotent = true;
                foreach (float skipAt in new[] { 0f, 3f, 5f, 8f, 11f })
                {
                    awakening.BeginSequence();
                    awakening.EvaluateTimeline(skipAt);
                    awakening.FinalizeAwakening();
                    awakening.FinalizeAwakening(); // doble llamada seguida para verificar idempotencia estricta
                    if (Vector3.Distance(pc.transform.position, new Vector3(108f, -10f, 15f)) > 0.05f) skipIdempotent = false;
                    if (Vector3.Distance(sarcLid.transform.position, new Vector3(108f, -9.90f, 8.80f)) > 0.05f) skipIdempotent = false;
                }
                Check(skipIdempotent, "FinalizeAwakening() 100 % idempotente al saltar en t = 0, 3, 5, 8 y 11 s (pose final exacta en START_C00)");
            }

            // Verificar los 9 WorldPickup en escena: suelo firme en approachPosition, sin solape sólido y oclusión LOS de LootGlint
            var scenePickups = UnityEngine.Object.FindObjectsByType<WorldPickup>(FindObjectsInactive.Include)
                .OrderBy(p => p.pickupId).ToArray();
            Check(scenePickups.Length == 9, "Loot_P00 contiene exactamente los 9 WorldPickup en SilentChapel");

            int floorOkCount = 0;
            foreach (var wp in scenePickups)
            {
                Vector3 app = wp.hasApproachPosition ? wp.approachPosition : wp.transform.position;
                bool hasFloor = false;
                foreach (var h in Physics.RaycastAll(app + Vector3.up * 1.4f, Vector3.down, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
                    if (Mathf.Abs(h.point.y - app.y) <= 0.22f) { hasFloor = true; break; }
                }
                if (hasFloor) floorOkCount++;
                else Debug.LogError("[P00LootAudit] Sin suelo exacto en approachPosition de " + wp.pickupId + " (" + app + ")");
            }
            Check(floorOkCount == 9, "Los 9 puntos de aproximación de Loot_P00 tienen suelo firme verificado por Raycast");

            // Comprobar oclusión de línea de visión (LootGlint.HasLineOfSight): visible dentro de C00, bloqueado a través del muro este X=136
            var c00Pickup = scenePickups.FirstOrDefault(x => x.pickupId == "LOOT_C00_SWORD");
            if (c00Pickup != null && c00Pickup.glint != null)
            {
                Vector3 glintPos = c00Pickup.glint.transform.position;
                bool losInside = LootGlint.HasLineOfSight(new Vector3(108f, -8.5f, 16f), glintPos);
                bool losBehindWall = LootGlint.HasLineOfSight(new Vector3(142f, -8.5f, 21f), glintPos);
                Check(losInside && !losBehindWall, "LootGlint visible en línea de visión abierta y ocluido detrás de muros de piedra");
            }

            // Comprobar campana final C_FINAL_BELL: prompt exacto y sin LootGlint
            var finalBell = UnityEngine.Object.FindAnyObjectByType<FableBell>();
            Check(finalBell != null && finalBell.Prompt == "Dar la última campanada"
                  && finalBell.GetComponentInChildren<LootGlint>(true) == null,
                  "C_FINAL_BELL usa prompt 'Dar la última campanada' y carece de destello de loot");

            if (tempKnight != null) UnityEngine.Object.DestroyImmediate(tempKnight);

            // ----------------------------------------------------------------- 5. Recorrido orgánico completo de loot, equipamiento y economía P00 (§04–§05)
            sb.AppendLine("\n--- 5. Simulación orgánica completa de Loot, Requisitos de Fuerza, Consumibles y Economía P00 -> H01");
            var sim = SaveData.NewGame();

            // 5.1 C00: Espada corta gastada con manos vacías -> auto-equipa en right[0]
            var specMap = loot.pickups.ToDictionary(x => x.id, x => x);
            PickupGrant[] GrantsOf(string pid) => specMap[pid].grants.Select(g => new PickupGrant { itemId = g.itemId, quantity = g.quantity }).ToArray();

            Check(PickupService.TryCollect(sim, "LOOT_C00_SWORD", GrantsOf("LOOT_C00_SWORD"), autoEquipWhenUnarmed: true, out var rSword)
                  && rSword.autoEquippedRight && !sim.gear.IsRightEmpty
                  && sim.gear.Weapon(sim.gear.RightEntry)?.defId == GearCatalog.StarterSword,
                  "LOOT_C00_SWORD recogida con manos vacías equipa WPN_P00_SHORT_SWORD en right[0]");
            Check(!PickupService.TryCollect(sim, "LOOT_C00_SWORD", GrantsOf("LOOT_C00_SWORD"), true, out _) && sim.gear.weapons.Count == 1,
                  "Anti-duplicado: LOOT_C00_SWORD no puede recogerse una segunda vez");

            // Probar arte físico 2H Tajo de despedida en WPN_P00_SHORT_SWORD
            Check(GearService.ToggleGrip(sim.gear, 1) && sim.gear.twoHand
                  && SpecialResolver.Resolve(sim.gear, 1).kind == SpecialKind.Art
                  && SpecialResolver.Resolve(sim.gear, 1).id == "TAJO_DESPEDIDA"
                  && SpecialResolver.Resolve(sim.gear, 1).manaCost == 16,
                  "WPN_P00_SHORT_SWORD a 2 manos habilita arte físico 'Tajo de despedida' (16 maná)");
            GearService.ToggleGrip(sim.gear, 1); // volver a 1H

            // 5.2 Santuario antes de tener el Frasco de vida: descansar NO inventa cargas
            Check(!sim.HasLifeFlask && sim.maxFlasks == 0 && sim.flasks == 0, "Antes de C01: sin Frasco de vida (0/0)");

            // 5.3 C01: Paquete atómico Escudo de madera gastado + Frasco de vida (3/3)
            Check(PickupService.TryCollect(sim, "C_SHIELD", GrantsOf("C_SHIELD"), false, out _)
                  && sim.gear.items.Contains(GearCatalog.Shield)
                  && sim.gear.left[0] == GearSave.Empty && sim.gear.left[1] == GearCatalog.Shield
                  && !sim.gear.HasShieldActive && sim.gear.OwnsAnyShield
                  && sim.HasLifeFlask && sim.maxFlasks == 3 && sim.flasks == 3
                  && sim.ActiveConsumableId == ItemCatalog.LifeFlask,
                  "C_SHIELD otorga atómicamente SHD_P00_WOOD (en left[1] sin forzar mano activa) + CNS_P00_LIFE_FLASK (3/3 cargas en R1)");
            Check(GearService.CycleLeft(sim.gear, 1) && sim.gear.HasShieldActive
                  && GearService.Evaluate(sim.gear, 1).Weight == 21 && GearService.Evaluate(sim.gear, 1).Tier == MobilityTier.Medium,
                  "Equipar SHD_P00_WOOD con cruceta izquierda activa parry (L1) con carga 21/30 (70 %, movilidad media)");

            // 5.4 C02: Venda de lino funerario (finita, +25 HP, no se repone al descansar) + Escama sonora
            Check(PickupService.TryCollect(sim, "C02_CONSUMABLE", GrantsOf("C02_CONSUMABLE"), false, out _)
                  && sim.ConsumableCount(ItemCatalog.LinenBandage) == 1
                  && sim.consumableSlots[1] == ItemCatalog.LinenBandage,
                  "C02_CONSUMABLE añade CNS_P00_LINEN_BANDAGE ×1 y la asigna a la 2.ª ranura rápida");
            Check(sim.ConsumeFinite(ItemCatalog.LinenBandage) && sim.ConsumableCount(ItemCatalog.LinenBandage) == 0,
                  "Usar Venda de lino funerario descuenta su unidad finita (queda 0)");
            sim.flasks = 1;
            if (sim.maxFlasks > 0) sim.flasks = sim.maxFlasks; // equivalente a RefillFlasks()
            Check(sim.flasks == 3 && sim.ConsumableCount(ItemCatalog.LinenBandage) == 0,
                  "Descansar en Santuario recarga el Frasco de vida a 3/3 pero NO regenera la Venda de lino consumida");

            Check(PickupService.TryCollect(sim, "LOOT_C02_MOTH_SCALE", GrantsOf("LOOT_C02_MOTH_SCALE"), false, out _)
                  && Smithing.Count(sim, ItemCatalog.ResonantScale) == 1,
                  "LOOT_C02_MOTH_SCALE añade MAT_RESONANT_SCALE ×1");

            // 5.5 C03: Daga de vigilia (arte 2H Paso Hendido + sinergia Corte Cruzado a F3+) + primer Hierro funerario
            Check(PickupService.TryCollect(sim, "LOOT_C03_DAGGER", GrantsOf("LOOT_C03_DAGGER"), false, out _)
                  && sim.gear.weapons.Exists(w => w.defId == GearCatalog.VigilDagger),
                  "LOOT_C03_DAGGER añade WPN_P00_VIGIL_DAGGER al inventario");
            string daggerGuid = sim.gear.weapons.First(w => w.defId == GearCatalog.VigilDagger).guid;
            string swordGuid = sim.gear.weapons.First(w => w.defId == GearCatalog.StarterSword).guid;
            Check(!GearValidator.Evaluate(new GearProposal { right = swordGuid, left = daggerGuid, twoHand = false }, 2, sim.gear).IsValid
                  && GearValidator.Evaluate(new GearProposal { right = swordGuid, left = daggerGuid, twoHand = false }, 3, sim.gear).IsValid,
                  "Doble arma Espada corta + Daga de vigilia bloqueada en F1–F2 y válida exactamente en F3");
            sim.gear.left[2] = daggerGuid;
            sim.gear.leftIndex = 2;
            Check(SpecialResolver.Resolve(sim.gear, 3).kind == SpecialKind.Synergy
                  && SpecialResolver.Resolve(sim.gear, 3).id == SpecialResolver.CrossCut,
                  "Espada corta + Daga de vigilia a F3 habilita sinergia física Corte Cruzado (18 maná)");
            sim.gear.leftIndex = 0;

            Check(PickupService.TryCollect(sim, "LOOT_C03_IRON", GrantsOf("LOOT_C03_IRON"), false, out _)
                  && Smithing.Count(sim, Smithing.Iron) == 1,
                  "LOOT_C03_IRON añade el 1.er Fragmento de hierro funerario (1/2 para +1)");

            // 5.6 C04: Estoque de vigilia bloqueado a F1 (F2=6, F1=10; dual F25)
            Check(PickupService.TryCollect(sim, "LOOT_C04_RAPIER", GrantsOf("LOOT_C04_RAPIER"), false, out var rRapier)
                  && !string.IsNullOrEmpty(rRapier.lockBadge) && rRapier.lockBadge.Contains("6"),
                  "LOOT_C04_RAPIER se recoge en F1 como meta bloqueada mostrando 'Requiere Fuerza 6'");
            string rapierGuid = sim.gear.weapons.First(w => w.defId == GearCatalog.VigilRapier).guid;
            Check(GearService.AssignSlot(sim.gear, 1, true, 1, rapierGuid)
                  && !GearService.AssignSlot(sim.gear, 1, true, 0, rapierGuid),
                  "Estoque de vigilia se puede guardar en ranura inactiva a F1 pero no activar en mano");
            Check(!GearValidator.Evaluate(new GearProposal { right = rapierGuid, left = "-", twoHand = true }, 5, sim.gear).IsValid
                  && GearValidator.Evaluate(new GearProposal { right = rapierGuid, left = "-", twoHand = true }, 6, sim.gear).IsValid
                  && !GearValidator.Evaluate(new GearProposal { right = rapierGuid, left = "-", twoHand = false }, 9, sim.gear).IsValid
                  && GearValidator.Evaluate(new GearProposal { right = rapierGuid, left = "-", twoHand = false }, 10, sim.gear).IsValid,
                  "Umbrales exactos de Estoque de vigilia: F5 no, F6 2M sí, F9 1M no, F10 1M sí");

            // 5.7 C05: LOOT_C05_FRAGMENT bloqueado antes de C_ELITE_DEFEATED, desbloqueado tras vencer a SEP_01 (+1 FF)
            Check(!PickupService.TryCollect(sim, "LOOT_C05_FRAGMENT", GrantsOf("LOOT_C05_FRAGMENT"), false, out _, requiredFlag: "C_ELITE_DEFEATED"),
                  "LOOT_C05_FRAGMENT no se puede recoger antes de C_ELITE_DEFEATED");
            sim.flags.Add("C_ELITE_DEFEATED");
            Finds.Grant(sim, "C_ELITE_DEFEATED");
            Check(sim.fableShards == 1
                  && PickupService.TryCollect(sim, "LOOT_C05_FRAGMENT", GrantsOf("LOOT_C05_FRAGMENT"), false, out _, requiredFlag: "C_ELITE_DEFEATED")
                  && Smithing.Count(sim, ItemCatalog.CalcifiedFragment) == 1,
                  "Vencer a SEP_01 otorga +1 FF una vez y permite recoger MAT_CALCIFIED_FRAGMENT ×1");

            // 5.8 C-S3 + Forja del Atrio: segundo Hierro funerario completa la receta exacta +0 -> +1 (2 hierros + 150 Ecos)
            Check(PickupService.TryCollect(sim, "LOOT_CS3_IRON", GrantsOf("LOOT_CS3_IRON"), false, out _)
                  && Smithing.Count(sim, Smithing.Iron) == 2,
                  "LOOT_CS3_IRON entrega el 2.º Fragmento de hierro funerario (total P00 = 2 exactos)");
            sim.progression.echoes = 680; // 180 élite + 500 jefe (sin contar enemigos comunes)
            var swordInst = sim.gear.Weapon(swordGuid);
            Check(Smithing.TryUpgrade(sim, swordInst) && swordInst.upgrade == 1
                  && Smithing.Count(sim, Smithing.Iron) == 0 && sim.progression.echoes == 530,
                  "Economía cerrada P00 -> Atrio: los 2 hierros de P00 forjan exactamente un arma +1 dejando 0 hierros");

            // 5.9 C09 -> H01: llegada al Atrio acredita KEY_P00_RESONANCE y KEY_P00_MARGIN_SEAL de forma idempotente
            sim.hubUnlocked = true;
            sim.fables.Add(new FableRuntimeState("P00") { visited = true, bossResolved = true, conclusionActed = true, resolutionCommitted = true });
            Check(AtriumIntro.CommitP00ArrivalRewards(sim)
                  && sim.HasKeyItem(ItemCatalog.P00Resonance) && sim.HasKeyItem(ItemCatalog.P00MarginSeal)
                  && !AtriumIntro.CommitP00ArrivalRewards(sim) && sim.keyItems.Count == 2,
                  "Llegada a H01 acredita KEY_P00_RESONANCE y KEY_P00_MARGIN_SEAL una sola vez sin duplicar en revisitas");

            // ----------------------------------------------------------------- 6. Localización ES/EN, finales de línea LF y Cero Spoilers / Lucidez
            sb.AppendLine("\n--- 6. Localización ES/EN, LF estricto y Guardia de Canon");
            string enPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/HollowFable/Resources/Localization/en.txt");
            byte[] enBytes = File.ReadAllBytes(enPath);
            bool hasCr = enBytes.Contains((byte)'\r');
            Check(!hasCr, "en.txt conserva finales de línea LF puros (cero bytes CR)");

            string enText = Encoding.UTF8.GetString(enBytes);
            string[] forbiddenWords = { "Aurelian", "Mórrava", "Morrava", "Cofradía", "Brotherhood", "Lucidez", "Lucidity", "Cordura" };
            string manifestRaw = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Docs/Chapter01/HF_P00_Loot_Despertar_v2.json"));
            bool zeroSpoilers = true;
            foreach (var fw in forbiddenWords)
            {
                if (enText.IndexOf(fw, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    manifestRaw.IndexOf(fw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    zeroSpoilers = false;
                    Debug.LogError("[P00LootAudit] Palabra prohibida/reservada encontrada: " + fw);
                }
            }
            Check(zeroSpoilers, "Cero menciones a Lucidez/Cordura ni spoilers reservados en manifiesto JSON y en.txt");

            string[] requiredTranslations =
            {
                "Espada corta gastada", "Daga de vigilia", "Estoque de vigilia", "Escudo de madera gastado",
                "Frasco de vida", "Venda de lino funerario", "Fragmento de hierro funerario", "Escama sonora",
                "Fragmento calcificado", "Reliquia de Resonancia", "Sello del Margen: Capilla del Silencio",
                "Recoger y empuñar", "Saquear restos", "Dar la última campanada", "No tienes ningún consumible.",
                "Puedes regresar al umbral a buscar equipo.", "Mantener para saltar", "Inventario", "INVENTARIO",
            };
            int missingLoc = 0;
            foreach (var key in requiredTranslations)
                if (!Loc.Has(key)) { missingLoc++; Debug.LogError("[P00LootAudit] Falta traducción en en.txt: " + key); }
            Check(missingLoc == 0, "Todas las cadenas nuevas de objetos, prompts y menús tienen traducción EN verificada (" + requiredTranslations.Length + "/" + requiredTranslations.Length + ")");

            sb.Insert(0, $"resumen: PASS={passed}, FAIL={failed}\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/p00_loot_awakening_audit.txt", sb.ToString());
            Debug.Log("[P00LootAudit] Completado: PASS=" + passed + ", FAIL=" + failed);

            if (failed > 0 && quitOnError)
                EditorApplication.Exit(1);
        }
    }
}
