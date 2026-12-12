using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Atmósfera nocturna de la escena (dirección N64 / CGI 90s, sin pixelado) a partir de un
    /// <see cref="AtmosphereProfile"/>: niebla lineal coloreada, ambiente en tres tonos y el cielo pintado
    /// (shader HollowFable/Sky, que lee estas variables globales). La luna es una Directional Light real;
    /// antorchas y braseros, luces puntuales. Una por escena; el builder también la aplica en el editor.
    /// </summary>
    public sealed class SceneAtmosphere : MonoBehaviour
    {
        public static SceneAtmosphere Current { get; private set; }

        public AtmosphereProfile profile;

        static readonly int SkyZenithId = Shader.PropertyToID("_HF_SkyZenith");
        static readonly int SkyMidId = Shader.PropertyToID("_HF_SkyMid");
        static readonly int SkyHorizonId = Shader.PropertyToID("_HF_SkyHorizon");
        static readonly int SkyGroundId = Shader.PropertyToID("_HF_SkyGround");
        static readonly int CloudShadowId = Shader.PropertyToID("_HF_CloudShadow");
        static readonly int CloudColorId = Shader.PropertyToID("_HF_CloudColor");
        static readonly int CloudRimId = Shader.PropertyToID("_HF_CloudRim");
        static readonly int CobaltId = Shader.PropertyToID("_HF_Cobalt");
        static readonly int NebulaId = Shader.PropertyToID("_HF_Nebula");
        static readonly int SkyParamsId = Shader.PropertyToID("_HF_SkyParams");
        static readonly int CloudParamsId = Shader.PropertyToID("_HF_CloudParams");
        static readonly int MoonDirId = Shader.PropertyToID("_HF_MoonDir");
        static readonly int MoonColorId = Shader.PropertyToID("_HF_MoonColor");
        static readonly int MoonHaloId = Shader.PropertyToID("_HF_MoonHalo");

        void OnEnable()
        {
            Current = this;
            Apply();
            if (Application.isPlaying) AudioService.ApplyZone(profile);
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Aplica niebla, ambiente y cielo. Seguro de llamar en editor y en juego.</summary>
        public void Apply()
        {
            var p = profile != null ? profile : ScriptableObject.CreateInstance<AtmosphereProfile>();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogStartDistance = p.fogStart;
            RenderSettings.fogEndDistance = p.fogEnd;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.ambientProbe = BuildAmbientProbe(p.ambientSky, p.ambientEquator, p.ambientGround);

            Shader.SetGlobalColor(SkyZenithId, p.skyZenith);
            Shader.SetGlobalColor(SkyMidId, p.skyMid);
            Shader.SetGlobalColor(SkyHorizonId, p.fogColor);
            Shader.SetGlobalColor(SkyGroundId, p.skyGround);
            Shader.SetGlobalColor(CloudShadowId, p.cloudShadow);
            Shader.SetGlobalColor(CloudColorId, p.cloudLit);
            Shader.SetGlobalColor(CloudRimId, p.cloudRim);
            Shader.SetGlobalColor(CobaltId, p.cobalt);
            var neb = p.nebula; neb.a = p.nebulaAmount;
            Shader.SetGlobalColor(NebulaId, neb);
            Shader.SetGlobalVector(SkyParamsId, new Vector4(p.cloudCover, p.stars, p.cloudSpeed, p.moonSize));
            Shader.SetGlobalVector(CloudParamsId, new Vector4(p.cloudScale, 0f, 0f, 0f));
            Shader.SetGlobalVector(MoonDirId, p.moonDirection.normalized);
            Shader.SetGlobalColor(MoonColorId, p.moonColor);
            Shader.SetGlobalColor(MoonHaloId, p.moonHalo);

            if (profile == null) DestroyImmediate(p);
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
        public static Color BackgroundColor =>
            Current != null && Current.profile != null ? Current.profile.fogColor : RetroPalette.RitualViolet;
    }
}
