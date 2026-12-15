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
    public sealed class WaitingPilgrimNpc : Interactable
    {
        public const string MetFlag = "Q4_MET";
        public const string ClapperFlag = "Q4_CLAPPER";
        public const string RestFlag = "Q4_REST";
        public GameObject pilgrimVisual;
        public GameObject foldedHabitVisual;

        bool AtRest => FableProgressionService.Flag(RestFlag);

        public override string Prompt => "Hablar con el peregrino";

        void Start() => SyncState();

        public void SyncState()
        {
            bool rested = AtRest;
            if (pilgrimVisual != null) pilgrimVisual.SetActive(!rested);
            if (foldedHabitVisual != null) foldedHabitVisual.SetActive(rested);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !AtRest;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || AtRest) return;
            s.SetFlag(MetFlag);
            s.Save();
            HUDMessages.ShowItem("Peregrino orante", "«Un momento más. Aún no han tocado».", 5f);
        }
    }
}
