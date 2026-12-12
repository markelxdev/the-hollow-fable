using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HollowFable.Core
{
    /// <summary>
    /// Anima un personaje Humanoid con clips de captura de movimiento (Mixamo, pack de espada y escudo) mediante
    /// un <see cref="PlayableGraph"/> sin AnimatorController. Lee el mismo contrato que <see cref="CharacterRig"/>
    /// (Pose, PoseT, Heavy, Mirror) para que los estados del jugador no cambien, y desactiva la animación
    /// procedural de ese componente.
    /// <list type="bullet">
    /// <item>Locomoción: reposo, andar y correr adelante, atrás y de lado, mezclados por la velocidad local real
    /// del personaje. Fase común y velocidad de reproducción ajustada a la velocidad para que no patinen los pies.</item>
    /// <item>Acciones: cada pose del estado elige un clip y un tramo de él; PoseT recorre ese tramo, así el golpe
    /// del clip coincide con la ventana activa del ataque. Al cambiar de clip hay fundido corto.</item>
    /// </list>
    /// Orden 100: después de los estados (Update) y antes de la física de la capa (SpringChains, 200).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ClipRig : MonoBehaviour
    {
        public Animator animator;
        public CharacterRig rig;

        [Header("Locomoción")]
        public AnimationClip idle;
        [Tooltip("Paso de la guardia de combate al reposo relajado; suena al pararse tras moverse o actuar.")]
        public AnimationClip relax;
        public AnimationClip walk, run, walkBack, runBack, leftWalk, leftRun, rightWalk, rightRun;
        [Tooltip("Velocidad (m/s) a la que se grabaron: andar, correr, atrás andar/correr, izq andar/correr, der andar/correr.")]
        public float[] references = { 1.5f, 4.14f, 1.13f, 4.4f, 1.08f, 3.46f, 1.23f, 3.4f };

        [Header("Acciones")]
        [Tooltip("Combo ligero: primer, segundo y tercer golpe (remate).")]
        public AnimationClip slashA, slashB, slashC;
        public AnimationClip heavy, parry, heal, stagger, roll, backstep, death;

        [Header("Mezclas")]
        public float actionFadeIn = 16f;
        public float actionFadeOut = 7f;
        public float clipCrossfade = 14f;
        public float velocitySharpness = 10f;

        [Header("Mirada")]
        [Tooltip("Quita el giro medio de la cabeza al andar y correr (los clips de espada y escudo la llevan girada).")]
        [Range(0f, 1f)] public float headStraighten = 1f;

        /// <summary>Desvío medio (grados, + derecha) de la cabeza respecto al frente al desplazarse, antes de corregir.</summary>
        public float HeadYawBias => _headBias;

        PlayableGraph _graph;
        AnimationMixerPlayable _root, _loco, _act;
        AnimationClipPlayable[] _locoP, _actP;
        AnimationClip[] _locoClips, _actClips;
        float[] _actW;
        float _actionWeight, _phase, _idleTime, _restTime = -1f, _moveWeight, _headBias;
        Transform _neck, _head;
        Vector3 _lastPos;
        Vector2 _local;
        bool _ready;

        // Índices de locomoción.
        const int Idle = 0, FW = 1, FR = 2, BW = 3, BR = 4, LW = 5, LR = 6, RW = 7, RR = 8, Relax = 9, LocoCount = 10;
        // Índices de acción.
        const int SlashA = 0, SlashB = 1, Heavy = 2, Parry = 3, Heal = 4, Stagger = 5, Roll = 6, Backstep = 7, Death = 8, SlashC = 9;

        /// <summary>
        /// Tramos (0..1) de cada tajo: fin de la carga, fin del golpe y fin de la recuperación. Medidos con la
        /// velocidad de la mano derecha en cada clip: el golpe cubre el pico de velocidad.
        /// </summary>
        static readonly Vector3[] SlashWindows =
        {
            new Vector3(0.30f, 0.47f, 0.85f), // 1.º del combo: tajo horizontal (slash)
            new Vector3(0.44f, 0.60f, 0.88f), // 2.º: tajo amplio en diagonal (slash 3)
            new Vector3(0.30f, 0.50f, 0.86f), // 3.º, remate: estocada con zancada (attack 3)
            new Vector3(0.52f, 0.65f, 0.92f), // golpe pesado de arriba abajo (slash 4)
        };

        void OnEnable()
        {
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return;
            if (rig != null) rig.enabled = false;
            Build();
            _lastPos = transform.position;
            _ready = true;
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _ready = false;
            if (rig != null) rig.enabled = true;
        }

        void Build()
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;

            _graph = PlayableGraph.Create(name + ".Clips");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);

            _root = AnimationMixerPlayable.Create(_graph, 2);
            _locoClips = new[] { idle, walk, run, walkBack, runBack, leftWalk, leftRun, rightWalk, rightRun, relax };
            _actClips = new[] { slashA, slashB, heavy, parry, heal, stagger, roll, backstep, death, slashC != null ? slashC : slashA };
            _loco = Mixer(_locoClips, true, out _locoP);
            _act = Mixer(_actClips, false, out _actP);
            _actW = new float[_actClips.Length];
            _graph.Connect(_loco, 0, _root, 0);
            _graph.Connect(_act, 0, _root, 1);
            _root.SetInputWeight(0, 1f);
            output.SetSourcePlayable(_root);
            _graph.Play();
            _neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        AnimationMixerPlayable Mixer(AnimationClip[] clips, bool footIK, out AnimationClipPlayable[] playables)
        {
            var mixer = AnimationMixerPlayable.Create(_graph, clips.Length);
            playables = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                playables[i].SetSpeed(0);
                playables[i].SetApplyFootIK(footIK);
                _graph.Connect(playables[i], 0, mixer, i);
            }
            return mixer;
        }

        void LateUpdate()
        {
            if (!_ready) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Velocidad local real (x derecha, y delante); los teletransportes no cuentan.
            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            if (delta.sqrMagnitude > 4f) delta = Vector3.zero;
            Vector3 lv = transform.InverseTransformDirection(delta / dt);
            _local = Vector2.Lerp(_local, new Vector2(lv.x, lv.z), 1f - Mathf.Exp(-velocitySharpness * dt));

            Locomotion(dt);
            float target = Action(out int clip, out float time, out bool snap);

            // Fundido entre clips de acción y entre locomoción y acción.
            float sum = 0f;
            for (int i = 0; i < _actW.Length; i++)
            {
                _actW[i] = Mathf.MoveTowards(_actW[i], i == clip ? 1f : 0f, (snap ? 3f : 1f) * clipCrossfade * dt);
                sum += _actW[i];
            }
            for (int i = 0; i < _actW.Length; i++) _act.SetInputWeight(i, sum > 0f ? _actW[i] / sum : 0f);
            if (clip >= 0 && _actClips[clip] != null) _actP[clip].SetTime(time * _actClips[clip].length);

            float rate = target > _actionWeight ? actionFadeIn * (snap ? 2f : 1f) : actionFadeOut;
            _actionWeight = Mathf.MoveTowards(_actionWeight, target, rate * dt);
            _root.SetInputWeight(0, 1f - _actionWeight);
            _root.SetInputWeight(1, _actionWeight);

            _graph.Evaluate(0f);
            StraightenHead(dt);
        }

        /// <summary>
        /// Al desplazarse, la cabeza mira al frente de la marcha: se mide su giro respecto al personaje, se filtra
        /// para quedarse con el desvío medio (el vaivén del paso se conserva) y se quita repartido en cuello y cabeza.
        /// Los huesos tienen rotación de reposo identidad, así que su +Z es la cara.
        /// </summary>
        void StraightenHead(float dt)
        {
            if (_head == null) return;
            Vector3 up = transform.up;
            Vector3 face = Vector3.ProjectOnPlane(_head.rotation * Vector3.forward, up);
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up);
            if (face.sqrMagnitude < 1e-4f) return;
            float yaw = Vector3.SignedAngle(fwd, face, up);
            float k = 1f - Mathf.Exp(-4f * dt);
            _headBias = Mathf.Lerp(_headBias, yaw, k);
            float amount = -_headBias * headStraighten * _moveWeight * (1f - _actionWeight);
            if (Mathf.Abs(amount) < 0.01f) return;
            if (_neck != null)
            {
                _neck.rotation = Quaternion.AngleAxis(amount * 0.4f, up) * _neck.rotation;
                _head.rotation = Quaternion.AngleAxis(amount * 0.6f, up) * _head.rotation;
            }
            else _head.rotation = Quaternion.AngleAxis(amount, up) * _head.rotation;
        }

        // ------------------------------------------------------------------ locomoción

        void Locomotion(float dt)
        {
            float speed = _local.magnitude;
            var w = new float[LocoCount];
            float idleW = Mathf.Clamp01(1f - speed / 0.6f);
            float moving = 1f - idleW;
            _moveWeight = Mathf.Lerp(_moveWeight, moving, 1f - Mathf.Exp(-6f * dt));

            // Al pararse tras moverse o actuar: transición de guardia a reposo y luego el reposo en bucle.
            bool resting = speed < 0.3f && _actionWeight < 0.05f;
            if (!resting) _restTime = -1f;
            else _restTime = _restTime < 0f ? 0f : _restTime + dt;
            float relaxW = 0f;
            if (relax != null && _restTime >= 0f && _restTime < relax.length)
                relaxW = 1f - Smooth(relax.length - 0.25f, relax.length, _restTime);
            w[Relax] = idleW * relaxW;
            w[Idle] = idleW * (1f - relaxW);
            if (moving > 0f)
            {
                Vector2 d = speed > 0.01f ? _local / speed : Vector2.up;
                float wf = Mathf.Max(0f, d.y), wb = Mathf.Max(0f, -d.y), wr = Mathf.Max(0f, d.x), wl = Mathf.Max(0f, -d.x);
                float s = Mathf.Max(0.0001f, wf + wb + wr + wl);
                Split(w, FW, FR, 0, speed, moving * wf / s);
                Split(w, BW, BR, 2, speed, moving * wb / s);
                Split(w, LW, LR, 4, speed, moving * wl / s);
                Split(w, RW, RR, 6, speed, moving * wr / s);
            }

            // Fase común: ciclos por segundo mezclados según el peso de cada clip en marcha.
            float cycles = 0f, movingW = 0f;
            for (int i = FW; i <= RR; i++)
            {
                if (w[i] <= 0f || _locoClips[i] == null) continue;
                float rateScale = Mathf.Clamp(Mathf.Max(speed, 0.3f) / references[i - 1], 0.55f, 1.45f);
                cycles += w[i] * rateScale / _locoClips[i].length;
                movingW += w[i];
            }
            if (movingW > 0f) _phase = Mathf.Repeat(_phase + dt * cycles / movingW, 1f);
            _idleTime += dt;

            for (int i = 0; i < LocoCount; i++)
            {
                _loco.SetInputWeight(i, w[i]);
                if (_locoClips[i] == null) continue;
                float len = _locoClips[i].length;
                float time = i == Idle ? Mathf.Repeat(_idleTime, len)
                           : i == Relax ? Mathf.Clamp(_restTime, 0f, len)
                           : _phase * len;
                _locoP[i].SetTime(time);
            }
        }

        // Reparte el peso de una dirección entre andar y correr según la velocidad.
        void Split(float[] w, int walkI, int runI, int refI, float speed, float weight)
        {
            if (weight <= 0f) return;
            float a = references[refI], b = references[refI + 1];
            float t = Mathf.Clamp01((speed - a) / Mathf.Max(0.01f, b - a));
            w[walkI] += weight * (1f - t);
            w[runI] += weight * t;
        }

        // ------------------------------------------------------------------ acciones

        /// <summary>Elige clip y tiempo normalizado para la pose actual. Devuelve el peso deseado de la acción.</summary>
        float Action(out int clip, out float time, out bool snap)
        {
            clip = -1; time = 0f; snap = false;
            if (rig == null) return 0f;
            float t = Mathf.Clamp01(rig.PoseT);
            switch (rig.Pose)
            {
                case RigPose.Windup:
                case RigPose.Strike:
                case RigPose.Recover:
                {
                    int step = ((rig.Combo % 3) + 3) % 3;
                    clip = rig.Heavy ? Heavy : step == 0 ? SlashA : step == 1 ? SlashB : SlashC;
                    Vector3 win = SlashWindows[rig.Heavy ? 3 : step];
                    if (rig.Pose == RigPose.Windup) time = Mathf.Lerp(0.02f, win.x, t);
                    else if (rig.Pose == RigPose.Strike) { time = Mathf.Lerp(win.x, win.y, t); snap = true; }
                    else { time = Mathf.Lerp(win.y, win.z, t); return 1f - Smooth(0.55f, 1f, t); }
                    return 1f;
                }
                case RigPose.Dodge:
                    clip = Roll; snap = true;
                    time = Mathf.Lerp(0.36f, 0.98f, t);
                    return 1f - Smooth(0.85f, 1f, t);
                case RigPose.Backstep:
                    clip = Backstep; snap = true;
                    time = Mathf.Lerp(0.08f, 0.6f, t);
                    return 1f - Smooth(0.8f, 1f, t);
                case RigPose.Parry:
                    clip = Parry;
                    time = Mathf.Min(t / 0.55f, 1f) * 0.98f;
                    return 1f - Smooth(0.6f, 1f, t);
                case RigPose.Heal:
                    clip = Heal;
                    time = Mathf.Lerp(0f, 0.97f, t);
                    return 1f - Smooth(0.8f, 1f, t);
                case RigPose.Stagger:
                    clip = Stagger; snap = true;
                    time = Mathf.Lerp(0f, 0.9f, t);
                    return 1f - Smooth(0.7f, 1f, t);
                case RigPose.Dead:
                    clip = Death; snap = true;
                    // En la muerte PoseT son segundos.
                    time = death != null ? Mathf.Min(rig.PoseT / death.length, 0.99f) : 0f;
                    return 1f;
            }
            return 0f;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
