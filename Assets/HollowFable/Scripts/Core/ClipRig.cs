using System;
using System.Collections.Generic;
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
        [Tooltip("Salto desde parado, andando y corriendo (Rig.Speed01 al despegar).")]
        public AnimationClip jumpStand, jumpWalk, jumpRun;

        [Header("Tomas hechas a mano (Desnombrado)")]
        [Tooltip("Desnombrado_Clips.json (export_desnombrado.py): reposo, andar y correr hacia delante, aire y aterrizaje, con el manto animado. Sustituyen a Mixamo fuera de las acciones; atrás y laterales siguen con Mixamo.")]
        public TextAsset handClips;
        [Tooltip("Velocidad (m/s) a la que no resbalan los pies al andar / correr con las tomas a mano; 0 = la medida en Blender.")]
        public float walkReference, runReference;
        [Tooltip("Cadencia máxima de las tomas a mano respecto a su velocidad original.")]
        public float maxCadence = 2f;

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
        const int SlashA = 0, SlashB = 1, Heavy = 2, Parry = 3, Heal = 4, Stagger = 5, Roll = 6, Backstep = 7, Death = 8, SlashC = 9,
                  JumpStand = 10, JumpWalk = 11, JumpRun = 12;

        /// <summary>
        /// Tramos (0..1) de cada salto: despegue, aterrizaje y fin de la recepción. Medidos en Blender con la altura
        /// de los pies: el vuelo del clip se estira al vuelo real y la recepción va a velocidad normal.
        /// </summary>
        static readonly Vector3[] JumpWindows =
        {
            new Vector3(0.28f, 0.58f, 0.88f), // parado (Jumping): agachada, vuelo y agachada de recepción
            new Vector3(0.38f, 0.86f, 1f),    // andando (Jump, en reverso: el original va hacia atrás)
            new Vector3(0.03f, 0.67f, 1f),    // corriendo (Jump (1)): despega en el primer paso
        };
        /// <summary>Saltos que se reproducen del final al principio (tramos de arriba ya en ese sentido).</summary>
        static readonly bool[] JumpReversed = { false, true, false };
        int _jump = -1;   // salto en curso o recibiéndose (0 parado, 1 andando, 2 corriendo)
        /// <summary>Clip de salto en curso o recibiéndose: 0 parado, 1 andando, 2 corriendo, -1 ninguno (QA).</summary>
        public int JumpClip => _jump;
        float _landT = -1f;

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
            LoadHand();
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
            _actClips = new[] { slashA, slashB, heavy, parry, heal, stagger, roll, backstep, death, slashC != null ? slashC : slashA,
                                jumpStand != null ? jumpStand : idle, jumpWalk != null ? jumpWalk : idle, jumpRun != null ? jumpRun : idle };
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
            ApplyHand(dt);
            StraightenHead(dt);
            ApplyPickupOverlay();
        }

        void ApplyPickupOverlay()
        {
            if (rig == null || rig.Pose != RigPose.Pickup) return;
            float k = Mathf.Sin(Mathf.Clamp01(rig.PoseT) * Mathf.PI);
            if (k <= 0.001f) return;
            if (rig.body != null) rig.body.localPosition += new Vector3(0f, -0.22f * k, 0f);
            if (rig.torso != null) rig.torso.localRotation *= Quaternion.Euler(26f * k, 6f * k, 0f);
            if (rig.chest != null) rig.chest.localRotation *= Quaternion.Euler(14f * k, 4f * k, 0f);
            if (rig.head != null) rig.head.localRotation *= Quaternion.Euler(16f * k, 0f, 0f);
            if (rig.armR != null) rig.armR.localRotation = Quaternion.Slerp(rig.armR.localRotation, Quaternion.Euler(-62f, -8f, -6f), k);
            if (rig.forearmR != null) rig.forearmR.localRotation = Quaternion.Slerp(rig.forearmR.localRotation, Quaternion.Euler(-24f, 0f, 0f), k);
            if (rig.legL != null) rig.legL.localRotation *= Quaternion.Euler(-44f * k, 0f, 0f);
            if (rig.legR != null) rig.legR.localRotation *= Quaternion.Euler(-32f * k, 0f, 0f);
            if (rig.shinL != null) rig.shinL.localRotation *= Quaternion.Euler(62f * k, 0f, 0f);
            if (rig.shinR != null) rig.shinR.localRotation *= Quaternion.Euler(46f * k, 0f, 0f);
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
            if (rig.Pose == RigPose.Jump)
            {
                if (_jump < 0 || _landT >= 0f) _jump = rig.Speed01 < 0.1f ? 0 : rig.Speed01 < 0.85f ? 1 : 2; // al despegar
                _landT = -1f;
                clip = JumpStand + _jump; snap = true;
                time = Mathf.Lerp(JumpWindows[_jump].x, JumpWindows[_jump].y, t);
                if (JumpReversed[_jump]) time = 1f - time;
                return 1f;
            }
            if (_jump >= 0)
            {
                // Recepción: el tramo tras el aterrizaje a velocidad real, fundiéndose; otra acción la corta.
                var w = JumpWindows[_jump];
                _landT = _landT < 0f ? 0f : _landT + Time.deltaTime;
                float len = _actClips[JumpStand + _jump] != null ? _actClips[JumpStand + _jump].length : 1f;
                float u = w.y + _landT / len;
                if (rig.Pose == RigPose.Locomotion && u < w.z)
                {
                    clip = JumpStand + _jump;
                    time = JumpReversed[_jump] ? 1f - u : u;
                    return 1f - Smooth(w.y, w.z, u);
                }
                _jump = -1; _landT = -1f;
            }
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

        // ------------------------------------------------------------------ tomas hechas a mano

        [Serializable] sealed class HandFile { public int fps; public string[] bones; public HandClip[] clips; }
        [Serializable] sealed class HandClip { public string name; public bool loop; public int frames; public float length; public float reference; public float[] rot; public float[] hips; }

        HandClip _hIdle, _hWalk, _hRun, _hAir, _hLand;
        Transform[] _hBones;
        Quaternion[] _hPose, _hTmp;
        Transform _hHips;
        int _hHipsIndex;
        int _hFps;
        CharacterMotor _motor;
        SpringChains _springs;
        float _hPhase, _airTime, _airW, _landTime = -1f;
        bool _wasAir;

        void LoadHand()
        {
            _hBones = null;
            if (handClips == null) return;
            var file = JsonUtility.FromJson<HandFile>(handClips.text);
            HandClip Get(string n) => Array.Find(file.clips, c => c.name == n);
            _hIdle = Get("Idle"); _hWalk = Get("Walk"); _hRun = Get("Run"); _hAir = Get("Air"); _hLand = Get("Land");
            if (_hIdle == null || _hWalk == null || _hRun == null) return;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            _hBones = new Transform[file.bones.Length];
            for (int i = 0; i < _hBones.Length; i++)
            {
                byName.TryGetValue(file.bones[i], out _hBones[i]);
                if (file.bones[i] == "Hips") { _hHips = _hBones[i]; _hHipsIndex = i; }
            }
            _hFps = file.fps;
            _hPose = new Quaternion[_hBones.Length];
            _hTmp = new Quaternion[_hBones.Length];
            if (walkReference <= 0f) walkReference = _hWalk.reference;
            if (runReference <= 0f) runReference = _hRun.reference;
            _motor = GetComponent<CharacterMotor>();
            _springs = GetComponent<SpringChains>();
        }

        // Pose de una toma en el tiempo t (s); devuelve la altura de Hips aparte.
        Vector3 Sample(HandClip c, float t, Quaternion[] into)
        {
            float f = c.loop ? Mathf.Repeat(t * _hFps, c.frames) : Mathf.Clamp(t * _hFps, 0f, c.frames - 1);
            int i0 = Mathf.FloorToInt(f), i1 = c.loop ? (i0 + 1) % c.frames : Mathf.Min(i0 + 1, c.frames - 1);
            float k = f - i0;
            int n = _hBones.Length;
            for (int b = 0; b < n; b++)
            {
                int a = (i0 * n + b) * 4, z = (i1 * n + b) * 4;
                into[b] = Quaternion.Slerp(new Quaternion(c.rot[a], c.rot[a + 1], c.rot[a + 2], c.rot[a + 3]),
                                           new Quaternion(c.rot[z], c.rot[z + 1], c.rot[z + 2], c.rot[z + 3]), k);
            }
            return Vector3.Lerp(new Vector3(c.hips[i0 * 3], c.hips[i0 * 3 + 1], c.hips[i0 * 3 + 2]),
                                new Vector3(c.hips[i1 * 3], c.hips[i1 * 3 + 1], c.hips[i1 * 3 + 2]), k);
        }

        Vector3 Mix(Quaternion[] a, Vector3 ha, Quaternion[] b, Vector3 hb, float w)
        {
            for (int i = 0; i < a.Length; i++) a[i] = Quaternion.Slerp(a[i], b[i], w);
            return Vector3.Lerp(ha, hb, w);
        }

        /// <summary>
        /// Las tomas hechas a mano mandan en reposo, al ir hacia delante, en el aire y al aterrizar; las acciones y
        /// la marcha atrás o lateral siguen con Mixamo. Mientras pesan, la física del manto se apaga: sus huesos
        /// ya van animados y dos sistemas no deben escribirlos a la vez.
        /// </summary>
        void ApplyHand(float dt)
        {
            if (_hBones == null) return;
            bool grounded = _motor == null || _motor.Grounded;
            _airTime = grounded ? 0f : _airTime + dt;
            bool air = _hAir != null && _airTime > 0.15f;   // el CharacterController parpadea en escalones
            if (_wasAir && !air && _hLand != null) _landTime = 0f;
            _wasAir = air;
            _airW = Mathf.MoveTowards(_airW, air ? 1f : 0f, 8f * dt);
            float landW = 0f;
            if (_landTime >= 0f)
            {
                _landTime += dt;
                landW = 1f - Smooth(0.6f, 1f, _landTime / _hLand.length);
                if (_landTime >= _hLand.length) _landTime = -1f;
            }

            // Reparto: solo la parte de la marcha que va hacia delante (el paquete no trae atrás ni laterales).
            float speed = _local.magnitude;
            float moving = Mathf.Clamp01(speed / 0.6f);
            float fwdShare = 1f;
            if (speed > 0.01f)
            {
                Vector2 d = _local / speed;
                fwdShare = Mathf.Max(0f, d.y) / Mathf.Max(0.0001f, Mathf.Max(0f, d.y) + Mathf.Max(0f, -d.y) + Mathf.Abs(d.x));
            }
            float share = Mathf.Lerp(1f, fwdShare, moving);
            float weight = (1f - _actionWeight) * Mathf.Max(share, Mathf.Max(_airW, landW));
            if (_springs != null) _springs.enabled = weight < 0.01f;
            if (weight < 0.01f) return;

            // Andar y correr comparten fase (los apoyos caen en 0 y 0,5 de ambos ciclos); la cadencia sigue a la velocidad.
            // Umbral de las propias tomas: la de andar (0,82 m/s) resbalaría a la velocidad de andar del juego (3,4 m/s).
            float run = Mathf.InverseLerp(walkReference, runReference, speed);
            float walkRate = Mathf.Clamp(speed / walkReference, 0.5f, maxCadence);
            float runRate = Mathf.Clamp(speed / runReference, 0.5f, maxCadence);
            _hPhase = Mathf.Repeat(_hPhase + dt * Mathf.Lerp(walkRate / _hWalk.length, runRate / _hRun.length, run), 1f);

            Vector3 hips = Sample(_hWalk, _hPhase * _hWalk.length, _hPose);
            hips = Mix(_hPose, hips, _hTmp, Sample(_hRun, _hPhase * _hRun.length, _hTmp), run);
            Vector3 idleHips = Sample(_hIdle, _idleTime, _hTmp);
            hips = Mix(_hTmp, idleHips, _hPose, hips, moving);
            Array.Copy(_hTmp, _hPose, _hPose.Length);
            if (_airW > 0f) hips = Mix(_hPose, hips, _hTmp, Sample(_hAir, _airTime, _hTmp), _airW);
            if (landW > 0f) hips = Mix(_hPose, hips, _hTmp, Sample(_hLand, _landTime, _hTmp), landW);

            for (int i = 0; i < _hBones.Length; i++)
                if (_hBones[i] != null) _hBones[i].localRotation = Quaternion.Slerp(_hBones[i].localRotation, _hPose[i], weight);
            if (_hHips != null) _hHips.localPosition = Vector3.Lerp(_hHips.localPosition, hips, weight);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
