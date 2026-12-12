using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>Paleta oficial de la Guía de Dirección Artística.</summary>
    public static class RetroPalette
    {
        public static readonly Color AbyssBlack = new Color32(0x08, 0x07, 0x0B, 255);   // Negro abisal
        public static readonly Color Charcoal = new Color32(0x15, 0x13, 0x1C, 255);     // Carbón
        public static readonly Color RitualViolet = new Color32(0x30, 0x14, 0x5E, 255); // Violeta ritual
        public static readonly Color AgedGold = new Color32(0xBA, 0x93, 0x55, 255);     // Oro envejecido
        public static readonly Color SpectralWhite = new Color32(0xB7, 0xDD, 0xF5, 255);// Blanco espectral
        public static readonly Color DreamBlue = new Color32(0x19, 0x2D, 0x8E, 255);    // Azul onírico (niebla)
        public static readonly Color BloodRed = new Color32(0x8A, 0x1C, 0x22, 255);     // Vida (HUD)
        // Barras del HUD (canon V3: Vida roja, Estamina verde, Maná azul).
        public static readonly Color HealthRed = new Color32(0xB0, 0x22, 0x2A, 255);
        public static readonly Color StaminaGreen = new Color32(0x3E, 0xA0, 0x4A, 255);
        public static readonly Color ManaBlue = new Color32(0x36, 0x62, 0xD8, 255);
    }
}
