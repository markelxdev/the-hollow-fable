using UnityEngine;

namespace HollowFable.Core
{
    public enum RigPose
    {
        Locomotion,
        Windup,
        Strike,
        Recover,
        Dodge,
        Heal,
        Parry,
        Stagger,
        Dead,
    }

    /// <summary>
    /// Animación procedural por pivotes, al estilo de los modelos segmentados de N64
    /// (cada pieza es una malla rígida). El controlador fija Pose, PoseT y Speed01.
    /// Las piezas son opcionales: los pivotes que falten se ignoran.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        [Header("Pivotes")]
        public Transform body;   // raíz visual (rueda, cae)
        public Transform torso;
        public Transform head;
        public Transform armL;
        public Transform armR;   // mano del arma
        public Transform legL;
        public Transform legR;

        [Header("Estilo")]
        public float strideDegrees = 32f;
        public float strideSpeed = 9f;
        [Tooltip("Encorvamiento del torso (criaturas huecas).")]
        public float hunch;

        public RigPose Pose { get; set; }
        /// <summary>Progreso 0..1 dentro de la pose actual.</summary>
        public float PoseT { get; set; }
        public float Speed01 { get; set; }
        public bool Heavy { get; set; }
        /// <summary>Alterna el lado del tajo en combos.</summary>
        public bool Mirror { get; set; }

        Quaternion _torso0, _head0, _armL0, _armR0, _legL0, _legR0, _body0;
        Vector3 _bodyPos0;
        float _phase;

        void Awake()
        {
            _body0 = body ? body.localRotation : Quaternion.identity;
            _bodyPos0 = body ? body.localPosition : Vector3.zero;
            _torso0 = torso ? torso.localRotation : Quaternion.identity;
            _head0 = head ? head.localRotation : Quaternion.identity;
            _armL0 = armL ? armL.localRotation : Quaternion.identity;
            _armR0 = armR ? armR.localRotation : Quaternion.identity;
            _legL0 = legL ? legL.localRotation : Quaternion.identity;
            _legR0 = legR ? legR.localRotation : Quaternion.identity;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _phase += dt * strideSpeed * Mathf.Lerp(0.6f, 1.6f, Speed01) * (Speed01 > 0.05f ? 1f : 0f);

            // Locomoción base.
            float swing = Mathf.Sin(_phase) * strideDegrees * Speed01;
            Vector3 legLr = new Vector3(swing, 0, 0);
            Vector3 legRr = new Vector3(-swing, 0, 0);
            Vector3 armLr = new Vector3(-swing * 0.7f, 0, 0);
            Vector3 armRr = new Vector3(swing * 0.7f, 0, 0);
            Vector3 torsoR = new Vector3(hunch + Speed01 * 8f, 0, 0);
            Vector3 headR = new Vector3(-hunch * 0.6f, 0, 0);
            Vector3 bodyR = Vector3.zero;
            float bob = Mathf.Abs(Mathf.Cos(_phase)) * 0.06f * Speed01;
            float drop = 0f;

            float t = Mathf.Clamp01(PoseT);
            float side = Mirror ? -1f : 1f;
            switch (Pose)
            {
                case RigPose.Windup:
                {
                    float k = Ease(t);
                    float raise = Heavy ? -165f : -120f;
                    armRr = Vector3.Lerp(armRr, new Vector3(raise, 0, -25f * side), k);
                    torsoR += new Vector3(-8f, -25f * side, 0) * k;
                    legLr = new Vector3(-12f, 0, 0) * k;
                    legRr = new Vector3(14f, 0, 0) * k;
                    break;
                }
                case RigPose.Strike:
                {
                    float k = Ease(t);
                    float raise = Heavy ? -165f : -120f;
                    armRr = Vector3.Lerp(new Vector3(raise, 0, -25f * side), new Vector3(35f, 0, 20f * side), k);
                    torsoR += Vector3.Lerp(new Vector3(-8f, -25f * side, 0), new Vector3(16f, 30f * side, 0), k);
                    legLr = new Vector3(-22f, 0, 0);
                    legRr = new Vector3(18f, 0, 0);
                    break;
                }
                case RigPose.Recover:
                {
                    float k = 1f - Ease(t);
                    armRr = Vector3.Lerp(armRr, new Vector3(35f, 0, 20f * side), k);
                    torsoR += new Vector3(16f, 30f * side, 0) * k;
                    legLr = Vector3.Lerp(legLr, new Vector3(-22f, 0, 0), k);
                    legRr = Vector3.Lerp(legRr, new Vector3(18f, 0, 0), k);
                    break;
                }
                case RigPose.Dodge:
                {
                    // Voltereta completa hacia delante.
                    bodyR = new Vector3(360f * Ease(t), 0, 0);
                    drop = Mathf.Sin(t * Mathf.PI) * 0.45f;
                    armLr = armRr = new Vector3(-60f, 0, 0);
                    legLr = legRr = new Vector3(-70f, 0, 0);
                    break;
                }
                case RigPose.Heal:
                {
                    float k = Mathf.Sin(t * Mathf.PI);
                    armLr = new Vector3(-140f * k, 0, 20f * k);
                    headR += new Vector3(-20f * k, 0, 0);
                    break;
                }
                case RigPose.Parry:
                {
                    float k = t < 0.3f ? Ease(t / 0.3f) : 1f - Ease((t - 0.3f) / 0.7f);
                    armLr = new Vector3(-90f * k, 0, 35f * k);
                    torsoR += new Vector3(0, 25f * k, 0);
                    break;
                }
                case RigPose.Stagger:
                {
                    float k = Mathf.Sin(t * Mathf.PI);
                    torsoR += new Vector3(-30f * k, 0, 8f * k);
                    headR += new Vector3(-25f * k, 0, 0);
                    armLr = new Vector3(-50f * k, 0, 40f * k);
                    armRr = new Vector3(-50f * k, 0, -40f * k);
                    break;
                }
                case RigPose.Dead:
                {
                    float k = Ease(Mathf.Clamp01(t * 1.6f));
                    bodyR = new Vector3(-88f * k, 0, 0);
                    drop = 0.35f * k;
                    armLr = new Vector3(-40f, 0, 30f) * k;
                    armRr = new Vector3(-40f, 0, -30f) * k;
                    legLr = legRr = Vector3.zero;
                    break;
                }
            }

            // Poses "duras" sin suavizado (voltereta, muerte); el resto se suaviza un poco.
            bool snap = Pose == RigPose.Dodge || Pose == RigPose.Dead || Pose == RigPose.Strike;
            float lerp = snap ? 1f : 1f - Mathf.Exp(-22f * dt);

            Apply(torso, _torso0, torsoR, lerp);
            Apply(head, _head0, headR, lerp);
            Apply(armL, _armL0, armLr, lerp);
            Apply(armR, _armR0, armRr, lerp);
            Apply(legL, _legL0, legLr, lerp);
            Apply(legR, _legR0, legRr, lerp);

            if (body)
            {
                body.localRotation = _body0 * Quaternion.Euler(bodyR);
                body.localPosition = _bodyPos0 + new Vector3(0, bob - drop * (Pose == RigPose.Dodge ? 0.6f : 1f), 0);
            }
        }

        static void Apply(Transform t, Quaternion rest, Vector3 euler, float lerp)
        {
            if (!t) return;
            t.localRotation = Quaternion.Slerp(t.localRotation, rest * Quaternion.Euler(euler), lerp);
        }

        static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
