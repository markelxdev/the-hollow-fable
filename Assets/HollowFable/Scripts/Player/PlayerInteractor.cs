using HollowFable.World;
using UnityEngine;

namespace HollowFable.Player
{
    /// <summary>Elige el interactuable más cercano delante del jugador (santuarios, reliquias, puertas…).</summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public Interactable Current { get; private set; }

        PlayerController _player;

        void Awake() => _player = GetComponent<PlayerController>();

        void Update()
        {
            Current = null;
            if (_player == null || _player.Vitals.IsDead) return;

            float best = float.MaxValue;
            foreach (var it in Interactable.All)
            {
                if (!it.CanInteract(_player)) continue;
                Vector3 to = it.InteractionPoint - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > it.radius) continue;
                float facing = d > 0.2f ? Vector3.Angle(transform.forward, to) / 180f : 0f;
                float score = d + facing * 1.5f;
                if (score < best) { best = score; Current = it; }
            }
        }

        public void TryInteract()
        {
            if (Current != null && Current.CanInteract(_player)) Current.Interact(_player);
        }
    }
}
