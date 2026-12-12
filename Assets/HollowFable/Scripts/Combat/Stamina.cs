using UnityEngine;

namespace HollowFable.Combat
{
    /// <summary>
    /// Estamina: cada acción la consume; se regenera tras un breve retardo.
    /// Se puede actuar mientras quede algo (puede quedar en negativo, como en los soulslike).
    /// </summary>
    public sealed class Stamina : MonoBehaviour
    {
        public float max = 100f;
        public float regenPerSecond = 38f;
        public float regenDelay = 0.6f;

        public float Value { get; private set; }
        public float Value01 => Mathf.Clamp01(Value / max);
        public bool CanAct => Value > 0f;

        float _lastUse = -100f;

        void Awake() => Value = max;

        void Update()
        {
            if (Time.time - _lastUse >= regenDelay)
                Value = Mathf.Min(max, Value + regenPerSecond * Time.deltaTime);
        }

        public bool TrySpend(float amount)
        {
            if (!CanAct) return false;
            Value -= amount;
            if (Value < -max * 0.3f) Value = -max * 0.3f;
            _lastUse = Time.time;
            return true;
        }

        /// <summary>Consumo continuo (correr). Devuelve false si se agotó.</summary>
        public bool Drain(float perSecond)
        {
            if (Value <= 0f) return false;
            Value -= perSecond * Time.deltaTime;
            _lastUse = Time.time;
            return true;
        }

        public void Refill() => Value = max;

        public void Set(float value) => Value = Mathf.Clamp(value, -max * 0.3f, max);

        /// <summary>Cambia el máximo; la diferencia se suma (o resta) al valor actual.</summary>
        public void SetMax(float newMax)
        {
            float delta = newMax - max;
            max = newMax;
            Value = Mathf.Min(max, Value + delta);
        }
    }
}
