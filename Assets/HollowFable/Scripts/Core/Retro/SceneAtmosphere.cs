using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Atmósfera nocturna de la escena (dirección N64 / CGI 90s, sin pixelado):
    /// niebla lineal coloreada, ambiente en degradado cielo/horizonte/suelo y el cielo
    /// pintado (shader HollowFable/Sky, que lee estas variables globales).
    /// La luz de luna es una Directional Light real de la escena; las antorchas, luces puntuales.
    /// Una por escena. El builder también copia estos valores a RenderSettings en el editor.
    /// </summary>
    public sealed class SceneAtmosphere : MonoBehaviour
    {
        public static SceneAtmosphere Current { get; private set; }

        static readonly int SkyZenithId = Shader.PropertyToID("_HF_SkyZenith");
        static readonly int SkyHorizonId = Shader.PropertyToID("_HF_SkyHorizon");
        static readonly int SkyGroundId = Shader.PropertyToID("_HF_SkyGround");
        static readonly int MoonDirId = Shader.PropertyToID("_HF_MoonDir");
        static readonly int MoonColorId = Shader.PropertyToID("_HF_MoonColor");
        static readonly int CloudColorId = Shader.PropertyToID("_HF_CloudColor");

        [Header("Niebla de distancia")]
        public Color fogColor = new Color(0.14f, 0.1f, 0.34f);
        public float fogStart = 14f;
        public float fogEnd = 60f;

        [Header("Ambiente (degradado)")]
        public Color ambientSky = new Color(0.3f, 0.26f, 0.62f);
        public Color ambientEquator = new Color(0.2f, 0.16f, 0.36f);
        public Color ambientGround = new Color(0.08f, 0.07f, 0.12f);

        [Header("Cielo")]
        public Color skyZenith = new Color(0.03f, 0.04f, 0.22f);
        public Color cloudColor = new Color(0.32f, 0.26f, 0.7f);
        public Vector3 moonDirection = new Vector3(-0.35f, 0.55f, 0.75f);
        public Color moonColor = new Color(0.8f, 0.86f, 1f);

        void OnEnable()
        {
            Current = this;
            Apply();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Aplica niebla, ambiente y cielo. Seguro de llamar en editor y en juego.</summary>
        public void Apply()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientProbe = BuildAmbientProbe(ambientSky, ambientEquator, ambientGround);

            Shader.SetGlobalColor(SkyZenithId, skyZenith);
            Shader.SetGlobalColor(SkyHorizonId, fogColor);
            Shader.SetGlobalColor(SkyGroundId, Color.Lerp(fogColor, ambientGround, 0.5f));
            Shader.SetGlobalColor(CloudColorId, cloudColor);
            Shader.SetGlobalVector(MoonDirId, moonDirection.normalized);
            Shader.SetGlobalColor(MoonColorId, moonColor);
        }

        /// <summary>Armónicos esféricos del ambiente en degradado (sin depender de un bake de iluminación).</summary>
        static SphericalHarmonicsL2 BuildAmbientProbe(Color sky, Color equator, Color ground)
        {
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(equator);
            sh.AddDirectionalLight(Vector3.up, (sky - equator) * 1.2f, 1f);
            sh.AddDirectionalLight(Vector3.down, (ground - equator) * 1.2f, 1f);
            return sh;
        }

        /// <summary>Color de fondo coherente con la niebla (para cámaras sin cielo).</summary>
        public static Color BackgroundColor => Current != null ? Current.fogColor : RetroPalette.RitualViolet;
    }
}
