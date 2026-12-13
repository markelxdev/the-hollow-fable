using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HollowFable.Core.Retro;
using HollowFable.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Construcción Maestra de P00 — La Capilla del Silencio (SilentChapel) desde
    /// Docs/Chapter01/THE_HOLLOW_FABLE_P00_Arquitectura_Layout_v1.json (HF_P00_ARCH_1).
    /// Fases 1 y 2: arquitectura primaria exacta, sustracción 2D de transiciones y cuenco de agua
    /// (cero caras coplanares / cero Z-fighting), subdivisión modular <= 6 m con UV en metros reales
    /// (cero texturas estiradas y <= 4 luces URP por malla), bóvedas de cañón de 8 paños, arcadas del
    /// claustro, 3 arcos transversales en C06, escaleras de 15 peldaños con rampa suave invisible,
    /// colisiones limpias en 05_Colliders, NavMesh horneado y auditoría estática rigurosa.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string P00ArchJsonPath = "Docs/Chapter01/THE_HOLLOW_FABLE_P00_Arquitectura_Layout_v1.json";
        const float ModuleMaxSpan = 6.0f;
        const float FloorUvPerMeter = 0.35f;
        const float WallUvPerMeter = 0.30f;
        const float TrimUvPerMeter = 0.50f;

        // --------------------------------------------------- esquema JSON HF_P00_ARCH_1

#pragma warning disable 0649
        [Serializable]
        internal sealed class P00ArchFile
        {
            public string schema;
            public float[] extentXZ;
            public P00Room[] rooms;
            public P00Link[] links;
            public P00Transition[] transitions;
            public P00Gate[] gates;
            public P00WallRun[] wallRuns;
            public P00Object[] objects;
            public P00Anchor[] anchors;
            public P00Spawn[] spawns;
            public P00Actor[] actors;
            public P00Light[] lights;
        }

        [Serializable]
        internal sealed class P00Room
        {
            public string id, title, role, notes, roofType;
            public float[] center, sizeXZ, bounds;
            public float floorY, clearHeight, springHeight, wallThickness, floorSlabThickness, roofThickness;
            public int vaultSegments;
            public P00Opening[] openings;
            public string[] objects;
            public string[] surfaceOverrides;
            public P00SpecialGeometry specialGeometry;
        }

        [Serializable]
        internal sealed class P00Opening
        {
            public string link, side, shape;
            public Vector2 centerXZ;
            public float width, height, jambHeight;
        }

        [Serializable]
        internal sealed class P00SpecialGeometry
        {
            public float[] waterBounds;
            public float visualDepth;
            public float walkableY;
            public float[] openRoofXZ;
            public float[] duelBounds;
        }

        [Serializable]
        internal sealed class P00Link
        {
            public string id, a, b, gate, kind, axis;
            public Vector2 startXZ, endXZ;
            public float[] bounds;
            public float length, clearWidth, clearHeight, wallThickness, floorYStart, floorYEnd;
            public Vector2[] floorProfileAlongAxis;
        }

        [Serializable]
        internal sealed class P00Transition
        {
            public string id, link, kind;
            public float[] start, end, bounds;
            public float width, run, rise, slopeDegrees, railHeight, railThickness;
            public int risers;
            public float riser, tread;
            public bool rails;
        }

        [Serializable]
        internal sealed class P00Gate
        {
            public string id, link, axis, kind, initial, condition;
            public float[] position;
            public float width, height, depth, barWidth, barPitch, openTravel, openTime, leafWidth, leafTravel;
            public int leafCount;
        }

        [Serializable]
        internal sealed class P00WallRun
        {
            public string zone, side, axis;
            public float fixedCoord; // mapeado desde "fixed" (palabra reservada en C#)
            public float fromM, toM, thickness, baseY, height;
        }

        [Serializable]
        internal sealed class P00Object
        {
            public string id, zone, kind;
            public float[] position, size;
            public float yaw;
            public bool blocking;
        }

        [Serializable]
        internal sealed class P00Anchor
        {
            public string region, zone, id, kind;
            public float[] position;
        }

        [Serializable]
        internal sealed class P00Spawn
        {
            public string region, id;
            public float[] position;
            public float yaw;
        }

        [Serializable]
        internal sealed class P00Actor
        {
            public string id, zone, species, role;
            public float[] position;
            public float yaw;
            public Vector2[] patrolXZ;
        }

        [Serializable]
        internal sealed class P00Light
        {
            public string id, zone, color, mode;
            public float[] position;
            public float range, intensityRelative;
        }
