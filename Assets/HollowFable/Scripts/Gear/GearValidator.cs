using System.Collections.Generic;
using HollowFable.Core;

namespace HollowFable.Gear
{
    public enum GearReason
    {
        MissingItem, InvalidHand, DuplicateInstance, UnsupportedGrip,
        StrengthTwoHand, StrengthOneHand, StrengthDual, OverCapacity, Busy,
    }

    public enum MobilityTier { Light, Medium, Heavy }

    /// <summary>Configuración propuesta: entradas de ranura (ver <see cref="GearSave"/>) y agarre.</summary>
    public struct GearProposal
    {
        public string right, left;
        public bool twoHand;
    }

    public sealed class GearEvaluation
    {
        public readonly List<GearReason> Reasons = new List<GearReason>();
        public bool IsValid => Reasons.Count == 0;
        public int RequiredStrength = 1;
        /// <summary>Peso del equipo activo (armadura incluida).</summary>
        public int Weight;
        /// <summary>Capacidad ×2, para comparar sin decimales: C = 30 + 1,5·(F−1).</summary>
        public int Capacity2;
        public float Capacity => Capacity2 * 0.5f;
        /// <summary>Solo para mostrar; los límites se comparan con enteros.</summary>
        public float Ratio => Capacity2 > 0 ? 2f * Weight / Capacity2 : 0f;
        public MobilityTier Tier;
        /// <summary>Motivo legible con el valor actual y el requerido; vacío si es válida.</summary>
        public string Message = "";
    }

    /// <summary>
    /// Validación pura del equipo (V3.3 §04, §05, §B). No modifica nada.
    /// 2H: la derecha cumple F2 y la izquierda queda guardada sin pesar. 1H: cada arma cumple F1; con dos armas
    /// ofensivas, Fuerza ≥ máx(F1d, F1i, techo(1,25·(F1d+F1i))). El escudo cumple su propio umbral y el hechizo no
    /// activa la doble empuñadura. La carga se compara en enteros: P ≤ C ⇔ 2P ≤ 2C.
    /// </summary>
    public static class GearValidator
    {
        public static GearEvaluation Evaluate(GearProposal p, int strength, GearSave inv, bool busy = false,
                                              int armorWeight = GearCatalog.ArmorWeight)
        {
            var ev = new GearEvaluation { Capacity2 = 60 + 3 * (strength - 1) };
            var msgs = new List<string>();
            if (busy) Fail(ev, msgs, GearReason.Busy, Loc.T("Ahora no se puede cambiar de equipo."));

            var r = Resolve(p.right, inv, ev, msgs);
            var l = p.twoHand ? default((GearDefinition def, string guid)) : Resolve(p.left, inv, ev, msgs);
            var right = r.def;
            var left = l.def;

            if (right != null && right.kind != GearKind.Weapon) Fail(ev, msgs, GearReason.InvalidHand, Loc.F("{0} solo va en la mano izquierda.", Loc.T(right.name)));
            if (r.guid != null && r.guid == l.guid) Fail(ev, msgs, GearReason.DuplicateInstance, Loc.T("La misma arma no puede ocupar las dos manos."));

            int weight = armorWeight;
            bool rightWeapon = right != null && right.kind == GearKind.Weapon;
            if (p.twoHand)
            {
                if (rightWeapon)
                {
                    if (!GearCatalog.Family(right.familyId).twoHand) Fail(ev, msgs, GearReason.UnsupportedGrip, Loc.F("{0} no admite dos manos.", Loc.T(right.name)));
                    Need(ev, msgs, strength, GearCatalog.F2(right), GearReason.StrengthTwoHand, Loc.F("{0} a dos manos", Loc.T(right.name)));
                    weight += right.weight;
                }
            }
            else
            {
                bool leftWeapon = left != null && left.kind == GearKind.Weapon;
                if (rightWeapon)
                {
                    if (!GearCatalog.Family(right.familyId).oneHand) Fail(ev, msgs, GearReason.UnsupportedGrip, Loc.F("{0} no admite una mano.", Loc.T(right.name)));
                    Need(ev, msgs, strength, GearCatalog.F1(right), GearReason.StrengthOneHand, Loc.F("{0} a una mano", Loc.T(right.name)));
                    weight += right.weight;
                }
                if (left != null)
                {
                    weight += left.weight;
                    if (leftWeapon)
                    {
                        if (!GearCatalog.Family(left.familyId).oneHand) Fail(ev, msgs, GearReason.UnsupportedGrip, Loc.F("{0} no admite una mano.", Loc.T(left.name)));
                        Need(ev, msgs, strength, GearCatalog.F1(left), GearReason.StrengthOneHand, Loc.F("{0} a una mano", Loc.T(left.name)));
                    }
                    else if (left.kind == GearKind.Shield) Need(ev, msgs, strength, left.requirement, GearReason.StrengthOneHand, Loc.T(left.name));
                }
                if (rightWeapon && leftWeapon)
                {
                    if (!GearCatalog.Family(right.familyId).dual || !GearCatalog.Family(left.familyId).dual)
                        Fail(ev, msgs, GearReason.UnsupportedGrip, Loc.T("Esta pareja no admite doble empuñadura."));
                    Need(ev, msgs, strength, DualRequirement(GearCatalog.F1(right), GearCatalog.F1(left)), GearReason.StrengthDual, Loc.T("Dos armas"));
                }
            }

            ev.Weight = weight;
            if (2 * weight > ev.Capacity2) Fail(ev, msgs, GearReason.OverCapacity, Loc.F("Carga {0} / {1}: demasiado peso.", weight, ev.Capacity.ToString("0.#")));
            ev.Tier = 4 * weight <= ev.Capacity2 ? MobilityTier.Light : 8 * weight <= 3 * ev.Capacity2 ? MobilityTier.Medium : MobilityTier.Heavy;
            ev.Message = string.Join(" ", msgs);
            return ev;
        }

        /// <summary>máx(F1d, F1i, techo(1,25·(F1d+F1i))) en enteros.</summary>
        public static int DualRequirement(int f1Right, int f1Left)
        {
            int pair = (5 * (f1Right + f1Left) + 3) / 4;
            return System.Math.Max(System.Math.Max(f1Right, f1Left), pair);
        }

        static (GearDefinition def, string guid) Resolve(string entry, GearSave inv, GearEvaluation ev, List<string> msgs)
        {
            if (string.IsNullOrEmpty(entry) || entry == GearSave.Empty) return (null, null);
            var w = inv.Weapon(entry);
            if (w != null)
            {
                var d = GearCatalog.Def(w.defId);
                if (d != null) return (d, w.guid);
            }
            else if (inv.items.Contains(entry) && GearCatalog.Def(entry) != null) return (GearCatalog.Def(entry), null);
            Fail(ev, msgs, GearReason.MissingItem, Loc.T("Ese objeto ya no está en el inventario."));
            return (null, null);
        }

        static void Need(GearEvaluation ev, List<string> msgs, int strength, int required, GearReason reason, string what)
        {
            if (required > ev.RequiredStrength) ev.RequiredStrength = required;
            if (strength < required) Fail(ev, msgs, reason, Loc.F("{0}: requiere Fuerza {1} (tienes {2}).", what, required, strength));
        }

        static void Fail(GearEvaluation ev, List<string> msgs, GearReason reason, string msg)
        {
            if (!ev.Reasons.Contains(reason)) ev.Reasons.Add(reason);
            msgs.Add(msg);
        }
    }
}
