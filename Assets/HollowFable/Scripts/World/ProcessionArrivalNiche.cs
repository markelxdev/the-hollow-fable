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
    public sealed class ProcessionArrivalNiche : Interactable
    {
        public WickProcessionController controller;

        bool Done => FableProgressionService.Flag(WickProcessionController.CompleteFlag);

        public override string Prompt => Done ? "Examinar hornacina de cera" : "Aguardar a la procesión de velas";

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (Done)
            {
                HUDMessages.ShowItem(WickProcessionController.LogTitle, WickProcessionController.LogText, 5.5f);
                return;
            }
            if (WickProcessionController.AllPrerequisitesMet(s.Data))
            {
                WickProcessionController.TryComplete(s.Data, s);
                AudioService.Play(Sfx.Bell, transform.position, 1.15f);
                HUDMessages.ShowItem("Procesión concluida", "+120 Ecos · Atajo de las cisternas abierto · " + Loc.T(WickProcessionController.LogText), 6f);
            }
            else
            {
                HUDMessages.Show("Cinco mechas azules intentan subir desde la fosa, pero el agua y la sombra aún les cortan el paso.");
            }
        }
    }
}
