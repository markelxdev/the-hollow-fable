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
    public sealed class BronzeClapperPickup : Interactable
    {
        public GameObject clapperVisual;

        bool Taken => FableProgressionService.Flag(WaitingPilgrimNpc.ClapperFlag);

        public override string Prompt => "Recoger Badajo de Bronce";

        void Start()
        {
            if (clapperVisual != null) clapperVisual.SetActive(!Taken);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Taken;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Taken) return;
            Take(s.Data, s);
            if (clapperVisual != null) clapperVisual.SetActive(false);
            AudioService.Play(Sfx.UISelect, transform.position);
            HUDMessages.ShowItem("Badajo de Bronce", "Pequeña lengua de bronce para una campana sin voz.", 4.5f);
        }

        public static void Take(SaveData d, GameSession session = null)
        {
            if (d == null) return;
            d.AddKeyItem(ItemCatalog.BronzeClapper);
            if (session != null)
            {
                session.SetFlag(WaitingPilgrimNpc.ClapperFlag);
                session.Save();
            }
            else if (!d.flags.Contains(WaitingPilgrimNpc.ClapperFlag))
            {
                d.flags.Add(WaitingPilgrimNpc.ClapperFlag);
            }
        }
    }
}
