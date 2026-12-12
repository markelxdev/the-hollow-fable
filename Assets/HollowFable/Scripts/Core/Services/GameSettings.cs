using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>Preferencias del jugador que no van en la partida (PlayerPrefs).</summary>
    public static class GameSettings
    {
        const string ShakeKey = "hf.cameraShake";

        /// <summary>Temblor de cámara al golpear y recibir golpes (opción de accesibilidad).</summary>
        public static bool CameraShake
        {
            get => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
            set { PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
