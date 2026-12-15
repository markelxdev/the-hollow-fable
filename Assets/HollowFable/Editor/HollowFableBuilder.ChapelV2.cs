using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Constructor maestro de P00 — La Capilla del Silencio V2 (<c>HF_P00_ARCH_2</c>):
    /// huella 280 × 400 m, cotas -20 a +44 m (64 m verticales), 5 plantas (-2, -1, 0, +1, +2),
    /// 22 zonas, 26 enlaces, 17 transiciones con rampa colisionable continua, 10 cierres,
    /// 3 ascensores de jaula bidireccionales (L04, L05, L25), 7 campanas con muescas,
    /// 4 estanques de agua espejo, 7 raíces orgánicas, 4 decorados masivos combinados por malla
    /// (240 velas sumergidas con 0 luces puntuales, 42 hongos lunares, 96 nichos de osario y 28 cadenas mudas),
    /// validador dry-run sin tocar escenas y generador de escena previa temporal.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        // =====================================================================
        // 01. LECTOR Y VALIDADOR DRY-RUN (ReadChapelV2)
        // =====================================================================

        internal static P00ArchFile ReadChapelV2()
        {
            string projRoot = Path.GetDirectoryName(Application.dataPath);
            string fullPath = Path.Combine(projRoot, P00ArchV2JsonPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Falta el expediente métrico P00 V2: " + fullPath);

            string raw = File.ReadAllText(fullPath, Encoding.UTF8);
            raw = raw.Replace("\"fixed\":", "\"fixedCoord\":");

            // Pares Vector2 directos: centerXZ, startXZ, endXZ
            raw = Regex.Replace(raw,
                @"(""(?:centerXZ|startXZ|endXZ)"":\s*)\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]",
                "$1{\"x\":$2,\"y\":$3}");

            // Listas Vector2[]: floorProfileAlongAxis, patrolXZ, feltZ
            raw = Regex.Replace(raw,
                @"(""(?:floorProfileAlongAxis|patrolXZ|feltZ)"":\s*\[(?:\s*\[[^\]]*\]\s*,?)*\s*\])",
                m => Regex.Replace(m.Value, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]", "{\"x\":$1,\"y\":$2}"));

            // Listas Vector3[]: path (en links y quests) y points (en roots)
            raw = Regex.Replace(raw,
                @"(""(?:path|points)"":\s*\[(?:\s*\[[^\]]*\]\s*,?)*\s*\])",
                m => Regex.Replace(m.Value,
                    @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]",
                    "{\"x\":$1,\"y\":$2,\"z\":$3}"));

            var data = JsonUtility.FromJson<P00ArchFile>(raw);
            if (data == null || data.schema != "HF_P00_ARCH_2")
                throw new Exception("Esquema JSON P00 V2 inválido en " + P00ArchV2JsonPath + " (esperado HF_P00_ARCH_2).");
            return data;
        }

        [MenuItem("Hollow Fable/P00 Capilla V2/01. Validar JSON V2 (Dry Run)")]
        public static void ValidateChapelV2Menu()
        {
            var sb = new StringBuilder();
            var d = ReadChapelV2();
            ValidateChapelV2Contract(d, sb);
            var loot = LoadP00LootManifest();
            var lootErrors = DryRunValidateP00Loot(d, loot, sb);
            if (lootErrors.Count > 0)
                throw new Exception("Errores en HF_P00_Loot_Despertar_v2.json:\n" + string.Join("\n", lootErrors));
            Debug.Log("[P00 V2 Dry-Run] OK (0 errores, 0 escenas modificadas):\n" + sb);
        }

        public static void ValidateChapelV2Batch() => ValidateChapelV2Menu();

        internal static void ValidateChapelV2Contract(P00ArchFile d, StringBuilder report)
        {
            if (d.schema != "HF_P00_ARCH_2")
                throw new Exception("Esquema inesperado: " + d.schema);

            void ExpectCount<T>(T[] arr, int expected, string label, bool strict = true)
            {
                int actual = arr != null ? arr.Length : 0;
                if (actual != expected && !strict)
                    report?.AppendLine($"  aviso: {label} = {actual} (esperado {expected})");
                else if (actual != expected)
                    throw new Exception($"[HF_P00_ARCH_2] Recuento inválido en {label}: {actual} != {expected}");
            }

            ExpectCount(d.floors, 5, "floors");
            ExpectCount(d.rooms, 22, "rooms");
            ExpectCount(d.links, 26, "links");
            ExpectCount(d.transitions, 17, "transitions");
            ExpectCount(d.gates, 10, "gates");
            ExpectCount(d.wallRuns, 130, "wallRuns", strict: false);
            ExpectCount(d.objects, 67, "objects", strict: false);
            ExpectCount(d.anchors, 18, "anchors", strict: false);
            ExpectCount(d.spawns, 6, "spawns", strict: false);
            ExpectCount(d.actors, 20, "actors", strict: false);
            ExpectCount(d.lights, 47, "lights", strict: false);
            ExpectCount(d.lifts, 3, "lifts");
            ExpectCount(d.water, 4, "water", strict: false);
            ExpectCount(d.roots, 7, "roots", strict: false);
            ExpectCount(d.quests, 4, "quests");
            ExpectCount(d.triggers, 20, "triggers", strict: false);
            ExpectCount(d.bells, 7, "bells", strict: false);
            ExpectCount(d.jumps, 4, "jumps", strict: false);
            ExpectCount(d.sideChambers, 1, "sideChambers");
            ExpectCount(d.deckRects, 52, "deckRects", strict: false);
            ExpectCount(d.walkSegments, 35, "walkSegments", strict: false);
            ExpectCount(d.decor, 4, "decor", strict: false);
            ExpectCount(d.triggerVolumes, 4, "triggerVolumes", strict: false);

            if (d.maxSlopeCriticalDeg > 18.5f || d.maxSlopeAllDeg > 24.7f)
                throw new Exception($"Pendientes fuera de contrato V2: crit={d.maxSlopeCriticalDeg}, all={d.maxSlopeAllDeg}");

            report?.AppendLine($"[P00 HF_P00_ARCH_2] rooms={d.rooms.Length}, floors={d.floors.Length}, links={d.links.Length}, " +
                               $"transitions={d.transitions.Length}, gates={d.gates.Length}, lifts={d.lifts.Length}, " +
                               $"quests={d.quests.Length}, triggers={d.triggers.Length}, deckRects={d.deckRects.Length}, actors={d.actors.Length}");
        }

        // =====================================================================
        // 02. ESCENA PREVIA TEMPORAL Y ESCENA MAESTRA SILENTCHAPEL
        // =====================================================================

        [MenuItem("Hollow Fable/P00 Capilla V2/02. Generar Escena Previa Temporal")]
        public static void BuildChapelV2PreviewMenu()
        {
            EnsureMaterialsAndPrefabsForPreview();
            var sb = new StringBuilder();
            string path = BuildChapelV2Scene("SilentChapel_V2_Preview", sb, isPreview: true);
            Debug.Log("[P00 V2 Preview] Escena temporal generada y auditada en " + path + "\n" + sb);
        }

        public static void BuildChapelV2PreviewBatch() => BuildChapelV2PreviewMenu();

        static void EnsureMaterialsAndPrefabsForPreview()
        {
            if (K == null) K = new RetroAssetKit();
            if (_pHollow == null)
                _pHollow = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Enemigo_Hueco.prefab");
            if (_pBrute == null)
                _pBrute = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Enemigo_HuecoDesfigurado.prefab");
            if (_pCorista == null)
                _pCorista = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Enemigo_Corista.prefab");
            if (_pMoth == null)
                _pMoth = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Fauna_PolillaFuneraria.prefab");
            if (_pSacristan == null)
                _pSacristan = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Jefe_SacristanCiego.prefab");
            if (_pRemnant == null)
                _pRemnant = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Remanente_Ecos.prefab");
            if (_pKnight == null)
                _pKnight = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Jugador_Caballero.prefab");
        }

        internal static string BuildChapelV2Scene(string sceneName, StringBuilder report, bool isPreview)
        {
            var data = ReadChapelV2();
            ValidateChapelV2Contract(data, report);

            var scene = NewScene(sceneName, out var world);
            var roots = new ChapelRoots
            {
                SceneRoot = world,
                Lighting = Node("00_Lighting_And_Sky", world, Vector3.zero).transform,
                ArchPrimary = Node("01_Architecture_Primary", world, Vector3.zero).transform,
                ArchTrim = Node("02_Architecture_Trim", world, Vector3.zero).transform,
                Props = Node("03_Props_And_Landmarks", world, Vector3.zero).transform,
                VfxAudio = Node("04_VFX_And_Audio", world, Vector3.zero).transform,
                Colliders = Node("05_Colliders", world, Vector3.zero).transform,
                Gameplay = Node("06_Gameplay_Triggers_Spawns_Shortcuts", world, Vector3.zero).transform,
            };

            // 1. Cielo nocturno cobalto/violeta y ojos sutiles en el firmamento del Claustro C02
            var atmoProfile = BuildChapelMasterProfile();
            var atmo = Atmosphere(atmoProfile);
            atmo.transform.SetParent(roots.Lighting, true);
            var sun = RenderSettings.sun;
            if (sun != null) sun.transform.SetParent(roots.Lighting, true);
            BuildSkyEyes(roots.Lighting, new Vector3(124f, 8f, 144f));

            var roomsById = data.rooms.ToDictionary(r => r.id);

            // 2. Arquitectura primaria y enmarcado de las 5 plantas (-20..+44 m)
            BuildChapelV2DecksAndInlays(data, roots);
            BuildChapelV2LinksAndTransitions(data, roots, roomsById);
            BuildChapelV2WallsOpeningsAndGalleries(data, roots, roomsById);
            BuildChapelV2VaultsArcadesAndWindows(data, roots);
            BuildChapelV2BellsRootsWaterAndDecor(data, roots, roomsById);
            BuildChapelV2CageLifts(data, roots);

            // 3. Iluminación URP controlada, 67 props, 10 cierres, KillPlane, actores, misiones Q1..Q4, loot PR#17 y audio/VFX
            BuildChapelV2Lighting(data, roots, roomsById);
            BuildChapelV2Props(data, roots);
            BuildChapelV2GatesAndSideChambers(data, roots);
            BuildChapelV2GameplayActorsAndQuests(data, roots);
            BuildChapelV2VfxAndAudio(data, roots);

            // 4. NavMesh multi-planta (-20..+44 m) + jugador y cámara en START_C00 (108, -10, 15)
            if (!isPreview)
                BakeChapelV2NavMesh(roots);
            if (_pRemnant != null)
                Place(_pRemnant, roots.Gameplay, Vector3.zero);

            var startSpawn = data.spawns.First(s => s.id == "START_C00");
            PlayerAndCamera(roots.Gameplay, V(startSpawn.position), startSpawn.yaw);

            // 5. Auditoría técnica determinista de geometría, gálibos, spawns y luces URP <= 4
            AuditChapelV2(data, roots, report);

            if (isPreview)
            {
                Directory.CreateDirectory("Temp");
                string previewPath = "Temp/" + sceneName + ".unity";
                EditorSceneManager.SaveScene(scene, previewPath);
                return previewPath;
            }
            return Save(scene, sceneName);
        }

        // =====================================================================
        // M01 — LOSAS TRANSITABLES (52 deckRects + 4 plataformas de salto + taraceas/fieltros)
        // =====================================================================

        static void BuildChapelV2DecksAndInlays(P00ArchFile data, ChapelRoots roots)
        {
            var floorsParent = Node("Rooms_Decks", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Floor_Inlays_And_Felts", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Decks", roots.Colliders, Vector3.zero).transform;

            // Marcadores lógicos de las 22 zonas
            foreach (var r in data.rooms)
            {
                var zm = Node("Zona_" + r.id, roots.Gameplay, V(r.center));
                var lm = zm.AddComponent<LevelMarker>();
                lm.id = r.id;
                lm.kind = r.role;
                lm.notes = r.title + ". " + r.notes;
                lm.size = new Vector3(r.sizeXZ[0], r.clearHeight, r.sizeXZ[1]);
            }

            var zoneFloorNodes = new Dictionary<string, Transform>();
            int di = 0;
            foreach (var d in data.deckRects)
            {
                if (!zoneFloorNodes.TryGetValue(d.zone, out var zNode))
                {
                    zNode = Node("Floor_" + d.zone, floorsParent, Vector3.zero).transform;
                    zoneFloorNodes[d.zone] = zNode;
                }

                Vector3 c = V(d.center);
                Vector3 sz = V(d.size);
                AddStaticBoxCollider(colParent, $"Col_Deck_{d.zone}_{di}", c, sz);

                Rect rect = Rect.MinMaxRect(c.x - sz.x * 0.5f, c.z - sz.z * 0.5f, c.x + sz.x * 0.5f, c.z + sz.z * 0.5f);
                float minY = c.y - sz.y * 0.5f, maxY = c.y + sz.y * 0.5f;
                string fMat = FloorMatForZone(d.zone);
                int ti = 0;
                foreach (var tile in SubdivideRect(rect, ModuleMaxSpan))
                {
                    var mb = new WorldMeshBuilder();
                    mb.AddWorldBox(new Vector3(tile.xMin, minY, tile.yMin),
                                   new Vector3(tile.xMax, maxY, tile.yMax),
                                   FloorUvPerMeter, top: true, bottom: maxY > 0.5f || minY > -19.5f);
                    BakeVisualMesh($"deck_{d.zone}_{di}_{ti}", $"Deck_{d.zone}_{di}_{ti}", zNode,
                        new Vector3(tile.center.x, maxY, tile.center.y), mb, fMat);
                    ti++;
                }
                di++;
            }

            // Brocales de remate junto a los pozos de ascensor en C04 (46,16,150) y H2 (88,44,292) para paso limpio a la jaula 5x5
            AddLiftCollarSlabs(floorsParent, colParent, "C04", new Vector3(46f, 16f, 150f));
            AddLiftCollarSlabs(floorsParent, colParent, "H2", new Vector3(88f, 44f, 292f));

            // Las 4 repisas de salto opcional (T1, H1, H2, T3)
            for (int ji = 0; ji < data.jumps.Length; ji++)
            {
                var j = data.jumps[ji];
                Vector3 land = V(j.landing);
                float sx = j.sizeXZ[0], sz = j.sizeXZ[1];
                AddStaticBoxCollider(colParent, $"Col_JumpLedge_{j.zone}_{ji}",
                    new Vector3(land.x, land.y - 0.18f, land.z), new Vector3(sx, 0.36f, sz));

                var mb = new WorldMeshBuilder();
                mb.AddWorldBox(new Vector3(land.x - sx * 0.5f, land.y - 0.36f, land.z - sz * 0.5f),
                               new Vector3(land.x + sx * 0.5f, land.y, land.z + sz * 0.5f), TrimUvPerMeter);
                BakeVisualMesh($"jump_ledge_{j.zone}_{ji}", $"JumpLedge_{j.zone}", trimParent, land, mb, "P00_StoneTrim");
            }

            // En H2 (salto horizontal Z=288 -> Z=285 sobre C07): cornisa recogida de seguridad a Y=43,0 m que impide caer sobre el tejado de C07
            AddStaticBoxCollider(colParent, "Col_H2_JumpCatchGutter",
                new Vector3(112f, 42.82f, 286.0f), new Vector3(4.6f, 0.36f, 5.4f));
            {
                var gMb = new WorldMeshBuilder();
                gMb.AddWorldBox(new Vector3(109.7f, 42.64f, 283.3f), new Vector3(114.3f, 43.00f, 288.4f), TrimUvPerMeter);
                BakeVisualMesh("h2_jump_gutter", "H2_ButtressCatchCornice", trimParent, new Vector3(112f, 43f, 286f), gMb, "P00_StoneCold");
            }

            // Taracea gótica ajedrezada en la nave central de C07 (+0,016 m, cero Z-fighting)
            {
                var c07Inlay = new WorldMeshBuilder();
                for (int ix = 0; ix < 6; ix++)
                for (int iz = 0; iz < 8; iz++)
                {
                    if ((ix + iz) % 2 != 0) continue;
                    float x0 = 116f + ix * 8f, z0 = 248f + iz * 8f;
                    c07Inlay.AddQuad(new Vector3(x0, 0.016f, z0), new Vector3(x0, 0.016f, z0 + 8f),
                                     new Vector3(x0 + 8f, 0.016f, z0 + 8f), new Vector3(x0 + 8f, 0.016f, z0),
                                     Vector3.up, 0.25f);
                }
                BakeVisualMesh("c07_nave_inlay", "C07_GothicCheckerInlay", trimParent, new Vector3(140f, 0.016f, 280f), c07Inlay, "P00_StoneTrim");
            }

            // Las 3 alfombras de fieltro mudo en T2 (Z 203-210, 236-243, 268-274 a Y=16,018 m)
            var q3 = data.quests.FirstOrDefault(q => q.id == "Q3");
            if (q3?.feltZ != null)
            {
                var feltMb = new WorldMeshBuilder();
                foreach (var fz in q3.feltZ)
                {
                    feltMb.AddWorldBox(new Vector3(41.1f, 16.002f, fz.x), new Vector3(46.9f, 16.020f, fz.y), 0.5f, bottom: false);
                }
                BakeVisualMesh("t2_felt_strips", "T2_MuteFeltRunners", trimParent, new Vector3(44f, 16.02f, 244f), feltMb, "P00_WineCloth");
            }
        }

        static void AddLiftCollarSlabs(Transform floorsParent, Transform colParent, string zone, Vector3 shaftTop)
        {
            // El hueco del deckRect es 6x6 m [cx-3..cx+3, cz-3..cz+3] y la plataforma del ascensor es 5x5 m [cx-2.5..cx+2.5]:
            // añadimos un collarín de piedra de 0,46 m por los 4 bordes para dejar una holgura limpia de 0,04 m sin hueco de caída.
            const float rim = 0.46f, slabH = 0.35f;
            float yMid = shaftTop.y - slabH * 0.5f;
            AddStaticBoxCollider(colParent, $"Col_LiftCollarW_{zone}", new Vector3(shaftTop.x - 3f + rim * 0.5f, yMid, shaftTop.z), new Vector3(rim, slabH, 6f));
            AddStaticBoxCollider(colParent, $"Col_LiftCollarE_{zone}", new Vector3(shaftTop.x + 3f - rim * 0.5f, yMid, shaftTop.z), new Vector3(rim, slabH, 6f));
            AddStaticBoxCollider(colParent, $"Col_LiftCollarS_{zone}", new Vector3(shaftTop.x, yMid, shaftTop.z - 3f + rim * 0.5f), new Vector3(6f - rim * 2f, slabH, rim));
            AddStaticBoxCollider(colParent, $"Col_LiftCollarN_{zone}", new Vector3(shaftTop.x, yMid, shaftTop.z + 3f - rim * 0.5f), new Vector3(6f - rim * 2f, slabH, rim));

            var mb = new WorldMeshBuilder();
            mb.AddWorldBox(new Vector3(shaftTop.x - 3f, shaftTop.y - slabH, shaftTop.z - 3f), new Vector3(shaftTop.x - 3f + rim, shaftTop.y, shaftTop.z + 3f), TrimUvPerMeter);
            mb.AddWorldBox(new Vector3(shaftTop.x + 3f - rim, shaftTop.y - slabH, shaftTop.z - 3f), new Vector3(shaftTop.x + 3f, shaftTop.y, shaftTop.z + 3f), TrimUvPerMeter);
            mb.AddWorldBox(new Vector3(shaftTop.x - 3f + rim, shaftTop.y - slabH, shaftTop.z - 3f), new Vector3(shaftTop.x + 3f - rim, shaftTop.y, shaftTop.z - 3f + rim), TrimUvPerMeter);
            mb.AddWorldBox(new Vector3(shaftTop.x - 3f + rim, shaftTop.y - slabH, shaftTop.z + 3f - rim), new Vector3(shaftTop.x + 3f - rim, shaftTop.y, shaftTop.z + 3f), TrimUvPerMeter);
            BakeVisualMesh("lift_collar_" + zone, "LiftCollar_" + zone, floorsParent, shaftTop, mb, "P00_StoneTrim");
        }

        // =====================================================================
        // M06 — LOS 26 ENLACES (L00..L25) Y LAS 17 TRANSICIONES (R00..R23, ST_A..ST_G)
        // =====================================================================

        static void BuildChapelV2LinksAndTransitions(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var linksParent = Node("Links_And_Stairs", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Stair_Rails_And_Bridges", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Links_And_Stairs", roots.Colliders, Vector3.zero).transform;

            var transById = data.transitions.ToDictionary(t => t.id);
            var transByLink = new Dictionary<string, P00Transition>();
            foreach (var t in data.transitions)
                if (t.link.StartsWith("L")) transByLink[t.link] = t;

            // 1. Construir los tramos planos (walkSegments que no son una transición inclinada)
            int wsi = 0;
            foreach (var ws in data.walkSegments)
            {
                if (transById.ContainsKey(ws.id) || transByLink.ContainsKey(ws.id)) continue;
                Vector3 a = V(ws.start), b = V(ws.end);
                Vector3 d = b - a;
                float len = new Vector2(d.x, d.z).magnitude;
                if (len < 0.05f) continue;

                bool alongZ = Mathf.Abs(d.z) >= Mathf.Abs(d.x);
                float y = a.y;
                float slabT = 0.36f;
                Vector3 min = alongZ
                    ? new Vector3(a.x - ws.width * 0.5f, y - slabT, Mathf.Min(a.z, b.z))
                    : new Vector3(Mathf.Min(a.x, b.x), y - slabT, a.z - ws.width * 0.5f);
                Vector3 max = alongZ
                    ? new Vector3(a.x + ws.width * 0.5f, y, Mathf.Max(a.z, b.z))
                    : new Vector3(Mathf.Max(a.x, b.x), y, a.z + ws.width * 0.5f);

                AddStaticBoxCollider(colParent, $"Col_WalkSeg_{ws.id}_{wsi}", (min + max) * 0.5f, max - min);

                var fMb = new WorldMeshBuilder();
                fMb.AddWorldBox(min, max, FloorUvPerMeter);
                BakeVisualMesh($"walkseg_{ws.id}_{wsi}", $"LinkFloor_{ws.id}_{wsi}", linksParent, (a + b) * 0.5f, fMb, "P00_Flagstone");
                wsi++;
            }

            // 2. Cerramientos laterales y cubiertas de todos los enlaces planos (corredores y pasarelas aéreas L20, L21, L22, L24)
            foreach (var lk in data.links)
            {
                if (lk.kind == "lift") continue; // los pozos de ascensor se cierran en BuildChapelV2CageLifts
                if (transByLink.ContainsKey(lk.id)) continue; // los túneles inclinados se cierran junto con su rampa

                BuildEnclosedLinkShell(lk, linksParent, trimParent, colParent);
            }

            // 3. Las 17 transiciones inclinadas (rampas y escaleras con BoxCollider inclinado continuo)
            foreach (var tr in data.transitions)
            {
                BuildSlopedTransitionV2(data, tr, linksParent, trimParent, colParent);
            }
        }

        static void BuildEnclosedLinkShell(P00Link lk, Transform linksParent, Transform trimParent, Transform colParent)
        {
            Vector3 a = V(lk.start), b = V(lk.end);
            bool alongZ = lk.axis == "Z";
            float y0 = Mathf.Min(a.y, b.y);
            float h = Mathf.Max(6.5f, lk.clearHeight);
            float wt = Mathf.Max(0.60f, lk.wallThickness);
            float hw = lk.clearWidth * 0.5f;
            bool skyBridge = y0 >= 15.5f; // L18, L19, L20, L21, L22, L24

            float uMin = alongZ ? Mathf.Min(a.z, b.z) : Mathf.Min(a.x, b.x);
            float uMax = alongZ ? Mathf.Max(a.z, b.z) : Mathf.Max(a.x, b.x);
            if (uMax - uMin < 0.2f) return;

            var shellMb = new WorldMeshBuilder();
            var trimMb = new WorldMeshBuilder();

            if (alongZ)
            {
                float cx = a.x;
                // Colisionadores físicos laterales completos + techo (cero caída al vacío)
                AddStaticBoxCollider(colParent, $"Col_LinkWallW_{lk.id}", new Vector3(cx - hw - wt * 0.5f, y0 + h * 0.5f, (uMin + uMax) * 0.5f), new Vector3(wt, h, uMax - uMin));
                AddStaticBoxCollider(colParent, $"Col_LinkWallE_{lk.id}", new Vector3(cx + hw + wt * 0.5f, y0 + h * 0.5f, (uMin + uMax) * 0.5f), new Vector3(wt, h, uMax - uMin));
                AddStaticBoxCollider(colParent, $"Col_LinkCeil_{lk.id}", new Vector3(cx, y0 + h + 0.3f, (uMin + uMax) * 0.5f), new Vector3(lk.clearWidth + wt * 2f, 0.6f, uMax - uMin));

                if (skyBridge)
                {
                    // Pasarela gótica aérea con antepecho de 1,35 m, pilares cada 6 m, dintel alto y cubierta de piedra
                    shellMb.AddWorldBox(new Vector3(cx - hw - wt, y0 - 0.35f, uMin), new Vector3(cx - hw, y0 + 1.35f, uMax), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(cx + hw, y0 - 0.35f, uMin), new Vector3(cx + hw + wt, y0 + 1.35f, uMax), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(cx - hw - wt, y0 + h - 1.6f, uMin), new Vector3(cx - hw, y0 + h, uMax), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(cx + hw, y0 + h - 1.6f, uMin), new Vector3(cx + hw + wt, y0 + h, uMax), WallUvPerMeter);
                    int posts = Mathf.Max(2, Mathf.RoundToInt((uMax - uMin) / 6f) + 1);
                    for (int pi = 0; pi < posts; pi++)
                    {
                        float pz = Mathf.Lerp(uMin + 0.4f, uMax - 0.4f, (float)pi / (posts - 1));
                        trimMb.AddWorldBox(new Vector3(cx - hw - wt, y0 + 1.35f, pz - 0.35f), new Vector3(cx - hw, y0 + h - 1.6f, pz + 0.35f), TrimUvPerMeter);
                        trimMb.AddWorldBox(new Vector3(cx + hw, y0 + 1.35f, pz - 0.35f), new Vector3(cx + hw + wt, y0 + h - 1.6f, pz + 0.35f), TrimUvPerMeter);
                    }
                }
                else
                {
                    shellMb.AddWorldBox(new Vector3(cx - hw - wt, y0 - 0.2f, uMin), new Vector3(cx - hw, y0 + h, uMax), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(cx + hw, y0 - 0.2f, uMin), new Vector3(cx + hw + wt, y0 + h, uMax), WallUvPerMeter);
                }
                shellMb.AddWorldBox(new Vector3(cx - hw - wt, y0 + h, uMin), new Vector3(cx + hw + wt, y0 + h + 0.55f, uMax), WallUvPerMeter);
            }
            else
            {
                float cz = a.z;
                AddStaticBoxCollider(colParent, $"Col_LinkWallS_{lk.id}", new Vector3((uMin + uMax) * 0.5f, y0 + h * 0.5f, cz - hw - wt * 0.5f), new Vector3(uMax - uMin, h, wt));
                AddStaticBoxCollider(colParent, $"Col_LinkWallN_{lk.id}", new Vector3((uMin + uMax) * 0.5f, y0 + h * 0.5f, cz + hw + wt * 0.5f), new Vector3(uMax - uMin, h, wt));
                AddStaticBoxCollider(colParent, $"Col_LinkCeil_{lk.id}", new Vector3((uMin + uMax) * 0.5f, y0 + h + 0.3f, cz), new Vector3(uMax - uMin, 0.6f, lk.clearWidth + wt * 2f));

                if (skyBridge)
                {
                    shellMb.AddWorldBox(new Vector3(uMin, y0 - 0.35f, cz - hw - wt), new Vector3(uMax, y0 + 1.35f, cz - hw), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(uMin, y0 - 0.35f, cz + hw), new Vector3(uMax, y0 + 1.35f, cz + hw + wt), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(uMin, y0 + h - 1.6f, cz - hw - wt), new Vector3(uMax, y0 + h, cz - hw), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(uMin, y0 + h - 1.6f, cz + hw), new Vector3(uMax, y0 + h, cz + hw + wt), WallUvPerMeter);
                    int posts = Mathf.Max(2, Mathf.RoundToInt((uMax - uMin) / 6f) + 1);
                    for (int pi = 0; pi < posts; pi++)
                    {
                        float px = Mathf.Lerp(uMin + 0.4f, uMax - 0.4f, (float)pi / (posts - 1));
                        trimMb.AddWorldBox(new Vector3(px - 0.35f, y0 + 1.35f, cz - hw - wt), new Vector3(px + 0.35f, y0 + h - 1.6f, cz - hw), TrimUvPerMeter);
                        trimMb.AddWorldBox(new Vector3(px - 0.35f, y0 + 1.35f, cz + hw), new Vector3(px + 0.35f, y0 + h - 1.6f, cz + hw + wt), TrimUvPerMeter);
                    }
                }
                else
                {
                    shellMb.AddWorldBox(new Vector3(uMin, y0 - 0.2f, cz - hw - wt), new Vector3(uMax, y0 + h, cz - hw), WallUvPerMeter);
                    shellMb.AddWorldBox(new Vector3(uMin, y0 - 0.2f, cz + hw), new Vector3(uMax, y0 + h, cz + hw + wt), WallUvPerMeter);
                }
                shellMb.AddWorldBox(new Vector3(uMin, y0 + h, cz - hw - wt), new Vector3(uMax, y0 + h + 0.55f, cz + hw + wt), WallUvPerMeter);
            }

            Vector3 origin = (a + b) * 0.5f;
            BakeVisualMesh("linkshell_" + lk.id, "LinkShell_" + lk.id, linksParent, origin, shellMb, "P00_StoneWet");
            BakeVisualMesh("linktrim_" + lk.id, "LinkTrim_" + lk.id, trimParent, origin, trimMb, "P00_StoneTrim");
        }

        static void BuildSlopedTransitionV2(P00ArchFile data, P00Transition tr, Transform linksParent, Transform trimParent, Transform colParent)
        {
            Vector3 a = V(tr.start), b = V(tr.end);
            Vector3 delta = b - a;
            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            float run = horiz.magnitude;
            if (run < 0.1f) return;

            float slopeLen = delta.magnitude;
            const float colThick = 0.36f;
            Vector3 slopeDir = delta / slopeLen;
            Vector3 right = Vector3.Cross(Vector3.up, horiz.normalized).normalized;
            Vector3 upNormal = Vector3.Cross(slopeDir, right).normalized;
            if (upNormal.y < 0f) upNormal = -upNormal;

            Quaternion rot = Quaternion.LookRotation(slopeDir, upNormal);
            Vector3 mid = (a + b) * 0.5f - upNormal * (colThick * 0.5f);
            AddStaticBoxCollider(colParent, "Col_Slope_" + tr.id, mid, new Vector3(tr.width, colThick, slopeLen + 0.12f), rot);

            // Geometría visual de peldaños (stairs) o losa nervada inclinada (ramp)
            var stepMb = new WorldMeshBuilder();
            var railMb = new WorldMeshBuilder();
            bool alongZ = Mathf.Abs(delta.z) >= Mathf.Abs(delta.x);
            float hw = tr.width * 0.5f;

            if (tr.kind == "stairs" && tr.risers > 0)
            {
                bool solidUnder = tr.id == "ST_A" || tr.id == "ST_B" || tr.id == "ST_C";
                float underFloorY = tr.id == "ST_C" ? -20f : -9f;
                for (int i = 0; i < tr.risers; i++)
                {
                    float t0 = (float)i / tr.risers, t1 = (float)(i + 1) / tr.risers;
                    Vector3 p0 = Vector3.Lerp(a, b, t0);
                    Vector3 p1 = Vector3.Lerp(a, b, t1);
                    float stepTop = Mathf.Max(p0.y, p1.y);
                    float stepBot = solidUnder ? underFloorY : Mathf.Min(p0.y, p1.y) - 0.42f;
                    if (alongZ)
                    {
                        stepMb.AddWorldBox(new Vector3(a.x - hw, stepBot, Mathf.Min(p0.z, p1.z)),
                                           new Vector3(a.x + hw, stepTop, Mathf.Max(p0.z, p1.z)), FloorUvPerMeter);
                    }
                    else
                    {
                        stepMb.AddWorldBox(new Vector3(Mathf.Min(p0.x, p1.x), stepBot, a.z - hw),
                                           new Vector3(Mathf.Max(p0.x, p1.x), stepTop, a.z + hw), FloorUvPerMeter);
                    }
                }
                if (solidUnder)
                {
                    // Cerrar físicamente la cuña baja bajo ST_A, ST_B y ST_C para evitar gálibos bajos bajo escalera
                    float minY = Mathf.Min(a.y, b.y), maxY = Mathf.Max(a.y, b.y);
                    Vector3 wCenter = new Vector3((a.x + b.x) * 0.5f, (minY + maxY) * 0.5f - 0.6f, (a.z + b.z) * 0.5f);
                    Vector3 wSize = alongZ
                        ? new Vector3(tr.width - 0.2f, Mathf.Max(1f, (maxY - minY) * 0.55f), Mathf.Abs(b.z - a.z) * 0.55f)
                        : new Vector3(Mathf.Abs(b.x - a.x) * 0.55f, Mathf.Max(1f, (maxY - minY) * 0.55f), tr.width - 0.2f);
                    // Desplazar la cuña hacia la mitad alta de la escalera
                    Vector3 highHalf = Vector3.Lerp(a.y > b.y ? a : b, a.y > b.y ? b : a, 0.28f);
                    wCenter.x = highHalf.x;
                    wCenter.z = highHalf.z;
                    wCenter.y = minY + wSize.y * 0.5f;
                    AddStaticBoxCollider(colParent, "Col_UnderStair_" + tr.id, wCenter, wSize);
                }
            }
            else
            {
                int slices = Mathf.Max(4, Mathf.CeilToInt(run / 3f));
                for (int i = 0; i < slices; i++)
                {
                    float t0 = (float)i / slices, t1 = (float)(i + 1) / slices;
                    Vector3 p0 = Vector3.Lerp(a, b, t0), p1 = Vector3.Lerp(a, b, t1);
                    Vector3 rOff = right * hw;
                    Vector3 v0 = p0 - rOff, v1 = p1 - rOff, v2 = p1 + rOff, v3 = p0 + rOff;
                    stepMb.AddQuad(v0, v1, v2, v3, upNormal, FloorUvPerMeter);
                    Vector3 dOff = Vector3.down * 0.40f;
                    stepMb.AddQuad(v0 + dOff, v3 + dOff, v2 + dOff, v1 + dOff, -upNormal, FloorUvPerMeter);
                    stepMb.AddQuad(v0 + dOff, v1 + dOff, v1, v0, -right, WallUvPerMeter);
                    stepMb.AddQuad(v3, v2, v2 + dOff, v3 + dOff, right, WallUvPerMeter);
                }
            }

            // Cerramiento de túnel inclinado si pertenece a un enlace L*, o barandillas si es escalera interior / cielo abierto (R23, ST_*)
            bool isLinkTunnel = tr.link.StartsWith("L") && tr.id != "R23";
            if (isLinkTunnel)
            {
                var lk = data.links.FirstOrDefault(x => x.id == tr.link);
                float clearH = lk != null ? Mathf.Max(7.2f, lk.clearHeight) : 8.0f;
                const float wt = 0.65f;
                int slices = Mathf.Max(3, Mathf.CeilToInt(run / 4f));
                for (int i = 0; i < slices; i++)
                {
                    float t0 = (float)i / slices, t1 = (float)(i + 1) / slices;
                    Vector3 p0 = Vector3.Lerp(a, b, t0), p1 = Vector3.Lerp(a, b, t1);
                    float yBot = Mathf.Min(p0.y, p1.y) - 0.45f;
                    float yCeil = Mathf.Max(p0.y, p1.y) + clearH;
                    if (alongZ)
                    {
                        float z0 = Mathf.Min(p0.z, p1.z), z1 = Mathf.Max(p0.z, p1.z);
                        stepMb.AddWorldBox(new Vector3(a.x - hw - wt, yBot, z0), new Vector3(a.x - hw, yCeil, z1), WallUvPerMeter);
                        stepMb.AddWorldBox(new Vector3(a.x + hw, yBot, z0), new Vector3(a.x + hw + wt, yCeil, z1), WallUvPerMeter);
                        stepMb.AddWorldBox(new Vector3(a.x - hw - wt, yCeil, z0), new Vector3(a.x + hw + wt, yCeil + 0.55f, z1), WallUvPerMeter);
                    }
                    else
                    {
                        float x0 = Mathf.Min(p0.x, p1.x), x1 = Mathf.Max(p0.x, p1.x);
                        stepMb.AddWorldBox(new Vector3(x0, yBot, a.z - hw - wt), new Vector3(x1, yCeil, a.z - hw), WallUvPerMeter);
                        stepMb.AddWorldBox(new Vector3(x0, yBot, a.z + hw), new Vector3(x1, yCeil, a.z + hw + wt), WallUvPerMeter);
                        stepMb.AddWorldBox(new Vector3(x0, yCeil, a.z - hw - wt), new Vector3(x1, yCeil + 0.55f, a.z + hw + wt), WallUvPerMeter);
                    }
                }

                // Colisionadores laterales y de techo inclinados acompañando la pendiente exacta
                Vector3 wallMidCenter = (a + b) * 0.5f + Vector3.up * (clearH * 0.5f);
                AddStaticBoxCollider(colParent, "Col_TunnelWallL_" + tr.id, wallMidCenter - right * (hw + wt * 0.5f),
                    new Vector3(wt, clearH + 1.5f, slopeLen + 0.2f), rot);
                AddStaticBoxCollider(colParent, "Col_TunnelWallR_" + tr.id, wallMidCenter + right * (hw + wt * 0.5f),
                    new Vector3(wt, clearH + 1.5f, slopeLen + 0.2f), rot);
                AddStaticBoxCollider(colParent, "Col_TunnelCeil_" + tr.id, (a + b) * 0.5f + upNormal * (clearH + 0.3f),
                    new Vector3(tr.width + wt * 2f, 0.6f, slopeLen + 0.2f), rot);
            }
            else if (tr.rails)
            {
                // Barandillas de piedra/hierro de 1,20 m + colisionador lateral anticaída de 2,2 m en escaleras vistas
                float rh = Mathf.Max(1.20f, tr.railHeight);
                float rt = Mathf.Max(0.22f, tr.railThickness);
                int posts = Mathf.Max(3, Mathf.RoundToInt(run / 3.5f) + 1);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector3 sideOff = right * (sgn * (hw - rt * 0.5f));
                    AddStaticBoxCollider(colParent, $"Col_StairRail_{tr.id}_{(sgn < 0 ? "L" : "R")}",
                        (a + b) * 0.5f + sideOff + Vector3.up * 1.1f,
                        new Vector3(rt, 2.2f, slopeLen), rot);

                    for (int pi = 0; pi < posts; pi++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (float)pi / (posts - 1)) + sideOff;
                        railMb.AddWorldBox(new Vector3(p.x - rt * 0.5f, p.y - 0.15f, p.z - rt * 0.5f),
                                           new Vector3(p.x + rt * 0.5f, p.y + rh, p.z + rt * 0.5f), TrimUvPerMeter);
                    }
                    // Pasamanos superior continuo
                    for (int si = 0; si < posts - 1; si++)
                    {
                        Vector3 p0 = Vector3.Lerp(a, b, (float)si / (posts - 1)) + sideOff + Vector3.up * (rh - 0.14f);
                        Vector3 p1 = Vector3.Lerp(a, b, (float)(si + 1) / (posts - 1)) + sideOff + Vector3.up * (rh - 0.14f);
                        railMb.AddWorldBox(new Vector3(Mathf.Min(p0.x, p1.x) - rt * 0.5f, Mathf.Min(p0.y, p1.y), Mathf.Min(p0.z, p1.z) - rt * 0.5f),
                                           new Vector3(Mathf.Max(p0.x, p1.x) + rt * 0.5f, Mathf.Max(p0.y, p1.y) + 0.16f, Mathf.Max(p0.z, p1.z) + rt * 0.5f),
                                           TrimUvPerMeter);
                    }
                }
            }

            BakeVisualMesh("trans_" + tr.id, "Transition_" + tr.id, linksParent, (a + b) * 0.5f, stepMb, "P00_FlagstoneCold");
            BakeVisualMesh("transrail_" + tr.id, "TransitionRails_" + tr.id, trimParent, (a + b) * 0.5f, railMb, "P00_StoneTrim");
        }

        // =====================================================================
        // M02 & M07 — MUROS, APERTURAS T3 EN C07, POZOS C03/C05, GALERÍAS T1/T3, TORRE H1 Y MIRADOR H2
        // =====================================================================

        static void BuildChapelV2WallsOpeningsAndGalleries(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var wallsParent = Node("Rooms_Walls", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Walls_Arches_And_Rails", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Walls_And_Rails", roots.Colliders, Vector3.zero).transform;

            var t3Room = rooms["T3"];

            // 1. Los 130 wallRuns con sustracción 2D automática de las 4 aberturas altas de T3 (Y=16..21) sobre C07
            int wi = 0;
            foreach (var wr in data.wallRuns)
            {
                var room = rooms[wr.zone];
                var wallRects2D = new List<Rect> { Rect.MinMaxRect(wr.fromM, wr.baseY, wr.toM, wr.baseY + wr.height) };

                if (wr.zone == "C07" && t3Room.openings != null)
                {
                    var cuts = new List<Rect>();
                    foreach (var op in t3Room.openings)
                    {
                        if (op.side != wr.side) continue;
                        float centerU = wr.axis == "X" ? op.centerXZ.x : op.centerXZ.y;
                        cuts.Add(Rect.MinMaxRect(centerU - op.width * 0.5f, t3Room.floorY, centerU + op.width * 0.5f, t3Room.floorY + op.height));
                    }
                    if (cuts.Count > 0) wallRects2D = SubtractRects(wallRects2D[0], cuts);
                }

                string wMat = WallMatForZone(wr.zone);
                int subIdx = 0;
                foreach (var r2 in wallRects2D)
                {
                    BuildWallPanel2D(wr, r2, wMat, $"w_{wr.zone}_{wi}_{subIdx}", wallsParent, colParent);
                    subIdx++;
                }
                wi++;
            }

            // 2. Dinteles y arquivoltas de 6 facetas sobre todas las aberturas de salas (incluidas las de T3)
            foreach (var r in data.rooms)
            {
                if (r.openings == null || r.id == "H1" || r.id == "H2" || r.id == "T1") continue;
                for (int oi = 0; oi < r.openings.Length; oi++)
                {
                    BuildOpeningLintelAndArchV2(r, r.openings[oi], oi, wallsParent, trimParent, colParent);
                }
            }

            // 3. C03 Pozo Hundido (Y=-9..0) + balaustradas superiores y del puente central
            BuildC03WellWallsAndRails(wallsParent, trimParent, colParent);

            // 4. C05 Balcón en U (Y=-12 sobre Y=-20)
            BuildC05BalconySupportsAndRails(wallsParent, trimParent, colParent);

            // 5. T1 Triforio del Claustro (open_gallery en Y=16..26 sobre C02)
            BuildT1OpenGallery(rooms["T1"], wallsParent, trimParent, colParent);

            // 6. T3 Galerías Colgantes (shared_nave en Y=16 dentro de C07): celosía continua de hierro suelo-bóveda + bolsillo de salto
            BuildT3ContinuousIronLattice(trimParent, colParent);

            // 7. H1 Campanario Roto (open_tower Y=16..48) y H2 Mirador de los Arbotantes (Y=44, bloqueo total de caída sobre C07)
            BuildH1OpenBelfryTower(wallsParent, trimParent, colParent);
            BuildH2FlyingButtressWalk(wallsParent, trimParent, colParent);
        }

        static void BuildWallPanel2D(P00WallRun wr, Rect r2, string matName, string key, Transform wallsParent, Transform colParent)
        {
            float wt = Mathf.Max(0.55f, wr.thickness);
            Vector3 min, max;
            if (wr.axis == "X")
            {
                float z0 = wr.side == "S" ? wr.fixedCoord - wt : wr.fixedCoord;
                float z1 = wr.side == "S" ? wr.fixedCoord : wr.fixedCoord + wt;
                min = new Vector3(r2.xMin, r2.yMin, z0);
                max = new Vector3(r2.xMax, r2.yMax, z1);
            }
            else
            {
                float x0 = wr.side == "W" ? wr.fixedCoord - wt : wr.fixedCoord;
                float x1 = wr.side == "W" ? wr.fixedCoord : wr.fixedCoord + wt;
                min = new Vector3(x0, r2.yMin, r2.xMin);
                max = new Vector3(x1, r2.yMax, r2.xMax);
            }

            AddStaticBoxCollider(colParent, "Col_" + key, (min + max) * 0.5f, max - min);

            // Subdividir en módulos <= 10 m para que ningún tramo de muro acumule más de 4 luces puntuales URP
            int nu = Mathf.Max(1, Mathf.CeilToInt(r2.width / 10f));
            int nv = Mathf.Max(1, Mathf.CeilToInt(r2.height / 12f));
            for (int iu = 0; iu < nu; iu++)
            for (int iv = 0; iv < nv; iv++)
            {
                float u0 = Mathf.Lerp(r2.xMin, r2.xMax, (float)iu / nu);
                float u1 = Mathf.Lerp(r2.xMin, r2.xMax, (float)(iu + 1) / nu);
                float v0 = Mathf.Lerp(r2.yMin, r2.yMax, (float)iv / nv);
                float v1 = Mathf.Lerp(r2.yMin, r2.yMax, (float)(iv + 1) / nv);
                Vector3 sMin = wr.axis == "X" ? new Vector3(u0, v0, min.z) : new Vector3(min.x, v0, u0);
                Vector3 sMax = wr.axis == "X" ? new Vector3(u1, v1, max.z) : new Vector3(max.x, v1, u1);
                var mb = new WorldMeshBuilder();
                mb.AddWorldBox(sMin, sMax, WallUvPerMeter);
                BakeVisualMesh($"{key}_{iu}_{iv}", $"Wall_{wr.zone}_{wr.side}", wallsParent, (sMin + sMax) * 0.5f, mb, matName);
            }
        }

        static void BuildOpeningLintelAndArchV2(P00Room room, P00Opening op, int opIdx,
                                                Transform wallsParent, Transform trimParent, Transform colParent)
        {
            float thY = room.floorY;
            float jY = thY + Mathf.Max(3.6f, op.jambHeight);
            float crownY = thY + Mathf.Max(5.0f, op.height);
            float wallTopY = room.id == "T3" ? 32.0f : Mathf.Max(crownY + 0.8f, room.floorY + room.clearHeight);
            float wt = Mathf.Max(0.60f, room.wallThickness);
            float halfW = op.width * 0.5f;
            bool alongX = op.side == "N" || op.side == "S";
            float fixedLine = alongX ? op.centerXZ.y : op.centerXZ.x;
            float centerAlong = alongX ? op.centerXZ.x : op.centerXZ.y;

            float d0 = (op.side == "W" || op.side == "S") ? fixedLine - wt : fixedLine;
            float d1 = (op.side == "W" || op.side == "S") ? fixedLine : fixedLine + wt;

            var lintelMb = new WorldMeshBuilder();
            var archMb = new WorldMeshBuilder();

            if (room.id != "T3")
            {
                // Macizo superior sobre el vano (para T3 ya lo construyó la sustracción 2D del muro de C07)
                Vector3 lMin = alongX
                    ? new Vector3(centerAlong - halfW, crownY, d0)
                    : new Vector3(d0, crownY, centerAlong - halfW);
                Vector3 lMax = alongX
                    ? new Vector3(centerAlong + halfW, wallTopY, d1)
                    : new Vector3(d1, wallTopY, centerAlong + halfW);
                if (wallTopY > crownY + 0.05f)
                {
                    lintelMb.AddWorldBox(lMin, lMax, WallUvPerMeter);
                    AddStaticBoxCollider(colParent, $"Col_Lintel_{room.id}_{op.link}_{opIdx}", (lMin + lMax) * 0.5f, lMax - lMin);
                }
            }

            // Arquivolta facetada de 6 segmentos enmarcando el portal
            const int facets = 6;
            for (int i = 0; i < facets; i++)
            {
                float t0 = (float)i / facets, t1 = (float)(i + 1) / facets;
                float u0 = Mathf.Lerp(centerAlong - halfW, centerAlong + halfW, t0);
                float u1 = Mathf.Lerp(centerAlong - halfW, centerAlong + halfW, t1);
                float ay0 = jY + (crownY - jY) * Mathf.Sin(Mathf.PI * t0);
                float ay1 = jY + (crownY - jY) * Mathf.Sin(Mathf.PI * t1);
                if (alongX)
                    AddArchivoltSegmentX(archMb, u0, u1, ay0, ay1, crownY + 0.25f, crownY + 0.25f, d0 - 0.08f, d1 + 0.08f);
                else
                    AddArchivoltSegmentZ(archMb, u0, u1, ay0, ay1, crownY + 0.25f, crownY + 0.25f, d0 - 0.08f, d1 + 0.08f);
            }

            Vector3 origin = new Vector3(op.centerXZ.x, crownY, op.centerXZ.y);
            BakeVisualMesh($"lintel2_{room.id}_{op.link}_{opIdx}", $"Lintel_{room.id}_{op.link}", wallsParent, origin, lintelMb, WallMatForZone(room.id));
            BakeVisualMesh($"arch2_{room.id}_{op.link}_{opIdx}", $"Arch_{room.id}_{op.link}", trimParent, origin, archMb, "P00_StoneTrim");
        }

        static void BuildParapetSegment(WorldMeshBuilder mb, Transform colParent, string name,
                                        Vector3 a, Vector3 b, float thickness, float visualH, float colliderH)
        {
            bool alongZ = Mathf.Abs(b.z - a.z) >= Mathf.Abs(b.x - a.x);
            float len = alongZ ? Mathf.Abs(b.z - a.z) : Mathf.Abs(b.x - a.x);
            if (len < 0.08f) return;

            Vector3 min = alongZ
                ? new Vector3(a.x - thickness * 0.5f, a.y, Mathf.Min(a.z, b.z))
                : new Vector3(Mathf.Min(a.x, b.x), a.y, a.z - thickness * 0.5f);
            Vector3 maxVis = alongZ
                ? new Vector3(a.x + thickness * 0.5f, a.y + visualH, Mathf.Max(a.z, b.z))
                : new Vector3(Mathf.Max(a.x, b.x), a.y + visualH, a.z + thickness * 0.5f);
            Vector3 maxCol = new Vector3(maxVis.x, a.y + colliderH, maxVis.z);

            mb.AddWorldBox(min, maxVis, TrimUvPerMeter);
            AddStaticBoxCollider(colParent, "Col_Rail_" + name, (min + maxCol) * 0.5f, maxCol - min);
        }

        static void BuildC03WellWallsAndRails(Transform wallsParent, Transform trimParent, Transform colParent)
        {
            // Muros de contención del pozo central de C03 [212..244, 128..168] de Y=-9 a Y=0 (con hueco X=215..221 en Z=128 para L06)
            var wellMb = new WorldMeshBuilder();
            void RetainingBox(string id, Vector3 min, Vector3 max)
            {
                wellMb.AddWorldBox(min, max, WallUvPerMeter);
                AddStaticBoxCollider(colParent, "Col_C03Well_" + id, (min + max) * 0.5f, max - min);
            }

            RetainingBox("W", new Vector3(211.4f, -9.35f, 128f), new Vector3(212f, 0f, 168f));
            RetainingBox("E", new Vector3(244f, -9.35f, 128f), new Vector3(244.6f, 0f, 168f));
            RetainingBox("N", new Vector3(212f, -9.35f, 168f), new Vector3(244f, 0f, 168.6f));
            RetainingBox("S_Left", new Vector3(212f, -9.35f, 127.4f), new Vector3(215f, 0f, 128f));
            RetainingBox("S_Right", new Vector3(221f, -9.35f, 127.4f), new Vector3(244f, 0f, 128f));
            RetainingBox("S_L06Lintel", new Vector3(215f, -3.6f, 127.4f), new Vector3(221f, 0f, 128f));
            BakeVisualMesh("c03_well_walls", "C03_WellRetainingWalls", wallsParent, new Vector3(228f, -4.5f, 148f), wellMb, "P00_StoneCold");

            // Balaustradas en Y=0 alrededor del pozo y del puente central (dejando libres puente [225..231], ST_A [215..221] y ST_B [235..241])
            var railMb = new WorldMeshBuilder();
            BuildParapetSegment(railMb, colParent, "C03_WellW", new Vector3(212f, 0f, 128f), new Vector3(212f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellE", new Vector3(244f, 0f, 128f), new Vector3(244f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellS1", new Vector3(212f, 0f, 128f), new Vector3(225f, 0f, 128f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellS2", new Vector3(231f, 0f, 128f), new Vector3(244f, 0f, 128f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellN1", new Vector3(212f, 0f, 168f), new Vector3(215f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellN2", new Vector3(221f, 0f, 168f), new Vector3(225f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellN3", new Vector3(231f, 0f, 168f), new Vector3(235f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_WellN4", new Vector3(241f, 0f, 168f), new Vector3(244f, 0f, 168f), 0.36f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_BridgeW", new Vector3(225.2f, 0f, 128f), new Vector3(225.2f, 0f, 168f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C03_BridgeE", new Vector3(230.8f, 0f, 128f), new Vector3(230.8f, 0f, 168f), 0.34f, 1.20f, 1.45f);
            BakeVisualMesh("c03_well_rails", "C03_BridgeAndWellBalustrades", trimParent, new Vector3(228f, 0.6f, 148f), railMb, "P00_StoneTrim");
        }

        static void BuildC05BalconySupportsAndRails(Transform wallsParent, Transform trimParent, Transform colParent)
        {
            var supMb = new WorldMeshBuilder();
            // Pilares de mampostería bajo el balcón en U de C05 (Y=-20 a Y=-12)
            foreach (float z in new[] { 46f, 62f, 78f, 93f })
            {
                supMb.AddWorldBox(new Vector3(199.1f, -20f, z - 0.5f), new Vector3(200.0f, -12.35f, z + 0.5f), TrimUvPerMeter);
                supMb.AddWorldBox(new Vector3(258.0f, -20f, z - 0.5f), new Vector3(258.9f, -12.35f, z + 0.5f), TrimUvPerMeter);
            }
            foreach (float x in new[] { 214f, 228f, 244f })
                supMb.AddWorldBox(new Vector3(x - 0.5f, -20f, 45.1f), new Vector3(x + 0.5f, -12.35f, 46.0f), TrimUvPerMeter);
            BakeVisualMesh("c05_balcony_piers", "C05_BalconySupports", wallsParent, new Vector3(236f, -16f, 66f), supMb, "P00_StoneViolet");

            var railMb = new WorldMeshBuilder();
            BuildParapetSegment(railMb, colParent, "C05_BalcW", new Vector3(200f, -12f, 46f), new Vector3(200f, -12f, 94f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcWN", new Vector3(192f, -12f, 94f), new Vector3(200f, -12f, 94f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcS", new Vector3(200f, -12f, 46f), new Vector3(258f, -12f, 46f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcE", new Vector3(258f, -12f, 46f), new Vector3(258f, -12f, 94f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcEN", new Vector3(258f, -12f, 94f), new Vector3(272f, -12f, 94f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcOuterE", new Vector3(272f, -12f, 38f), new Vector3(272f, -12f, 94f), 0.34f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_BalcOuterS", new Vector3(192f, -12f, 38f), new Vector3(272f, -12f, 38f), 0.34f, 1.20f, 1.45f);
            // Barandilla del hueco de ST_C [265..271, 46..66] dejando abierto el desembarco sur Z=46
            BuildParapetSegment(railMb, colParent, "C05_StWellW", new Vector3(265f, -12f, 46f), new Vector3(265f, -12f, 66f), 0.30f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_StWellE", new Vector3(271f, -12f, 46f), new Vector3(271f, -12f, 66f), 0.30f, 1.20f, 1.45f);
            BuildParapetSegment(railMb, colParent, "C05_StWellN", new Vector3(265f, -12f, 66f), new Vector3(271f, -12f, 66f), 0.30f, 1.20f, 1.45f);
            BakeVisualMesh("c05_balcony_rails", "C05_BalconyRails", trimParent, new Vector3(236f, -11.4f, 66f), railMb, "P00_StoneTrim");
        }

        static void BuildT1OpenGallery(P00Room t1, Transform wallsParent, Transform trimParent, Transform colParent)
        {
            // Muros exteriores de T1 (Y=16..26) con aberturas L18 (W: Z=163..169), L04 (E: Z=157..163) y L21 (N: X=163..169)
            var extMb = new WorldMeshBuilder();
            void ExtWall(string id, Vector3 min, Vector3 max)
            {
                extMb.AddWorldBox(min, max, WallUvPerMeter);
                AddStaticBoxCollider(colParent, "Col_T1Ext_" + id, (min + max) * 0.5f, max - min);
            }

            ExtWall("S", new Vector3(71.35f, 16f, 103.35f), new Vector3(176.65f, 26f, 104f));
            ExtWall("N1", new Vector3(71.35f, 16f, 184f), new Vector3(163f, 26f, 184.65f));
            ExtWall("N2", new Vector3(169f, 16f, 184f), new Vector3(176.65f, 26f, 184.65f));
            ExtWall("NLintel", new Vector3(163f, 21f, 184f), new Vector3(169f, 26f, 184.65f));
            ExtWall("W1", new Vector3(71.35f, 16f, 104f), new Vector3(72f, 26f, 163f));
            ExtWall("W2", new Vector3(71.35f, 16f, 169f), new Vector3(72f, 26f, 184f));
            ExtWall("WLintel", new Vector3(71.35f, 21f, 163f), new Vector3(72f, 26f, 169f));
            ExtWall("E1", new Vector3(176f, 16f, 104f), new Vector3(176.65f, 26f, 157f));
            ExtWall("E2", new Vector3(176f, 16f, 163f), new Vector3(176.65f, 26f, 184f));
            ExtWall("ELintel", new Vector3(176f, 21f, 157f), new Vector3(176.65f, 26f, 163f));

            // Cubierta de galería perimetral en Y=25,6..26,2 dejando el patio central [78..170, 110..178] abierto al cielo
            ExtWall("RoofS", new Vector3(72f, 25.6f, 104f), new Vector3(176f, 26.2f, 110f));
            ExtWall("RoofN", new Vector3(72f, 25.6f, 178f), new Vector3(176f, 26.2f, 184f));
            ExtWall("RoofW", new Vector3(72f, 25.6f, 110f), new Vector3(78f, 26.2f, 178f));
            ExtWall("RoofE", new Vector3(170f, 25.6f, 110f), new Vector3(176f, 26.2f, 178f));
            BakeVisualMesh("t1_gallery_shell", "T1_CloisterUpperGallery", wallsParent, new Vector3(124f, 21f, 144f), extMb, "P00_StoneCold");

            // Antepecho interior de T1 mirando a C02 [78..170, 110..178] con bolsillo seguro alrededor del alféizar de salto (120, 17.1, 176)
            var railMb = new WorldMeshBuilder();
            BuildParapetSegment(railMb, colParent, "T1_InS", new Vector3(78f, 16f, 110f), new Vector3(170f, 16f, 110f), 0.38f, 1.25f, 2.4f);
            BuildParapetSegment(railMb, colParent, "T1_InW", new Vector3(78f, 16f, 110f), new Vector3(78f, 16f, 178f), 0.38f, 1.25f, 2.4f);
            BuildParapetSegment(railMb, colParent, "T1_InE", new Vector3(170f, 16f, 110f), new Vector3(170f, 16f, 178f), 0.38f, 1.25f, 2.4f);
            BuildParapetSegment(railMb, colParent, "T1_InN1", new Vector3(78f, 16f, 178f), new Vector3(118.5f, 16f, 178f), 0.38f, 1.25f, 2.4f);
            BuildParapetSegment(railMb, colParent, "T1_InN2", new Vector3(121.5f, 16f, 178f), new Vector3(170f, 16f, 178f), 0.38f, 1.25f, 2.4f);
            // Bolsillo de barandilla rodeando el alféizar de salto [118.5..121.5, 174.5..178] en Y=17.1 para impedir caer 16 m al patio
            BuildParapetSegment(railMb, colParent, "T1_JumpW", new Vector3(118.5f, 16f, 174.5f), new Vector3(118.5f, 16f, 178f), 0.32f, 2.35f, 3.6f);
            BuildParapetSegment(railMb, colParent, "T1_JumpE", new Vector3(121.5f, 16f, 174.5f), new Vector3(121.5f, 16f, 178f), 0.32f, 2.35f, 3.6f);
            BuildParapetSegment(railMb, colParent, "T1_JumpS", new Vector3(118.5f, 17.1f, 174.5f), new Vector3(121.5f, 17.1f, 174.5f), 0.32f, 1.25f, 2.5f);

            // Columnillas del triforio superior cada 8 m
            for (float x = 86f; x <= 162f; x += 15.2f)
            {
                railMb.AddWorldBox(new Vector3(x - 0.35f, 17.25f, 109.65f), new Vector3(x + 0.35f, 25.6f, 110.35f), TrimUvPerMeter);
                railMb.AddWorldBox(new Vector3(x - 0.35f, 17.25f, 177.65f), new Vector3(x + 0.35f, 25.6f, 178.35f), TrimUvPerMeter);
            }
            for (float z = 118f; z <= 170f; z += 13f)
            {
                railMb.AddWorldBox(new Vector3(77.65f, 17.25f, z - 0.35f), new Vector3(78.35f, 25.6f, z + 0.35f), TrimUvPerMeter);
                railMb.AddWorldBox(new Vector3(169.65f, 17.25f, z - 0.35f), new Vector3(170.35f, 25.6f, z + 0.35f), TrimUvPerMeter);
            }
            BakeVisualMesh("t1_inner_arcade", "T1_InnerBalustradeAndColumns", trimParent, new Vector3(124f, 18f, 144f), railMb, "P00_StoneTrim");
        }

        static void BuildT3ContinuousIronLattice(Transform trimParent, Transform colParent)
        {
            // Regla crítica buildRules[6]: celosía continua de hierro forjado desde el borde interior de T3 (Y=16) hasta la bóveda (Y=28)
            // que permite ver a B01 abajo pero bloquea al 100 % caídas, proyectiles, entrada y línea de visión física,
            // retranqueándose alrededor del salto secreto del trasdós en (172, 17.8, 274) [170.5..174, 272.5..275.5].
            var ironMb = new WorldMeshBuilder();
            var stoneBaseMb = new WorldMeshBuilder();

            void LatticeSpan(string id, Vector3 a, Vector3 b)
            {
                bool alongZ = Mathf.Abs(b.z - a.z) >= Mathf.Abs(b.x - a.x);
                float u0 = alongZ ? Mathf.Min(a.z, b.z) : Mathf.Min(a.x, b.x);
                float u1 = alongZ ? Mathf.Max(a.z, b.z) : Mathf.Max(a.x, b.x);
                if (u1 - u0 < 0.08f) return;

                const float yBot = 16f, yStone = 17.15f, yTop = 28.2f;
                Vector3 cMin = alongZ
                    ? new Vector3(a.x - 0.16f, yBot, u0)
                    : new Vector3(u0, yBot, a.z - 0.16f);
                Vector3 cMax = alongZ
                    ? new Vector3(a.x + 0.16f, yTop, u1)
                    : new Vector3(u1, yTop, a.z + 0.16f);

                // Colisionador sólido continuo suelo-bóveda (aísla físicamente T3 de C07 y de B01)
                AddStaticBoxCollider(colParent, "Col_T3Lattice_" + id, (cMin + cMax) * 0.5f, cMax - cMin);

                // Zócalo bajo de piedra + barrotes verticales de hierro cada 0,85 m + travesaños horizontales (vista despejada hacia la nave)
                if (alongZ)
                {
                    stoneBaseMb.AddWorldBox(new Vector3(a.x - 0.18f, yBot, u0), new Vector3(a.x + 0.18f, yStone, u1), TrimUvPerMeter);
                    foreach (float ty in new[] { 17.2f, 20.8f, 24.4f, 28.0f })
                        ironMb.AddWorldBox(new Vector3(a.x - 0.08f, ty - 0.07f, u0), new Vector3(a.x + 0.08f, ty + 0.07f, u1), 1f);
                    for (float z = u0 + 0.25f; z <= u1 - 0.15f; z += 0.85f)
                        ironMb.AddWorldBox(new Vector3(a.x - 0.05f, yStone, z - 0.05f), new Vector3(a.x + 0.05f, yTop, z + 0.05f), 1f);
                }
                else
                {
                    stoneBaseMb.AddWorldBox(new Vector3(u0, yBot, a.z - 0.18f), new Vector3(u1, yStone, a.z + 0.18f), TrimUvPerMeter);
                    foreach (float ty in new[] { 17.2f, 20.8f, 24.4f, 28.0f })
                        ironMb.AddWorldBox(new Vector3(u0, ty - 0.07f, a.z - 0.08f), new Vector3(u1, ty + 0.07f, a.z + 0.08f), 1f);
                    for (float x = u0 + 0.25f; x <= u1 - 0.15f; x += 0.85f)
                        ironMb.AddWorldBox(new Vector3(x - 0.05f, yStone, a.z - 0.05f), new Vector3(x + 0.05f, yTop, a.z + 0.05f), 1f);
                }
            }

            LatticeSpan("West", new Vector3(106f, 16f, 250f), new Vector3(106f, 16f, 310f));
            LatticeSpan("South", new Vector3(106f, 16f, 250f), new Vector3(174f, 16f, 250f));
            LatticeSpan("North", new Vector3(106f, 16f, 310f), new Vector3(174f, 16f, 310f));
            // Lado Este X=174 partido para envolver el balcón secreto del trasdós [170.5..174, 272.5..275.5]
            LatticeSpan("EastS", new Vector3(174f, 16f, 250f), new Vector3(174f, 16f, 272.5f));
            LatticeSpan("EastN", new Vector3(174f, 16f, 275.5f), new Vector3(174f, 16f, 310f));
            LatticeSpan("AlcoveS", new Vector3(170.5f, 16f, 272.5f), new Vector3(174f, 16f, 272.5f));
            LatticeSpan("AlcoveN", new Vector3(170.5f, 16f, 275.5f), new Vector3(174f, 16f, 275.5f));
            LatticeSpan("AlcoveW", new Vector3(170.5f, 16f, 272.5f), new Vector3(170.5f, 16f, 275.5f));

            BakeVisualMesh("t3_lattice_base", "T3_LatticeStonePlinth", trimParent, new Vector3(140f, 16.6f, 280f), stoneBaseMb, "P00_StoneTrim");
            BakeVisualMesh("t3_lattice_iron", "T3_WroughtIronCelosia", trimParent, new Vector3(140f, 22f, 280f), ironMb, "IronDark");
        }

        static void BuildH1OpenBelfryTower(Transform wallsParent, Transform trimParent, Transform colParent)
        {
            var towerMb = new WorldMeshBuilder();
            // 4 machones esquineros monumentales del Campanario Roto [192..248, 216..272]
            foreach (float px in new[] { 193.2f, 246.8f })
            foreach (float pz in new[] { 217.2f, 270.8f })
            {
                Vector3 min = new Vector3(px - 1.6f, 15.5f, pz - 1.6f);
                Vector3 max = new Vector3(px + 1.6f, 51.0f, pz + 1.6f);
                towerMb.AddWorldBox(min, max, WallUvPerMeter);
                AddStaticBoxCollider(colParent, $"Col_H1Pier_{px:0}_{pz:0}", (min + max) * 0.5f, max - min);
            }
            // Arcos abiertos superiores del campanario recortando el cielo nocturno en Y=48..52
            towerMb.AddWorldBox(new Vector3(193.2f, 48.5f, 216.6f), new Vector3(246.8f, 50.8f, 217.8f), TrimUvPerMeter);
            towerMb.AddWorldBox(new Vector3(193.2f, 48.5f, 270.2f), new Vector3(246.8f, 50.8f, 271.4f), TrimUvPerMeter);
            towerMb.AddWorldBox(new Vector3(192.6f, 48.5f, 217.2f), new Vector3(193.8f, 50.8f, 270.8f), TrimUvPerMeter);
            towerMb.AddWorldBox(new Vector3(246.2f, 48.5f, 217.2f), new Vector3(247.4f, 50.8f, 270.8f), TrimUvPerMeter);
            BakeVisualMesh("h1_belfry_frame", "H1_BelfryCornerTowers", wallsParent, new Vector3(220f, 34f, 244f), towerMb, "P00_StoneCold");

            // Barandillas perimetrales seguras en cada rellano de H1 (dejando libres los arranques de ST_D..ST_G, L22, L23 y L24)
            var railMb = new WorldMeshBuilder();
            // Rellano Y=16 [195..201, 251..257] (L22 entra por W, ST_D sale por S)
            BuildParapetSegment(railMb, colParent, "H1_16_N", new Vector3(195f, 16f, 257f), new Vector3(201f, 16f, 257f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_16_E", new Vector3(201f, 16f, 251f), new Vector3(201f, 16f, 257f), 0.30f, 1.25f, 2.5f);
            // Rellano Y=26 [194..202, 218..226] (ST_D llega por N X=195..201, ST_E sale por E Z=219..225)
            BuildParapetSegment(railMb, colParent, "H1_26_W", new Vector3(194f, 26f, 218f), new Vector3(194f, 26f, 226f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_26_S", new Vector3(194f, 26f, 218f), new Vector3(202f, 26f, 218f), 0.30f, 1.25f, 2.5f);
            // Rellano Y=34 [236..246, 218..226] (ST_E llega por W Z=219..225, L24 sale por E Z=219..225, ST_F sale por N X=238..244)
            BuildParapetSegment(railMb, colParent, "H1_34_S", new Vector3(236f, 34f, 218f), new Vector3(246f, 34f, 218f), 0.30f, 1.25f, 2.5f);
            // Rellano Y=37 [236..246, 242..250] (ST_F por S, ST_G por N, salto opcional hacia W en Z=244.5..247.5 -> [234,37.7,246])
            BuildParapetSegment(railMb, colParent, "H1_37_E", new Vector3(246f, 37f, 242f), new Vector3(246f, 37f, 250f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_37_W1", new Vector3(236f, 37f, 242f), new Vector3(236f, 37f, 244.5f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_37_W2", new Vector3(236f, 37f, 247.5f), new Vector3(236f, 37f, 250f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_JumpW", new Vector3(232.5f, 37.7f, 244.5f), new Vector3(232.5f, 37.7f, 247.5f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_JumpS", new Vector3(232.5f, 37f, 244.5f), new Vector3(236f, 37f, 244.5f), 0.30f, 1.95f, 3.0f);
            BuildParapetSegment(railMb, colParent, "H1_JumpN", new Vector3(232.5f, 37f, 247.5f), new Vector3(236f, 37f, 247.5f), 0.30f, 1.95f, 3.0f);
            // Rellano Y=40 [202..246, 262..270] + salida L23 [203..209, 272]
            BuildParapetSegment(railMb, colParent, "H1_40_E", new Vector3(246f, 40f, 262f), new Vector3(246f, 40f, 270f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_40_W", new Vector3(202f, 40f, 262f), new Vector3(202f, 40f, 272f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_40_S1", new Vector3(202f, 40f, 262f), new Vector3(238f, 40f, 262f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_40_N1", new Vector3(210f, 40f, 270f), new Vector3(246f, 40f, 270f), 0.30f, 1.25f, 2.5f);
            BuildParapetSegment(railMb, colParent, "H1_40_NE", new Vector3(210f, 40f, 270f), new Vector3(210f, 40f, 272f), 0.30f, 1.25f, 2.5f);
            BakeVisualMesh("h1_belfry_rails", "H1_BelfryLandingRails", trimParent, new Vector3(220f, 34f, 244f), railMb, "P00_StoneTrim");
        }

        static void BuildH2FlyingButtressWalk(Transform wallsParent, Transform trimParent, Transform colParent)
        {
            // H2 Mirador de los Arbotantes: cubierta transitable X=84..210, Z=288..296 a Y=44 m.
            // Regla innegociable: antepechos continuos + colisionadores de 3,0 m que impiden caer sobre la cubierta de C07.
            var butMb = new WorldMeshBuilder();
            for (float bx = 96f; bx <= 204f; bx += 18f)
            {
                butMb.AddWorldBox(new Vector3(bx - 0.9f, 32f, 287.6f), new Vector3(bx + 0.9f, 43.65f, 296.4f), WallUvPerMeter);
                butMb.AddWorldBox(new Vector3(bx - 1.1f, 43.65f, 287.2f), new Vector3(bx + 1.1f, 45.8f, 288.1f), TrimUvPerMeter);
                butMb.AddWorldBox(new Vector3(bx - 1.1f, 43.65f, 295.9f), new Vector3(bx + 1.1f, 45.8f, 296.8f), TrimUvPerMeter);
            }
            BakeVisualMesh("h2_buttresses", "H2_FlyingButtresses", wallsParent, new Vector3(147f, 38f, 292f), butMb, "P00_StoneCold");

            var railMb = new WorldMeshBuilder();
            // Norte Z=296 continuo X=84..210; Oeste X=84; Este X=210
            BuildParapetSegment(railMb, colParent, "H2_N", new Vector3(84f, 44f, 296f), new Vector3(210f, 44f, 296f), 0.42f, 1.35f, 3.2f);
            BuildParapetSegment(railMb, colParent, "H2_W", new Vector3(84f, 44f, 288f), new Vector3(84f, 44f, 296f), 0.42f, 1.35f, 3.2f);
            BuildParapetSegment(railMb, colParent, "H2_E", new Vector3(210f, 44f, 288f), new Vector3(210f, 44f, 296f), 0.42f, 1.35f, 3.2f);
            // Sur Z=288: abierto solo en el bolsillo cerrado de salto [110.5..113.5] y en la escalera L23 [203..209]
            BuildParapetSegment(railMb, colParent, "H2_S1", new Vector3(84f, 44f, 288f), new Vector3(110.5f, 44f, 288f), 0.42f, 1.35f, 3.2f);
            BuildParapetSegment(railMb, colParent, "H2_S2", new Vector3(113.5f, 44f, 288f), new Vector3(203f, 44f, 288f), 0.42f, 1.35f, 3.2f);
            BuildParapetSegment(railMb, colParent, "H2_S3", new Vector3(209f, 44f, 288f), new Vector3(210f, 44f, 288f), 0.42f, 1.35f, 3.2f);
            // Cerramiento completo del bolsillo del salto secreto de H2 [109.7..114.3, 283.3..288] (imposible caer a C07)
            BuildParapetSegment(railMb, colParent, "H2_JumpPocketW", new Vector3(109.9f, 43f, 283.3f), new Vector3(109.9f, 43f, 288f), 0.36f, 2.4f, 4.2f);
            BuildParapetSegment(railMb, colParent, "H2_JumpPocketE", new Vector3(114.1f, 43f, 283.3f), new Vector3(114.1f, 43f, 288f), 0.36f, 2.4f, 4.2f);
            BuildParapetSegment(railMb, colParent, "H2_JumpPocketS", new Vector3(109.9f, 43f, 283.3f), new Vector3(114.1f, 43f, 283.3f), 0.36f, 2.4f, 4.2f);
            BakeVisualMesh("h2_parapets", "H2_RoofWalkParapets", trimParent, new Vector3(147f, 44.7f, 292f), railMb, "P00_StoneTrim");
        }

        // =====================================================================
        // M03, M05, M08 — BÓVEDAS FACETADAS, DOBLE ARCADA DE C02 Y VITRALES C06 / C07
        // =====================================================================

        static void BuildChapelV2VaultsArcadesAndWindows(P00ArchFile data, ChapelRoots roots)
        {
            var roofsParent = Node("Rooms_Vaults", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("VaultRibs_Arcades_And_Vitrales", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Roofs", roots.Colliders, Vector3.zero).transform;

            foreach (var r in data.rooms)
            {
                if (r.roofType == "open_sky" || r.roofType == "open_gallery" || r.roofType == "shared_nave" || r.roofType == "open_tower")
                    continue;

                Rect rb = BoundsToRect(r.bounds);
                bool alongX = r.roofType == "faceted_barrel_vault_along_X";
                int segs = Mathf.Max(8, r.vaultSegments);
                float springY = r.floorY + r.springHeight;
                float crownY = r.floorY + r.clearHeight;
                float roofT = Mathf.Max(0.45f, r.roofThickness);

                var roomVault = Node("Vault_" + r.id, roofsParent, Vector3.zero).transform;
                float spanAlong = alongX ? rb.width : rb.height;
                int rings = Mathf.Max(1, Mathf.CeilToInt(spanAlong / 10f));

                for (int ri = 0; ri < rings; ri++)
                {
                    float u0 = alongX
                        ? Mathf.Lerp(rb.xMin, rb.xMax, (float)ri / rings)
                        : Mathf.Lerp(rb.yMin, rb.yMax, (float)ri / rings);
                    float u1 = alongX
                        ? Mathf.Lerp(rb.xMin, rb.xMax, (float)(ri + 1) / rings)
                        : Mathf.Lerp(rb.yMin, rb.yMax, (float)(ri + 1) / rings);

                    var vMb = new WorldMeshBuilder();
                    for (int i = 0; i < segs; i++)
                    {
                        float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                        float y0 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t0);
                        float y1 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t1);

                        if (alongX)
                        {
                            float z0 = Mathf.Lerp(rb.yMin, rb.yMax, t0), z1 = Mathf.Lerp(rb.yMin, rb.yMax, t1);
                            Vector3 p00 = new Vector3(u0, y0, z0), p10 = new Vector3(u1, y0, z0);
                            Vector3 p11 = new Vector3(u1, y1, z1), p01 = new Vector3(u0, y1, z1);
                            vMb.AddQuad(p00, p10, p11, p01, Vector3.down, WallUvPerMeter);
                            vMb.AddQuad(p00 + Vector3.up * roofT, p01 + Vector3.up * roofT, p11 + Vector3.up * roofT, p10 + Vector3.up * roofT, Vector3.up, WallUvPerMeter);
                        }
                        else
                        {
                            float x0 = Mathf.Lerp(rb.xMin, rb.xMax, t0), x1 = Mathf.Lerp(rb.xMin, rb.xMax, t1);
                            Vector3 p00 = new Vector3(x0, y0, u0), p01 = new Vector3(x0, y0, u1);
                            Vector3 p11 = new Vector3(x1, y1, u1), p10 = new Vector3(x1, y1, u0);
                            vMb.AddQuad(p00, p01, p11, p10, Vector3.down, WallUvPerMeter);
                            vMb.AddQuad(p00 + Vector3.up * roofT, p10 + Vector3.up * roofT, p11 + Vector3.up * roofT, p01 + Vector3.up * roofT, Vector3.up, WallUvPerMeter);
                        }
                    }
                    Vector3 vOrigin = alongX
                        ? new Vector3((u0 + u1) * 0.5f, crownY, rb.center.y)
                        : new Vector3(rb.center.x, crownY, (u0 + u1) * 0.5f);
                    BakeVisualMesh($"vault2_{r.id}_{ri}", $"VaultRing_{ri}", roomVault, vOrigin, vMb, "P00_StoneVault");
                }

                // Arcos fajones de refuerzo (dorados en C07 ribbed_nave; cruzados en D2 ribbed_cross)
                var ribMb = new WorldMeshBuilder();
                int ribCount = Mathf.Max(2, Mathf.RoundToInt(spanAlong / 12f) + 1);
                for (int k = 0; k < ribCount; k++)
                {
                    float uc = Mathf.Lerp((alongX ? rb.xMin : rb.yMin) + 0.5f, (alongX ? rb.xMax : rb.yMax) - 0.5f, (float)k / (ribCount - 1));
                    for (int i = 0; i < segs; i++)
                    {
                        float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                        float y0 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t0);
                        float y1 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t1);
                        if (alongX)
                            AddArchivoltSegmentZ(ribMb, Mathf.Lerp(rb.yMin, rb.yMax, t0), Mathf.Lerp(rb.yMin, rb.yMax, t1), y0 - 0.22f, y1 - 0.22f, y0 + 0.05f, y1 + 0.05f, uc - 0.22f, uc + 0.22f);
                        else
                            AddArchivoltSegmentX(ribMb, Mathf.Lerp(rb.xMin, rb.xMax, t0), Mathf.Lerp(rb.xMin, rb.xMax, t1), y0 - 0.22f, y1 - 0.22f, y0 + 0.05f, y1 + 0.05f, uc - 0.22f, uc + 0.22f);
                    }
                }
                string ribMat = r.id == "C07" ? "P00_StoneTrimGold" : "P00_StoneTrim";
                BakeVisualMesh("ribs2_" + r.id, "VaultRibs_" + r.id, trimParent, new Vector3(rb.center.x, crownY, rb.center.y), ribMb, ribMat);

                // En C04 el hueco del ascensor L05 [43..49, 147..153] no lleva techo bajo; en el resto cerramos techo físico a crownY
                if (r.id != "C04")
                {
                    AddStaticBoxCollider(colParent, "Col_Ceiling_" + r.id,
                        new Vector3(rb.center.x, crownY + roofT * 0.5f, rb.center.y),
                        new Vector3(rb.width + 1.2f, roofT, rb.height + 1.2f));
                }
            }

            // C02: Doble arcada monumental (M03) sosteniendo T1 (+16 m) alrededor del patio [78..170, 110..178] + cubierta de galería baja a Y=15.65
            BuildC02DoubleArcades(trimParent);

            // C07: 6 grandes vitrales góticos 6 × 22 m (3 por flanco en Z=258, 280, 302) + tríptico norte
            BuildC07CathedralStainedGlass(trimParent);

            // C06: 3 ventanales a lo largo del Gran Corredor Violeta (X=154 y X=184 encendidos en amatista; 3.º en X=214 roto y oscuro)
            BuildC06CorridorWindows(trimParent);
        }

        static void BuildC02DoubleArcades(Transform trimParent)
        {
            var arcMb = new WorldMeshBuilder();
            // Orden inferior (imposta Y=4,8 -> clave Y=7,8) y orden superior (imposta Y=12,5 -> clave Y=15,6)
            float[] tiers = { 4.8f, 7.8f, 12.5f, 15.6f };
            for (int tier = 0; tier < 2; tier++)
            {
                float impY = tiers[tier * 2], crY = tiers[tier * 2 + 1], topBandY = tier == 0 ? 8.3f : 16.0f;
                foreach (float px in new[] { 78f, 170f })
                {
                    for (float z = 110f; z < 177.5f; z += 17f)
                    {
                        for (int f = 0; f < 6; f++)
                        {
                            float t0 = f / 6f, t1 = (f + 1) / 6f;
                            AddArchivoltSegmentZ(arcMb, Mathf.Lerp(z + 0.6f, z + 16.4f, t0), Mathf.Lerp(z + 0.6f, z + 16.4f, t1),
                                impY + (crY - impY) * Mathf.Sin(Mathf.PI * t0),
                                impY + (crY - impY) * Mathf.Sin(Mathf.PI * t1),
                                topBandY, topBandY, px - 0.42f, px + 0.42f);
                        }
                    }
                }
                foreach (float pz in new[] { 110f, 178f })
                {
                    for (float x = 78f; x < 169.5f; x += 18.4f)
                    {
                        for (int f = 0; f < 6; f++)
                        {
                            float t0 = f / 6f, t1 = (f + 1) / 6f;
                            AddArchivoltSegmentX(arcMb, Mathf.Lerp(x + 0.6f, x + 17.8f, t0), Mathf.Lerp(x + 0.6f, x + 17.8f, t1),
                                impY + (crY - impY) * Mathf.Sin(Mathf.PI * t0),
                                impY + (crY - impY) * Mathf.Sin(Mathf.PI * t1),
                                topBandY, topBandY, pz - 0.42f, pz + 0.42f);
                        }
                    }
                }
            }
            BakeVisualMesh("c02_double_arcades", "C02_DoubleCloisterArcades", trimParent, new Vector3(124f, 8f, 144f), arcMb, "P00_StoneCold");
        }

        static void BuildC07CathedralStainedGlass(Transform trimParent)
        {
            var frameMb = new WorldMeshBuilder();
            var glassMb = new WorldMeshBuilder();
            // 3 vitrales de 6 x 22 m por flanco (Y=3..25 m en X=100,2 y X=179,8, Z=258, 280, 302)
            foreach (float zc in new[] { 258f, 280f, 302f })
            {
                const float w = 6f, y0 = 3f, y1 = 25f;
                // Oeste (mirando a +X)
                frameMb.AddWorldBox(new Vector3(100.0f, y0 - 0.35f, zc - w * 0.5f - 0.35f), new Vector3(100.45f, y0, zc + w * 0.5f + 0.35f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(100.0f, y0, zc - w * 0.5f - 0.35f), new Vector3(100.40f, y1, zc - w * 0.5f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(100.0f, y0, zc + w * 0.5f), new Vector3(100.40f, y1, zc + w * 0.5f + 0.35f), TrimUvPerMeter);
                glassMb.AddQuad(new Vector3(100.18f, y0, zc - w * 0.5f), new Vector3(100.18f, y0, zc + w * 0.5f),
                                new Vector3(100.18f, y1, zc + w * 0.5f), new Vector3(100.18f, y1, zc - w * 0.5f),
                                Vector3.right, 1f, Vector2.zero, Vector2.one);

                // Este (mirando a -X)
                frameMb.AddWorldBox(new Vector3(179.55f, y0 - 0.35f, zc - w * 0.5f - 0.35f), new Vector3(180.0f, y0, zc + w * 0.5f + 0.35f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(179.60f, y0, zc - w * 0.5f - 0.35f), new Vector3(180.0f, y1, zc - w * 0.5f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(179.60f, y0, zc + w * 0.5f), new Vector3(180.0f, y1, zc + w * 0.5f + 0.35f), TrimUvPerMeter);
                glassMb.AddQuad(new Vector3(179.82f, y0, zc + w * 0.5f), new Vector3(179.82f, y0, zc - w * 0.5f),
                                new Vector3(179.82f, y1, zc - w * 0.5f), new Vector3(179.82f, y1, zc + w * 0.5f),
                                Vector3.left, 1f, Vector2.zero, Vector2.one);
            }

            // Rosetón/tríptico alto en el testero norte Z=315,8 sobre la puerta del altar
            foreach (float xc in new[] { 126f, 140f, 154f })
            {
                float y0 = xc == 140f ? 9f : 8f, y1 = xc == 140f ? 26f : 23f, hw = 2.6f;
                frameMb.AddWorldBox(new Vector3(xc - hw - 0.3f, y0 - 0.3f, 315.55f), new Vector3(xc + hw + 0.3f, y0, 316.0f), TrimUvPerMeter);
                glassMb.AddQuad(new Vector3(xc - hw, y0, 315.80f), new Vector3(xc + hw, y0, 315.80f),
                                new Vector3(xc + hw, y1, 315.80f), new Vector3(xc - hw, y1, 315.80f),
                                Vector3.back, 1f, Vector2.zero, Vector2.one);
            }

            BakeVisualMesh("c07_vitral_frames", "C07_VitralStoneFrames", trimParent, new Vector3(140f, 14f, 280f), frameMb, "P00_StoneTrimGold");
            BakeVisualMesh("c07_vitral_glass", "C07_VitralGlass", trimParent, new Vector3(140f, 14f, 280f), glassMb, "P00_StainedViolet");
        }

        static void BuildC06CorridorWindows(Transform trimParent)
        {
            var frameMb = new WorldMeshBuilder();
            var litGlassMb = new WorldMeshBuilder();
            var darkGlassMb = new WorldMeshBuilder();

            // 3 ventanales en el muro norte de C06 (Z=207,82): X=154 y X=184 encendidos; X=214 roto y apagado (Atlas p. 5)
            float[] xs = { 154f, 184f, 214f };
            for (int i = 0; i < xs.Length; i++)
            {
                float xc = xs[i];
                const float hw = 2.2f, y0 = 2.2f, y1 = 8.4f;
                frameMb.AddWorldBox(new Vector3(xc - hw - 0.25f, y0 - 0.25f, 207.65f), new Vector3(xc + hw + 0.25f, y0, 208.0f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(xc - hw - 0.25f, y0, 207.68f), new Vector3(xc - hw, y1, 208.0f), TrimUvPerMeter);
                frameMb.AddWorldBox(new Vector3(xc + hw, y0, 207.68f), new Vector3(xc + hw + 0.25f, y1, 208.0f), TrimUvPerMeter);
                if (i < 2)
                {
                    litGlassMb.AddQuad(new Vector3(xc - hw, y0, 207.82f), new Vector3(xc + hw, y0, 207.82f),
                                       new Vector3(xc + hw, y1, 207.82f), new Vector3(xc - hw, y1, 207.82f),
                                       Vector3.back, 1f, Vector2.zero, Vector2.one);
                }
                else
                {
                    // Tercer vitral roto y oscuro: emplomado quebrado sin emisión amatista
                    darkGlassMb.AddQuad(new Vector3(xc - hw, y0, 207.84f), new Vector3(xc + hw, y0, 207.84f),
                                        new Vector3(xc + hw, y1, 207.84f), new Vector3(xc - hw, y1, 207.84f),
                                        Vector3.back, 0.5f);
                    frameMb.AddWorldBox(new Vector3(xc - 0.4f, y0 + 1.4f, 207.72f), new Vector3(xc + 1.1f, y0 + 1.6f, 207.92f), TrimUvPerMeter);
                }
            }

            BakeVisualMesh("c06_win_frames", "C06_VitralFrames", trimParent, new Vector3(184f, 5f, 207.8f), frameMb, "P00_StoneTrim");
            BakeVisualMesh("c06_win_lit", "C06_VitralesVioleta", trimParent, new Vector3(169f, 5f, 207.8f), litGlassMb, "P00_StainedViolet");
            BakeVisualMesh("c06_win_broken", "C06_VitralRotoOscuro", trimParent, new Vector3(214f, 5f, 207.8f), darkGlassMb, "Abyss");
        }

        // =====================================================================
        // M09, M10, M12 — 7 CAMPANAS CON MUESCAS, 7 RAÍCES, 4 ESTANQUES Y 4 DECORADOS MASIVOS
        // =====================================================================

        static void BuildChapelV2BellsRootsWaterAndDecor(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var bellsParent = Node("Monumental_Bells", roots.Props, Vector3.zero).transform;
            var rootsParent = Node("Ancient_Roots", roots.Props, Vector3.zero).transform;
            var waterParent = Node("Water_Basins", roots.Props, Vector3.zero).transform;
            var decorParent = Node("Batched_Decor", roots.Props, Vector3.zero).transform;

            // 1. Las 7 campanas de bronce (12 lados + muescas 1..4 en Q1_A..Q1_D + yugo + cuerda colgante sin estorbar el paso)
            foreach (var b in data.bells)
            {
                Vector3 basePos = V(b.position);
                float d = b.diameter;
                var bellRoot = Node("BellFrame_" + b.id, bellsParent, basePos);

                // Pórtico de vigas separado hacia los bordes para dejar el centro libre bajo la cuerda
                float span = Mathf.Max(3.4f, d * 1.15f);
                float beamY = b.centerY - basePos.y + d * 0.62f;
                Part("PosteO", bellRoot.transform, B(0.32f, beamY, 0.32f, 0.5f), "WoodDark", new Vector3(-span * 0.5f, beamY * 0.5f, 0f));
                Part("PosteE", bellRoot.transform, B(0.32f, beamY, 0.32f, 0.5f), "WoodDark", new Vector3(span * 0.5f, beamY * 0.5f, 0f));
                Part("Yugo", bellRoot.transform, B(span + 0.5f, 0.36f, 0.38f, 0.5f), "WoodDark", new Vector3(0f, beamY, 0f));

                var pivot = Node("BellMesh_" + b.id, bellRoot.transform, new Vector3(0f, b.centerY - basePos.y, 0f));
                Part("Corona", pivot.transform, K.Prism(12, d * 0.30f, d * 0.24f, d * 0.44f, 1f), "Bronze", new Vector3(0f, d * 0.06f, 0f));
                Part("Cuerpo", pivot.transform, K.Prism(12, d * 0.46f, d * 0.30f, d * 0.50f, 1f), "Bronze", new Vector3(0f, -d * 0.44f, 0f));
                Part("Falda", pivot.transform, K.Prism(12, d * 0.55f, d * 0.46f, d * 0.16f, 1f), "Gold", new Vector3(0f, -d * 0.58f, 0f));

                // Badajo salvo en Q4_BELL (campana sin voz hasta Q4_REST)
                if (b.id != "Q4_BELL")
                    Part("Badajo", pivot.transform, K.Prism(8, d * 0.09f, d * 0.06f, d * 0.32f, 1f), "IronDark", new Vector3(0f, -d * 0.64f, 0f));

                // Muescas legibles en el labio de Q1_A (1), Q1_B (2), Q1_C (3), Q1_D (4)
                int notches = b.id == "Q1_A" ? 1 : b.id == "Q1_B" ? 2 : b.id == "Q1_C" ? 3 : b.id == "Q1_D" ? 4 : 0;
                for (int ni = 0; ni < notches; ni++)
                {
                    float ang = (ni - (notches - 1) * 0.5f) * 0.32f;
                    Part("Muesca_" + (ni + 1), pivot.transform, B(0.14f, d * 0.18f, 0.20f, 1f), "Abyss",
                        new Vector3(Mathf.Sin(ang) * d * 0.52f, -d * 0.50f, -Mathf.Cos(ang) * d * 0.52f));
                }

                // Cuerda de cáñamo bajando hasta +1,15 m sobre el rellano
                float ropeTop = b.centerY - basePos.y - d * 0.45f;
                float ropeLen = Mathf.Max(1.0f, ropeTop - 1.10f);
                Part("Cuerda", bellRoot.transform, B(0.07f, ropeLen, 0.07f, 1f), "ClothRag", new Vector3(0f, 1.10f + ropeLen * 0.5f, 0f));
            }

            // 2. Las 7 raíces gigantes orgánicas (M10)
            for (int ri = 0; ri < data.roots.Length; ri++)
            {
                var r = data.roots[ri];
                var rGo = Node($"Root_{r.zone}_{ri}", rootsParent, Vector3.zero);
                for (int s = 0; s + 1 < r.points.Length; s++)
                {
                    Vector3 p0 = r.points[s], p1 = r.points[s + 1];
                    Vector3 d = p1 - p0;
                    float len = d.magnitude;
                    if (len < 0.05f) continue;
                    float rad0 = s < r.radii.Length ? r.radii[s] : 1.0f;
                    float rad1 = (s + 1) < r.radii.Length ? r.radii[s + 1] : rad0 * 0.65f;
                    var seg = Part("Seg" + s, rGo.transform, K.Prism(7, rad0, rad1, len * 1.05f, 0.35f), "P00_RootBark", p0);
                    seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
                }
            }

            // 3. Las 4 láminas de agua espejo oscuro (M12: D1, C02, D0, C01)
            for (int wi = 0; wi < data.water.Length; wi++)
            {
                var w = data.water[wi];
                Rect wr = BoundsToRect(w.bounds);
                var wMb = new WorldMeshBuilder();
                wMb.AddQuad(new Vector3(wr.xMin, w.surfaceY, wr.yMin), new Vector3(wr.xMin, w.surfaceY, wr.yMax),
                            new Vector3(wr.xMax, w.surfaceY, wr.yMax), new Vector3(wr.xMax, w.surfaceY, wr.yMin),
                            Vector3.up, 0.12f, Vector2.zero, new Vector2(wr.width * 0.08f, wr.height * 0.08f));
                var wGo = BakeVisualMesh($"water2_{w.zone}_{wi}", $"Water_{w.zone}", waterParent,
                    new Vector3(wr.center.x, w.surfaceY, wr.center.y), wMb, "P00_CloisterWater");
                if (wGo != null)
                    wGo.AddComponent<CloisterWater>().waterRenderer = wGo.GetComponent<Renderer>();
            }

            // 4. Los 4 conjuntos de decoración masiva en mallas combinadas (máximo rendimiento >120 FPS, 0 luces por vela)
            foreach (var dec in data.decor)
            {
                Rect dr = BoundsToRect(dec.bounds);
                var rng = new System.Random(dec.seed != 0 ? dec.seed : 1700);

                if (dec.kind == "submerged_flames")
                {
                    // D1: 240 velas sumergidas combinadas en 2 únicas mallas estáticas (cera + llama emisiva; 0 Point Lights)
                    var waxMb = new WorldMeshBuilder();
                    var flameMb = new WorldMeshBuilder();
                    for (int i = 0; i < dec.count; i++)
                    {
                        float x = Mathf.Lerp(dr.xMin, dr.xMax, (float)rng.NextDouble());
                        float z = Mathf.Lerp(dr.yMin, dr.yMax, (float)rng.NextDouble());
                        float h = 0.22f + (float)rng.NextDouble() * 0.22f;
                        waxMb.AddWorldBox(new Vector3(x - 0.07f, dec.y, z - 0.07f), new Vector3(x + 0.07f, dec.y + h, z + 0.07f), 1f, bottom: false);
                        flameMb.AddWorldBox(new Vector3(x - 0.035f, dec.y + h, z - 0.035f), new Vector3(x + 0.035f, dec.y + h + 0.11f, z + 0.035f), 1f, bottom: false);
                    }
                    Vector3 orig = new Vector3(dr.center.x, dec.y, dr.center.y);
                    BakeVisualMesh("d1_240_wax", "D1_240_SubmergedCandles_Wax", decorParent, orig, waxMb, "P00_WaxIvory");
                    BakeVisualMesh("d1_240_flames", "D1_240_SubmergedCandles_Flames", decorParent, orig, flameMb, "Flame");
                }
                else if (dec.kind == "lunar_mushrooms")
                {
                    // C02: 42 hongos lunares azul-pálidos combinados en 2 mallas
                    var stemMb = new WorldMeshBuilder();
                    var capMb = new WorldMeshBuilder();
                    for (int i = 0; i < dec.count; i++)
                    {
                        float x = Mathf.Lerp(dr.xMin, dr.xMax, (float)rng.NextDouble());
                        float z = Mathf.Lerp(dr.yMin, dr.yMax, (float)rng.NextDouble());
                        float h = 0.14f + (float)rng.NextDouble() * 0.18f;
                        float r = 0.08f + (float)rng.NextDouble() * 0.10f;
                        stemMb.AddWorldBox(new Vector3(x - 0.025f, dec.y, z - 0.025f), new Vector3(x + 0.025f, dec.y + h, z + 0.025f), 1f, bottom: false);
                        capMb.AddWorldBox(new Vector3(x - r, dec.y + h, z - r), new Vector3(x + r, dec.y + h + 0.055f, z + r), 1f);
                    }
                    Vector3 orig = new Vector3(dr.center.x, dec.y, dr.center.y);
                    BakeVisualMesh("c02_42_stems", "C02_42_LunarMushrooms_Stems", decorParent, orig, stemMb, "Bone");
                    BakeVisualMesh("c02_42_caps", "C02_42_LunarMushrooms_Caps", decorParent, orig, capMb, "P00_BlueFlame");
                }
                else if (dec.kind == "wall_niches")
                {
                    // C03: 96 nichos de osario en 4 filas sobre muros W (X=192) y E (X=264) respetando aberturas L03 y L04
                    var nicheMb = new WorldMeshBuilder();
                    var skullMb = new WorldMeshBuilder();
                    int placed = 0;
                    int rows = Mathf.Max(4, dec.rows);
                    for (int side = 0; side < 2 && placed < dec.count; side++)
                    {
                        bool west = side == 0;
                        float wx = west ? 192.04f : 263.96f;
                        Vector3 normal = west ? Vector3.right : Vector3.left;
                        for (int r = 0; r < rows && placed < dec.count; r++)
                        {
                            float ny = 1.8f + r * 2.8f;
                            for (int col = 0; col < 14 && placed < dec.count; col++)
                            {
                                float nz = Mathf.Lerp(dr.yMin + 1f, dr.yMax - 1f, col / 13f);
                                // Respetar vanos L03 (Z=116..124) y L04 (Z=157..163) en muro oeste
                                if (west && ((nz > 115f && nz < 125f) || (nz > 156f && nz < 164f))) continue;
                                if (west)
                                    nicheMb.AddQuad(new Vector3(wx, ny, nz - 0.8f), new Vector3(wx, ny, nz + 0.8f),
                                                    new Vector3(wx, ny + 1.6f, nz + 0.8f), new Vector3(wx, ny + 1.6f, nz - 0.8f),
                                                    normal, 1f, Vector2.zero, Vector2.one);
                                else
                                    nicheMb.AddQuad(new Vector3(wx, ny, nz + 0.8f), new Vector3(wx, ny, nz - 0.8f),
                                                    new Vector3(wx, ny + 1.6f, nz - 0.8f), new Vector3(wx, ny + 1.6f, nz + 0.8f),
                                                    normal, 1f, Vector2.zero, Vector2.one);

                                float sx = west ? wx + 0.10f : wx - 0.10f;
                                skullMb.AddWorldBox(new Vector3(sx - 0.09f, ny + 0.12f, nz - 0.32f), new Vector3(sx + 0.09f, ny + 0.30f, nz - 0.14f), 1f);
                                skullMb.AddWorldBox(new Vector3(sx - 0.09f, ny + 0.12f, nz + 0.12f), new Vector3(sx + 0.09f, ny + 0.30f, nz + 0.30f), 1f);
                                placed++;
                            }
                        }
                    }
                    Vector3 orig = new Vector3(228f, 6f, 148f);
                    BakeVisualMesh("c03_96_niches", "C03_96_OssuaryNiches", decorParent, orig, nicheMb, "P00_OssuaryNiche");
                    BakeVisualMesh("c03_96_skulls", "C03_96_OssuarySkulls", decorParent, orig, skullMb, "Bone");
                }
                else if (dec.kind == "chains")
                {
                    // T2: 28 cadenas mudas colgando de la bóveda (Y=16.8 a Y=25.4)
                    var chMb = new WorldMeshBuilder();
                    int pairs = Mathf.Max(1, dec.count / 2);
                    for (int i = 0; i < pairs; i++)
                    {
                        float cz = Mathf.Lerp(dr.yMin, dr.yMax, pairs == 1 ? 0.5f : (float)i / (pairs - 1));
                        chMb.AddWorldBox(new Vector3(40.9f, 16.9f, cz - 0.05f), new Vector3(41.02f, 25.4f, cz + 0.05f), 1f);
                        chMb.AddWorldBox(new Vector3(46.98f, 16.9f, cz - 0.05f), new Vector3(47.1f, 25.4f, cz + 0.05f), 1f);
                    }
                    BakeVisualMesh("t2_28_chains", "T2_28_MuteChains", decorParent, new Vector3(44f, 21f, 244f), chMb, "IronDark");
                }
            }
        }

        // =====================================================================
        // M11 — LOS 3 ASCENSORES DE JAULA BIDIRECCIONALES (L04, L05, L25)
        // =====================================================================

        static void BuildChapelV2CageLifts(P00ArchFile data, ChapelRoots roots)
        {
            var liftsParent = Node("Cage_Lifts", roots.Gameplay, Vector3.zero).transform;
            var shaftsParent = Node("Lift_Shafts", roots.ArchPrimary, Vector3.zero).transform;
            var colParent = Node("Col_LiftShafts", roots.Colliders, Vector3.zero).transform;

            foreach (var sp in data.lifts)
            {
                Vector3 bot = V(sp.bottom), top = V(sp.top);
                float sx = sp.sizeXZ[0], sz = sp.sizeXZ[1];
                // L04 empieza abajo en C03 (Y=0); L05 empieza arriba en C04 (Y=16) hasta abrir C_GATE_SHORTCUT; L25 arriba en H2 (Y=44) hasta Q_TOP
                float startY = string.IsNullOrEmpty(sp.enableFlag) ? bot.y : top.y;
                Vector3 startPos = new Vector3(bot.x, startY, bot.z);

                var liftRoot = Node("Lift_" + sp.id, liftsParent, bot);
                var plat = Node("CagePlatform_" + sp.id, liftRoot.transform, new Vector3(0f, startY - bot.y, 0f));

                // Tarima de madera ferrada 5x5 m + colisionador móvil propio + barandillas N/S de 1,20 m (acceso E/O libre)
                Solid("Tarima", plat.transform, B(sx, 0.34f, sz, 0.5f), "WoodDark", new Vector3(0f, -0.17f, 0f));
                Part("MarcoHierro", plat.transform, B(sx + 0.08f, 0.14f, sz + 0.08f, 0.5f), "IronDark", new Vector3(0f, -0.07f, 0f));
                Solid("BarandaNorte", plat.transform, B(sx, sp.railHeight, 0.16f, 0.5f), "IronDark", new Vector3(0f, sp.railHeight * 0.5f, sz * 0.5f - 0.08f));
                Solid("BarandaSur", plat.transform, B(sx, sp.railHeight, 0.16f, 0.5f), "IronDark", new Vector3(0f, sp.railHeight * 0.5f, -sz * 0.5f + 0.08f));
                foreach (float cx in new[] { -sx * 0.46f, sx * 0.46f })
                foreach (float cz in new[] { -sz * 0.46f, sz * 0.46f })
                    Part("MontanteJaula", plat.transform, B(0.12f, 2.9f, 0.12f, 1f), "IronDark", new Vector3(cx, 1.45f, cz));
                Part("CrucetaTecho", plat.transform, B(sx * 0.94f, 0.12f, sz * 0.94f, 0.5f), "IronDark", new Vector3(0f, 2.95f, 0f));

                var lift = liftRoot.AddComponent<Lift>();
                lift.requiredFlag = sp.enableFlag ?? "";
                lift.platform = plat.transform;
                lift.bottomY = bot.y;
                lift.topY = top.y;
                lift.speed = sp.speed > 0.1f ? sp.speed : 3f;
                lift.halfSize = new Vector2(sx * 0.49f, sz * 0.49f);
                lift.radius = 2.6f;
                if (sp.id == "L25")
                    lift.lockedMessage = "El contrapeso está sujeto arriba, en el Mirador de los Arbotantes.";

                // Palancas de llamada en ambos extremos (recallBothEnds = true)
                if (sp.recallBothEnds)
                {
                    BuildLiftCallPost(liftRoot.transform, lift, "CallBottom_" + sp.id,
                        sp.id == "L04" ? new Vector3(3.3f, 0f, -2.6f)
                        : sp.id == "L05" ? new Vector3(2.8f, 0f, -2.6f)
                        : new Vector3(3.3f, 0f, -2.6f), bot.y);

                    BuildLiftCallPost(liftRoot.transform, lift, "CallTop_" + sp.id,
                        sp.id == "L04" ? new Vector3(-3.3f, top.y - bot.y, -2.6f)
                        : sp.id == "L05" ? new Vector3(-3.2f, top.y - bot.y, -2.6f)
                        : new Vector3(3.3f, top.y - bot.y, -2.6f), top.y);
                }

                // Cerramiento de mampostería y guías de hierro del pozo 6x6 m para impedir caídas intermedias durante el trayecto
                var shMb = new WorldMeshBuilder();
                float hc = sp.shaftClearance * 0.5f; // 3,0 m
                const float wt = 0.45f;
                float yTopShaft = top.y + 4.5f;
                // Muros Norte y Sur cerrados en toda la altura del pozo
                void ShaftBox(string id, Vector3 min, Vector3 max)
                {
                    shMb.AddWorldBox(min, max, WallUvPerMeter);
                    AddStaticBoxCollider(colParent, $"Col_Shaft_{sp.id}_{id}", (min + max) * 0.5f, max - min);
                }

                ShaftBox("N", new Vector3(bot.x - hc - wt, bot.y - 0.5f, bot.z + hc), new Vector3(bot.x + hc + wt, yTopShaft, bot.z + hc + wt));
                ShaftBox("S", new Vector3(bot.x - hc - wt, bot.y - 0.5f, bot.z - hc - wt), new Vector3(bot.x + hc + wt, yTopShaft, bot.z - hc));

                // Muros Este y Oeste cerrados en el tramo intermedio (dejando vanos de 5 m en los desembarcos reales)
                bool openBottomW = sp.id == "L05"; // L04 entra por E en Y=0 (C03); L05 sale por E en Y=0 (C-S1: X=48); L25 sale por E en Y=16 (T3: X=100)
                bool openBottomE = true;
                bool openTopW = sp.id == "L04" || sp.id == "L05"; // L04 sale a T1 (X=176, W); L05 entra desde C04 (X=44, W)
                bool openTopE = sp.id == "L25" || sp.id == "L05"; // L25 sale a H2 hacia el este X=91..210

                // Oeste (X - hc)
                if (!openBottomW)
                    ShaftBox("W_Low", new Vector3(bot.x - hc - wt, bot.y - 0.5f, bot.z - hc), new Vector3(bot.x - hc, top.y - (openTopW ? 0f : -4.5f), bot.z + hc));
                else
                    ShaftBox("W_Mid", new Vector3(bot.x - hc - wt, bot.y + 5.0f, bot.z - hc), new Vector3(bot.x - hc, openTopW ? top.y : yTopShaft, bot.z + hc));

                // Este (X + hc)
                if (openBottomE)
                    ShaftBox("E_Mid", new Vector3(bot.x + hc, bot.y + 5.0f, bot.z - hc), new Vector3(bot.x + hc + wt, openTopE ? top.y : yTopShaft, bot.z + hc));

                BakeVisualMesh("shaft_" + sp.id, "LiftShaft_" + sp.id, shaftsParent, startPos, shMb, "P00_StoneCold");
            }
        }

        static void BuildLiftCallPost(Transform liftRoot, Lift lift, string name, Vector3 localPos, float stationY)
        {
            var post = Node(name, liftRoot, localPos);
            Part("Pedestal", post.transform, B(0.36f, 1.05f, 0.36f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.525f, 0f));
            var arm = Node("Brazo", post.transform, new Vector3(0f, 1.05f, 0f));
            Part("Hierro", arm.transform, B(0.08f, 0.55f, 0.08f, 1f), "IronDark", new Vector3(0f, 0.26f, 0f));
            Part("Pomo", arm.transform, B(0.18f, 0.12f, 0.12f, 1f), "Bronze", new Vector3(0f, 0.55f, 0f));
            arm.transform.localEulerAngles = new Vector3(0f, 0f, 24f);

            var sw = post.AddComponent<LiftCallSwitch>();
            sw.lift = lift;
            sw.stationY = stationY;
            sw.leverArm = arm.transform;
            sw.radius = 2.2f;
        }

        // =====================================================================
        // NAVMESH MULTI-PLANTA Y AUDITORÍA TÉCNICA DETERMINISTA V2
        // =====================================================================

        static void BakeChapelV2NavMesh(ChapelRoots roots)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            foreach (var bc in roots.Colliders.GetComponentsInChildren<BoxCollider>())
            {
                if (!bc.enabled || bc.isTrigger) continue;
                if (bc.name.StartsWith("Col_Ceiling_") || bc.name.StartsWith("Col_LinkCeil_") ||
                    bc.name.StartsWith("Col_TunnelCeil_") || bc.name.StartsWith("Col_Lintel_"))
                    continue;

                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = bc.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center),
                    size = bc.size,
                    area = 0,
                });
            }

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.38f;
            settings.agentHeight = 2.12f;
            settings.agentSlope = 32f;
            settings.agentClimb = 0.35f;

            var bounds = new Bounds(new Vector3(140f, 12f, 200f), new Vector3(300f, 82f, 420f));
            var navData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (navData != null)
            {
                string navPath = SceneDir + "/SilentChapel_NavMesh.asset";
                var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
                if (existing != null) AssetDatabase.DeleteAsset(navPath);
                AssetDatabase.CreateAsset(navData, navPath);
                var binder = Node("NavMesh_P00", roots.Gameplay, Vector3.zero).AddComponent<NavMeshDataBinder>();
                binder.navMeshData = navData;
            }
        }

        internal static void AuditChapelV2(P00ArchFile data, ChapelRoots roots, StringBuilder report)
        {
            Physics.SyncTransforms();
            var audit = new StringBuilder();
            int issues = 0;
            void Fail(string msg) { issues++; audit.AppendLine("  FALLO: " + msg); Debug.LogError("[P00 V2 Audit] " + msg); }
            void Pass(string msg) { audit.AppendLine("  OK: " + msg); }

            // 1. Los 6 Spawns seguros: suelo firme y radio libre
            foreach (var sp in data.spawns)
            {
                Vector3 p = V(sp.position);
                RaycastHit hit = default;
                bool found = false;
                foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.6f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                    if (!h.collider.transform.IsChildOf(roots.Gameplay)) { hit = h; found = true; break; }

                if (!found || Mathf.Abs(hit.point.y - p.y) > 0.14f)
                    Fail($"Spawn {sp.id} sin suelo exacto en {p} (hit={(hit.collider ? hit.point.ToString("F2") : "none")})");
                else
                {
                    bool clear = true;
                    foreach (var col in Physics.OverlapCapsule(p + Vector3.up * 0.65f, p + Vector3.up * 1.65f, 0.48f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (col.transform.IsChildOf(roots.Gameplay)) continue;
                        clear = false;
                        Fail($"Spawn {sp.id} obstruido por {col.name}");
                        break;
                    }
                    if (clear) Pass($"Spawn {sp.id} suelo={hit.point.y:F2} y radio despejado");
                }
            }

            // 2. Continuidad física y gálibo >= 3,5 m en los 35 walkSegments (enlaces planos, rampas y escaleras ST_A..ST_G)
            foreach (var ws in data.walkSegments)
            {
                Vector3 a = V(ws.start), b = V(ws.end);
                float dist = Vector3.Distance(a, b);
                int steps = Mathf.Max(2, Mathf.CeilToInt(dist / 0.50f));
                int badFloor = 0, lowCeil = 0;
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    Vector3 pt = Vector3.Lerp(a, b, t);
                    bool floorOk = false;
                    foreach (var fh in Physics.RaycastAll(pt + Vector3.up * 1.6f, Vector3.down, 2.6f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (fh.collider.transform.IsChildOf(roots.Gameplay)) continue;
                        if (Mathf.Abs(fh.point.y - pt.y) <= 0.32f) { floorOk = true; break; }
                    }
                    if (!floorOk) badFloor++;

                    foreach (var ch in Physics.RaycastAll(pt + Vector3.up * 0.55f, Vector3.up, 2.95f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (ch.collider.transform.IsChildOf(roots.Gameplay)) continue;
                        lowCeil++;
                        break;
                    }
                }
                if (badFloor > 0 || lowCeil > 0)
                    Fail($"Segmento {ws.id} ({a} -> {b}): sinSuelo={badFloor}, techoBajo={lowCeil}");
                else
                    Pass($"Segmento {ws.id} continuo y con gálibo >= 3,5 m");
            }

            // 3. Presupuesto URP: <= 4 luces puntuales solapadas sobre cualquier malla arquitectónica
            var pointLights = roots.Lighting.GetComponentsInChildren<Light>().Where(l => l.type == LightType.Point).ToArray();
            int maxOverlap = 0;
            string worstMesh = "";
            foreach (var mr in roots.ArchPrimary.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = mr.bounds;
                int count = 0;
                foreach (var pl in pointLights)
                {
                    if (b.SqrDistance(pl.transform.position) < pl.range * pl.range) count++;
                }
                if (count > maxOverlap) { maxOverlap = count; worstMesh = mr.name; }
            }
            if (maxOverlap > 4)
                Fail($"Exceso de luces puntuales URP solapadas ({maxOverlap} > 4) sobre malla {worstMesh}");
            else
                Pass($"Presupuesto URP verificado: máx {maxOverlap} luces puntuales/malla (<= 4, malla={worstMesh})");

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/p00_master_audit.txt", $"errores_auditoria: {issues}\n" + audit);
            report?.AppendLine($"--- Auditoría Maestra P00 V2: {issues} fallos (máx luces/malla = {maxOverlap})");
            if (issues > 0)
                throw new Exception($"Auditoría Maestra P00 V2 detectó {issues} fallos. Ver Logs/p00_master_audit.txt");
        }
    }
}
