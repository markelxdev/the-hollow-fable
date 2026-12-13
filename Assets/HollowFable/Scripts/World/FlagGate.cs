using HollowFable.Core;
using HollowFable.Fables;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Bloqueo físico de un enlace del layout (reja, niebla, puerta sellada) que desaparece cuando el flag
    /// <see cref="gateId"/> está en la partida. Soporta además hojas o rejas visuales (<see cref="movingLeaves"/>)
    /// que se desplazan durante <see cref="openDuration"/> hacia su cajón de obra sin retrasar la liberación
    /// física de <see cref="blocker"/> (y quedan directamente abiertas al cargar partida).
    /// </summary>
    public sealed class FlagGate : MonoBehaviour
    {
        public string gateId;
        [Tooltip("Lo que bloquea físicamente (o el objeto completo si no hay hojas animadas).")]
        public GameObject blocker;
        [Tooltip("Al revés: el objeto aparece cuando se cumple el flag (vela nueva, señal).")]
        public bool showWhenOpen;

        [Header("Animación opcional de apertura (portcullis / doble hoja pétrea)")]
        public Transform[] movingLeaves;
        public Vector3[] closedLocalPositions;
        public Vector3[] openLocalPositions;
        public float openDuration = 1.5f;

        bool _initialized;
        bool _lastOpen;
        float _animT = 1f;

        void Start() => SyncImmediate();

        void SyncImmediate()
        {
            if (_initialized) return;
            _initialized = true;
            _lastOpen = FableProgressionService.Flag(gateId);
            _animT = _lastOpen ? 1f : 0f;
            ApplyBlocker(_lastOpen);
            ApplyLeaves(_animT);
        }

        void Update()
        {
            if (!_initialized) SyncImmediate();
            bool open = FableProgressionService.Flag(gateId);
            if (open != _lastOpen)
            {
                _lastOpen = open;
                ApplyBlocker(open);
            }
            ApplyBlocker(open);

            float target = open ? 1f : 0f;
            if (!Mathf.Approximately(_animT, target))
            {
                float dur = Mathf.Max(0.05f, openDuration);
                _animT = Mathf.MoveTowards(_animT, target, Time.deltaTime / dur);
                float smooth = _animT * _animT * (3f - 2f * _animT);
                ApplyLeaves(smooth);
            }
        }

        void ApplyBlocker(bool open)
        {
            bool show = open == showWhenOpen;
            if (blocker != null && blocker.activeSelf != show) blocker.SetActive(show);
        }

        void ApplyLeaves(float t)
        {
            if (movingLeaves == null || closedLocalPositions == null || openLocalPositions == null) return;
            int n = Mathf.Min(movingLeaves.Length, Mathf.Min(closedLocalPositions.Length, openLocalPositions.Length));
            for (int i = 0; i < n; i++)
            {
                if (movingLeaves[i] != null)
                    movingLeaves[i].localPosition = Vector3.Lerp(closedLocalPositions[i], openLocalPositions[i], t);
            }
        }

        // Estado de prueba del blockout (bloque B): abrir sin el mecanismo que aún no existe.
        [ContextMenu("Test: abrir (pone el flag)")]
        void TestOpen() => GameSession.Instance?.SetFlag(gateId);
    }
}
