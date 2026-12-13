using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Pausa → Habilidades (V3.3 §08): los doce nodos con su coste en Fragmentos de Fábula. Comprar pide confirmación
    /// y solo se permite fuera de combate y en suelo firme.
    /// </summary>
    public static class SkillMenu
    {
        public const float SafeRadius = 12f;

        public static void Open(int selected = 0)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var d = s.Data;
            var opts = new string[SkillTree.Nodes.Length + 1];
            for (int i = 0; i < SkillTree.Nodes.Length; i++)
            {
                var n = SkillTree.Nodes[i];
                string state = SkillTree.Has(d, n.id) ? Loc.T("aprendida") : Loc.F("{0} FF", n.cost);
                opts[i] = Loc.T(n.branch) + " · " + Loc.T(n.name) + " · " + state;
            }
            opts[opts.Length - 1] = "Cerrar";
            ChoiceMenu.Open("Habilidades", Loc.F("Fragmentos de Fábula: {0}", d.fableShards), opts, pick =>
            {
                if (pick < 0 || pick >= SkillTree.Nodes.Length) return;
                Confirm(SkillTree.Nodes[pick], pick);
            }, selected);
        }

        static void Confirm(SkillNode n, int back)
        {
            var s = GameSession.Instance;
            string why = SkillTree.Blocker(s.Data, n.id, IsSafe());
            string body = Loc.T(n.effect) + ". " + Loc.F("Cuesta {0} FF (tienes {1}).", n.cost, s.Data.fableShards)
                          + (why != null ? "\n" + Loc.T(why) : "");
            var opts = why == null ? new[] { "Aprender", "Volver" } : new[] { "Volver" };
            ChoiceMenu.Open(n.name, body, opts, pick =>
            {
                if (why == null && pick == 0 && SkillTree.TryBuy(s.Data, n.id, IsSafe()))
                {
                    s.Save();
                    AudioService.Play(Sfx.Shrine);
                    HUDMessages.ShowItem(n.name, n.effect);
                    return;
                }
                Open(back);
            });
        }

        /// <summary>Fuera de combate y en suelo firme: sin jefe activo ni enemigos vivos cerca.</summary>
        public static bool IsSafe()
        {
            var p = PlayerController.Instance;
            if (p == null || !p.Motor.Grounded || !(p.Machine.Current is LocomotionState) || BossEncounter.Engaged != null) return false;
            foreach (var e in Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                var d = e.GetComponent<Damageable>();
                if (d != null && !d.IsDead && (e.transform.position - p.transform.position).sqrMagnitude < SafeRadius * SafeRadius) return false;
            }
            return true;
        }
    }
}
