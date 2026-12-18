using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HollowFable.Core
{
    /// <summary>
    /// Anima un jefe con esqueleto Generic y clips propios (B01, Sacristán Ciego) a partir del mismo contrato que
    /// <see cref="CharacterRig"/> (Pose, PoseT, Heavy), como <see cref="ClipRig"/> con el jugador pero sin Humanoid
    /// ni retargeting. La IA y el combate no cambian: solo se sustituye la animación procedural.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class BossClips : MonoBehaviour
    {
        public Animator animator;
        public CharacterRig rig;
        public AnimationClip idle, walk, light, heavy, stagger, death;
        [Tooltip("Velocidad (m/s) a la que no resbalan los pies con el clip de andar.")]
        public float walkReference = 0.69f;
        [Tooltip("Cadencia máxima del clip de andar: más rápido parecería un dibujo acelerado (los pies resbalan un poco).")]
        public float maxCadence = 2.2f;
        [Tooltip("Tramos (0..1) de fin de la carga, fin del golpe y fin de la recuperación: golpe ligero (Sweep) y pesado (Toll).")]
        public Vector3 lightWindow = new Vector3(0.36f, 0.48f, 0.92f), heavyWindow = new Vector3(0.40f, 0.55f, 0.92f);
        [Header("Ataques especiales (rig.Combo; sin clip, no hay ataque especial)")]
        [Tooltip("Combo 1, barrido trasero: base del giro con la campana; se le suman giros de torso y brazo derecho.")]
        public AnimationClip backSweep;
        [Tooltip("Combo 2, campanazo: campana alzada delante; el bastón (brazo izquierdo) la golpea al empezar Strike.")]
        public AnimationClip bellStrike;
        public Vector3 backSweepWindow = new Vector3(0.36f, 0.48f, 0.92f), bellStrikeWindow = new Vector3(0.35f, 0.45f, 0.95f);
        [Tooltip("Acentos de cuerpo en los golpes normales (encogerse, ladear la cabeza para escuchar, soltar con inercia). Solo B01: los ejes suponen su esqueleto.")]
        public bool accents;
        [Header("Fase II")]
        public Renderer body;
        public Material phaseTwoMaterial;

        const int Idle = 0, Walk = 1, Light = 2, Heavy = 3, Stagger = 4, Death = 5, BackSweep = 6, BellStrike = 7, Count = 8;
        PlayableGraph _graph;
        AnimationMixerPlayable _mix;
        AnimationClipPlayable[] _p;
        AnimationClip[] _clips;
        readonly float[] _w = new float[Count];
        Vector3 _last;
        float _speed, _walkPhase, _idleTime;
        bool _ready;
        // Giros sumados a los huesos tras Evaluate (grados, en ejes del jefe). Sin hueso con ese nombre, no se aplican.
        Transform _spine, _chest, _armR, _armL, _foreL, _clapper, _head;
        float _ovW, _ring = -1f;
        RigPose _lastPose;

        // Giros del overlay, en este orden: cadera (Spine, arriba), pecho (arriba), brazo der. (alzar de lado, girar),
        // inclinación (Spine, derecha; + adelante), brazo izq. (alzar, - adelante/arriba; girar), codo izq., cabeza (ladeo).
        const int Yaw = 0, ChestYaw = 1, RaiseR = 2, YawR = 3, Lean = 4, RaiseL = 5, YawL = 6, BendL = 7, Tilt = 8, N = 9;
        readonly float[] _o = new float[N];
        static readonly float[] Zero = new float[N];
        // Poses clave: cada golpe va de la carga (anticipación) al golpe (seguimiento) con sobrepaso y vuelve a cero.
        // Golpe ligero (Sweep): se encoge, enrosca el pecho hacia la campana y ladea la cabeza para escuchar.
        static readonly float[] LightLoad = { 8f, 16f, 0f, 0f, -7f, 0f, 0f, 0f, 14f };
        static readonly float[] LightHit = { -10f, -18f, 0f, 0f, 9f, 0f, 0f, 0f, 0f };
        // Golpe pesado (Toll): se echa atrás con la cabeza ladeada y cae con todo el peso hacia delante.
        static readonly float[] HeavyLoad = { 0f, 6f, 0f, 0f, -12f, 0f, 0f, 0f, 16f };
        static readonly float[] HeavyHit = { 0f, -4f, 0f, 0f, 14f, 0f, 0f, 0f, -4f };
        // Barrido trasero, para un giro a la derecha (el izquierdo invierte los giros sobre "arriba"): se enrosca al
        // revés y agacha, gira con la cadera delante y la campana rezagada, y la campana latiguea en el sentido del giro.
        static readonly float[] SweepCoil = { -14f, -10f, 40f, -30f, 7f, 0f, 0f, 0f, 12f };
        static readonly float[] SweepWhirl = { -6f, -14f, 70f, -55f, 2f, 0f, 0f, 0f, 0f };
        static readonly float[] SweepHit = { 12f, 22f, 62f, 50f, 6f, 0f, 0f, 0f, 0f };
        // Campanazo: escucha (reverencia y cabeza ladeada), alza el bastón muy atrás, lo deja caer acelerando y toca la
        // campana justo al acabar la carga (Strike, PoseT = 0); rebota con el impacto.
        static readonly float[] BellListen = { 0f, 0f, 0f, 0f, 6f, -20f, 0f, -15f, 16f };
        static readonly float[] BellHigh = { 0f, 0f, 0f, 0f, -9f, -160f, 0f, -55f, 8f };
        static readonly float[] BellImpact = { 0f, 0f, 0f, 0f, 8f, -80f, 20f, -10f, 0f };
        static readonly float[] BellFollow = { 0f, 0f, 0f, 0f, 11f, -72f, 20f, -18f, 0f };

        void OnEnable()
        {
            if (animator == null) return;
            if (rig != null) rig.enabled = false;
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;
            _graph = PlayableGraph.Create(name + ".BossClips");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            _clips = new[] { idle, walk, light, heavy, stagger, death, backSweep, bellStrike };
            _mix = AnimationMixerPlayable.Create(_graph, Count);
            _p = new AnimationClipPlayable[Count];
            for (int i = 0; i < Count; i++)
            {
                _p[i] = AnimationClipPlayable.Create(_graph, _clips[i] != null ? _clips[i] : idle);
                _p[i].SetSpeed(0);
                _graph.Connect(_p[i], 0, _mix, i);
            }
            output.SetSourcePlayable(_mix);
            _w[Idle] = 1f;
            _last = transform.position;
            _ready = idle != null;
            var m = animator.transform;
            _spine = Bone(m, "Spine"); _chest = Bone(m, "Chest");
            _armR = Bone(m, "UpperArm.R"); _armL = Bone(m, "UpperArm.L"); _foreL = Bone(m, "Forearm.L");
            _clapper = Bone(m, "Clapper"); _head = Bone(m, "Head");
        }

        static Transform Bone(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = Bone(c, n); if (f != null) return f; }
            return null;
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _ready = false;
            if (rig != null) rig.enabled = true;
        }

        /// <summary>Máscara agrietada y ensangrentada (llamado por <see cref="HollowFable.World.BossEncounter"/>).</summary>
        public void EnterPhaseTwo()
        {
            if (body != null && phaseTwoMaterial != null) body.sharedMaterial = phaseTwoMaterial;
        }

        /// <summary>Clip con más peso ahora mismo (QA).</summary>
        public AnimationClip Dominant
        {
            get
            {
                int best = 0;
                for (int i = 1; i < Count; i++) if (_w[i] > _w[best]) best = i;
                return _clips != null ? _clips[best] : null;
            }
        }

        void LateUpdate()
        {
            if (!_ready) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 d = transform.position - _last;
            _last = transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 4f) d = Vector3.zero; // teletransporte
            _speed = Mathf.Lerp(_speed, d.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            _idleTime += dt;

            int clip = -1;
            float u = 0f, t = rig != null ? Mathf.Clamp01(rig.PoseT) : 0f;
            bool snap = false;
            switch (rig != null ? rig.Pose : RigPose.Locomotion)
            {
                case RigPose.Windup:
                case RigPose.Strike:
                case RigPose.Recover:
                {
                    clip = rig.Heavy ? Heavy : Light;
                    Vector3 w = rig.Heavy ? heavyWindow : lightWindow;
                    if (rig.Combo == 1 && backSweep != null) { clip = BackSweep; w = backSweepWindow; }
                    else if (rig.Combo == 2 && bellStrike != null) { clip = BellStrike; w = bellStrikeWindow; }
                    // Carga rápida que aguanta tensa al final, golpe que sale disparado y recuperación suave.
                    if (rig.Pose == RigPose.Windup) u = Mathf.Lerp(0.02f, w.x, 1f - (1f - t) * (1f - t));
                    else if (rig.Pose == RigPose.Strike) { u = Mathf.Lerp(w.x, w.y, 1f - (1f - t) * (1f - t)); snap = true; }
                    else u = Mathf.Lerp(w.y, w.z, Mathf.SmoothStep(0f, 1f, t));
                    break;
                }
                case RigPose.Stagger:
                    clip = Stagger; snap = true;
                    u = Mathf.Lerp(0f, 0.95f, t);
                    break;
                case RigPose.Dead:
                    clip = Death; snap = true;
                    // En la muerte PoseT son segundos; la reverencia acaba inclinada y se queda así.
                    u = death != null ? Mathf.Min(rig.PoseT / death.length, 1f) : 1f;
                    break;
            }

            float walkW = Mathf.Clamp01(_speed / 0.5f);
            for (int i = 0; i < Count; i++)
            {
                float target = clip >= 0 ? (i == clip ? 1f : 0f) : i == Idle ? 1f - walkW : i == Walk ? walkW : 0f;
                _w[i] = Mathf.MoveTowards(_w[i], target, (snap ? 14f : 6f) * dt);
            }
            float sum = 0f;
            for (int i = 0; i < Count; i++) sum += _w[i];
            for (int i = 0; i < Count; i++) _mix.SetInputWeight(i, sum > 0f ? _w[i] / sum : 0f);

            if (walk != null)
            {
                float rate = Mathf.Clamp(_speed / walkReference, 0.5f, maxCadence);
                _walkPhase = Mathf.Repeat(_walkPhase + dt * rate / walk.length, 1f);
                _p[Walk].SetTime(_walkPhase * walk.length);
            }
            _p[Idle].SetTime(Mathf.Repeat(_idleTime, idle.length));
            if (clip >= 0 && _clips[clip] != null) _p[clip].SetTime(Mathf.Min(u, 0.999f) * _clips[clip].length);
            _graph.Evaluate(0f);
            Overlay(clip, t, dt);
        }

        /// <summary>
        /// Giros sobre los huesos ya evaluados, en ejes del jefe (right, up, forward) y no locales, para no depender de
        /// la orientación de cada hueso. Barrido trasero (Combo 1), campanazo (Combo 2) y, con <see cref="accents"/>,
        /// los golpes normales: carga corta y legible, golpe con sobrepaso y asentado.
        /// </summary>
        void Overlay(int clip, float t, float dt)
        {
            var pose = rig != null ? rig.Pose : RigPose.Locomotion;
            // El badajo vibra desde el impacto (inicio de Strike del campanazo) y se apaga solo.
            if (clip == BellStrike && pose == RigPose.Strike && _lastPose != RigPose.Strike) _ring = 0f;
            _lastPose = pose;
            bool on = clip == BackSweep || clip == BellStrike || (accents && (clip == Light || clip == Heavy));
            if (on)
            {
                bool windup = pose == RigPose.Windup, strike = pose == RigPose.Strike;
                if (clip == BackSweep)
                {
                    // Mismo reparto que el giro de EnemyBrain: 35 % de enroscarse al revés, el resto girando.
                    float s = rig.Mirror ? -1f : 1f;
                    if (windup && t < 0.35f) Mix(Zero, SweepCoil, Out3(t / 0.35f), s);
                    else if (windup) Mix(SweepCoil, SweepWhirl, Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.65f), s);
                    else if (strike) Mix(SweepWhirl, SweepHit, Back(t), s);
                    else Mix(SweepHit, Zero, Mathf.SmoothStep(0f, 1f, t), s);
                }
                else if (clip == BellStrike)
                {
                    // Escucha 22 %, sube y aguanta arriba hasta el 80 %, cae acelerando y toca la campana en t = 1.
                    if (windup && t < 0.22f) Mix(Zero, BellListen, Out3(t / 0.22f));
                    else if (windup && t < 0.8f) Mix(BellListen, BellHigh, Out3((t - 0.22f) / 0.58f));
                    else if (windup) { float d = (t - 0.8f) / 0.2f; Mix(BellHigh, BellImpact, d * d * d); }
                    else if (strike) Mix(BellImpact, BellFollow, Back(t));
                    else Mix(BellFollow, Zero, Mathf.SmoothStep(0f, 1f, t));
                }
                else
                {
                    var load = clip == Heavy ? HeavyLoad : LightLoad;
                    var hit = clip == Heavy ? HeavyHit : LightHit;
                    // La carga llega al 60 % y aguanta tensa: se ve venir sin alargar el aviso.
                    if (windup) Mix(Zero, load, Out3(t / 0.6f));
                    else if (strike) Mix(load, hit, Back(t));
                    else Mix(hit, Zero, Mathf.SmoothStep(0f, 1f, t));
                }
            }
            // Si un tambaleo corta el ataque, los últimos giros se desvanecen en vez de saltar.
            _ovW = Mathf.MoveTowards(_ovW, on ? 1f : 0f, (on ? 20f : 5f) * dt);
            float ring = 0f;
            if (_ring >= 0f)
            {
                _ring += dt;
                ring = 40f * Mathf.Exp(-3.2f * _ring) * Mathf.Sin(_ring * 26f);
                if (_ring > 2f) _ring = -1f;
            }
            if (_ovW <= 0f && ring == 0f) return;
            Vector3 right = transform.right, up = transform.up, fwd = transform.forward;
            float k = _ovW;
            // De hijos a padres: al girar el padre arrastra al hijo ya girado.
            Turn(_clapper, right, ring);
            Turn(_head, fwd, _o[Tilt] * k);
            Turn(_foreL, right, _o[BendL] * k);
            Turn(_armL, right, _o[RaiseL] * k);
            Turn(_armL, up, _o[YawL] * k);
            Turn(_armR, fwd, _o[RaiseR] * k);
            Turn(_armR, up, _o[YawR] * k);
            Turn(_chest, up, _o[ChestYaw] * k);
            Turn(_spine, up, _o[Yaw] * k);
            Turn(_spine, right, _o[Lean] * k);
        }

        /// <summary>Interpola dos poses clave (sin limitar: deja pasar el sobrepaso); <paramref name="s"/> invierte los giros sobre "arriba".</summary>
        void Mix(float[] a, float[] b, float k, float s = 1f)
        {
            for (int i = 0; i < N; i++)
                _o[i] = Mathf.LerpUnclamped(a[i], b[i], k) * (i == Yaw || i == ChestYaw || i == YawR ? s : 1f);
        }

        static float Out3(float x) { x = 1f - Mathf.Clamp01(x); return 1f - x * x * x; }

        /// <summary>Llega a 1 pasándose un ~10 % y vuelve (easeOutBack): el golpe sigue de largo y se asienta.</summary>
        static float Back(float x) { x = Mathf.Clamp01(x) - 1f; return 1f + 2.70158f * x * x * x + 1.70158f * x * x; }

        static void Turn(Transform b, Vector3 axis, float deg)
        {
            if (b != null && deg != 0f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }
    }
}
