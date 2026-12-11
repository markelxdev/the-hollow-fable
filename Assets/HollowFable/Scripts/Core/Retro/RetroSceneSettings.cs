using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Iluminación "horneada" y niebla base de la escena. LucidityDirector la modula
    /// según la Lucidez. Una por escena.
    /// </summary>
    public sealed class RetroSceneSettings : MonoBehaviour
    {
        public static RetroSceneSettings Current { get; private set; }

        [Header("Niebla de distancia (opaca)")]
        public Color fogColor = new Color32(0x30, 0x14, 0x5E, 255);
        public float fogStart = 12f;
        public float fogEnd = 55f;

        [Header("Vertex shading")]
        public Vector3 lightDirection = new Vector3(-0.4f, -1f, 0.3f);
        public Color lightColor = new Color(0.85f, 0.78f, 0.7f);
        public Color ambient = new Color(0.22f, 0.18f, 0.3f);

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this) Current = null;
        }
    }
}
