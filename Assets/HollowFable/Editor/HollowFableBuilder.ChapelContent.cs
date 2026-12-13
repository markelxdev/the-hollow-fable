using System.Collections.Generic;
using System.Linq;
using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Fases 2 (iluminación URP) y 3 (vestido ambiental, las 116 piezas del JSON, los 5 cierres animados,
    /// las 17 anclas interactivas, los 6 spawns seguros, los 12 actores canónicos CAP01–CAP06 y B01,
    /// haces de luz aditivos, partículas y paisaje sonoro 3D) de P00 — La Capilla del Silencio.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        // --------------------------------------------------- iluminación URP por recinto (<= 4 luces/malla)

        static void BuildChapelMasterLighting(P00ArchFile data, ChapelRoots roots)
        {
            var lp = Node("Zone_Lights", roots.Lighting, Vector3.zero).transform;

            Light AddLight(string name, Vector3 pos, int hexColor, float range, float intensity, float flicker = 0f, string haloMat = null, float haloSize = 0f)
            {
                var go = Node(name, lp, pos);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = H(hexColor);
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

            // C00 Cripta del despertar (gris verdoso húmedo, 2 charcos cálidos en sarcófago, foco guía azul en arco N)
            AddLight("L_C00_CandlesW", new Vector3(57.7f, -3.1f, 12.0f), 0xF29B44, 5.5f, 1.85f, 0.10f);
            AddLight("L_C00_CandlesE", new Vector3(62.3f, -3.1f, 12.0f), 0xF29B44, 5.5f, 1.85f, 0.10f);
            AddLight("L_C00_ArchNorth", new Vector3(60.0f, -0.7f, 25.2f), 0x567EEB, 10.8f, 2.20f);

            // C01 Umbral de las raíces (escudo lateral y ascenso azul hacia el claustro)
            AddLight("L_C01_Shield", new Vector3(64.3f, -1.6f, 34.0f), 0x6F92F5, 6.4f, 1.45f);
            AddLight("L_C01_RampNorth", new Vector3(60.0f, 1.1f, 41.2f), 0x5274E2, 10.2f, 2.00f);

            // C02 Claustro inundado (azul noche sobre el estanque, vela cálida de la polilla y epitafio)
            AddLight("L_C02_MothCandle", new Vector3(47.0f, 1.0f, 52.0f), 0xF29C44, 5.4f, 1.70f, 0.10f);
            AddLight("L_C02_PoolMoon", new Vector3(60.0f, 3.6f, 58.0f), 0x5C7CE6, 15.0f, 2.10f);
            AddLight("L_C02_Epitaph", new Vector3(74.2f, 1.8f, 64.0f), 0x6A8AF0, 6.8f, 1.35f);

            // C-S1 Santuario del Claustro (monolito ámbar dominante + contraste frío en reja norte)
            AddLight("L_CS1_Monolith", new Vector3(26.0f, 1.9f, 56.0f), 0xF7A03E, 11.2f, 3.10f, 0.08f, "GlowAmberSoft", 2.4f);
            AddLight("L_CS1_ShortcutGate", new Vector3(26.0f, 2.2f, 62.2f), 0x4E6CD4, 5.6f, 1.25f);

            // C03 Osario (azul frío de cripta, bronce cálido en campana menor, atril y anticipo violeta al norte)
            AddLight("L_C03_MinorBell", new Vector3(50.0f, 2.4f, 86.0f), 0xF09B46, 7.6f, 2.10f, 0.06f);
            AddLight("L_C03_NaveCool", new Vector3(60.0f, 4.5f, 91.0f), 0x526ED4, 15.2f, 2.15f);
            AddLight("L_C03_Lectern", new Vector3(72.0f, 1.9f, 100.0f), 0xF09B46, 6.4f, 1.65f, 0.08f);
            AddLight("L_C03_NorthGateViolet", new Vector3(60.0f, 2.6f, 103.6f), 0x8A3FF5, 6.5f, 1.75f);

            // C04 Sacristía del atajo (mesa cálida + luz fría azul subiendo por la escalera E05)
            AddLight("L_C04_Table", new Vector3(22.0f, 4.5f, 94.0f), 0xF49E44, 7.6f, 2.25f, 0.10f);
            AddLight("L_C04_LeverStair", new Vector3(26.0f, 4.8f, 85.8f), 0x6E86E6, 7.4f, 1.65f);

            // C05 Nicho de los Párpados (luz oblicua violácea sobre el Sepulcro + acentos cálidos en velas)
            AddLight("L_C05_Oblique", new Vector3(96.5f, 3.4f, 91.0f), 0x8668EE, 11.2f, 2.25f);
            AddLight("L_C05_CandlesS", new Vector3(94.0f, 1.0f, 84.5f), 0xF09842, 5.4f, 1.45f, 0.10f);
            AddLight("L_C05_RewardN", new Vector3(101.0f, 1.3f, 95.8f), 0xF5A84A, 5.4f, 1.65f, 0.08f);

            // C06 Corredor violeta (intenso baño amatista de los 2 vitrales occidentales + relieve norte)
            AddLight("L_C06_Vitral1", new Vector3(53.2f, 3.4f, 112.0f), 0x9C44FF, 7.8f, 2.75f);
            AddLight("L_C06_Vitral2", new Vector3(53.2f, 3.4f, 120.0f), 0x9C44FF, 8.2f, 2.75f);
            AddLight("L_C06_Relief", new Vector3(64.2f, 2.4f, 121.2f), 0x9A78EE, 6.4f, 1.55f);

            // C-S2 Antesala (separación neta entre monolito ámbar al oeste y arco de niebla violeta al norte)
            AddLight("L_CS2_Monolith", new Vector3(56.8f, 1.9f, 134.0f), 0xF7A03E, 9.6f, 2.95f, 0.08f, "GlowAmberSoft", 2.3f);
            AddLight("L_CS2_FogViolet", new Vector3(60.0f, 2.6f, 141.6f), 0x943CFF, 7.6f, 2.25f);

            // C07 Catedral violeta (4 grandes focos estratégicos para garantizar <= 4 luces por losa en toda la nave 42×38 m)
            AddLight("L_C07_WestVitrales", new Vector3(44.0f, 6.2f, 161.0f), 0x9642FF, 16.0f, 2.75f);
            AddLight("L_C07_EastVitrales", new Vector3(76.0f, 6.2f, 161.0f), 0x9642FF, 16.0f, 2.75f);
            AddLight("L_C07_SacristanFocus", new Vector3(60.0f, 6.8f, 170.0f), 0xAA80FF, 17.5f, 2.85f);
            AddLight("L_C07_SouthEntry", new Vector3(60.0f, 5.4f, 149.0f), 0x745CEB, 14.0f, 2.15f);

            // C08 Altar funerario (retorno dorado sobre la campana final y los frescos partidos)
            AddLight("L_C08_AltarGold", new Vector3(60.0f, 3.6f, 189.6f), 0xF5AD4E, 10.6f, 2.85f, 0.06f);
            AddLight("L_C08_CandlesW", new Vector3(53.5f, 2.2f, 190.0f), 0xF09842, 4.8f, 1.55f, 0.10f);
            AddLight("L_C08_CandlesE", new Vector3(66.5f, 2.2f, 190.0f), 0xF09842, 4.8f, 1.55f, 0.10f);

            // C-S3 Sacristía final (refugio cálido post-jefe)
            AddLight("L_CS3_Monolith", new Vector3(94.0f, 2.9f, 187.0f), 0xF7A03E, 10.8f, 3.05f, 0.08f, "GlowAmberSoft", 2.4f);

            // C09 Primer marco (óleo dorado frente a piedra azul-grisácea)
            AddLight("L_C09_OilGlow", new Vector3(60.0f, 3.6f, 208.6f), 0xFAB656, 9.6f, 2.95f, 0.05f);
            AddLight("L_C09_ChamberCool", new Vector3(60.0f, 4.3f, 201.0f), 0x5C72CE, 7.6f, 1.45f);
        }

        // --------------------------------------------------- las 116 piezas del JSON + agua del claustro

        static void BuildChapelMasterPropsAndWater(P00ArchFile data, ChapelRoots roots)
        {
            var colParent = Node("Col_Props", roots.Colliders, Vector3.zero).transform;
            var zoneGroups = new Dictionary<string, Transform>();
            foreach (var r in data.rooms)
                zoneGroups[r.id] = Node("Props_" + r.id, roots.Props, Vector3.zero).transform;

            foreach (var obj in data.objects)
            {
                Transform parent = zoneGroups.TryGetValue(obj.zone, out var zg) ? zg : roots.Props;
                Vector3 basePos = V(obj.position);
                Vector3 sz = V(obj.size); // [ancho X, alto Y, profundidad Z]
                Quaternion rot = Quaternion.Euler(0f, obj.yaw, 0f);

                // Colisionador bloqueante simple en 05_Colliders si la tabla A22–A24 marca blocking = true
                // (excepto FRAME_MESH y LEVER_PLINTH/LECTERN/TABLETS cuyos componentes interactivos gestionamos sin obstruir alcance)
                if (obj.blocking)
                {
                    AddStaticBoxCollider(colParent, "Col_Obj_" + obj.id,
                        basePos + Vector3.up * (sz.y * 0.5f), sz, rot);
                }

                var go = Node(obj.id, parent, basePos, new Vector3(0f, obj.yaw, 0f));
                BuildBespokeChapelProp(obj, go.transform, sz, roots);
            }
        }

        static void BuildBespokeChapelProp(P00Object obj, Transform t, Vector3 sz, ChapelRoots roots)
        {
            switch (obj.kind)
            {
                case "sarcophagus":
                {
                    // SARC_C00 (1,65 × 1,15 × 3,10 m): zócalo escalonado, arca de piedra húmeda con paneles y tapa prismática desplazada
                    Part("Zocalo", t, B(sz.x * 1.06f, 0.22f, sz.z * 1.04f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.11f, 0f));
                    Part("Arca", t, B(sz.x * 0.92f, sz.y * 0.64f, sz.z * 0.94f, 0.5f), "P00_StoneWet", new Vector3(0f, 0.22f + sz.y * 0.32f, 0f));
                    Part("Cornisa", t, B(sz.x * 0.98f, 0.10f, sz.z * 0.98f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.22f + sz.y * 0.64f, 0f));
                    // Tapa biselada ligeramente entreabierta (como C00-C01_Cripta_y_Umbral.jpg)
                    Part("TapaBase", t, B(sz.x * 0.95f, 0.12f, sz.z * 0.96f, 0.5f), "P00_StoneWet", new Vector3(0.05f, sz.y - 0.17f, 0.02f), new Vector3(0f, 2.5f, 0f));
                    Part("TapaCresta", t, B(sz.x * 0.62f, 0.14f, sz.z * 0.84f, 0.5f), "P00_StoneTrim", new Vector3(0.05f, sz.y - 0.06f, 0.02f), new Vector3(0f, 2.5f, 0f));
                    break;
                }

                case "tablet":
                {
                    // GRAVE_STONE (C00) y EPITAPH (C02): estela funeraria tallada con basa y remate arqueado
                    Part("Basa", t, B(sz.x * 1.08f, 0.18f, sz.z * 1.18f, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.09f, 0f));
                    Part("Estela", t, B(sz.x * 0.90f, sz.y - 0.28f, sz.z * 0.85f, 0.5f), "P00_StoneCold", new Vector3(0f, 0.18f + (sz.y - 0.28f) * 0.5f, 0f));
                    Part("Remate", t, B(sz.x * 0.72f, 0.14f, sz.z * 0.88f, 0.6f), "P00_StoneTrim", new Vector3(0f, sz.y - 0.05f, 0f));
                    break;
                }

                case "broken_wood":
                {
                    // PRACTICE_WOOD (C00): bastidor de madera astillada de práctica (no da Ecos)
                    Part("Base", t, B(sz.x * 0.9f, 0.10f, sz.z * 0.9f, 1f), "WoodDark", new Vector3(0f, 0.05f, 0f));
                    Part("PosteIzq", t, B(0.14f, sz.y, 0.14f, 1f), "WoodDark", new Vector3(-sz.x * 0.32f, sz.y * 0.5f, 0f), new Vector3(0f, 0f, 6f));
                    Part("PosteDer", t, B(0.14f, sz.y * 0.78f, 0.14f, 1f), "WoodDark", new Vector3(sz.x * 0.32f, sz.y * 0.39f, 0f), new Vector3(4f, 0f, -9f));
                    Part("Tablon1", t, B(sz.x * 0.95f, 0.16f, 0.08f, 1f), "Wood", new Vector3(0f, sz.y * 0.62f, 0.06f), new Vector3(0f, 0f, -5f));
                    Part("TablonRoto", t, B(sz.x * 0.55f, 0.14f, 0.08f, 1f), "Wood", new Vector3(-0.18f, 0.18f, 0.20f), new Vector3(68f, 18f, 12f));
                    break;
                }

                case "candle":
                {
                    // Agrupación natural de 2–3 cirios de cera marfil con pabilo, llama geométrica y halo GlowFire (cero coste de Point Light extra)
                    BuildCandleCluster(t, sz.x, sz.y, obj.id.GetHashCode());
                    break;
                }

                case "inert_corpse":
                {
                    // SHIELD_CORPSE (C01): viajero caído con hábito oscuro y armadura deslustrada apoyado en tierra (no emboscada)
                    Part("Tunica", t, B(0.56f, 0.22f, 1.15f, 1f), "ClothRag", new Vector3(0f, 0.11f, -0.15f), new Vector3(0f, 14f, 0f));
                    Part("Torso", t, B(0.48f, 0.28f, 0.58f, 1f), "IronDark", new Vector3(-0.04f, 0.16f, 0.42f), new Vector3(-8f, 10f, 12f));
                    Part("Casco", t, K.Prism(6, 0.15f, 0.12f, 0.26f, 1f), "IronDark", new Vector3(-0.08f, 0.04f, 0.82f), new Vector3(76f, 22f, 0f));
                    Part("Brazo", t, B(0.14f, 0.14f, 0.55f, 1f), "ClothRag", new Vector3(-0.34f, 0.08f, 0.35f), new Vector3(0f, -28f, 0f));
                    break;
                }

                case "faceted_root":
                {
                    // ROOT_L / ROOT_R (C01) y ROOT_OVERHEAD (C02: gran árbol/raíz retorcida monumental sobre el claustro como en C02_Claustro.jpg)
                    if (obj.id == "ROOT_OVERHEAD")
                    {
                        var tree = Node("RaicesMonumentales", t, new Vector3(0f, -4.7f, 4.4f)).transform;
                        // Tronco central trenzado de raíces nudosas tras el estanque (fuera de paso en Z~68.4)
                        BuildCurvedRootLimb(tree, "TroncoOeste", new[]
                        {
                            new Vector3(-1.8f, 0.0f, 0.4f), new Vector3(-1.3f, 1.8f, 0.1f),
                            new Vector3(-0.7f, 3.5f, -0.3f), new Vector3(-1.2f, 5.0f, -0.8f),
                        }, 0.92f, 0.48f);
                        BuildCurvedRootLimb(tree, "TroncoEste", new[]
                        {
                            new Vector3(1.8f, 0.0f, 0.4f), new Vector3(1.2f, 1.7f, 0.0f),
                            new Vector3(0.6f, 3.4f, -0.2f), new Vector3(1.1f, 5.0f, -0.7f),
                        }, 0.96f, 0.50f);
                        BuildCurvedRootLimb(tree, "TroncoCentral", new[]
                        {
                            new Vector3(0.0f, 0.0f, 0.6f), new Vector3(-0.2f, 2.0f, 0.2f),
                            new Vector3(0.15f, 3.9f, -0.2f), new Vector3(0.0f, 5.6f, -0.6f),
                        }, 0.85f, 0.42f);

                        // Grandes ramas-raíz arqueadas que abrazan las cornisas de las galerías y se recortan contra el cielo cobalto
                        BuildCurvedRootLimb(tree, "ArcoOesteMayor", new[]
                        {
                            new Vector3(-1.1f, 4.7f, -0.7f), new Vector3(-3.6f, 5.8f, -1.6f),
                            new Vector3(-6.8f, 6.2f, -2.8f), new Vector3(-10.4f, 5.1f, -4.2f),
                        }, 0.48f, 0.14f);
                        BuildCurvedRootLimb(tree, "ArcoEsteMayor", new[]
                        {
                            new Vector3(1.1f, 4.7f, -0.7f), new Vector3(3.7f, 5.9f, -1.5f),
                            new Vector3(6.9f, 6.3f, -2.7f), new Vector3(10.5f, 5.1f, -4.0f),
                        }, 0.48f, 0.14f);
                        BuildCurvedRootLimb(tree, "RamaAltaIzq", new[]
                        {
                            new Vector3(-0.6f, 5.1f, -0.6f), new Vector3(-2.2f, 6.9f, -1.3f),
                            new Vector3(-4.4f, 8.2f, -2.0f), new Vector3(-6.2f, 8.9f, -2.5f),
                        }, 0.36f, 0.10f);
                        BuildCurvedRootLimb(tree, "RamaAltaDer", new[]
                        {
                            new Vector3(0.6f, 5.1f, -0.6f), new Vector3(2.3f, 7.0f, -1.2f),
                            new Vector3(4.3f, 8.3f, -1.9f), new Vector3(6.0f, 9.0f, -2.4f),
                        }, 0.36f, 0.10f);
                        // Contrafuertes de raíz baja junto al muro norte
                        BuildCurvedRootLimb(tree, "RaizSueloIzq", new[]
                        {
                            new Vector3(-1.6f, 1.1f, 0.3f), new Vector3(-3.1f, 0.4f, -0.4f), new Vector3(-4.6f, 0.0f, -1.1f),
                        }, 0.38f, 0.12f);
                        BuildCurvedRootLimb(tree, "RaizSueloDer", new[]
                        {
                            new Vector3(1.6f, 1.1f, 0.3f), new Vector3(3.1f, 0.4f, -0.4f), new Vector3(4.6f, 0.0f, -1.1f),
                        }, 0.38f, 0.12f);
                    }
                    else
                    {
                        float sgn = obj.id.EndsWith("L") ? -1f : 1f;
                        BuildCurvedRootLimb(t, "RaizCurva1", new[]
                        {
                            new Vector3(0f, 0f, -0.2f), new Vector3(sgn * 0.22f, sz.y * 0.48f, 0.05f), new Vector3(sgn * 0.55f, sz.y * 1.05f, 0.25f),
                        }, sz.x * 0.48f, sz.x * 0.20f);
                        BuildCurvedRootLimb(t, "RaizCurva2", new[]
                        {
                            new Vector3(0f, 0f, 0.35f), new Vector3(sgn * 0.15f, sz.y * 0.42f, 0.45f), new Vector3(sgn * 0.40f, sz.y * 0.88f, 0.20f),
                        }, sz.x * 0.34f, sz.x * 0.14f);
                    }
                    break;
                }

                case "shallow_water":
                {
                    // WATER_BASIN (C02): base [60, -0.15, 57], tamaño [14, 0.15, 18]
                    // Fondo visible a Y = -0,15 m, bordillo perimetral tallado (+0,03 m sin atascar) y lámina de agua a Y = +0,015 m
                    var basinMb = new WorldMeshBuilder();
                    float hx = sz.x * 0.5f, hz = sz.z * 0.5f;
                    // Solera sumergida
                    basinMb.AddWorldBox(new Vector3(-hx, -0.25f, -hz), new Vector3(hx, 0f, hz), FloorUvPerMeter, bottom: false);
                    // Paredes interiores del cuenco (de 0 a +0,15 local = Y -0,15 a Y 0,00 global)
                    const float curb = 0.28f;
                    basinMb.AddWorldBox(new Vector3(-hx - curb, 0f, -hz - curb), new Vector3(hx + curb, sz.y + 0.02f, -hz), TrimUvPerMeter);
                    basinMb.AddWorldBox(new Vector3(-hx - curb, 0f, hz), new Vector3(hx + curb, sz.y + 0.02f, hz + curb), TrimUvPerMeter);
                    basinMb.AddWorldBox(new Vector3(-hx - curb, 0f, -hz), new Vector3(-hx, sz.y + 0.02f, hz), TrimUvPerMeter);
                    basinMb.AddWorldBox(new Vector3(hx, 0f, -hz), new Vector3(hx + curb, sz.y + 0.02f, hz), TrimUvPerMeter);
                    var basinMesh = K.SaveCustomMesh("P00", "c02_water_basin", basinMb.ToMesh(Vector3.zero));
                    Part("CuencoPiedra", t, basinMesh, "P00_WaterBasinFloor", Vector3.zero);

                    // Superficie de agua en Y = +0,015 global (= local y = sz.y + 0.015f = 0.165f)
                    var waterMb = new WorldMeshBuilder();
                    float wy = sz.y + 0.015f;
                    waterMb.AddQuad(new Vector3(-hx, wy, -hz), new Vector3(-hx, wy, hz),
                                    new Vector3(hx, wy, hz), new Vector3(hx, wy, -hz),
                                    Vector3.up, 0.25f, Vector2.zero, Vector2.one);
                    var waterMesh = K.SaveCustomMesh("P00", "c02_water_surface", waterMb.ToMesh(Vector3.zero));
                    var waterGo = Part("SuperficieAgua", t, waterMesh, "P00_CloisterWater", Vector3.zero);
                    var cw = waterGo.AddComponent<CloisterWater>();
                    cw.waterRenderer = waterGo.GetComponent<Renderer>();
                    break;
                }

                case "arcade_pier":
                case "pier":
                {
                    // Pilares arquitectónicos con basa escalonada, fuste limpio y capitel moldurado (dorado prominente en C07 como C07_Catedral.jpg)
                    bool goldTrim = obj.zone == "C07";
                    string trimMat = goldTrim ? "P00_StoneTrimGold" : "P00_StoneTrim";
                    string accentMat = goldTrim ? "Gold" : "P00_StoneTrim";
                    string shaftMat = WallMatForZone(obj.zone);
                    float baseH = goldTrim ? 0.78f : Mathf.Min(0.55f, sz.y * 0.10f);
                    float capH = goldTrim ? 0.72f : Mathf.Min(0.50f, sz.y * 0.09f);
                    Part("Basa1", t, B(sz.x * 1.34f, baseH * 0.50f, sz.z * 1.34f, 0.5f), trimMat, new Vector3(0f, baseH * 0.25f, 0f));
                    Part("Basa2", t, B(sz.x * 1.18f, baseH * 0.36f, sz.z * 1.18f, 0.5f), accentMat, new Vector3(0f, baseH * 0.68f, 0f));
                    Part("ToroInf", t, B(sz.x * 1.08f, baseH * 0.16f, sz.z * 1.08f, 0.5f), trimMat, new Vector3(0f, baseH * 0.92f, 0f));
                    float shaftH = sz.y - baseH - capH;
                    Part("Fuste", t, B(sz.x, shaftH, sz.z, 0.35f), shaftMat, new Vector3(0f, baseH + shaftH * 0.5f, 0f));
                    Part("Collarino", t, B(sz.x * 1.16f, capH * 0.32f, sz.z * 1.16f, 0.5f), accentMat, new Vector3(0f, sz.y - capH * 0.84f, 0f));
                    Part("Capitel", t, B(sz.x * 1.34f, capH * 0.68f, sz.z * 1.34f, 0.5f), trimMat, new Vector3(0f, sz.y - capH * 0.34f, 0f));
                    break;
                }

                case "sanctuary_plinth":
                {
                    // SANT_C_01..03_BASE (2,4 × 0,35 × 2,4 m): altar escalonado de tres peldaños + corona abundante de velas votivas (como C-S1/S2/S3.jpg)
                    Part("Grada1", t, B(sz.x, sz.y * 0.38f, sz.z, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.19f, 0f));
                    Part("Grada2", t, B(sz.x * 0.76f, sz.y * 0.34f, sz.z * 0.76f, 0.5f), "P00_StoneWarm", new Vector3(0f, sz.y * 0.55f, 0f));
                    Part("Ara", t, B(sz.x * 0.52f, sz.y * 0.34f, sz.z * 0.52f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.89f, 0f));
                    // Racimos de velas sobre los escalones del plinto
                    Vector3[] ringOffsets =
                    {
                        new Vector3(-0.98f, sz.y * 0.38f, -0.82f), new Vector3(0.96f, sz.y * 0.38f, -0.85f),
                        new Vector3(-1.02f, sz.y * 0.38f, 0.78f),  new Vector3(1.00f, sz.y * 0.38f, 0.80f),
                        new Vector3(-0.68f, sz.y * 0.72f, -0.58f), new Vector3(0.70f, sz.y * 0.72f, -0.56f),
                    };
                    for (int ci = 0; ci < ringOffsets.Length; ci++)
                    {
                        var cNode = Node("VelaPlinto" + ci, t, ringOffsets[ci]).transform;
                        BuildCandleCluster(cNode, 0.16f, 0.36f + (ci % 3) * 0.08f, ci * 31 + 7);
                    }
                    break;
                }

                case "amber_monolith":
                {
                    // SANT_C_01..03_FLAME (0,9 × 2,4 × 0,9 m): obelisco piramidal luminoso de ámbar (idéntico a C-S1/S2/S3.jpg)
                    Part("FusteObelisco", t, K.Prism(4, sz.x * 0.52f, sz.x * 0.24f, sz.y * 0.78f, 0.5f), "P00_AmberCrystal",
                         Vector3.zero, new Vector3(0f, 45f, 0f));
                    Part("Piramidion", t, K.Prism(4, sz.x * 0.24f, 0f, sz.y * 0.24f, 0.5f), "P00_AmberCrystal",
                         new Vector3(0f, sz.y * 0.78f, 0f), new Vector3(0f, 45f, 0f));
                    break;
                }

                case "bell_support":
                {
                    if (obj.zone == "C08")
                    {
                        // FINAL_BELL_FRAME (C08): ara central de piedra labrada sobre grada escalonada + pequeño caballete de hierro forjado encima (como C08_Altar.jpg)
                        Part("GradaAltar1", t, B(3.8f, 0.18f, 2.3f, 0.5f), "P00_StoneTrim", new Vector3(0f, 0.09f, 0f));
                        Part("GradaAltar2", t, B(3.2f, 0.18f, 1.9f, 0.5f), "P00_StoneWarm", new Vector3(0f, 0.27f, 0f));
                        Part("MensaPiedra", t, B(2.45f, 0.78f, 1.25f, 0.5f), "P00_StoneWet", new Vector3(0f, 0.75f, 0f));
                        Part("TablaAltar", t, B(2.62f, 0.12f, 1.38f, 0.5f), "P00_StoneTrim", new Vector3(0f, 1.20f, 0f));
                        // Pequeño caballete de hierro forjado para la campana funeraria sobre la mesa del altar
                        Part("PosteIzq", t, B(0.08f, 1.15f, 0.08f, 1f), "IronDark", new Vector3(-0.48f, 1.82f, 0f));
                        Part("PosteDer", t, B(0.08f, 1.15f, 0.08f, 1f), "IronDark", new Vector3(0.48f, 1.82f, 0f));
                        Part("Yugo", t, B(1.16f, 0.09f, 0.10f, 1f), "IronDark", new Vector3(0f, 2.38f, 0f));
                        var cL = Node("VelasAraIzq", t, new Vector3(-0.98f, 1.26f, 0.10f)).transform;
                        var cR = Node("VelasAraDer", t, new Vector3(0.98f, 1.26f, 0.10f)).transform;
                        BuildCandleCluster(cL, 0.16f, 0.36f, 801);
                        BuildCandleCluster(cR, 0.16f, 0.38f, 802);
                    }
                    else
                    {
                        // BELL_MINOR_FRAME (C03): pórtico alto de hierro y madera para la campana menor del Osario
                        float postW = 0.14f;
                        Part("PosteIzq", t, B(postW, sz.y, postW, 1f), "IronDark", new Vector3(-sz.x * 0.44f, sz.y * 0.5f, 0f));
                        Part("PosteDer", t, B(postW, sz.y, postW, 1f), "IronDark", new Vector3(sz.x * 0.44f, sz.y * 0.5f, 0f));
                        Part("Yugo", t, B(sz.x * 1.08f, 0.16f, 0.18f, 1f), "WoodDark", new Vector3(0f, sz.y - 0.08f, 0f));
                        Part("ZapataIzq", t, B(0.45f, 0.12f, 0.55f, 1f), "IronDark", new Vector3(-sz.x * 0.44f, 0.06f, 0f));
                        Part("ZapataDer", t, B(0.45f, 0.12f, 0.55f, 1f), "IronDark", new Vector3(sz.x * 0.44f, 0.06f, 0f));
                        Part("TiranteIzq", t, B(0.10f, 0.65f, 0.10f, 1f), "IronDark", new Vector3(-sz.x * 0.30f, sz.y - 0.34f, 0f), new Vector3(0f, 0f, -42f));
                        Part("TiranteDer", t, B(0.10f, 0.65f, 0.10f, 1f), "IronDark", new Vector3(sz.x * 0.30f, sz.y - 0.34f, 0f), new Vector3(0f, 0f, 42f));
                    }
                    break;
                }

                case "bronze_bell":
                {
                    // BELL_MINOR (C03) y FINAL_BELL_MESH (C08): campana de bronce bruñido perfilada (en C08 cuelga sobre la mensa del altar)
                    float scale = obj.zone == "C08" ? 0.56f : 1.0f;
                    float yOff = obj.zone == "C08" ? 0.12f : 0f;
                    float rMouth = sz.x * 0.50f * scale;
                    float bh = sz.y * scale;
                    Part("Falda", t, K.Prism(12, rMouth, rMouth * 0.66f, bh * 0.34f, 1f), "Gold", new Vector3(0f, yOff, 0f));
                    Part("Cuerpo", t, K.Prism(12, rMouth * 0.66f, rMouth * 0.46f, bh * 0.48f, 1f), "Bronze", new Vector3(0f, yOff + bh * 0.34f, 0f));
                    Part("Hombro", t, K.Prism(10, rMouth * 0.46f, rMouth * 0.22f, bh * 0.18f, 1f), "Bronze", new Vector3(0f, yOff + bh * 0.82f, 0f));
                    Part("Asa", t, B(rMouth * 0.36f, 0.14f * scale, 0.10f * scale, 1f), "IronDark", new Vector3(0f, yOff + bh + 0.05f * scale, 0f));
                    Part("Badajo", t, K.Prism(8, 0.08f * scale, 0.04f * scale, bh * 0.42f, 1f), "IronDark", new Vector3(0f, yOff - 0.10f * scale, 0f));
                    if (obj.zone == "C03")
                        Part("Cuerda", t, B(0.035f, 1.85f, 0.035f, 1f), "Bone", new Vector3(-rMouth * 0.7f, -0.65f, 0f));
                    break;
                }

                case "lectern":
                {
                    // LECTERN (C03): atril de madera oscura con códice abierto
                    Part("Basa", t, B(0.62f, 0.12f, 0.52f, 1f), "WoodDark", new Vector3(0f, 0.06f, 0f));
                    Part("Columna", t, K.Prism(6, 0.14f, 0.11f, sz.y - 0.22f, 1f), "WoodDark", new Vector3(0f, 0.12f, 0f));
                    Part("ril", t, B(sz.x * 0.85f, 0.06f, sz.z * 0.85f, 1f), "Wood", new Vector3(0f, sz.y - 0.08f, 0f), new Vector3(-22f, 0f, 0f));
                    Part("Codice", t, B(0.52f, 0.05f, 0.36f, 1f), "Bone", new Vector3(0f, sz.y - 0.03f, 0.02f), new Vector3(-22f, 0f, 0f));
                    break;
                }

                case "wall_niche":
                {
                    // 24 hornacinas arqueadas del Osario (C03) con cráneos tridimensionales de hueso pálido muy legibles (como C03_Osario.jpg)
                    bool west = obj.id.Contains("_W_");
                    float dir = west ? 1f : -1f;
                    float spanZ = sz.z * 1.42f;
                    Part("MarcoNicho", t, B(sz.x, sz.y + 0.12f, spanZ + 0.16f, 0.6f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.5f, 0f));
                    Part("HuecoOsario", t, B(0.04f, sz.y - 0.02f, spanZ - 0.04f, 1f / spanZ), "P00_OssuaryNiche",
                         new Vector3(dir * (sz.x * 0.5f + 0.02f), sz.y * 0.5f, 0f));
                    Part("Repisa", t, B(sz.x + 0.14f, 0.10f, spanZ + 0.22f, 0.6f), "P00_StoneTrim", new Vector3(dir * 0.04f, 0.04f, 0f));
                    // Tres cráneos tridimensionales sobre la repisa delante del fondo oscuro
                    foreach (float kz in new[] { -spanZ * 0.28f, 0f, spanZ * 0.28f })
                    {
                        float kx = dir * (sz.x * 0.5f + 0.11f);
                        Part("Craneo", t, K.Prism(7, 0.115f, 0.095f, 0.19f, 1f), "Bone",
                             new Vector3(kx, 0.10f, kz), new Vector3(0f, west ? 90f : -90f, 0f));
                        Part("Cuencas", t, B(0.03f, 0.04f, 0.11f, 1f), "Abyss", new Vector3(kx + dir * 0.09f, 0.19f, kz));
                    }
                    break;
                }

                case "lever":
                {
                    // LEVER_PLINTH (C04): zócalo de piedra + caja semicircular de engranaje de hierro (como C04_Sacristia.jpg; el brazo móvil lo añade FlagSwitch)
                    Part("ZocaloPalanca", t, B(sz.x, 0.32f, sz.z, 0.6f), "P00_StoneTrim", new Vector3(0f, 0.16f, 0f));
                    Part("TamborHierro", t, K.Prism(8, 0.36f, 0.36f, 0.34f, 1f, centered: true), "IronDark",
                         new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, 90f));
                    break;
                }

                case "wood_table":
                {
                    // TABLE (C04): mesa austera de sacristía con velas encima (como C04_Sacristia.jpg)
                    Part("Tablero", t, B(sz.x, 0.11f, sz.z, 0.6f), "Wood", new Vector3(0f, sz.y - 0.055f, 0f));
                    foreach (float lx in new[] { -sz.x * 0.38f, sz.x * 0.38f })
                    foreach (float lz in new[] { -sz.z * 0.42f, sz.z * 0.42f })
                        Part("Pata", t, B(0.14f, sz.y - 0.11f, 0.14f, 1f), "WoodDark", new Vector3(lx, (sz.y - 0.11f) * 0.5f, lz));
                    var candleTop = Node("VelasMesa", t, new Vector3(0.05f, sz.y, 0.35f)).transform;
                    BuildCandleCluster(candleTop, 0.22f, 0.48f, 404);
                    break;
                }

                case "wall_shelf":
                {
                    // SHELF (C04) y FINAL_SHELF (C-S3): estantería de sacristía con baldas, códices y redomas apagadas
                    Part("Trasera", t, B(sz.x, sz.y, 0.06f, 0.5f), "WoodDark", new Vector3(0f, sz.y * 0.5f, sz.z * 0.42f));
                    int cols = 4;
                    for (int c = 0; c < cols; c++)
                    {
                        float x = Mathf.Lerp(-sz.x * 0.5f + 0.05f, sz.x * 0.5f - 0.05f, (float)c / (cols - 1));
                        Part("Montante" + c, t, B(0.09f, sz.y, sz.z, 0.6f), "WoodDark", new Vector3(x, sz.y * 0.5f, 0f));
                    }
                    for (int r = 0; r < 4; r++)
                    {
                        float y = 0.12f + r * ((sz.y - 0.20f) / 3f);
                        Part("Balda" + r, t, B(sz.x, 0.07f, sz.z, 0.6f), "Wood", new Vector3(0f, y, 0f));
                        if (r > 0 && r < 3)
                        {
                            Part("Rollo" + r, t, B(0.32f, 0.18f, 0.22f, 1f), "Bone", new Vector3(-sz.x * 0.22f, y + 0.12f, 0f));
                            Part("Urna" + r, t, K.Prism(6, 0.11f, 0.08f, 0.26f, 1f), "Bronze", new Vector3(sz.x * 0.18f, y + 0.035f, 0f));
                        }
                    }
                    break;
                }

                case "stone_plinth":
                {
                    // ELITE_PEDESTAL (C05) y ALTAR_PLINTH_W / E (C08: estrados escalonados de piedra)
                    Part("GradaInferior", t, B(sz.x * 1.08f, sz.y * 0.48f, sz.z * 1.08f, 0.4f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.24f, 0f));
                    Part("GradaSuperior", t, B(sz.x, sz.y * 0.54f, sz.z, 0.4f), "P00_StoneWarm", new Vector3(0f, sz.y * 0.73f, 0f));
                    if (obj.zone == "C08")
                    {
                        // Bloque de ara elevado sobre cada flanco del altar como en C08_Altar.jpg
                        Part("AraLateral", t, B(sz.x * 0.72f, 0.55f, sz.z * 0.64f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y + 0.275f, 0.12f));
                    }
                    break;
                }

                case "pickup_visual":
                case "reward_marker":
                {
                    // Pequeño pedestal/reliquia visual (la interacción real se monta en anchors)
                    Part("Peana", t, K.Prism(6, 0.22f, 0.18f, 0.14f, 1f), "P00_StoneTrim", Vector3.zero);
                    break;
                }

                case "stained_glass":
                {
                    // VIO_WINDOW1/2 (C06) y NAVE_WINDOW_W1..3 / E1..3 (C07): vitral ojival emplomado con alféizar y jamba gótica
                    bool west = obj.position[0] < 60f;
                    float xShift = west ? 0.025f : -0.025f;
                    Part("Alfeizar", t, B(sz.x + 0.24f, 0.18f, sz.z + 0.40f, 0.5f), "P00_StoneTrim", new Vector3(0f, -0.09f, 0f));
                    Part("JambaSur", t, B(sz.x + 0.18f, sz.y, 0.22f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.5f, -sz.z * 0.5f - 0.10f));
                    Part("JambaNorte", t, B(sz.x + 0.18f, sz.y, 0.22f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.5f, sz.z * 0.5f + 0.10f));
                    Part("DintelVitral", t, B(sz.x + 0.18f, 0.24f, sz.z + 0.44f, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y + 0.10f, 0f));

                    // Vidriera emisiva con UV 0..1 exactos (cero estiramiento)
                    var vMb = new WorldMeshBuilder();
                    Vector3 nrm = west ? Vector3.right : Vector3.left;
                    float vx = xShift;
                    vMb.AddQuad(new Vector3(vx, 0f, -sz.z * 0.5f), new Vector3(vx, 0f, sz.z * 0.5f),
                                new Vector3(vx, sz.y, sz.z * 0.5f), new Vector3(vx, sz.y, -sz.z * 0.5f),
                                nrm, 1f, Vector2.zero, Vector2.one);
                    var vMesh = K.SaveCustomMesh("P00", "vitral_" + obj.id, vMb.ToMesh(Vector3.zero));
                    Part("VidrieraVioleta", t, vMesh, "P00_StainedViolet", Vector3.zero);
                    break;
                }

                case "wall_relief":
                {
                    // DOOR_RELIEF (C06): relieve de campana y sarcófago junto al paso norte
                    Part("LosaRelieve", t, B(sz.x, sz.y, sz.z, 0.5f), "P00_StoneTrim", new Vector3(0f, sz.y * 0.5f, 0f));
                    Part("RelieveCampana", t, K.Prism(8, 0.36f, 0.20f, 0.55f, 1f), "Bronze", new Vector3(0f, sz.y * 0.56f, -sz.z * 0.5f - 0.03f));
                    Part("RelieveArca", t, B(0.95f, 0.36f, 0.08f, 1f), "P00_StoneTrimGold", new Vector3(0f, sz.y * 0.28f, -sz.z * 0.5f - 0.03f));
                    break;
                }

                case "ritual_bowl":
                {
                    // BOWL_1 y BOWL_2 (C07): pedestal octogonal y gran cuenco resonante de bronce
                    Part("Pedestal", t, K.Prism(8, sz.x * 0.42f, sz.x * 0.32f, sz.y * 0.65f, 1f), "P00_StoneTrim", Vector3.zero);
                    Part("CuencoBronce", t, K.Prism(10, sz.x * 0.28f, sz.x * 0.50f, sz.y * 0.36f, 1f), "Bronze", new Vector3(0f, sz.y * 0.64f, 0f));
                    break;
                }

                case "fresco":
                {
                    // FRESCO_1 (oeste) y FRESCO_2 (este) en C08: murales envejecidos dorados partidos a ambos lados de L12 (offset Z -0,02 m)
                    bool right = obj.id == "FRESCO_2";
                    var fMb = new WorldMeshBuilder();
                    float fz = -0.02f;
                    fMb.AddQuad(new Vector3(-sz.x * 0.5f, 0f, fz), new Vector3(sz.x * 0.5f, 0f, fz),
                                new Vector3(sz.x * 0.5f, sz.y, fz), new Vector3(-sz.x * 0.5f, sz.y, fz),
                                Vector3.back, 1f, Vector2.zero, Vector2.one);
                    var fMesh = K.SaveCustomMesh("P00", "fresco_" + obj.id, fMb.ToMesh(Vector3.zero));
                    Part("MuralFresco", t, fMesh, right ? "P00_FrescoRight" : "P00_FrescoLeft", Vector3.zero);
                    Part("CenefaInferior", t, B(sz.x + 0.16f, 0.12f, 0.14f, 0.6f), "P00_StoneTrim", new Vector3(0f, -0.06f, 0f));
                    break;
                }

                case "bench":
                {
                    // FINAL_BENCH (C-S3): banco austero de madera
                    Part("Asiento", t, B(sz.x * 0.92f, 0.10f, sz.z, 0.8f), "Wood", new Vector3(0f, sz.y - 0.05f, 0f));
                    Part("SoporteS", t, B(sz.x * 0.82f, sz.y - 0.10f, 0.14f, 1f), "WoodDark", new Vector3(0f, (sz.y - 0.10f) * 0.5f, -sz.z * 0.38f));
                    Part("SoporteN", t, B(sz.x * 0.82f, sz.y - 0.10f, 0.14f, 1f), "WoodDark", new Vector3(0f, (sz.y - 0.10f) * 0.5f, sz.z * 0.38f));
                    break;
                }

                case "banner":
                {
                    // FINAL_BANNER (C-S3): travesaño de bronce y estandarte violeta con estrella dorada (offset Z -0,025 m)
                    Part("VaraBronce", t, B(sz.x + 0.45f, 0.08f, 0.08f, 1f), "Bronze", new Vector3(0f, sz.y + 0.04f, -0.02f));
                    var bMb = new WorldMeshBuilder();
                    bMb.AddQuad(new Vector3(-sz.x * 0.5f, 0f, -0.025f), new Vector3(sz.x * 0.5f, 0f, -0.025f),
                                new Vector3(sz.x * 0.5f, sz.y, -0.025f), new Vector3(-sz.x * 0.5f, sz.y, -0.025f),
                                Vector3.back, 1f, Vector2.zero, Vector2.one);
                    var bMesh = K.SaveCustomMesh("P00", "banner_" + obj.id, bMb.ToMesh(Vector3.zero));
                    Part("TelaEstandarte", t, bMesh, "P00_Banner", Vector3.zero);
                    break;
                }

                case "painting_frame":
                {
                    // FRAME_MESH (C09: 4,5 × 5,0 × 0,45 m): marco dorado barroco-medieval profundo de triple moldura alrededor del óleo (como C09_Primer_marco.jpg)
                    const float border = 0.36f;
                    const float zFront = -0.32f; // adelanta el labio tallado por delante de FRAME_PAINT (Z=210,40) creando sombra real de bastidor
                    float depth = sz.z + 0.24f;
                    Part("MolduraIzq", t, B(border, sz.y, depth, 0.8f), "Gold", new Vector3(-sz.x * 0.5f + border * 0.5f, sz.y * 0.5f, zFront * 0.5f));
                    Part("MolduraDer", t, B(border, sz.y, depth, 0.8f), "Gold", new Vector3(sz.x * 0.5f - border * 0.5f, sz.y * 0.5f, zFront * 0.5f));
                    Part("MolduraInf", t, B(sz.x, border, depth, 0.8f), "Gold", new Vector3(0f, border * 0.5f, zFront * 0.5f));
                    Part("MolduraSup", t, B(sz.x, border, depth, 0.8f), "Gold", new Vector3(0f, sz.y - border * 0.5f, zFront * 0.5f));
                    // Segundo bocel acanalado interior de bronce envejecido
                    float inW = sz.x - border * 1.75f, inH = sz.y - border * 1.75f;
                    Part("BocelIzq", t, B(0.11f, inH, depth * 0.85f, 1f), "Bronze", new Vector3(-inW * 0.5f, sz.y * 0.5f, zFront * 0.6f));
                    Part("BocelDer", t, B(0.11f, inH, depth * 0.85f, 1f), "Bronze", new Vector3(inW * 0.5f, sz.y * 0.5f, zFront * 0.6f));
                    Part("BocelInf", t, B(inW, 0.11f, depth * 0.85f, 1f), "Bronze", new Vector3(0f, sz.y * 0.5f - inH * 0.5f, zFront * 0.6f));
                    Part("BocelSup", t, B(inW, 0.11f, depth * 0.85f, 1f), "Bronze", new Vector3(0f, sz.y * 0.5f + inH * 0.5f, zFront * 0.6f));
                    // Cuatro florones/medallones tallados en esquina + crestería central
                    foreach (float cx in new[] { -sz.x * 0.5f + 0.22f, sz.x * 0.5f - 0.22f })
                    foreach (float cy in new[] { 0.22f, sz.y - 0.22f })
                        Part("Floron", t, B(0.56f, 0.56f, depth + 0.10f, 1f), "Gold", new Vector3(cx, cy, zFront * 0.55f));
                    Part("CrestaSuperior", t, B(1.10f, 0.28f, depth + 0.10f, 1f), "Gold", new Vector3(0f, sz.y + 0.06f, zFront * 0.55f));
                    break;
                }

                case "painting":
                {
                    // FRAME_PAINT (C09: 3,9 × 4,4 × 0,05 m): lienzo al óleo cálido mirando al sur (-Z), desplazado 0,02 m para cero Z-fighting
                    var pMb = new WorldMeshBuilder();
                    pMb.AddQuad(new Vector3(-sz.x * 0.5f, 0f, -0.03f), new Vector3(sz.x * 0.5f, 0f, -0.03f),
                                new Vector3(sz.x * 0.5f, sz.y, -0.03f), new Vector3(-sz.x * 0.5f, sz.y, -0.03f),
                                Vector3.back, 1f, Vector2.zero, Vector2.one);
                    var pMesh = K.SaveCustomMesh("P00", "c09_oil_canvas", pMb.ToMesh(Vector3.zero));
                    Part("LienzoOleo", t, pMesh, "P00_AtriumOil", Vector3.zero);
                    break;
                }

                default:
                {
                    Part("Volumen", t, B(sz.x, sz.y, sz.z, 0.5f), "P00_StoneWet", new Vector3(0f, sz.y * 0.5f, 0f));
                    break;
                }
            }
        }

        static void BuildCandleCluster(Transform parent, float width, float height, int seed)
        {
            var offsets = new[]
            {
                (new Vector3(0f, 0f, 0f), 1.0f),
                (new Vector3(-width * 0.72f, 0f, width * 0.35f), 0.68f),
                (new Vector3(width * 0.65f, 0f, -width * 0.30f), 0.52f),
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                float h = height * offsets[i].Item2;
                float r = Mathf.Max(0.045f, width * 0.34f * Mathf.Lerp(0.8f, 1f, offsets[i].Item2));
                Vector3 p = offsets[i].Item1;
                Part("Cera" + i, parent, K.Prism(6, r * 1.12f, r * 0.92f, h, 1.5f), "P00_WaxIvory", p);
                Part("Llama" + i, parent, K.Prism(4, r * 0.52f, 0f, 0.13f, 1f), "Flame", p + Vector3.up * (h + 0.01f), new Vector3(0f, i * 35f, 0f));
            }
            var halo = Node("DestelloVela", parent, new Vector3(0f, height + 0.08f, 0f));
            halo.transform.localScale = Vector3.one * 0.62f;
            halo.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = halo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M("GlowFire");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // --------------------------------------------------- los 5 cierres animados + niebla de jefe

        static void BuildChapelMasterGates(P00ArchFile data, ChapelRoots roots)
        {
            var gatesParent = Node("Gates_And_Fog", roots.Gameplay, Vector3.zero).transform;

            foreach (var g in data.gates)
            {
                Vector3 pos = V(g.position);
                var go = Node("Gate_" + g.id, gatesParent, pos);
                var lm = go.AddComponent<LevelMarker>();
                lm.id = g.id;
                lm.kind = "gate";
                lm.notes = g.condition;
                lm.size = new Vector3(g.width, g.height, Mathf.Max(0.35f, g.depth));

                if (g.kind == "fog_trigger")
                {
                    // C_BOSS_FOG en Z=142 (7 × 4,8 m): cortina de niebla violeta + bloqueo de retirada en combate activo
                    var fogVis = Node("CortinaNiebla", go.transform, Vector3.zero);
                    var fMb = new WorldMeshBuilder();
                    fMb.AddQuad(new Vector3(-g.width * 0.5f, 0f, 0f), new Vector3(g.width * 0.5f, 0f, 0f),
                                new Vector3(g.width * 0.5f, g.height, 0f), new Vector3(-g.width * 0.5f, g.height, 0f),
                                Vector3.back, 0.35f);
                    var fMesh = K.SaveCustomMesh("P00", "gate_fog_" + g.id, fMb.ToMesh(Vector3.zero));
                    var quad = Part("VeloVioleta", fogVis.transform, fMesh, "P00_BossFog", Vector3.zero);

                    var backBlock = Node("BloqueoRetirada", go.transform, new Vector3(0f, g.height * 0.5f, -0.15f));
                    backBlock.AddComponent<BoxCollider>().size = new Vector3(g.width + 0.6f, g.height, 0.35f);
                    backBlock.SetActive(false);

                    var bfg = go.AddComponent<BossFogGate>();
                    bfg.defeatedFlag = "C_BOSS_DEFEATED";
                    bfg.fogVisual = fogVis;
                    bfg.retreatBlocker = backBlock;
                    bfg.fogRenderer = quad.GetComponent<Renderer>();
                    bfg.arenaThresholdZ = pos.z + 1.1f;
                }
                else if (g.kind == "iron_portcullis")
                {
                    // Portcullis de hierro (C_GATE_SHORTCUT y C_GATE_BELL): barrotes 0,12 m cada 0,45 m que se elevan 1,5 s hacia cajón oculto
                    var blocker = Node("ColisionadorCerrado", go.transform, new Vector3(0f, g.height * 0.5f, 0f));
                    blocker.AddComponent<BoxCollider>().size = new Vector3(g.width + 0.4f, g.height + 0.3f, 0.32f);

                    // Cajón superior de mampostería que envuelve los barrotes al elevarse (cero huecos expuestos)
                    float pocketH = g.height + 0.45f;
                    Part("CajonSuperior", go.transform, B(g.width + 0.9f, pocketH, 0.65f, 0.4f), "P00_StoneTrim",
                         new Vector3(0f, g.height + pocketH * 0.5f - 0.15f, 0f));

                    var grille = Node("RejaHierro", go.transform, Vector3.zero).transform;
                    float pitch = Mathf.Max(0.45f, g.barPitch);
                    float barW = Mathf.Max(0.10f, g.barWidth);
                    int halfCount = Mathf.FloorToInt((g.width * 0.5f - 0.15f) / pitch);
                    for (int i = -halfCount; i <= halfCount; i++)
                    {
                        Part("Barrote_" + (i + halfCount), grille, B(barW, g.height + 0.2f, barW, 1f), "IronDark",
                             new Vector3(i * pitch, g.height * 0.5f + 0.1f, 0f));
                    }
                    foreach (float ry in new[] { 0.45f, g.height * 0.42f, g.height * 0.78f, g.height })
                        Part("Travesano", grille, B(g.width + 0.1f, 0.11f, 0.15f, 1f), "Iron", new Vector3(0f, ry, 0f));

                    var fg = go.AddComponent<FlagGate>();
                    fg.gateId = g.id;
                    fg.blocker = blocker;
                    fg.movingLeaves = new[] { grille };
                    fg.closedLocalPositions = new[] { Vector3.zero };
                    fg.openLocalPositions = new[] { new Vector3(0f, g.openTravel > 0.1f ? g.openTravel : g.height + 0.15f, 0f) };
                    fg.openDuration = g.openTime > 0.1f ? g.openTime : 1.5f;
                }
                else
                {
                    // Puerta pétrea monumental de doble hoja (C_BOSS_DEFEATED y C_RITE_DONE) alojada DENTRO del espesor del muro (+0,32 m)
                    // para jamás tapar los murales/frescos interiores de C08
                    var blocker = Node("ColisionadorCerrado", go.transform, new Vector3(0f, g.height * 0.5f, 0.25f));
                    blocker.AddComponent<BoxCollider>().size = new Vector3(g.width + 0.4f, g.height + 0.3f, 0.45f);

                    float lw = g.leafWidth > 0.1f ? g.leafWidth : g.width * 0.5f;
                    float travel = g.leafTravel > 0.1f ? g.leafTravel : lw + 0.10f;
                    const float zInWall = 0.32f;

                    // Cajones laterales ocultos en el espesor del muro norte (Z + 0,32 m: no sobresalen hacia la sala sur)
                    Part("CajonIzq", go.transform, B(lw + 0.3f, g.height + 0.3f, 0.52f, 0.4f), "P00_StoneTrim",
                         new Vector3(-lw - lw * 0.5f - 0.10f, g.height * 0.5f, zInWall));
                    Part("CajonDer", go.transform, B(lw + 0.3f, g.height + 0.3f, 0.52f, 0.4f), "P00_StoneTrim",
                         new Vector3(lw + lw * 0.5f + 0.10f, g.height * 0.5f, zInWall));

                    bool frescoDoor = g.id == "C_RITE_DONE";
                    var leafL = BuildStoneDoorLeaf(go.transform, "HojaIzq", lw, g.height, g.depth, -lw * 0.5f, zInWall, frescoDoor, false);
                    var leafR = BuildStoneDoorLeaf(go.transform, "HojaDer", lw, g.height, g.depth, lw * 0.5f, zInWall, frescoDoor, true);

                    var fg = go.AddComponent<FlagGate>();
                    fg.gateId = g.id;
                    fg.blocker = blocker;
                    fg.movingLeaves = new[] { leafL, leafR };
                    fg.closedLocalPositions = new[] { new Vector3(-lw * 0.5f, 0f, zInWall), new Vector3(lw * 0.5f, 0f, zInWall) };
                    fg.openLocalPositions = new[] { new Vector3(-lw * 0.5f - travel, 0f, zInWall), new Vector3(lw * 0.5f + travel, 0f, zInWall) };
                    fg.openDuration = g.openTime > 0.1f ? g.openTime : 1.5f;
                }
            }

            // En C06 vano norte (L08, Z=123): reja decorativa permanentemente alzada en la parte alta del arco (como C06_Corredor.jpg, nunca bloquea)
            var decoArch = Node("C06_NorthRaisedGrille_Deco", roots.ArchTrim, new Vector3(60f, 3.35f, 123.0f)).transform;
            for (int i = -5; i <= 5; i++)
                Part("Punta_" + (i + 5), decoArch, B(0.08f, 1.05f, 0.08f, 1f), "IronDark", new Vector3(i * 0.42f, 0.45f, 0f));
            Part("TravesanoDeco", decoArch, B(4.9f, 0.10f, 0.12f, 1f), "IronDark", new Vector3(0f, 0.25f, 0f));

            // En C07 testero norte (Z=179,88): tríptico monumental de vitrales altos sobre la puerta del Sacristán Ciego (como C07_Catedral.jpg)
            BuildCathedralNorthApseWindows(roots.Props);
        }

        static void BuildCathedralNorthApseWindows(Transform propsParent)
        {
            var apse = Node("C07_NorthApse_Vitrales", propsParent, new Vector3(60f, 0f, 179.88f)).transform;
            var windows = new[]
            {
                ("VitralTesteroCentro", 0f,    5.6f, 3.8f, 6.2f),
                ("VitralTesteroOeste", -10.5f, 4.6f, 3.2f, 5.6f),
                ("VitralTesteroEste",   10.5f, 4.6f, 3.2f, 5.6f),
            };
            foreach (var (wName, wx, wy, ww, wh) in windows)
            {
                var wNode = Node(wName, apse, new Vector3(wx, wy, 0f)).transform;
                Part("Alfeizar", wNode, B(ww + 0.36f, 0.20f, 0.28f, 0.5f), "P00_StoneTrim", new Vector3(0f, -0.10f, 0f));
                Part("JambaO", wNode, B(0.22f, wh, 0.24f, 0.5f), "P00_StoneTrim", new Vector3(-ww * 0.5f - 0.10f, wh * 0.5f, 0f));
                Part("JambaE", wNode, B(0.22f, wh, 0.24f, 0.5f), "P00_StoneTrim", new Vector3(ww * 0.5f + 0.10f, wh * 0.5f, 0f));
                Part("Dintel", wNode, B(ww + 0.42f, 0.24f, 0.26f, 0.5f), "P00_StoneTrim", new Vector3(0f, wh + 0.10f, 0f));
                var vMb = new WorldMeshBuilder();
                vMb.AddQuad(new Vector3(-ww * 0.5f, 0f, -0.02f), new Vector3(ww * 0.5f, 0f, -0.02f),
                            new Vector3(ww * 0.5f, wh, -0.02f), new Vector3(-ww * 0.5f, wh, -0.02f),
                            Vector3.back, 1f, Vector2.zero, Vector2.one);
                var vMesh = K.SaveCustomMesh("P00", "c07_apse_" + wName, vMb.ToMesh(Vector3.zero));
                Part("Vidriera", wNode, vMesh, "P00_StainedViolet", Vector3.zero);
            }
        }

        static void BuildCurvedRootLimb(Transform parent, string name, Vector3[] pts, float rStart, float rEnd)
        {
            var limb = Node(name, parent, Vector3.zero).transform;
            int segs = pts.Length - 1;
            for (int i = 0; i < segs; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                float r0 = Mathf.Lerp(rStart, rEnd, (float)i / segs);
                float r1 = Mathf.Lerp(rStart, rEnd, (float)(i + 1) / segs);
                var seg = Part("Seg" + i, limb, K.Prism(7, r0, r1, len * 1.06f, 0.45f), "P00_RootBark", a);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            }
        }

        static Transform BuildStoneDoorLeaf(Transform parent, string name, float w, float h, float d, float xPos, float zPos, bool frescoPanel, bool rightHalf)
        {
            var leaf = Node(name, parent, new Vector3(xPos, 0f, zPos)).transform;
            Part("LosaHoja", leaf, B(w - 0.02f, h, d, 0.4f), "P00_StoneTrim", new Vector3(0f, h * 0.5f, 0f));
            if (frescoPanel)
            {
                // En C08 la hoja pétrea lleva pintada la mitad correspondiente de la figura central del fresco dorado (se abre al tocar la campana)
                var fMb = new WorldMeshBuilder();
                float u0 = rightHalf ? 0.5f : 0f, u1 = rightHalf ? 1f : 0.5f;
                float fz = -d * 0.5f - 0.018f;
                fMb.AddQuad(new Vector3(-w * 0.5f + 0.02f, 0.25f, fz), new Vector3(w * 0.5f - 0.02f, 0.25f, fz),
                            new Vector3(w * 0.5f - 0.02f, h + 0.55f, fz), new Vector3(-w * 0.5f + 0.02f, h + 0.55f, fz),
                            Vector3.back, 1f, new Vector2(u0, 0f), new Vector2(u1, 1f));
                var fMesh = K.SaveCustomMesh("P00", "c08_door_fresco_" + (rightHalf ? "R" : "L"), fMb.ToMesh(Vector3.zero));
                Part("FrescoPuerta", leaf, fMesh, "P00_FrescoCenter", Vector3.zero);
            }
            else
            {
                Part("FajaBronceInf", leaf, B(w - 0.18f, 0.16f, d + 0.06f, 1f), "Bronze", new Vector3(0f, h * 0.28f, 0f));
                Part("FajaBronceSup", leaf, B(w - 0.18f, 0.16f, d + 0.06f, 1f), "Bronze", new Vector3(0f, h * 0.72f, 0f));
                Part("Argolla", leaf, K.Prism(8, 0.16f, 0.16f, d + 0.10f, 1f, centered: true), "Bronze",
                     new Vector3(xPos < 0 ? w * 0.32f : -w * 0.32f, h * 0.46f, 0f), new Vector3(90f, 0f, 0f));
            }
            return leaf;
        }

        // --------------------------------------------------- spawns, anclas y los 12 actores canónicos

        static void BuildChapelMasterGameplayAndActors(P00ArchFile data, ChapelRoots roots)
        {
            roots.SceneRoot.gameObject.AddComponent<FableSceneGuard>().fableId = "P00";

            // Título regional al desembocar en el Claustro C02 (una vez por partida)
            var titleTrigger = Node("Trigger_TituloCapilla", roots.Gameplay, new Vector3(60f, 0f, 49.5f));
            var titleCol = titleTrigger.AddComponent<BoxCollider>();
            titleCol.isTrigger = true;
            titleCol.size = new Vector3(12f, 4f, 4f);
            var st = roots.SceneRoot.gameObject.AddComponent<SceneTitle>();
            st.flag = "C_CHAPEL_TITLE";
            st.title = "Capilla del Silencio";
            st.subtitle = "Allí abajo, una campana espera.";

            // 1) Los 6 Spawns seguros + default + frame_return (compatibilidad FableCatalog)
            var spawnsParent = Node("Safe_Spawns", roots.Gameplay, Vector3.zero).transform;
            foreach (var sp in data.spawns)
            {
                Spawn(spawnsParent, sp.id, V(sp.position), sp.yaw);
                if (sp.id == "START_C00")
                    Spawn(spawnsParent, SpawnPoint.DefaultId, V(sp.position), sp.yaw);
                if (sp.id == "RETURN_C09")
                    Spawn(spawnsParent, "frame_return", V(sp.position), sp.yaw);
            }

            // 2) Los 12 Actores canónicos (se crean antes de las anclas para poder enlazar B01 con los cuencos señuelo)
            var actorsParent = Node("Actors_P00", roots.Gameplay, Vector3.zero).transform;
            EnemyBrain bossBrain = null;

            foreach (var act in data.actors)
            {
                Vector3 pos = V(act.position);
                switch (act.species)
                {
                    case "CAP01":
                    {
                        var pil = Place(_pHollow, actorsParent, pos, act.yaw);
                        pil.name = act.id + "_CAP01_Peregrino";
                        var dmg = pil.GetComponent<Damageable>();
                        var brain = pil.GetComponent<EnemyBrain>();
                        if (act.role == "neutral_orant")
                        {
                            // PIL_ORANT en C02 (53, 0, 61): peregrino orante neutral arrodillado junto al borde del estanque (como C02_Claustro.jpg)
                            brain.passive = true;
                            brain.echoReward = 0;
                            dmg.maxHealth = 75f;
                            PoseKneelingOrant(pil);
                            var ins = pil.AddComponent<Inscription>();
                            ins.title = "Peregrino orante";
                            ins.text = "«Un momento más. Aún no han tocado».";
                            ins.verb = "Hablar";
                            ins.radius = 2.2f;
                        }
                        else
                        {
                            dmg.maxHealth = 75f;
                            brain.echoReward = 45;
                            brain.leashRange = 16f;
                        }
                        break;
                    }

                    case "CAP02":
                    {
                        // MOTH_01 en C02 (47, 0, 52) junto a la vela + polilla ambiental opcional en C05
                        var moth = Place(_pMoth, actorsParent, pos, act.yaw);
                        moth.name = act.id + "_CAP02_PolillaFuneraria";
                        break;
                    }

                    case "CAP03":
                    {
                        // ACO_01 en C03 (69, 0, 90): Acólito del Último Oficio (hábito vino oscuro, disco de bronce, máscara de 3 ranuras e incensario)
                        var aco = Place(_pHollow, actorsParent, pos, act.yaw);
                        aco.name = act.id + "_CAP03_Acolito";
                        aco.GetComponent<Damageable>().maxHealth = 95f;
                        var brain = aco.GetComponent<EnemyBrain>();
                        brain.echoReward = 65;
                        brain.leashRange = 18f;
                        DecorateAcolyte(aco.transform);
                        break;
                    }

                    case "CAP04":
                    {
                        // WICK_01..03 en C03: Las Velas Andantes (0,42 m, cuerpo de cera, dos patas rígidas y llama azul)
                        BuildWalkingWickActor(actorsParent, act.id, pos, act.yaw);
                        break;
                    }

                    case "CAP05":
                    {
                        // SEP_01 en C05 (98, 0, 91): élite único opcional (modelo 3D CAP05_TumbaErrante, C_ELITE_DEFEATED)
                        var elite = Place(_pBrute, actorsParent, pos, act.yaw);
                        elite.name = act.id + "_CAP05_SepulcroDeParpados";
                        elite.GetComponent<Damageable>().maxHealth = 240f;
                        var brain = elite.GetComponent<EnemyBrain>();
                        brain.echoReward = 180;
                        brain.leashRange = 13f;
                        elite.AddComponent<UniqueEnemy>().flagId = "C_ELITE_DEFEATED";
                        break;
                    }

                    case "CAP06":
                    {
                        // CHOR_01 en C06 (66, 0, 118): modelo grande CAP05_TumbaErrante según petición del usuario, de espaldas al entrar (yaw 0)
                        var chor = Place(_pBrute, actorsParent, pos, act.yaw);
                        chor.name = act.id + "_CAP06_Corista";
                        chor.GetComponent<Damageable>().maxHealth = 110f;
                        var brain = chor.GetComponent<EnemyBrain>();
                        brain.echoReward = 80;
                        brain.leashRange = 14f;
                        break;
                    }

                    case "B01":
                    {
                        // B01 Sacristán Ciego (4,2 m) en C07 (60, 0, 169)
                        var bossGo = Place(_pSacristan, actorsParent, pos, act.yaw);
                        bossGo.name = "B01_SacristanCiego";
                        bossBrain = bossGo.GetComponent<EnemyBrain>();
                        bossBrain.echoReward = 500;
                        bossBrain.leashRange = 24f;
                        var boss = bossGo.GetComponent<BossEncounter>();
                        boss.arenaRadius = 19f;
                        boss.phaseTwoLine = "La campana... ya no me deja oír.";

                        var remains = Node("CampanaEnPie_Sacristan", roots.Gameplay, new Vector3(60.8f, 0f, 167.5f));
                        Part("Falda", remains.transform, K.Prism(12, 0.68f, 0.44f, 0.48f, 1f), "Bronze", Vector3.zero);
                        Part("Cuerpo", remains.transform, K.Prism(12, 0.44f, 0.28f, 0.62f, 1f), "Bronze", new Vector3(0f, 0.48f, 0f));
                        remains.SetActive(false);
                        boss.remains = remains;
                        break;
                    }
                }
            }

            // Polilla decorativa adicional permitida por la Biblia en C05 Nicho
            var c05Moth = Place(_pMoth, actorsParent, new Vector3(90f, 0f, 86.5f), 300f);
            c05Moth.name = "MOTH_C05_Ambient";
            c05Moth.GetComponent<FuneralMoth>().orbitRadius = 0.9f;

            // 3) Las 17 Anclas interactivas exactas del JSON
            var anchorsParent = Node("Interactable_Anchors", roots.Gameplay, Vector3.zero).transform;
            GameObject c09ExitFrame = null;

            // Crear primero C_PORTAL en C09 para enlazarlo también con FableBell si procede
            var portalAnchor = data.anchors.First(a => a.id == "C_PORTAL");
            {
                Vector3 p = V(portalAnchor.position); // (60, 1, 209)
                var markerGo = Node("Ancla_C_PORTAL", anchorsParent, p);
                var lm = markerGo.AddComponent<LevelMarker>();
                lm.id = "C_PORTAL"; lm.kind = "portal"; lm.notes = "C09"; lm.size = new Vector3(2f, 3f, 2f);

                // Colocar FramePortal en (60, 1, 209.6) mirando al sur (yaw 180) sobre el gran marco de óleo de C09
                c09ExitFrame = Node("MarcoSalida_C09", anchorsParent, new Vector3(60f, 1f, 209.6f), new Vector3(0f, 180f, 0f));
                var oilCanvas = roots.Props.GetComponentsInChildren<MeshRenderer>()
                    .FirstOrDefault(r => r.gameObject.name == "LienzoOleo");
                var fp = c09ExitFrame.AddComponent<FramePortal>();
                fp.kind = FramePortal.Kind.ConclusionExit;
                fp.fableId = "P00";
                fp.canvas = oilCanvas;
                fp.radius = 2.6f;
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
                lm.size = new Vector3(1.4f, 2.2f, 1.4f);

                switch (a.id)
                {
                    case "SANT_C_01":
                    case "SANT_C_02":
                    case "SANT_C_03":
                    {
                        // El monolito visual ya está en 03_Props; en C-S2 el plinto está en X=56,8 y el alcance cubre plinto y ancla (60,0,134)
                        Vector3 shrinePos = a.id == "SANT_C_02" ? new Vector3(56.8f, 0f, 134f) : p;
                        var shGo = Node("Shrine_" + a.id, go.transform, shrinePos - p);
                        var sh = shGo.AddComponent<Shrine>();
                        sh.shrineId = a.id;
                        sh.displayName = a.id == "SANT_C_01" ? "S1 • Claustro"
                                       : a.id == "SANT_C_02" ? "S2 • Antesala"
                                       : "S3 • Sacristía final";
                        sh.radius = a.id == "SANT_C_02" ? 4.2f : 2.8f;
                        // Enlazar la rotación suave al obelisco de ámbar de la sala
                        var monolith = roots.Props.GetComponentsInChildren<Transform>()
                            .FirstOrDefault(tr => tr.name == a.id + "_FLAME");
                        if (monolith != null) sh.flame = monolith;
                        break;
                    }

                    case "C_GRAVE":
                    {
                        AddAnchorInscription(go, "Lápida sin nombre",
                            "Alguien raspó el nombre con cuidado, letra a letra. Debajo queda una fecha que nadie terminó de grabar.",
                            "Examinar", record: true);
                        break;
                    }

                    case "PRACTICE_TRIGGER":
                    {
                        AddAnchorInscription(go, "Madera de práctica",
                            "Tablones marcados por hojas cortas. Aquí se ensayaba el golpe antes de subir hacia el claustro.",
                            "Examinar", record: false);
                        break;
                    }

                    case "C_SHIELD":
                    {
                        var shieldGo = Place(_pRelic, go.transform, new Vector3(0f, 0.32f, 0f));
                        RestyleChapelRelic(shieldGo, "shield");
                        var shield = shieldGo.GetComponent<Relic>();
                        shield.relicId = "C_SHIELD";
                        shield.displayName = "Escudo de la cripta";
                        shield.lore = "Madera negra con un aro de hierro. Pulsa el botón de parry justo antes del golpe para desviarlo.";
                        shield.echoes = 0;
                        break;
                    }

                    case "P00-L01":
                    {
                        AddAnchorInscription(go, "Hoja suelta del claustro",
                            "«Las velas siguen encendidas bajo el agua. El hermano portero dice que es una señal; yo creo que nadie les ha dicho que paren».",
                            "Leer", record: true);
                        break;
                    }

                    case "C02_CONSUMABLE":
                    {
                        var itemGo = Place(_pRelic, go.transform, new Vector3(0f, 0.22f, 0f));
                        RestyleChapelRelic(itemGo, "wax");
                        var item = itemGo.GetComponent<Relic>();
                        item.relicId = "C02_CONSUMABLE";
                        item.displayName = "Residuo de cera fría";
                        item.lore = "Un fragmento de cera endurecida junto a la galería occidental.";
                        item.echoes = 50;
                        break;
                    }

                    case "C_BELL":
                    {
                        // Campana menor del Osario (C03): vinculada al objeto BELL_MINOR para que oscile al tocarla
                        var bellMesh = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(tr => tr.name == "BELL_MINOR");
                        var sw = go.AddComponent<FlagSwitch>();
                        sw.flagId = "C_GATE_BELL";
                        sw.moving = bellMesh;
                        sw.bell = true;
                        sw.verb = "Tocar la campana";
                        sw.doneMessage = "Al fondo del osario, una reja se levanta con un chirrido.";
                        sw.radius = 2.5f;
                        break;
                    }

                    case "P00-L02":
                    {
                        AddAnchorInscription(go, "Códice de funerales",
                            "«La última campanada se reserva a quien ya no puede responder. Hasta entonces, el oficio no termina».",
                            "Leer", record: true);
                        break;
                    }

                    case "C_SHORTCUT_LEVER":
                    {
                        // Brazo móvil de hierro sobre el tambor LEVER_PLINTH (26, 3, 87) en C04
                        var pivot = Node("PivotePalanca", go.transform, new Vector3(0f, 0.44f, 0f));
                        Part("BrazoHierro", pivot.transform, B(0.11f, 1.15f, 0.11f, 1f), "IronDark", new Vector3(0f, 0.56f, 0f));
                        Part("Empunadura", pivot.transform, B(0.28f, 0.16f, 0.16f, 1f), "Bronze", new Vector3(0f, 1.15f, 0f));
                        pivot.transform.localEulerAngles = new Vector3(0f, 0f, 32f);

                        var sw = go.AddComponent<FlagSwitch>();
                        sw.flagId = "C_GATE_SHORTCUT";
                        sw.moving = pivot.transform;
                        sw.onEuler = new Vector3(0f, 0f, -64f);
                        sw.doneMessage = "La reja de la escalera baja hacia el Claustro. Atajo abierto.";
                        sw.radius = 2.3f;
                        break;
                    }

                    case "C_DOOR":
                    {
                        AddAnchorInscription(go, "Relieve funerario",
                            "«El oficio no ha concluido».",
                            "Examinar", record: false);
                        break;
                    }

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
                        var finalBellMesh = roots.Props.GetComponentsInChildren<Transform>().FirstOrDefault(tr => tr.name == "FINAL_BELL_MESH");
                        var fb = go.AddComponent<FableBell>();
                        fb.fableId = "P00";
                        fb.bell = finalBellMesh;
                        fb.radius = 2.6f;
                        if (c09ExitFrame != null) fb.revealed = new[] { c09ExitFrame };
                        break;
                    }
                }
            }

            // V3.3 fase F: hallazgos de equipo de P00 junto a SANT_C_01, P00-L01, P00-L02 y SANT_C_02
            BuildFindsP00(anchorsParent, id => V(data.anchors.First(x => x.id == id).position));
            foreach (var findRelic in anchorsParent.GetComponentsInChildren<Relic>())
            {
                if (!findRelic.relicId.StartsWith("F_P00_")) continue;
                findRelic.transform.localPosition = new Vector3(findRelic.transform.localPosition.x, 0.16f, findRelic.transform.localPosition.z);
                string findStyle = findRelic.relicId == "F_P00_RAPIER" ? "rapier"
                                 : findRelic.relicId == "F_P00_DAGGER" ? "dagger"
                                 : findRelic.relicId == "F_P00_FLAME" ? "ember" : "iron";
                RestyleChapelRelic(findRelic.gameObject, findStyle);
            }

            // Recompensa opcional del Nicho C05 (OPTIONAL_REWARD en 101, 0, 95): fragmento calcificado diegético
            var optRewardGo = Node("Reliquia_NichoC05", anchorsParent, new Vector3(101f, 0.24f, 95f));
            var optRelicGo = Place(_pRelic, optRewardGo.transform, Vector3.zero);
            RestyleChapelRelic(optRelicGo, "stone");
            var optRelic = optRelicGo.GetComponent<Relic>();
            optRelic.relicId = "C_CALCIFIED_FRAGMENT";
            optRelic.displayName = "Fragmento calcificado";
            optRelic.lore = "Piedra de un sepulcro que respiraba.";
            optRelic.echoes = 120;
        }

        static void PoseKneelingOrant(GameObject pil)
        {
            // Desactivar animación de locomoción en reposo para fijar postura genuina de oración de rodillas junto al agua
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

        static void RestyleChapelRelic(GameObject relicGo, string style)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(relicGo))
                PrefabUtility.UnpackPrefabInstance(relicGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Ocultar el rombo cian genérico del prefab y colocar geometría diegética medieval + halo ámbar cálido (sin PointLight extra)
            foreach (var r in relicGo.GetComponentsInChildren<MeshRenderer>(true))
                r.enabled = false;
            foreach (var l in relicGo.GetComponentsInChildren<Light>(true))
                l.enabled = false;

            var vis = Node("ReliquiaVisual_" + style, relicGo.transform, Vector3.zero).transform;
            if (style == "shield")
            {
                var sh = Node("EscudoMadera", vis, new Vector3(0f, 0.08f, 0f), new Vector3(58f, -20f, 0f)).transform;
                Part("Tabla", sh, K.Prism(10, 0.38f, 0.38f, 0.05f, 1f, centered: true), "WoodDark", Vector3.zero);
                Part("AroHierro", sh, K.Prism(10, 0.41f, 0.41f, 0.04f, 1f, centered: true), "Iron", new Vector3(0f, -0.005f, 0f));
                Part("Umbo", sh, K.Prism(8, 0.11f, 0.04f, 0.09f, 1f), "Iron", new Vector3(0f, 0.025f, 0f));
            }
            else if (style == "wax")
            {
                BuildCandleCluster(vis, 0.15f, 0.30f, 502);
            }
            else if (style == "rapier" || style == "dagger")
            {
                float bl = style == "rapier" ? 0.95f : 0.44f;
                Part("CojinPiedra", vis, B(0.42f, 0.10f, 0.72f, 0.8f), "P00_StoneTrim", new Vector3(0f, -0.05f, 0f));
                Part("Hoja", vis, B(0.045f, 0.018f, bl, 1f), "Iron", new Vector3(0f, 0.04f, 0.08f), new Vector3(4f, 16f, 0f));
                Part("Guarda", vis, B(0.22f, 0.03f, 0.04f, 1f), "Bronze", new Vector3(-0.04f, 0.03f, -bl * 0.38f), new Vector3(0f, 16f, 0f));
                Part("Puno", vis, B(0.035f, 0.035f, 0.18f, 1f), "WoodDark", new Vector3(-0.06f, 0.025f, -bl * 0.38f - 0.10f), new Vector3(0f, 16f, 0f));
            }
            else if (style == "ember")
            {
                Part("PeanaBrasa", vis, K.Prism(6, 0.20f, 0.16f, 0.12f, 1f), "IronDark", new Vector3(0f, -0.06f, 0f));
                Part("Brasa", vis, K.Prism(6, 0.11f, 0.03f, 0.22f, 1f), "Flame", new Vector3(0f, 0.06f, 0f));
            }
            else if (style == "iron")
            {
                Part("Lingote1", vis, B(0.16f, 0.09f, 0.36f, 1f), "IronDark", new Vector3(-0.06f, 0.0f, 0f), new Vector3(0f, 12f, 0f));
                Part("Lingote2", vis, B(0.14f, 0.08f, 0.34f, 1f), "Iron", new Vector3(0.07f, 0.04f, 0.02f), new Vector3(0f, -18f, 8f));
            }
            else
            {
                Part("EsquirlaCalcificada", vis, K.Prism(6, 0.16f, 0.05f, 0.34f, 1f), "Bone", Vector3.zero, new Vector3(14f, 25f, -8f));
            }

            var halo = Node("DestelloReliquia", vis, new Vector3(0f, 0.22f, 0f));
            halo.transform.localScale = Vector3.one * 0.58f;
            halo.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = halo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M("GlowAmberSoft");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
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
            // Distinguir visualmente a CAP03 del peregrino común: disco ritual de bronce al pecho, máscara marfil e incensario colgante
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

        static void BuildWalkingWickActor(Transform parent, string id, Vector3 pos, float yaw)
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
        }

        // --------------------------------------------------- haces de luz, partículas y audio espacial 3D

        static void BuildChapelMasterVfxAndAudio(P00ArchFile data, ChapelRoots roots)
        {
            var shaftsParent = Node("LightShafts_And_Projections", roots.VfxAudio, Vector3.zero).transform;
            var particlesParent = Node("Atmospheric_Particles", roots.VfxAudio, Vector3.zero).transform;
            var audioParent = Node("Spatial_Audio_And_Reverb", roots.VfxAudio, Vector3.zero).transform;

            // 1) Haces de luz aditivos coloreados por vértice: azul cobalto lunar en C00/C02 y amatista-magenta intenso en C06/C07
            Color blueTop = new Color(0.42f, 0.62f, 1.0f), blueBot = new Color(0.24f, 0.42f, 0.92f);
            Color vioTop = new Color(0.82f, 0.28f, 1.0f), vioBot = new Color(0.56f, 0.16f, 0.96f);
            Color vioPatch = new Color(0.76f, 0.24f, 1.0f);

            TintedLightShaft(shaftsParent, "blue", blueTop, blueBot, new Vector3(60f, -0.2f, 26.2f), new Vector3(60f, -4.0f, 20.5f), 3.6f, "LightShaftBlue");
            TintedLightShaft(shaftsParent, "blue", blueTop, blueBot, new Vector3(60f, 6.5f, 61.0f), new Vector3(60f, 0.02f, 55.0f), 6.5f, "LightShaftBlue");

            // C06: 2 grandes haces oblicuos amatista-violeta de oeste a este + parche luminoso violeta sobre las losas (idéntico a C06_Corredor.jpg)
            foreach (float wz in new[] { 112f, 120f })
            {
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(49.2f, 5.4f, wz), new Vector3(58.2f, 0.02f, wz + 0.6f), 3.1f, "LightShaftViolet");
                AddFloorLightPatch(shaftsParent, new Vector3(56.8f, 0.018f, wz + 0.5f), new Vector2(3.8f, 3.0f), "LightPatchViolet", vioPatch);
            }

            // C07: 6 vitrales laterales + 3 vitrales del testero norte bañando la Catedral Violeta en haces amatista
            foreach (float wz in new[] { 148f, 161f, 174f })
            {
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(39.3f, 9.2f, wz), new Vector3(47.6f, 0.02f, wz + 0.8f), 3.6f, "LightShaftViolet");
                TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(80.7f, 9.2f, wz), new Vector3(72.4f, 0.02f, wz + 0.8f), 3.6f, "LightShaftViolet");
                AddFloorLightPatch(shaftsParent, new Vector3(46.5f, 0.018f, wz + 0.7f), new Vector2(4.0f, 3.3f), "LightPatchViolet", vioPatch);
                AddFloorLightPatch(shaftsParent, new Vector3(73.5f, 0.018f, wz + 0.7f), new Vector2(4.0f, 3.3f), "LightPatchViolet", vioPatch);
            }
            TintedLightShaft(shaftsParent, "violet", vioTop, vioBot, new Vector3(60.0f, 10.2f, 179.5f), new Vector3(60.0f, 0.02f, 170.2f), 4.2f, "LightShaftViolet");

            // 2) Motas de polvo, esporas nocturnas y brasas suaves en los espacios clave
            Stardust(particlesParent, new Vector3(60f, -1.8f, 16f), new Vector3(18f, 4f, 18f), 6f, H(0x8CA2E8), H(0xD8A25E));
            Stardust(particlesParent, new Vector3(60f, 2.2f, 56f), new Vector3(32f, 5f, 24f), 12f, H(0x9CB4F5), H(0xB7DDF5));
            Stardust(particlesParent, new Vector3(26f, 2.0f, 56f), new Vector3(10f, 4f, 10f), 7f, H(0xF5B864), H(0xFFE0A4));
            Stardust(particlesParent, new Vector3(60f, 2.8f, 91f), new Vector3(28f, 5f, 22f), 9f, H(0x889CE0), H(0x7EC4FF));
            Stardust(particlesParent, new Vector3(60f, 3.0f, 116f), new Vector3(18f, 5f, 12f), 8f, H(0xB878FF), H(0x8A48F5));
            Stardust(particlesParent, new Vector3(60f, 4.5f, 161f), new Vector3(34f, 9f, 32f), 16f, H(0xBC82FF), H(0x9466F2));
            Stardust(particlesParent, new Vector3(60f, 3.2f, 188f), new Vector3(18f, 4f, 10f), 7f, H(0xF5C26B), H(0xFFE5AA));
            Stardust(particlesParent, new Vector3(60f, 3.2f, 206f), new Vector3(14f, 4f, 10f), 6f, H(0xFAD07A), H(0xB7DDF5));

            // 3) Zonas de reverberación 3D por escala arquitectónica (cripta opresiva → claustro abierto → nave catedralicia)
            AddReverbZone(audioParent, "Reverb_C00_Crypt", new Vector3(60f, -2f, 15f), 8f, 16f, AudioReverbPreset.Cave);
            AddReverbZone(audioParent, "Reverb_C02_Cloister", new Vector3(60f, 1f, 56f), 14f, 24f, AudioReverbPreset.Alley);
            AddReverbZone(audioParent, "Reverb_C03_Ossuary", new Vector3(60f, 2f, 91f), 14f, 22f, AudioReverbPreset.Stoneroom);
            AddReverbZone(audioParent, "Reverb_C07_Cathedral", new Vector3(60f, 4f, 161f), 18f, 30f, AudioReverbPreset.Auditorium);
            AddReverbZone(audioParent, "Reverb_C08_C09_Altar", new Vector3(60f, 3f, 196f), 10f, 18f, AudioReverbPreset.Hallway);

            // Crepitar tenue 3D en los tres santuarios
            foreach (var shPos in new[] { new Vector3(26f, 1.4f, 56f), new Vector3(56.8f, 1.4f, 134f), new Vector3(94f, 2.4f, 187f) })
            {
                var sfxGo = Node("Audio_Santuario", audioParent, shPos);
                sfxGo.AddComponent<AudioSource>().playOnAwake = false;
                var em = sfxGo.AddComponent<AmbientEmitter>();
                em.kind = LoopSfx.Fire;
                em.volume = 0.35f;
            }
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
            var mesh = K.SaveCustomMesh("P00", $"patch_{pos.x:0}_{pos.z:0}", raw);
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
