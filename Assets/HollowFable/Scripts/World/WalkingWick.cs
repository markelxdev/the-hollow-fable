using HollowFable.Fables;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// CAP04 — Las Velas Andantes (fauna ambiental del Osario C03).
    /// Pequeños organismos de cera con dos patas rígidas de ave y llama azul. Caminan despacio
    /// cerca de los nichos sin colisión bloqueante ni lock-on; tras C_RITE_DONE pierden la sincronía ritual.
    /// </summary>
    public sealed class WalkingWick : MonoBehaviour
    {
        public Transform body;
        public Transform legL;
        public Transform legR;
        public Transform flame;
        public float roamRadius = 2.2f;
        public float walkSpeed = 0.55f;

        Vector3 _home;
        Vector3 _target;
        float _waitTimer;
        float _stridePhase;
        float _desyncOffset;

        void Awake()
        {
            _home = transform.position;
            _target = _home;
            _desyncOffset = Mathf.Abs(_home.x * 1.37f + _home.z * 0.83f);
            _waitTimer = (_desyncOffset % 2.5f) + 0.5f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool riteDone = FableProgressionService.Flag("C_RITE_DONE");

            // Pulso de la llama: sincronizado antes del rito, libre después.
            if (flame != null)
            {
                float t = riteDone ? Time.time * 5.3f + _desyncOffset * 3.1f : Time.time * 6.5f;
                float s = 1f + 0.11f * Mathf.Sin(t) + 0.05f * Mathf.Sin(t * 2.3f);
                flame.localScale = new Vector3(2f - s, s, 2f - s);
            }

            if (_waitTimer > 0f)
            {
                _waitTimer -= dt;
                if (legL != null) legL.localRotation = Quaternion.Lerp(legL.localRotation, Quaternion.identity, dt * 8f);
                if (legR != null) legR.localRotation = Quaternion.Lerp(legR.localRotation, Quaternion.identity, dt * 8f);
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.8f + _desyncOffset) * 2.5f);
                if (_waitTimer <= 0f)
                {
                    float a = (_desyncOffset + Time.time * 0.9f) * 2.1f;
                    float r = (0.45f + 0.55f * Mathf.PingPong(Time.time * 0.23f + _desyncOffset, 1f)) * roamRadius;
                    _target = _home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                return;
            }

            Vector3 to = _target - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.12f)
            {
                _waitTimer = 2.2f + (_desyncOffset % 2.4f);
                return;
            }

            Vector3 dir = to.normalized;
            transform.position += dir * (walkSpeed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-6f * dt));

            _stridePhase += dt * 11f;
            float swing = Mathf.Sin(_stridePhase) * 28f;
            if (legL != null) legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (body != null) body.localRotation = Quaternion.Euler(4f, 0f, Mathf.Cos(_stridePhase) * 6f);
        }
    }
}