#pragma warning restore 0649

        internal struct ChapelRoots
        {
            public Transform SceneRoot;
            public Transform Lighting;
            public Transform ArchPrimary;
            public Transform ArchTrim;
            public Transform Props;
            public Transform VfxAudio;
            public Transform Colliders;
            public Transform Gameplay;
        }

        internal static P00ArchFile LoadP00Arch()
        {
            if (!File.Exists(P00ArchJsonPath))
                throw new FileNotFoundException("Falta el expediente métrico P00: " + P00ArchJsonPath);
            string raw = File.ReadAllText(P00ArchJsonPath, Encoding.UTF8);
            // "fixed" es palabra reservada en C#; lo renombramos a "fixedCoord" al deserializar.
            raw = raw.Replace("\"fixed\":", "\"fixedCoord\":");
            // Convertir pares numéricos [a, b] (que no sean parte de ternas/cuádruplas) a {"x":a,"y":b} para JsonUtility
            // solo en campos Vector2 / Vector2[]: centerXZ, startXZ, endXZ, floorProfileAlongAxis, patrolXZ.
            raw = Regex.Replace(raw,
                @"(""(?:centerXZ|startXZ|endXZ)"":\s*)\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]",
                "$1{\"x\":$2,\"y\":$3}");
            raw = Regex.Replace(raw,
                @"(""(?:floorProfileAlongAxis|patrolXZ)"":\s*\[(?:\s*\[[^\]]+\]\s*,?)+?\s*\])",
                m => Regex.Replace(m.Value, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]", "{\"x\":$1,\"y\":$2}"));

            var data = JsonUtility.FromJson<P00ArchFile>(raw);
            if (data == null || data.schema != "HF_P00_ARCH_1")
                throw new Exception("Esquema JSON P00 inválido en " + P00ArchJsonPath);
            return data;
        }

        [MenuItem("Hollow Fable/P00 Capilla Maestra/Validar JSON (Dry Run)")]
        public static void ValidateP00ArchMenu()
        {
            var d = LoadP00Arch();
            var sb = new StringBuilder();
            ValidateP00Contract(d, sb);
            Debug.Log("[P00 Master] Dry-run OK:\n" + sb);
        }

        static void ValidateP00Contract(P00ArchFile d, StringBuilder report)
        {
            report.AppendLine($"[P00 HF_P00_ARCH_1] rooms={d.rooms.Length}, links={d.links.Length}, transitions={d.transitions.Length}, " +
                              $"gates={d.gates.Length}, wallRuns={d.wallRuns.Length}, objects={d.objects.Length}, " +
                              $"anchors={d.anchors.Length}, spawns={d.spawns.Length}, actors={d.actors.Length}, lights={d.lights.Length}");
            if (d.rooms.Length != 13 || d.links.Length != 13 || d.transitions.Length != 5 || d.gates.Length != 5 || d.objects.Length != 116)
                throw new Exception("Recuento de entidades en P00 JSON no coincide con el contrato A00–A24.");
        }

        // --------------------------------------------------- generador de mallas con UV en metros reales

        internal sealed class WorldMeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public bool IsEmpty => _v.Count == 0;

            public void AddQuad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 desiredNormal, float uvPerMeter, Vector2? uv0 = null, Vector2? uv2 = null)
            {
                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                if (cross.sqrMagnitude < 1e-9f) return;
                Vector3 n = desiredNormal.sqrMagnitude > 1e-6f ? desiredNormal.normalized : cross.normalized;
                bool swapped = Vector3.Dot(cross, n) < 0f;
                if (swapped)
                {
                    var tmp = v1; v1 = v3; v3 = tmp;
                }

                int i = _v.Count;
                _v.Add(v0); _v.Add(v1); _v.Add(v2); _v.Add(v3);
                _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);

                if (uv0.HasValue && uv2.HasValue)
                {
                    Vector2 a = uv0.Value, b = uv2.Value;
                    _uv.Add(new Vector2(a.x, a.y));
                    _uv.Add(swapped ? new Vector2(a.x, b.y) : new Vector2(b.x, a.y));
                    _uv.Add(new Vector2(b.x, b.y));
                    _uv.Add(swapped ? new Vector2(b.x, a.y) : new Vector2(a.x, b.y));
                }
                else
                {
                    _uv.Add(ProjectWorldUV(v0, n, uvPerMeter));
                    _uv.Add(ProjectWorldUV(v1, n, uvPerMeter));
                    _uv.Add(ProjectWorldUV(v2, n, uvPerMeter));
                    _uv.Add(ProjectWorldUV(v3, n, uvPerMeter));
                }

                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void AddTri(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 desiredNormal, float uvPerMeter)
            {
                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                if (cross.sqrMagnitude < 1e-9f) return;
                Vector3 n = desiredNormal.sqrMagnitude > 1e-6f ? desiredNormal.normalized : cross.normalized;
                if (Vector3.Dot(cross, n) < 0f)
                {
                    var tmp = v1; v1 = v2; v2 = tmp;
                }
                int i = _v.Count;
                _v.Add(v0); _v.Add(v1); _v.Add(v2);
                _n.Add(n); _n.Add(n); _n.Add(n);
                _uv.Add(ProjectWorldUV(v0, n, uvPerMeter));
                _uv.Add(ProjectWorldUV(v1, n, uvPerMeter));
                _uv.Add(ProjectWorldUV(v2, n, uvPerMeter));
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            public void AddWorldBox(Vector3 min, Vector3 max, float uvPerMeter, bool top = true, bool bottom = true,
                                    bool north = true, bool south = true, bool east = true, bool west = true)
            {
                if (max.x - min.x < 1e-4f || max.y - min.y < 1e-4f || max.z - min.z < 1e-4f) return;
                if (top)
                    AddQuad(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z),
                            new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z), Vector3.up, uvPerMeter);
                if (bottom)
                    AddQuad(new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                            new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z), Vector3.down, uvPerMeter);
                if (north)
                    AddQuad(new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                            new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z), Vector3.forward, uvPerMeter);
                if (south)
                    AddQuad(new Vector3(min.x, min.y, min.z), new Vector3(min.x, max.y, min.z),
                            new Vector3(max.x, max.y, min.z), new Vector3(max.x, min.y, min.z), Vector3.back, uvPerMeter);
                if (east)
                    AddQuad(new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z),
                            new Vector3(max.x, max.y, max.z), new Vector3(max.x, min.y, max.z), Vector3.right, uvPerMeter);
                if (west)
                    AddQuad(new Vector3(min.x, min.y, min.z), new Vector3(min.x, min.y, max.z),
                            new Vector3(min.x, max.y, max.z), new Vector3(min.x, max.y, min.z), Vector3.left, uvPerMeter);
            }

            static Vector2 ProjectWorldUV(Vector3 p, Vector3 n, float s)
            {
                Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                // Superficie predominantemente horizontal (suelos, rampas, bóvedas suaves): proyectar en X-Z
                if (an.y >= an.x && an.y >= an.z)
                    return new Vector2(p.x * s, p.z * s);
                // Muro E/O (normal X): proyectar en Z-Y
                if (an.x >= an.z)
                    return new Vector2(p.z * s, p.y * s);
                // Muro N/S (normal Z): proyectar en X-Y
                return new Vector2(p.x * s, p.y * s);
            }

            public Mesh ToMesh(Vector3 localOrigin)
            {
                var m = new Mesh();
                if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                var lv = new Vector3[_v.Count];
                for (int i = 0; i < _v.Count; i++) lv[i] = _v[i] - localOrigin;
                m.SetVertices(lv);
                m.SetNormals(_n);
                m.SetUVs(0, _uv);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static GameObject BakeVisualMesh(string key, string objName, Transform parent, Vector3 origin, WorldMeshBuilder b, string matName)
        {
            if (b.IsEmpty) return null;
            var mesh = K.SaveCustomMesh("P00", key, b.ToMesh(origin));
            return Part(objName, parent, mesh, matName, origin);
        }

        static BoxCollider AddStaticBoxCollider(Transform collidersRoot, string name, Vector3 center, Vector3 size, Quaternion rot = default)
        {
            if (size.x < 1e-3f || size.y < 1e-3f || size.z < 1e-3f) return null;
            var go = new GameObject(name);
            go.transform.SetParent(collidersRoot, false);
            go.transform.SetPositionAndRotation(center, rot.w == 0f && rot.x == 0f && rot.y == 0f && rot.z == 0f ? Quaternion.identity : rot);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            return bc;
        }

        // --------------------------------------------------- sustracción 2D y teselado modular <= 6 m

        static Rect BoundsToRect(float[] b) => Rect.MinMaxRect(b[0], b[1], b[2], b[3]);

        static List<Rect> SubtractRects(Rect source, IEnumerable<Rect> cutouts)
        {
            var list = new List<Rect> { source };
            foreach (var cut in cutouts)
            {
                var next = new List<Rect>();
                foreach (var r in list)
                {
                    float ix0 = Mathf.Max(r.xMin, cut.xMin), ix1 = Mathf.Min(r.xMax, cut.xMax);
                    float iy0 = Mathf.Max(r.yMin, cut.yMin), iy1 = Mathf.Min(r.yMax, cut.yMax);
                    if (ix1 - ix0 <= 1e-3f || iy1 - iy0 <= 1e-3f)
                    {
                        next.Add(r);
                        continue;
                    }
                    if (iy0 - r.yMin > 1e-3f) next.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, iy0));
                    if (r.yMax - iy1 > 1e-3f) next.Add(Rect.MinMaxRect(r.xMin, iy1, r.xMax, r.yMax));
                    if (ix0 - r.xMin > 1e-3f) next.Add(Rect.MinMaxRect(r.xMin, iy0, ix0, iy1));
                    if (r.xMax - ix1 > 1e-3f) next.Add(Rect.MinMaxRect(ix1, iy0, r.xMax, iy1));
                }
                list = next;
            }
            return list;
        }

        static IEnumerable<Rect> SubdivideRect(Rect r, float maxSpan)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt(r.width / maxSpan));
            int nz = Mathf.Max(1, Mathf.CeilToInt(r.height / maxSpan));
            float dx = r.width / nx, dz = r.height / nz;
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                yield return new Rect(r.xMin + ix * dx, r.yMin + iz * dz, dx, dz);
            }
        }

        // --------------------------------------------------- selección de materiales por zona

        static string FloorMatForZone(string zoneId)
        {
            switch (zoneId)
            {
                case "C02":
                case "C03":
                case "C09": return "P00_FlagstoneCold";
                case "C05":
                case "C06":
                case "C07": return "P00_FlagstoneViolet";
                case "C-S1":
                case "C-S2":
                case "C-S3":
                case "C04":
                case "C08": return "P00_FlagstoneWarm";
                default: return "P00_Flagstone";
            }
        }

        static string WallMatForZone(string zoneId)
        {
            switch (zoneId)
            {
                case "C02":
                case "C03":
                case "C09": return "P00_StoneCold";
                case "C05":
                case "C06":
                case "C07": return "P00_StoneViolet";
                case "C-S1":
                case "C-S2":
                case "C-S3":
                case "C04":
                case "C08": return "P00_StoneWarm";
                default: return "P00_StoneWet";
            }
        }

        // --------------------------------------------------- entrada maestra de escena P00

        static string BuildChapelMasterScene(StringBuilder report)
        {
            var data = LoadP00Arch();
            ValidateP00Contract(data, report);

            var scene = NewScene("SilentChapel", out var world);
            // Crear los 7 grupos raíz exactos de la jerarquía maestra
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

            // Atmósfera nocturna saturada cobalto/índigo/violeta (Docs/ArtReferences + Referencias_P00)
            var atmoProfile = BuildChapelMasterProfile();
            var atmo = Atmosphere(atmoProfile);
            atmo.transform.SetParent(roots.Lighting, true);
            var sun = RenderSettings.sun;
            if (sun != null) sun.transform.SetParent(roots.Lighting, true);
            BuildSkyEyes(roots.Lighting, new Vector3(60f, 0f, 60f)); // centrados sobre el claustro abierto C02

            var roomsById = data.rooms.ToDictionary(r => r.id);
            var transRects = data.transitions.Select(t => BoundsToRect(t.bounds)).ToList();

            // FASE 1 + FASE 2: Arquitectura primaria + enmarcado modular + colisionadores limpios
            BuildChapelRoomsAndFloors(data, roots, transRects);
            BuildChapelLinks(data, roots, roomsById, transRects);
            BuildChapelTransitions(data, roots, roomsById);
            BuildChapelWallsAndOpenings(data, roots, roomsById);
            BuildChapelVaultsAndCloister(data, roots);

            // FASE 2 (luces) + FASE 3: 116 piezas, 5 cierres, 17 anclas, 6 spawns, 12 actores, VFX y Audio 3D
            BuildChapelMasterLighting(data, roots);
            BuildChapelMasterPropsAndWater(data, roots);
            BuildChapelMasterGates(data, roots);
            BuildChapelMasterGameplayAndActors(data, roots);
            BuildChapelMasterVfxAndAudio(data, roots);

            // NavMesh continuo sobre 05_Colliders + jugador y cámara
            BakeChapelNavMesh(roots);
            Place(_pRemnant, roots.Gameplay, Vector3.zero);

            var startSpawn = data.spawns.First(s => s.id == "START_C00");
            PlayerAndCamera(roots.Gameplay, V(startSpawn.position), startSpawn.yaw);

            // Auditoría técnica automática (raycasts, spawns, anti-flotación, anti-coplanaridad, luces URP <= 4)
            AuditChapelMaster(data, roots, report);

            return Save(scene, "SilentChapel");
        }

        static AtmosphereProfile BuildChapelMasterProfile() => Profile("Capilla", p =>
        {
            // Cielo nocturno cobalto/índigo abisal y niebla interior azul-violácea saturada (24–64 m)
            p.fogColor = H(0x1D2248);
            p.fogStart = 22f;
            p.fogEnd = 64f;
            p.ambientSky = H(0x525AA8);
            p.ambientEquator = H(0x383462);
            p.ambientGround = H(0x191528);
            p.skyZenith = H(0x0B0938);
            p.skyMid = H(0x1E195C);
            p.skyGround = H(0x0D0A1C);
            p.cloudShadow = H(0x18153E);
            p.cloudLit = H(0x372EA8);
            p.cloudRim = H(0x8868DA);
            p.cobalt = H(0x2318C8);
            p.nebula = H(0x3D1858);
            p.nebulaAmount = 0.38f;
            p.stars = 0.80f;
            p.cloudCover = 0.48f;
            p.moonDirection = new Vector3(-0.22f, 0.56f, 0.80f);
            p.moonSize = 0.0048f;
            p.moonLight = H(0x8E98E8);
            p.moonLightIntensity = 0.42f;
            // Multiplicadores unitarios para que nuestros radios e intensidades URP por sala sean exactos
            p.warmLight = H(0xF09644);
            p.warmIntensity = 1.0f;
            p.warmRange = 1.0f;
            // Contraluz frío para recortar siempre la armadura negra (#08070B/#15131C) del Desnombrado
            p.rimColor = H(0x8C96FF);
            p.rimIntensity = 1.15f;
            p.audioSnapshot = "Interior";
            p.windVolume = 0.10f;
            p.droneVolume = 0.14f;
            p.reverb = AudioReverbPreset.StoneCorridor;
        });

        // --------------------------------------------------- suelos de salas (con recortes exactos)

        static void BuildChapelRoomsAndFloors(P00ArchFile data, ChapelRoots roots, List<Rect> transRects)
        {
            var floorsParent = Node("Rooms_Floors", roots.ArchPrimary, Vector3.zero).transform;
            var colParent = Node("Col_Rooms_Floors", roots.Colliders, Vector3.zero).transform;

            foreach (var r in data.rooms)
            {
                // Marcador lógico de zona en 06_Gameplay para compatibilidad con AutoCapture (Marker(zoneId))
                var zoneMarkerGo = Node("Zona_" + r.id, roots.Gameplay, V(r.center));
                var lm = zoneMarkerGo.AddComponent<LevelMarker>();
                lm.id = r.id;
                lm.kind = r.role;
                lm.notes = r.title + ". " + r.notes;
                lm.size = new Vector3(r.sizeXZ[0], r.clearHeight, r.sizeXZ[1]);

                Rect roomRect = BoundsToRect(r.bounds);
                float slabT = Mathf.Max(0.35f, r.floorSlabThickness);

                // Colisiones de pavimento: sustraer solo las 5 transiciones (en C02 el agua mantiene colisión plana Y=0)
                var colPieces = SubtractRects(roomRect, transRects);
                int ci = 0;
                foreach (var cp in colPieces)
                {
                    AddStaticBoxCollider(colParent, $"Col_Floor_{r.id}_{ci++}",
                        new Vector3(cp.center.x, r.floorY - slabT * 0.5f, cp.center.y),
                        new Vector3(cp.width, slabT, cp.height));
                }

                // Pavimento visual: en C02 también recortar el cuenco de agua para que se vea el fondo a Y=-0,15
                var visualCuts = new List<Rect>(transRects);
                if (r.id == "C02" && r.specialGeometry?.waterBounds != null && r.specialGeometry.waterBounds.Length == 4)
                    visualCuts.Add(BoundsToRect(r.specialGeometry.waterBounds));

                var visPieces = SubtractRects(roomRect, visualCuts);
                var roomFloorNode = Node("Floor_" + r.id, floorsParent, Vector3.zero).transform;
                string fMat = FloorMatForZone(r.id);
                int mi = 0;
                foreach (var vp in visPieces)
                {
                    foreach (var tile in SubdivideRect(vp, ModuleMaxSpan))
                    {
                        var mb = new WorldMeshBuilder();
                        Vector3 min = new Vector3(tile.xMin, r.floorY - slabT, tile.yMin);
                        Vector3 max = new Vector3(tile.xMax, r.floorY, tile.yMax);
                        mb.AddWorldBox(min, max, FloorUvPerMeter, top: true, bottom: false,
                                       north: true, south: true, east: true, west: true);
                        Vector3 origin = new Vector3(tile.center.x, r.floorY, tile.center.y);
                        BakeVisualMesh($"floor_{r.id}_{mi}", $"Tile_{r.id}_{mi}", roomFloorNode, origin, mb, fMat);
                        mi++;
                    }
                }
            }
        }

        // --------------------------------------------------- enlaces L00–L12 (suelos planos, muros laterales y bóvedas)

        static void BuildChapelLinks(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms, List<Rect> transRects)
        {
            var linksParent = Node("Links_Corridors", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Links_Trim", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Links", roots.Colliders, Vector3.zero).transform;

            foreach (var k in data.links)
            {
                var kNode = Node("Link_" + k.id + "_" + k.a + "_" + k.b, linksParent, Vector3.zero).transform;
                Rect kr = BoundsToRect(k.bounds);
                bool alongZ = k.axis == "Z";
                string fMat = FloorMatForZone(k.b);
                string wMat = WallMatForZone(k.a);
                float wt = Mathf.Max(0.65f, k.wallThickness);

                // 1) Tramos horizontales del perfil del enlace (los tramos inclinados los construye BuildChapelTransitions)
                var prof = k.floorProfileAlongAxis;
                if (prof != null && prof.Length >= 2)
                {
                    int segIdx = 0;
                    for (int i = 0; i + 1 < prof.Length; i++)
                    {
                        float c0 = prof[i].x, y0 = prof[i].y;
                        float c1 = prof[i + 1].x, y1 = prof[i + 1].y;
                        float lo = Mathf.Min(c0, c1), hi = Mathf.Max(c0, c1);
                        if (hi - lo < 1e-3f) continue;

                        if (Mathf.Abs(y1 - y0) < 1e-3f)
                        {
                            Rect segRect = alongZ
                                ? Rect.MinMaxRect(kr.xMin, lo, kr.xMax, hi)
                                : Rect.MinMaxRect(lo, kr.yMin, hi, kr.yMax);

                            foreach (var sub in SubtractRects(segRect, transRects))
                            {
                                AddStaticBoxCollider(colParent, $"Col_LinkFloor_{k.id}_{segIdx}",
                                    new Vector3(sub.center.x, y0 - 0.20f, sub.center.y),
                                    new Vector3(sub.width, 0.40f, sub.height));

                                int ti = 0;
                                foreach (var tile in SubdivideRect(sub, ModuleMaxSpan))
                                {
                                    var mb = new WorldMeshBuilder();
                                    mb.AddWorldBox(new Vector3(tile.xMin, y0 - 0.40f, tile.yMin),
                                                   new Vector3(tile.xMax, y0, tile.yMax), FloorUvPerMeter, bottom: false);
                                    BakeVisualMesh($"link_fl_{k.id}_{segIdx}_{ti}", $"Floor_{segIdx}_{ti}",
                                        kNode, new Vector3(tile.center.x, y0, tile.center.y), mb, fMat);
                                    ti++;
                                }
                                segIdx++;
                            }
                        }

                        // 2) Muros laterales de 0,65 m y bóveda de 6 paños siguiendo el perfil exacto (sin tapas en extremos)
                        float yAtLo = c0 <= c1 ? y0 : y1;
                        float yAtHi = c0 <= c1 ? y1 : y0;
                        BuildLinkShellSegment(k, kNode, trimParent, colParent, i, lo, hi, yAtLo, yAtHi, wt, wMat);
                    }
                }
            }
        }

        static void BuildLinkShellSegment(P00Link k, Transform kNode, Transform trimParent, Transform colParent,
                                          int idx, float lo, float hi, float yLo, float yHi, float wt, string wMat)
        {
            Rect kr = BoundsToRect(k.bounds);
            bool alongZ = k.axis == "Z";
            float ch = Mathf.Max(4.25f, k.clearHeight);
            float spring = ch - 0.90f;
            float baseBottom = Mathf.Min(yLo, yHi) - 0.65f;
            float topMax = Mathf.Max(yLo, yHi) + ch + 0.65f;

            int chunks = Mathf.Max(1, Mathf.CeilToInt((hi - lo) / ModuleMaxSpan));
            for (int c = 0; c < chunks; c++)
            {
                float t0 = (float)c / chunks, t1 = (float)(c + 1) / chunks;
                float a0 = Mathf.Lerp(lo, hi, t0), a1 = Mathf.Lerp(lo, hi, t1);
                float ya0 = Mathf.Lerp(yLo, yHi, t0), ya1 = Mathf.Lerp(yLo, yHi, t1);

                var wallMb = new WorldMeshBuilder();
                var vaultMb = new WorldMeshBuilder();
                var trimMb = new WorldMeshBuilder();

                if (alongZ)
                {
                    // Pared Oeste (x = kr.xMin - wt .. kr.xMin) y Este (x = kr.xMax .. kr.xMax + wt)
                    wallMb.AddWorldBox(new Vector3(kr.xMin - wt, baseBottom, a0), new Vector3(kr.xMin, topMax, a1), WallUvPerMeter);
                    wallMb.AddWorldBox(new Vector3(kr.xMax, baseBottom, a0), new Vector3(kr.xMax + wt, topMax, a1), WallUvPerMeter);

                    // Zócalos laterales siguiendo la pendiente real
                    AddSlopedTrimStripZ(trimMb, kr.xMin, kr.xMin + 0.06f, a0, a1, ya0, ya1, 0f, 0.30f);
                    AddSlopedTrimStripZ(trimMb, kr.xMax - 0.06f, kr.xMax, a0, a1, ya0, ya1, 0f, 0.30f);

                    // Bóveda de 6 paños sobre el tramo
                    const int segs = 6;
                    for (int s = 0; s < segs; s++)
                    {
                        float u0 = (float)s / segs, u1 = (float)(s + 1) / segs;
                        float x0 = Mathf.Lerp(kr.xMin, kr.xMax, u0), x1 = Mathf.Lerp(kr.xMin, kr.xMax, u1);
                        float dy0 = spring + (ch - spring) * Mathf.Sin(Mathf.PI * u0);
                        float dy1 = spring + (ch - spring) * Mathf.Sin(Mathf.PI * u1);
                        Vector3 p00 = new Vector3(x0, ya0 + dy0, a0);
                        Vector3 p01 = new Vector3(x0, ya1 + dy0, a1);
                        Vector3 p11 = new Vector3(x1, ya1 + dy1, a1);
                        Vector3 p10 = new Vector3(x1, ya0 + dy1, a0);
                        Vector3 inward = new Vector3(-(u0 + u1 - 1f) * 0.5f, -1f, 0f).normalized;
                        vaultMb.AddQuad(p00, p01, p11, p10, inward, WallUvPerMeter);
                        Vector3 upExtrados = Vector3.up * 0.45f;
                        vaultMb.AddQuad(p00 + upExtrados, p10 + upExtrados, p11 + upExtrados, p01 + upExtrados, Vector3.up, WallUvPerMeter);
                    }
                }
                else
                {
                    // Pared Sur (z = kr.yMin - wt .. kr.yMin) y Norte (z = kr.yMax .. kr.yMax + wt)
                    wallMb.AddWorldBox(new Vector3(a0, baseBottom, kr.yMin - wt), new Vector3(a1, topMax, kr.yMin), WallUvPerMeter);
                    wallMb.AddWorldBox(new Vector3(a0, baseBottom, kr.yMax), new Vector3(a1, topMax, kr.yMax + wt), WallUvPerMeter);

                    AddSlopedTrimStripX(trimMb, kr.yMin, kr.yMin + 0.06f, a0, a1, ya0, ya1, 0f, 0.30f);
                    AddSlopedTrimStripX(trimMb, kr.yMax - 0.06f, kr.yMax, a0, a1, ya0, ya1, 0f, 0.30f);

                    const int segs = 6;
                    for (int s = 0; s < segs; s++)
                    {
                        float u0 = (float)s / segs, u1 = (float)(s + 1) / segs;
                        float z0 = Mathf.Lerp(kr.yMin, kr.yMax, u0), z1 = Mathf.Lerp(kr.yMin, kr.yMax, u1);
                        float dy0 = spring + (ch - spring) * Mathf.Sin(Mathf.PI * u0);
                        float dy1 = spring + (ch - spring) * Mathf.Sin(Mathf.PI * u1);
                        Vector3 p00 = new Vector3(a0, ya0 + dy0, z0);
                        Vector3 p01 = new Vector3(a1, ya1 + dy0, z0);
                        Vector3 p11 = new Vector3(a1, ya1 + dy1, z1);
                        Vector3 p10 = new Vector3(a0, ya0 + dy1, z1);
                        Vector3 inward = new Vector3(0f, -1f, -(u0 + u1 - 1f) * 0.5f).normalized;
                        vaultMb.AddQuad(p00, p01, p11, p10, inward, WallUvPerMeter);
                        Vector3 upExtrados = Vector3.up * 0.45f;
                        vaultMb.AddQuad(p00 + upExtrados, p10 + upExtrados, p11 + upExtrados, p01 + upExtrados, Vector3.up, WallUvPerMeter);
                        // Luneto de cierre superior en los extremos del enlace X para sellar encuentro con bóveda longitudinal de sala
                        if (idx == 0 && c == 0)
                        {
                            float capBot = ya0 + 3.42f;
                            if (Mathf.Max(ya0 + dy0, ya0 + dy1) > capBot)
                                vaultMb.AddQuad(new Vector3(a0, capBot, z0), new Vector3(a0, Mathf.Max(capBot, ya0 + dy0), z0),
                                                new Vector3(a0, Mathf.Max(capBot, ya0 + dy1), z1), new Vector3(a0, capBot, z1), Vector3.right, WallUvPerMeter);
                        }
                        if (c == chunks - 1)
                        {
                            float capBot = ya1 + 3.42f;
                            if (Mathf.Max(ya1 + dy0, ya1 + dy1) > capBot)
                                vaultMb.AddQuad(new Vector3(a1, capBot, z0), new Vector3(a1, capBot, z1),
                                                new Vector3(a1, Mathf.Max(capBot, ya1 + dy1), z1), new Vector3(a1, Mathf.Max(capBot, ya1 + dy0), z0), Vector3.left, WallUvPerMeter);
                        }
                    }
                }

                Vector3 origin = alongZ
                    ? new Vector3(kr.center.x, (ya0 + ya1) * 0.5f, (a0 + a1) * 0.5f)
                    : new Vector3((a0 + a1) * 0.5f, (ya0 + ya1) * 0.5f, kr.center.y);
                BakeVisualMesh($"link_w_{k.id}_{idx}_{c}", $"SideWalls_{idx}_{c}", kNode, origin, wallMb, wMat);
                BakeVisualMesh($"link_v_{k.id}_{idx}_{c}", $"Vault_{idx}_{c}", kNode, origin, vaultMb, "P00_StoneVault");
                BakeVisualMesh($"link_t_{k.id}_{idx}_{c}", $"LinkTrim_{k.id}_{idx}_{c}", trimParent, origin, trimMb, "P00_StoneTrim");
            }

            // Colisionadores laterales y de techo limpios para el tramo completo
            float span = hi - lo;
            float midA = (lo + hi) * 0.5f;
            float wallH = topMax - baseBottom;
            float midWallY = (topMax + baseBottom) * 0.5f;
            if (alongZ)
            {
                AddStaticBoxCollider(colParent, $"Col_LinkWallW_{k.id}_{idx}", new Vector3(kr.xMin - wt * 0.5f, midWallY, midA), new Vector3(wt, wallH, span));
                AddStaticBoxCollider(colParent, $"Col_LinkWallE_{k.id}_{idx}", new Vector3(kr.xMax + wt * 0.5f, midWallY, midA), new Vector3(wt, wallH, span));
                Vector3 cA = new Vector3(kr.center.x, yLo + ch + 0.65f, lo);
                Vector3 cB = new Vector3(kr.center.x, yHi + ch + 0.65f, hi);
                AddSlopedCollider(colParent, $"Col_LinkCeil_{k.id}_{idx}", cA, cB, kr.width + wt * 2f, 0.5f);
            }
            else
            {
                AddStaticBoxCollider(colParent, $"Col_LinkWallS_{k.id}_{idx}", new Vector3(midA, midWallY, kr.yMin - wt * 0.5f), new Vector3(span, wallH, wt));
                AddStaticBoxCollider(colParent, $"Col_LinkWallN_{k.id}_{idx}", new Vector3(midA, midWallY, kr.yMax + wt * 0.5f), new Vector3(span, wallH, wt));
                Vector3 cA = new Vector3(lo, yLo + ch + 0.65f, kr.center.y);
                Vector3 cB = new Vector3(hi, yHi + ch + 0.65f, kr.center.y);
                AddSlopedCollider(colParent, $"Col_LinkCeil_{k.id}_{idx}", cA, cB, kr.height + wt * 2f, 0.5f);
            }
        }

        static void AddSlopedTrimStripZ(WorldMeshBuilder mb, float x0, float x1, float z0, float z1, float y0, float y1, float h0, float h1)
        {
            Vector3 p00 = new Vector3(x0, y0 + h0, z0), p01 = new Vector3(x0, y1 + h0, z1);
            Vector3 p11 = new Vector3(x1, y1 + h0, z1), p10 = new Vector3(x1, y0 + h0, z0);
            Vector3 q00 = new Vector3(x0, y0 + h1, z0), q01 = new Vector3(x0, y1 + h1, z1);
            Vector3 q11 = new Vector3(x1, y1 + h1, z1), q10 = new Vector3(x1, y0 + h1, z0);
            mb.AddQuad(q00, q01, q11, q10, Vector3.up, TrimUvPerMeter);
            mb.AddQuad(p10, p11, q11, q10, Vector3.right, TrimUvPerMeter);
            mb.AddQuad(p00, q00, q01, p01, Vector3.left, TrimUvPerMeter);
        }

        static void AddSlopedTrimStripX(WorldMeshBuilder mb, float z0, float z1, float x0, float x1, float y0, float y1, float h0, float h1)
        {
            Vector3 p00 = new Vector3(x0, y0 + h0, z0), p01 = new Vector3(x1, y1 + h0, z0);
            Vector3 p11 = new Vector3(x1, y1 + h0, z1), p10 = new Vector3(x0, y0 + h0, z1);
            Vector3 q00 = new Vector3(x0, y0 + h1, z0), q01 = new Vector3(x1, y1 + h1, z0);
            Vector3 q11 = new Vector3(x1, y1 + h1, z1), q10 = new Vector3(x0, y0 + h1, z1);
            mb.AddQuad(q00, q01, q11, q10, Vector3.up, TrimUvPerMeter);
            mb.AddQuad(p10, q10, q11, p11, Vector3.forward, TrimUvPerMeter);
            mb.AddQuad(p00, p01, q01, q00, Vector3.back, TrimUvPerMeter);
        }

        static void AddSlopedCollider(Transform colParent, string name, Vector3 topStart, Vector3 topEnd, float width, float thickness)
        {
            Vector3 dir = topEnd - topStart;
            float len = dir.magnitude;
            if (len < 1e-3f) return;
            Quaternion rot = Quaternion.LookRotation(dir / len, Vector3.up);
            Vector3 center = (topStart + topEnd) * 0.5f + rot * new Vector3(0f, -thickness * 0.5f, 0f);
            AddStaticBoxCollider(colParent, name, center, new Vector3(width, thickness, len), rot);
        }

        // --------------------------------------------------- las 5 transiciones (R00, R01, E04, E05, R08)

        static void BuildChapelTransitions(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var transParent = Node("Transitions_Ramps_Stairs", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Transitions_Rails", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Transitions", roots.Colliders, Vector3.zero).transform;

            foreach (var tr in data.transitions)
            {
                Vector3 a = V(tr.start), b = V(tr.end);
                Rect tb = BoundsToRect(tr.bounds);
                bool alongZ = Mathf.Abs(b.z - a.z) >= Mathf.Abs(b.x - a.x);
                var tNode = Node("Trans_" + tr.id, transParent, Vector3.zero).transform;

                // Rampa física suave continua para TODAS las transiciones (incluidas escaleras E04 y E05: cero atascos de CharacterController)
                AddSlopedCollider(colParent, "Col_Ramp_" + tr.id, a, b, tr.width, 0.45f);

                float minY = Mathf.Min(a.y, b.y) - 0.6f;

                if (tr.kind == "stairs")
                {
                    // Malla escalonada visible exacta: 15 peldaños de 0,20 × 0,40 m
                    int steps = Mathf.Max(1, tr.risers);
                    var stairMb = new WorldMeshBuilder();
                    var trimMb = new WorldMeshBuilder();
                    bool ascending = b.y >= a.y;

                    for (int s = 0; s < steps; s++)
                    {
                        float f0 = (float)s / steps, f1 = (float)(s + 1) / steps;
                        Vector3 p0 = Vector3.Lerp(a, b, f0);
                        Vector3 p1 = Vector3.Lerp(a, b, f1);
                        float stepTopY = ascending ? (a.y + (s + 1) * tr.riser) : (a.y - s * tr.riser);

                        if (alongZ)
                        {
                            float zLo = Mathf.Min(p0.z, p1.z), zHi = Mathf.Max(p0.z, p1.z);
                            stairMb.AddWorldBox(new Vector3(tb.xMin, minY, zLo), new Vector3(tb.xMax, stepTopY, zHi), FloorUvPerMeter, bottom: false);
                            // Bocel de piedra tallada en la nariz de cada peldaño
                            float noseZ = ascending == (b.z > a.z) ? zLo : zHi - 0.06f;
                            trimMb.AddWorldBox(new Vector3(tb.xMin, stepTopY - 0.05f, noseZ),
                                               new Vector3(tb.xMax, stepTopY + 0.002f, noseZ + 0.06f), TrimUvPerMeter, bottom: false);
                        }
                        else
                        {
                            float xLo = Mathf.Min(p0.x, p1.x), xHi = Mathf.Max(p0.x, p1.x);
                            stairMb.AddWorldBox(new Vector3(xLo, minY, tb.yMin), new Vector3(xHi, stepTopY, tb.yMax), FloorUvPerMeter, bottom: false);
                            float noseX = ascending == (b.x > a.x) ? xLo : xHi - 0.06f;
                            trimMb.AddWorldBox(new Vector3(noseX, stepTopY - 0.05f, tb.yMin),
                                               new Vector3(noseX + 0.06f, stepTopY + 0.002f, tb.yMax), TrimUvPerMeter, bottom: false);
                        }
                    }
                    Vector3 origin = (a + b) * 0.5f;
                    BakeVisualMesh("stairs_" + tr.id, "Steps_" + tr.id, tNode, origin, stairMb, "P00_FlagstoneWarm");
                    BakeVisualMesh("stairs_trim_" + tr.id, "StepNosing_" + tr.id, trimParent, origin, trimMb, "P00_StoneTrim");
                }
                else
                {
                    // Rampa de losa inclinada (R00, R01, R08) con muros de tímpano inferior para cero huecos laterales
                    var rampMb = new WorldMeshBuilder();
                    int chunks = Mathf.Max(1, Mathf.CeilToInt(tr.run / 4.0f));
                    for (int c = 0; c < chunks; c++)
                    {
                        float t0 = (float)c / chunks, t1 = (float)(c + 1) / chunks;
                        Vector3 p0 = Vector3.Lerp(a, b, t0), p1 = Vector3.Lerp(a, b, t1);
                        if (alongZ)
                        {
                            bool fwd = p1.z >= p0.z;
                            float z0 = fwd ? p0.z : p1.z, z1 = fwd ? p1.z : p0.z;
                            float y0 = fwd ? p0.y : p1.y, y1 = fwd ? p1.y : p0.y;
                            Vector3 tl0 = new Vector3(tb.xMin, y0, z0), tl1 = new Vector3(tb.xMin, y1, z1);
                            Vector3 tr1 = new Vector3(tb.xMax, y1, z1), tr0 = new Vector3(tb.xMax, y0, z0);
                            Vector3 bl0 = new Vector3(tb.xMin, minY, z0), bl1 = new Vector3(tb.xMin, minY, z1);
                            Vector3 br1 = new Vector3(tb.xMax, minY, z1), br0 = new Vector3(tb.xMax, minY, z0);
                            rampMb.AddQuad(tl0, tl1, tr1, tr0, Vector3.up, FloorUvPerMeter);
                            rampMb.AddQuad(bl0, tl0, tl1, bl1, Vector3.left, WallUvPerMeter);
                            rampMb.AddQuad(br0, br1, tr1, tr0, Vector3.right, WallUvPerMeter);
                            rampMb.AddQuad(bl0, br0, tr0, tl0, Vector3.back, WallUvPerMeter);
                            rampMb.AddQuad(bl1, tl1, tr1, br1, Vector3.forward, WallUvPerMeter);
                        }
                    }
                    BakeVisualMesh("ramp_" + tr.id, "Ramp_" + tr.id, tNode, (a + b) * 0.5f, rampMb,
                        tr.id == "R08" ? "P00_FlagstoneWarm" : "P00_Flagstone");

                    // Petos / barandas laterales (1,20 × 0,15 m) fuera del ancho libre allí donde la rampa penetra en una sala
                    if (tr.rails && alongZ)
                        BuildRampRoomRails(tr, data, trimParent, colParent);
                }
            }
        }

        static void BuildRampRoomRails(P00Transition tr, P00ArchFile data, Transform trimParent, Transform colParent)
        {
            Vector3 a = V(tr.start), b = V(tr.end);
            Rect tb = BoundsToRect(tr.bounds);
            float zMin = Mathf.Min(a.z, b.z), zMax = Mathf.Max(a.z, b.z);
            float yAtZMin = a.z <= b.z ? a.y : b.y;
            float yAtZMax = a.z <= b.z ? b.y : a.y;
            float rt = Mathf.Max(0.15f, tr.railThickness);
            float rh = Mathf.Max(1.20f, tr.railHeight);

            // Detectar tramos de Z que están dentro de una sala (donde hay diferencia de cota con el pavimento lateral)
            foreach (var r in data.rooms)
            {
                Rect rb = BoundsToRect(r.bounds);
                float oz0 = Mathf.Max(zMin, rb.yMin), oz1 = Mathf.Min(zMax, rb.yMax);
                if (oz1 - oz0 <= 0.1f) continue;

                float t0 = (oz0 - zMin) / (zMax - zMin);
                float t1 = (oz1 - zMin) / (zMax - zMin);
                float ry0 = Mathf.Lerp(yAtZMin, yAtZMax, t0);
                float ry1 = Mathf.Lerp(yAtZMin, yAtZMax, t1);
                float baseFloor = Mathf.Min(r.floorY, Mathf.Min(ry0, ry1)) - 0.1f;

                var railMb = new WorldMeshBuilder();
                foreach (int side in new[] { -1, 1 })
                {
                    // Colocados justo por fuera de tb.xMin..tb.xMax para conservar íntegros los 5 m / 7 m útiles
                    float x0 = side < 0 ? tb.xMin - rt : tb.xMax;
                    float x1 = side < 0 ? tb.xMin : tb.xMax + rt;

                    // Peto que protege el foso de la rampa y desciende suavemente a bordillo bajo (0,22 m) al enrasar con el pavimento
                    float drop0 = Mathf.Abs(r.floorY - ry0), drop1 = Mathf.Abs(r.floorY - ry1);
                    float top0 = Mathf.Max(ry0, r.floorY) + Mathf.Lerp(0.20f, 0.62f, Mathf.Clamp01(drop0 / 1.1f));
                    float top1 = Mathf.Max(ry1, r.floorY) + Mathf.Lerp(0.20f, 0.62f, Mathf.Clamp01(drop1 / 1.1f));

                    Vector3 b00 = new Vector3(x0, baseFloor, oz0), b01 = new Vector3(x0, baseFloor, oz1);
                    Vector3 b11 = new Vector3(x1, baseFloor, oz1), b10 = new Vector3(x1, baseFloor, oz0);
                    Vector3 u00 = new Vector3(x0, top0, oz0), u01 = new Vector3(x0, top1, oz1);
                    Vector3 u11 = new Vector3(x1, top1, oz1), u10 = new Vector3(x1, top0, oz0);

                    railMb.AddQuad(u00, u01, u11, u10, Vector3.up, TrimUvPerMeter);
                    railMb.AddQuad(b00, u00, u01, b01, Vector3.left, TrimUvPerMeter);
                    railMb.AddQuad(b10, b11, u11, u10, Vector3.right, TrimUvPerMeter);
                    railMb.AddQuad(b00, b10, u10, u00, Vector3.back, TrimUvPerMeter);
                    railMb.AddQuad(b01, u01, u11, b11, Vector3.forward, TrimUvPerMeter);

                    AddSlopedCollider(colParent, $"Col_Rail_{tr.id}_{r.id}_{(side < 0 ? "W" : "E")}",
                        new Vector3((x0 + x1) * 0.5f, top0, oz0),
                        new Vector3((x0 + x1) * 0.5f, top1, oz1),
                        rt, Mathf.Max(0.8f, Mathf.Max(top0, top1) - baseFloor));
                }
                BakeVisualMesh($"rail_{tr.id}_{r.id}", $"Rail_{tr.id}_{r.id}", trimParent,
                    new Vector3(tb.center.x, r.floorY, (oz0 + oz1) * 0.5f), railMb, "P00_StoneTrim");
            }
        }

        // --------------------------------------------------- los 78 wallRuns + vanos, dinteles de 6 facetas y pilastras

        static float ThresholdFloorY(P00ArchFile data, P00Room room, P00Opening op)
        {
            Vector2 p = op.centerXZ;
            foreach (var tr in data.transitions)
            {
                Rect tb = BoundsToRect(tr.bounds);
                if (p.x >= tb.xMin - 0.1f && p.x <= tb.xMax + 0.1f && p.y >= tb.yMin - 0.1f && p.y <= tb.yMax + 0.1f)
                {
                    Vector3 a = V(tr.start), b = V(tr.end);
                    bool alongZ = Mathf.Abs(b.z - a.z) >= Mathf.Abs(b.x - a.x);
                    float t = alongZ
                        ? Mathf.InverseLerp(a.z, b.z, p.y)
                        : Mathf.InverseLerp(a.x, b.x, p.x);
                    return Mathf.Lerp(a.y, b.y, t);
                }
            }
            return room.floorY;
        }

        static void BuildChapelWallsAndOpenings(P00ArchFile data, ChapelRoots roots, Dictionary<string, P00Room> rooms)
        {
            var wallsParent = Node("Rooms_Walls", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Rooms_WallTrim_And_Arches", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Walls", roots.Colliders, Vector3.zero).transform;

            int wrIdx = 0;
            foreach (var wr in data.wallRuns)
            {
                var room = rooms[wr.zone];
                Rect rb = BoundsToRect(room.bounds);
                float t = wr.thickness;
                float lo = Mathf.Min(wr.fromM, wr.toM), hi = Mathf.Max(wr.fromM, wr.toM);

                // En muros N y S, extender hacia el exterior en las esquinas de la sala para cerrar a tope sin rendijas
                if (wr.axis == "X")
                {
                    if (Mathf.Abs(lo - rb.xMin) < 0.02f) lo -= t;
                    if (Mathf.Abs(hi - rb.xMax) < 0.02f) hi += t;
                }

                float x0, x1, z0, z1;
                if (wr.side == "W") { x0 = wr.fixedCoord - t; x1 = wr.fixedCoord; z0 = lo; z1 = hi; }
                else if (wr.side == "E") { x0 = wr.fixedCoord; x1 = wr.fixedCoord + t; z0 = lo; z1 = hi; }
                else if (wr.side == "S") { z0 = wr.fixedCoord - t; z1 = wr.fixedCoord; x0 = lo; x1 = hi; }
                else { z0 = wr.fixedCoord; z1 = wr.fixedCoord + t; x0 = lo; x1 = hi; } // N

                // Extender la base del muro hacia abajo si hay rampa más baja, y arriba hasta cubrir arranque/bóveda
                float yBottom = wr.baseY - 0.65f;
                float yTop = wr.baseY + Mathf.Max(wr.height, room.springHeight) + 0.15f;
                if (room.roofType == "open_cloister_with_side_galleries")
                    yTop = wr.baseY + room.clearHeight + 0.45f;

                AddStaticBoxCollider(colParent, $"Col_Wall_{wr.zone}_{wr.side}_{wrIdx}",
                    new Vector3((x0 + x1) * 0.5f, (yBottom + yTop) * 0.5f, (z0 + z1) * 0.5f),
                    new Vector3(x1 - x0, yTop - yBottom, z1 - z0));

                string wMat = WallMatForZone(wr.zone);
                float span = wr.axis == "X" ? (x1 - x0) : (z1 - z0);
                int chunks = Mathf.Max(1, Mathf.CeilToInt(span / ModuleMaxSpan));
                for (int c = 0; c < chunks; c++)
                {
                    float f0 = (float)c / chunks, f1 = (float)(c + 1) / chunks;
                    Vector3 min = wr.axis == "X"
                        ? new Vector3(Mathf.Lerp(x0, x1, f0), yBottom, z0)
                        : new Vector3(x0, yBottom, Mathf.Lerp(z0, z1, f0));
                    Vector3 max = wr.axis == "X"
                        ? new Vector3(Mathf.Lerp(x0, x1, f1), yTop, z1)
                        : new Vector3(x1, yTop, Mathf.Lerp(z0, z1, f1));

                    var mb = new WorldMeshBuilder();
                    mb.AddWorldBox(min, max, WallUvPerMeter);
                    BakeVisualMesh($"wall_{wr.zone}_{wrIdx}_{c}", $"Wall_{wr.zone}_{wr.side}_{wrIdx}_{c}",
                        wallsParent, (min + max) * 0.5f, mb, wMat);
                }

                // Zócalo inferior (0,34 m) e imposta superior (0,22 m en springHeight) en la cara interior del muro
                BuildInnerWallTrim(wr, room, trimParent, wrIdx);
                wrIdx++;
            }

            // Construir dinteles arqueados de 6 facetas, macizos superiores, jambas y arquivoltas sobre cada vano
            foreach (var room in data.rooms)
            {
                if (room.openings == null) continue;
                int opIdx = 0;
                foreach (var op in room.openings)
                {
                    BuildArchedOpening(data, room, op, opIdx++, wallsParent, trimParent, colParent);
                }
            }
        }

        static void BuildInnerWallTrim(P00WallRun wr, P00Room room, Transform trimParent, int idx)
        {
            float lo = Mathf.Min(wr.fromM, wr.toM), hi = Mathf.Max(wr.fromM, wr.toM);
            if (hi - lo < 0.25f) return;
            const float relief = 0.08f;
            float baseH = 0.34f;
            float springY = room.floorY + room.springHeight;

            var mb = new WorldMeshBuilder();
            if (wr.side == "W")
            {
                mb.AddWorldBox(new Vector3(wr.fixedCoord, room.floorY, lo), new Vector3(wr.fixedCoord + relief, room.floorY + baseH, hi), TrimUvPerMeter);
                mb.AddWorldBox(new Vector3(wr.fixedCoord, springY - 0.22f, lo), new Vector3(wr.fixedCoord + relief * 1.3f, springY, hi), TrimUvPerMeter);
            }
            else if (wr.side == "E")
            {
                mb.AddWorldBox(new Vector3(wr.fixedCoord - relief, room.floorY, lo), new Vector3(wr.fixedCoord, room.floorY + baseH, hi), TrimUvPerMeter);
                mb.AddWorldBox(new Vector3(wr.fixedCoord - relief * 1.3f, springY - 0.22f, lo), new Vector3(wr.fixedCoord, springY, hi), TrimUvPerMeter);
            }
            else if (wr.side == "S")
            {
                mb.AddWorldBox(new Vector3(lo, room.floorY, wr.fixedCoord), new Vector3(hi, room.floorY + baseH, wr.fixedCoord + relief), TrimUvPerMeter);
                mb.AddWorldBox(new Vector3(lo, springY - 0.22f, wr.fixedCoord), new Vector3(hi, springY, wr.fixedCoord + relief * 1.3f), TrimUvPerMeter);
            }
            else
            {
                mb.AddWorldBox(new Vector3(lo, room.floorY, wr.fixedCoord - relief), new Vector3(hi, room.floorY + baseH, wr.fixedCoord), TrimUvPerMeter);
                mb.AddWorldBox(new Vector3(lo, springY - 0.22f, wr.fixedCoord - relief * 1.3f), new Vector3(hi, springY, wr.fixedCoord), TrimUvPerMeter);
            }

            Vector3 origin = wr.axis == "X"
                ? new Vector3((lo + hi) * 0.5f, room.floorY, wr.fixedCoord)
                : new Vector3(wr.fixedCoord, room.floorY, (lo + hi) * 0.5f);
            BakeVisualMesh($"wtrim_{room.id}_{idx}", $"Trim_{room.id}_{wr.side}_{idx}", trimParent, origin, mb, "P00_StoneTrim");
        }

        static void BuildArchedOpening(P00ArchFile data, P00Room room, P00Opening op, int opIdx,
                                       Transform wallsParent, Transform trimParent, Transform colParent)
        {
            float thY = ThresholdFloorY(data, room, op);
            float jY = thY + op.jambHeight;
            float crownY = thY + op.height;
            float wallTopY = Mathf.Max(crownY + 0.6f, room.floorY + room.clearHeight + 0.45f);
            float wt = room.wallThickness;
            float halfW = op.width * 0.5f;

            bool alongX = op.side == "N" || op.side == "S";
            float fixedLine = alongX ? op.centerXZ.y : op.centerXZ.x;
            float centerAlong = alongX ? op.centerXZ.x : op.centerXZ.y;

            float d0, d1; // rango perpendicular del espesor del muro
            if (op.side == "W" || op.side == "S") { d0 = fixedLine - wt; d1 = fixedLine; }
            else { d0 = fixedLine; d1 = fixedLine + wt; }

            var spandrelMb = new WorldMeshBuilder();
            var archTrimMb = new WorldMeshBuilder();

            // 6 facetas de arco según contrato: y = j + (h - j) * sin(pi * t), t in [0..1]
            const int facets = 6;
            for (int i = 0; i < facets; i++)
            {
                float t0 = (float)i / facets, t1 = (float)(i + 1) / facets;
                float u0 = Mathf.Lerp(centerAlong - halfW, centerAlong + halfW, t0);
                float u1 = Mathf.Lerp(centerAlong - halfW, centerAlong + halfW, t1);
                float ay0 = jY + (crownY - jY) * Mathf.Sin(Mathf.PI * t0);
                float ay1 = jY + (crownY - jY) * Mathf.Sin(Mathf.PI * t1);

                if (alongX)
                {
                    Vector3 f00 = new Vector3(u0, ay0, d0), f10 = new Vector3(u1, ay1, d0);
                    Vector3 f11 = new Vector3(u1, wallTopY, d0), f01 = new Vector3(u0, wallTopY, d0);
                    Vector3 b00 = new Vector3(u0, ay0, d1), b10 = new Vector3(u1, ay1, d1);
                    Vector3 b11 = new Vector3(u1, wallTopY, d1), b01 = new Vector3(u0, wallTopY, d1);

                    spandrelMb.AddQuad(f00, f01, f11, f10, Vector3.back, WallUvPerMeter);
                    spandrelMb.AddQuad(b00, b10, b11, b01, Vector3.forward, WallUvPerMeter);
                    spandrelMb.AddQuad(f00, f10, b10, b00, Vector3.down, TrimUvPerMeter); // intradós
                    spandrelMb.AddQuad(f01, b01, b11, f11, Vector3.up, WallUvPerMeter);

                    // Arquivolta tallada (sobresale 0,09 m hacia la sala y tiene 0,32 m de canto)
                    float inZ0 = op.side == "S" ? d1 : d0 - 0.09f;
                    float inZ1 = op.side == "S" ? d1 + 0.09f : d0;
                    AddArchivoltSegmentX(archTrimMb, u0, u1, ay0, ay1, ay0 + 0.34f, ay1 + 0.34f, inZ0, inZ1);
                }
                else
                {
                    Vector3 f00 = new Vector3(d0, ay0, u0), f10 = new Vector3(d0, ay1, u1);
                    Vector3 f11 = new Vector3(d0, wallTopY, u1), f01 = new Vector3(d0, wallTopY, u0);
                    Vector3 b00 = new Vector3(d1, ay0, u0), b10 = new Vector3(d1, ay1, u1);
                    Vector3 b11 = new Vector3(d1, wallTopY, u1), b01 = new Vector3(d1, wallTopY, u0);

                    spandrelMb.AddQuad(f00, f10, f11, f01, Vector3.left, WallUvPerMeter);
                    spandrelMb.AddQuad(b00, b01, b11, b10, Vector3.right, WallUvPerMeter);
                    spandrelMb.AddQuad(f00, b00, b10, f10, Vector3.down, TrimUvPerMeter); // intradós
                    spandrelMb.AddQuad(f01, f11, b11, b01, Vector3.up, WallUvPerMeter);

                    float inX0 = op.side == "W" ? d1 : d0 - 0.09f;
                    float inX1 = op.side == "W" ? d1 + 0.09f : d0;
                    AddArchivoltSegmentZ(archTrimMb, u0, u1, ay0, ay1, ay0 + 0.34f, ay1 + 0.34f, inX0, inX1);
                }
            }

            // Pilastras / jambas talladas a ambos lados del vano (sin invadir la luz libre útil)
            const float jambW = 0.28f, jambRelief = 0.09f;
            if (alongX)
            {
                float inZ0 = op.side == "S" ? d1 : d0 - jambRelief;
                float inZ1 = op.side == "S" ? d1 + jambRelief : d0;
                archTrimMb.AddWorldBox(new Vector3(centerAlong - halfW - jambW, thY - 0.2f, inZ0),
                                       new Vector3(centerAlong - halfW, jY + 0.12f, inZ1), TrimUvPerMeter);
                archTrimMb.AddWorldBox(new Vector3(centerAlong + halfW, thY - 0.2f, inZ0),
                                       new Vector3(centerAlong + halfW + jambW, jY + 0.12f, inZ1), TrimUvPerMeter);
                // Bloqueo físico macizo sobre el vano (desde crownY - 0,15 hasta wallTopY: imposible saltar por encima)
                AddStaticBoxCollider(colParent, $"Col_Lintel_{room.id}_{op.link}_{opIdx}",
                    new Vector3(centerAlong, (crownY + wallTopY) * 0.5f, (d0 + d1) * 0.5f),
                    new Vector3(op.width + 0.2f, Mathf.Max(0.4f, wallTopY - crownY), wt));
            }
            else
            {
                float inX0 = op.side == "W" ? d1 : d0 - jambRelief;
                float inX1 = op.side == "W" ? d1 + jambRelief : d0;
                archTrimMb.AddWorldBox(new Vector3(inX0, thY - 0.2f, centerAlong - halfW - jambW),
                                       new Vector3(inX1, jY + 0.12f, centerAlong - halfW), TrimUvPerMeter);
                archTrimMb.AddWorldBox(new Vector3(inX0, thY - 0.2f, centerAlong + halfW),
                                       new Vector3(inX1, jY + 0.12f, centerAlong + halfW + jambW), TrimUvPerMeter);
                AddStaticBoxCollider(colParent, $"Col_Lintel_{room.id}_{op.link}_{opIdx}",
                    new Vector3((d0 + d1) * 0.5f, (crownY + wallTopY) * 0.5f, centerAlong),
                    new Vector3(wt, Mathf.Max(0.4f, wallTopY - crownY), op.width + 0.2f));
            }

            Vector3 origin = new Vector3(op.centerXZ.x, crownY, op.centerXZ.y);
            BakeVisualMesh($"lintel_{room.id}_{op.link}_{opIdx}", $"Lintel_{room.id}_{op.link}", wallsParent, origin, spandrelMb, WallMatForZone(room.id));
            BakeVisualMesh($"archtrim_{room.id}_{op.link}_{opIdx}", $"ArchTrim_{room.id}_{op.link}", trimParent, origin, archTrimMb, "P00_StoneTrim");
        }

        static void AddArchivoltSegmentX(WorldMeshBuilder mb, float x0, float x1, float y0, float y1, float ty0, float ty1, float z0, float z1)
        {
            Vector3 f00 = new Vector3(x0, y0, z0), f10 = new Vector3(x1, y1, z0), f11 = new Vector3(x1, ty1, z0), f01 = new Vector3(x0, ty0, z0);
            Vector3 b00 = new Vector3(x0, y0, z1), b10 = new Vector3(x1, y1, z1), b11 = new Vector3(x1, ty1, z1), b01 = new Vector3(x0, ty0, z1);
            mb.AddQuad(f00, f01, f11, f10, Vector3.back, TrimUvPerMeter);
            mb.AddQuad(b00, b10, b11, b01, Vector3.forward, TrimUvPerMeter);
            mb.AddQuad(f00, f10, b10, b00, Vector3.down, TrimUvPerMeter);
            mb.AddQuad(f01, b01, b11, f11, Vector3.up, TrimUvPerMeter);
        }

        static void AddArchivoltSegmentZ(WorldMeshBuilder mb, float z0, float z1, float y0, float y1, float ty0, float ty1, float x0, float x1)
        {
            Vector3 f00 = new Vector3(x0, y0, z0), f10 = new Vector3(x0, y1, z1), f11 = new Vector3(x0, ty1, z1), f01 = new Vector3(x0, ty0, z0);
            Vector3 b00 = new Vector3(x1, y0, z0), b10 = new Vector3(x1, y1, z1), b11 = new Vector3(x1, ty1, z1), b01 = new Vector3(x1, ty0, z0);
            mb.AddQuad(f00, f10, f11, f01, Vector3.left, TrimUvPerMeter);
            mb.AddQuad(b00, b01, b11, b10, Vector3.right, TrimUvPerMeter);
            mb.AddQuad(f00, b00, b10, f10, Vector3.down, TrimUvPerMeter);
            mb.AddQuad(f01, f11, b11, b01, Vector3.up, TrimUvPerMeter);
        }

        // --------------------------------------------------- bóvedas de 8 paños + claustro abierto C02 + arcos C06

        static void BuildChapelVaultsAndCloister(P00ArchFile data, ChapelRoots roots)
        {
            var roofsParent = Node("Rooms_Vaults_And_Galleries", roots.ArchPrimary, Vector3.zero).transform;
            var trimParent = Node("Rooms_VaultRibs_And_Arcades", roots.ArchTrim, Vector3.zero).transform;
            var colParent = Node("Col_Roofs", roots.Colliders, Vector3.zero).transform;

            foreach (var r in data.rooms)
            {
                Rect rb = BoundsToRect(r.bounds);
                if (r.roofType == "open_cloister_with_side_galleries")
                {
                    BuildCloisterGalleriesAndArcades(r, rb, roofsParent, trimParent, colParent);
                    continue;
                }

                // Bóveda de cañón longitudinal en Z con 8 facetas exactas sobre X
                int segs = Mathf.Max(8, r.vaultSegments);
                float springY = r.floorY + r.springHeight;
                float crownY = r.floorY + r.clearHeight;
                float roofThick = Mathf.Max(0.45f, r.roofThickness);
                int zRings = Mathf.Max(1, Mathf.CeilToInt(rb.height / ModuleMaxSpan));

                var roomVaultNode = Node("Vault_" + r.id, roofsParent, Vector3.zero).transform;
                for (int zr = 0; zr < zRings; zr++)
                {
                    float z0 = Mathf.Lerp(rb.yMin, rb.yMax, (float)zr / zRings);
                    float z1 = Mathf.Lerp(rb.yMin, rb.yMax, (float)(zr + 1) / zRings);
                    var vMb = new WorldMeshBuilder();

                    for (int i = 0; i < segs; i++)
                    {
                        float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                        float x0 = Mathf.Lerp(rb.xMin, rb.xMax, t0);
                        float x1 = Mathf.Lerp(rb.xMin, rb.xMax, t1);
                        float y0 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t0);
                        float y1 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t1);

                        Vector3 p00 = new Vector3(x0, y0, z0), p01 = new Vector3(x0, y0, z1);
                        Vector3 p11 = new Vector3(x1, y1, z1), p10 = new Vector3(x1, y1, z0);
                        Vector3 inward = new Vector3(-(t0 + t1 - 1f) * 0.45f, -1f, 0f).normalized;
                        vMb.AddQuad(p00, p01, p11, p10, inward, WallUvPerMeter);

                        // extradós superior para evitar ver cielo desde cualquier ángulo extremo
                        Vector3 u00 = p00 + Vector3.up * roofThick, u01 = p01 + Vector3.up * roofThick;
                        Vector3 u11 = p11 + Vector3.up * roofThick, u10 = p10 + Vector3.up * roofThick;
                        vMb.AddQuad(u00, u10, u11, u01, Vector3.up, WallUvPerMeter);
                    }
                    BakeVisualMesh($"vault_{r.id}_{zr}", $"VaultRing_{zr}", roomVaultNode,
                        new Vector3(rb.center.x, crownY, (z0 + z1) * 0.5f), vMb, "P00_StoneVault");
                }

                // Tímpanos de cierre Norte y Sur separados por testero (evita AABBs gigantes que acumulen luces de extremos opuestos)
                var tympSMb = new WorldMeshBuilder();
                var tympNMb = new WorldMeshBuilder();
                const int tympSlices = 24;
                for (int i = 0; i < tympSlices; i++)
                {
                    float t0 = (float)i / tympSlices, t1 = (float)(i + 1) / tympSlices;
                    float x0 = Mathf.Lerp(rb.xMin, rb.xMax, t0);
                    float x1 = Mathf.Lerp(rb.xMin, rb.xMax, t1);
                    float xm = (x0 + x1) * 0.5f;
                    float y0 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t0);
                    float y1 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t1);

                    // Sur (mirando a +Z interior)
                    float bs = TympanumBottomAtX(data, r, "S", xm, springY - 0.1f);
                    if (Mathf.Max(y0, y1) + 0.05f > bs + 0.02f)
                    {
                        float zs = rb.yMin;
                        tympSMb.AddQuad(new Vector3(x0, Mathf.Min(bs, y0 + 0.05f), zs), new Vector3(x1, Mathf.Min(bs, y1 + 0.05f), zs),
                                        new Vector3(x1, y1 + 0.05f, zs), new Vector3(x0, y0 + 0.05f, zs), Vector3.forward, WallUvPerMeter);
                    }
                    // Norte (mirando a -Z interior)
                    float bn = TympanumBottomAtX(data, r, "N", xm, springY - 0.1f);
                    if (Mathf.Max(y0, y1) + 0.05f > bn + 0.02f)
                    {
                        float zn = rb.yMax;
                        tympNMb.AddQuad(new Vector3(x0, Mathf.Min(bn, y0 + 0.05f), zn), new Vector3(x0, y0 + 0.05f, zn),
                                        new Vector3(x1, y1 + 0.05f, zn), new Vector3(x1, Mathf.Min(bn, y1 + 0.05f), zn), Vector3.back, WallUvPerMeter);
                    }
                }
                BakeVisualMesh($"tympS_{r.id}", $"VaultTympanumS_{r.id}", roomVaultNode,
                    new Vector3(rb.center.x, crownY, rb.yMin), tympSMb, WallMatForZone(r.id));
                BakeVisualMesh($"tympN_{r.id}", $"VaultTympanumN_{r.id}", roomVaultNode,
                    new Vector3(rb.center.x, crownY, rb.yMax), tympNMb, WallMatForZone(r.id));

                // Arcos fajones (nervios transversales de la bóveda cada ~6–8 m)
                BuildVaultRibs(r, rb, segs, springY, crownY, trimParent);

                // Collider de techo plano sobre el arranque/clave (ceñido al interior Z de la sala)
                AddStaticBoxCollider(colParent, "Col_Ceiling_" + r.id,
                    new Vector3(rb.center.x, crownY + roofThick * 0.5f, rb.center.y),
                    new Vector3(rb.width + r.wallThickness * 2f, roofThick, rb.height));
            }

            // C06: Los 3 arcos transversales monumentales en Z = 111, 116 y 121 (X = 53,7 ↔ 66,3, impost 4,6 → clave 7,0 m)
            BuildC06TransverseArches(trimParent);
        }

        static float TympanumBottomAtX(P00ArchFile data, P00Room r, string side, float x, float defaultBottom)
        {
            if (r.openings == null) return defaultBottom;
            float bottom = defaultBottom;
            foreach (var op in r.openings)
            {
                if (op.side != side) continue;
                float halfW = op.width * 0.5f + 0.28f;
                if (x >= op.centerXZ.x - halfW && x <= op.centerXZ.x + halfW)
                {
                    float thY = ThresholdFloorY(data, r, op);
                    // El macizo sobre el arco (BuildArchedOpening) ya cubre hasta wallTopY (> crownY de la bóveda)
                    float wallTopY = Mathf.Max(thY + op.height + 0.6f, r.floorY + r.clearHeight + 0.45f);
                    bottom = Mathf.Max(bottom, wallTopY);
                }
            }
            return bottom;
        }

        static void BuildVaultRibs(P00Room r, Rect rb, int segs, float springY, float crownY, Transform trimParent)
        {
            int ribCount = Mathf.Max(2, Mathf.RoundToInt(rb.height / 7.0f) + 1);
            var ribMb = new WorldMeshBuilder();
            const float ribW = 0.34f, ribDrop = 0.16f;
            for (int k = 0; k < ribCount; k++)
            {
                float zc = ribCount == 1 ? rb.center.y : Mathf.Lerp(rb.yMin + 0.4f, rb.yMax - 0.4f, (float)k / (ribCount - 1));
                float z0 = zc - ribW * 0.5f, z1 = zc + ribW * 0.5f;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                    float x0 = Mathf.Lerp(rb.xMin, rb.xMax, t0), x1 = Mathf.Lerp(rb.xMin, rb.xMax, t1);
                    float y0 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t0);
                    float y1 = springY + (crownY - springY) * Mathf.Sin(Mathf.PI * t1);
                    AddArchivoltSegmentX(ribMb, x0, x1, y0 - ribDrop, y1 - ribDrop, y0 + 0.04f, y1 + 0.04f, z0, z1);
                }
            }
            BakeVisualMesh("ribs_" + r.id, "VaultRibs_" + r.id, trimParent, new Vector3(rb.center.x, crownY, rb.center.y), ribMb, "P00_StoneTrim");
        }

        static void BuildCloisterGalleriesAndArcades(P00Room r, Rect rb, Transform roofsParent, Transform trimParent, Transform colParent)
        {
            // Galerías cubiertas alrededor de openRoofXZ = [49, 43, 71, 69] a Y = 4,5 m
            Rect open = r.specialGeometry?.openRoofXZ != null && r.specialGeometry.openRoofXZ.Length == 4
                ? BoundsToRect(r.specialGeometry.openRoofXZ)
                : Rect.MinMaxRect(49f, 43f, 71f, 69f);

            float roofY = r.floorY + r.clearHeight; // 4,5 m
            float roofT = Mathf.Max(0.45f, r.roofThickness);
            Rect outer = Rect.MinMaxRect(rb.xMin - r.wallThickness, rb.yMin - r.wallThickness,
                                         rb.xMax + r.wallThickness, rb.yMax + r.wallThickness);

            var galleryPieces = SubtractRects(outer, new[] { open });
            var galNode = Node("Cloister_GalleryRoofs", roofsParent, Vector3.zero).transform;
            int gi = 0;
            foreach (var gp in galleryPieces)
            {
                AddStaticBoxCollider(colParent, "Col_CloisterRoof_" + gi,
                    new Vector3(gp.center.x, roofY + roofT * 0.5f, gp.center.y),
                    new Vector3(gp.width, roofT, gp.height));

                foreach (var tile in SubdivideRect(gp, ModuleMaxSpan))
                {
                    var mb = new WorldMeshBuilder();
                    mb.AddWorldBox(new Vector3(tile.xMin, roofY, tile.yMin),
                                   new Vector3(tile.xMax, roofY + roofT, tile.yMax), WallUvPerMeter);
                    BakeVisualMesh($"c02_gal_{gi}", $"GalleryRoof_{gi}", galNode,
                        new Vector3(tile.center.x, roofY, tile.center.y), mb, "P00_StoneVault");
                    gi++;
                }
            }

            // Cornisa perimetral alrededor de la abertura al cielo y arcadas entre centros de pilares (X=47 y X=73)
            var arcMb = new WorldMeshBuilder();
            // Cornisa del hueco abierto
            arcMb.AddWorldBox(new Vector3(open.xMin - 0.35f, roofY - 0.18f, open.yMin - 0.35f), new Vector3(open.xMax + 0.35f, roofY + roofT + 0.18f, open.yMin), TrimUvPerMeter);
            arcMb.AddWorldBox(new Vector3(open.xMin - 0.35f, roofY - 0.18f, open.yMax), new Vector3(open.xMax + 0.35f, roofY + roofT + 0.18f, open.yMax + 0.35f), TrimUvPerMeter);
            arcMb.AddWorldBox(new Vector3(open.xMin - 0.35f, roofY - 0.18f, open.yMin), new Vector3(open.xMin, roofY + roofT + 0.18f, open.yMax), TrimUvPerMeter);
            arcMb.AddWorldBox(new Vector3(open.xMax, roofY - 0.18f, open.yMin), new Vector3(open.xMax + 0.35f, roofY + roofT + 0.18f, open.yMax), TrimUvPerMeter);

            // Arcadas de C02 (pilares en Z = 42 [muro S], 46, 51, 61, 66, 70 [muro N] para filas X = 47 y X = 73; impost 3,1 → clave 4,5 m)
            float[] zStops = { 42f, 46f, 51f, 61f, 66f, 70f };
            foreach (float px in new[] { 47f, 73f })
            {
                float x0 = px - 0.42f, x1 = px + 0.42f;
                for (int b = 0; b + 1 < zStops.Length; b++)
                {
                    float za = zStops[b] + (b == 0 ? 0f : 0.45f);
                    float zb = zStops[b + 1] - (b + 1 == zStops.Length - 1 ? 0f : 0.45f);
                    const int facets = 6;
                    for (int f = 0; f < facets; f++)
                    {
                        float t0 = (float)f / facets, t1 = (float)(f + 1) / facets;
                        float u0 = Mathf.Lerp(za, zb, t0), u1 = Mathf.Lerp(za, zb, t1);
                        float ay0 = 3.1f + (4.35f - 3.1f) * Mathf.Sin(Mathf.PI * t0);
                        float ay1 = 3.1f + (4.35f - 3.1f) * Mathf.Sin(Mathf.PI * t1);
                        AddArchivoltSegmentZ(arcMb, u0, u1, ay0, ay1, roofY + 0.05f, roofY + 0.05f, x0, x1);
                    }
                }
            }
            BakeVisualMesh("c02_arcades_trim", "Cloister_Arcades_Spandrels", trimParent, new Vector3(60f, 3.5f, 56f), arcMb, "P00_StoneCold");
        }

        static void BuildC06TransverseArches(Transform trimParent)
        {
            // Tres grandes arcos transversales de C06 sobre apoyos en X = 53,7 y 66,3 (luz libre 11,7 m, Z = 111, 116, 121; impost 4,6 → clave 7,0 m)
            var mb = new WorldMeshBuilder();
            const float xInnerW = 54.15f, xInnerE = 65.85f;
            foreach (float zc in new[] { 111f, 116f, 121f })
            {
                float z0 = zc - 0.42f, z1 = zc + 0.42f;
                const int facets = 8;
                for (int i = 0; i < facets; i++)
                {
                    float t0 = (float)i / facets, t1 = (float)(i + 1) / facets;
                    float x0 = Mathf.Lerp(xInnerW, xInnerE, t0);
                    float x1 = Mathf.Lerp(xInnerW, xInnerE, t1);
                    // Arco ligeramente apuntado como en C06_Corredor.jpg
                    float s0 = Mathf.Pow(Mathf.Sin(Mathf.PI * t0), 0.78f);
                    float s1 = Mathf.Pow(Mathf.Sin(Mathf.PI * t1), 0.78f);
                    float ay0 = 4.6f + (6.85f - 4.6f) * s0;
                    float ay1 = 4.6f + (6.85f - 4.6f) * s1;
                    AddArchivoltSegmentX(mb, x0, x1, ay0, ay1, 7.05f, 7.05f, z0, z1);
                }
            }
            BakeVisualMesh("c06_trans_arches", "C06_TransverseArches", trimParent, new Vector3(60f, 5.5f, 116f), mb, "P00_StoneViolet");
        }

        // --------------------------------------------------- NavMesh continuo y Auditoría Técnica Estática

        static void BakeChapelNavMesh(ChapelRoots roots)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            foreach (var bc in roots.Colliders.GetComponentsInChildren<BoxCollider>())
            {
                if (!bc.enabled || bc.isTrigger) continue;
                // Ignorar techos y dinteles altos para que la superficie navegable sea solo el pavimento/rampas/muros bajos
                if (bc.name.StartsWith("Col_Ceiling_") || bc.name.StartsWith("Col_LinkCeil_") ||
                    bc.name.StartsWith("Col_CloisterRoof_") || bc.name.StartsWith("Col_Lintel_"))
                    continue;

                var src = new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = bc.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center),
                    size = bc.size,
                    area = 0,
                };
                sources.Add(src);
            }

            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.38f;
            settings.agentHeight = 2.12f;
            settings.agentSlope = 32f;
            settings.agentClimb = 0.35f;

            var bounds = new Bounds(new Vector3(60f, 2f, 108f), new Vector3(130f, 30f, 224f));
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

        static void AuditChapelMaster(P00ArchFile data, ChapelRoots roots, StringBuilder report)
        {
            Physics.SyncTransforms();
            var audit = new StringBuilder();
            int issues = 0;
            void Fail(string msg) { issues++; audit.AppendLine("  FALLO: " + msg); Debug.LogError("[P00 Audit] " + msg); }
            void Pass(string msg) { audit.AppendLine("  OK: " + msg); }

            // 1) Spawns seguros: radio libre 0,75 m y suelo firme exacto
            foreach (var sp in data.spawns)
            {
                Vector3 p = V(sp.position);
                // El jugador recién colocado en START_C00 no es suelo (con 1,70 m su cápsula ya no envuelve el origen del rayo).
                RaycastHit hit = default;
                bool found = false;
                foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.6f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                    if (!h.collider.transform.IsChildOf(roots.Gameplay)) { hit = h; found = true; break; }
                if (!found || Mathf.Abs(hit.point.y - p.y) > 0.12f)
                    Fail($"Spawn {sp.id} sin suelo exacto en {p} (hit={(hit.collider ? hit.point.ToString("F2") : "none")})");
                else
                {
                    bool clear = true;
                    foreach (var col in Physics.OverlapCapsule(p + Vector3.up * 0.65f, p + Vector3.up * 1.85f, 0.55f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (col.transform.IsChildOf(roots.Gameplay)) continue; // ignorar el propio Player recién colocado en START_C00
                        clear = false;
                        Fail($"Spawn {sp.id} obstruido por {col.name}");
                        break;
                    }
                    if (clear) Pass($"Spawn {sp.id} suelo={hit.point.y:F2} y radio despejado");
                }
            }

            // 2) Recorrido continuo de los 13 enlaces cada 0,25 m + altura libre >= 3,5 m para personaje 2,12 m + cámara
            foreach (var k in data.links)
            {
                var prof = k.floorProfileAlongAxis;
                bool alongZ = k.axis == "Z";
                Rect kr = BoundsToRect(k.bounds);
                int badFloor = 0, lowCeil = 0;
                for (int i = 0; i + 1 < prof.Length; i++)
                {
                    float a0 = prof[i].x, y0 = prof[i].y, a1 = prof[i + 1].x, y1 = prof[i + 1].y;
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 0.25f));
                    for (int s = 0; s <= steps; s++)
                    {
                        float t = (float)s / steps;
                        float a = Mathf.Lerp(a0, a1, t);
                        float expectedY = Mathf.Lerp(y0, y1, t);
                        Vector3 pt = alongZ ? new Vector3(kr.center.x, expectedY, a) : new Vector3(a, expectedY, kr.center.y);
                        if (!Physics.Raycast(pt + Vector3.up * 1.6f, Vector3.down, out var fh, 2.6f, ~0, QueryTriggerInteraction.Ignore)
                            || Mathf.Abs(fh.point.y - expectedY) > 0.25f)
                            badFloor++;
                        if (Physics.Raycast(pt + Vector3.up * 0.5f, Vector3.up, out var ch, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            // Permitir únicamente el propio gate cerrado del enlace
                            var gm = ch.collider.GetComponentInParent<LevelMarker>();
                            if (gm == null || gm.kind != "gate") lowCeil++;
                        }
                    }
                }
                if (badFloor > 0 || lowCeil > 0)
                    Fail($"Enlace {k.id} ({k.a}->{k.b}): sinSuelo={badFloor}, techoBajo={lowCeil}");
                else
                    Pass($"Enlace {k.id} ({k.a}->{k.b}) continuo y con gálibo >= 3,5 m");
            }

            // 3) Presupuesto URP: verificar luces puntuales solapadas sobre cada malla arquitectónica
            var pointLights = roots.Lighting.GetComponentsInChildren<Light>().Where(l => l.type == LightType.Point).ToArray();
            int maxOverlap = 0;
            string worstMesh = "";
            foreach (var mr in roots.ArchPrimary.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = mr.bounds;
                int count = 0;
                foreach (var pl in pointLights)
                {
                    float sqDist = b.SqrDistance(pl.transform.position);
                    if (sqDist < pl.range * pl.range) count++;
                }
                if (count > maxOverlap) { maxOverlap = count; worstMesh = mr.name; }
            }
            if (maxOverlap > 4)
                Fail($"Exceso de luces puntuales URP solapadas ({maxOverlap} > 4) sobre malla {worstMesh}");
            else
                Pass($"Presupuesto URP verificado: máx {maxOverlap} luces puntuales solapadas por malla (<= 4, malla={worstMesh})");

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/p00_master_audit.txt", $"errores_auditoria: {issues}\n" + audit);
            report.AppendLine($"--- Auditoría Maestra P00: {issues} fallos (máx luces/malla = {maxOverlap})");
            if (issues > 0)
                throw new Exception($"Auditoría Maestra P00 detectó {issues} fallos. Ver Logs/p00_master_audit.txt");
        }
    }
}
