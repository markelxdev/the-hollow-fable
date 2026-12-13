namespace HollowFable.Gear
{
    public enum SpecialKind { None, Spell, Art, Synergy }

    public struct SpecialAction
    {
        public SpecialKind kind;
        public string id, name;
        public int manaCost;
        public static readonly SpecialAction None = new SpecialAction { kind = SpecialKind.None };
    }

    /// <summary>
    /// Qué hace L2 con el equipo actual (V3.3 §06, §C), en este orden: configuración válida → arte del arma a dos
    /// manos → arma derecha + hechizo izquierdo → pareja con sinergia explícita → nada. Sin acción de respaldo:
    /// un escudo, una pareja sin sinergia o un hechizo sin arma derecha no hacen nada.
    /// </summary>
    public static class SpecialResolver
    {
        public const string CrossCut = "CORTE_CRUZADO";

        // Parejas ordenadas (familia derecha, familia izquierda).
        static readonly (string right, string left, string id, string name, int cost)[] Synergies =
        {
            ("CORTA", "DAGA", CrossCut, "Corte Cruzado", 18),
            ("FINA", "DAGA", CrossCut, "Corte Cruzado", 18),
            ("LARGA", "DAGA", CrossCut, "Corte Cruzado", 18),
        };

        public static (string name, int cost) Art(string artId)
        {
            switch (artId)
            {
                case "TAJO_DEL_UMBRAL": return ("Tajo del Umbral", 24);
                case "TAJO_DESPEDIDA": return ("Tajo de despedida", 16);
                case "PASO_HENDIDO": return ("Paso Hendido", 15);
                default: return (null, 0);
            }
        }

        public static SpecialAction Resolve(GearSave g, int strength)
        {
            if (g == null || !GearService.Evaluate(g, strength).IsValid) return SpecialAction.None;
            var rw = g.Weapon(g.RightEntry);
            var right = rw != null ? GearCatalog.Def(rw.defId) : null;
            if (right == null) return SpecialAction.None; // sin arma derecha L2 no hace nada

            if (g.twoHand)
            {
                var art = Art(right.artId);
                return art.name != null
                    ? new SpecialAction { kind = SpecialKind.Art, id = right.artId, name = art.name, manaCost = art.cost }
                    : SpecialAction.None;
            }

            string leftEntry = g.LeftEntry;
            var lw = g.Weapon(leftEntry);
            var left = lw != null ? GearCatalog.Def(lw.defId) : g.items.Contains(leftEntry) ? GearCatalog.Def(leftEntry) : null;
            if (left == null) return SpecialAction.None;
            if (left.kind == GearKind.Spell)
                return new SpecialAction { kind = SpecialKind.Spell, id = left.id, name = left.name, manaCost = left.manaCost };
            if (left.kind == GearKind.Weapon)
                foreach (var s in Synergies)
                    if (s.right == right.familyId && s.left == left.familyId)
                        return new SpecialAction { kind = SpecialKind.Synergy, id = s.id, name = s.name, manaCost = s.cost };
            return SpecialAction.None;
        }
    }
}
