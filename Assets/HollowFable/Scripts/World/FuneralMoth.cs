using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// CAP02 — Polilla Funeraria (fauna ambiental neutral de P00).
    /// Revolotea con suavidad alrededor de su ancla (velas del claustro o nicho), bate las alas
    /// con desfase en las puntas y se sobresalta elevándose si el jugador se acerca demasiado.
    /// No ataca, no bloquea el paso ni entra en lock-on de combate.
    /// </summary>
    public sealed class FuneralMoth : MonoBehaviour
    {
        [Header("Huesos")]
        public Transform thorax;
        public Transform wingL;
        public Transform wingtipL;
        public Transform wingR;
        public Transform wingtipR;
        public Transform abdomen;
        public Transform tail;
        public Transform antennaL;
        public Transform antennaR;

        [Header("Vuelo")]
        public float hoverHeight = 1.65f;
        public float orbitRadius = 1.35f;
        public float orbitSpeed = 0.42f;
        public float flapSpeed = 7.5f;
        public float flapAngle = 36f;
        public float startleDistance = 3.2f;

        Vector3 _home;
        float _phase;
        float _flapPhase;
        float _startle;
        Quaternion _wingL0, _tipL0, _wingR0, _tipR0, _abd0, _tail0, _antL0, _antR0;

        void Awake()
        {
            _home = transform.position;
            _phase = (Mathf.Abs(_home.x * 0.37f + _home.z * 0.71f)) % (Mathf.PI * 2f);
            _wingL0 = Rest(wingL); _tipL0 = Rest(wingtipL);
            _wingR0 = Rest(wingR); _tipR0 = Rest(wingtipR);
            _abd0 = Rest(abdomen); _tail0 = Rest(tail);
            _antL0 = Rest(antennaL); _antR0 = Rest(antennaR);
        }

        static Quaternion Rest(Transform t) => t != null ? t.localRotation : Quaternion.identity;

        void LateUpdate()
        {
            float dt = Time.deltaTime;

            // Sobresalto suave si el jugador se acerca mucho.
            var player = PlayerController.Instance;
            bool close = player != null && Vector3.Distance(player.transform.position, _home) < startleDistance;
            _startle = Mathf.MoveTowards(_startle, close ? 1f : 0f, dt * (close ? 2.5f : 0.7f));

            float speed = orbitSpeed * Mathf.Lerp(1f, 2.1f, _startle);
            _phase += dt * speed;
            _flapPhase += dt * flapSpeed * Mathf.Lerp(1f, 1.75f, _startle);

            // Trayectoria en ocho suave alrededor del punto de origen.
            float x = Mathf.Sin(_phase) * orbitRadius;
            float z = Mathf.Sin(_phase * 2f) * orbitRadius * 0.52f;
            float y = hoverHeight + Mathf.Sin(_phase * 2.7f) * 0.22f + _startle * 0.75f;
            Vector3 next = _home + new Vector3(x, y, z);
            Vector3 delta = next - transform.position;
            transform.position = next;

            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            if (flat.sqrMagnitude > 1e-6f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-5f * dt));
            }

            // Aleteo principal (en Unity, +Z delante, -X izquierda, +X derecha → batido en eje Z local).
            float beat = Mathf.Sin(_flapPhase);
            float tipLag = Mathf.Sin(_flapPhase - 0.55f);
            float amp = flapAngle * Mathf.Lerp(1f, 1.3f, _startle);
            if (wingL != null) wingL.localRotation = _wingL0 * Quaternion.Euler(0f, 0f, -beat * amp);
            if (wingR != null) wingR.localRotation = _wingR0 * Quaternion.Euler(0f, 0f, beat * amp);
            if (wingtipL != null) wingtipL.localRotation = _tipL0 * Quaternion.Euler(0f, 0f, -tipLag * amp * 0.55f);
            if (wingtipR != null) wingtipR.localRotation = _tipR0 * Quaternion.Euler(0f, 0f, tipLag * amp * 0.55f);

            // Respiración de abdomen y antenas.
            float sway = Mathf.Sin(_flapPhase * 0.5f);
            if (abdomen != null) abdomen.localRotation = _abd0 * Quaternion.Euler(beat * 6f - 4f, 0f, 0f);
            if (tail != null) tail.localRotation = _tail0 * Quaternion.Euler(tipLag * 8f, 0f, 0f);
            if (antennaL != null) antennaL.localRotation = _antL0 * Quaternion.Euler(sway * 8f, 0f, sway * 5f);
            if (antennaR != null) antennaR.localRotation = _antR0 * Quaternion.Euler(-sway * 8f, 0f, -sway * 5f);
        }
    }
}
