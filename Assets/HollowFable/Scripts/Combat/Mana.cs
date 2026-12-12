using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>
    /// Maná: recurso consumible de los hechizos (no es un atributo). No se regenera solo:
    /// se restaura en los santuarios. El máximo lo fija la Magia.
    /// </summary>
    public sealed class Mana : MonoBehaviour
    {
        public float max = 60f;

        public float Value { get; private set; }
        public float Value01 => max > 0f ? Mathf.Clamp01(Value / max) : 0f;

        void Awake() => Value = max;

        public bool TrySpend(float amount)
        {
            if (Value < amount) return false;
            Value -= amount;
            return true;
        }

        public void Set(float value) => Value = Mathf.Clamp(value, 0f, max);

        /// <summary>Cambia el máximo; la diferencia se suma (o resta) al valor actual.</summary>
        public void SetMax(float newMax)
        {
            float delta = newMax - max;
            max = newMax;
            Value = Mathf.Clamp(Value + delta, 0f, max);
        }

        public void Refill() => Value = max;
    }
}
