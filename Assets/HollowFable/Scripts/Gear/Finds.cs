using System.Collections.Generic;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Gear
{
    /// <summary>
    /// Hallazgos de P00 y P01 (V3.3 §09): cada bandera de mundo (reliquia recogida, élite vencido, cofre) entrega una
    /// vez sus armas, objetos, materiales y Fragmentos de Fábula. La entrega es única por ID de recompensa (la propia
    /// bandera), también al migrar partidas que ya tenían la bandera.
    /// </summary>
    public static class Finds
    {
        public sealed class Find
        {
            public string flag;
            public string[] weapons = new string[0], items = new string[0];
            public (string id, int count)[] materials = new (string, int)[0];
            public int shards;
        }

        // FF del capítulo: hallazgo P00 (élite de C05) +1, hallazgo P01 (cofre de V04) +1, desafío opcional (nido de
        // la serpiente) +1; Sacristán +1 y Rey +2 los da BossEncounter. Total 6.
        public static readonly Find[] All =
        {
            new Find { flag = "C_ELITE_DEFEATED", shards = 1, materials = new[] { (Smithing.Iron, 2) } },
            new Find { flag = "F_P00_IRON", materials = new[] { (Smithing.Iron, 3) } },
            new Find { flag = "F_P00_FLAME", items = new[] { GearCatalog.MinorFlame } },
            new Find { flag = "F_P00_RAPIER", weapons = new[] { "ESTOQUE_GASTADO" } },
            new Find { flag = "F_P00_DAGGER", weapons = new[] { "DAGA_CEREMONIAL" } },
            new Find { flag = "V_CHEST_V04", shards = 1, materials = new[] { (Smithing.Stone, 1) } },
            new Find { flag = "F_P01_COLOSSAL", weapons = new[] { "MANDOBLE_RUDIMENTARIO" }, materials = new[] { (Smithing.Stone, 2) } },
            new Find { flag = "F_P01_CORE", materials = new[] { (Smithing.Core, 1) } },
            new Find { flag = "F_P01_NEST", shards = 1 },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameSession.FlagSet -= OnFlagSet;
            GameSession.FlagSet += OnFlagSet;
        }

        static void OnFlagSet(string flag)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            string summary = Grant(s.Data, flag);
            if (!string.IsNullOrEmpty(summary)) UI.HUDMessages.Show(summary, 4f);
        }

        /// <summary>Entrega el hallazgo de <paramref name="flag"/> si existe y no se entregó; devuelve el resumen.</summary>
        public static string Grant(SaveData d, string flag)
        {
            var f = System.Array.Find(All, x => x.flag == flag);
            if (f == null || d.rewards.Contains(flag)) return null;
            d.rewards.Add(flag);
            var parts = new List<string>();
            foreach (var w in f.weapons)
            {
                d.gear.AddWeapon(w);
                parts.Add(Loc.T(GearCatalog.Def(w).name));
            }
            foreach (var it in f.items)
            {
                if (d.gear.items.Contains(it)) continue;
                d.gear.AddItem(it);
                // Un hechizo nuevo va a la primera ranura izquierda libre, para probar L2 en el momento.
                int free = d.gear.left.IndexOf(GearSave.Unassigned);
                if (free >= 0) d.gear.left[free] = it;
                parts.Add(Loc.T(GearCatalog.Def(it).name));
            }
            foreach (var (id, count) in f.materials)
            {
                for (int i = 0; i < count; i++) d.materials.Add(id);
                parts.Add(Loc.T(Smithing.MaterialName(id)) + " ×" + count);
            }
            if (f.shards > 0)
            {
                d.fableShards += f.shards;
                parts.Add(Loc.F("+{0} Fragmento de Fábula", f.shards));
            }
            GearService.NotifyChanged();
            return string.Join(" · ", parts);
        }

        /// <summary>Migración: entrega lo que corresponde a las banderas y jefes que la partida ya tenía.</summary>
        public static void GrantExisting(SaveData d)
        {
            foreach (var f in All)
                if (d.flags.Contains(f.flag)) Grant(d, f.flag);
            if (d.bosses.Contains("boss_sacristan")) Progression.SkillTree.GrantShards(d, "FF_boss_sacristan", 1);
            if (d.bosses.Contains("boss_pilgrim_king")) Progression.SkillTree.GrantShards(d, "FF_boss_pilgrim_king", 2);
        }
    }
}
