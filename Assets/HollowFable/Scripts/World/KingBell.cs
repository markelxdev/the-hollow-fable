using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Campana lateral del Patio de la Corona (BELL_A / BELL_B): interrumpe la llamada del Rey.</summary>
    public sealed class KingBell : Interactable
    {
        public KingRite rite;
        public Transform swing;
        float _swing;
        Quaternion _rest;

        public override string Prompt => "Tocar la campana";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && rite != null && rite.BellReady;

        void Start()
        {
            if (swing != null) _rest = swing.localRotation;
        }

        void Update()
        {
            if (swing == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            swing.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 22f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            if (rite == null || !rite.BellReady) return;
            _swing = 1f;
            rite.RingBell(transform.position);
        }
    }
}
