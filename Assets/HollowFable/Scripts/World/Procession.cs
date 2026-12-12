using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Ciclo local de la procesión (V03): ORACIÓN 12 s → AVISO 1,2 s (la campana lejana se balancea y suena)
    /// → MARCHA 10 s (los peregrinos hostiles vuelven a cazar) → ORACIÓN. Empieza cuando el jugador entra en la zona;
    /// la primera vez hace un toque de demostración enseguida. Con P01 reparado el ciclo se detiene en oración.
    /// </summary>
    public sealed class Procession : MonoBehaviour
    {
        public enum Phase { Prayer, Warn, March }

        public const float PrayerTime = 12f, WarnTime = 1.2f, MarchTime = 10f;
        const string DemoFlag = "V_PROCESSION_DEMO";

        public EnemyBrain[] pilgrims;
        [Tooltip("Campana lejana que avisa (se balancea en AVISO).")]
        public Transform bell;
        public float triggerRadius = 24f;
        public string repairedFlag = "V_ROPE_RELEASED";

        public Phase Current { get; private set; } = Phase.Prayer;
        public bool Active { get; private set; }

        float _until, _swing;
        Quaternion _rest;

        void Start()
        {
            if (bell != null) _rest = bell.localRotation;
            HoldAll(1e6f);
        }

        void Update()
        {
            if (FableProgressionService.Flag(repairedFlag))
            {
                if (Current != Phase.Prayer || Active) { Current = Phase.Prayer; Active = false; HoldAll(1e6f); }
                return;
            }
            if (!Active)
            {
                var p = PlayerController.Instance;
                if (p == null || Vector3.Distance(p.transform.position, transform.position) > triggerRadius) return;
                Active = true;
                var s = GameSession.Instance;
                bool demo = s != null && !s.HasFlag(DemoFlag);
                if (demo) { s.SetFlag(DemoFlag); s.Save(); }
                Enter(Phase.Prayer, demo ? 1.5f : PrayerTime);
            }
            else if (Time.time >= _until)
            {
                switch (Current)
                {
                    case Phase.Prayer: Enter(Phase.Warn, WarnTime); break;
                    case Phase.Warn: Enter(Phase.March, MarchTime); break;
                    default: Enter(Phase.Prayer, PrayerTime); break;
                }
            }

            if (bell != null && _swing > 0f)
            {
                _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.6f);
                bell.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 25f * _swing, 0f, 0f);
            }
        }

        /// <summary>Toque manual cercano: fuerza ORACIÓN durante unos segundos y el ciclo sigue después.</summary>
        public void ForcePrayer(float seconds)
        {
            if (FableProgressionService.Flag(repairedFlag)) return;
            Active = true;
            Enter(Phase.Prayer, seconds);
        }

        void Enter(Phase phase, float seconds)
        {
            Current = phase;
            _until = Time.time + seconds;
            switch (phase)
            {
                case Phase.Prayer: HoldAll(seconds + WarnTime); break; // siguen quietos durante el aviso
                case Phase.Warn:
                    _swing = 1f;
                    AudioService.Play(Sfx.Bell, bell != null ? bell.position : transform.position, 0.8f);
                    break;
                case Phase.March: HoldAll(0f); break;
            }
        }

        void HoldAll(float seconds)
        {
            foreach (var p in pilgrims)
                if (p != null && p.isActiveAndEnabled) p.Hold(seconds);
        }
    }
}
