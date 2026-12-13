namespace HollowFable.Gear
{
    /// <summary>
    /// Perfil de movimiento por clase de carga (V3.3 §05). Valores provisionales de la especificación.
    /// Se toma una copia al empezar un salto o una esquiva: cambiar de equipo a mitad no la altera.
    /// </summary>
    public readonly struct MovementProfile
    {
        public readonly MobilityTier tier;
        public readonly float walk, sprint, jumpHeight, dodgeDistance, dodgeCost, dodgeRecovery;

        MovementProfile(MobilityTier t, float walk, float sprint, float jump, float dodge, float cost, float recovery)
        {
            tier = t;
            this.walk = walk;
            this.sprint = sprint;
            jumpHeight = jump;
            dodgeDistance = dodge;
            dodgeCost = cost;
            dodgeRecovery = recovery;
        }

        /// <summary>El doble salto da hasta el 75 % de la altura base del perfil.</summary>
        public float DoubleJumpHeight => jumpHeight * 0.75f;

        // Recuperación extra de la esquiva: más larga cuanto más pesado; los i-frames no cambian.
        public static readonly MovementProfile Light = new MovementProfile(MobilityTier.Light, 4.8f, 7.0f, 1.55f, 3.3f, 16f, 0f);
        public static readonly MovementProfile Medium = new MovementProfile(MobilityTier.Medium, 4.3f, 6.2f, 1.20f, 2.8f, 20f, 0.06f);
        public static readonly MovementProfile Heavy = new MovementProfile(MobilityTier.Heavy, 3.7f, 5.2f, 0.85f, 2.3f, 25f, 0.14f);

        public static MovementProfile For(MobilityTier t) =>
            t == MobilityTier.Light ? Light : t == MobilityTier.Medium ? Medium : Heavy;
    }
}
