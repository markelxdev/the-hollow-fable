using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.Gear;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Pausa → Equipo (V3.3 §08): tres ranuras por mano y el agarre. Cada candidato muestra familia, peso, F2/F1 y,
    /// si no se puede activar, el motivo. Asignar a una ranura inactiva se permite aunque el objeto esté bloqueado;
    /// activarlo no (lo decide <see cref="GearService.AssignSlot"/>). Usa el panel de elección común.
    /// shortcut: sin reordenar consumibles ni comparador lado a lado; añadirlo si el inventario crece.
    /// </summary>
    public static class GearMenu
    {
        public static void Open(int selected = 0)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var g = s.Data.gear;
            int f = GearService.Strength;
            var opts = new List<string>();
            for (int i = 0; i < 3; i++) opts.Add(Loc.F("Derecha {0}: {1}", i + 1, Entry(g, g.right[i])) + (i == g.rightIndex ? " ←" : ""));
            for (int i = 0; i < 3; i++) opts.Add(Loc.F("Izquierda {0}: {1}", i + 1, Entry(g, g.left[i])) + (i == g.leftIndex ? " ←" : ""));
            opts.Add(Loc.F("Agarre: {0}", Loc.T(g.twoHand ? "dos manos" : "una mano")));
            opts.Add("Cerrar");
            ChoiceMenu.Open("Equipo", Summary(g, f), opts.ToArray(), pick =>
            {
                if (pick < 0 || pick == 7) return;
                if (pick < 6) { OpenSlot(pick < 3, pick % 3, pick); return; }
                if (!GearService.ToggleGrip(g, f)) HUDMessages.Show(Loc.T(GearService.Notice), 3f);
                Open(6);
            }, selected);
        }

        /// <summary>Carga, clase, Fuerza y acción de L2 del equipo activo.</summary>
        public static string Summary(GearSave g, int strength)
        {
            var ev = GearService.Evaluate(g, strength);
            var sp = SpecialResolver.Resolve(g, strength);
            string l2 = sp.kind == SpecialKind.None ? Loc.T("nada") : Loc.F("{0} ({1} maná)", Loc.T(sp.name), sp.manaCost);
            return Loc.F("Fuerza {0} · carga {1} / {2} ({3} %) · {4}", strength, ev.Weight, ev.Capacity.ToString("0.#"),
                       Mathf.RoundToInt(ev.Ratio * 100f), TierName(ev.Tier))
                   + "\n" + Loc.F("L2: {0}", l2)
                   + (ev.IsValid ? "" : "\n" + ev.Message);
        }

        public static string TierName(MobilityTier t) => Loc.T(t == MobilityTier.Light ? "ligera" : t == MobilityTier.Medium ? "media" : "pesada");

        static string Entry(GearSave g, string entry)
        {
            if (entry == GearSave.Unassigned) return Loc.T("sin asignar");
            if (entry == GearSave.Empty) return Loc.T("vacía");
            var w = g.Weapon(entry);
            var d = GearCatalog.Def(w != null ? w.defId : entry);
            if (d == null) return "?";
            return Loc.T(d.name) + (w != null && w.upgrade > 0 ? " +" + w.upgrade : "");
        }

        static void OpenSlot(bool right, int slot, int back)
        {
            var s = GameSession.Instance;
            var g = s.Data.gear;
            int f = GearService.Strength;
            var entries = new List<string> { GearSave.Empty };
            foreach (var w in g.weapons) entries.Add(w.guid);
            if (!right) foreach (var it in g.items) entries.Add(it);
            var opts = new List<string>();
            foreach (var e in entries) opts.Add(Describe(g, f, right, slot, e));
            opts.Add("Volver");
            ChoiceMenu.Open(right ? "Mano derecha" : "Mano izquierda", Summary(g, f), opts.ToArray(), pick =>
            {
                if (pick >= 0 && pick < entries.Count && !GearService.AssignSlot(g, f, right, slot, entries[pick]))
                    HUDMessages.Show(Loc.T(GearService.Notice), 3f);
                Open(back);
            });
        }

        /// <summary>«Estoque gastado · espada fina · peso 6 · F2 6 / F1 10 · requiere Fuerza 10 (tienes 1).»</summary>
        static string Describe(GearSave g, int f, bool right, int slot, string entry)
        {
            string label = Entry(g, entry);
            var w = g.Weapon(entry);
            var d = GearCatalog.Def(w != null ? w.defId : entry);
            if (d != null && d.kind == GearKind.Weapon)
                label += Loc.F(" · {0} · peso {1} · F2 {2} / F1 {3}", Loc.T(GearCatalog.Family(d.familyId).name), d.weight, GearCatalog.F2(d), GearCatalog.F1(d));
            else if (d != null && d.weight > 0) label += Loc.F(" · peso {0}", d.weight);
            // Motivo de bloqueo si se activara en esa ranura.
            var p = GearService.Proposal(g);
            if (right) p.right = entry; else p.left = entry;
            var ev = GearValidator.Evaluate(p, f, g);
            return ev.IsValid ? label : label + " · " + ev.Message;
        }
    }
}
