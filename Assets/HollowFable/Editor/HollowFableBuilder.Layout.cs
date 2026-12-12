using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HollowFable.World;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Capítulo I, bloque B: blockout de P00, el Atrio y P01 generado desde el contrato espacial
    /// (Docs/Chapter01/THE_HOLLOW_FABLE_P00_P01_Layout.json), en metros y con las coordenadas tal cual.
    /// Escenas aparte (Scenes/Blockout), fuera de la build: las escenas jugables actuales no se tocan hasta
    /// que los bloques C–F lleven su contenido a esta geometría.
    /// Tras generar, una comprobación estática recorre cada enlace con rayos: suelo continuo, pendiente
    /// transitable y bloqueo físico solo donde el enlace declara un gate.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string LayoutPath = "Docs/Chapter01/THE_HOLLOW_FABLE_P00_P01_Layout.json";
        const string BlockoutDir = SceneDir + "/Blockout";
        const float ZoneWallH = 4f, CorridorWallH = 2.5f, TowerBand = 6f, SameLevel = 3f;

        // ------------------------------------------------------------ datos

#pragma warning disable 0649
        [Serializable] class LayoutFile { public string schema; public Region[] regions; public Zone[] towerFloors; public PortalLink[] portalLinks; public Anchor[] interactableAnchors; public SafeSpawn[] safeSpawns; }
        [Serializable] class Region { public string id, title; public Vector2 boundsXZ; public Zone[] zones; public Link[] links; }
        [Serializable] class Zone { public string id, title, role, notes; public float[] center; public Vector2 sizeXZ; public float yaw; }
        [Serializable] class Link { public string a, b, kind, gate, mode, notes; public Vector2[] polylineXZ; public float width; }
        [Serializable] class PortalLink { public string source, target, condition; public float[] arrival; public float yaw; }
        [Serializable] class Anchor { public string region, zone, id, kind; public float[] position; }
        [Serializable] class SafeSpawn { public string region, id; public float[] position; public float yaw; }
