using HollowFable.Core;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Muestra sus hijos sólo dentro de un rango de Lucidez. Sirve para las
    /// "entradas imposibles", enemigos extraños y secretos del Umbral del Sueño
    /// (o al revés: puentes que sólo existen mientras estás lúcido).
    /// </summary>
    public sealed class LucidityGate : MonoBehaviour
    {
        [Range(0f, 100f)] public float minLucidity;
        [Range(0f, 100f)] public float maxLucidity = 39f;

        bool _visible = true;
        bool _initialized;

        void Start() => Apply(true);

        void Update() => Apply(false);

        void Apply(bool force)
        {
            float l = GameSession.Instance != null ? GameSession.Instance.Lucidity : 80f;
            bool visible = l >= minLucidity && l <= maxLucidity;
            if (!force && _initialized && visible == _visible) return;

            if (_initialized && visible && !_visible && PlayerController.Instance != null &&
                Vector3.Distance(PlayerController.Instance.transform.position, transform.position) < 25f)
                AudioService.Play(Sfx.Whisper, transform.position, 0.8f);

            _visible = visible;
            _initialized = true;
            foreach (Transform child in transform) child.gameObject.SetActive(visible);
        }
    }
}
