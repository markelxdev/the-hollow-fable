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
    public sealed class CarillonBell : Interactable
    {
        public string bellCode = "A"; // A, B, C, D
        public int notches = 1;       // A=1, B=2, C=3, D=4
        public Transform bellMesh;

        float _swing;
        Quaternion _rest = Quaternion.identity;

        public override string Prompt => "Tañer campana (" + notches + (notches == 1 ? " muesca)" : " muescas)");

        void Start()
        {
            if (bellMesh != null) _rest = bellMesh.localRotation;
        }

        void Update()
        {
            if (bellMesh == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.45f);
            bellMesh.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 8f) * 18f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            _swing = 1f;
            float pitch = bellCode == "A" ? 0.74f : bellCode == "B" ? 0.98f : bellCode == "C" ? 1.14f : 1.32f;
            AudioService.Play(Sfx.Bell, transform.position, pitch);

            if (!s.HasFlag(CarillonOrgan.HeardFlag))
            {
                HUDMessages.Show("La campana responde sola. Abajo, en la biblioteca alta, un órgano guarda la pauta.");
                return;
            }
            if (s.HasFlag("Q1_SOLVED"))
            {
                HUDMessages.Show("El carillón ya completó su frase. La bóveda colgante permanece abierta.");
                return;
            }

            int step = CarillonOrgan.AdvanceSequence(s.Data, bellCode);
            s.Save();

            if (step >= 4)
            {
                AudioService.Play(Sfx.Gate, transform.position);
                HUDMessages.ShowItem("Carillón completado", "Al este del campanario, la reja de la Bóveda Colgante se alza.", 5f);
            }
            else if (step > 0)
            {
                HUDMessages.Show("El bronce sostiene la cadencia (" + step + "/4).");
            }
            else
            {
                HUDMessages.Show("La resonancia se quiebra. La pauta vuelve a empezar.");
            }
        }
    }
}
