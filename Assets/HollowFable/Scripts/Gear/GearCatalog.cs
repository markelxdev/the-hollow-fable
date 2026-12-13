using System.Collections.Generic;

namespace HollowFable.Gear
{
    public enum GearKind { Weapon, Shield, Spell }

    /// <summary>Familia física de arma (V3.3 §03): requisitos de Fuerza por agarre, rango de peso y modos admitidos.</summary>
    public sealed class WeaponFamily
    {
        public string id, name;
        public int f2, f1, minWeight, maxWeight;
        public bool oneHand = true, twoHand = true, dual = true;
    }

    /// <summary>Definición de un objeto equipable. La rareza es solo un metadato: no cambia requisitos ni peso.</summary>
    public sealed class GearDefinition
    {
        public string id, name, familyId, artId, rarity = "común";
        public GearKind kind = GearKind.Weapon;
        public int weight, baseDamage;
        /// <summary>0 por defecto; 0..2 solo por razón física documentada (V3.3 §03).</summary>
        public int handlingOffset;
        /// <summary>Escudo: requisito propio de Fuerza.</summary>
        public int requirement = 1;
        /// <summary>Hechizo: coste de maná.</summary>
        public int manaCost;
    }

    /// <summary>
    /// Datos iniciales de V3.3 (§03–§06). Son configuración de playtest, no balance final.
    /// shortcut: tablas en código en vez de ScriptableObjects; pasarlas a assets cuando se editen desde el Inspector.
    /// </summary>
    public static class GearCatalog
    {
        public const string StarterSword = "WPN_P00_SHORT_SWORD";
        public const string VigilDagger = "WPN_P00_VIGIL_DAGGER";
        public const string VigilRapier = "WPN_P00_VIGIL_RAPIER";
        public const string Shield = "SHD_P00_WOOD";
        public const string MinorFlame = "LLAMA_MENOR";
        public const string LegacyStarterSword = "ESPADA_CORTA_INICIAL";
        public const string LegacyShield = "ESCUDO_INICIAL";
        /// <summary>Armadura canónica del Desnombrado (peso fijo en el prototipo).</summary>
        public const int ArmorWeight = 10;

        static readonly Dictionary<string, WeaponFamily> Families = new Dictionary<string, WeaponFamily>();
        static readonly Dictionary<string, GearDefinition> Defs = new Dictionary<string, GearDefinition>();

        static GearCatalog()
        {
            F("DAGA", "Daga", 1, 1, 1, 3);
            F("CORTA", "Espada corta", 1, 1, 4, 6);
            F("FINA", "Espada fina", 6, 10, 5, 8);
            F("LARGA", "Espada larga de una mano", 8, 12, 7, 11);
            F("LANZA", "Lanza", 10, 16, 7, 12);
            F("HACHA", "Hacha o maza de una mano", 10, 16, 8, 13);
            F("ESPADON", "Espadón", 18, 28, 14, 20);
            F("COLOSAL", "Arma colosal", 30, 40, 32, 42);

            // Catálogo canónico de P00 (Anexo Despertar, Loot y Equipamiento v1.0)
            W(StarterSword, "Espada corta gastada", "CORTA", 5, 30, art: "TAJO_DESPEDIDA");
            W(VigilDagger, "Daga de vigilia", "DAGA", 2, 18, art: "PASO_HENDIDO");
            W(VigilRapier, "Estoque de vigilia", "FINA", 6, 36);
            Defs[Shield] = new GearDefinition { id = Shield, name = "Escudo de madera gastado", kind = GearKind.Shield, weight = 6, requirement = 1 };

            // Entradas de P01+ y compatibilidad con partidas migradas / pruebas de catálogo V3.3
            W(LegacyStarterSword, "Espada corta gastada", "CORTA", 5, 30, art: "TAJO_DESPEDIDA");
            W("DAGA_CEREMONIAL", "Daga ceremonial", "DAGA", 2, 18, art: "PASO_HENDIDO");
            W("ESTOQUE_GASTADO", "Estoque gastado", "FINA", 6, 34);
            W("ESTOQUE_DORADO", "Estoque dorado ritual", "FINA", 6, 36, rarity: "rara");
            W("ESTOQUE_REAL", "Estoque real ornamentado", "FINA", 7, 40, rarity: "única");
            W("ESPADA_LARGA_PEREGRINO", "Espada larga del peregrino", "LARGA", 9, 42);
            W("LANZA_PROCESION", "Lanza de procesión", "LANZA", 10, 44);
            W("MAZA_CAMPANERO", "Maza del campanero", "HACHA", 11, 46);
            W("ESPADON_VIGILIA", "Espadón de vigilia", "ESPADON", 17, 62);
            W("MANDOBLE_RUDIMENTARIO", "Mandoble gigante rudimentario", "COLOSAL", 38, 90, art: "TAJO_DEL_UMBRAL");
            W("MANDOBLE_CAMPANA", "Mandoble de la campana", "COLOSAL", 40, 96, art: "TAJO_DEL_UMBRAL");
            Defs[LegacyShield] = new GearDefinition { id = LegacyShield, name = "Escudo de madera gastado", kind = GearKind.Shield, weight = 6, requirement = 1 };
            Defs[MinorFlame] = new GearDefinition { id = MinorFlame, name = "Llama Menor", kind = GearKind.Spell, weight = 0, manaCost = 12 };
        }

        static void F(string id, string name, int f2, int f1, int min, int max) =>
            Families[id] = new WeaponFamily { id = id, name = name, f2 = f2, f1 = f1, minWeight = min, maxWeight = max };

        static void W(string id, string name, string family, int weight, int damage, string rarity = "común", string art = null) =>
            Defs[id] = new GearDefinition { id = id, name = name, familyId = family, weight = weight, baseDamage = damage, rarity = rarity, artId = art };

        public static GearDefinition Def(string id) => id != null && Defs.TryGetValue(id, out var d) ? d : null;
        public static WeaponFamily Family(string id) => id != null && Families.TryGetValue(id, out var f) ? f : null;
        public static IEnumerable<GearDefinition> All => Defs.Values;

        /// <summary>Fuerza para usar el arma a dos manos (familia + ajuste físico).</summary>
        public static int F2(GearDefinition d) => Family(d.familyId).f2 + d.handlingOffset;
        /// <summary>Fuerza para usar el arma a una mano (familia + ajuste físico).</summary>
        public static int F1(GearDefinition d) => Family(d.familyId).f1 + d.handlingOffset;

        /// <summary>Errores de datos (§A): F2 ≤ F1, pesos positivos y dentro del rango, ajuste 0..2.</summary>
        public static List<string> Errors()
        {
            var e = new List<string>();
            foreach (var f in Families.Values)
                if (f.f2 > f.f1 || f.minWeight <= 0 || f.minWeight > f.maxWeight) e.Add("familia " + f.id);
            foreach (var d in Defs.Values)
            {
                if (d.kind != GearKind.Weapon) { if (d.weight < 0) e.Add(d.id + ": peso negativo"); continue; }
                var f = Family(d.familyId);
                if (f == null) { e.Add(d.id + ": familia desconocida"); continue; }
                if (d.weight <= 0 || d.weight < f.minWeight || d.weight > f.maxWeight) e.Add(d.id + ": peso fuera de rango");
                if (d.handlingOffset < 0 || d.handlingOffset > 2) e.Add(d.id + ": ajuste fuera de 0..2");
                if (F2(d) > F1(d)) e.Add(d.id + ": F2 > F1");
            }
            return e;
        }
    }
}
