using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Congelación breve del juego al conectar un golpe (30–55 ms, tiempo real): da peso al impacto.
    /// Baja Time.timeScale casi a cero y lo restaura sin depender del propio tiempo escalado.
    /// Golpes seguidos alargan la congelación hasta la más larga pedida, nunca la acumulan.
    /// </summary>
    public sealed class HitStop : MonoBehaviour
    {
        public const float Light = 0.035f;
        public const float Heavy = 0.055f;
        public const float Parry = 0.05f;
        public const float Hurt = 0.03f;

        const float FrozenScale = 0.02f;
        static HitStop _instance;

        /// <summary>Escala de tiempo a la que se vuelve tras congelar (0 con la pausa abierta).</summary>
        public static float BaseScale = 1f;
        float _until = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; BaseScale = 1f; }

        /// <summary>Último inicio de una congelación (tiempo real), para pruebas.</summary>
        public static float LastFreezeAt { get; private set; } = -1f;

        void Awake() => _instance = this;

        public static void Freeze(float seconds)
        {
            if (_instance == null) return;
            seconds = Mathf.Clamp(seconds, 0f, 0.08f);
            float end = Time.realtimeSinceStartup + seconds;
            if (end <= _instance._until) return;
            _instance._until = end;
            LastFreezeAt = Time.realtimeSinceStartup;
            Time.timeScale = FrozenScale;
        }

        void Update()
        {
            if (_until < 0f) return;
            if (Time.realtimeSinceStartup >= _until)
            {
                _until = -1f;
                Time.timeScale = BaseScale;
            }
        }

        void OnDisable()
        {
            if (_until >= 0f) Time.timeScale = BaseScale;
            _until = -1f;
        }
    }
}
