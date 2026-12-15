using System.Collections;
using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    public sealed class FallenGrateObstacle : Interactable
    {
        public string flagId = "Q2_CLEAR";
        public GameObject blockingGrate;
        public GameObject clearedGrate;

        bool Cleared => FableProgressionService.Flag(flagId);

        public override string Prompt => "Apartar reja caída";

        void Start() => SyncVisual();

        void SyncVisual()
        {
            if (blockingGrate != null) blockingGrate.SetActive(!Cleared);
            if (clearedGrate != null) clearedGrate.SetActive(Cleared);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Cleared;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Cleared) return;
            s.SetFlag(flagId);
            s.Save();
            SyncVisual();
            AudioService.Play(Sfx.Gate, transform.position);
            HUDMessages.Show("Apartas la reja oxidada del reguero de cera.");
        }
    }
}
