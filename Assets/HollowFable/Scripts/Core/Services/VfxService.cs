using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Efectos de partículas configurados por código (sin prefabs): chispas e impacto, parry,
    /// curación, ceniza al morir un enemigo, polvo de esquiva, llamas y brasas de los fuegos y polvo
    /// de estrellas de ambiente. Partículas aditivas lisas (HollowFable/Particle) con las texturas
    /// de Resources/Vfx: destello suave y estrella de cuatro puntas, como en las referencias.
    /// Un sistema por tipo de efecto puntual: se emite en la posición pedida (barato y sin instanciar).
    /// </summary>
    public sealed class VfxService : MonoBehaviour
    {
        static VfxService _instance;

        Material _soft, _star;
        ParticleSystem _sparks, _flash, _ichor, _stars, _motes, _dust;
        readonly Light[] _lights = new Light[4];
        readonly float[] _lightEnd = new float[4];
        readonly float[] _lightPeak = new float[4];
        int _nextLight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        /// <summary>Partículas emitidas desde el arranque (para las pruebas automáticas).</summary>
        public static int Emitted { get; private set; }

        void Awake()
        {
            _instance = this;
            _soft = Resources.Load<Material>("Vfx/M_ParticleSoft");
            _star = Resources.Load<Material>("Vfx/M_ParticleStar");
            if (_soft == null || _star == null)
            {
                Debug.LogWarning("[HollowFable] Sin materiales Resources/Vfx: efectos desactivados.");
                return;
            }
            _sparks = Make("Chispas", _soft, ParticleSystemRenderMode.Stretch, 1.6f);
            _flash = Make("Destello", _soft, ParticleSystemRenderMode.Billboard, 0f);
            _ichor = Make("Icor", _soft, ParticleSystemRenderMode.Billboard, 1.1f);
            _stars = Make("Estrellas", _star, ParticleSystemRenderMode.Billboard, 0f);
            _motes = Make("Motas", _star, ParticleSystemRenderMode.Billboard, -0.05f);
            _dust = Make("Polvo", _soft, ParticleSystemRenderMode.Billboard, -0.02f);

            for (int i = 0; i < _lights.Length; i++)
            {
                var l = new GameObject("LuzImpacto" + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.range = 5f;
                l.enabled = false;
                _lights[i] = l;
            }
        }

        ParticleSystem Make(string name, Material mat, ParticleSystemRenderMode mode, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 600;
            main.gravityModifier = gravity;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeOut());
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.045f; r.lengthScale = 1.2f; }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Gradient FadeOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void Burst(ParticleSystem ps, Vector3 pos, int count, float speedMin, float speedMax, float lifeMin, float lifeMax,
                   float sizeMin, float sizeMax, Color a, Color b, Vector3 bias = default, float spread = 1f)
        {
            if (ps == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (Random.insideUnitSphere * spread + bias).normalized;
                ep.position = pos;
                ep.velocity = dir * Random.Range(speedMin, speedMax);
                ep.startLifetime = Random.Range(lifeMin, lifeMax);
                ep.startSize = Random.Range(sizeMin, sizeMax);
                ep.startColor = Color.Lerp(a, b, Random.value);
                ep.rotation = Random.Range(0f, 360f);
                ps.Emit(ep, 1);
            }
            Emitted += count;
        }

        void Flash(Vector3 pos, Color color, float size, float life)
        {
            if (_flash == null) return;
            var ep = new ParticleSystem.EmitParams { position = pos, startColor = color, startSize = size, startLifetime = life, velocity = Vector3.zero };
            _flash.Emit(ep, 1);
            Emitted++;
        }

        void PulseLight(Vector3 pos, Color color, float intensity, float duration)
        {
            var l = _lights[_nextLight];
            _lightEnd[_nextLight] = Time.unscaledTime + duration;
            _lightPeak[_nextLight] = intensity;
            _nextLight = (_nextLight + 1) % _lights.Length;
            l.transform.position = pos;
            l.color = color;
            l.intensity = intensity;
            l.enabled = true;
        }

        void Update()
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                var l = _lights[i];
                if (!l.enabled) continue;
                float left = _lightEnd[i] - Time.unscaledTime;
                if (left <= 0f) l.enabled = false;
                else l.intensity = _lightPeak[i] * Mathf.Clamp01(left / 0.12f);
            }
        }

        // ------------------------------------------------------------------ API

        static readonly Color SparkHot = new Color(1f, 0.92f, 0.62f), SparkWarm = new Color(1f, 0.5f, 0.16f);
        static readonly Color IchorA = new Color(0.55f, 0.22f, 1f), IchorB = new Color(0.85f, 0.25f, 0.55f);
        static readonly Color Visor = new Color(0.718f, 0.867f, 0.961f);

        /// <summary>Impacto de arma: chispas, destello, gotas de icor violeta y luz breve.</summary>
        public static void Hit(Vector3 pos, Vector3 dir, bool heavy)
        {
            var i = _instance;
            if (i == null || i._sparks == null) return;
            int n = heavy ? 26 : 16;
            i.Burst(i._sparks, pos, n, 3f, heavy ? 9f : 6.5f, 0.25f, 0.5f, 0.08f, 0.14f, SparkHot, SparkWarm, dir * 0.8f + Vector3.up * 0.3f);
            i.Burst(i._ichor, pos, heavy ? 14 : 9, 1.2f, 3f, 0.4f, 0.8f, 0.12f, 0.22f, IchorA, IchorB, dir * 0.6f + Vector3.up * 0.5f);
            i.Burst(i._stars, pos, heavy ? 6 : 3, 1f, 2.5f, 0.2f, 0.35f, 0.3f, 0.5f, SparkHot, Color.white);
            i.Flash(pos, new Color(1f, 0.75f, 0.45f), heavy ? 1.6f : 1.1f, 0.14f);
            i.PulseLight(pos, new Color(1f, 0.62f, 0.3f), heavy ? 3.5f : 2.4f, 0.12f);
        }

        /// <summary>Parry: anillo de estrellas frías del color del visor y chispas blancas.</summary>
        public static void Parry(Vector3 pos)
        {
            var i = _instance;
            if (i == null || i._stars == null) return;
            var cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * Mathf.PI * 2f;
                ep.position = pos;
                ep.velocity = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * 4.2f;
                ep.startLifetime = 0.32f;
                ep.startSize = 0.22f;
                ep.startColor = Visor;
                i._stars.Emit(ep, 1);
            }
            Emitted += 18;
            i.Burst(i._sparks, pos, 14, 4f, 8f, 0.12f, 0.28f, 0.04f, 0.07f, Color.white, Visor);
            i.Flash(pos, Visor, 1.6f, 0.12f);
            i.PulseLight(pos, Visor, 3f, 0.16f);
        }

        /// <summary>Curación: motas verde-doradas que suben alrededor del cuerpo.</summary>
        public static void Heal(Vector3 feet, float height)
        {
            var i = _instance;
            if (i == null || i._motes == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < 36; k++)
            {
                Vector2 c = Random.insideUnitCircle * 0.55f;
                ep.position = feet + new Vector3(c.x, Random.Range(0.1f, height * 0.8f), c.y);
                ep.velocity = Vector3.up * Random.Range(0.6f, 1.4f);
                ep.startLifetime = Random.Range(0.8f, 1.4f);
                ep.startSize = Random.Range(0.14f, 0.26f);
                ep.startColor = Color.Lerp(new Color(0.55f, 0.95f, 0.35f), new Color(1f, 0.82f, 0.4f), Random.value);
                i._motes.Emit(ep, 1);
            }
            Emitted += 36;
            i.PulseLight(feet + Vector3.up * height * 0.5f, new Color(0.6f, 1f, 0.45f), 2f, 0.6f);
        }

        /// <summary>Muerte de un enemigo: ceniza lavanda y motas que suben (los Ecos que se libera).</summary>
        public static void EnemyDeath(Vector3 pos)
        {
            var i = _instance;
            if (i == null || i._motes == null) return;
            i.Burst(i._dust, pos + Vector3.up * 0.8f, 22, 0.3f, 1.2f, 0.9f, 1.6f, 0.4f, 0.8f,
                    new Color(0.22f, 0.16f, 0.42f), new Color(0.32f, 0.2f, 0.5f), Vector3.up * 0.6f);
            i.Burst(i._motes, pos + Vector3.up * 1f, 24, 0.6f, 2f, 1f, 1.8f, 0.1f, 0.2f,
                    new Color(0.64f, 0.66f, 0.91f), new Color(0.52f, 0.36f, 0.9f), Vector3.up * 1.2f);
        }

        /// <summary>Polvo al rodar o esquivar.</summary>
        public static void Dust(Vector3 feet)
        {
            var i = _instance;
            if (i == null || i._dust == null) return;
            i.Burst(i._dust, feet + Vector3.up * 0.15f, 8, 0.4f, 1.2f, 0.4f, 0.7f, 0.35f, 0.6f,
                    new Color(0.16f, 0.14f, 0.26f), new Color(0.22f, 0.2f, 0.32f), Vector3.up * 0.2f, 0.8f);
        }

        // --------------------------------------------------------- efectos fijos

        /// <summary>Llama animada (lenguas que suben) y brasas para un fuego; <paramref name="scale"/> ≈ tamaño.</summary>
        public static void AttachFire(Transform at, float scale)
        {
            var i = _instance;
            if (i == null || i._soft == null) return;
            var flame = Loop("Llama", at, i._soft, ParticleSystemSimulationSpace.Local, 44f * Mathf.Sqrt(scale), 0f);
            var main = flame.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f * scale, 1.4f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * scale, 0.65f * scale);
            var shape = flame.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.1f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = flame.colorOverLifetime;
            col.color = new ParticleSystem.MinMaxGradient(Gradient3(new Color(1f, 0.88f, 0.5f), new Color(1f, 0.5f, 0.14f), new Color(0.7f, 0.12f, 0.06f)));
            flame.Play();

            var embers = Loop("Brasas", at, i._soft, ParticleSystemSimulationSpace.World, 5f * scale, -0.06f);
            main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            shape = embers.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.12f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var noise = embers.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;
            col = embers.colorOverLifetime;
            col.color = new ParticleSystem.MinMaxGradient(Gradient3(new Color(1f, 0.8f, 0.4f), new Color(1f, 0.45f, 0.12f), new Color(0.6f, 0.1f, 0.05f)));
            embers.Play();
        }

        /// <summary>Polvo de estrellas que flota y titila en una caja (constelaciones de las referencias).</summary>
        public static void AttachMotes(Transform at, Vector3 box, float rate, Color a, Color b)
        {
            var i = _instance;
            if (i == null || i._star == null) return;
            var ps = Loop("PolvoEstrellas", at, i._star, ParticleSystemSimulationSpace.World, rate, -0.01f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.maxParticles = 400;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var col = ps.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.3f, 0.45f),
                              new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 1f));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            ps.Play();
        }

        static ParticleSystem Loop(string name, Transform at, Material mat, ParticleSystemSimulationSpace space, float rate, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(at, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = space;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.gravityModifier = gravity;
            main.maxParticles = 120;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            var col = ps.colorOverLifetime; col.enabled = true;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Gradient3(Color a, Color b, Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.45f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }
    }
}
