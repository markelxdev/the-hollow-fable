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
    public sealed class OssuaryKeyPedestal : Interactable
    {
        public const string KeyFlag = "Q3_KEY";
        public MuteChainGalleryController gallery;
        public GameObject keyVisual;

        bool Taken => FableProgressionService.Flag(KeyFlag);

        public override string Prompt => "Tomar Llave del Osario Profundo";

        void Start()
        {
            if (keyVisual != null) keyVisual.SetActive(!Taken);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !Taken;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Taken) return;
            if (gallery != null && !gallery.IsClearToSteal(transform.position))
            {
                HUDMessages.Show("Un corista vigila de cerca las cadenas. Distráelo o derrótalo primero.");
                return;
            }

            GrantKey(s.Data, s);
            if (keyVisual != null) keyVisual.SetActive(false);
            AudioService.Play(Sfx.UISelect, transform.position);
            HUDMessages.ShowItem("Llave del Osario Profundo", "Se abren el postigo de retorno a las galerías y la verja sumergida de la fosa.", 5.5f);
        }

        public static void GrantKey(SaveData d, GameSession session = null)
        {
            if (d == null) return;
            d.AddKeyItem(ItemCatalog.DeepOssuaryKey);
            if (session != null)
            {
                session.SetFlag(KeyFlag);
                session.Save();
            }
            else if (!d.flags.Contains(KeyFlag))
            {
                d.flags.Add(KeyFlag);
            }
        }
    }
}
