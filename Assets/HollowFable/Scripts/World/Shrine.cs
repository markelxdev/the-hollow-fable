using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Santuario: descansar restaura vida, estamina y frascos, guarda la partida,
    /// hace reaparecer a los enemigos y abre el menú para invertir Ecos / alterar la Lucidez.
    /// Necesita un SpawnPoint con el mismo id delante.
    /// </summary>
    public sealed class Shrine : Interactable
    {
        public string shrineId = "shrine";
        public string displayName = "Santuario";
        [Tooltip("Llama que parpadea (escala).")]
        public Transform flame;

        Vector3 _flameScale;

        public override string Prompt => "Descansar";

        void Start()
        {
            if (flame != null) _flameScale = flame.localScale;
        }

        void Update()
        {
            if (flame == null) return;
            float f = 1f + Mathf.Sin(Time.time * 13f) * 0.08f + Mathf.Sin(Time.time * 7.3f) * 0.06f;
            flame.localScale = new Vector3(_flameScale.x * (2f - f), _flameScale.y * f, _flameScale.z * (2f - f));
            flame.Rotate(0f, 90f * Time.deltaTime, 0f, Space.Self);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player)
        {
            player.RestoreAll();
            if (GameSession.Instance != null) GameSession.Instance.RestAt(shrineId);
            EnemyBrain.ResetAll();
            AudioService.Play(Sfx.Shrine);
            ShrineMenu.Open(this);
        }
    }
}
