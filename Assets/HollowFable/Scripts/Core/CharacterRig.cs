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
        /// <summary>Paso atrás (esquiva sin dirección).</summary>
        Backstep,
        /// <summary>Salto: PoseT 0..1 del vuelo; Speed01 la velocidad al despegar (parado, andando o corriendo).</summary>
        Jump,
        /// <summary>Recogida en suelo/cadáver (0,75 s, compromiso a ~0,45 s): agacharse y extender la mano.</summary>
        Pickup,
    }

    /// <summary>
    /// Animación procedural por pivotes. Sirve igual para modelos troceados (cada pieza rígida) y para
    /// esqueletos con piel (huesos de Blender con rotación de reposo identidad): las rotaciones se dan en
    /// ejes del personaje (X derecha, Y arriba, Z delante; +X en un miembro que cuelga lo lleva hacia atrás).
    /// El controlador fija Pose, PoseT y Speed01. Todas las piezas son opcionales.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        [Header("Pivotes")]
        public Transform body;   // raíz visual / cadera (rueda, cae)
        public Transform torso;  // columna baja
        public Transform head;
        public Transform armL;
        public Transform armR;   // mano del arma
        public Transform legL;
        public Transform legR;

        [Header("Articulaciones extra (esqueleto con piel)")]
        public Transform chest;
        public Transform neck;
        public Transform forearmL;
        public Transform forearmR;
        public Transform shinL;
        public Transform shinR;
        public Transform footL;
        public Transform footR;

        [Header("Estilo")]
        public float strideDegrees = 32f;
        public float strideSpeed = 9f;
        [Tooltip("Encorvamiento del torso (criaturas huecas).")]
        public float hunch;
        [Tooltip("Flexión de rodilla en la fase de vuelo del paso.")]
        public float kneeDegrees = 55f;
        [Tooltip("Codos algo doblados en reposo y más al correr.")]
        public float elbowDegrees = 14f;
        [Tooltip("Giro contrario de hombros y cadera al andar.")]
        public float twistDegrees = 9f;
        [Tooltip("Hasta dónde se va el brazo hacia atrás (la capa queda detrás).")]
        [Range(0f, 1f)] public float armBackSwing = 1f;
        [Tooltip("Respiración y cambio de peso en reposo.")]
        public float idleAmount = 1f;

        public RigPose Pose { get; set; }
        /// <summary>Progreso 0..1 dentro de la pose actual.</summary>
        public float PoseT { get; set; }
        public float Speed01 { get; set; }
        public bool Heavy { get; set; }
        /// <summary>Alterna el lado del tajo en combos.</summary>
        public bool Mirror { get; set; }
        /// <summary>Golpe del combo ligero (0, 1, 2: el tercero es el remate). Lo usan los clips capturados.</summary>
        public int Combo { get; set; }

        Quaternion _torso0, _head0, _armL0, _armR0, _legL0, _legR0, _body0;
        Quaternion _chest0, _neck0, _foreL0, _foreR0, _shinL0, _shinR0, _footL0, _footR0;
        Vector3 _bodyPos0;
        float _phase, _speed, _idleT;

        void Awake()
        {
            _body0 = Rest(body);
            _bodyPos0 = body ? body.localPosition : Vector3.zero;
            _torso0 = Rest(torso); _head0 = Rest(head);
            _armL0 = Rest(armL); _armR0 = Rest(armR);
            _legL0 = Rest(legL); _legR0 = Rest(legR);
            _chest0 = Rest(chest); _neck0 = Rest(neck);
            _foreL0 = Rest(forearmL); _foreR0 = Rest(forearmR);
            _shinL0 = Rest(shinL); _shinR0 = Rest(shinR);
            _footL0 = Rest(footL); _footR0 = Rest(footR);
            _idleT = Random.value * 10f;
        }

        static Quaternion Rest(Transform t) => t ? t.localRotation : Quaternion.identity;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            // Velocidad suavizada: el paso arranca y se apaga sin saltos.
            _speed = Mathf.MoveTowards(_speed, Speed01, dt * 4f);
            float sp = Pose == RigPose.Locomotion ? _speed : _speed * 0.3f;
            _phase += dt * strideSpeed * Mathf.Lerp(0.6f, 1.6f, sp) * Mathf.Clamp01(sp * 8f);
            _idleT += dt;

            // ---------------------------------------------------------------- locomoción base
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            float swing = s * strideDegrees * sp;
            float run = Mathf.Clamp01((sp - 0.55f) / 0.45f);

            Vector3 legLr = new Vector3(swing, 0, 0);
            Vector3 legRr = new Vector3(-swing, 0, 0);
            // Rodilla: se dobla cuando la pierna viaja hacia delante (fase de vuelo), más al correr.
            float knee = kneeDegrees * sp * (0.6f + 0.6f * run);
            Vector3 shinLr = new Vector3(Mathf.Max(0f, -c) * knee + 6f * sp, 0, 0);
            Vector3 shinRr = new Vector3(Mathf.Max(0f, c) * knee + 6f * sp, 0, 0);
            // Pie: compensa muslo y rodilla para apoyar casi plano; punta hacia abajo al despegar.
            Vector3 footLr = new Vector3(-(legLr.x + shinLr.x) * 0.75f, 0, 0);
            Vector3 footRr = new Vector3(-(legRr.x + shinRr.x) * 0.75f, 0, 0);

            float armSwing = swing * 0.7f;
            Vector3 armLr = new Vector3(BackLimit(-armSwing), 0, 2.5f);
            Vector3 armRr = new Vector3(BackLimit(armSwing), 0, -2.5f);
            float elbow = elbowDegrees + 30f * run;
            Vector3 foreLr = new Vector3(-elbow - Mathf.Max(0f, armSwing) * 0.35f, 0, 0);
            Vector3 foreRr = new Vector3(-elbow - Mathf.Max(0f, -armSwing) * 0.35f, 0, 0);

            float twist = s * twistDegrees * sp;
            Vector3 torsoR = new Vector3(hunch + sp * 6f + run * 6f, -twist * 0.4f, 0);
            Vector3 chestR = new Vector3(sp * 3f, -twist * 0.8f, 0);
            Vector3 headR = new Vector3(-hunch * 0.6f - sp * 5f, twist * 0.9f, 0);
            Vector3 neckR = Vector3.zero;
            Vector3 bodyR = new Vector3(0, twist * 0.6f, -s * 2.5f * sp);
            // Dos golpes por zancada: abajo en el apoyo, arriba al pasar la pierna.
            float bob = (Mathf.Abs(c) - 0.6f) * 0.06f * sp;
            float drop = 0f;

            // Reposo: respiración, cambio de peso lento, brazos sueltos.
            float idle = (1f - Mathf.Clamp01(sp * 4f)) * idleAmount;
            if (idle > 0.001f)
            {
                float breath = Mathf.Sin(_idleT * 1.6f);
                float shift = Mathf.Sin(_idleT * 0.45f);
                chestR += new Vector3(-breath * 1.6f, 0, 0) * idle;
                headR += new Vector3(breath * 1.2f, Mathf.Sin(_idleT * 0.3f) * 6f, shift * 1.5f) * idle;
                bodyR += new Vector3(0, 0, shift * 1.8f) * idle;
                torsoR += new Vector3(0, 0, -shift * 1.2f) * idle;
                armLr += new Vector3(breath * 1.5f, 0, 1.5f + breath) * idle;
                armRr += new Vector3(breath * 1.5f, 0, -1.5f - breath) * idle;
                shinLr += new Vector3(Mathf.Max(0f, shift) * 7f, 0, 0) * idle;
                shinRr += new Vector3(Mathf.Max(0f, -shift) * 7f, 0, 0) * idle;
                footLr -= new Vector3(Mathf.Max(0f, shift) * 5f, 0, 0) * idle;
                footRr -= new Vector3(Mathf.Max(0f, -shift) * 5f, 0, 0) * idle;
                bob += (breath * 0.004f - Mathf.Abs(shift) * 0.01f) * idle;
            }

            // ---------------------------------------------------------------- poses de acción
            float t = Mathf.Clamp01(PoseT);
            float side = Mirror ? -1f : 1f;
            RigPose pose = Pose;
            // Sin clips, el paso atrás es medio tambaleo.
            if (pose == RigPose.Backstep) { pose = RigPose.Stagger; t *= 0.5f; }
            switch (pose)
            {
                case RigPose.Windup:
                {
                    float k = Ease(t);
                    float raise = Heavy ? -165f : -120f;
                    armRr = Vector3.Lerp(armRr, new Vector3(raise, 0, -25f * side), k);
                    foreRr = Vector3.Lerp(foreRr, new Vector3(Heavy ? -35f : -55f, 0, 0), k);
                    armLr = Vector3.Lerp(armLr, new Vector3(-25f, 0, 18f), k);
                    foreLr = Vector3.Lerp(foreLr, new Vector3(-45f, 0, 0), k);
                    torsoR += new Vector3(-6f, -20f * side, 0) * k;
                    chestR += new Vector3(-4f, -12f * side, 0) * k;
                    headR += new Vector3(4f, 18f * side, 0) * k;
                    legLr = Vector3.Lerp(legLr, new Vector3(-14f, 0, 0), k);
                    legRr = Vector3.Lerp(legRr, new Vector3(14f, 0, 0), k);
                    shinLr = Vector3.Lerp(shinLr, new Vector3(18f, 0, 0), k);
                    shinRr = Vector3.Lerp(shinRr, new Vector3(14f, 0, 0), k);
                    footLr = Vector3.Lerp(footLr, new Vector3(-4f, 0, 0), k);
                    footRr = Vector3.Lerp(footRr, new Vector3(-28f, 0, 0), k);
                    drop = 0.05f * k;
                    break;
                }
                case RigPose.Strike:
                {
                    float k = Ease(t);
                    float raise = Heavy ? -165f : -120f;
                    armRr = Vector3.Lerp(new Vector3(raise, 0, -25f * side), new Vector3(35f, 0, 20f * side), k);
                    foreRr = Vector3.Lerp(new Vector3(Heavy ? -35f : -55f, 0, 0), new Vector3(-8f, 0, 0), Ease(Mathf.Clamp01(t * 1.6f)));
                    armLr = Vector3.Lerp(new Vector3(-25f, 0, 18f), new Vector3(20f, 0, 25f), k);
                    foreLr = new Vector3(-35f, 0, 0);
                    torsoR += Vector3.Lerp(new Vector3(-6f, -20f * side, 0), new Vector3(14f, 26f * side, 0), k);
                    chestR += Vector3.Lerp(new Vector3(-4f, -12f * side, 0), new Vector3(6f, 14f * side, 0), k);
                    headR += Vector3.Lerp(new Vector3(4f, 18f * side, 0), new Vector3(-8f, -26f * side, 0), k);
                    legLr = new Vector3(-24f, 0, 0);
                    legRr = new Vector3(20f, 0, 0);
                    shinLr = new Vector3(26f, 0, 0);
                    shinRr = new Vector3(10f, 0, 0);
                    footLr = new Vector3(-2f, 0, 0);
                    footRr = new Vector3(-30f, 0, 0);
                    drop = 0.09f;
                    break;
                }
                case RigPose.Recover:
                {
                    float k = 1f - Ease(t);
                    armRr = Vector3.Lerp(armRr, new Vector3(35f, 0, 20f * side), k);
                    foreRr = Vector3.Lerp(foreRr, new Vector3(-8f, 0, 0), k);
                    armLr = Vector3.Lerp(armLr, new Vector3(20f, 0, 25f), k);
                    torsoR += new Vector3(14f, 26f * side, 0) * k;
                    chestR += new Vector3(6f, 14f * side, 0) * k;
                    headR += new Vector3(-8f, -26f * side, 0) * k;
                    legLr = Vector3.Lerp(legLr, new Vector3(-24f, 0, 0), k);
                    legRr = Vector3.Lerp(legRr, new Vector3(20f, 0, 0), k);
                    shinLr = Vector3.Lerp(shinLr, new Vector3(26f, 0, 0), k);
                    shinRr = Vector3.Lerp(shinRr, new Vector3(10f, 0, 0), k);
                    footRr = Vector3.Lerp(footRr, new Vector3(-30f, 0, 0), k);
                    drop = 0.09f * k;
                    break;
                }
                case RigPose.Dodge:
                {
                    // Voltereta completa hacia delante, recogido como una bola.
                    float tuck = Mathf.Sin(t * Mathf.PI);
                    bodyR = new Vector3(360f * Ease(t), 0, 0);
                    drop = tuck * 0.45f;
                    armLr = armRr = new Vector3(-60f * tuck - 10f, 0, 0);
                    foreLr = foreRr = new Vector3(-70f * tuck, 0, 0);
                    legLr = legRr = new Vector3(-75f * tuck, 0, 0);
                    shinLr = shinRr = new Vector3(110f * tuck, 0, 0);
                    footLr = footRr = new Vector3(-20f * tuck, 0, 0);
                    headR = new Vector3(25f * tuck, 0, 0);
                    chestR = new Vector3(20f * tuck, 0, 0);
                    break;
                }
                case RigPose.Heal:
                {
                    float k = Mathf.Sin(t * Mathf.PI);
                    armLr = new Vector3(-95f * k, 0, 18f * k);
                    foreLr = new Vector3(-95f * k, 0, 0);
                    headR += new Vector3(-16f * k, 0, 0);
                    chestR += new Vector3(-4f * k, 0, 0);
                    shinLr += new Vector3(8f * k, 0, 0);
                    shinRr += new Vector3(8f * k, 0, 0);
                    drop += 0.02f * k;
                    break;
                }
                case RigPose.Parry:
                {
                    float k = t < 0.3f ? Ease(t / 0.3f) : 1f - Ease((t - 0.3f) / 0.7f);
                    armLr = new Vector3(-80f * k, 0, 30f * k);
                    foreLr = new Vector3(-60f * k, 0, 0);
                    torsoR += new Vector3(0, 22f * k, 0);
                    chestR += new Vector3(-6f * k, 8f * k, 0);
                    legLr += new Vector3(-8f * k, 0, 0);
                    legRr += new Vector3(10f * k, 0, 0);
                    shinLr += new Vector3(12f * k, 0, 0);
                    shinRr += new Vector3(12f * k, 0, 0);
                    drop += 0.04f * k;
                    break;
                }
                case RigPose.Stagger:
                {
                    float k = Mathf.Sin(t * Mathf.PI);
                    torsoR += new Vector3(-24f * k, 0, 8f * k);
                    chestR += new Vector3(-10f * k, 0, 0);
                    headR += new Vector3(-25f * k, 0, 0);
                    armLr = new Vector3(-50f * k, 0, 40f * k);
                    armRr = new Vector3(-50f * k, 0, -40f * k);
                    foreLr = foreRr = new Vector3(-30f * k, 0, 0);
                    legLr = new Vector3(14f * k, 0, 0);
                    legRr = new Vector3(-10f * k, 0, 0);
                    shinLr = new Vector3(20f * k, 0, 0);
                    shinRr = new Vector3(30f * k, 0, 0);
                    drop = 0.06f * k;
                    break;
                }
                case RigPose.Pickup:
                {
                    float k = Mathf.Sin(t * Mathf.PI);
                    torsoR += new Vector3(28f * k, 8f * k, 0f);
                    chestR += new Vector3(14f * k, 6f * k, 0f);
                    headR += new Vector3(18f * k, 0f, 0f);
                    armRr = Vector3.Lerp(armRr, new Vector3(-58f, -10f, -8f), k);
                    foreRr = Vector3.Lerp(foreRr, new Vector3(-26f, 0f, 0f), k);
                    armLr = Vector3.Lerp(armLr, new Vector3(16f, 0f, 14f), k);
                    legLr = Vector3.Lerp(legLr, new Vector3(-48f, 0f, 0f), k);
                    legRr = Vector3.Lerp(legRr, new Vector3(-34f, 0f, 0f), k);
                    shinLr = Vector3.Lerp(shinLr, new Vector3(68f, 0f, 0f), k);
                    shinRr = Vector3.Lerp(shinRr, new Vector3(52f, 0f, 0f), k);
                    drop = 0.24f * k;
                    break;
                }
                case RigPose.Dead:
                {
                    float k = Ease(Mathf.Clamp01(t * 1.6f));
                    float slump = Ease(Mathf.Clamp01(t * 3f));
                    bodyR = new Vector3(-88f * k, 0, 0);
                    drop = 0.35f * k;
                    armLr = new Vector3(-40f, 0, 30f) * k;
                    armRr = new Vector3(-40f, 0, -30f) * k;
                    foreLr = foreRr = new Vector3(-20f * k, 0, 0);
                    legLr = new Vector3(-10f * slump, 0, 0);
                    legRr = new Vector3(-4f * slump, 0, 0);
                    shinLr = new Vector3(35f * slump * (1f - k * 0.6f), 0, 0);
                    shinRr = new Vector3(20f * slump * (1f - k * 0.6f), 0, 0);
                    footLr = footRr = Vector3.zero;
                    headR = new Vector3(-20f * k, 20f * k, 0);
                    break;
                }
            }

            // Poses "duras" sin suavizado (voltereta, muerte, impacto); el resto se suaviza.
            bool snap = Pose == RigPose.Dodge || Pose == RigPose.Dead || Pose == RigPose.Strike;
            float lerp = snap ? 1f : 1f - Mathf.Exp(-18f * dt);

            Apply(torso, _torso0, torsoR, lerp);
            Apply(chest, _chest0, chestR, lerp);
            Apply(neck, _neck0, neckR, lerp);
            Apply(head, _head0, headR, lerp);
            Apply(armL, _armL0, armLr, lerp);
            Apply(armR, _armR0, armRr, lerp);
            Apply(forearmL, _foreL0, foreLr, lerp);
            Apply(forearmR, _foreR0, foreRr, lerp);
            Apply(legL, _legL0, legLr, lerp);
            Apply(legR, _legR0, legRr, lerp);
            Apply(shinL, _shinL0, shinLr, lerp);
            Apply(shinR, _shinR0, shinRr, lerp);
            Apply(footL, _footL0, footLr, lerp);
            Apply(footR, _footR0, footRr, lerp);

            if (body)
            {
                body.localRotation = _body0 * Quaternion.Euler(bodyR);
                Vector3 target = _bodyPos0 + new Vector3(0, bob - drop * (Pose == RigPose.Dodge ? 0.6f : 1f), 0);
                body.localPosition = snap ? target : Vector3.Lerp(body.localPosition, target, 1f - Mathf.Exp(-20f * dt));
            }
        }

        /// <summary>Limita el vaivén del brazo hacia atrás (positivo = atrás).</summary>
        float BackLimit(float x) => x > 0f ? x * armBackSwing : x;

        static void Apply(Transform t, Quaternion rest, Vector3 euler, float lerp)
        {
            if (!t) return;
            t.localRotation = Quaternion.Slerp(t.localRotation, rest * Quaternion.Euler(euler), lerp);
        }

        static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