#pragma warning restore 0649

        static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);
        static Rect Footprint(Zone z) => new Rect(z.center[0] - z.sizeXZ.x / 2f, z.center[2] - z.sizeXZ.y / 2f, z.sizeXZ.x, z.sizeXZ.y);
        static bool Inside(Zone z, Vector3 p, float margin = 0.01f)
        {
            var r = Footprint(z);
            return p.x >= r.xMin - margin && p.x <= r.xMax + margin && p.z >= r.yMin - margin && p.z <= r.yMax + margin;
        }

        /// <summary>Lee el JSON. JsonUtility no admite arrays anidados: cada par [x,z] pasa a Vector2.</summary>
        static LayoutFile LoadLayout()
        {
            string json = File.ReadAllText(LayoutPath);
            json = Regex.Replace(json, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]", "{\"x\":$1,\"y\":$2}");
            var l = JsonUtility.FromJson<LayoutFile>(json);
            if (l == null || l.schema != "HF_LevelLayout_1") throw new Exception("Layout no reconocido: " + LayoutPath);
            return l;
        }

        /// <summary>Punto sobre el suelo de algún enlace de la región (dentro de su ancho).</summary>
        static bool OnLink(LayoutFile l, string region, Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var k in l.regions.First(r => r.id == region).links)
                for (int i = 0; i + 1 < k.polylineXZ.Length; i++)
                {
                    Vector2 a = k.polylineXZ[i], b = k.polylineXZ[i + 1], ab = b - a;
                    float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                    if (Vector2.Distance(q, a + ab * t) <= k.width / 2f) return true;
                }
            return false;
        }

        static IEnumerable<Zone> ZonesOf(LayoutFile l, string region) =>
            l.regions.First(r => r.id == region).zones.Concat(region == "P01" ? l.towerFloors : new Zone[0]);

        // ------------------------------------------------------- validación

        /// <summary>Validación del contrato (dry run): no toca escenas. Devuelve errores; los avisos van al informe.</summary>
        static List<string> ValidateLayout(LayoutFile l, StringBuilder report)
        {
            var errors = new List<string>();
            void Err(string m) { errors.Add(m); report.AppendLine("  ERROR " + m); }
            void Warn(string m) => report.AppendLine("  aviso " + m);

            var zoneIds = new HashSet<string>();
            foreach (var z in l.regions.SelectMany(r => r.zones).Concat(l.towerFloors))
                if (!zoneIds.Add(z.id)) Err("zona duplicada " + z.id);
            var anchorIds = new HashSet<string>();
            foreach (var a in l.interactableAnchors)
            {
                if (!anchorIds.Add(a.id)) Err("ancla duplicada " + a.id);
                if (zoneIds.Contains(a.id)) Err("ancla con el ID de una zona " + a.id);
                var zone = ZonesOf(l, a.region).FirstOrDefault(z => z.id == a.zone);
                if (zone == null) Err("ancla " + a.id + ": zona " + a.zone + " no existe en " + a.region);
                else if (!Inside(zone, V(a.position))) Warn("ancla " + a.id + " fuera de la huella de " + a.zone);
            }
            var spawnIds = new HashSet<string>();
            foreach (var s in l.safeSpawns)
            {
                if (!spawnIds.Add(s.id)) Err("spawn duplicado " + s.id);
                if (!ZonesOf(l, s.region).Any(z => Inside(z, V(s.position))) && !OnLink(l, s.region, V(s.position)))
                    Err("spawn " + s.id + " fuera de toda zona y enlace de " + s.region);
            }
            foreach (var r in l.regions)
            {
                var zones = ZonesOf(l, r.id).ToDictionary(z => z.id);
                foreach (var k in r.links)
                {
                    string name = k.a + "→" + k.b;
                    if (!zones.ContainsKey(k.a) || !zones.ContainsKey(k.b)) { Err("enlace " + name + " con zona inexistente"); continue; }
                    if (k.polylineXZ == null || k.polylineXZ.Length < 2) { Err("enlace " + name + " sin polilínea"); continue; }
                    var p0 = k.polylineXZ[0]; var pn = k.polylineXZ[k.polylineXZ.Length - 1];
                    if (!Inside(zones[k.a], new Vector3(p0.x, 0, p0.y))) Warn("enlace " + name + " no empieza dentro de " + k.a);
                    if (!Inside(zones[k.b], new Vector3(pn.x, 0, pn.y))) Warn("enlace " + name + " no acaba dentro de " + k.b);
                    if (k.width < 2f) Err("enlace " + name + " demasiado estrecho (" + k.width + " m)");
                }
            }
            foreach (var p in l.portalLinks)
            {
                string target = p.target.Split(':')[0];
                if (!zoneIds.Contains(p.source.Split(':')[0]) || !zoneIds.Contains(target)) Err("portal " + p.source + "→" + p.target + " con zona inexistente");
                var region = l.regions.FirstOrDefault(r => r.zones.Any(z => z.id == target));
                if (region != null && !ZonesOf(l, region.id).Any(z => Inside(z, V(p.arrival))) && !OnLink(l, region.id, V(p.arrival)))
                    Err("llegada del portal " + p.source + "→" + p.target + " fuera de toda zona");
            }
            return errors;
        }

        [MenuItem("Hollow Fable/Layout capítulo I/Validar (dry run)")]
        public static void ValidateLayoutMenu()
        {
            var report = new StringBuilder("Layout " + LayoutPath + "\n");
            var errors = ValidateLayout(LoadLayout(), report);
            WriteLayoutReport(report);
            if (errors.Count > 0) Debug.LogError("[Layout] " + errors.Count + " errores:\n" + report);
            else Debug.Log("[Layout] Contrato válido.\n" + report);
        }

        static void WriteLayoutReport(StringBuilder report)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/layout_report.txt", report.ToString());
        }

        // ---------------------------------------------------------- blockout

        static Mesh _unit;

        /// <summary>Caja unitaria escalada (no crea un mesh por tamaño) con colisión.</summary>
        static GameObject Block(string name, Transform parent, Vector3 center, Vector3 size, Quaternion rot, string mat)
        {
            if (_unit == null) _unit = K.Box(Vector3.one, 0.5f);
            var go = Part(name, parent, _unit, mat, Vector3.zero);
            go.transform.SetPositionAndRotation(center, rot);
            go.transform.localScale = size;
            go.AddComponent<BoxCollider>();
            return go;
        }

        const float MaxRamp = 30f;

        /// <summary>
        /// Recorrido 3D del enlace: plano a la cota de a mientras está en su huella, plano a la de b dentro de la
        /// suya y rampa entre ambos bordes. Si el tramo entre bordes no da para ≤30°, la rampa se alarga hacia
        /// dentro de la zona más baja (sobresale de su suelo; nunca se mete bajo la losa de la alta).
        /// </summary>
        static List<Vector3> LinkPath(Link k, Dictionary<string, Zone> zones)
        {
            var v = k.polylineXZ;
            var d = new float[v.Length];
            for (int i = 1; i < v.Length; i++) d[i] = d[i - 1] + Vector2.Distance(v[i - 1], v[i]);
            float total = d[v.Length - 1];
            Vector3 At(float s)
            {
                int i = 0;
                while (i + 2 < v.Length && d[i + 1] < s) i++;
                float seg = d[i + 1] - d[i];
                var p = seg > 0f ? Vector2.Lerp(v[i], v[i + 1], (s - d[i]) / seg) : v[i];
                return new Vector3(p.x, 0f, p.y);
            }
            Zone za = zones[k.a], zb = zones[k.b];
            float ya = za.center[1], yb = zb.center[1];
            float sA = 0f, sB = total;
            while (sA < total && Inside(za, At(sA))) sA += 0.1f;
            while (sB > 0f && Inside(zb, At(sB))) sB -= 0.1f;
            if (sB < sA) sA = sB = (sA + sB) / 2f;
            float need = Mathf.Abs(yb - ya) / Mathf.Tan(MaxRamp * Mathf.Deg2Rad);
            if (sB - sA < need)
            {
                if (ya < yb) sA = Mathf.Max(0f, sB - need);
                else sB = Mathf.Min(total, sA + need);
            }
            // Una rampa no acaba ni empieza a menos de medio ancho de una esquina: el suelo plano de la esquina la pisaría.
            float h = k.width / 2f, len = sB - sA;
            for (int i = 1; i + 1 < v.Length; i++)
            {
                if (d[i] > sB && d[i] <= sB + h) { sB = Mathf.Max(len, d[i] - h); sA = sB - len; }
                else if (d[i] < sA && d[i] >= sA - h) { sA = Mathf.Min(total - len, d[i] + h); sB = sA + len; }
            }
            sA = Mathf.Max(0f, sA); sB = Mathf.Min(total, sB);
            float Y(float s) => s <= sA ? ya : s >= sB ? yb : Mathf.Lerp(ya, yb, (s - sA) / (sB - sA));
            var ds = d.Concat(new[] { sA, sB }).Distinct().OrderBy(s => s).ToList();
            var pts = new List<Vector3>();
            foreach (var s in ds)
            {
                var p = At(s);
                p.y = Y(s);
                if (pts.Count == 0 || Vector3.Distance(pts[pts.Count - 1], p) > 0.01f) pts.Add(p);
            }
            return pts;
        }

        struct Crossing { public int edge; public float along, y, half; }

        /// <summary>
        /// Huecos en los muros de un rectángulo: allí donde el ancho de un pasillo a la misma cota (o el de un
        /// enlace propio de la zona, venga a la cota que venga) toca la franja del muro. Así se abren tanto los
        /// cruces como los roces de un pasillo que pasa junto a una esquina.
        /// </summary>
        static List<Crossing> Crossings(Rect r, float floorY, string zoneId, Region region, Dictionary<string, Zone> zones)
        {
            var list = new List<Crossing>();
            foreach (var k in region.links)
            {
                if (k.kind == "vertical") continue;
                bool own = k.a == zoneId || k.b == zoneId;
                float reach = k.width / 2f + 0.6f; // medio pasillo + medio muro + 0,1 m: ninguna rendija junto a la barandilla
                var path = LinkPath(k, zones);
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(path[i], path[i + 1]) / 0.25f));
                    for (int s = 0; s <= steps; s++)
                    {
                        var c = Vector3.Lerp(path[i], path[i + 1], (float)s / steps);
                        if (!own && Mathf.Abs(c.y - floorY) > SameLevel) continue;
                        for (int e = 0; e < 4; e++)
                        {
                            // 0: sur, 1: norte, 2: oeste, 3: este (línea central del muro, 0,5 m fuera del borde).
                            bool alongX = e < 2;
                            float line = e == 0 ? r.yMin - 0.5f : e == 1 ? r.yMax + 0.5f : e == 2 ? r.xMin - 0.5f : r.xMax + 0.5f;
                            float perp = Mathf.Abs((alongX ? c.z : c.x) - line);
                            if (perp >= reach) continue;
                            float along = alongX ? c.x : c.z;
                            if (along < (alongX ? r.xMin : r.yMin) - reach || along > (alongX ? r.xMax : r.yMax) + reach) continue;
                            list.Add(new Crossing { edge = e, along = along, y = c.y, half = Mathf.Sqrt(reach * reach - perp * perp) });
                        }
                    }
                }
            }
            return list;
        }

        /// <summary>Muros de 1 m alrededor de un rectángulo, con huecos donde lo cruzan los enlaces.</summary>
        static void WallsAround(Transform parent, string name, Rect r, float baseY, float height, List<Crossing> gaps)
        {
            for (int e = 0; e < 4; e++)
            {
                bool alongX = e < 2;
                // Los muros norte/sur cierran las esquinas; los laterales no se alargan (cortarían pasillos vecinos).
                float lo = alongX ? r.xMin - 1f : r.yMin, hi = alongX ? r.xMax + 1f : r.yMax;
                float line = e == 0 ? r.yMin - 0.5f : e == 1 ? r.yMax + 0.5f : e == 2 ? r.xMin - 0.5f : r.xMax + 0.5f;
                var cuts = gaps.Where(g => g.edge == e).OrderBy(g => g.along).ToList();
                float start = lo;
                void Run(float a, float b)
                {
                    if (b - a < 0.05f) return;
                    float mid = (a + b) / 2f;
                    var center = alongX ? new Vector3(mid, baseY + height / 2f, line) : new Vector3(line, baseY + height / 2f, mid);
                    var size = alongX ? new Vector3(b - a, height, 1f) : new Vector3(1f, height, b - a);
                    Block(name + "_Muro" + e, parent, center, size, Quaternion.identity, "Stone");
                }
                foreach (var g in cuts)
                {
                    Run(start, g.along - g.half);
                    start = Mathf.Max(start, g.along + g.half);
                }
                Run(start, hi);
            }
        }

        /// <summary>Losa con huecos rectangulares (escalera, ascensor): columnas en x y tramos en z.</summary>
        static void SlabWithHoles(Transform parent, string name, Rect r, float topY, params Rect[] holes)
        {
            var xs = new List<float> { r.xMin, r.xMax };
            foreach (var h in holes) { xs.Add(h.xMin); xs.Add(h.xMax); }
            xs = xs.Where(x => x >= r.xMin && x <= r.xMax).Distinct().OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float x0 = xs[i], x1 = xs[i + 1], cx = (x0 + x1) / 2f;
                if (x1 - x0 < 0.01f) continue;
                float z = r.yMin;
                foreach (var h in holes.Where(h => cx > h.xMin && cx < h.xMax).OrderBy(h => h.yMin))
                {
                    if (h.yMin > z) Block(name, parent, new Vector3(cx, topY - 0.5f, (z + h.yMin) / 2f), new Vector3(x1 - x0, 1f, h.yMin - z), Quaternion.identity, "Flagstone");
                    z = Mathf.Max(z, h.yMax);
                }
                if (r.yMax > z) Block(name, parent, new Vector3(cx, topY - 0.5f, (z + r.yMax) / 2f), new Vector3(x1 - x0, 1f, r.yMax - z), Quaternion.identity, "Flagstone");
            }
        }

        /// <summary>Tablón de a a b (superficie superior en la línea a–b), alargado e0/e1 por cada extremo.</summary>
        static void Plank(Transform parent, string name, Vector3 a, Vector3 b, float width, float e0, float e1, string mat = "Flagstone")
        {
            var dir = b - a;
            float len = dir.magnitude;
            if (len < 0.01f) return;
            var rot = Quaternion.LookRotation(dir / len);
            var center = (a + b) / 2f + rot * new Vector3(0f, -0.25f, (e1 - e0) / 2f);
            Block(name, parent, center, new Vector3(width, 0.5f, len + e0 + e1), rot, mat);
        }

        static Rect TowerRect(LayoutFile l) => Footprint(l.towerFloors[0]);

        /// <summary>Superficies ocupadas a cota parecida: ahí el corredor no lleva barandilla (está dentro de una zona).</summary>
        static bool Covered(Vector3 p, IEnumerable<Zone> zones) =>
            zones.Any(z => Inside(z, p, -0.2f) && Mathf.Abs(z.center[1] - p.y) < SameLevel);

        static void BuildLinks(Transform parent, LayoutFile l, Region region, Dictionary<string, Zone> zones)
        {
            var levelZones = zones.Values.ToList();
            foreach (var k in region.links)
            {
                if (k.kind == "vertical") continue;
                var root = Node("Enlace_" + k.a + "_" + k.b, parent, Vector3.zero).transform;
                var path = LinkPath(k, zones);
                bool Flat(int i) => i >= 0 && i + 1 < path.Count && Mathf.Abs(path[i + 1].y - path[i].y) < 0.01f;
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    Vector3 a = path[i], b = path[i + 1];
                    // Solo se alargan (para cubrir las esquinas) los tramos planos junto a otro plano o a un extremo:
                    // un plano alargado sobre una rampa de bajada dejaría un escalón.
                    float e0 = Flat(i) && (i == 0 || Flat(i - 1)) ? k.width / 2f : 0.3f;
                    float e1 = Flat(i) && (i + 2 == path.Count || Flat(i + 1)) ? k.width / 2f : 0.3f;
                    Plank(root, "Suelo", a, b, k.width, e0, e1);
                    // Barandillas solo en los tramos fuera de las zonas (pasos de 0,5 m).
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                    int runStart = -1;
                    for (int s = 0; s <= steps; s++)
                    {
                        bool open = s < steps && !Covered(Vector3.Lerp(a, b, (s + 0.5f) / steps), levelZones);
                        if (open && runStart < 0) runStart = s;
                        if (!open && runStart >= 0)
                        {
                            var ra = Vector3.Lerp(a, b, (float)runStart / steps);
                            var rb = Vector3.Lerp(a, b, (float)s / steps);
                            var fwd = (rb - ra).normalized;
                            var rot = Quaternion.LookRotation(fwd);
                            // En una esquina la barandilla exterior se alarga hasta cerrarla y la interior se recorta.
                            float t0 = runStart == 0 ? Turn(path, i) : 0f, t1 = s == steps ? Turn(path, i + 1) : 0f;
                            foreach (float side in new[] { -1f, 1f })
                            {
                                float c = k.width / 2f + 0.5f;
                                // Lado interior = mismo signo que el giro.
                                float x0 = t0 == 0f ? 0f : (t0 * side > 0f ? c : -c);
                                float x1 = t1 == 0f ? 0f : (t1 * side > 0f ? -c : c);
                                var pa = ra + fwd * x0; var pb = rb + fwd * x1;
                                if (Vector3.Dot(pb - pa, fwd) < 0.1f) continue;
                                Block("Baranda", root, (pa + pb) / 2f + rot * new Vector3(side * (k.width / 2f + 0.25f), 0f, 0f) + Vector3.up * CorridorWallH / 2f,
                                      new Vector3(0.5f, CorridorWallH, Vector3.Distance(pa, pb)), rot, "Stone");
                            }
                            runStart = -1;
                        }
                    }
                }
                if (!string.IsNullOrEmpty(k.gate)) BuildGateOn(root, k, path, ExitZone(zones[k.a], l, region));
            }
        }

        /// <summary>Giro en el vértice i del recorrido: −1 a la izquierda, +1 a la derecha, 0 recto o extremo.</summary>
        static float Turn(List<Vector3> path, int i)
        {
            if (i <= 0 || i + 1 >= path.Count) return 0f;
            Vector3 d1 = path[i] - path[i - 1], d2 = path[i + 1] - path[i];
            float cross = d1.x * d2.z - d1.z * d2.x;
            if (Mathf.Abs(cross) < 0.02f * new Vector2(d1.x, d1.z).magnitude * new Vector2(d2.x, d2.z).magnitude) return 0f;
            return cross < 0f ? 1f : -1f;
        }

        static readonly HashSet<string> _interactiveGates = new HashSet<string>();

        /// <summary>
        /// Bloqueo del enlace en el borde de la zona a. Atajo: la primera aparición es la verja que se abre
        /// solo desde el lado de a (ShortcutGate, +Z hacia a); el resto, FlagGate. Las nieblas son triggers
        /// (anclas); la escalera de la torre no se bloquea; el ascensor lleva su flag.
        /// </summary>
        /// <summary>Una zona dentro de la torre (S3) se sale por el muro de la torre, no por su propia huella.</summary>
        static Zone ExitZone(Zone z, LayoutFile l, Region region)
        {
            if (region.id != "P01") return z;
            var t = TowerRect(l);
            var r = Footprint(z);
            if (!t.Contains(r.min) || !t.Contains(r.max)) return z;
            return new Zone { id = z.id, center = new[] { t.center.x, z.center[1], t.center.y }, sizeXZ = t.size };
        }

        static void BuildGateOn(Transform parent, Link k, List<Vector3> path, Zone za)
        {
            if (k.gate.EndsWith("_FOG") || k.gate == "V_TOWER_ASCENT" || k.gate == "V_LIFT_OPEN") return;
            // Primer punto del recorrido que sale de la huella de a.
            Vector3 at = Vector3.zero, dir = Vector3.forward;
            bool found = false;
            for (int i = 0; i + 1 < path.Count && !found; i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.25f));
                for (int s = 1; s <= steps && !found; s++)
                {
                    var p = Vector3.Lerp(a, b, (float)s / steps);
                    if (Inside(za, p, -0.01f)) continue;
                    at = p + (b - a).normalized * 0.8f; // justo fuera del muro de a
                    dir = (b - a).normalized;
                    found = true;
                }
            }
            if (!found) { Debug.LogWarning("[Layout] Gate " + k.gate + " sin borde de " + k.a); return; }
            dir.y = 0f;
            float yaw = Quaternion.LookRotation(-dir).eulerAngles.y; // +Z del gate hacia el lado de a

            var marker = Node("Gate_" + k.gate, parent, at, new Vector3(0, yaw, 0));
            var m = marker.AddComponent<LevelMarker>();
            m.id = k.gate; m.kind = "gate"; m.notes = k.a + "→" + k.b; m.size = new Vector3(k.width, 4f, 0.5f);

            float span = k.width + 1.4f; // tapa todo el hueco del muro (ancho + 2 × 0,7 m)
            if (k.kind == "shortcut" && _interactiveGates.Add(k.gate))
            {
                var g = Place(_pGate, marker.transform, Vector3.zero);
                g.GetComponent<ShortcutGate>().gateId = k.gate;
                foreach (float side in new[] { -1f, 1f })
                    Block("Relleno", marker.transform, marker.transform.TransformPoint(new Vector3(side * (span + 5.2f) / 4f, 2f, 0f)),
                          new Vector3((span - 5.2f) / 2f, 4f, 0.8f), marker.transform.rotation, "StoneDark");
                return;
            }
            var bars = Block("Reja", marker.transform, marker.transform.TransformPoint(new Vector3(0, 2f, 0)), new Vector3(span, 4f, 0.4f), marker.transform.rotation, "Iron");
            var fg = marker.AddComponent<FlagGate>();
            fg.gateId = k.gate;
            fg.blocker = bars;
        }

        static void BuildZones(Transform parent, LayoutFile l, Region region, Dictionary<string, Zone> zones)
        {
            var tower = region.id == "P01" ? TowerRect(l) : Rect.zero;
            foreach (var z in region.zones)
            {
                var c = V(z.center);
                var go = Node("Zona_" + z.id, parent, c);
                var m = go.AddComponent<LevelMarker>();
                m.id = z.id; m.kind = z.role; m.notes = z.title + ". " + z.notes; m.size = new Vector3(z.sizeXZ.x, ZoneWallH, z.sizeXZ.y);
                // Dentro de la torre (S3 en lo alto) la geometría la pone la torre.
                var r = Footprint(z);
                if (region.id == "P01" && tower.Contains(r.min) && tower.Contains(r.max)) continue;
                Block("Suelo", go.transform, new Vector3(c.x, c.y - 0.5f, c.z), new Vector3(z.sizeXZ.x, 1f, z.sizeXZ.y), Quaternion.identity, "Flagstone");
                WallsAround(go.transform, "Z", r, c.y, ZoneWallH, Crossings(r, c.y, z.id, region, zones));
            }
        }

        // Torre del campanario (T0–T3): losas con hueco para escalera y ascensor, rampas en zigzag por x≈244.
        // Desviaciones del JSON: la escalera va en la mitad norte (z 201,5–212,5) porque la entrada oeste cruza
        // x≈244 hacia z≈194, y el ascensor en z=206 porque la pasarela de T3 sale al este por z=200 y pasa por x=264.
        const float StairZLow = 201.5f, StairZHigh = 212.5f;
        static readonly float[] StairX = { 242.5f, 245.5f };
        static Rect StairHole(int n) => new Rect(StairX[n % 2] - 1.5f, StairZLow, 3f, StairZHigh - StairZLow);
        static readonly Rect LiftHole = new Rect(264f - 1.7f, 206f - 1.7f, 3.4f, 3.4f);

        static void BuildTower(Transform parent, LayoutFile l, Region region, Dictionary<string, Zone> zones)
        {
            var root = Node("Torre_Campanario", parent, Vector3.zero).transform;
            var r = TowerRect(l);
            var floors = l.towerFloors.Where(t => t.role != "locked").OrderBy(t => t.center[1]).ToArray();
            for (int n = 0; n < floors.Length; n++)
            {
                var f = floors[n];
                float fy = f.center[1];
                var go = Node("Piso_" + f.id, root, V(f.center));
                var m = go.AddComponent<LevelMarker>();
                m.id = f.id; m.kind = f.role; m.notes = f.title + ". " + f.notes; m.size = new Vector3(f.sizeXZ.x, TowerBand, f.sizeXZ.y);
                // T0 apoya en la losa de la base (V08); los demás pisos se abren sobre la rampa que llega y el ascensor.
                if (n > 0) SlabWithHoles(go.transform, "Losa", r, fy, StairHole(n - 1), LiftHole);
                WallsAround(go.transform, f.id, r, fy, TowerBand, Crossings(r, fy, null, region, zones));
                // Barandilla del hueco del ascensor, abierta al oeste (por donde se sube a la plataforma).
                if (n > 0) WallsAround(go.transform, "HuecoAscensor", LiftHole, fy, 1.1f,
                                       new List<Crossing> { new Crossing { edge = 2, along = LiftHole.center.y, half = 1.7f } });
                if (n + 1 < floors.Length)
                {
                    float x = StairX[n % 2], up = floors[n + 1].center[1];
                    bool north = n % 2 == 0;
                    Plank(go.transform, "Rampa", new Vector3(x, fy, north ? StairZLow : StairZHigh), new Vector3(x, up, north ? StairZHigh : StairZLow), 3f, 0.3f, 0.3f);
                }
            }
            float top = floors[floors.Length - 1].center[1] + TowerBand;
            Block("Cubierta", root, new Vector3(r.center.x, top + 0.5f, r.center.y), new Vector3(r.width + 2f, 1f, r.height + 2f), Quaternion.identity, "StoneDark");
            var locked = l.towerFloors.FirstOrDefault(t => t.role == "locked");
            if (locked != null)
            {
                var go = Node("Piso_" + locked.id, root, V(locked.center));
                var m = go.AddComponent<LevelMarker>();
                m.id = locked.id; m.kind = locked.role; m.notes = locked.title + ". " + locked.notes; m.size = new Vector3(4f, 4f, 4f);
                Part("Campana", go.transform, K.Prism(8, 1.2f, 2.6f, 3.2f, 1f), "Bronze", Vector3.zero);
            }

            // Ascensor bidireccional base ↔ rellano superior, detenido hasta V_LIFT_OPEN.
            var lift = region.links.FirstOrDefault(k => k.mode == "lift");
            var liftGo = Node("Ascensor", root, new Vector3(LiftHole.center.x, floors[0].center[1], LiftHole.center.y));
            var platform = Block("Plataforma", liftGo.transform, liftGo.transform.position + Vector3.down * 0.25f, new Vector3(3.2f, 0.5f, 3.2f), Quaternion.identity, "WoodDark");
            var lc = liftGo.AddComponent<Lift>();
            lc.platform = platform.transform;
            lc.bottomY = platform.transform.position.y;
            lc.topY = lc.bottomY + (floors[floors.Length - 1].center[1] - floors[0].center[1]);
            lc.requiredFlag = lift != null ? lift.gate : "V_LIFT_OPEN";
            lc.radius = 2.6f;
        }

        static void BuildAnchors(Transform parent, LayoutFile l, string region)
        {
            var root = Node("Anclas", parent, Vector3.zero).transform;
            foreach (var a in l.interactableAnchors.Where(x => x.region == region))
            {
                var p = V(a.position);
                var go = Node("Ancla_" + a.id, root, p);
                var m = go.AddComponent<LevelMarker>();
                m.id = a.id; m.kind = a.kind; m.notes = a.zone; m.size = new Vector3(1f, 2f, 1f);
                switch (a.kind)
                {
                    case "sanctuary":
                        var sh = Place(_pShrine, go.transform, Vector3.zero).GetComponent<Shrine>();
                        sh.shrineId = a.id;
                        sh.displayName = ZonesOf(l, region).First(z => z.id == a.zone).title;
                        break;
                    case "trigger":
                        var t = go.AddComponent<BoxCollider>();
                        t.isTrigger = true;
                        t.center = Vector3.up * 2f;
                        t.size = new Vector3(8f, 4f, 2f);
                        m.size = t.size;
                        break;
                    default:
                        Part("Poste", go.transform, _unit, "StoneDark", new Vector3(0, 0.75f, 0)).transform.localScale = new Vector3(0.3f, 1.5f, 0.3f);
                        break;
                }
            }
        }

        static string BuildBlockoutScene(LayoutFile l, string regionId, string sceneName, string defaultSpawn, StringBuilder report)
        {
            var region = l.regions.First(r => r.id == regionId);
            var scene = NewScene(sceneName, out var world);
            Atmosphere(Profile("Blockout", p => { p.fogStart = 80f; p.fogEnd = 240f; p.windVolume = 0f; }));
            var zones = ZonesOf(l, regionId).ToDictionary(z => z.id);
            BuildZones(world, l, region, zones);
            BuildLinks(world, l, region, zones);
            if (regionId == "P01") BuildTower(world, l, region, zones);
            BuildAnchors(world, l, regionId);
            SafeSpawn start = null;
            foreach (var s in l.safeSpawns.Where(x => x.region == regionId))
            {
                Spawn(world, s.id, V(s.position), s.yaw);
                if (s.id == defaultSpawn) start = s;
            }
            Spawn(world, HollowFable.World.SpawnPoint.DefaultId, V(start.position), start.yaw);
            WalkCheck(l, region, zones, report);
            Place(_pRemnant, world, Vector3.zero);
            PlayerAndCamera(world, V(start.position), start.yaw);
            RetroAssetKit.EnsureFolder(BlockoutDir);
            string path = BlockoutDir + "/" + sceneName + ".unity";
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        /// <summary>
        /// Recorrido estático de cada enlace (sin Play): cada 0,5 m hay suelo a su cota, la pendiente es
        /// transitable y, a 1 m de altura, solo corta el paso un gate declarado en el enlace.
        /// </summary>
        static void WalkCheck(LayoutFile l, Region region, Dictionary<string, Zone> zones, StringBuilder report)
        {
            Physics.SyncTransforms();
            report.AppendLine("--- recorrido " + region.id);
            var paths = new List<(string name, string gate, List<Vector3> pts, Zone[] ends)>();
            foreach (var k in region.links.Where(k => k.kind != "vertical"))
            {
                var path = LinkPath(k, zones);
                var pts = new List<Vector3>();
                for (int i = 0; i + 1 < path.Count; i++)
                {
                    Vector3 a = path[i], b = path[i + 1];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                    for (int s = 0; s <= steps; s++) pts.Add(Vector3.Lerp(a, b, (float)s / steps));
                }
                paths.Add((k.a + "→" + k.b, k.gate, pts, new[] { zones[k.a], zones[k.b] }));
            }
            if (region.id == "P01")
            {
                // Escalera de la torre T0 → T3 (subida a pie siempre disponible).
                var floors = l.towerFloors.Where(t => t.role != "locked").OrderBy(t => t.center[1]).ToArray();
                for (int n = 0; n + 1 < floors.Length; n++)
                {
                    float x = StairX[n % 2]; bool north = n % 2 == 0;
                    var pts = new List<Vector3>();
                    for (int s = 0; s <= 24; s++)
                        pts.Add(new Vector3(x, Mathf.Lerp(floors[n].center[1], floors[n + 1].center[1], s / 24f),
                                            Mathf.Lerp(north ? StairZLow : StairZHigh, north ? StairZHigh : StairZLow, s / 24f)));
                    paths.Add(("escalera " + floors[n].id + "→" + floors[n + 1].id, null, pts, new Zone[0]));
                }
            }

            float maxSlope = Mathf.Tan(40f * Mathf.Deg2Rad);
            foreach (var (name, gate, pts, ends) in paths)
            {
                int noFloor = 0; string blockedBy = null; bool steep = false;
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = pts[i];
                    if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - p.y) > 0.6f) noFloor++;
                    if (i == 0) continue;
                    var q = pts[i - 1];
                    var flat = new Vector2(p.x - q.x, p.z - q.z).magnitude;
                    if (flat > 0.01f && Mathf.Abs(p.y - q.y) / flat > maxSlope) steep = true;
                    // Dentro de las zonas extremas se rodea lo que haya (santuario, el propio jugador): solo cuentan los pasos.
                    if (ends.Any(z => Inside(z, p, -1f) || Inside(z, q, -1f))) continue;
                    var from = q + Vector3.up; var to = p + Vector3.up;
                    if (blockedBy == null && Physics.Raycast(from, to - from, out var wall, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var gm = wall.collider.GetComponentInParent<LevelMarker>();
                        blockedBy = gm != null && gm.kind == "gate" ? gm.id : wall.collider.name + " @" + wall.point.ToString("F1");
                    }
                }
                bool gateExpected = !string.IsNullOrEmpty(gate) && !gate.EndsWith("_FOG") && gate != "V_TOWER_ASCENT";
                bool ok = noFloor == 0 && !steep && (gateExpected ? blockedBy == gate : blockedBy == null);
                string line = (ok ? "  OK    " : "  FALLO ") + name + (gateExpected ? " [" + gate + "]" : "")
                              + (noFloor > 0 ? " sin suelo en " + noFloor + " puntos" : "") + (steep ? " pendiente > 40°" : "")
                              + (blockedBy != null && blockedBy != gate ? " bloqueado por " + blockedBy : "")
                              + (gateExpected && blockedBy != gate ? " (el gate no bloquea)" : "");
                report.AppendLine(line);
                if (!ok) Debug.LogError("[Layout] " + region.id + " " + line.Trim());
            }
        }

        /// <summary>Paso del BuildAll: valida y genera las tres escenas de blockout (fuera de la build).</summary>
        static void BuildChapterBlockout()
        {
            var report = new StringBuilder("Layout " + LayoutPath + "\n");
            var layout = LoadLayout();
            var errors = ValidateLayout(layout, report);
            if (errors.Count > 0)
            {
                WriteLayoutReport(report);
                Debug.LogError("[Layout] Contrato con errores; no se genera el blockout:\n" + report);
                return;
            }
            _interactiveGates.Clear();
            _unit = null;
            BuildBlockoutScene(layout, "P00", "P00_SilentChapel_Blockout", "START_C00", report);
            BuildBlockoutScene(layout, "ATR", "ATR_Atrium_Blockout", "ARRIVAL_P00", report);
            BuildBlockoutScene(layout, "P01", "P01_BellValley_Blockout", "START_V00", report);
            WriteLayoutReport(report);
            Debug.Log("[Layout] Blockout generado. Informe: Logs/layout_report.txt");
        }
    }
}
