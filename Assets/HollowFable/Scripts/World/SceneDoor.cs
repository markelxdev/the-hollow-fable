using HollowFable.Core;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Paso a otra escena (puerta, grieta…). Aparece en el SpawnPoint indicado.</summary>
    public sealed class SceneDoor : Interactable
    {
        public string targetScene = "SilentChapel";
        public string targetSpawnId = SpawnPoint.DefaultId;
        public string verb = "Atravesar";

        public override string Prompt => verb;

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !SceneTransition.IsBusy;

        public override void Interact(PlayerController player)
        {
            if (GameSession.Instance != null) GameSession.Instance.Save();
            SceneTransition.Load(targetScene, targetSpawnId);
        }
    }
}
