using System;
using System.Collections.Generic;

namespace HollowFable.Gear
{
    /// <summary>Arma concreta del inventario: GUID persistente, definición y mejora (+N).</summary>
    [Serializable]
    public sealed class WeaponInstance
    {
        public string guid;
        public string defId;
        public int upgrade;
    }

    /// <summary>
    /// Inventario y equipo guardados (V3.3 §A). Solo se guardan datos base; carga, requisitos y perfil se recalculan.
    /// Entradas de ranura: "" = sin asignar, "-" = vacío explícito, si no un GUID de arma o un id de escudo/hechizo.
    /// Con <see cref="twoHand"/> la entrada izquierda activa queda guardada (no se usa ni pesa).
    /// </summary>
    [Serializable]
    public sealed class GearSave
    {
        public const string Unassigned = "", Empty = "-";
        public const int SlotsPerHand = 3;

        public List<WeaponInstance> weapons = new List<WeaponInstance>();
        public List<string> items = new List<string>();
        public List<string> right = new List<string> { Unassigned, Unassigned, Unassigned };
        public List<string> left = new List<string> { Unassigned, Unassigned, Unassigned };
        public int rightIndex, leftIndex;
        public bool twoHand;

        /// <summary>Partida nueva canónica (§01): manos vacías explícitas, cero armas/escudo/hechizos preotorgados.</summary>
        public static GearSave NewGame()
        {
            var g = new GearSave();
            g.right[0] = Empty;
            g.left[0] = Empty;
            return g;
        }

        /// <summary>Solo para migración de partidas anteriores a v10 que asumían espada corta inicial preotorgada.</summary>
        public static GearSave LegacyStarter()
        {
            var g = new GearSave();
            g.right[0] = g.AddWeapon(GearCatalog.StarterSword);
            g.left[0] = Empty;
            return g;
        }

        public bool IsRightEmpty => string.IsNullOrEmpty(RightEntry) || RightEntry == Empty;
        public bool IsLeftEmpty => twoHand || string.IsNullOrEmpty(LeftEntry) || LeftEntry == Empty;

        public bool HasShieldActive
        {
            get
            {
                if (twoHand) return false;
                string le = LeftEntry;
                if (string.IsNullOrEmpty(le) || le == Empty || !items.Contains(le)) return false;
                var d = GearCatalog.Def(le);
                return d != null && d.kind == GearKind.Shield;
            }
        }

        public bool OwnsAnyShield
        {
            get
            {
                foreach (var it in items)
                {
                    var d = GearCatalog.Def(it);
                    if (d != null && d.kind == GearKind.Shield) return true;
                }
                return false;
            }
        }

        public string AddWeapon(string defId, int upgrade = 0)
        {
            var w = new WeaponInstance { guid = Guid.NewGuid().ToString("N"), defId = defId, upgrade = upgrade };
            weapons.Add(w);
            return w.guid;
        }

        public void AddItem(string itemId)
        {
            if (!items.Contains(itemId)) items.Add(itemId);
        }

        public WeaponInstance Weapon(string guid)
        {
            foreach (var w in weapons) if (w.guid == guid) return w;
            return null;
        }

        public string RightEntry => At(right, rightIndex);
        public string LeftEntry => At(left, leftIndex);

        static string At(List<string> slots, int i) => i >= 0 && i < slots.Count ? slots[i] : Unassigned;
    }
}
