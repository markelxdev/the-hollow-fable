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
        Transform _spine, _chest, _armR, _armL, _foreL, _clapper;
        float _ovW, _ring = -1f, _yaw, _chestYaw, _raiseR, _yawR, _lean, _raiseL, _yawL, _bendL;
        RigPose _lastPose;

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
            _clapper = Bone(m, "Clapper");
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
                    if (rig.Pose == RigPose.Windup) u = Mathf.Lerp(0.02f, w.x, t);
                    else if (rig.Pose == RigPose.Strike) { u = Mathf.Lerp(w.x, w.y, t); snap = true; }
                    else u = Mathf.Lerp(w.y, w.z, t);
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
        /// Barrido trasero (Combo 1) y campanazo (Combo 2): giros sobre los huesos ya evaluados. Ejes del jefe
        /// (right, up, forward), no locales, para no depender de la orientación de cada hueso.
        /// </summary>
        void Overlay(int clip, float t, float dt)
        {
            var pose = rig != null ? rig.Pose : RigPose.Locomotion;
            // El badajo vibra desde el impacto (inicio de Strike del campanazo) y se apaga solo.
            if (clip == BellStrike && pose == RigPose.Strike && _lastPose != RigPose.Strike) _ring = 0f;
            _lastPose = pose;
            bool on = clip == BackSweep || clip == BellStrike;
            if (on)
            {
                float yaw, chestYaw, raiseR, yawR, lean, raiseL = 0f, yawL = 0f, bendL = 0f;
                if (clip == BackSweep)
                {
                    // Carga: torso enroscado a la derecha y campana fuera; golpe: barrido ancho de derecha a izquierda.
                    if (pose == RigPose.Windup)
                    {
                        float e = Mathf.SmoothStep(0f, 1f, t);
                        yaw = 20f * e; chestYaw = 25f * e; raiseR = 55f * e; yawR = 30f * e; lean = -6f * e;
                    }
                    else
                    {
                        float s = pose == RigPose.Strike ? 1f - (1f - t) * (1f - t) : 1f;
                        float r = pose == RigPose.Recover ? 1f - Mathf.SmoothStep(0f, 1f, t) : 1f;
                        yaw = Mathf.Lerp(20f, -35f, s) * r; chestYaw = Mathf.Lerp(25f, -30f, s) * r;
                        raiseR = Mathf.Lerp(55f, 65f, s) * r; yawR = Mathf.Lerp(30f, -70f, s) * r;
                        lean = Mathf.Lerp(-6f, 10f, s) * r;
                    }
                }
                else
                {
                    // Carga: bastón alto y atrás (0..0.72), luego cae acelerando y toca la campana al acabar la carga.
                    float hi, d;
                    if (pose == RigPose.Windup)
                    {
                        hi = Mathf.SmoothStep(0f, 1f, t / 0.72f);
                        d = t > 0.72f ? (t - 0.72f) / 0.28f : 0f;
                        d *= d;
                        raiseL = Mathf.Lerp(-165f * hi, -80f, d); bendL = Mathf.Lerp(-55f * hi, -10f, d);
                        yawL = 20f * d; lean = Mathf.Lerp(-8f * hi, 8f, d);
                    }
                    else
                    {
                        float s = pose == RigPose.Strike ? t : 1f;
                        float r = pose == RigPose.Recover ? 1f - Mathf.SmoothStep(0f, 1f, t) : 1f;
                        raiseL = Mathf.Lerp(-80f, -72f, s) * r; bendL = Mathf.Lerp(-10f, -18f, s) * r;
                        yawL = 20f * r; lean = Mathf.Lerp(8f, 10f, s) * r;
                    }
                    yaw = chestYaw = raiseR = yawR = 0f;
                }
                _yaw = yaw; _chestYaw = chestYaw; _raiseR = raiseR; _yawR = yawR; _lean = lean;
                _raiseL = raiseL; _yawL = yawL; _bendL = bendL;
            }
            // Si un tambaleo corta el ataque, los últimos giros se desvanecen en vez de saltar.
            _ovW = Mathf.MoveTowards(_ovW, on ? 1f : 0f, (on ? 10f : 5f) * dt);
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
            Turn(_foreL, right, _bendL * k);
            Turn(_armL, right, _raiseL * k);
            Turn(_armL, up, _yawL * k);
            Turn(_armR, fwd, _raiseR * k);
            Turn(_armR, up, _yawR * k);
            Turn(_chest, up, _chestYaw * k);
            Turn(_spine, up, _yaw * k);
            Turn(_spine, right, _lean * k);
        }

        static void Turn(Transform b, Vector3 axis, float deg)
        {
            if (b != null && deg != 0f) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
        }
    }
}
