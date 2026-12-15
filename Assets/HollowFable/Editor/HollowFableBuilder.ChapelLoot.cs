using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Anexo de Producción P00 (Edición 1.0) — Despertar en sarcófago hueco (<c>SARC_C00</c> + <c>SARC_C00_LID</c>),
    /// mallas N64 de armamento/escudo/consumibles/materiales compartidas entre manos y mundo,
    /// importador del manifiesto <c>Docs/Chapter01/HF_P00_Loot_Despertar_v1.json</c> como overlay <c>Loot_P00</c>
    /// y validador dry-run sin alterar la arquitectura primaria de las 13 salas.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string P00LootJsonPath = "Docs/Chapter01/HF_P00_Loot_Despertar_v2.json";

        // --------------------------------------------------- esquema JSON HF_P00_Loot_Despertar_v1

#pragma warning disable 0649
        [Serializable]
        internal sealed class P00LootFile
        {
            public string schemaVersion;
            public string fableId;
            public string sceneName;
            public float protagonistHeightMeters;
            public bool zeroMagicInP00;
            public P00AwakeningSpec awakening;
            public P00ItemSpec[] items;
            public P00CorpseSpec[] corpses;
            public P00PickupSpec[] pickups;
            public P00RewardEventSpec[] rewardEvents;
        }

        [Serializable]
        internal sealed class P00CameraKeyframe
        {
            public float[] position;
            public float[] lookAt;
        }

        [Serializable]
        internal sealed class P00AwakeningSpec
        {
            public string sarcophagusId;
            public string lidId;
            public float[] sarcophagusCenter;
            public float[] sarcophagusOuterSize;
            public float[] cavityInnerSize;
            public float cavityFloorY;
            public float rimY;
            public float lidClosedTopY;
            public float lidThickness;
            public float[] lidOpenPosition;
            public float lidOpenPitch;
            public float[] lieAnchorPosition;
            public float lieYaw;
            public float[] stepOutNorthPosition;
            public string finalSpawnId;
            public float[] finalSpawnPosition;
            public float finalSpawnYaw;
            public float durationSeconds;
            public P00CameraKeyframe cameraA;
            public P00CameraKeyframe cameraB;
        }

        [Serializable]
        internal sealed class P00ItemSpec
        {
            public string id;
            public string category;
            public string weaponFamily;
            public string nameEs;
            public string nameEn;
            public string descEs;
            public string descEn;
            public int weight;
            public int f2;
            public int f1;
            public int baseDamage;
            public string artId;
            public int artManaCost;
            public int healHp;
            public int maxCharges;
            public float useDuration;
            public float commitSeconds;
            public bool rechargeableAtShrine;
            public string meshStyle;
        }

        [Serializable]
        internal sealed class P00CorpseSpec
        {
            public string id;
            public string zone;
            public float[] position;
            public float[] size;
            public float yaw;
            public bool blocking;
        }

        [Serializable]
        internal sealed class P00GrantSpec
        {
            public string itemId;
            public int quantity;
        }

        [Serializable]
        internal sealed class P00PickupSpec
        {
            public string id;
            public string zone;
            public string reusesAnchor;
            public string corpseId;
            public float[] visualPosition;
            public float[] visualEuler;
            public float[] interactionPosition;
            public float[] approachPosition;
            public float radius;
            public float[] glintOffset;
            public string promptEs;
            public string emptyHandPromptEs;
            public bool autoEquipWhenUnarmed;
            public string requiredFlag;
            public bool preUnlockAmbientReflection;
            public bool linenClothBase;
            public P00GrantSpec[] grants;
        }

        [Serializable]
        internal sealed class P00RewardEventSpec
        {
            public string id;
            public string triggerFlag;
            public int fableShards;
            public int echoesFromActor;
            public string unlocksPickupId;
            public string[] keyItems;
        }
