namespace HollowFable.Player
{
    /// <summary>
    /// Pulsar / mantener del botón de esquiva (V3.3 §02): soltar antes de <see cref="HoldTime"/> es esquiva;
    /// mantenerlo es sprint, y al soltar tras el sprint no se rueda. Una pulsación nunca da las dos cosas.
    /// Usa el reloj de juego que se le pase, no los fotogramas.
    /// </summary>
    public sealed class TapHold
    {
        public const float HoldTime = 0.18f;

        float _pressedAt = -1f;

        /// <summary>Mantenido el tiempo suficiente: sprint (la dirección, el suelo y la estamina los decide el estado).</summary>
        public bool Holding { get; private set; }

        /// <summary>Avanza con el estado del botón; devuelve true en el fotograma en que se suelta un toque.</summary>
        public bool Step(bool pressedThisFrame, bool releasedThisFrame, bool isDown, float now)
        {
            if (pressedThisFrame) _pressedAt = now;
            Holding = isDown && _pressedAt >= 0f && now - _pressedAt >= HoldTime;
            if (!releasedThisFrame) return false;
            bool tap = _pressedAt >= 0f && now - _pressedAt < HoldTime;
            Reset();
            return tap;
        }

        public void Reset()
        {
            _pressedAt = -1f;
            Holding = false;
        }
    }
}
