using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Mecanismo de un solo uso que pone un flag persistente (campana menor, palanca de atajo, ascensor…):
    /// queda accionado para siempre y guarda al momento. Repetir no cambia nada.
    /// </summary>
    public sealed class FlagSwitch : Interactable
    {
        public string flagId;
        public string verb = "Tirar de la palanca";
        public string doneMessage = "Algo se ha abierto a lo lejos.";
        [Tooltip("Pieza que gira al accionarlo (palanca o campana) y el giro final.")]
        public Transform moving;
        public Vector3 onEuler = new Vector3(0f, 0f, -60f);
        public bool bell;

        Quaternion _rest;
        float _swing;

        bool On => FableProgressionService.Flag(flagId);

        public override string Prompt => verb;

        void Start()
        {
            if (moving == null) return;
            _rest = moving.localRotation;
            if (On && !bell) moving.localRotation = _rest * Quaternion.Euler(onEuler);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !On;

        void Update()
        {
            if (!bell || moving == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            moving.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 22f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            if (On || GameSession.Instance == null) return;
            GameSession.Instance.SetFlag(flagId);
            GameSession.Instance.Save();
            if (bell) { _swing = 1f; AudioService.Play(Sfx.Bell, transform.position); }
            else
            {
                if (moving != null) moving.localRotation = _rest * Quaternion.Euler(onEuler);
                AudioService.Play(Sfx.Gate, transform.position);
            }
            HUDMessages.Show(doneMessage);
        }
    }
}
