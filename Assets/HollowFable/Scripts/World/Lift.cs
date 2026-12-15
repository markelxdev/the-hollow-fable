using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Ascensor bidireccional entre dos alturas. No funciona hasta que <see cref="requiredFlag"/> está en la
    /// partida (la palanca de arriba). Arrastra al jugador que está encima y admite llamada desde ambos extremos.
    /// </summary>
    public sealed class Lift : Interactable
    {
        public string requiredFlag;
        public Transform platform;
        public float bottomY, topY;
        public float speed = 3f;
        public Vector2 halfSize = new Vector2(1.6f, 1.6f);
        public string lockedMessage = "Está detenido. Algo arriba lo sujeta.";

        float _target;
        bool _targetInitialized;

        public bool IsEnabled => string.IsNullOrEmpty(requiredFlag) || FableProgressionService.Flag(requiredFlag);
        public bool IsMoving => platform != null && _targetInitialized && !Mathf.Approximately(platform.position.y, _target);
        public float CurrentY => platform != null ? platform.position.y : bottomY;
        public float TargetY => _targetInitialized ? _target : CurrentY;

        public override string Prompt => IsEnabled ? "Usar el ascensor" : "Examinar el ascensor";
        public override Vector3 InteractionPoint => platform != null ? platform.position : transform.position;

        void EnsureTarget()
        {
            if (_targetInitialized) return;
            _target = platform != null ? platform.position.y : bottomY;
            _targetInitialized = true;
        }

        void Start() => EnsureTarget();

        public override bool CanInteract(PlayerController player)
        {
            EnsureTarget();
            return base.CanInteract(player) && !IsMoving;
        }

        public override void Interact(PlayerController player)
        {
            EnsureTarget();
            if (!IsEnabled)
            {
                HUDMessages.Show(lockedMessage);
                return;
            }
            _target = Mathf.Abs(platform.position.y - bottomY) < 0.25f ? topY : bottomY;
            AudioService.Play(Sfx.Gate, platform.position);
        }

        /// <summary>Llama la jaula a <paramref name="stationY"/> si está en el otro extremo, o la envía al opuesto si ya está aquí.</summary>
        public bool CallOrSendFromStation(float stationY, bool showFeedback = true)
        {
            EnsureTarget();
            if (!IsEnabled)
            {
                if (showFeedback) HUDMessages.Show(lockedMessage);
                return false;
            }
            if (IsMoving) return false;
            float otherY = Mathf.Abs(stationY - bottomY) < Mathf.Abs(stationY - topY) ? topY : bottomY;
            _target = Mathf.Abs(platform.position.y - stationY) > 0.25f ? stationY : otherY;
            if (platform != null) AudioService.Play(Sfx.Gate, platform.position);
            return true;
        }

        /// <summary>Avanza el movimiento de la plataforma de forma determinista (también invocable en auditorías batch).</summary>
        public void StepSimulation(float dt)
        {
            EnsureTarget();
            if (platform == null || Mathf.Approximately(platform.position.y, _target)) return;
            var p = platform.position;
            float y = Mathf.MoveTowards(p.y, _target, speed * dt);
            float dy = y - p.y;
            platform.position = new Vector3(p.x, y, p.z);
            var pc = PlayerController.Instance;
            if (pc == null) return;
            var local = pc.transform.position - p;
            if (Mathf.Abs(local.x) < halfSize.x && Mathf.Abs(local.z) < halfSize.y && local.y > -0.35f && local.y < 1.6f)
            {
                var cc = pc.GetComponent<CharacterController>();
                if (cc != null && cc.enabled) cc.Move(Vector3.up * dy);
                else pc.transform.position += Vector3.up * dy;
            }
        }

        void Update() => StepSimulation(Time.deltaTime);
    }
}
