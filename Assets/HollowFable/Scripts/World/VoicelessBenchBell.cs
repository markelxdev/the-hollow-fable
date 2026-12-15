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
    public sealed class VoicelessBenchBell : Interactable
    {
        public const string LogTitle = "Un momento más";
        public const string LogText = "«Le bastó una campana tan pequeña que sólo se oyó en su banco.»";

        public WaitingPilgrimNpc pilgrim;
        public Transform bellMesh;

        float _swing;
        Quaternion _rest = Quaternion.identity;

        bool Rested => FableProgressionService.Flag(WaitingPilgrimNpc.RestFlag);
        bool HasClapper => FableProgressionService.Flag(WaitingPilgrimNpc.ClapperFlag);

        public override string Prompt => Rested
            ? "Examinar hábito doblado"
            : HasClapper ? "Colocar badajo y tocar campanilla" : "Examinar campanilla sin voz";

        void Start()
        {
            if (bellMesh != null) _rest = bellMesh.localRotation;
            if (pilgrim != null) pilgrim.SyncState();
        }

        void Update()
        {
            if (bellMesh == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            bellMesh.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 10f) * 20f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;

            if (Rested)
            {
                HUDMessages.ShowItem(LogTitle, LogText, 5.5f);
                return;
            }
            if (!HasClapper)
            {
                HUDMessages.Show("La campanilla del banco no tiene badajo. Solo mueve el aire húmedo del claustro.");
                return;
            }

            _swing = 1f;
            AudioService.Play(Sfx.Bell, transform.position, 1.45f);
            Complete(s.Data, s);
            if (pilgrim != null) pilgrim.SyncState();
            HUDMessages.ShowItem("Despedida en el claustro", "Fragmento de hierro funerario ×1 · Gesto · Esperar · " + Loc.T(LogText), 6f);
        }

        public static bool Complete(SaveData d, GameSession session = null)
        {
            if (d == null || !d.flags.Contains(WaitingPilgrimNpc.ClapperFlag)) return false;
            if (d.rewards.Contains(WaitingPilgrimNpc.RestFlag)) return false;
            d.rewards.Add(WaitingPilgrimNpc.RestFlag);
            d.materials.Add(ItemCatalog.FuneraryIron);
            d.AddKeyItem(ItemCatalog.WaitGesture);
            string logFlag = MarginBook.LogPrefix + LogTitle;
            if (!d.flags.Contains(logFlag)) d.flags.Add(logFlag);
            if (session != null)
            {
                session.SetFlag(WaitingPilgrimNpc.RestFlag);
                session.Save();
            }
            else if (!d.flags.Contains(WaitingPilgrimNpc.RestFlag))
            {
                d.flags.Add(WaitingPilgrimNpc.RestFlag);
            }
            return true;
        }
    }
}
