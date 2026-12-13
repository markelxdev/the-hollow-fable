using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Movimiento sobre CharacterController con gravedad. Llamar a <see cref="Move"/>
    /// una vez por frame (con velocidad horizontal cero si no se mueve).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMotor : MonoBehaviour
    {
        public float gravity = -24f;

        CharacterController _cc;
        float _vy;

        public Vector3 Velocity { get; private set; }
        public float VerticalSpeed => _vy;
        public bool Grounded => _cc != null && _cc.isGrounded;
        public CharacterController Controller => _cc;

        void Awake() => _cc = GetComponent<CharacterController>();

        public void Move(Vector3 horizontalVelocity)
        {
            float dt = Time.deltaTime;
            if (_cc.isGrounded && _vy < 0f) _vy = -2f;
            _vy += gravity * dt;
            horizontalVelocity.y = 0f;
            if (_cc.enabled) _cc.Move((horizontalVelocity + Vector3.up * _vy) * dt);
            Velocity = horizontalVelocity;
        }

        /// <summary>Impulso vertical para alcanzar <paramref name="height"/> metros: v = sqrt(2·g·h).</summary>
        public void Jump(float height) => _vy = Mathf.Sqrt(2f * -gravity * Mathf.Max(0f, height));

        /// <summary>Gira hacia una dirección horizontal a velocidad limitada (grados/s).</summary>
        public void Face(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            var target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * Time.deltaTime);
        }

        public void FaceInstant(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _cc.enabled = true;
            _vy = 0f;
            Velocity = Vector3.zero;
        }
    }
}
