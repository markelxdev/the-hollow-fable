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
    public sealed class CarillonOrgan : Interactable
    {
        public const string HeardFlag = "Q1_HEARD";
        public static readonly string[] TargetSequence = { "B", "D", "A", "C" };
        public static readonly string[] StepFlags = { "Q1_STEP1", "Q1_STEP2", "Q1_STEP3", "Q1_SOLVED" };

        bool _playing;

        public override string Prompt => "Tocar órgano del coro";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !_playing;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            s.SetFlag(HeardFlag);
            s.Save();
            if (Application.isPlaying)
                StartCoroutine(PlayPhraseRoutine());
            else
                HUDMessages.ShowItem("Pauta del órgano", "Dos muescas · cuatro muescas · una muesca · tres muescas (Sol · Mi · Do grave · Do alto).", 5f);
        }

        IEnumerator PlayPhraseRoutine()
        {
            _playing = true;
            var notes = new (string label, float pitch)[]
            {
                ("Pulso I · Sol (2 muescas)", 0.98f),
                ("Pulso II · Mi agudo (4 muescas)", 1.32f),
                ("Pulso III · Do grave (1 muesca)", 0.74f),
                ("Pulso IV · Do alto (3 muescas)", 1.14f),
            };
            foreach (var (label, pitch) in notes)
            {
                AudioService.Play(Sfx.Bell, transform.position, pitch);
                HUDMessages.Show(label, 0.85f);
                yield return new WaitForSecondsRealtime(0.70f);
            }
            HUDMessages.ShowItem("Pauta del órgano", "Dos muescas · cuatro muescas · una muesca · tres muescas.", 4.5f);
            _playing = false;
        }

        /// <summary>Evalúa el prefijo válido de Q1 al tocar una campana A/B/C/D y persiste al instante.</summary>
        public static int AdvanceSequence(SaveData d, string bellCode)
        {
            if (d == null || !d.flags.Contains(HeardFlag)) return -1;
            if (d.flags.Contains("Q1_SOLVED")) return 4;

            int currentStep = d.flags.Contains("Q1_STEP3") ? 3
                            : d.flags.Contains("Q1_STEP2") ? 2
                            : d.flags.Contains("Q1_STEP1") ? 1
                            : 0;

            int nextStep;
            if (TargetSequence[currentStep] == bellCode)
            {
                nextStep = currentStep + 1;
            }
            else
            {
                // Un fallo vuelve al prefijo válido más largo (si pulsó 'B', equivale a prefijo de longitud 1; si no, 0)
                nextStep = bellCode == TargetSequence[0] ? 1 : 0;
            }

            d.flags.Remove("Q1_STEP1");
            d.flags.Remove("Q1_STEP2");
            d.flags.Remove("Q1_STEP3");
            if (nextStep >= 1) d.flags.Add("Q1_STEP1");
            if (nextStep >= 2) d.flags.Add("Q1_STEP2");
            if (nextStep >= 3) d.flags.Add("Q1_STEP3");
            if (nextStep >= 4 && !d.flags.Contains("Q1_SOLVED")) d.flags.Add("Q1_SOLVED");
            return nextStep;
        }
    }
}
