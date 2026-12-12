using System;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Progression
{
    /// <summary>
    /// Cálculos y compras de atributos. Fuente única de los máximos de vida, estamina y maná,
    /// del multiplicador de daño físico y de la potencia mágica.
    /// </summary>
    public static class PlayerProgressionService
    {
        /// <summary>Se lanza tras comprar un punto (atributo mejorado).</summary>
        public static event Action<PlayerAttribute> Upgraded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Upgraded = null;

        static ProgressionBalance B => ProgressionBalance.Current;

        public static PlayerProgression Current =>
            GameSession.Instance != null ? GameSession.Instance.Data.progression : null;

        // ------------------------------------------------------ valores derivados

        public static float MaxHealth(PlayerProgression p) => B.baseHealth + B.healthPerRank * p.lifeRank;
        public static float MaxStamina(PlayerProgression p) => B.baseStamina + B.staminaPerRank * p.enduranceRank;
        public static float MaxMana(PlayerProgression p) => B.baseMana + B.manaPerRank * p.magicRank;
        public static float PhysicalMultiplier(PlayerProgression p) => 1f + B.physicalPerRank * p.strengthRank;
        public static float SpellPower(PlayerProgression p) => 1f + B.spellPowerPerRank * p.magicRank;

        /// <summary>Coste común del siguiente punto, idéntico para los cuatro atributos.</summary>
        public static int NextCost(PlayerProgression p) => B.costBase + B.costPerPointBought * p.PointsBought;

        /// <summary>Valores antes y después de comprar un punto en <paramref name="a"/>.</summary>
        public static (float before, float after) Preview(PlayerProgression p, PlayerAttribute a, float physicalBase = 1f)
        {
            switch (a)
            {
                case PlayerAttribute.Life: return (MaxHealth(p), MaxHealth(p) + B.healthPerRank);
                case PlayerAttribute.Strength:
                    return (physicalBase * PhysicalMultiplier(p), physicalBase * (PhysicalMultiplier(p) + B.physicalPerRank));
                case PlayerAttribute.Endurance: return (MaxStamina(p), MaxStamina(p) + B.staminaPerRank);
                default: return (MaxMana(p), MaxMana(p) + B.manaPerRank);
            }
        }

        public static (float before, float after) PreviewSpellPower(PlayerProgression p) =>
            (SpellPower(p), SpellPower(p) + B.spellPowerPerRank);

        // ---------------------------------------------------------------- compra

        /// <summary>
        /// Compra un punto: comprueba Ecos, los debita, sube el rango y guarda.
        /// Una compra fallida no toca nada. Mejorar no cambia el progreso de cuadros.
        /// </summary>
        public static bool TryUpgrade(PlayerAttribute a)
        {
            var s = GameSession.Instance;
            if (s == null) return false;
            var p = s.Data.progression;
            if (!s.TrySpendEchoes(NextCost(p))) return false;
            p.AddRank(a);
            Upgraded?.Invoke(a);
            s.Save();
            return true;
        }
    }
}
