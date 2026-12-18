using System.Collections.Generic;
using System.Linq;
using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Vestido ambiental, esquema de iluminación URP (estrictamente &lt;= 4 luces puntuales por malla),
    /// 67 piezas diegéticas, 10 cierres animados + cámara lateral Q2_ROOM, KillPlane (-32 m),
    /// 20 actores canónicos, 18 anclas, las 4 misiones opcionales (Q1..Q4), los 4 saltos secretos,
    /// el despertar y los 9 pickups de PR #17 reubicados a coordenadas V2 (<c>HF_P00_ARCH_2</c>).
    /// </summary>
    public static partial class HollowFableBuilder
    {
        // =====================================================================
        // ILUMINACIÓN URP V2 (47 puntos controlados, <= 4 luces solapadas por malla)
        // =====================================================================

        static void BuildChapelV2Lighting(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var lp = Node("Zone_Lights_V2", roots.Lighting, Vector3.zero).transform;

            Light AddLight(string name, Vector3 pos, Color col, float range, float intensity, float flicker = 0f, string haloMat = null, float haloSize = 0f)
            {
                var go = Node(name, lp, pos);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = range;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;

                Transform haloTr = null;
                if (!string.IsNullOrEmpty(haloMat) && haloSize > 0f)
                {
                    var halo = Node("Halo", go.transform, Vector3.zero);
                    halo.transform.localScale = Vector3.one * haloSize;
                    halo.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
                    var mr = halo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = K.M(haloMat);
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    haloTr = halo.transform;
                }
                if (flicker > 0f)
                {
                    var fl = go.AddComponent<LightFlicker>();
                    fl.target = l;
                    fl.glow = haloTr;
                    fl.amount = flicker;
                }
                return l;
            }

            foreach (var lt in data.lights)
            {
                // En T1 y T3 el relleno general ya procede del cielo abierto de C02 y la nave compartida de C07;
                // evitamos esferas duplicadas gigantes para mantener <= 3 luces/malla en toda la escena.
                if ((lt.zone == "T1" || lt.zone == "T3") && lt.id.EndsWith("_AMBIENT"))
                    continue;

                if (!ColorUtility.TryParseHtmlString(lt.color, out var col))
                    col = H(0x526ED4);

                bool isWarm = lt.id.Contains("WARM") || lt.id.Contains("SANT");
                bool isSanctuary = lt.id.Contains("SANT");
                Vector3 pos = V(lt.position);

                // Acotar el radio real en URP Per-Pixel para que ninguna luz atraviese muros hacia salas vecinas
                float maxRoomRadius = 13.5f;
                if (rooms.TryGetValue(lt.zone, out var rm))
                    maxRoomRadius = Mathf.Clamp(Mathf.Min(rm.sizeXZ[0], rm.sizeXZ[1]) * 0.44f, 6.5f, 15.0f);

                float range = isSanctuary ? 11.0f : isWarm ? Mathf.Min(lt.range, 8.2f) : Mathf.Min(lt.range, maxRoomRadius);
                float intensity = isSanctuary ? 3.05f : isWarm ? 1.95f : 1.85f;
                if (lt.zone == "C06" || lt.zone == "C07")
                {
                    if (!isWarm) col = H(0x9642FF);
                }

                AddLight("L_" + lt.id, pos, col, range, intensity,
                    isWarm ? 0.08f : 0f,
                    isSanctuary ? "GlowAmberSoft" : null,
                    isSanctuary ? 2.3f : 0f);
            }
        }

        // =====================================================================
        // LOS 67 OBJETOS DIEGÉTICOS DE DATA.OBJECTS + FRESCO PARTIDO EN C08
        // =====================================================================

        static void BuildChapelV2Props(P00ArchFile data, ChapelRoots roots)
        {
            var colParent = Node("Col_Props", roots.Colliders, Vector3.zero).transform;
            var zoneGroups = new Dictionary<string, Transform>();
            foreach (var r in data.rooms)
                zoneGroups[r.id] = Node("Props_" + r.id, roots.Props, Vector3.zero).transform;

            foreach (var obj in data.objects)
            {
                Transform parent = zoneGroups.TryGetValue(obj.zone, out var zg) ? zg : roots.Props;
                Vector3 basePos = V(obj.position);
                Vector3 sz = V(obj.size);
                Quaternion rot = Quaternion.Euler(0f, obj.yaw, 0f);

                if (obj.blocking && obj.id != "SARC_C00")
                {
                    AddStaticBoxCollider(colParent, "Col_Obj_" + obj.id,
                        basePos + Vector3.up * (sz.y * 0.5f), sz, rot);
                }
                else if (obj.id == "SARC_C00")
                {
                    BuildHollowSarcophagusColliders(colParent, basePos, sz, rot);
                }

                var go = Node(obj.id, parent, basePos, new Vector3(0f, obj.yaw, 0f));
                BuildChapelV2PropGeometry(obj, go.transform, sz);
            }

            // Frescos bizantinos laterales en el testero norte de C08 (Z=359,90) enmarcando el portal X=136..144 hacia el cuadro de C09
            if (zoneGroups.TryGetValue("C08", out var c08Group))
            {
                var frescoNode = Node("C08_NorthWallFrescoes", c08Group, new Vector3(140f, 4f, 359.88f)).transform;
                var fLMb = new WorldMeshBuilder();
                fLMb.AddQuad(new Vector3(-13.5f, 0.4f, 0f), new Vector3(-4.2f, 0.4f, 0f),
                             new Vector3(-4.2f, 9.2f, 0f), new Vector3(-13.5f, 9.2f, 0f),
                             Vector3.back, 1f, Vector2.zero, Vector2.one);
                BakeVisualMesh("c08_v2_frescoL", "FrescoIzq", frescoNode, Vector3.zero, fLMb, "P00_FrescoLeft");

                var fRMb = new WorldMeshBuilder();
                fRMb.AddQuad(new Vector3(4.2f, 0.4f, 0f), new Vector3(13.5f, 0.4f, 0f),
                             new Vector3(13.5f, 9.2f, 0f), new Vector3(4.2f, 9.2f, 0f),
                             Vector3.back, 1f, Vector2.zero, Vector2.one);
                BakeVisualMesh("c08_v2_frescoR", "FrescoDer", frescoNode, Vector3.zero, fRMb, "P00_FrescoRight");
            }
        }

        static void BuildChapelV2PropGeometry(P00Object obj, Transform t, Vector3 sz)
        {
            switch (obj.kind)
            {
                case "sarcophagus":
                    BuildHollowSarcophagusAndLid(t, sz);
                    break;

                case "shrine":
                {
                    string flameName = obj.id.Replace("_BASE", "_FLAME");
                    Part("Zocalo1", t, K.Prism(6, sz.x * 0.62f, sz.x * 0.54f, 0.28f, 0.6f), "P00_StoneTrim", Vector3.zero);
                    Part("Pedestal", t, K.Prism(6, sz.x * 0.46f, sz.x * 0.40f, 0.68f, 0.6f), "P00_StoneWarm", new Vector3(0f, 0.28f, 0f));
                    var flame = Node(flameName, t, new Vector3(0f, 1.12f, 0f));
                    Part("CristalAmbar", flame.transform, K.Prism(6, 0.34f, 0.04f, 1.45f, 1f), "P00_AmberCrystal", Vector3.zero);
                    Part("BaseCristal", flame.transform, K.Prism(6, 0.05f, 0.34f, 0.42f, 1f), "P00_AmberCrystal", new Vector3(0f, -0.42f, 0f));
                    break;
                }

                case "grave":
                case "stone":
                {
                    Part("Basa", t, B(sz.x * 1.08f, 0.18f, sz.z * 1.16f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.09f, 0f));
                    Part("Estela", t, B(sz.x * 0.90f, Mathf.Max(0.4f, sz.y - 0.26f), sz.z * 0.86f, 0.5f), "P00_StoneCold",
                        new Vector3(0f, 0.18f + Mathf.Max(0.4f, sz.y - 0.26f) * 0.5f, 0f));
                    Part("Remate", t, B(sz.x * 0.74f, 0.12f, sz.z * 0.90f, 0.6f), "P00_StoneTrim", new Vector3(0f, sz.y - 0.04f, 0f));
                    break;
                }

                case "practice":
                {
                    Part("Base", t, B(sz.x * 0.9f, 0.10f, sz.z * 0.9f, 1f), "WoodDark", new Vector3(0f, 0.05f, 0f));
                    Part("PosteIzq", t, B(0.14f, sz.y, 0.14f, 1f), "WoodDark", new Vector3(-sz.x * 0.32f, sz.y * 0.5f, 0f), new Vector3(0f, 0f, 6f));
                    Part("PosteDer", t, B(0.14f, sz.y * 0.78f, 0.14f, 1f), "WoodDark", new Vector3(sz.x * 0.32f, sz.y * 0.39f, 0f), new Vector3(4f, 0f, -9f));
                    Part("Tablon", t, B(sz.x * 0.95f, 0.16f, 0.08f, 1f), "Wood", new Vector3(0f, sz.y * 0.62f, 0.05f), new Vector3(0f, 0f, -5f));
                    break;
                }

                case "corpse":
                {
                    Part("Tunica", t, B(0.56f, 0.22f, 1.15f, 1f), "ClothRag", new Vector3(0f, 0.11f, -0.15f), new Vector3(0f, 14f, 0f));
                    Part("Torso", t, B(0.48f, 0.28f, 0.58f, 1f), "IronDark", new Vector3(-0.04f, 0.16f, 0.42f), new Vector3(-8f, 10f, 12f));
                    Part("Casco", t, K.Prism(6, 0.15f, 0.12f, 0.26f, 1f), "IronDark", new Vector3(-0.08f, 0.04f, 0.82f), new Vector3(76f, 22f, 0f));
                    break;
                }

                case "lectern":
                {
                    Part("Pie", t, B(sz.x * 0.8f, 0.14f, sz.z * 0.8f, 1f), "WoodDark", new Vector3(0f, 0.07f, 0f));
                    Part("Fuste", t, B(0.22f, sz.y - 0.24f, 0.22f, 1f), "WoodDark", new Vector3(0f, 0.14f + (sz.y - 0.24f) * 0.5f, 0f));
                    Part("Atril", t, B(sz.x, 0.08f, sz.z, 1f), "Wood", new Vector3(0f, sz.y - 0.06f, 0f), new Vector3(-22f, 0f, 0f));
                    Part("Codice", t, B(sz.x * 0.78f, 0.06f, sz.z * 0.72f, 1f), "Bone", new Vector3(0f, sz.y, 0.02f), new Vector3(-22f, 0f, 0f));
                    break;
                }

                case "lever":
                {
                    Part("TamborPiedra", t, B(sz.x, sz.y * 0.52f, sz.z, 0.6f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.26f, 0f));
                    Part("RanuraHierro", t, B(0.18f, 0.08f, sz.z * 0.75f, 1f), "IronDark", new Vector3(0f, sz.y * 0.54f, 0f));
                    break;
                }

                case "linen":
                {
                    Part("Ara", t, B(sz.x, sz.y * 0.85f, sz.z, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.425f, 0f));
                    Part("Sudario", t, B(sz.x * 0.92f, 0.04f, sz.z * 0.92f, 1f), "P00_LinenClean", new Vector3(0f, sz.y * 0.87f, 0f));
                    break;
                }

                case "bowl":
                {
                    Part("Pedestal", t, K.Prism(8, sz.x * 0.36f, sz.x * 0.28f, sz.y * 0.68f, 0.6f), "P00_StoneTrim", Vector3.zero);
                    Part("CuencoBronce", t, K.Prism(10, sz.x * 0.30f, sz.x * 0.52f, sz.y * 0.34f, 1f), "Bronze", new Vector3(0f, sz.y * 0.66f, 0f));
                    break;
                }

                case "painting":
                {
                    // FRAME_MESH en C09 (140, 4, 399), tamaño [5.6, 7.6, 0.45], alineado al eje X=140
                    Part("Bastidor", t, B(sz.x, sz.y, sz.z * 0.65f, 0.5f), "WoodDark", new Vector3(0f, sz.y * 0.5f, 0.06f));
                    Part("MolduraIzq", t, B(0.42f, sz.y + 0.3f, sz.z, 0.6f), "P00_StoneTrimGold", new Vector3(-sz.x * 0.5f + 0.21f, sz.y * 0.5f, 0f));
                    Part("MolduraDer", t, B(0.42f, sz.y + 0.3f, sz.z, 0.6f), "P00_StoneTrimGold", new Vector3(sz.x * 0.5f - 0.21f, sz.y * 0.5f, 0f));
                    Part("MolduraInf", t, B(sz.x + 0.2f, 0.40f, sz.z, 0.6f), "P00_StoneTrimGold", new Vector3(0f, 0.20f, 0f));
                    Part("MolduraSup", t, B(sz.x + 0.4f, 0.52f, sz.z * 1.1f, 0.6f), "Gold", new Vector3(0f, sz.y - 0.16f, 0f));

                    var cMb = new WorldMeshBuilder();
                    float cw = sz.x - 0.84f, ch = sz.y - 0.86f;
                    cMb.AddQuad(new Vector3(-cw * 0.5f, 0.42f, -sz.z * 0.5f - 0.02f),
                                new Vector3(cw * 0.5f, 0.42f, -sz.z * 0.5f - 0.02f),
                                new Vector3(cw * 0.5f, 0.42f + ch, -sz.z * 0.5f - 0.02f),
                                new Vector3(-cw * 0.5f, 0.42f + ch, -sz.z * 0.5f - 0.02f),
                                Vector3.back, 1f, Vector2.zero, Vector2.one);
                    BakeVisualMesh("c09_v2_oil_canvas", "LienzoOleo", t, Vector3.zero, cMb, "P00_AtriumOil");
                    break;
                }

                case "organ":
                {
                    // ORGAN en C04 (17, 16, 151): caja barroca de roble oscuro y 14 tubos de bronce litúrgico
                    Part("CajaBase", t, B(sz.x, 1.45f, sz.z, 0.5f), "WoodDark", new Vector3(0f, 0.725f, 0f));
                    Part("Teclado", t, B(0.45f, 0.16f, sz.z * 0.56f, 1f), "Bone", new Vector3(sz.x * 0.5f + 0.12f, 1.05f, 0f));
                    Part("CuerpoSuperior", t, B(sz.x * 0.82f, sz.y - 1.45f, sz.z * 0.96f, 0.5f), "WoodDark",
                        new Vector3(-0.12f, 1.45f + (sz.y - 1.45f) * 0.5f, 0f));
                    int pipes = 13;
                    for (int pi = 0; pi < pipes; pi++)
                    {
                        float u = (float)pi / (pipes - 1) - 0.5f;
                        float ph = Mathf.Lerp(sz.y - 1.7f, (sz.y - 1.7f) * 0.48f, Mathf.Abs(u) * 2f);
                        Part("Tubo_" + pi, t, K.Prism(8, 0.11f, 0.11f, ph, 1f), pi == 4 ? "IronDark" : "Bronze",
                            new Vector3(sz.x * 0.34f, 1.50f, u * (sz.z * 0.82f)));
                    }
                    break;
                }

                case "shelf":
                {
                    Part("Armario", t, B(sz.x, sz.y, sz.z, 0.5f), "WoodDark", new Vector3(0f, sz.y * 0.5f, 0f));
                    Part("Estandarte", t, B(1.8f, 2.8f, 0.05f, 1f), "P00_Banner", new Vector3(-2.6f, 2.2f, 0.1f));
                    break;
                }

                case "column":
                {
                    bool gold = obj.zone == "C07";
                    string trimMat = gold ? "P00_StoneTrimGold" : "P00_StoneTrim";
                    string shaftMat = WallMatForZone(obj.zone);
                    float baseH = Mathf.Min(0.85f, sz.y * 0.08f);
                    float capH = Mathf.Min(0.80f, sz.y * 0.08f);
                    Part("Basa", t, B(sz.x * 1.28f, baseH, sz.z * 1.28f, 0.5f), trimMat, new Vector3(0f, baseH * 0.5f, 0f));
                    Part("Fuste", t, K.Prism(8, sz.x * 0.54f, sz.x * 0.50f, Mathf.Max(0.5f, sz.y - baseH - capH), 0.3f),
                        shaftMat, new Vector3(0f, baseH, 0f));
                    Part("Capitel", t, B(sz.x * 1.30f, capH, sz.z * 1.30f, 0.5f), trimMat, new Vector3(0f, sz.y - capH * 0.5f, 0f));
                    break;
                }

                case "statue":
                {
                    // FACELESS_0..3 en C02: estatuas encapuchadas sin rostro sobre plinto octogonal
                    Part("Plinto", t, B(sz.x, 1.05f, sz.z, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.525f, 0f));
                    Part("Manto", t, K.Prism(7, sz.x * 0.42f, sz.x * 0.24f, sz.y - 1.55f, 0.4f), "P00_StoneCold", new Vector3(0f, 1.05f, 0f));
                    Part("CapuchaSinRostro", t, K.Prism(6, sz.x * 0.22f, 0.04f, 0.52f, 0.6f), "P00_StoneTrim", new Vector3(0f, sz.y - 0.52f, 0f));
                    break;
                }

                case "tablet":
                {
                    // SLAB_0..8 en D2: losas funerarias de la Cripta de los Nueve Nombres (SLAB_8 con tapa desplazable para Q3_CLAIM)
                    Part("ArcaBaja", t, B(sz.x, sz.y * 0.72f, sz.z, 0.5f), "P00_StoneViolet", new Vector3(0f, sz.y * 0.36f, 0f));
                    var lid = Node(obj.id == "SLAB_8" ? "SlabLid_8" : "LosaSup", t, new Vector3(0f, sz.y * 0.72f, 0f));
                    Part("Tapa", lid.transform, B(sz.x * 1.03f, sz.y * 0.28f, sz.z * 1.02f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.14f, 0f));
                    break;
                }

                case "jet":
                {
                    // JET1 (D1) y JET2 (D0): gárgola de desagüe + chorro de agua activo (se oculta al cerrar Q2_D1 / Q2_D2)
                    Part("Gargola", t, B(0.85f, 0.65f, 1.10f, 0.6f), "P00_StoneTrim", new Vector3(0f, 2.2f, 0f));
                    var stream = Node("JetStream_" + obj.id, t, Vector3.zero);
                    Part("ChorroVertical", stream.transform, K.Prism(8, 0.38f, 0.22f, 2.25f, 0.5f), "P00_CloisterWater", Vector3.zero);
                    Part("EspumaSuelo", stream.transform, K.Prism(8, 0.95f, 0.45f, 0.10f, 0.5f), "P00_BlueFlame", new Vector3(0f, 0.02f, 0f));
                    break;
                }

                default:
                    Part("Bloque", t, B(sz.x, sz.y, sz.z, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.5f, 0f));
                    break;
            }
        }

        // =====================================================================
        // LOS 10 CIERRES ANIMADOS (DATA.GATES) + CÁMARA LATERAL Q2_ROOM EN D0
        // =====================================================================

        static void BuildChapelV2GatesAndSideChambers(P00ArchFile data, ChapelRoots roots)
        {
            var gatesParent = Node("Gates_And_Fog", roots.Gameplay, Vector3.zero).transform;
            var archParent = Node("Side_Chambers", roots.ArchPrimary, Vector3.zero).transform;
            var colParent = Node("Col_SideChambers", roots.Colliders, Vector3.zero).transform;

            // 1. Cámara lateral Q2_ROOM en D0 [36, 54, 52, 74] con tabique retráctil en (36, -8, 64) controlado por Q2_NICHE
            if (data.sideChambers != null)
            {
                foreach (var sc in data.sideChambers)
                {
                    Rect b = BoundsToRect(sc.bounds);
                    float y0 = sc.floorY, y1 = sc.floorY + sc.clearHeight;
                    var wMb = new WorldMeshBuilder();
                    void ChamberWall(string id, Vector3 min, Vector3 max)
                    {
                        wMb.AddWorldBox(min, max, WallUvPerMeter);
                        AddStaticBoxCollider(colParent, $"Col_{sc.id}_{id}", (min + max) * 0.5f, max - min);
                    }

                    ChamberWall("S", new Vector3(b.xMin, y0, b.yMin - 0.45f), new Vector3(b.xMax, y1, b.yMin));
                    ChamberWall("N", new Vector3(b.xMin, y0, b.yMax), new Vector3(b.xMax, y1, b.yMax + 0.45f));
                    ChamberWall("W1", new Vector3(b.xMin - 0.45f, y0, b.yMin), new Vector3(b.xMin, y1, 61f));
                    ChamberWall("W2", new Vector3(b.xMin - 0.45f, y0, 67f), new Vector3(b.xMin, y1, b.yMax));
                    ChamberWall("WLintel", new Vector3(b.xMin - 0.45f, y0 + 5f, 61f), new Vector3(b.xMin, y1, 67f));
                    BakeVisualMesh("sidechamber_" + sc.id, "SideChamber_" + sc.id, archParent, new Vector3(b.center.x, y0, b.center.y), wMb, "P00_StoneWet");

                    // Tabique de piedra retráctil en la entrada (36, -8, 64)
                    Vector3 entryPos = V(sc.entry);
                    var partGo = Node("Gate_" + sc.id + "_Entry", gatesParent, entryPos);
                    var blocker = Node("Blocker", partGo.transform, Vector3.zero);
                    var bc = blocker.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 2.5f, 0f);
                    bc.size = new Vector3(0.55f, 5.0f, 6.0f);
                    var leaf = Node("TabiqueMovil", partGo.transform, Vector3.zero);
                    Part("Losa", leaf.transform, B(0.48f, 5.0f, 5.9f, 0.4f), "P00_StoneTrim", new Vector3(0f, 2.5f, 0f));

                    var fg = partGo.AddComponent<FlagGate>();
                    fg.gateId = sc.requires;
                    fg.blocker = blocker;
                    fg.movingLeaves = new[] { leaf.transform };
                    fg.closedLocalPositions = new[] { Vector3.zero };
                    fg.openLocalPositions = new[] { new Vector3(0f, 5.15f, 0f) };
                    fg.openDuration = 1.5f;
                }
            }

            // 2. Los 10 cierres canónicos del JSON
            foreach (var g in data.gates)
            {
                Vector3 pos = V(g.position);
                bool spanAlongX = g.axis == "X"; // el vano se extiende en X (cierra paso Z) o en Z (cierra paso X)
                var gateGo = Node("Gate_" + g.id, gatesParent, pos);
                var lm = gateGo.AddComponent<LevelMarker>();
                lm.id = g.id;
                lm.kind = "gate";
                lm.notes = g.link;
                lm.size = spanAlongX ? new Vector3(g.width, g.height, 0.5f) : new Vector3(0.5f, g.height, g.width);

                // Bandera real que gobierna este cierre (ojo: Q3_RETURN se abre con Q3_KEY según g.condition)
                string controllingFlag = g.id == "Q3_RETURN" ? "Q3_KEY"
                                       : g.id == "C_GATE_SHORTCUT" ? "C_GATE_SHORTCUT"
                                       : g.id == "C_GATE_BELL" ? "C_GATE_BELL"
                                       : !string.IsNullOrEmpty(g.condition) && !g.condition.StartsWith("!") ? g.condition
                                       : g.id;

                if (g.kind == "fog_trigger")
                {
                    var fogVis = Node("CortinaNiebla", gateGo.transform, Vector3.zero);
                    var fMb = new WorldMeshBuilder();
                    fMb.AddQuad(new Vector3(-g.width * 0.5f, 0f, 0f), new Vector3(g.width * 0.5f, 0f, 0f),
                                new Vector3(g.width * 0.5f, g.height, 0f), new Vector3(-g.width * 0.5f, g.height, 0f),
                                Vector3.back, 0.5f, Vector2.zero, new Vector2(2f, 1.5f));
                    var fogPart = BakeVisualMesh("fog_" + g.id, "MallaNiebla", fogVis.transform, Vector3.zero, fMb, "P00_BossFog");

                    var retreat = Node("RetreatBlocker", gateGo.transform, new Vector3(0f, 0f, -0.35f));
                    var rbc = retreat.AddComponent<BoxCollider>();
                    rbc.center = new Vector3(0f, g.height * 0.5f, 0f);
                    rbc.size = new Vector3(g.width + 0.4f, g.height, 0.4f);
                    retreat.SetActive(false);

                    var bfg = gateGo.AddComponent<BossFogGate>();
                    bfg.defeatedFlag = "C_BOSS_DEFEATED";
                    bfg.fogVisual = fogVis;
                    bfg.retreatBlocker = retreat;
                    bfg.fogRenderer = fogPart != null ? fogPart.GetComponent<Renderer>() : null;
                    bfg.arenaThresholdZ = pos.z + 0.9f;
                    continue;
                }

                var blocker = Node("Blocker_" + g.id, gateGo.transform, Vector3.zero);
                var col = blocker.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, g.height * 0.5f, 0f);
                col.size = spanAlongX ? new Vector3(g.width, g.height, 0.45f) : new Vector3(0.45f, g.height, g.width);

                var fgComp = gateGo.AddComponent<FlagGate>();
                fgComp.gateId = controllingFlag;
                fgComp.blocker = blocker;
                fgComp.openDuration = g.openTime > 0.1f ? g.openTime : 1.5f;

                if (g.kind == "stone_door")
                {
                    float lw = g.leafWidth > 0.5f ? g.leafWidth : g.width * 0.5f;
                    float travel = g.leafTravel > 0.5f ? g.leafTravel : lw * 0.95f;
                    bool fresco = g.id == "C_RITE_DONE";
                    var leafL = BuildV2StoneDoorLeaf(gateGo.transform, "HojaIzq", lw, g.height, 0.42f, -lw * 0.5f, fresco, rightHalf: false);
                    var leafR = BuildV2StoneDoorLeaf(gateGo.transform, "HojaDer", lw, g.height, 0.42f, lw * 0.5f, fresco, rightHalf: true);
                    if (!spanAlongX)
                    {
                        leafL.parent.localEulerAngles = new Vector3(0f, 90f, 0f);
                    }
                    fgComp.movingLeaves = new[] { leafL, leafR };
                    fgComp.closedLocalPositions = new[] { new Vector3(-lw * 0.5f, 0f, 0f), new Vector3(lw * 0.5f, 0f, 0f) };
                    fgComp.openLocalPositions = new[] { new Vector3(-lw * 0.5f - travel, 0f, 0f), new Vector3(lw * 0.5f + travel, 0f, 0f) };
                }
                else
                {
                    // Rastrillo de hierro forjado (iron_portcullis)
                    var grille = Node("RastrilloHierro", gateGo.transform, Vector3.zero);
                    var gMb = new WorldMeshBuilder();
                    float bw = g.barWidth > 0.01f ? g.barWidth : 0.08f;
                    float pitch = g.barPitch > 0.1f ? g.barPitch : 0.45f;
                    for (float u = -g.width * 0.5f + 0.15f; u <= g.width * 0.5f - 0.1f; u += pitch)
                    {
                        if (spanAlongX)
                            gMb.AddWorldBox(new Vector3(u - bw * 0.5f, 0f, -bw * 0.5f), new Vector3(u + bw * 0.5f, g.height, bw * 0.5f), 1f);
                        else
                            gMb.AddWorldBox(new Vector3(-bw * 0.5f, 0f, u - bw * 0.5f), new Vector3(bw * 0.5f, g.height, u + bw * 0.5f), 1f);
                    }
                    foreach (float hy in new[] { 0.35f, g.height * 0.5f, g.height - 0.25f })
                    {
                        if (spanAlongX)
                            gMb.AddWorldBox(new Vector3(-g.width * 0.5f, hy - 0.06f, -0.07f), new Vector3(g.width * 0.5f, hy + 0.06f, 0.07f), 1f);
                        else
                            gMb.AddWorldBox(new Vector3(-0.07f, hy - 0.06f, -g.width * 0.5f), new Vector3(0.07f, hy + 0.06f, g.width * 0.5f), 1f);
                    }
                    BakeVisualMesh("portcullis_" + g.id, "Reja", grille.transform, Vector3.zero, gMb, "IronDark");

                    float liftY = g.openTravel > 0.5f ? g.openTravel : g.height + 0.2f;
                    fgComp.movingLeaves = new[] { grille.transform };
                    fgComp.closedLocalPositions = new[] { Vector3.zero };
                    fgComp.openLocalPositions = new[] { new Vector3(0f, liftY, 0f) };
                }
            }
        }

        static Transform BuildV2StoneDoorLeaf(Transform parent, string name, float w, float h, float d, float xPos, bool fresco, bool rightHalf)
        {
            var leaf = Node(name, parent, new Vector3(xPos, 0f, 0f)).transform;
            Part("Losa", leaf, B(w - 0.03f, h, d, 0.4f), "P00_StoneTrim", new Vector3(0f, h * 0.5f, 0f));
            if (fresco)
            {
                var fMb = new WorldMeshBuilder();
                float u0 = rightHalf ? 0.5f : 0f, u1 = rightHalf ? 1f : 0.5f;
                float fz = -d * 0.5f - 0.018f;
                fMb.AddQuad(new Vector3(-w * 0.5f + 0.03f, 0.2f, fz), new Vector3(w * 0.5f - 0.03f, 0.2f, fz),
                            new Vector3(w * 0.5f - 0.03f, h - 0.1f, fz), new Vector3(-w * 0.5f + 0.03f, h - 0.1f, fz),
                            Vector3.back, 1f, new Vector2(u0, 0f), new Vector2(u1, 1f));
                BakeVisualMesh("c08_v2_doorfresco_" + (rightHalf ? "R" : "L"), "FrescoHoja", leaf, Vector3.zero, fMb, "P00_FrescoCenter");
            }
            else
            {
                Part("FajaBronce1", leaf, B(w - 0.2f, 0.16f, d + 0.06f, 1f), "Bronze", new Vector3(0f, h * 0.30f, 0f));
                Part("FajaBronce2", leaf, B(w - 0.2f, 0.16f, d + 0.06f, 1f), "Bronze", new Vector3(0f, h * 0.70f, 0f));
            }
            return leaf;
        }

        // =====================================================================
        // SPAWNS, KILLPLANE, VOLÚMENES SEGUROS, 20 ACTORES, 18 ANCLAS Y MISIONES Q1..Q4
        // =====================================================================

        static void BuildChapelV2GameplayActorsAndQuests(P00ArchFile data, ChapelRoots roots)
        {
            roots.SceneRoot.gameObject.AddComponent<FableSceneGuard>().fableId = "P00";

            // Título regional al emerger al Claustro C02
            var titleTrigger = Node("Trigger_TituloCapilla", roots.Gameplay, new Vector3(112f, 0f, 106f));
            var titleCol = titleTrigger.AddComponent<BoxCollider>();
            titleCol.isTrigger = true;
            titleCol.size = new Vector3(12f, 4f, 4f);
            var st = roots.SceneRoot.gameObject.AddComponent<SceneTitle>();
            st.flag = "C_CHAPEL_TITLE";
            st.title = "Capilla del Silencio";
            st.subtitle = "Allí abajo, una campana espera.";

            // 1. KillPlane de recuperación segura en Y = -32 m
            if (data.killPlane != null)
            {
                var kpGo = Node("KillPlane_P00", roots.Gameplay, V(data.killPlane.center));
                var kp = kpGo.AddComponent<KillPlaneVolume>();
                kp.size = V(data.killPlane.size);
                kp.fallbackSpawnId = "START_C00";
            }

            // 2. Volúmenes seguros de Santuario (S1_SAFE, S2_SAFE, S3_SAFE)
            if (data.triggerVolumes != null)
            {
                var volParent = Node("Trigger_Volumes", roots.Gameplay, Vector3.zero).transform;
                foreach (var tv in data.triggerVolumes)
                {
                    if (!tv.id.EndsWith("_SAFE")) continue;
                    var svGo = Node(tv.id, volParent, V(tv.center));
                    var sz = svGo.AddComponent<SanctuarySafeZone>();
                    sz.zoneId = tv.zone;
                    sz.size = V(tv.size);
                }
            }

            // 3. Los 6 Spawns seguros + default + frame_return
            var spawnsParent = Node("Safe_Spawns", roots.Gameplay, Vector3.zero).transform;
            foreach (var sp in data.spawns)
            {
                Spawn(spawnsParent, sp.id, V(sp.position), sp.yaw);
                if (sp.id == "START_C00")
                    Spawn(spawnsParent, SpawnPoint.DefaultId, V(sp.position), sp.yaw);
                if (sp.id == "RETURN_C09")
                    Spawn(spawnsParent, "frame_return", V(sp.position), sp.yaw);
            }

            // 4. Los 20 Actores canónicos
            var actorsParent = Node("Actors_P00", roots.Gameplay, Vector3.zero).transform;
            EnemyBrain bossBrain = null;
            var c06Members = new List<EnemyBrain>();
            var t2Sentries = new List<EnemyBrain>();
            var q2EscortWicks = new List<Transform>();
            WaitingPilgrimNpc waitingPilgrim = null;

            foreach (var act in data.actors)
            {
                Vector3 pos = V(act.position);
                GameObject spawned = null;

                switch (act.species)
                {
                    case "CAP01":
                    {
                        var pil = Place(_pHollow, actorsParent, pos, act.yaw);
                        pil.name = act.id + "_CAP01_Peregrino";
                        spawned = pil;
                        var dmg = pil.GetComponent<Damageable>();
                        var brain = pil.GetComponent<EnemyBrain>();
                        dmg.maxHealth = 75f;

                        if (act.role == "neutral_orant")
                        {
                            brain.passive = true;
                            brain.echoReward = 0;
                            PoseKneelingOrant(pil);

                            // Hábito doblado que queda sobre las losas tras Q4_REST
                            var folded = Node("HabitoDoblado_Q4", actorsParent, pos + new Vector3(0f, 0.02f, 0.25f));
                            Part("PliegueBase", folded.transform, B(0.46f, 0.08f, 0.36f, 1f), "ClothRag", new Vector3(0f, 0.04f, 0f));
                            Part("PliegueSup", folded.transform, B(0.38f, 0.06f, 0.28f, 1f), "P00_LinenClean", new Vector3(0f, 0.10f, 0f));
                            folded.SetActive(false);

                            var npcGo = Node("Q4_PilgrimInteract", actorsParent, pos);
                            waitingPilgrim = npcGo.AddComponent<WaitingPilgrimNpc>();
                            waitingPilgrim.pilgrimVisual = pil;
                            waitingPilgrim.foldedHabitVisual = folded;
                            waitingPilgrim.radius = 2.2f;
                        }
                        else
                        {
                            brain.echoReward = 45;
                            brain.leashRange = 18f;
                            if (act.id == "PIL_TUT")
                            {
                                var rule = pil.AddComponent<TutorialPilgrimRule>();
                                rule.aggroRadius = 8f;
                                rule.stopAtZ = 64f;
                                rule.ApplyPerception();
                            }
                            if (act.zone == "C06") c06Members.Add(brain);
                        }
                        break;
                    }

                    case "CAP02":
                    {
                        var moth = Place(_pMoth, actorsParent, pos, act.yaw);
                        moth.name = act.id + "_CAP02_PolillaFuneraria";
                        spawned = moth;
                        break;
                    }

                    case "CAP03":
                    {
                        var aco = Place(_pHollow, actorsParent, pos, act.yaw);
                        aco.name = act.id + "_CAP03_Acolito";
                        spawned = aco;
                        aco.GetComponent<Damageable>().maxHealth = 95f;
                        var brain = aco.GetComponent<EnemyBrain>();
                        brain.echoReward = 65;
                        brain.leashRange = 20f;
                        DecorateAcolyte(aco.transform);
                        break;
                    }

                    case "CAP04":
                    {
                        var wick = BuildWalkingWickActor(actorsParent, act.id, pos, act.yaw);
                        spawned = wick;
                        if (act.role == "escort")
                        {
                            var ww = wick.GetComponent<WalkingWick>();
                            if (ww != null) { ww.roamRadius = 0f; ww.walkSpeed = 0f; } // guiadas por WickProcessionController
                            q2EscortWicks.Add(wick.transform);
                        }
                        break;
                    }

                    case "CAP05":
                    {
                        var elite = Place(_pBrute, actorsParent, pos, act.yaw);
                        elite.name = act.id + "_CAP05_SepulcroDeParpados";
                        spawned = elite;
                        elite.GetComponent<Damageable>().maxHealth = 240f;
                        var brain = elite.GetComponent<EnemyBrain>();
                        brain.echoReward = 180;
                        brain.leashRange = 22f;
                        elite.AddComponent<UniqueEnemy>().flagId = "C_ELITE_DEFEATED";
                        break;
                    }

                    case "CAP06":
                    {
                        var prefab = _pCorista != null ? _pCorista : _pBrute;
                        var chor = Place(prefab, actorsParent, pos, act.yaw);
                        chor.name = act.id + "_CAP06_Corista";
                        spawned = chor;
                        chor.GetComponent<Damageable>().maxHealth = 110f;
                        var brain = chor.GetComponent<EnemyBrain>();
                        brain.echoReward = 80;
                        brain.leashRange = act.zone == "T2" ? 20f : 18f;
                        if (act.zone == "C06") c06Members.Add(brain);
                        if (act.zone == "T2") t2Sentries.Add(brain);
                        break;
                    }

                    case "B01":
                    {
                        // Sacristán Ciego: se respeta íntegramente su modelo 3D y clips (HollowFableBuilder.B01.cs)
                        var bossGo = Place(_pSacristan, actorsParent, pos, act.yaw);
                        bossGo.name = "B01_SacristanCiego";
                        spawned = bossGo;
                        bossBrain = bossGo.GetComponent<EnemyBrain>();
                        bossBrain.echoReward = 500;
                        bossBrain.leashRange = 36f;

                        var boss = bossGo.GetComponent<BossEncounter>();
                        boss.arenaRadius = 38f;
                        boss.phaseTwoThreshold = 0.55f;
                        boss.maxVerticalDelta = 7.5f;
                        boss.useArenaBoundsXZ = true;
                        boss.arenaBoundsXZ = new Rect(100.5f, 244.2f, 79f, 71.6f);
                        boss.phaseTwoLine = "La campana... ya no me deja oír.";

                        var remains = Node("CampanaEnPie_Sacristan", roots.Gameplay, pos + new Vector3(0.8f, 0f, -1.5f));
                        Part("Falda", remains.transform, K.Prism(12, 0.68f, 0.44f, 0.48f, 1f), "Bronze", Vector3.zero);
                        Part("Cuerpo", remains.transform, K.Prism(12, 0.44f, 0.28f, 0.62f, 1f), "Bronze", new Vector3(0f, 0.48f, 0f));
                        remains.SetActive(false);
                        boss.remains = remains;
                        break;
                    }
                }

                // El triple de enemigos comunes: dos acompañantes por hostil. Fuera quedan el tutorial, el orante,
                // la fauna, las mechas, la élite única, el jefe y los centinelas de T2 (el sigilo de Q3 cuenta con ellos).
                bool common = act.role == "hostile" && (act.species == "CAP01" || act.species == "CAP03" || act.species == "CAP06");
                if (spawned != null && common)
                {
                    var extras = Companions(spawned);
                    if (act.zone == "C06") c06Members.AddRange(extras);
                }

                // Vincular patrulla XZ si el actor define waypoints en el JSON
                if (spawned != null && act.patrolXZ != null && act.patrolXZ.Length >= 2)
                {
                    var walker = spawned.AddComponent<PatrolRouteWalker>();
                    walker.waypoints = act.patrolXZ.Select(pt => new Vector3(pt.x, pos.y, pt.y)).ToArray();
                }
            }

            // Controlador de encuentro de C06 (máximo 1 atacante simultáneo y contención en el corredor)
            if (c06Members.Count > 0)
            {
                var limGo = Node("C06_EncounterLimiter", roots.Gameplay, new Vector3(184f, 0f, 204f));
                var lim = limGo.AddComponent<CorridorAttackerLimiter>();
                lim.corridorBounds = new Bounds(new Vector3(184f, 3f, 204f), new Vector3(103f, 8f, 7.2f));
                lim.maxSimultaneousAttackers = 1;
                lim.members = c06Members.ToArray();
            }

            // 5. Las 18 Anclas interactivas (data.anchors)
            var anchorsParent = Node("Interactable_Anchors", roots.Gameplay, Vector3.zero).transform;
            GameObject c09ExitFrame = null;

            var portalAnchor = data.anchors.First(a => a.id == "C_PORTAL");
            {
                Vector3 p = V(portalAnchor.position); // (140, 4, 398)
                var markerGo = Node("Ancla_C_PORTAL", anchorsParent, p);
                var lm = markerGo.AddComponent<LevelMarker>();
                lm.id = "C_PORTAL"; lm.kind = "portal"; lm.notes = "C09"; lm.size = new Vector3(2f, 3f, 2f);

                c09ExitFrame = Node("MarcoSalida_C09", anchorsParent, p, new Vector3(0f, 180f, 0f));
                var oilCanvas = roots.Props.GetComponentsInChildren<MeshRenderer>()
                    .FirstOrDefault(r => r.gameObject.name == "LienzoOleo");
                var fp = c09ExitFrame.AddComponent<FramePortal>();
                fp.kind = FramePortal.Kind.ConclusionExit;
                fp.fableId = "P00";
                fp.canvas = oilCanvas;
                fp.radius = 1.9f; // radio exacto V2 (interacción manual, sin disparo por contacto)
            }

            foreach (var a in data.anchors)
            {
                if (a.id == "C_PORTAL") continue;
                Vector3 p = V(a.position);
                var go = Node("Ancla_" + a.id, anchorsParent, p);
                var lm = go.AddComponent<LevelMarker>();
                lm.id = a.id;
                lm.kind = a.kind;
                lm.notes = a.zone;
                lm.size = new Vector3(1.5f, 2.2f, 1.5f);

                switch (a.id)
                {
                    case "SANT_C_01":
                    case "SANT_C_02":
                    case "SANT_C_03":
                    {
                        var sh = go.AddComponent<Shrine>();
                        sh.shrineId = a.id;
                        sh.displayName = a.id == "SANT_C_01" ? "S1 • Claustro"
                                       : a.id == "SANT_C_02" ? "S2 • Antesala"
                                       : "S3 • Sacristía final";
                        sh.radius = 2.8f;
                        var monolith = roots.Props.GetComponentsInChildren<Transform>()
                            .FirstOrDefault(tr => tr.name == a.id + "_FLAME");
                        if (monolith != null) sh.flame = monolith;
                        break;
                    }

                    case "C_GRAVE":
                        AddAnchorInscription(go, "Lápida sin nombre",
                            "Alguien raspó el nombre con cuidado, letra a letra. Debajo queda una fecha que nadie terminó de grabar.",
                            "Examinar", record: true);
                        break;

                    case "PRACTICE_TRIGGER":
                        AddAnchorInscription(go, "Madera de práctica",
                            "Tablones marcados por hojas cortas. Aquí se ensayaba el golpe antes de subir hacia el claustro.",
                            "Examinar", record: false);
                        break;

                    case "P00-L01":
                        AddAnchorInscription(go, "Hoja suelta del claustro",
                            "«Las velas siguen encendidas bajo el agua. El hermano portero dice que es una señal; yo creo que nadie les ha dicho que paren».",
                            "Leer", record: true);
                        break;

                    case "C_BELL":
                    {
                        var bellMesh = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(tr => tr.name == "BellMesh_C_BELL");
                        var sw = go.AddComponent<FlagSwitch>();
                        sw.flagId = "C_GATE_BELL";
                        sw.moving = bellMesh;
                        sw.bell = true;
                        sw.verb = "Tocar la campana";
                        sw.doneMessage = "Al norte del osario, la reja hacia el corredor violeta se alza.";
                        sw.radius = 2.4f;
                        sw.decoyRadius = 34f;
                        sw.decoySeconds = 5f;
                        sw.cooldownSeconds = 8f;
                        break;
                    }

                    case "P00-L02":
                        AddAnchorInscription(go, "Códice de funerales",
                            "«La última campanada se reserva a quien ya no puede responder. Hasta entonces, el oficio no termina».",
                            "Leer", record: true);
                        break;

                    case "C_SHORTCUT_LEVER":
                    {
                        var pivot = Node("PivotePalanca", go.transform, new Vector3(0f, 0.44f, 0f));
                        Part("BrazoHierro", pivot.transform, B(0.11f, 1.15f, 0.11f, 1f), "IronDark", new Vector3(0f, 0.56f, 0f));
                        Part("Empunadura", pivot.transform, B(0.28f, 0.16f, 0.16f, 1f), "Bronze", new Vector3(0f, 1.15f, 0f));
                        pivot.transform.localEulerAngles = new Vector3(0f, 0f, 32f);

                        var sw = go.AddComponent<FlagSwitch>();
                        sw.flagId = "C_GATE_SHORTCUT";
                        sw.moving = pivot.transform;
                        sw.onEuler = new Vector3(0f, 0f, -64f);
                        sw.doneMessage = "El ascensor de jaula y la reja del Santuario del Claustro quedan liberados.";
                        sw.radius = 2.3f;
                        break;
                    }

                    case "Q_TOP":
                    {
                        // Palanca maestra en H2 (93, 44, 292) que habilita el ascensor alto L25 (H2 <-> T3) y levanta la reja Q_TOP
                        Part("Tambor", go.transform, B(0.75f, 0.44f, 0.75f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.22f, 0f));
                        var pivot = Node("PivoteMirador", go.transform, new Vector3(0f, 0.44f, 0f));
                        Part("BrazoHierro", pivot.transform, B(0.11f, 1.15f, 0.11f, 1f), "IronDark", new Vector3(0f, 0.56f, 0f));
                        Part("Empunadura", pivot.transform, B(0.28f, 0.16f, 0.16f, 1f), "Gold", new Vector3(0f, 1.15f, 0f));
                        pivot.transform.localEulerAngles = new Vector3(0f, 0f, 32f);

                        var sw = go.AddComponent<FlagSwitch>();
                        sw.flagId = "Q_TOP";
                        sw.moving = pivot.transform;
                        sw.onEuler = new Vector3(0f, 0f, -64f);
                        sw.doneMessage = "El contrapeso del arbotante cede. El ascensor hacia las Galerías Colgantes queda activo.";
                        sw.radius = 2.2f;
                        break;
                    }

                    case "C_DOOR":
                        AddAnchorInscription(go, "Relieve funerario", "«El oficio no ha concluido».", "Examinar", record: false);
                        break;

                    case "BOWL_1_INTERACT":
                    case "BOWL_2_INTERACT":
                    {
                        string objName = a.id == "BOWL_1_INTERACT" ? "BOWL_1" : "BOWL_2";
                        var bowlTr = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(tr => tr.name == objName);
                        var decoy = go.AddComponent<RitualDecoyBowl>();
                        decoy.targetBoss = bossBrain;
                        decoy.bowlMesh = bowlTr;
                        decoy.radius = 2.3f;
                        break;
                    }

                    case "C_FINAL_BELL":
                    {
                        var finalBellMesh = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(tr => tr.name == "BellMesh_C_FINAL_BELL");
                        var fb = go.AddComponent<FableBell>();
                        fb.fableId = "P00";
                        fb.verb = "Dar la última campanada";
                        fb.bell = finalBellMesh;
                        fb.radius = 2.8f;
                        if (c09ExitFrame != null) fb.revealed = new[] { c09ExitFrame };
                        break;
                    }
                }
            }

            // 6. Las 4 Misiones Secundarias Opcionales (Q1, Q2, Q3, Q4) y sus 20 Triggers
            BuildChapelV2QuestsAndJumps(data, roots, t2Sentries, q2EscortWicks, waitingPilgrim);

            // 7. Overlay Loot_P00 + Despertar en sarcófago hueco SARC_C00 (HF_P00_Loot_Despertar_v2.json)
            BuildChapelLootAndAwakening(data, roots);
        }

        static void BuildChapelV2QuestsAndJumps(
            P00ArchFile data,
            ChapelRoots roots,
            List<EnemyBrain> t2Sentries,
            List<Transform> q2EscortWicks,
            WaitingPilgrimNpc waitingPilgrim)
        {
            var questsRoot = Node("Side_Quests_Q1_Q4", roots.Gameplay, Vector3.zero).transform;

            // Controlador Q2 (procesión de 5 velas + reguero visual de cera en los 11 tramos)
            var q2Spec = data.quests.First(q => q.id == "Q2");
            var q2Go = Node("Q2_WickProcession", questsRoot, Vector3.zero);
            var q2Ctrl = q2Go.AddComponent<WickProcessionController>();
            q2Ctrl.waypoints = q2Spec.path;
            q2Ctrl.escortWicks = q2EscortWicks.ToArray();

            var waxTrailMb = new WorldMeshBuilder();
            for (int i = 0; i + 1 < q2Spec.path.Length; i++)
            {
                Vector3 a = q2Spec.path[i], b = q2Spec.path[i + 1];
                int dots = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2.2f));
                for (int d = 0; d < dots; d++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)d / dots);
                    waxTrailMb.AddWorldBox(new Vector3(p.x - 0.16f, p.y + 0.005f, p.z - 0.16f),
                                           new Vector3(p.x + 0.16f, p.y + 0.022f, p.z + 0.16f), 1f, bottom: false);
                }
            }
            BakeVisualMesh("q2_wax_trail", "Q2_WaxProcessionTrail", roots.ArchTrim, q2Spec.path[0], waxTrailMb, "P00_WaxIvory");

            // Controlador Q3 (cadenas mudas y fieltros en T2)
            var q3Spec = data.quests.First(q => q.id == "Q3");
            var q3Go = Node("Q3_MuteChainGallery", questsRoot, new Vector3(44f, 16f, 244f));
            var q3Ctrl = q3Go.AddComponent<MuteChainGalleryController>();
            q3Ctrl.feltRangesZ = q3Spec.feltZ;
            if (q3Spec.hearingM != null && q3Spec.hearingM.Length >= 2)
            {
                q3Ctrl.walkHearingMeters = q3Spec.hearingM[0];
                q3Ctrl.runHearingMeters = q3Spec.hearingM[1];
            }
            q3Ctrl.sentries = t2Sentries.ToArray();

            // Instanciar los 20 triggers de misión del JSON
            foreach (var tr in data.triggers)
            {
                Vector3 pos = V(tr.position);
                var tGo = Node("QuestTrigger_" + tr.id, questsRoot, pos);
                var lm = tGo.AddComponent<LevelMarker>();
                lm.id = tr.id;
                lm.kind = "quest_" + tr.quest;
                lm.notes = tr.action;
                lm.size = new Vector3(1.5f, 2f, 1.5f);

                switch (tr.id)
                {
                    case "Q1_HEARD":
                    {
                        var org = tGo.AddComponent<CarillonOrgan>();
                        org.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q1_A":
                    case "Q1_B":
                    case "Q1_C":
                    case "Q1_D":
                    {
                        string code = tr.id.Substring(3); // A, B, C, D
                        int notches = code == "A" ? 1 : code == "B" ? 2 : code == "C" ? 3 : 4;
                        var cb = tGo.AddComponent<CarillonBell>();
                        cb.bellCode = code;
                        cb.notches = notches;
                        cb.bellMesh = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "BellMesh_" + tr.id);
                        cb.radius = Mathf.Max(2.2f, tr.radius);
                        break;
                    }

                    case "Q1_CLAIM":
                    {
                        Part("AraCarillon", tGo.transform, B(1.3f, 0.92f, 0.9f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.46f, 0f));
                        var vis = BuildP00ItemMesh(tGo.transform, "ReliquiaCarillon", "funerary_iron");
                        vis.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                        var claim = tGo.AddComponent<CarillonVaultClaim>();
                        claim.relicVisual = vis;
                        claim.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q2_D1":
                    case "Q2_D2":
                    {
                        string jetName = tr.id == "Q2_D1" ? "JetStream_JET1" : "JetStream_JET2";
                        Part("ColumnaValvula", tGo.transform, B(0.32f, 1.05f, 0.32f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.525f, 0f));
                        var wheel = Part("VolanteBronce", tGo.transform, K.Prism(8, 0.30f, 0.30f, 0.08f, 1f, centered: true),
                            "Bronze", new Vector3(0f, 1.05f, 0f), new Vector3(90f, 0f, 0f));
                        var jetStream = roots.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == jetName);
                        var valve = tGo.AddComponent<WaterJetValve>();
                        valve.flagId = tr.id;
                        valve.jetVisual = jetStream != null ? jetStream.gameObject : null;
                        valve.wheelMesh = wheel.transform;
                        valve.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q2_F1":
                    case "Q2_F2":
                    case "Q2_F3":
                    {
                        Part("Brasero", tGo.transform, K.Prism(8, 0.34f, 0.44f, 0.72f, 0.6f), "IronDark", Vector3.zero);
                        var flame = Node("LlamaGuiaAzul", tGo.transform, new Vector3(0f, 0.74f, 0f));
                        Part("NucleoAzul", flame.transform, K.Prism(5, 0.18f, 0f, 0.42f, 1f), "P00_BlueFlame", Vector3.zero);
                        var br = tGo.AddComponent<ProcessionBrazier>();
                        br.flagId = tr.id;
                        br.flameVisual = flame;
                        br.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q2_CLEAR":
                    {
                        var blocking = Part("RejaCaida", tGo.transform, B(1.8f, 1.1f, 0.14f, 1f), "IronDark", new Vector3(0f, 0.55f, 0f), new Vector3(24f, 0f, 0f));
                        var cleared = Part("RejaApartada", tGo.transform, B(1.8f, 0.14f, 1.1f, 1f), "IronDark", new Vector3(0f, 0.08f, -1.2f));
                        cleared.SetActive(false);
                        var gr = tGo.AddComponent<FallenGrateObstacle>();
                        gr.flagId = "Q2_CLEAR";
                        gr.blockingGrate = blocking;
                        gr.clearedGrate = cleared;
                        gr.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q2_NICHE":
                    {
                        Part("HornacinaCera", tGo.transform, B(1.2f, 1.4f, 0.55f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.7f, 0f));
                        var niche = tGo.AddComponent<ProcessionArrivalNiche>();
                        niche.controller = q2Ctrl;
                        niche.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q3_LURE1":
                    case "Q3_LURE2":
                    {
                        var chainVis = Part("CadenaSenuelo", tGo.transform, B(0.09f, 2.2f, 0.09f, 1f), "Bronze", new Vector3(0f, 1.2f, 0f));
                        var lure = tGo.AddComponent<ChainDecoyPull>();
                        lure.gallery = q3Ctrl;
                        lure.decoySeconds = q3Spec.decoySeconds > 0.1f ? q3Spec.decoySeconds : 2.5f;
                        lure.cooldownSeconds = q3Spec.cooldown > 0.5f ? q3Spec.cooldown : 12f;
                        lure.chainMesh = chainVis.transform;
                        lure.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q3_KEY":
                    {
                        Part("AtrilLlave", tGo.transform, B(0.55f, 0.98f, 0.55f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.49f, 0f));
                        var keyVis = Node("LlaveHierro", tGo.transform, new Vector3(0f, 1.04f, 0f));
                        Part("Anilla", keyVis.transform, K.Prism(8, 0.09f, 0.09f, 0.03f, 1f, centered: true), "Iron", Vector3.zero);
                        Part("Tija", keyVis.transform, B(0.04f, 0.03f, 0.28f, 1f), "Iron", new Vector3(0f, 0f, 0.16f));
                        var keyPed = tGo.AddComponent<OssuaryKeyPedestal>();
                        keyPed.gallery = q3Ctrl;
                        keyPed.keyVisual = keyVis;
                        keyPed.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q3_CLAIM":
                    {
                        var lid8 = roots.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "SlabLid_8");
                        var slabClaim = tGo.AddComponent<NinthSlabClaim>();
                        slabClaim.slabLid = lid8;
                        slabClaim.radius = Mathf.Max(2.2f, tr.radius);
                        break;
                    }

                    case "Q4_MET":
                        // Ya cubierto en la posición exacta (82, 0, 150) por WaitingPilgrimNpc
                        break;

                    case "Q4_CLAPPER":
                    {
                        Part("PeanaBadajo", tGo.transform, B(0.52f, 0.44f, 0.52f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.22f, 0f));
                        var clapVis = Part("BadajoBronceMesh", tGo.transform, K.Prism(8, 0.07f, 0.04f, 0.30f, 1f), "Bronze",
                            new Vector3(0f, 0.47f, 0f), new Vector3(84f, 20f, 0f));
                        var clap = tGo.AddComponent<BronzeClapperPickup>();
                        clap.clapperVisual = clapVis;
                        clap.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }

                    case "Q4_REST":
                    {
                        var bell4 = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "BellMesh_Q4_BELL");
                        var vbb = tGo.AddComponent<VoicelessBenchBell>();
                        vbb.pilgrim = waitingPilgrim;
                        vbb.bellMesh = bell4;
                        vbb.radius = Mathf.Max(2.0f, tr.radius);
                        break;
                    }
                }
            }

            // Los 4 saltos opcionales (T1, H1, H2 +80 Ecos, T3 inscripción del trasdós)
            var jumpsRoot = Node("Optional_Jump_Secrets", questsRoot, Vector3.zero).transform;
            foreach (var j in data.jumps)
            {
                Vector3 land = V(j.landing);
                var jGo = Node("JumpSecret_" + j.zone, jumpsRoot, land);
                var sec = jGo.AddComponent<ChapelJumpSecret>();
                sec.radius = 2.0f;
                if (j.zone == "H2")
                {
                    sec.rewardFlag = "JUMP_H2_CLAIMED";
                    sec.echoReward = 80;
                    sec.title = "Ofrenda del arbotante";
                    var tok = Part("ReliquiaEcosH2", jGo.transform, K.Prism(6, 0.18f, 0.04f, 0.34f, 1f), "Gold", new Vector3(0f, 0.15f, 0f));
                    sec.visualToken = tok;
                }
                else if (j.zone == "T3")
                {
                    sec.rewardFlag = "JUMP_T3_READ";
                    sec.title = "Inscripción en el trasdós";
                    sec.message = "«Desde aquí arriba se le oye contar los bancos vacíos, uno por uno, antes de apoyar el yugo».";
                    Part("PlacaTrasdos", jGo.transform, B(0.75f, 0.95f, 0.16f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.48f, 0f));
                }
                else if (j.zone == "T1")
                {
                    sec.rewardFlag = "JUMP_T1_READ";
                    sec.title = "Alféizar del coro";
                    sec.message = "«Cuando el agua cubrió el patio, los novicios dejaron sus sandalias en este pretil».";
                    Part("EstelaAlfeizar", jGo.transform, B(0.65f, 0.72f, 0.18f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.36f, 0f));
                }
                else if (j.zone == "H1")
                {
                    sec.rewardFlag = "JUMP_H1_READ";
                    sec.title = "Marca del fundidor";
                    sec.message = "«Tres muescas cierran la cuarta llamada: Do alto, después del grave».";
                    Part("MarcaBronce", jGo.transform, B(0.55f, 0.62f, 0.16f, 0.6f), "Bronze", new Vector3(0f, 0.31f, 0f));
                }
            }
        }

        // =====================================================================
        // HACES DE LUZ ADITIVOS, PARTÍCULAS Y REVERBERACIÓN ESPACIAL 3D V2
        // =====================================================================

        static void BuildChapelV2VfxAndAudio(P00ArchFile data, ChapelRoots roots)
        {
            var shaftsParent = Node("LightShafts_And_Projections", roots.VfxAudio, Vector3.zero).transform;
            var particlesParent = Node("Atmospheric_Particles", roots.VfxAudio, Vector3.zero).transform;
            var audioParent = Node("Spatial_Audio_And_Reverb", roots.VfxAudio, Vector3.zero).transform;

            Color blueTop = new Color(0.42f, 0.62f, 1.0f), blueBot = new Color(0.24f, 0.42f, 0.92f);
            Color vioTop = new Color(0.82f, 0.28f, 1.0f), vioBot = new Color(0.56f, 0.16f, 0.96f);
            Color vioPatch = new Color(0.76f, 0.24f, 1.0f);

            // Claustro abierto C02 y cripta C00
            TintedLightShaft(shaftsParent, "blue", blueTop, blueBot, new Vector3(108f, -1f, 34f), new Vector3(108f, -10f, 24f), 4.8f, "LightShaftBlue");
            TintedLightShaft(shaftsParent, "blue", blueTop, blueBot, new Vector3(124f, 15.5f, 148f), new Vector3(124f, 0.15f, 140f), 11.5f, "LightShaftBlue");

            // C06: Haces oblicuos en los 2 primeros vitrales (X=154 y X=184); el 3.º (X=214) permanece roto y sin haz
            foreach (float wx in new[] { 154f, 184f })
            {
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(wx, 7.8f, 207.7f), new Vector3(wx, 0.02f, 202.8f), 3.6f, "LightShaftViolet");
                AddFloorLightPatch(shaftsParent, new Vector3(wx, 0.020f, 203.2f), new Vector2(4.2f, 3.2f), "LightPatchViolet", vioPatch);
            }

            // C07: 6 grandes haces catedralicios desde los vitrales 6x22 m hacia la nave del Sacristán Ciego
            foreach (float wz in new[] { 258f, 280f, 302f })
            {
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(100.6f, 19f, wz), new Vector3(118f, 0.02f, wz + 1.2f), 5.4f, "LightShaftViolet");
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(179.4f, 19f, wz), new Vector3(162f, 0.02f, wz + 1.2f), 5.4f, "LightShaftViolet");
                AddFloorLightPatch(shaftsParent, new Vector3(118f, 0.022f, wz + 1.0f), new Vector2(5.2f, 4.2f), "LightPatchViolet", vioPatch);
                AddFloorLightPatch(shaftsParent, new Vector3(162f, 0.022f, wz + 1.0f), new Vector2(5.2f, 4.2f), "LightPatchViolet", vioPatch);
            }

            // Partículas suaves por estrato vertical
            Stardust(particlesParent, new Vector3(108f, -6f, 20f), new Vector3(36f, 8f, 28f), 9f, H(0x8CA2E8), H(0xD8A25E));
            Stardust(particlesParent, new Vector3(126f, -12f, 141f), new Vector3(64f, 8f, 54f), 14f, H(0x78A8F5), H(0xF5B864));
            Stardust(particlesParent, new Vector3(124f, 4f, 144f), new Vector3(72f, 10f, 58f), 16f, H(0x9CB4F5), H(0xB7DDF5));
            Stardust(particlesParent, new Vector3(228f, 4f, 148f), new Vector3(54f, 12f, 54f), 12f, H(0x889CE0), H(0x7EC4FF));
            Stardust(particlesParent, new Vector3(140f, 8f, 280f), new Vector3(64f, 16f, 60f), 20f, H(0xBC82FF), H(0x9466F2));
            Stardust(particlesParent, new Vector3(220f, 34f, 244f), new Vector3(44f, 18f, 44f), 12f, H(0x9CB4F5), H(0xFAD07A));

            // Zonas de reverberación 3D por planta y volumen
            AddReverbZone(audioParent, "Reverb_FosaYOsarioProfundo", new Vector3(160f, -16f, 120f), 30f, 95f, AudioReverbPreset.Cave);
            AddReverbZone(audioParent, "Reverb_CriptaDespertar", new Vector3(108f, -8f, 20f), 18f, 40f, AudioReverbPreset.Cave);
            AddReverbZone(audioParent, "Reverb_ClaustroAbierto", new Vector3(124f, 3f, 144f), 26f, 60f, AudioReverbPreset.Alley);
            AddReverbZone(audioParent, "Reverb_OsarioMonumental", new Vector3(228f, 2f, 148f), 24f, 52f, AudioReverbPreset.Stoneroom);
            AddReverbZone(audioParent, "Reverb_CatedralVioleta", new Vector3(140f, 8f, 280f), 28f, 58f, AudioReverbPreset.Auditorium);
            AddReverbZone(audioParent, "Reverb_CampanarioYMirador", new Vector3(180f, 38f, 270f), 30f, 80f, AudioReverbPreset.Alley);

            foreach (var shPos in new[] { new Vector3(44f, 1.4f, 140f), new Vector3(134f, 1.4f, 230f), new Vector3(200f, 5.4f, 344f) })
            {
                var sfxGo = Node("Audio_Santuario", audioParent, shPos);
                sfxGo.AddComponent<AudioSource>().playOnAwake = false;
                var em = sfxGo.AddComponent<AmbientEmitter>();
                em.kind = LoopSfx.Fire;
                em.volume = 0.35f;
            }
        }

        static void PoseKneelingOrant(GameObject pil)
        {
            var anim = pil.GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = false;
            var clip = pil.GetComponent<ClipRig>();
            if (clip != null) clip.enabled = false;
            var rig = pil.GetComponent<CharacterRig>();
            if (rig == null) return;
            rig.enabled = false;

            if (rig.body != null) rig.body.localPosition += new Vector3(0f, -0.44f, 0f);
            if (rig.torso != null) rig.torso.localRotation = Quaternion.Euler(28f, 0f, 0f);
            if (rig.chest != null) rig.chest.localRotation = Quaternion.Euler(14f, 0f, 0f);
            if (rig.head != null) rig.head.localRotation = Quaternion.Euler(24f, 0f, 0f);
            if (rig.legL != null) rig.legL.localRotation = Quaternion.Euler(-76f, 0f, 0f);
            if (rig.legR != null) rig.legR.localRotation = Quaternion.Euler(-76f, 0f, 0f);
            if (rig.shinL != null) rig.shinL.localRotation = Quaternion.Euler(128f, 0f, 0f);
            if (rig.shinR != null) rig.shinR.localRotation = Quaternion.Euler(128f, 0f, 0f);
            if (rig.armL != null) rig.armL.localRotation = Quaternion.Euler(-48f, 18f, 12f);
            if (rig.armR != null) rig.armR.localRotation = Quaternion.Euler(-48f, -18f, -12f);
            if (rig.forearmL != null) rig.forearmL.localRotation = Quaternion.Euler(-52f, 0f, 0f);
            if (rig.forearmR != null) rig.forearmR.localRotation = Quaternion.Euler(-52f, 0f, 0f);
        }

        static void AddAnchorInscription(GameObject anchorGo, string title, string text, string verb, bool record)
        {
            var ins = anchorGo.AddComponent<Inscription>();
            ins.title = title;
            ins.text = text;
            ins.verb = verb;
            ins.radius = 2.1f;
            ins.record = record;
        }

        static void DecorateAcolyte(Transform acoRoot)
        {
            var rig = acoRoot.GetComponent<CharacterRig>();
            if (rig == null) return;
            if (rig.chest != null)
                Part("DiscoRitual", rig.chest, K.Prism(10, 0.17f, 0.17f, 0.04f, 1f, centered: true), "Bronze",
                     new Vector3(0f, 0.14f, 0.18f), new Vector3(90f, 0f, 0f));
            if (rig.head != null)
            {
                Part("CapuchaVino", rig.head, K.Prism(5, 0.19f, 0.03f, 0.38f, 1f), "P00_WineCloth", new Vector3(0f, 0.04f, -0.02f));
                Part("MascaraTresRanuras", rig.head, B(0.16f, 0.21f, 0.04f, 1f), "Bone", new Vector3(0f, 0.06f, 0.14f));
            }
            if (rig.forearmR != null)
            {
                var censer = Node("Incensario", rig.forearmR, new Vector3(0f, -0.28f, 0.08f)).transform;
                Part("Cadena", censer, B(0.025f, 0.34f, 0.025f, 1f), "Iron", new Vector3(0f, -0.17f, 0f));
                Part("Naveta", censer, K.Prism(8, 0.10f, 0.14f, 0.16f, 1f), "Bronze", new Vector3(0f, -0.42f, 0f));
                Part("Ascua", censer, K.Prism(6, 0.08f, 0f, 0.09f, 1f), "Flame", new Vector3(0f, -0.26f, 0f));
            }
        }

        static GameObject BuildWalkingWickActor(Transform parent, string id, Vector3 pos, float yaw)
        {
            var root = Node(id + "_CAP04_VelaAndante", parent, pos, new Vector3(0f, yaw, 0f));
            var body = Node("CuerpoCera", root.transform, new Vector3(0f, 0.16f, 0f)).transform;
            Part("TroncoCera", body, K.Prism(7, 0.095f, 0.075f, 0.24f, 1.5f), "P00_WaxIvory", Vector3.zero);
            Part("GotaOjo", body, B(0.04f, 0.055f, 0.03f, 1f), "Abyss", new Vector3(0f, 0.15f, 0.082f));

            var legL = Node("PataIzq", root.transform, new Vector3(-0.045f, 0.16f, 0f)).transform;
            Part("Tibia", legL, B(0.024f, 0.16f, 0.024f, 1f), "Bronze", new Vector3(0f, -0.08f, 0f));
            Part("Dedos", legL, B(0.045f, 0.02f, 0.07f, 1f), "Bronze", new Vector3(0f, -0.155f, 0.02f));

            var legR = Node("PataDer", root.transform, new Vector3(0.045f, 0.16f, 0f)).transform;
            Part("Tibia", legR, B(0.024f, 0.16f, 0.024f, 1f), "Bronze", new Vector3(0f, -0.08f, 0f));
            Part("Dedos", legR, B(0.045f, 0.02f, 0.07f, 1f), "Bronze", new Vector3(0f, -0.155f, 0.02f));

            var flame = Node("LlamaAzul", body, new Vector3(0f, 0.25f, 0f)).transform;
            Part("Nucleo", flame, K.Prism(4, 0.048f, 0f, 0.13f, 1f), "P00_BlueFlame", Vector3.zero);
            var halo = Node("HaloAzul", flame, new Vector3(0f, 0.05f, 0f));
            halo.transform.localScale = Vector3.one * 0.45f;
            halo.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = halo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M("GlowBlueWick");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var ww = root.AddComponent<WalkingWick>();
            ww.body = body;
            ww.legL = legL;
            ww.legR = legR;
            ww.flame = flame;
            return root;
        }

        static void TintedLightShaft(Transform parent, string colorKey, Color topCol, Color bottomCol,
                                     Vector3 from, Vector3 to, float width, string mat)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 1e-3f) return;
            dir /= len;
            Vector3 side = Vector3.Cross(dir, Vector3.forward).sqrMagnitude > 0.01f
                ? Vector3.Cross(dir, Vector3.forward).normalized
                : Vector3.right;
            Mesh quad = K.TintedShaftQuad(colorKey, topCol, bottomCol);
            for (int k = 0; k < 2; k++)
            {
                Vector3 normal = k == 0 ? Vector3.Cross(side, dir).normalized : side;
                var go = Node("Haz_" + colorKey, parent, from);
                go.transform.rotation = Quaternion.LookRotation(normal, -dir);
                go.transform.localScale = new Vector3(width, len, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = K.M(mat);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        static void AddFloorLightPatch(Transform parent, Vector3 pos, Vector2 size, string matName, Color tint)
        {
            var mb = new WorldMeshBuilder();
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            mb.AddQuad(new Vector3(-hx, 0f, -hz), new Vector3(-hx, 0f, hz),
                       new Vector3(hx, 0f, hz), new Vector3(hx, 0f, -hz),
                       Vector3.up, 1f, Vector2.zero, Vector2.one);
            var raw = mb.ToMesh(Vector3.zero);
            var cols = new Color[raw.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = tint;
            raw.colors = cols;
            var mesh = K.SaveCustomMesh("P00V2", $"patch_{pos.x:0}_{pos.z:0}", raw);
            Part("ProyeccionVitral", parent, mesh, matName, pos);
        }

        static void AddReverbZone(Transform parent, string name, Vector3 pos, float minD, float maxD, AudioReverbPreset preset)
        {
            var go = Node(name, parent, pos);
            var rz = go.AddComponent<AudioReverbZone>();
            rz.minDistance = minD;
            rz.maxDistance = maxD;
            rz.reverbPreset = preset;
        }
    }
}
