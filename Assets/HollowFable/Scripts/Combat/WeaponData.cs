using System;
using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>Fases de un ataque con compromiso de animación.</summary>
    [Serializable]
    public sealed class AttackData
    {
        public float damage = 20f;
        public float poiseDamage = 15f;
        public float staminaCost = 15f;
        [Tooltip("Preparación: el ataque ya está comprometido.")]
        public float windup = 0.3f;
        [Tooltip("Ventana en la que el arma golpea.")]
        public float active = 0.14f;
        [Tooltip("Recuperación vulnerable.")]
        public float recovery = 0.4f;
        [Tooltip("Desde qué fracción de la recuperación se puede encadenar/esquivar.")]
        [Range(0f, 1f)] public float cancelAt = 0.5f;
        public float reach = 1.5f;
        public float radius = 0.8f;
        [Tooltip("Avance durante el golpe (m).")]
        public float lunge = 0.6f;
        public float lucidityDrain;

        public float Total => windup + active + recovery;
    }

    /// <summary>Datos de arma (ScriptableObject, separado de la lógica).</summary>
    [CreateAssetMenu(menuName = "Hollow Fable/Arma", fileName = "NuevaArma")]
    public sealed class WeaponData : ScriptableObject
    {
        public string displayName = "Espada hueca";
        [TextArea] public string description;
        public AttackData light = new AttackData();
        public AttackData heavy = new AttackData
        {
            damage = 42f, poiseDamage = 35f, staminaCost = 30f,
            windup = 0.6f, active = 0.18f, recovery = 0.6f, reach = 1.7f, radius = 0.95f, lunge = 0.9f,
        };
    }
}
