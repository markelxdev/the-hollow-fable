using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Ascensor bidireccional entre dos alturas. No funciona hasta que <see cref="requiredFlag"/> está en la
    /// partida (la palanca de arriba). Arrastra al jugador que está encima.
    /// </summary>
    public sealed class Lift : Interactable
    {
        public string requiredFlag;
        public Transform platform;
        public float bottomY, topY;
        public float speed = 3f;
        public Vector2 halfSize = new Vector2(1.6f, 1.6f);

        float _target;
        bool Enabled => string.IsNullOrEmpty(requiredFlag) || (GameSession.Instance != null && GameSession.Instance.HasFlag(requiredFlag));
        bool Moving => platform != null && !Mathf.Approximately(platform.position.y, _target);

        public override string Prompt => Enabled ? "Usar el ascensor" : "Examinar el ascensor";
        public override Vector3 InteractionPoint => platform != null ? platform.position : transform.position;

        void Start() => _target = platform != null ? platform.position.y : bottomY;

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Moving;

        public override void Interact(PlayerController player)
        {
            if (!Enabled)
            {
                HUDMessages.Show("Está detenido. Algo arriba lo sujeta.");
                return;
            }
            _target = Mathf.Abs(platform.position.y - bottomY) < 0.1f ? topY : bottomY;
            AudioService.Play(Sfx.Gate, platform.position);
        }

        void Update()
        {
            if (!Moving) return;
            var p = platform.position;
            float y = Mathf.MoveTowards(p.y, _target, speed * Time.deltaTime);
            float dy = y - p.y;
            platform.position = new Vector3(p.x, y, p.z);
            var pc = PlayerController.Instance;
            if (pc == null) return;
            var local = pc.transform.position - p;
            if (Mathf.Abs(local.x) < halfSize.x && Mathf.Abs(local.z) < halfSize.y && local.y > -0.3f && local.y < 1.2f)
                pc.GetComponent<CharacterController>().Move(Vector3.up * dy);
        }
    }
}
