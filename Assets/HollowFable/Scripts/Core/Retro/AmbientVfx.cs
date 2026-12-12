using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>Efecto de ambiente fijo de la escena: llama y brasas de un fuego, o polvo de estrellas.</summary>
    public sealed class AmbientVfx : MonoBehaviour
    {
        public enum Kind { Fire, Stardust }

        public Kind kind = Kind.Fire;
        [Tooltip("Fuego: tamaño de la llama. Polvo: partículas por segundo.")]
        public float amount = 1f;
        public Vector3 box = new Vector3(20f, 6f, 20f);
        public Color colorA = new Color(0.64f, 0.67f, 0.91f);
        public Color colorB = new Color(0.72f, 0.87f, 0.96f);

        void Start()
        {
            if (kind == Kind.Fire) VfxService.AttachFire(transform, amount);
            else VfxService.AttachMotes(transform, box, amount, colorA, colorB);
        }
    }
}
