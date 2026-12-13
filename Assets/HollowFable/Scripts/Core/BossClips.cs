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
        [Header("Fase II")]
        public Renderer body;
        public Material phaseTwoMaterial;

        const int Idle = 0, Walk = 1, Light = 2, Heavy = 3, Stagger = 4, Death = 5, Count = 6;
        PlayableGraph _graph;
        AnimationMixerPlayable _mix;
        AnimationClipPlayable[] _p;
        AnimationClip[] _clips;
        readonly float[] _w = new float[Count];
        Vector3 _last;
        float _speed, _walkPhase, _idleTime;
        bool _ready;

        void OnEnable()
        {
            if (animator == null) return;
            if (rig != null) rig.enabled = false;
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;
            _graph = PlayableGraph.Create(name + ".BossClips");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            _clips = new[] { idle, walk, light, heavy, stagger, death };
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
        }
    }
}
