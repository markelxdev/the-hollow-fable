using System;

namespace HollowFable.Progression
{
    /// <summary>Los cuatro atributos mejorables del canon. No hay otros.</summary>
    public enum PlayerAttribute
    {
        Life,       // Vida: salud máxima
        Strength,   // Fuerza: daño físico de todas las armas
        Endurance,  // Resistencia: estamina máxima
        Magic,      // Magia: maná máximo y potencia de los hechizos
    }

    /// <summary>
    /// Progresión persistente del Desnombrado (canon V3, Parte IV).
    /// Solo se guardan los rangos comprados, los Ecos y los recursos actuales;
    /// los máximos se calculan siempre desde <see cref="ProgressionBalance"/>.
    /// </summary>
    [Serializable]
    public sealed class PlayerProgression
    {
        /// <summary>Nivel total = 1 + puntos comprados (se recalcula al cambiar un rango).</summary>
        public int level = 1;
        public int lifeRank;
        public int strengthRank;
        public int enduranceRank;
        public int magicRank;
        public int echoes;

        // Recursos actuales al guardar o cambiar de escena. Negativo = lleno (partida nueva, tras morir o descansar).
        public float hpCurrent = -1f;
        public float staminaCurrent = -1f;
        public float manaCurrent = -1f;

        public int PointsBought => lifeRank + strengthRank + enduranceRank + magicRank;

        public int Rank(PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Life: return lifeRank;
                case PlayerAttribute.Strength: return strengthRank;
                case PlayerAttribute.Endurance: return enduranceRank;
                default: return magicRank;
            }
        }

        public void AddRank(PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Life: lifeRank++; break;
                case PlayerAttribute.Strength: strengthRank++; break;
                case PlayerAttribute.Endurance: enduranceRank++; break;
                default: magicRank++; break;
            }
            level = 1 + PointsBought;
        }

        public void MarkResourcesFull()
        {
            hpCurrent = -1f;
            staminaCurrent = -1f;
            manaCurrent = -1f;
        }
    }
}
