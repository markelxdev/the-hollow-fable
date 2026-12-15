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
    public sealed class ChapelJumpSecret : Interactable
    {
        public string rewardFlag;
        public int echoReward;
        public string title = "Hallazgo";
        [TextArea] public string message;
        public GameObject visualToken;

        bool Claimed => !string.IsNullOrEmpty(rewardFlag) && FableProgressionService.Flag(rewardFlag);

        public override string Prompt => echoReward > 0 ? "Recoger ofrenda oculta" : "Leer inscripción";

        void Start()
        {
            if (visualToken != null && echoReward > 0) visualToken.SetActive(!Claimed);
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && (echoReward <= 0 || !Claimed);

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (echoReward > 0)
            {
                if (Claimed) return;
                if (!s.Data.rewards.Contains(rewardFlag))
                {
                    s.Data.rewards.Add(rewardFlag);
                    s.AddEchoes(echoReward);
                }
                s.SetFlag(rewardFlag);
                s.Save();
                if (visualToken != null) visualToken.SetActive(false);
                AudioService.Play(Sfx.UISelect, transform.position);
                HUDMessages.ShowItem(title, "+" + echoReward + " Ecos", 4.5f);
            }
            else
            {
                if (!string.IsNullOrEmpty(rewardFlag) && !s.HasFlag(rewardFlag))
                {
                    s.SetFlag(rewardFlag);
                    s.SetFlag(MarginBook.LogPrefix + title);
                    s.Save();
                }
                HUDMessages.ShowItem(title, message, 6f);
            }
        }
    }
}
