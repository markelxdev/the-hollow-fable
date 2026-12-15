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
    public sealed class NinthSlabClaim : Interactable
    {
        public const string ClaimFlag = "Q3_CLAIM";
        public Transform slabLid;

        bool Claimed => FableProgressionService.Flag(ClaimFlag);

        public override string Prompt => "Desplazar la novena losa sin nombre";

        void Start() => SyncVisual();

        void SyncVisual()
        {
            if (slabLid != null && Claimed)
                slabLid.localPosition = new Vector3(0.42f, 0f, -0.55f);
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && !Claimed && FableProgressionService.Flag(OssuaryKeyPedestal.KeyFlag);

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null || Claimed || !s.HasFlag(OssuaryKeyPedestal.KeyFlag)) return;
            Grant(s.Data, s);
            SyncVisual();
            AudioService.Play(Sfx.Gate, transform.position);
            HUDMessages.ShowItem("Novena losa sin nombre", "Fragmento calcificado ×2 · +180 Ecos", 5.5f);
        }

        public static bool Grant(SaveData d, GameSession session = null)
        {
            if (d == null || !d.flags.Contains(OssuaryKeyPedestal.KeyFlag)) return false;
            if (d.rewards.Contains(ClaimFlag)) return false;
            d.rewards.Add(ClaimFlag);
            d.materials.Add(ItemCatalog.CalcifiedFragment);
            d.materials.Add(ItemCatalog.CalcifiedFragment);
            if (session != null)
            {
                session.AddEchoes(180);
                session.SetFlag(ClaimFlag);
                session.Save();
            }
            else
            {
                d.progression.echoes += 180;
                if (!d.flags.Contains(ClaimFlag)) d.flags.Add(ClaimFlag);
            }
            return true;
        }
    }
}
