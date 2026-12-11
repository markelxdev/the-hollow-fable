using HollowFable.Core.Retro;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Traduce la Lucidez a la presentación del mundo (Guía de Dirección Artística):
    ///   - Niebla opaca: violeta ritual #30145E (lúcido) → azul onírico #192D8E (sueño), y más cerrada.
    ///   - Jitter de vértices tipo PS1: más fuerte cuanto más baja la Lucidez.
    ///   - _HF_Dream: ondulación de la geometría en el Umbral del Sueño.
    ///   - Susurros ocasionales por debajo de 75.
    /// Publica todo como variables globales de shader (HollowFable/Retro).
    /// </summary>
    public sealed class LucidityDirector : MonoBehaviour
    {
        static readonly int FogColorId = Shader.PropertyToID("_HF_FogColor");
        static readonly int FogParamsId = Shader.PropertyToID("_HF_FogParams");
        static readonly int SnapId = Shader.PropertyToID("_HF_SnapRes");
        static readonly int DreamId = Shader.PropertyToID("_HF_Dream");
        static readonly int LightDirId = Shader.PropertyToID("_HF_LightDir");
        static readonly int LightColorId = Shader.PropertyToID("_HF_LightColor");
        static readonly int AmbientId = Shader.PropertyToID("_HF_Ambient");
        static readonly int TimeId = Shader.PropertyToID("_HF_Time");

        public static readonly Color DreamBlue = new Color32(0x19, 0x2D, 0x8E, 255);

        /// <summary>Color de niebla actual (las cámaras lo usan como fondo).</summary>
        public static Color FogColor { get; private set; } = RetroPalette.RitualViolet;

        /// <summary>Lucidez suavizada 0..1 (para efectos visuales sin saltos).</summary>
        public static float SmoothedLucidity01 { get; private set; } = 0.8f;

        float _nextWhisper;

        void Update()
        {
            var session = GameSession.Instance;
            float target = session != null ? session.Lucidity / GameSession.MaxLucidity : 0.8f;
            SmoothedLucidity01 = Mathf.MoveTowards(SmoothedLucidity01, target, Time.unscaledDeltaTime * 0.35f);
            float l = SmoothedLucidity01;
            float dream = 1f - l; // 0 lúcido … 1 sueño

            var s = RetroSceneSettings.Current;
            Color baseFog = s != null ? s.fogColor : RetroPalette.RitualViolet;
            float fogStart = s != null ? s.fogStart : 12f;
            float fogEnd = s != null ? s.fogEnd : 55f;

            // Por debajo de 40 la niebla vira al azul onírico y se cierra.
            float shift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.1f, l));
            FogColor = Color.Lerp(baseFog, DreamBlue, shift);
            float close = Mathf.Lerp(1f, 0.45f, shift);

            Shader.SetGlobalColor(FogColorId, FogColor);
            Shader.SetGlobalVector(FogParamsId, new Vector4(fogStart * close, fogEnd * close, 0f, 0f));

            // Jitter: 320x240 lúcido → 120x90 en el umbral del sueño.
            float snapH = Mathf.Lerp(240f, 90f, dream * dream);
            Shader.SetGlobalVector(SnapId, new Vector4(snapH * 4f / 3f, snapH, 0f, 0f));
            Shader.SetGlobalFloat(DreamId, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0f, l)));
            Shader.SetGlobalFloat(TimeId, Time.time);

            Vector3 lightDir = s != null ? s.lightDirection.normalized : new Vector3(-0.4f, -1f, 0.3f).normalized;
            Shader.SetGlobalVector(LightDirId, -lightDir); // hacia la luz
            Shader.SetGlobalColor(LightColorId, s != null ? s.lightColor : new Color(0.85f, 0.78f, 0.7f));
            Color ambient = s != null ? s.ambient : new Color(0.22f, 0.18f, 0.3f);
            Shader.SetGlobalColor(AmbientId, Color.Lerp(ambient, ambient * 0.6f + DreamBlue * 0.25f, shift));

            // Voces (Percepción alterada y peor).
            if (session != null && session.Tier != LucidityTier.Stable && Time.time >= _nextWhisper)
            {
                AudioService.Play(Sfx.Whisper, null, Mathf.Lerp(0.25f, 0.7f, dream));
                _nextWhisper = Time.time + Random.Range(6f, 16f) * Mathf.Lerp(0.4f, 1f, l);
            }
        }
    }
}
