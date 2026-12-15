using System;
using System.Collections.Generic;

namespace HollowFable.Gear
{
    public enum ItemCategory
    {
        Weapon,
        Shield,
        Consumable,
        Material,
        KeyItem,
        Spell,
    }

    [Serializable]
    public sealed class ItemDef
    {
        public string id;
        public ItemCategory category;
        public string name;
        public string description;
        public int healHp;
        public int healMana;
        public int maxCharges;
        public float useDuration;
        public float commitSeconds;
        public bool rechargeableAtShrine;
        public string iconStyle;
    }

    /// <summary>
    /// Catálogo unificado de consumibles, materiales y objetos clave narrativos (Anexo P00 §05–§06).
    /// Las armas, escudos y hechizos de ranura siguen validados por <see cref="GearCatalog"/> y se exponen también
    /// aquí para inspección completa en el menú de Inventario.
    /// </summary>
    public static class ItemCatalog
    {
        // Armas y escudo canónicos de P00
        public const string ShortSword = "WPN_P00_SHORT_SWORD";
        public const string VigilDagger = "WPN_P00_VIGIL_DAGGER";
        public const string VigilRapier = "WPN_P00_VIGIL_RAPIER";
        public const string WoodShield = "SHD_P00_WOOD";

        // Consumibles
        public const string LifeFlask = "CNS_P00_LIFE_FLASK";
        public const string LinenBandage = "CNS_P00_LINEN_BANDAGE";
        public const string ManaFlask = "CNS_MANA_FLASK"; // Solo fuera de P00 / partidas migradas con poción de maná

        // Materiales
        public const string FuneraryIron = "MAT_FUNERARY_IRON";
        public const string ResonantScale = "MAT_RESONANT_SCALE";
        public const string CalcifiedFragment = "MAT_CALCIFIED_FRAGMENT";

        // Objetos clave narrativos (cierre P00 → H01 y misiones secundarias V2)
        public const string P00Resonance = "KEY_P00_RESONANCE";
        public const string P00MarginSeal = "KEY_P00_MARGIN_SEAL";
        public const string DeepOssuaryKey = "KEY_DEEP_OSSUARY";
        public const string BronzeClapper = "KEY_BRONZE_CLAPPER";
        public const string WaitGesture = "GESTO_ESPERAR";

        public static readonly ItemDef[] All =
        {
            new ItemDef
            {
                id = LifeFlask, category = ItemCategory.Consumable,
                name = "Frasco de vida",
                description = "Vasija facetada de vidrio ámbar rojizo con tapón de corcho. Restaura 45 de Vida y recupera sus 3 cargas al descansar en un Santuario.",
                healHp = 45, maxCharges = 3, useDuration = 1.10f, commitSeconds = 0.65f, rechargeableAtShrine = true,
                iconStyle = "life_flask",
            },
            new ItemDef
            {
                id = LinenBandage, category = ItemCategory.Consumable,
                name = "Venda de lino funerario",
                description = "Tira limpia de lino doblada y atada con cordel. Restaura 25 de Vida una sola vez; no se repone al descansar.",
                healHp = 25, maxCharges = 0, useDuration = 1.30f, commitSeconds = 0.80f, rechargeableAtShrine = false,
                iconStyle = "linen_bandage",
            },
            new ItemDef
            {
                id = ManaFlask, category = ItemCategory.Consumable,
                name = "Poción de maná",
                description = "Redoma fría que restaura 30 de Maná y se repone al descansar en un Santuario.",
                healMana = 30, maxCharges = 1, useDuration = 1.10f, commitSeconds = 0.65f, rechargeableAtShrine = true,
                iconStyle = "mana_flask",
            },
            new ItemDef
            {
                id = FuneraryIron, category = ItemCategory.Material,
                name = "Fragmento de hierro funerario",
                description = "Herraje frío arrancado de féretros antiguos. Dos fragmentos bastan para templar un arma hasta +1 en el yunque del Atrio.",
                iconStyle = "funerary_iron",
            },
            new ItemDef
            {
                id = ResonantScale, category = ItemCategory.Material,
                name = "Escama sonora",
                description = "Lámina nacarada desprendida por una polilla funeraria junto al agua del claustro. Vibra levemente al acercarla al bronce.",
                iconStyle = "resonant_scale",
            },
            new ItemDef
            {
                id = CalcifiedFragment, category = ItemCategory.Material,
                name = "Fragmento calcificado",
                description = "Astilla pétrea con vetas pálidas custodiada en el Nicho de los Párpados. Conserva el peso seco de una vigilia larga.",
                iconStyle = "calcified_fragment",
            },
            new ItemDef
            {
                id = "PIEDRA_RESONANTE", category = ItemCategory.Material,
                name = "Piedra resonante",
                description = "Piedra de torre que guarda una vibración grave en su interior. Material de forja para +2 y +3.",
                iconStyle = "resonant_stone",
            },
            new ItemDef
            {
                id = "NUCLEO_CAMPANA", category = ItemCategory.Material,
                name = "Núcleo de campana",
                description = "Corazón de bronce de una campana rajada que sigue sonando por dentro. Material de forja para +3.",
                iconStyle = "bell_core",
            },
            new ItemDef
            {
                id = P00Resonance, category = ItemCategory.KeyItem,
                name = "Reliquia de Resonancia",
                description = "Eco tangible del último toque de la Capilla del Silencio. Permanece contigo al cruzar el óleo hacia el Atrio.",
                iconStyle = "key_resonance",
            },
            new ItemDef
            {
                id = P00MarginSeal, category = ItemCategory.KeyItem,
                name = "Sello del Margen: Capilla del Silencio",
                description = "Marca de cera fría que acredita que la primera fábula encontró su curso sin ser borrada.",
                iconStyle = "key_seal",
            },
            new ItemDef
            {
                id = DeepOssuaryKey, category = ItemCategory.KeyItem,
                name = "Llave del Osario Profundo",
                description = "Llave larga de hierro negro custodiada al fondo de la Galería de las Cadenas Mudas. Abre la verja sumergida hacia la Cripta de los Nueve Nombres.",
                iconStyle = "funerary_iron",
            },
            new ItemDef
            {
                id = BronzeClapper, category = ItemCategory.KeyItem,
                name = "Badajo de Bronce",
                description = "Lengua pequeña de bronce hallada en la galería occidental del Osario Profundo. Encaja en la campanilla sin voz del claustro.",
                iconStyle = "bell_core",
            },
            new ItemDef
            {
                id = WaitGesture, category = ItemCategory.KeyItem,
                name = "Gesto · Esperar",
                description = "Postura recogida aprendida junto al banco del peregrino que aguardó su propia campanada.",
                iconStyle = "key_resonance",
            },
        };

        static Dictionary<string, ItemDef> _byId;

        public static ItemDef Def(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            id = CanonicalId(id);
            if (_byId == null)
            {
                _byId = new Dictionary<string, ItemDef>();
                foreach (var d in All) _byId[d.id] = d;
            }
            return _byId.TryGetValue(id, out var found) ? found : null;
        }

        public static string CanonicalId(string id)
        {
            if (id == "HIERRO_FUNERARIO") return FuneraryIron;
            return id;
        }

        /// <summary>Comprueba si un ID corresponde a magia prohibida en P00 (hechizo, catalizador, poción de maná o imbuición).</summary>
        public static bool IsForbiddenInP00(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id == ManaFlask || id == GearCatalog.MinorFlame) return true;
            var g = GearCatalog.Def(id);
            if (g != null && g.kind == GearKind.Spell) return true;
            var item = Def(id);
            return item != null && item.category == ItemCategory.Spell;
        }
    }
}
