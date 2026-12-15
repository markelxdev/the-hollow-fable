using System;
using System.Collections.Generic;
using System.Text;
using HollowFable.Core.Retro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Esquema canónico y utilidades geométricas modulares para P00 — La Capilla del Silencio V2
    /// (<c>HF_P00_ARCH_2</c>: 280 × 400 m, cotas -20..+44 m, 5 plantas, 22 zonas, UV en metros reales).
    /// La carga, validación dry-run, escena previa y construcción de arquitectura viven en
    /// <c>HollowFableBuilder.ChapelV2.cs</c> y el vestido/actores/misiones en <c>HollowFableBuilder.ChapelContent.cs</c>.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        internal const string P00ArchV2JsonPath = "Docs/Chapter01/THE_HOLLOW_FABLE_P00_Arquitectura_Layout_v2.json";
        internal const float ModuleMaxSpan = 8.0f;
        internal const float FloorUvPerMeter = 0.25f; // Tiling coherente de 4 m (M01)
        internal const float WallUvPerMeter = 0.25f;
        internal const float TrimUvPerMeter = 0.50f;

        // --------------------------------------------------- esquema JSON HF_P00_ARCH_2

#pragma warning disable 0649
        [Serializable]
        internal sealed class P00ArchFile
        {
            public string schema;
            public float[] extentXZ;
            public float[] boundsXYZ;
            public float maxSlopeCriticalDeg;
            public float maxSlopeAllDeg;
            public string[] criticalPath;
            public P00KillPlane killPlane;
            public P00FloorSpec[] floors;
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
            public P00LiftSpec[] lifts;
            public P00WaterSpec[] water;
            public P00RootSpec[] roots;
            public P00QuestSpec[] quests;
            public P00TriggerSpec[] triggers;
            public P00BellSpec[] bells;
            public P00JumpSpec[] jumps;
            public P00SideChamber[] sideChambers;
            public P00DeckRect[] deckRects;
            public P00WalkSegment[] walkSegments;
            public P00DecorSpec[] decor;
            public P00TriggerVolume[] triggerVolumes;
        }

        [Serializable]
        internal sealed class P00KillPlane
        {
            public float[] center;
            public float[] size;
            public string action;
        }

        [Serializable]
        internal sealed class P00FloorSpec
        {
            public int id;
            public string title;
            public float[] yRange;
            public string[] zones;
        }

        [Serializable]
        internal sealed class P00Room
        {
            public string id, title, role, notes, roofType;
            public int floor;
            public float[] center, sizeXZ, bounds;
            public float floorY, clearHeight, springHeight, wallThickness, floorSlabThickness, roofThickness;
            public int vaultSegments;
            public string[] flags;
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
            public float[] wellBounds;
            public float wellFloorY;
        }

        [Serializable]
        internal sealed class P00Link
        {
            public string id, a, b, gate, kind, axis;
            public Vector2 startXZ, endXZ;
            public float[] start, end, bounds;
            public float length, clearWidth, clearHeight, wallThickness, floorYStart, floorYEnd;
            public bool critical;
            public Vector2[] floorProfileAlongAxis;
            public Vector3[] path;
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
            public float fixedCoord; // mapeado desde "fixed"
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
            public string region, zone, id;
            public float[] position;
            public float yaw;
        }

        [Serializable]
        internal sealed class P00Actor
        {
            public string id, zone, species, role;
            public float[] position;
            public float yaw, height;
            public Vector2[] patrolXZ;
        }

        [Serializable]
        internal sealed class P00Light
        {
            public string id, zone, color, mode;
            public float[] position;
            public float range, intensityRelative;
        }

        [Serializable]
        internal sealed class P00LiftSpec
        {
            public string id, zone, to, enableFlag;
            public float[] bottom, top, sizeXZ;
            public float speed, railHeight, shaftClearance;
            public bool recallBothEnds;
        }

        [Serializable]
        internal sealed class P00WaterSpec
        {
            public string zone;
            public float[] bounds;
            public float walkableY, surfaceY, depth;
        }

        [Serializable]
        internal sealed class P00RootSpec
        {
            public string zone;
            public Vector3[] points;
            public float[] radii;
        }

        [Serializable]
        internal sealed class P00QuestSpec
        {
            public string id, title, completeFlag, retry, persist, visualCue, text, key, line;
            public string[] zones, requires, rewards, sequence, progressFlags;
            public Vector3[] path;
            public float[] hearingM;
            public float decoySeconds, cooldown;
            public Vector2[] feltZ;
        }

        [Serializable]
        internal sealed class P00TriggerSpec
        {
            public string quest, zone, id, action;
            public float[] position;
            public string[] requires;
            public float radius;
        }

        [Serializable]
        internal sealed class P00BellSpec
        {
            public string zone, id;
            public float[] position;
            public float diameter, centerY;
        }

        [Serializable]
        internal sealed class P00JumpSpec
        {
            public string zone, reward, move, returnMode;
            public float[] edge, landing, sizeXZ;
            public bool critical;
        }

        [Serializable]
        internal sealed class P00SideChamber
        {
            public string id, zone, requires, exitLink, journal;
            public float[] bounds, entry, opening;
            public float floorY, clearHeight;
        }

        [Serializable]
        internal sealed class P00DeckRect
        {
            public string zone;
            public float[] center, size;
        }

        [Serializable]
        internal sealed class P00WalkSegment
        {
            public string id;
            public float[] start, end;
            public float width;
        }

        [Serializable]
        internal sealed class P00DecorSpec
        {
            public string zone, kind;
            public int count, seed, rows;
            public float[] bounds;
            public float y;
            public bool excludeOpenings;
        }

        [Serializable]
        internal sealed class P00TriggerVolume
        {
            public string id, zone, direction, requires;
            public float[] center, size;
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

        internal static P00ArchFile LoadP00Arch() => ReadChapelV2();

        static string BuildChapelMasterScene(StringBuilder report) => BuildChapelV2Scene("SilentChapel", report, isPreview: false);

        // --------------------------------------------------- generador de mallas con UV en metros reales

        internal sealed class WorldMeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public bool IsEmpty => _v.Count == 0;
            public int VertexCount => _v.Count;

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
                if (an.y >= an.x && an.y >= an.z)
                    return new Vector2(p.x * s, p.z * s);
                if (an.x >= an.z)
                    return new Vector2(p.z * s, p.y * s);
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
            if (b == null || b.IsEmpty) return null;
            var mesh = K.SaveCustomMesh("P00V2", key, b.ToMesh(origin));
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
                yield return new Rect(r.xMin + ix * dx, r.yMin + iz * dz, dx, dz);
        }

        static string FloorMatForZone(string zoneId)
        {
            switch (zoneId)
            {
                case "C02":
                case "C03":
                case "C09":
                case "T1":
                case "H1":
                case "H2": return "P00_FlagstoneCold";
                case "C05":
                case "C06":
                case "C07":
                case "T3":
                case "D2": return "P00_FlagstoneViolet";
                case "C-S1":
                case "C-S2":
                case "C-S3":
                case "C04":
                case "C08":
                case "H3": return "P00_FlagstoneWarm";
                default: return "P00_Flagstone";
            }
        }

        static string WallMatForZone(string zoneId)
        {
            switch (zoneId)
            {
                case "C02":
                case "C03":
                case "C09":
                case "T1":
                case "H1":
                case "H2": return "P00_StoneCold";
                case "C05":
                case "C06":
                case "C07":
                case "T3":
                case "D2": return "P00_StoneViolet";
                case "C-S1":
                case "C-S2":
                case "C-S3":
                case "C04":
                case "C08":
                case "H3": return "P00_StoneWarm";
                default: return "P00_StoneWet";
            }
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

        static AtmosphereProfile BuildChapelMasterProfile() => Profile("Capilla", p =>
        {
            // Cielo nocturno cobalto/índigo (#192D8E) y niebla violeta profunda (#30145E / #1D2248) calibrada para las naves de 80 m y miradores +44 m
            p.fogColor = H(0x1E1A4A);
            p.fogStart = 32f;
            p.fogEnd = 118f;
            p.ambientSky = H(0x565EB0);
            p.ambientEquator = H(0x3A3468);
            p.ambientGround = H(0x1A152B);
            p.skyZenith = H(0x0B0938);
            p.skyMid = H(0x192D8E);
            p.skyGround = H(0x08070B);
            p.cloudShadow = H(0x18153E);
            p.cloudLit = H(0x372EA8);
            p.cloudRim = H(0x8868DA);
            p.cobalt = H(0x192D8E);
            p.nebula = H(0x30145E);
            p.nebulaAmount = 0.42f;
            p.stars = 0.85f;
            p.cloudCover = 0.46f;
            p.moonDirection = new Vector3(-0.22f, 0.56f, 0.80f);
            p.moonSize = 0.0048f;
            p.moonLight = H(0x94A0EC);
            p.moonLightIntensity = 0.46f;
            p.warmLight = H(0xFF8F40);
            p.warmIntensity = 1.0f;
            p.warmRange = 1.0f;
            p.rimColor = H(0x929CFF);
            p.rimIntensity = 1.18f;
            p.audioSnapshot = "Interior";
            p.windVolume = 0.12f;
            p.droneVolume = 0.14f;
            p.reverb = AudioReverbPreset.StoneCorridor;
        });
    }
}
