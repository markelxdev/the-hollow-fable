using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Input;
using HollowFable.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowFable.Player
{
    /// <summary>
    /// Cámara manual en tercera persona con tacto N64: órbita con ratón / stick derecho,
    /// pequeño retardo de seguimiento, colisión con el escenario y fijado de objetivo.
    /// Sin objetivo cercano, el botón de fijar recoloca la cámara detrás del jugador.
    /// </summary>
    public sealed class PlayerCamera : MonoBehaviour
    {
        public static PlayerCamera Instance { get; private set; }

        public Transform target;
        public float distance = 5.1f;
        public float height = 1.8f; // el Desnombrado mide 2,12 m
        public float mouseSensitivity = 0.12f;
        public float stickDegreesPerSecond = 170f;
        public float minPitch = -30f;
        public float maxPitch = 65f;
        public float collisionRadius = 0.25f;
        public float lockRange = 16f;

        public Damageable LockTarget { get; private set; }
        public float Yaw => _yaw;

        float _yaw;
        float _pitch = 14f;
        Vector3 _pivot;
        float _distanceNow;
        float _shake;
        float _recenterTimer;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        void Awake()
        {
            Instance = this;
            _distanceNow = distance;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Start() => SnapBehindTarget();

        public void SnapBehindTarget()
        {
            if (target == null) return;
            _yaw = target.eulerAngles.y;
            _pitch = 14f;
            _pivot = target.position + Vector3.up * height;
            _distanceNow = distance;
            LateUpdate();
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        public void ToggleLock()
        {
            if (LockTarget != null)
            {
                LockTarget = null;
                return;
            }
            LockTarget = FindLockTarget();
            if (LockTarget == null && target != null)
            {
                // Recentrar detrás del jugador.
                _recenterTimer = 0.25f;
            }
        }

        Damageable FindLockTarget()
        {
            if (target == null) return null;
            Damageable best = null;
            float bestScore = float.MaxValue;
            var cam = GetComponent<Camera>();
            foreach (var e in EnemyBrain.All)
            {
                var d = e.Vitals;
                if (d == null || d.IsDead || !e.isActiveAndEnabled) continue;
                float dist = Vector3.Distance(target.position, d.transform.position);
                if (dist > lockRange) continue;
                Vector3 vp = cam != null ? cam.WorldToViewportPoint(d.Center) : new Vector3(0.5f, 0.5f, 1f);
                if (vp.z <= 0f || vp.x < -0.1f || vp.x > 1.1f) continue;
                float score = Mathf.Abs(vp.x - 0.5f) * 20f + dist;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            bool gameplay = InputRouter.GameplayEnabled && !MenuState.AnyOpen;

            // Cursor bloqueado sólo durante el juego.
            Cursor.lockState = gameplay ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !gameplay;

            if (gameplay)
            {
                Vector2 look = InputRouter.Look.ReadValue<Vector2>();
                bool mouse = InputRouter.Look.activeControl != null && InputRouter.Look.activeControl.device is Mouse;
                if (mouse)
                {
                    _yaw += look.x * mouseSensitivity;
                    _pitch -= look.y * mouseSensitivity;
                }
                else
                {
                    _yaw += look.x * stickDegreesPerSecond * dt;
                    _pitch -= look.y * stickDegreesPerSecond * 0.7f * dt;
                }
            }

            if (LockTarget != null)
            {
                float dist = Vector3.Distance(target.position, LockTarget.transform.position);
                if (LockTarget.IsDead || dist > lockRange * 1.3f) LockTarget = null;
            }

            if (LockTarget != null)
            {
                Vector3 to = LockTarget.transform.position - target.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    float desiredYaw = Quaternion.LookRotation(to).eulerAngles.y;
                    _yaw = Mathf.LerpAngle(_yaw, desiredYaw, 1f - Mathf.Exp(-8f * dt));
                }
                _pitch = Mathf.Lerp(_pitch, 16f, 1f - Mathf.Exp(-4f * dt));
            }
            else if (_recenterTimer > 0f)
            {
                _recenterTimer -= dt;
                _yaw = Mathf.LerpAngle(_yaw, target.eulerAngles.y, 1f - Mathf.Exp(-14f * dt));
            }

            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

            // Pivote con un leve retardo (sensación de cámara N64).
            Vector3 pivotTarget = target.position + Vector3.up * height;
            _pivot = Vector3.Lerp(_pivot, pivotTarget, 1f - Mathf.Exp(-12f * dt));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = rot * Vector3.back;

            // Colisión con el escenario (ignora personajes).
            float wanted = distance;
            int n = Physics.SphereCastNonAlloc(_pivot, collisionRadius, back, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].collider.GetComponentInParent<Damageable>() != null) continue;
                if (Hits[i].distance <= 0f) continue;
                wanted = Mathf.Min(wanted, Hits[i].distance);
            }
            wanted = Mathf.Max(0.6f, wanted);
            // Acercarse rápido, alejarse despacio.
            float k = wanted < _distanceNow ? 1f - Mathf.Exp(-30f * dt) : 1f - Mathf.Exp(-4f * dt);
            _distanceNow = Mathf.Lerp(_distanceNow, wanted, k);

            Vector3 pos = _pivot + back * _distanceNow;
            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake * 0.25f;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            }
            transform.position = pos;

            if (LockTarget != null)
            {
                Vector3 mid = Vector3.Lerp(_pivot, LockTarget.Center, 0.4f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(mid - pos), 1f - Mathf.Exp(-12f * dt));
            }
            else
            {
                transform.rotation = rot;
            }
        }
    }
}
