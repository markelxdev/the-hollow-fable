using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>Preferencias del jugador que no van en la partida (PlayerPrefs): accesibilidad, idioma y volúmenes.</summary>
    public static class GameSettings
    {
        const string ShakeKey = "hf.cameraShake";
        const string LangKey = "hf.language";
        const string VolKey = "hf.vol.";

        /// <summary>Temblor de cámara al golpear y recibir golpes (opción de accesibilidad).</summary>
        public static bool CameraShake
        {
            get => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
            set { PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Deriva lenta de la cámara en el menú principal (opción de accesibilidad).</summary>
        public static bool MenuCameraDrift
        {
            get => PlayerPrefs.GetInt("hf.menuDrift", 1) == 1;
            set { PlayerPrefs.SetInt("hf.menuDrift", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Idioma de la interfaz: "es" (por defecto) o "en".</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(LangKey, "es");
            set { PlayerPrefs.SetString(LangKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>Grupos con volumen expuesto en HF_Mixer (VolMaster, VolMusic, VolAmbience, VolSFX, VolUI).</summary>
        public static readonly string[] VolumeGroups = { "Master", "Music", "Ambience", "SFX" };

        /// <summary>Volumen 0..10 de un grupo del mezclador.</summary>
        public static int GetVolume(string group) => PlayerPrefs.GetInt(VolKey + group, group == "Master" ? 8 : 10);

        public static void SetVolume(string group, int steps)
        {
            steps = Mathf.Clamp(steps, 0, 10);
            PlayerPrefs.SetInt(VolKey + group, steps);
            PlayerPrefs.Save();
            ApplyVolume(group);
        }

        /// <summary>Aplica los volúmenes guardados al mezclador (escala perceptual en dB).</summary>
        public static void ApplyVolumes()
        {
            foreach (var g in VolumeGroups) ApplyVolume(g);
        }

        /// <summary>Volumen 0..1 del grupo con curva perceptual.</summary>
        public static float Volume01(string group)
        {
            float k = GetVolume(group) / 10f;
            return k * k;
        }

        // Master va al mezclador (VolMaster); Music/Ambience/SFX escalan las fuentes, porque fijar
        // su parámetro expuesto anularía los snapshots de zona sobre esos mismos grupos.
        static void ApplyVolume(string group)
        {
            if (group == "Master")
            {
                var mixer = AudioService.Mixer;
                if (mixer == null) { AudioListener.volume = Volume01(group); return; }
                float k = GetVolume(group) / 10f;
                mixer.SetFloat("VolMaster", k <= 0.001f ? -80f : 20f * Mathf.Log10(k));
            }
            else AudioService.RefreshLevels();
        }
    }
}