#pragma warning restore 0649

        internal static P00LootFile LoadP00LootManifest()
        {
            string projRoot = Path.GetDirectoryName(Application.dataPath);
            string fullPath = Path.Combine(projRoot, P00LootJsonPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("No se encontró el manifiesto P00 Loot/Despertar: " + fullPath);
            var manifest = JsonUtility.FromJson<P00LootFile>(File.ReadAllText(fullPath));
            if (manifest == null || manifest.pickups == null || manifest.items == null || manifest.awakening == null)
                throw new Exception("El manifiesto HF_P00_Loot_Despertar_v2.json está vacío o mal formado.");
            return manifest;
        }

        [MenuItem("Hollow Fable/P00 Capilla Maestra/Validar Loot y Despertar (Dry Run)")]
        public static void ValidateP00LootMenu()
        {
            var arch = LoadP00Arch();
            var loot = LoadP00LootManifest();
            var sb = new StringBuilder();
            var errors = DryRunValidateP00Loot(arch, loot, sb);
            if (errors.Count > 0)
                Debug.LogError("[P00 Loot Dry-Run] FALLOS (" + errors.Count + "):\n" + string.Join("\n", errors));
            else
                Debug.Log("[P00 Loot Dry-Run] OK (0 errores):\n" + sb);
        }

        internal static List<string> DryRunValidateP00Loot(P00ArchFile arch, P00LootFile loot, StringBuilder report = null)
        {
            var errors = new List<string>();
            if (!loot.zeroMagicInP00)
                errors.Add("zeroMagicInP00 debe ser true en HF_P00_Loot_Despertar_v2.json.");

            var roomIds = new HashSet<string>(arch.rooms.Select(r => r.id));
            var itemIds = new HashSet<string>();
            foreach (var it in loot.items)
            {
                if (string.IsNullOrEmpty(it.id)) { errors.Add("Item con ID vacío."); continue; }
                if (!itemIds.Add(it.id)) errors.Add("ID de item duplicado en manifiesto: " + it.id);
                if (it.category == "Spell" || it.category == "Catalyst" || it.category == "ManaFlask" || it.category == "Imbuement")
                    errors.Add("Violación Cero Magia en P00 (definición prohibida): " + it.id + " (" + it.category + ")");
                if (ItemCatalog.IsForbiddenInP00(it.id))
                    errors.Add("Violación Cero Magia en P00 (ItemCatalog.IsForbiddenInP00): " + it.id);
                if (GearCatalog.Def(it.id) == null && ItemCatalog.Def(it.id) == null)
                    errors.Add("Item del manifiesto sin correspondencia en GearCatalog/ItemCatalog: " + it.id);
            }

            var pickupIds = new HashSet<string>();
            foreach (var p in loot.pickups)
            {
                if (string.IsNullOrEmpty(p.id)) { errors.Add("Pickup con ID vacío."); continue; }
                if (!pickupIds.Add(p.id)) errors.Add("ID de pickup duplicado: " + p.id);
                if (!roomIds.Contains(p.zone)) errors.Add($"Pickup {p.id} apunta a sala inexistente: {p.zone}");
                if (p.radius < 1.2f || p.radius > 2.6f) errors.Add($"Pickup {p.id} con radio fuera de rango razonable: {p.radius}");
                if (p.grants == null || p.grants.Length == 0)
                {
                    errors.Add($"Pickup {p.id} no otorga ningún objeto.");
                    continue;
                }
                foreach (var g in p.grants)
                {
                    if (g.quantity <= 0) errors.Add($"Pickup {p.id} otorga cantidad <= 0 de {g.itemId}");
                    if (ItemCatalog.IsForbiddenInP00(g.itemId))
                        errors.Add($"Pickup {p.id} intenta otorgar magia prohibida en P00: {g.itemId}");
                    if (GearCatalog.Def(g.itemId) == null && ItemCatalog.Def(g.itemId) == null)
                        errors.Add($"Pickup {p.id} referencia item inexistente en código: {g.itemId}");
                }

                // Verificar que la cota de interacción coincide con la cota de suelo de su sala (+/- 0.25 m)
                var room = arch.rooms.FirstOrDefault(r => r.id == p.zone);
                if (room != null)
                {
                    Vector3 ip = V(p.interactionPosition);
                    Vector3 vp = V(p.visualPosition);
                    if (Mathf.Abs(ip.y - room.floorY) > 0.25f)
                        errors.Add($"Pickup {p.id} con cota de interacción {ip.y:F2} desalineada del suelo {room.floorY:F2} de {room.id}");
                    if (vp.y < room.floorY - 0.02f)
                        errors.Add($"Pickup {p.id} enterrado bajo la cota del suelo de {room.id} ({vp.y:F2} < {room.floorY:F2})");
                }
            }

            report?.AppendLine($"[P00 Loot Manifest] items={loot.items.Length}, pickups={loot.pickups.Length}, corpses={loot.corpses.Length}, rewards={loot.rewardEvents.Length}, errores={errors.Count}");
            return errors;
        }

        // --------------------------------------------------- sarcófago hueco SARC_C00 y losa separada SARC_C00_LID (§02.1)

        static void BuildHollowSarcophagusColliders(Transform colParent, Vector3 basePos, Vector3 sz, Quaternion rot)
        {
            // Solera interior de 0,30 m de alto (de Y=-4,00 a Y=-3,70) + 4 muros perimetrales de 0,15 m de espesor hasta Y=-3,06 (0,94 m locales).
            const float floorH = 0.30f;
            const float rimH = 0.94f;
            const float wallT = 0.15f;
            float wallH = rimH - floorH;

            AddStaticBoxCollider(colParent, "Col_Obj_SARC_C00_Floor",
                basePos + rot * new Vector3(0f, floorH * 0.5f, 0f),
                new Vector3(sz.x, floorH, sz.z), rot);
            AddStaticBoxCollider(colParent, "Col_Obj_SARC_C00_WallW",
                basePos + rot * new Vector3(-sz.x * 0.5f + wallT * 0.5f, floorH + wallH * 0.5f, 0f),
                new Vector3(wallT, wallH, sz.z), rot);
            AddStaticBoxCollider(colParent, "Col_Obj_SARC_C00_WallE",
                basePos + rot * new Vector3(sz.x * 0.5f - wallT * 0.5f, floorH + wallH * 0.5f, 0f),
                new Vector3(wallT, wallH, sz.z), rot);
            AddStaticBoxCollider(colParent, "Col_Obj_SARC_C00_WallS",
                basePos + rot * new Vector3(0f, floorH + wallH * 0.5f, -sz.z * 0.5f + wallT * 0.5f),
                new Vector3(sz.x - wallT * 2f, wallH, wallT), rot);
            AddStaticBoxCollider(colParent, "Col_Obj_SARC_C00_WallN",
                basePos + rot * new Vector3(0f, floorH + wallH * 0.5f, sz.z * 0.5f - wallT * 0.5f),
                new Vector3(sz.x - wallT * 2f, wallH, wallT), rot);
        }

        static void BuildHollowSarcophagusAndLid(Transform t, Vector3 sz)
        {
            // Huella exterior respetada: 1,65 × 0,94 m de arca + 0,20 m de tapa = ~1,14–1,15 m total, longitud 3,10 m.
            // Cavidad interior real: 1,35 m ancho × 2,80 m largo × 0,64 m fondo (solera local 0,30 -> Y=-3,70; borde local 0,94 -> Y=-3,06).
            const float plinthH = 0.20f;
            const float bedH = 0.30f;
            const float rimH = 0.94f;
            const float wallT = 0.15f;
            float wallH = rimH - bedH;

            // Zócalo escalonado exterior y lecho interior de piedra oscura
            Part("Zocalo", t, B(sz.x * 1.05f, plinthH, sz.z * 1.03f, 0.5f), "P00_StoneTrim", new Vector3(0f, plinthH * 0.5f, 0f));
            Part("SoleraInterior", t, B(sz.x * 0.96f, bedH - plinthH + 0.02f, sz.z * 0.96f, 0.5f), "P00_StoneVault",
                 new Vector3(0f, plinthH + (bedH - plinthH) * 0.5f, 0f));

            // 4 paredes reales con caras interiores texturizadas sin estiramiento
            Part("MuroOeste", t, B(wallT, wallH, sz.z * 0.96f, 0.5f), "P00_StoneWet",
                 new Vector3(-sz.x * 0.5f + wallT * 0.5f + 0.02f, bedH + wallH * 0.5f, 0f));
            Part("MuroEste", t, B(wallT, wallH, sz.z * 0.96f, 0.5f), "P00_StoneWet",
                 new Vector3(sz.x * 0.5f - wallT * 0.5f - 0.02f, bedH + wallH * 0.5f, 0f));
            Part("MuroSur", t, B(sz.x * 0.96f - wallT * 2f, wallH, wallT, 0.5f), "P00_StoneWet",
                 new Vector3(0f, bedH + wallH * 0.5f, -sz.z * 0.5f + wallT * 0.5f + 0.02f));
            Part("MuroNorte", t, B(sz.x * 0.96f - wallT * 2f, wallH, wallT, 0.5f), "P00_StoneWet",
                 new Vector3(0f, bedH + wallH * 0.5f, sz.z * 0.5f - wallT * 0.5f - 0.02f));

            // Moldura superior hueca en los 4 cantos del borde (Y local = 0,90..0,94)
            const float lipH = 0.07f;
            const float lipW = 0.19f;
            Part("BordeOeste", t, B(lipW, lipH, sz.z * 1.00f, 0.5f), "P00_StoneTrim", new Vector3(-sz.x * 0.5f + lipW * 0.5f, rimH - lipH * 0.5f, 0f));
            Part("BordeEste", t, B(lipW, lipH, sz.z * 1.00f, 0.5f), "P00_StoneTrim", new Vector3(sz.x * 0.5f - lipW * 0.5f, rimH - lipH * 0.5f, 0f));
            Part("BordeSur", t, B(sz.x - lipW * 2f, lipH, lipW, 0.5f), "P00_StoneTrim", new Vector3(0f, rimH - lipH * 0.5f, -sz.z * 0.5f + lipW * 0.5f));
            Part("BordeNorte", t, B(sz.x - lipW * 2f, lipH, lipW, 0.5f), "P00_StoneTrim", new Vector3(0f, rimH - lipH * 0.5f, sz.z * 0.5f - lipW * 0.5f));

            // Cabecera interior ligeramente labrada en el extremo sur (-Z) donde apoya el yelmo al yacer
            Part("CabeceraSur", t, B(0.86f, 0.06f, 0.36f, 0.6f), "P00_StoneTrim", new Vector3(0f, bedH + 0.03f, -0.96f));

            // Ancla explícita del despertar dentro de la cavidad
            Node("AwakeningLieAnchor", t, new Vector3(0f, 0.45f, 0.05f));

            // Losa separada SARC_C00_LID (pivote centrado en su base inferior: cerrada en Y=-3,05..Y=-2,85; abierta en suelo sur Z=8,8)
            var lid = Node("SARC_C00_LID", t.parent, t.position + new Vector3(0f, 1.00f, 0f), t.eulerAngles);
            Part("LosaBase", lid.transform, B(sz.x * 0.97f, 0.11f, sz.z * 0.98f, 0.5f), "P00_StoneWet", new Vector3(0f, 0.055f, 0f));
            Part("LosaBisel", lid.transform, B(sz.x * 0.72f, 0.09f, sz.z * 0.86f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.145f, 0f));
            Part("RelieveLosa", lid.transform, B(0.16f, 0.03f, sz.z * 0.68f, 0.8f), "P00_StoneTrim", new Vector3(0f, 0.195f, 0f));
            var lidCol = lid.AddComponent<BoxCollider>();
            lidCol.center = new Vector3(0f, 0.10f, 0f);
            lidCol.size = new Vector3(sz.x * 0.96f, 0.20f, sz.z * 0.98f);
        }

        // --------------------------------------------------- sockets visuales del protagonista (Jugador_Caballero)

        static void AttachKnightEquipmentVisuals(
            GameObject root,
            Transform handR,
            Transform handL,
            Transform foreL,
            Renderer helmetBodyRenderer,
            float scale,
            Vector3 gripOffsetR)
        {
            var vis = root.AddComponent<PlayerEquipmentVisuals>();
            vis.helmetBodyRenderer = helmetBodyRenderer;

            // Socket derecho (en Hand.R: +Z apunta hacia delante desde el puño)
            var sockR = Node("Socket_Weapon_R", handR, gripOffsetR).transform;
            sockR.localScale = Vector3.one * scale;

            vis.rightShortSword = BuildP00ItemMesh(sockR, "WPN_ShortSword_R", "short_sword");
            vis.rightDagger = BuildP00ItemMesh(sockR, "WPN_VigilDagger_R", "vigil_dagger");
            vis.rightRapier = BuildP00ItemMesh(sockR, "WPN_VigilRapier_R", "vigil_rapier");
            vis.rightLongSword = BuildP00ItemMesh(sockR, "WPN_LongSword_R", "long_sword");
            vis.rightColossal = BuildP00ItemMesh(sockR, "WPN_Colossal_R", "colossal");

            // Socket de escudo en antebrazo izquierdo (con correas interiores, sin atravesar el torso ni la capa)
            var sockShield = Node("Socket_Shield_L", foreL, new Vector3(-0.07f, -0.10f, 0.04f) * scale, new Vector3(6f, -88f, 8f)).transform;
            sockShield.localScale = Vector3.one * scale;
            vis.leftWoodShield = BuildP00ItemMesh(sockShield, "SHD_Wood_L", "wood_shield");

            // Socket de arma secundaria y consumible en mano izquierda
            var sockL = Node("Socket_Weapon_L", handL, new Vector3(0f, -0.07f, 0.01f) * scale).transform;
            sockL.localScale = Vector3.one * scale;
            vis.leftShortSword = BuildP00ItemMesh(sockL, "WPN_ShortSword_L", "short_sword");
            vis.leftDagger = BuildP00ItemMesh(sockL, "WPN_VigilDagger_L", "vigil_dagger");
            vis.leftRapier = BuildP00ItemMesh(sockL, "WPN_VigilRapier_L", "vigil_rapier");

            var sockHeal = Node("Socket_Consumable_L", handL, new Vector3(0.03f, -0.06f, 0.06f) * scale, new Vector3(-20f, 0f, 0f)).transform;
            sockHeal.localScale = Vector3.one * scale;
            vis.healFlaskProp = BuildP00ItemMesh(sockHeal, "CNS_LifeFlask_L", "life_flask");
            vis.healBandageProp = BuildP00ItemMesh(sockHeal, "CNS_Bandage_L", "linen_bandage");

            // Asegurar capa de render Personaje en todos los meshes equipables y arrancarlos desactivados (Unarmed por defecto)
            foreach (var r in sockR.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = 1u | HollowFable.Core.Retro.RimLight.CharacterLayer;
            foreach (var r in sockShield.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = 1u | HollowFable.Core.Retro.RimLight.CharacterLayer;
            foreach (var r in sockL.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = 1u | HollowFable.Core.Retro.RimLight.CharacterLayer;
            foreach (var r in sockHeal.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = 1u | HollowFable.Core.Retro.RimLight.CharacterLayer;

            vis.rightShortSword.SetActive(false);
            vis.rightDagger.SetActive(false);
            vis.rightRapier.SetActive(false);
            vis.rightLongSword.SetActive(false);
            vis.rightColossal.SetActive(false);
            vis.leftWoodShield.SetActive(false);
            vis.leftShortSword.SetActive(false);
            vis.leftDagger.SetActive(false);
            vis.leftRapier.SetActive(false);
            vis.healFlaskProp.SetActive(false);
            vis.healBandageProp.SetActive(false);
        }

        // --------------------------------------------------- mallas N64 de producción para armas, escudo, consumibles y materiales (§05)

        internal static GameObject BuildP00ItemMesh(Transform parent, string name, string style)
        {
            var g = Node(name, parent, Vector3.zero);
            var t = g.transform;
            if (ImportedItemMesh(t, style)) return g; // W01–W03 y G01 tienen modelo propio (HollowFableBuilder.Equipo.cs)

            switch (style)
            {
                case "short_sword":
                {
                    // W01 Espada corta gastada (~0,92 m total): pomo de bronce oscuro, empuñadura de cuero, guarda recta sobria y hoja biselada
                    Part("Pomo", t, K.Prism(6, 0.032f, 0.024f, 0.05f, 1f), "Bronze", new Vector3(0f, 0f, -0.09f), new Vector3(90f, 0f, 0f));
                    Part("Empunadura", t, B(0.038f, 0.036f, 0.16f, 1f), "WoodDark", new Vector3(0f, 0f, 0.00f));
                    Part("Guarda", t, B(0.22f, 0.038f, 0.044f, 1f), "Bronze", new Vector3(0f, 0f, 0.095f));
                    Part("Hoja", t, B(0.062f, 0.022f, 0.62f, 1f), "Iron", new Vector3(0f, 0f, 0.42f));
                    Part("Acanaladura", t, B(0.022f, 0.025f, 0.44f, 1f), "IronDark", new Vector3(0f, 0f, 0.36f));
                    Part("Punta", t, K.Prism(4, 0.042f, 0f, 0.13f, 1f), "Iron", new Vector3(0f, 0f, 0.73f), new Vector3(90f, 0f, 45f));
                    break;
                }

                case "vigil_dagger":
                {
                    // W02 Daga de vigilia (~0,46 m total): silueta corta inconfundible, guarda curva estrecha y hoja aguda de doble filo
                    Part("Pomo", t, K.Prism(6, 0.024f, 0.018f, 0.035f, 1f), "Bronze", new Vector3(0f, 0f, -0.065f), new Vector3(90f, 0f, 0f));
                    Part("Empunadura", t, B(0.030f, 0.028f, 0.11f, 1f), "WoodDark", new Vector3(0f, 0f, 0.00f));
                    Part("Guarda", t, B(0.13f, 0.026f, 0.030f, 1f), "Bronze", new Vector3(0f, 0f, 0.062f));
                    Part("Hoja", t, B(0.038f, 0.016f, 0.24f, 1f), "Iron", new Vector3(0f, 0f, 0.195f));
                    Part("Punta", t, K.Prism(4, 0.027f, 0f, 0.09f, 1f), "Iron", new Vector3(0f, 0f, 0.315f), new Vector3(90f, 0f, 45f));
                    break;
                }

                case "vigil_rapier":
                {
                    // W03 Estoque de vigilia (~1,15 m total): taza/lazo de bronce envejecido y hoja larga muy esbelta
                    Part("Pomo", t, K.Prism(6, 0.028f, 0.020f, 0.048f, 1f), "Gold", new Vector3(0f, 0f, -0.095f), new Vector3(90f, 0f, 0f));
                    Part("Empunadura", t, B(0.032f, 0.032f, 0.15f, 1f), "WoodDark", new Vector3(0f, 0f, -0.01f));
                    Part("TazaBronce", t, K.Prism(8, 0.078f, 0.032f, 0.075f, 1f), "Bronze", new Vector3(0f, 0f, 0.075f), new Vector3(90f, 0f, 0f));
                    Part("Gavilan", t, B(0.24f, 0.022f, 0.024f, 1f), "Gold", new Vector3(0f, 0f, 0.085f));
                    Part("ArcoGuarda", t, B(0.018f, 0.082f, 0.13f, 1f), "Bronze", new Vector3(0f, -0.042f, 0.02f));
                    Part("HojaFina", t, B(0.030f, 0.018f, 0.86f, 1f), "Iron", new Vector3(0f, 0f, 0.54f));
                    Part("Punta", t, K.Prism(4, 0.021f, 0f, 0.13f, 1f), "Iron", new Vector3(0f, 0f, 0.97f), new Vector3(90f, 0f, 45f));
                    break;
                }

                case "long_sword":
                {
                    // Espada larga / lanza / maza en manos fuera de P00
                    Part("Pomo", t, K.Prism(6, 0.035f, 0.028f, 0.05f, 1f), "Bronze", new Vector3(0f, 0f, -0.10f), new Vector3(90f, 0f, 0f));
                    Part("Empunadura", t, B(0.042f, 0.040f, 0.20f, 1f), "Wood", new Vector3(0f, 0f, 0.01f));
                    Part("Guarda", t, B(0.28f, 0.042f, 0.05f, 1f), "Gold", new Vector3(0f, 0f, 0.12f));
                    Part("Hoja", t, B(0.068f, 0.026f, 0.92f, 1f), "Iron", new Vector3(0f, 0f, 0.60f));
                    Part("Punta", t, K.Prism(4, 0.048f, 0f, 0.14f, 1f), "Iron", new Vector3(0f, 0f, 1.06f), new Vector3(90f, 0f, 45f));
                    break;
                }

                case "colossal":
                {
                    // Mandoble colosal de P01+
                    Part("Pomo", t, K.Prism(6, 0.048f, 0.038f, 0.07f, 1f), "IronDark", new Vector3(0f, 0f, -0.14f), new Vector3(90f, 0f, 0f));
                    Part("Empunadura", t, B(0.052f, 0.048f, 0.28f, 1f), "WoodDark", new Vector3(0f, 0f, 0.02f));
                    Part("Guarda", t, B(0.38f, 0.058f, 0.068f, 1f), "Bronze", new Vector3(0f, 0f, 0.17f));
                    Part("Hoja", t, B(0.135f, 0.038f, 1.24f, 1f), "Iron", new Vector3(0f, 0f, 0.82f));
                    Part("Punta", t, K.Prism(4, 0.095f, 0f, 0.20f, 1f), "Iron", new Vector3(0f, 0f, 1.44f), new Vector3(90f, 0f, 45f));
                    break;
                }

                case "wood_shield":
                {
                    // G01 Escudo de madera gastado (~0,62 × 0,86 m): óvalo apuntado de tablones oscuros, aro de hierro, umbo central y correas traseras
                    Part("TablonCentral", t, B(0.24f, 0.62f, 0.038f, 1f), "WoodDark", new Vector3(0f, 0.05f, 0f));
                    Part("TablonIzq", t, B(0.18f, 0.54f, 0.036f, 1f), "Wood", new Vector3(-0.20f, 0.06f, -0.008f), new Vector3(0f, 8f, 0f));
                    Part("TablonDer", t, B(0.18f, 0.54f, 0.036f, 1f), "Wood", new Vector3(0.20f, 0.06f, -0.008f), new Vector3(0f, -8f, 0f));
                    Part("PuntaInferior", t, K.Prism(4, 0.22f, 0.03f, 0.24f, 1f), "WoodDark",
                         new Vector3(0f, -0.25f, 0f), new Vector3(180f, 45f, 0f));
                    // Aro y refuerzos de hierro mate + umbo frontal
                    Part("FajaHierroSup", t, B(0.60f, 0.048f, 0.048f, 1f), "IronDark", new Vector3(0f, 0.34f, 0.004f));
                    Part("FajaHierroMed", t, B(0.62f, 0.045f, 0.048f, 1f), "IronDark", new Vector3(0f, 0.06f, 0.006f));
                    Part("CantoIzq", t, B(0.045f, 0.58f, 0.046f, 1f), "IronDark", new Vector3(-0.29f, 0.06f, -0.006f));
                    Part("CantoDer", t, B(0.045f, 0.58f, 0.046f, 1f), "IronDark", new Vector3(0.29f, 0.06f, -0.006f));
                    Part("Umbo", t, K.Prism(8, 0.095f, 0.035f, 0.065f, 1f), "Iron",
                         new Vector3(0f, 0.06f, 0.022f), new Vector3(90f, 0f, 0f));
                    // Correas interiores de sujeción en la cara trasera (-Z)
                    Part("CorreaAntebrazo", t, B(0.07f, 0.18f, 0.045f, 1f), "ClothRag", new Vector3(-0.10f, 0.06f, -0.036f));
                    Part("AsideroMano", t, B(0.06f, 0.16f, 0.050f, 1f), "Wood", new Vector3(0.11f, 0.06f, -0.038f));
                    break;
                }

                case "life_flask":
                {
                    // C01 Frasco de vida (~0,13 × 0,24 m): vasija facetada ámbar rojiza (#B83A28), cuello estrecho, corcho y cordón
                    Part("Base", t, K.Prism(8, 0.046f, 0.065f, 0.055f, 1f), "P00_LifeFlaskGlass", new Vector3(0f, 0f, 0f));
                    Part("Cuerpo", t, K.Prism(8, 0.065f, 0.056f, 0.095f, 1f), "P00_LifeFlaskGlass", new Vector3(0f, 0.055f, 0f));
                    Part("Hombro", t, K.Prism(8, 0.056f, 0.024f, 0.042f, 1f), "P00_LifeFlaskGlass", new Vector3(0f, 0.150f, 0f));
                    Part("Cuello", t, K.Prism(8, 0.024f, 0.027f, 0.026f, 1f), "Bronze", new Vector3(0f, 0.192f, 0f));
                    Part("Corcho", t, K.Prism(6, 0.021f, 0.017f, 0.024f, 1f), "Wood", new Vector3(0f, 0.218f, 0f));
                    Part("Cordon", t, B(0.058f, 0.014f, 0.058f, 1f), "WoodDark", new Vector3(0f, 0.194f, 0f));
                    break;
                }

                case "linen_bandage":
                {
                    // C02 Venda de lino funerario (~0,16 × 0,09 m): rollo limpio de lino hueso con atadura parda
                    Part("RolloLino", t, K.Prism(10, 0.055f, 0.055f, 0.15f, 1f, centered: true), "P00_LinenClean",
                         new Vector3(0f, 0.055f, 0f), new Vector3(0f, 0f, 90f));
                    Part("Pliegue", t, B(0.14f, 0.018f, 0.085f, 1f), "P00_LinenClean", new Vector3(0f, 0.012f, 0.025f));
                    Part("Cordel", t, B(0.024f, 0.116f, 0.116f, 1f), "WoodDark", new Vector3(0f, 0.055f, 0f));
                    break;
                }

                case "funerary_iron":
                {
                    // M01 Fragmento de hierro funerario: herraje angular remachado arrancado de un féretro antiguo
                    Part("HerrajeBase", t, B(0.18f, 0.032f, 0.085f, 1f), "IronDark", new Vector3(0f, 0.018f, 0f));
                    Part("Pletina", t, B(0.075f, 0.095f, 0.030f, 1f), "Iron", new Vector3(-0.04f, 0.058f, 0.015f), new Vector3(-16f, 12f, 8f));
                    Part("Remache1", t, K.Prism(6, 0.016f, 0.012f, 0.020f, 1f), "Bronze", new Vector3(0.05f, 0.032f, 0f));
                    Part("Clavo", t, K.Prism(4, 0.014f, 0.003f, 0.11f, 1f), "Iron", new Vector3(0.03f, 0.022f, -0.045f), new Vector3(82f, 26f, 0f));
                    break;
                }

                case "resonant_scale":
                {
                    // M02 Escama sonora: lámina nacarada de ala de polilla funeraria con nervadura fina
                    Part("LaminaMayor", t, K.Prism(6, 0.11f, 0.04f, 0.022f, 1f), "P00_MothNacre", new Vector3(0f, 0.015f, 0f), new Vector3(12f, 18f, -8f));
                    Part("LaminaMenor", t, K.Prism(5, 0.075f, 0.025f, 0.018f, 1f), "Bone", new Vector3(0.05f, 0.024f, -0.03f), new Vector3(-8f, -24f, 14f));
                    Part("Nervio", t, B(0.016f, 0.024f, 0.16f, 1f), "Bronze", new Vector3(-0.01f, 0.020f, 0.01f), new Vector3(8f, 18f, 0f));
                    break;
                }

                case "calcified_fragment":
                {
                    // M03 Fragmento calcificado: astilla pétrea facetada con vetas de hueso pálido (C05)
                    Part("NucleoPetreo", t, K.Prism(6, 0.12f, 0.06f, 0.19f, 0.8f), "P00_StoneTrim", new Vector3(0f, 0.01f, 0f), new Vector3(14f, 20f, -10f));
                    Part("VetaCalcarea1", t, K.Prism(5, 0.065f, 0.018f, 0.16f, 1f), "Bone", new Vector3(0.05f, 0.03f, 0.02f), new Vector3(-18f, 0f, -22f));
                    Part("VetaCalcarea2", t, K.Prism(5, 0.050f, 0.015f, 0.12f, 1f), "P00_WaxIvory", new Vector3(-0.05f, 0.02f, -0.03f), new Vector3(16f, 35f, 24f));
                    break;
                }
            }

            return g;
        }

        // --------------------------------------------------- construcción del overlay Loot_P00 + CryptAwakening en SilentChapel

        static void BuildChapelLootAndAwakening(P00ArchFile arch, ChapelRoots roots)
        {
            var loot = LoadP00LootManifest();
            var sb = new StringBuilder();
            var errors = DryRunValidateP00Loot(arch, loot, sb);
            if (errors.Count > 0)
                throw new Exception("DryRunValidateP00Loot falló con " + errors.Count + " errores:\n" + string.Join("\n", errors));

            // 1. Cadáver estático CORPSE_C00_WAYFARER en C00 (pose caída lateral/boca arriba distinta del de C01, sin bloqueo de paso)
            Transform c00Props = roots.Props.Find("Props_C00") ?? roots.Props;
            foreach (var c in loot.corpses)
            {
                var corpseGo = Node(c.id, c00Props, V(c.position), new Vector3(0f, c.yaw, 0f));
                BuildWayfarerCorpseC00(corpseGo.transform);
            }

            // 2. Controlador de secuencia cinemática de despertar en C00 (12,0 s + FinalizeAwakening idempotente)
            var lidTr = roots.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == loot.awakening.lidId);
            var awkGo = Node("Crypt_Awakening", roots.Gameplay, Vector3.zero);
            var awk = awkGo.AddComponent<CryptAwakening>();
            awk.lidTransform = lidTr;
            awk.lidClosedPosition = new Vector3(loot.awakening.sarcophagusCenter[0], loot.awakening.sarcophagusCenter[1] + 1.00f, loot.awakening.sarcophagusCenter[2]);
            awk.lidClosedEuler = Vector3.zero;
            awk.lidOpenPosition = new Vector3(loot.awakening.lidOpenPosition[0], loot.awakening.lidOpenPosition[1] + 0.10f, loot.awakening.lidOpenPosition[2]);
            awk.lidOpenEuler = new Vector3(loot.awakening.lidOpenPitch, 1.5f, 0f);
            // La raíz del jugador está en los pies y el cuerpo gira sobre la cadera: se baja la raíz la altura de la cadera
            // para que la espalda (≈0,17 m bajo el pivote) quede sobre la solera y no por encima de la losa cerrada.
            var hipsBone = _knightModel?.Bones.Find(b => b.Name == "Hips");
            float hipsY = hipsBone != null ? hipsBone.Head.y * KnightHeight / _knightModel.Height : 0.82f;
            awk.lieAnchorPosition = new Vector3(loot.awakening.lieAnchorPosition[0], loot.awakening.cavityFloorY + 0.17f - hipsY,
                loot.awakening.lieAnchorPosition[2]);
            awk.stepOutNorthPosition = V(loot.awakening.stepOutNorthPosition);
            awk.finalSpawnPosition = V(loot.awakening.finalSpawnPosition);
            awk.finalSpawnYaw = loot.awakening.finalSpawnYaw;
            awk.camAPosition = V(loot.awakening.cameraA.position);
            awk.camALookAt = V(loot.awakening.cameraA.lookAt);
            awk.camBPosition = V(loot.awakening.cameraB.position);
            awk.camBLookAt = V(loot.awakening.cameraB.lookAt);

            // 3. Overlay jerárquico Loot_P00 con todos los WorldPickup y sus mallas 3D + LootGlint universal
            var lootRoot = Node("Loot_P00", roots.Gameplay, Vector3.zero).transform;
            var itemSpecs = loot.items.ToDictionary(i => i.id, i => i);

            foreach (var p in loot.pickups)
            {
                Vector3 interPos = V(p.interactionPosition);
                Vector3 visPos = V(p.visualPosition);
                Vector3 visEul = V(p.visualEuler);
                Vector3 appPos = V(p.approachPosition);
                Vector3 glintOff = V(p.glintOffset);

                var pickupGo = Node("Pickup_" + p.id, lootRoot, interPos);
                var wp = pickupGo.AddComponent<WorldPickup>();
                wp.pickupId = p.id;
                wp.zoneId = p.zone;
                wp.radius = p.radius;
                wp.basePrompt = string.IsNullOrEmpty(p.promptEs) ? "Recoger" : p.promptEs;
                wp.emptyHandPrompt = p.emptyHandPromptEs ?? "";
                wp.autoEquipWhenUnarmed = p.autoEquipWhenUnarmed;
                wp.requiredFlag = p.requiredFlag ?? "";
                wp.preUnlockAmbientReflection = p.preUnlockAmbientReflection;
                wp.enforceP00ZeroMagic = true;
                wp.approachPosition = appPos;
                wp.hasApproachPosition = (appPos - interPos).sqrMagnitude > 0.001f;
                wp.grants = p.grants.Select(g => new PickupGrant { itemId = g.itemId, quantity = g.quantity }).ToArray();

                // Paño de lino fijo bajo la Daga de vigilia en C03 (queda en escena tras recoger la daga, +0.018 m sin Z-fighting)
                if (p.linenClothBase)
                {
                    var cloth = Node("PanoLinoBase", pickupGo.transform, new Vector3(visPos.x - interPos.x, 0.018f, visPos.z - interPos.z), new Vector3(0f, 18f, 0f));
                    Part("Lienzo", cloth.transform, B(0.56f, 0.016f, 0.38f, 1f), "P00_LinenClean", Vector3.zero);
                    Part("Borde", cloth.transform, B(0.60f, 0.010f, 0.42f, 1f), "ClothRag", new Vector3(0f, -0.003f, 0f));
                }

                // Raíz visual de los objetos otorgados (se desactiva al recoger, dejando intacto el cadáver o paño)
                var visRoot = Node("Visual_" + p.id, pickupGo.transform, visPos - interPos);
                for (int gi = 0; gi < p.grants.Length; gi++)
                {
                    string itemId = p.grants[gi].itemId;
                    string style = itemSpecs.TryGetValue(itemId, out var spec) && !string.IsNullOrEmpty(spec.meshStyle)
                        ? spec.meshStyle
                        : "funerary_iron";
                    var meshGo = BuildP00ItemMesh(visRoot.transform, "Mesh_" + itemId, style);
                    if (gi == 0)
                    {
                        meshGo.transform.localEulerAngles = visEul;
                    }
                    else
                    {
                        // En C_SHIELD (escudo + frasco de vida), apoyar el frasco ámbar rojizo justo al costado del escudo sobre el cadáver
                        meshGo.transform.localPosition = new Vector3(-0.34f, -0.20f, 0.24f);
                        meshGo.transform.localEulerAngles = new Vector3(14f, 25f, -18f);
                    }
                }
                wp.itemVisualRoot = visRoot;

                // Destello universal sobrio LootGlint (0,10–0,18 m, rombo azul-blanco pálido, sin PointLight extra)
                var glintGo = Node("Glint_" + p.id, pickupGo.transform, (visPos - interPos) + glintOff);
                var outerMf = glintGo.AddComponent<MeshFilter>();
                outerMf.sharedMesh = K.GlowQuad();
                var outerMr = glintGo.AddComponent<MeshRenderer>();
                outerMr.sharedMaterial = K.M("P00_LootGlint");
                outerMr.shadowCastingMode = ShadowCastingMode.Off;
                outerMr.receiveShadows = false;

                var coreGo = Node("Core", glintGo.transform, Vector3.zero);
                coreGo.transform.localScale = Vector3.one * 0.48f;
                coreGo.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
                var coreMr = coreGo.AddComponent<MeshRenderer>();
                coreMr.sharedMaterial = K.M("GlowSpectral");
                coreMr.shadowCastingMode = ShadowCastingMode.Off;
                coreMr.receiveShadows = false;

                var lg = glintGo.AddComponent<LootGlint>();
                lg.quadRenderer = outerMr;
                lg.coreRenderer = coreMr;
                lg.baseSize = 0.14f;
                lg.pulseAmplitude = 0.028f;
                lg.pulsePeriod = 1.85f;
                lg.maxDistance = 15.5f;
                wp.glint = lg;
            }
        }

        static void BuildWayfarerCorpseC00(Transform t)
        {
            // CORPSE_C00_WAYFARER en (64.5, -4, 21), huella ~0,95 × 0,35 × 2,15 m:
            // viajero caído junto al muro este de C00, recostado de medio lado con brazo izquierdo extendido hacia la espada caída en X=64.0
            Part("MantoCaido", t, B(0.76f, 0.10f, 1.38f, 1f), "ClothViolet", new Vector3(0.04f, 0.055f, -0.10f), new Vector3(0f, -8f, 0f));
            Part("TorsoArmadura", t, B(0.46f, 0.24f, 0.56f, 1f), "IronDark", new Vector3(0.02f, 0.15f, -0.34f), new Vector3(6f, -12f, -18f));
            Part("Hombrera", t, B(0.24f, 0.14f, 0.24f, 1f), "Iron", new Vector3(-0.20f, 0.22f, -0.44f), new Vector3(0f, 0f, 24f));
            Part("YelmoCaido", t, K.Prism(6, 0.14f, 0.11f, 0.25f, 1f), "Iron", new Vector3(0.06f, 0.04f, -0.78f), new Vector3(-78f, 18f, 25f));
            // Brazo izquierdo extendido hacia el oeste (-X) señalando sutilmente la espada corta en (64.0, -3.88, 21.2)
            Part("BrazoExtendido", t, B(0.48f, 0.11f, 0.13f, 1f), "ClothRag", new Vector3(-0.34f, 0.07f, 0.04f), new Vector3(0f, -16f, -6f));
            Part("Guantelete", t, B(0.15f, 0.09f, 0.13f, 1f), "IronDark", new Vector3(-0.56f, 0.05f, 0.11f), new Vector3(0f, -20f, 0f));
            // Piernas asimétricas sobre las losas húmedas
            Part("PiernaIzq", t, B(0.17f, 0.15f, 0.72f, 1f), "ClothRag", new Vector3(-0.12f, 0.08f, 0.34f), new Vector3(0f, 10f, 0f));
            Part("PiernaDerFlex", t, B(0.17f, 0.15f, 0.44f, 1f), "ClothRag", new Vector3(0.15f, 0.11f, 0.24f), new Vector3(-18f, -14f, 0f));
            Part("BotaDer", t, B(0.16f, 0.13f, 0.38f, 1f), "IronDark", new Vector3(0.20f, 0.07f, 0.58f), new Vector3(8f, 12f, 0f));
        }
    }
}
