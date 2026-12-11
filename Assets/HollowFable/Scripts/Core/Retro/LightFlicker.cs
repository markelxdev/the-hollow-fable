using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Parpadeo suave de fuego para luces puntuales (antorchas, braseros, faroles)
    /// y su destello aditivo. Desfase aleatorio para que no latan al unísono.
    /// </summary>
    public sealed class LightFlicker : MonoBehaviour
    {
        public Light target;
        [Tooltip("Destello aditivo (billboard) que acompaña a la llama.")]
        public Transform glow;
        [Range(0f, 0.6f)] public float amount = 0.18f;
        public float speed = 1f;

        float _base;
        Vector3 _glowScale;
        float _seed;

        void Awake()
        {
            if (target == null) target = GetComponent<Light>();
            if (target != null) _base = target.intensity;
            if (glow != null) _glowScale = glow.localScale;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float t = (Time.time + _seed) * speed;
            float f = 1f + (Mathf.PerlinNoise(t * 3.1f, _seed) - 0.5f) * 2f * amount + Mathf.Sin(t * 17f) * amount * 0.2f;
            if (target != null) target.intensity = _base * f;
            if (glow != null) glow.localScale = _glowScale * (0.92f + 0.08f * f);
        }
    }
}
