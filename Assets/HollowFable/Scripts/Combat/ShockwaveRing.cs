using HollowFable.Core;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>
    /// Onda expansiva de la campanada del Sacristán: un anillo bajo (franja en el suelo y faldón de 0,35 m)
    /// que crece desde los pies del jefe. No se esquiva rodando ni se para: hay que saltarla.
    /// Golpea al jugador una sola vez por onda.
    /// </summary>
    public sealed class ShockwaveRing : MonoBehaviour
    {
        const float Speed = 9f, Band = 0.7f, Wall = 0.35f, Lift = 0.05f, JumpClear = 0.4f;
        const int Segments = 64;
        static readonly Color Bronze = new Color(1f, 0.62f, 0.25f);

        /// <summary>Ondas lanzadas desde el arranque (para la QA).</summary>
        public static int Spawned { get; private set; }

        Damageable _owner;
        float _maxRadius, _damage, _radius, _nextDust;
        bool _hit;
        Mesh _mesh;
        readonly Vector3[] _verts = new Vector3[Segments * 4];
        readonly Color[] _colors = new Color[Segments * 4];

        public static ShockwaveRing Spawn(Damageable owner, Vector3 origin, float maxRadius, float damage)
        {
            Spawned++;
            var go = new GameObject("OndaCampana");
            go.transform.position = origin;
            var ring = go.AddComponent<ShockwaveRing>();
            ring._owner = owner;
            ring._maxRadius = maxRadius;
            ring._damage = damage;
            ring._radius = 0.5f;
            ring._mesh = new Mesh { name = "HF_OndaCampana" };
            ring._mesh.MarkDynamic();
            ring.Rebuild();
            // Anillos: 0 borde interior, 1 centro de la franja (pie del faldón), 2 borde exterior, 3 lo alto del faldón.
            var uv = new Vector2[Segments * 4];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f); // centro de la textura suave: la forma la da el color
            var tris = new int[Segments * 36];
            for (int i = 0, k = 0; i < Segments; i++)
            {
                int j = (i + 1) % Segments;
                foreach (var (a, b) in new[] { (0, 1), (1, 2), (1, 3) })
                {
                    int ai = a * Segments + i, aj = a * Segments + j, bi = b * Segments + i, bj = b * Segments + j;
                    tris[k++] = ai; tris[k++] = bi; tris[k++] = bj;
                    tris[k++] = ai; tris[k++] = bj; tris[k++] = aj;
                    // Caras dobles: el material de partículas puede descartar las traseras.
                    tris[k++] = ai; tris[k++] = bj; tris[k++] = bi;
                    tris[k++] = ai; tris[k++] = aj; tris[k++] = bj;
                }
            }
            ring._mesh.uv = uv;
            ring._mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = ring._mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Resources.Load<Material>("Vfx/M_ParticleSoft");
            mr.enabled = mr.sharedMaterial != null; // sin material de Vfx sólo queda el polvo
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return ring;
        }

        void Update()
        {
            if (_owner == null || _owner.IsDead) { Destroy(gameObject); return; } // el jefe cayó: la onda se apaga
            float prev = _radius;
            _radius += Speed * Time.deltaTime;
            if (!_hit) TryHit(prev - Band * 0.5f, _radius + Band * 0.5f);
            if (_radius >= _maxRadius) { Destroy(gameObject); return; }
            Rebuild();
            if (Time.time >= _nextDust)
            {
                _nextDust = Time.time + 0.07f;
                for (int i = 0; i < 3; i++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    VfxService.Dust(transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _radius);
                }
            }
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>Barre la franja recorrida este frame: si el jugador está en ella con los pies abajo, le golpea.</summary>
        void TryHit(float inner, float outer)
        {
            var pc = PlayerController.Instance;
            var p = pc != null ? pc.Vitals : null;
            if (p == null || p.IsDead || (_owner != null && p.team == _owner.team)) return;
            Vector3 d = p.transform.position - transform.position;
            float dy = d.y;
            d.y = 0f;
            float r = d.magnitude;
            if (r < inner || r > outer) return;
            if (dy >= JumpClear || dy < -2f) return; // saltó por encima (o está en otra altura)
            _hit = true;
            var info = new DamageInfo
            {
                Amount = _damage, PoiseDamage = 50f, Heavy = true, Attacker = _owner, Unblockable = true,
                HitPoint = p.Center, Direction = r > 0.01f ? d / r : Vector3.forward,
            };
            if (p.ApplyDamage(info) == HitResult.Hit)
            {
                AudioService.Play(Sfx.Hit, info.HitPoint);
                VfxService.Hit(info.HitPoint, info.Direction, true);
                HitStop.Freeze(HitStop.Hurt);
            }
        }

        void Rebuild()
        {
            float fade = 1f - Mathf.Pow(Mathf.Clamp01(_radius / _maxRadius), 2f);
            Color lit = new Color(Bronze.r, Bronze.g, Bronze.b, fade), off = new Color(Bronze.r, Bronze.g, Bronze.b, 0f);
            float rIn = Mathf.Max(0f, _radius - Band * 0.5f), rOut = _radius + Band * 0.5f;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _verts[i] = dir * rIn + Vector3.up * Lift;
                _verts[Segments + i] = dir * _radius + Vector3.up * Lift;
                _verts[Segments * 2 + i] = dir * rOut + Vector3.up * Lift;
                _verts[Segments * 3 + i] = dir * _radius + Vector3.up * Wall;
                _colors[i] = off;
                _colors[Segments + i] = lit;
                _colors[Segments * 2 + i] = off;
                _colors[Segments * 3 + i] = off;
            }
            _mesh.vertices = _verts;
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();
        }
    }
}
