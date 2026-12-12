using System;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Movimiento secundario para cadenas de huesos (capa del caballero, orejas del duende): cada nudo es una
    /// partícula Verlet con gravedad, inercia del cuerpo y un muelle que la devuelve a su pose animada;
    /// la longitud de cada segmento se conserva y unas esferas evitan que atraviese piernas y cadera.
    /// Corre después de <see cref="CharacterRig"/>, así que reacciona a la animación de ese mismo frame.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class SpringChains : MonoBehaviour
    {
        [Serializable]
        public sealed class Chain
        {
            [Tooltip("Huesos de raíz a punta; el último elemento es el nodo de la punta (\"_fin\").")]
            public Transform[] nodes;
        }

        [Serializable]
        public struct SphereCollider
        {
            public Transform bone;
            public Vector3 offset;
            public float radius;
        }

        public Chain[] chains = new Chain[0];
        public SphereCollider[] colliders = new SphereCollider[0];

        [Header("Física")]
        [Range(0f, 1f)] public float stiffness = 0.06f;   // vuelta a la pose animada por paso
        [Range(0f, 1f)] public float damping = 0.1f;      // pérdida de velocidad por paso
        public float gravity = 9f;
        [Tooltip("Cuánto se arrastra la cadena con el movimiento del personaje (1 = todo).")]
        [Range(0f, 1f)] public float inertia = 0.8f;
        [Tooltip("Rigidez extra en los primeros nudos (0 = igual en toda la cadena).")]
        [Range(0f, 1f)] public float rootStiffness = 0.25f;
        [Tooltip("Aleteo suave, como una corriente de aire.")]
        public float flutter = 0.4f;
        [Tooltip("Las partículas no pasan por delante de este plano (espacio del personaje, eje Z); NaN para desactivar.")]
        public float minLocalZ = float.NaN;

        const float Step = 1f / 90f;

        Vector3[][] _pos, _prev, _anim;
        float[][] _len;
        Quaternion[][] _rest;
        Vector3 _lastRoot;
        float _acc;
        bool _ready;

        void Start() => Init();

        void OnEnable() => _ready = false;

        void Init()
        {
            int n = chains.Length;
            // La pose de reposo se toma una vez: al reactivarse (ClipRig la apaga mientras anima el manto) la tela no está en reposo.
            bool keepRest = _rest != null && _rest.Length == n;
            _pos = new Vector3[n][]; _prev = new Vector3[n][]; _anim = new Vector3[n][];
            _len = new float[n][];
            if (!keepRest) _rest = new Quaternion[n][];
            for (int c = 0; c < n; c++)
            {
                var nodes = chains[c].nodes;
                int m = nodes.Length;
                _pos[c] = new Vector3[m]; _prev[c] = new Vector3[m]; _anim[c] = new Vector3[m];
                _len[c] = new float[m];
                if (!keepRest) _rest[c] = new Quaternion[m];
                for (int i = 0; i < m; i++)
                {
                    if (!keepRest) _rest[c][i] = nodes[i].localRotation;
                    _pos[c][i] = _prev[c][i] = nodes[i].position;
                    _len[c][i] = i == 0 ? 0f : Vector3.Distance(nodes[i].position, nodes[i - 1].position);
                }
            }
            _lastRoot = transform.position;
            _ready = true;
        }

        void LateUpdate()
        {
            if (!_ready) Init();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // Teletransporte o cambio brusco: se recoloca sin simular (evita latigazos).
            if ((transform.position - _lastRoot).sqrMagnitude > 4f) Init();
            Vector3 moved = transform.position - _lastRoot;
            _lastRoot = transform.position;

            for (int c = 0; c < chains.Length; c++)
            {
                var nodes = chains[c].nodes;
                for (int i = 0; i < nodes.Length; i++) nodes[i].localRotation = _rest[c][i];
                for (int i = 0; i < nodes.Length; i++) _anim[c][i] = nodes[i].position;
                // El cuerpo arrastra la tela solo en parte: el resto es inercia.
                for (int i = 1; i < nodes.Length; i++)
                {
                    _pos[c][i] += moved * (1f - inertia);
                    _prev[c][i] += moved * (1f - inertia);
                }
            }

            _acc += dt;
            int steps = 0;
            while (_acc >= Step && steps < 6)
            {
                _acc -= Step;
                steps++;
                Simulate(Step);
            }
            if (steps == 0) Simulate(0f);

            for (int c = 0; c < chains.Length; c++) Pose(c);
        }

        void Simulate(float h)
        {
            Vector3 g = Vector3.down * gravity * h * h;
            float t = Time.time;
            for (int c = 0; c < chains.Length; c++)
            {
                var p = _pos[c];
                var prev = _prev[c];
                var anim = _anim[c];
                int m = p.Length;
                p[0] = anim[0];
                for (int i = 1; i < m; i++)
                {
                    Vector3 v = (p[i] - prev[i]) * (1f - damping);
                    prev[i] = p[i];
                    Vector3 wind = flutter > 0f
                        ? transform.TransformDirection(new Vector3(Mathf.Sin(t * 1.7f + c * 1.3f + i), 0f, -Mathf.Abs(Mathf.Sin(t * 0.9f + c))) * (flutter * 0.0004f * i))
                        : Vector3.zero;
                    p[i] += v + g + wind;
                    float k = Mathf.Lerp(stiffness + rootStiffness, stiffness, (i - 1f) / Mathf.Max(1, m - 2));
                    p[i] += (anim[i] - p[i]) * k;
                }
                for (int iter = 0; iter < 2; iter++)
                {
                    for (int i = 1; i < m; i++)
                    {
                        Collide(ref p[i]);
                        Vector3 d = p[i] - p[i - 1];
                        float len = d.magnitude;
                        if (len > 1e-5f) p[i] = p[i - 1] + d * (_len[c][i] / len);
                    }
                }
            }
        }

        void Collide(ref Vector3 x)
        {
            for (int k = 0; k < colliders.Length; k++)
            {
                var col = colliders[k];
                if (!col.bone) continue;
                Vector3 center = col.bone.TransformPoint(col.offset);
                Vector3 d = x - center;
                float r = col.radius;
                if (d.sqrMagnitude < r * r)
                    x = center + (d.sqrMagnitude > 1e-8f ? d.normalized : -transform.forward) * r;
            }
            if (!float.IsNaN(minLocalZ))
            {
                Vector3 l = transform.InverseTransformPoint(x);
                if (l.z > minLocalZ) { l.z = minLocalZ; x = transform.TransformPoint(l); }
            }
        }

        void Pose(int c)
        {
            var nodes = chains[c].nodes;
            var p = _pos[c];
            for (int i = 0; i < nodes.Length - 1; i++)
            {
                Vector3 from = nodes[i + 1].position - nodes[i].position;
                Vector3 to = p[i + 1] - nodes[i].position;
                if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) continue;
                nodes[i].rotation = Quaternion.FromToRotation(from, to) * nodes[i].rotation;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.5f);
            foreach (var col in colliders)
                if (col.bone) Gizmos.DrawWireSphere(col.bone.TransformPoint(col.offset), col.radius);
        }
    }
}
