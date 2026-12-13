using System.Collections.Generic;
using HollowFable.Core;

namespace HollowFable.Gear
{
    /// <summary>
    /// Recetas de mejora (V3.3 §08): +0→+1, +1→+2 y +2→+3 con materiales y Ecos. La transacción es atómica: se
    /// comprueba todo antes y se descuenta de una vez. La mejora no cambia peso, familia, requisitos ni arte.
    /// </summary>
    public static class Smithing
    {
        public const string Iron = "MAT_FUNERARY_IRON", LegacyIron = "HIERRO_FUNERARIO", Stone = "PIEDRA_RESONANTE", Core = "NUCLEO_CAMPANA";
        public const int MaxUpgrade = 3;

        public static string NormalizeId(string id) => id == LegacyIron ? Iron : id;

        public static string MaterialName(string id)
        {
            id = NormalizeId(id);
            if (id == Iron) return "Fragmento de hierro funerario";
            if (id == Stone) return "Piedra resonante";
            if (id == Core) return "Núcleo de campana";
            var def = ItemCatalog.Def(id);
            return def != null ? def.name : id;
        }

        /// <summary>Materiales y Ecos para pasar de <paramref name="from"/> a from+1.</summary>
        public static (string id, int count)[] Materials(int from)
        {
            switch (from)
            {
                case 0: return new[] { (Iron, 2) };
                case 1: return new[] { (Iron, 3), (Stone, 1) };
                case 2: return new[] { (Stone, 2), (Core, 1) };
                default: return new (string, int)[0];
            }
        }

        public static int Echoes(int from) => from == 0 ? 150 : from == 1 ? 300 : from == 2 ? 600 : 0;

        public static int Count(SaveData d, string id)
        {
            if (d == null || d.materials == null) return 0;
            string target = NormalizeId(id);
            int n = 0;
            foreach (var m in d.materials) if (NormalizeId(m) == target) n++;
            return n;
        }

        public static bool RemoveOne(SaveData d, string id)
        {
            if (d == null || d.materials == null) return false;
            string target = NormalizeId(id);
            for (int i = 0; i < d.materials.Count; i++)
            {
                if (NormalizeId(d.materials[i]) != target) continue;
                d.materials.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Motivo de bloqueo o null si la receta se puede pagar.</summary>
        public static string Blocker(SaveData d, WeaponInstance w)
        {
            if (w == null) return "No llevas arma en la mano derecha.";
            if (w.upgrade >= MaxUpgrade) return "Este arma ya está a +3.";
            foreach (var (id, count) in Materials(w.upgrade))
                if (Count(d, id) < count) return Loc.F("Faltan materiales: {0} {1}/{2}.", Loc.T(MaterialName(id)), Count(d, id), count);
            if (d.progression.echoes < Echoes(w.upgrade)) return Loc.F("Necesitas {0} ecos (tienes {1}).", Echoes(w.upgrade), d.progression.echoes);
            return null;
        }

        /// <summary>Paga la receta y sube la mejora; si algo falta no toca nada.</summary>
        public static bool TryUpgrade(SaveData d, WeaponInstance w)
        {
            if (Blocker(d, w) != null) return false;
            foreach (var (id, count) in Materials(w.upgrade))
                for (int i = 0; i < count; i++) RemoveOne(d, id);
            d.progression.echoes -= Echoes(w.upgrade);
            w.upgrade++;
            return true;
        }

        /// <summary>Entrega materiales como recompensa única por ID.</summary>
        public static bool GrantMaterials(SaveData d, string rewardId, string id, int count)
        {
            if (d == null || d.rewards.Contains(rewardId)) return false;
            d.rewards.Add(rewardId);
            string norm = NormalizeId(id);
            for (int i = 0; i < count; i++) d.materials.Add(norm);
            return true;
        }

        /// <summary>Texto de receta: «2 Hierro funerario (tienes 1) · 150 ecos».</summary>
        public static string Describe(SaveData d, int from)
        {
            var parts = new List<string>();
            foreach (var (id, count) in Materials(from))
                parts.Add(Loc.F("{0} {1} (tienes {2})", count, Loc.T(MaterialName(id)), Count(d, id)));
            parts.Add(Loc.F("{0} ecos", Echoes(from)));
            return string.Join(" · ", parts);
        }
    }
}
