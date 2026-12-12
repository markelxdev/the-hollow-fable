using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Perfil de atmósfera de una escena: cielo, niebla, ambiente, luna, luces cálidas y contorno del jugador.
    /// Los valores por defecto salen de la Biblia de referencia visual (Docs/ArtReferences, medidos en píxeles):
    /// negros violáceos, cielo cobalto/índigo con nubes pintadas de borde lavanda y fuego naranja saturado.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Fable/Perfil de atmósfera", fileName = "Atmosfera")]
    public sealed class AtmosphereProfile : ScriptableObject
    {
        [Header("Niebla de distancia (= horizonte del cielo)")]
        public Color fogColor = Hex(0x1C1650);
        public float fogStart = 14f;
        public float fogEnd = 58f;

        [Header("Ambiente en tres tonos (nunca gris)")]
        public Color ambientSky = Hex(0x4A3AA8);
        public Color ambientEquator = Hex(0x302468);
        public Color ambientGround = Hex(0x0F0B18);

        [Header("Cielo")]
        public Color skyZenith = Hex(0x0E0869);
        public Color skyMid = Hex(0x221A65);
        public Color skyGround = Hex(0x0A072B);
        public Color cloudShadow = Hex(0x1C184A);
        public Color cloudLit = Hex(0x392AB9);
        public Color cloudRim = Hex(0x855CD6);
        [Tooltip("Acento cobalto eléctrico dentro de las nubes.")]
        public Color cobalt = Hex(0x2111CF);
        public Color nebula = Hex(0x3F154D);
        [Range(0f, 1f)] public float nebulaAmount = 0.25f;
        [Range(0f, 1f)] public float stars = 0.6f;
        [Tooltip("Umbral de nubes: más alto = menos nubes.")]
        [Range(0.2f, 0.8f)] public float cloudCover = 0.5f;
        public float cloudScale = 0.55f;
        public float cloudSpeed = 0.012f;

        [Header("Luna")]
        public Vector3 moonDirection = new Vector3(-0.45f, 0.5f, 0.75f);
        public Color moonColor = Hex(0xB2B4D4);
        public Color moonHalo = Hex(0x586BE9);
        [Range(0.001f, 0.02f)] public float moonSize = 0.0032f;
        public Color moonLight = Hex(0x8C96E8);
        public float moonLightIntensity = 0.8f;

        [Header("Luces cálidas (antorchas, braseros, ventanas)")]
        public Color warmLight = Hex(0xF08440);
        public float warmIntensity = 3.4f;
        public float warmRange = 1.5f;

        [Header("Contorno del Desnombrado")]
        public Color rimColor = Hex(0x7C86FF);
        public float rimIntensity = 1.0f;

        [Header("Sonido de la zona")]
        [Tooltip("Snapshot del mezclador HF_Mixer: Exterior, Interior o Atrio.")]
        public string audioSnapshot = "Exterior";
        [Range(0f, 1f)] public float windVolume = 0.35f;
        [Range(0f, 1f)] public float droneVolume = 0.16f;
        [Tooltip("Reverberación de piedra alrededor del oyente (Off en exteriores).")]
        public AudioReverbPreset reverb = AudioReverbPreset.Off;

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
