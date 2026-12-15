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
    public sealed class CarillonVaultClaim : Interactable
    {
        public const string ClaimFlag = "Q1_CLAIM";
        public const string LogTitle = "P00-L03 · El oficio inconcluso";
        public const string LogText = "«La quinta cuerda nunca llegó a mancharse de cera.»";
        public GameObject relicVisual;

        bool Claimed => GameSession.Instance != null && GameSession.Instance.HasFlag(ClaimFlag);

        public override string Prompt => "Recoger ofrenda del carillón";

        void Start()
        {
            if (relicVisual != null) relicVisual.SetActive(!Claimed);
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && !Claimed && FableProgressionService.Flag("Q1_SOLVED");

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Claimed || !s.HasFlag("Q1_SOLVED")) return;
            Grant(s.Data);
            s.SetFlag(ClaimFlag);
            s.SetFlag(MarginBook.LogPrefix + LogTitle);
            s.Save();
            if (relicVisual != null) relicVisual.SetActive(false);
            AudioService.Play(Sfx.UISelect, transform.position);
            HUDMessages.ShowItem("Oficio del campanario", "Fragmento de hierro funerario ×2 · " + Loc.T(LogText), 6f);
        }

        public static bool Grant(SaveData d)
        {
            if (d == null || d.rewards.Contains(ClaimFlag)) return false;
            d.rewards.Add(ClaimFlag);
            if (!d.flags.Contains(ClaimFlag)) d.flags.Add(ClaimFlag);
            d.materials.Add(ItemCatalog.FuneraryIron);
            d.materials.Add(ItemCatalog.FuneraryIron);
            return true;
        }
    }
}
