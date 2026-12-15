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
    public sealed class ProcessionBrazier : Interactable
    {
        public string flagId = "Q2_F1";
        public GameObject flameVisual;

        bool Lit => FableProgressionService.Flag(flagId);

        public override string Prompt => "Encender brasero de guía";

        void Start() => SyncVisual();

        void SyncVisual()
        {
            if (flameVisual != null) flameVisual.SetActive(Lit);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Lit;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Lit) return;
            s.SetFlag(flagId);
            s.Save();
            SyncVisual();
            AudioService.Play(Sfx.Heal, transform.position, 0.85f);
            HUDMessages.Show("Una llama azul prende en el brasero de paso.");
        }
    }
}
