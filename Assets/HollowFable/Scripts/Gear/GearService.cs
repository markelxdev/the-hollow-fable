using System;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Gear
{
    /// <summary>
    /// Cambios de equipo atómicos (V3.3 §04, §B): se forma la propuesta completa, se valida y solo entonces se
    /// compromete de una vez. Si falla no cambia nada y <see cref="Notice"/> explica el motivo.
    /// Las operaciones reciben el <see cref="GearSave"/> para poder probarse sin escena.
    /// </summary>
    public static class GearService
    {
        /// <summary>Se emite una vez por cambio comprometido.</summary>
        public static event Action Changed;
        /// <summary>Último aviso o motivo de rechazo (para el HUD de las fases siguientes).</summary>
        public static string Notice { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            Notice = "";
            GameSession.FlagSet -= OnFlagSet;
            GameSession.FlagSet += OnFlagSet;
        }

        /// <summary>Equipo de la partida en curso.</summary>
        public static GearSave Current => GameSession.Instance != null ? GameSession.Instance.Data.gear : null;
        /// <summary>Valor del atributo Fuerza (empieza en 1).</summary>
        public static int Strength => GameSession.Instance != null ? 1 + GameSession.Instance.Data.progression.strengthRank : 1;

        public static GearProposal Proposal(GearSave g) => new GearProposal { right = g.RightEntry, left = g.LeftEntry, twoHand = g.twoHand };
        public static GearEvaluation Evaluate(GearSave g, int strength) => GearValidator.Evaluate(Proposal(g), strength, g);

        /// <summary>Cruceta arriba: alterna una y dos manos del arma derecha.</summary>
        public static bool ToggleGrip(GearSave g, int strength, bool busy = false)
        {
            var p = Proposal(g);
            p.twoHand = !g.twoHand;
            var ev = GearValidator.Evaluate(p, strength, g, busy);
            if (!ev.IsValid) return Reject(ev.Message);
            return Commit(g, g.rightIndex, g.leftIndex, p.twoHand, p.twoHand ? "Dos manos: la izquierda queda guardada." : "Una mano.");
        }

        /// <summary>Cruceta derecha: siguiente entrada válida de la mano derecha en el agarre actual.</summary>
        public static bool CycleRight(GearSave g, int strength, bool busy = false)
        {
            if (busy) return Reject("Ahora no se puede cambiar de equipo.");
            int n = g.right.Count;
            for (int k = 1; k < n; k++) // la entrada actual no cuenta: sin candidatos no cambia nada
            {
                int idx = (g.rightIndex + k) % n;
                string e = g.right[idx];
                if (e == GearSave.Unassigned) continue;
                var p = new GearProposal { right = e, left = g.LeftEntry, twoHand = g.twoHand };

                if (e == GearSave.Empty && g.twoHand)
                {
                    // Vaciar la derecha en dos manos: se recupera la izquierda solo si su configuración es válida.
                    p.twoHand = false;
                    if (GearValidator.Evaluate(p, strength, g).IsValid) return Commit(g, idx, g.leftIndex, false, "Mano derecha vacía.");
                    return Commit(g, idx, g.leftIndex, true, "Mano derecha vacía; la izquierda sigue guardada.");
                }
                if (GearValidator.Evaluate(p, strength, g).IsValid) return Commit(g, idx, g.leftIndex, g.twoHand, "");

                // El otro agarre solo si la configuración final completa es válida, y con aviso.
                p.twoHand = !g.twoHand;
                if (GearValidator.Evaluate(p, strength, g).IsValid)
                    return Commit(g, idx, g.leftIndex, p.twoHand, p.twoHand ? "Solo se puede usar a dos manos: la izquierda queda guardada." : "Esta arma no admite dos manos: pasa a una mano.");
            }
            return Reject("Ninguna otra entrada de la mano derecha se puede usar ahora.");
        }

        /// <summary>Cruceta izquierda: solo con la izquierda libre (en dos manos no cambia nada).</summary>
        public static bool CycleLeft(GearSave g, int strength, bool busy = false)
        {
            if (busy) return Reject("Ahora no se puede cambiar de equipo.");
            if (g.twoHand) return Reject("Con el arma a dos manos, la izquierda está guardada.");
            int n = g.left.Count;
            for (int k = 1; k < n; k++)
            {
                int idx = (g.leftIndex + k) % n;
                string e = g.left[idx];
                if (e == GearSave.Unassigned) continue;
                var p = new GearProposal { right = g.RightEntry, left = e, twoHand = false };
                if (GearValidator.Evaluate(p, strength, g).IsValid) return Commit(g, g.rightIndex, idx, false, "");
            }
            return Reject("Ninguna otra entrada de la mano izquierda se puede usar ahora.");
        }

        /// <summary>
        /// Asignar una ranura (en pausa). Se admiten objetos bloqueados en ranuras inactivas; en la ranura activa
        /// la configuración resultante tiene que ser válida o no cambia nada.
        /// </summary>
        public static bool AssignSlot(GearSave g, int strength, bool rightHand, int slot, string entry)
        {
            var slots = rightHand ? g.right : g.left;
            if (slot < 0 || slot >= slots.Count) return Reject("Ranura inexistente.");
            bool active = slot == (rightHand ? g.rightIndex : g.leftIndex) && (rightHand || !g.twoHand);
            if (active)
            {
                var p = Proposal(g);
                if (rightHand) p.right = entry; else p.left = entry;
                var ev = GearValidator.Evaluate(p, strength, g);
                if (!ev.IsValid) return Reject(ev.Message);
            }
            slots[slot] = entry;
            Notice = "";
            Changed?.Invoke();
            return true;
        }

        static bool Commit(GearSave g, int right, int left, bool twoHand, string notice)
        {
            g.rightIndex = right;
            g.leftIndex = left;
            g.twoHand = twoHand;
            Notice = notice;
            Changed?.Invoke();
            return true;
        }

        static bool Reject(string why)
        {
            Notice = why;
            return false;
        }

        /// <summary>El escudo de C01 pasa a ser un objeto: se guarda en la primera ranura izquierda libre.</summary>
        static void OnFlagSet(string id)
        {
            if (id == "C_SHIELD" && Current != null) GrantShield(Current);
        }

        /// <summary>
        /// Al cargar (V3.3 §E): si el equipo guardado no es válido con la Fuerza actual, busca la configuración legal más
        /// cercana sin tocar inventario ni ranuras: primero el mismo arma a dos manos, luego otras combinaciones de
        /// ranuras y agarre. Si nada vale, deja las manos activas vacías (las armas siguen en el inventario). Avisa.
        /// </summary>
        public static bool Repair(GearSave g, int strength)
        {
            if (g == null || Evaluate(g, strength).IsValid) return false;
            int r0 = g.rightIndex, l0 = g.leftIndex;
            bool t0 = g.twoHand;
            g.twoHand = true;
            if (Evaluate(g, strength).IsValid) { Notice = "El equipo guardado pasa a dos manos: no cumple el requisito a una."; return true; }
            for (int r = 0; r < 3; r++)
                for (int l = 0; l < 3; l++)
                    foreach (bool two in new[] { false, true })
                    {
                        g.rightIndex = (r0 + r) % 3; g.leftIndex = (l0 + l) % 3; g.twoHand = two;
                        if (Evaluate(g, strength).IsValid) { Notice = "El equipo guardado no era válido: se ha equipado otra configuración."; return true; }
                    }
            g.rightIndex = r0; g.leftIndex = l0; g.twoHand = false;
            g.right[r0] = GearSave.Empty;
            g.left[l0] = GearSave.Empty;
            Notice = "El equipo guardado no era válido: las armas siguen en el inventario.";
            return true;
        }

        /// <summary>Avisa de un cambio hecho fuera de las operaciones de cruceta (p. ej. una mejora en la herrería).</summary>
        public static void NotifyChanged() => Changed?.Invoke();

        public const float UpgradeStep = 0.15f;
        /// <summary>Factor de los ataques desarmados (sin arma derecha): 24 × 0,25 = 6 ligero; pesado usa UnarmedWeaponData (6 / 10).</summary>
        public const float Unarmed = 0.25f;

        /// <summary>
        /// Factor de daño del arma derecha activa (V3.3 §08): base del arma relativa a la espada inicial, con la que
        /// está calibrado el moveset, × (1 + 0,15 × mejora). Sin arma derecha devuelve <see cref="Unarmed"/>.
        /// </summary>
        public static float WeaponFactor(GearSave g)
        {
            var w = g != null ? g.Weapon(g.RightEntry) : null;
            var d = w != null ? GearCatalog.Def(w.defId) : null;
            if (d == null || d.kind != GearKind.Weapon) return Unarmed;
            return d.baseDamage / (float)GearCatalog.Def(GearCatalog.StarterSword).baseDamage * (1f + UpgradeStep * w.upgrade);
        }

        /// <summary>Arma derecha equipada actualmente, o null si está desarmado.</summary>
        public static GearDefinition ActiveRightWeaponDef(GearSave g)
        {
            var w = g != null ? g.Weapon(g.RightEntry) : null;
            var d = w != null ? GearCatalog.Def(w.defId) : null;
            return d != null && d.kind == GearKind.Weapon ? d : null;
        }

        /// <summary>Objeto o arma de la mano izquierda activa (null si está a dos manos o vacía).</summary>
        public static GearDefinition ActiveLeftDef(GearSave g)
        {
            if (g == null || g.twoHand) return null;
            string le = g.LeftEntry;
            if (string.IsNullOrEmpty(le) || le == GearSave.Empty) return null;
            var w = g.Weapon(le);
            if (w != null) return GearCatalog.Def(w.defId);
            return g.items.Contains(le) ? GearCatalog.Def(le) : null;
        }

        /// <summary>Clase de carga del equipo activo (ligera sin partida).</summary>
        public static MobilityTier Tier(GearSave g, int strength) => g == null ? MobilityTier.Light : Evaluate(g, strength).Tier;

        public static void GrantShield(GearSave g)
        {
            if (g.items.Contains(GearCatalog.Shield) || g.items.Contains(GearCatalog.LegacyShield)) return;
            g.AddItem(GearCatalog.Shield);
            int free = g.left.IndexOf(GearSave.Unassigned);
            if (free >= 0) g.left[free] = GearCatalog.Shield;
            Changed?.Invoke();
        }
    }
}
