using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Mecanismo que activa un flag persistente (campana menor, palanca de atajo, ascensor…):
    /// queda accionado para siempre y guarda al momento. Si <see cref="decoyRadius"/> &gt; 0 (campana menor C_BELL),
    /// tras abrir la reja puede volverse a tañer como señuelo acústico respetando <see cref="cooldownSeconds"/>.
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

        [Header("Señuelo acústico opcional (C_BELL en C03)")]
        public float decoyRadius;
        public float decoySeconds = 5f;
        public float cooldownSeconds = 8f;

        Quaternion _rest;
        float _swing;
        float _cooldownRemaining;

        bool On => FableProgressionService.Flag(flagId);
        public bool InCooldown => _cooldownRemaining > 0f;

        public override string Prompt => verb;

        void Start()
        {
            if (moving == null) return;
            _rest = moving.localRotation;
            if (On && !bell) moving.localRotation = _rest * Quaternion.Euler(onEuler);
        }

        public override bool CanInteract(PlayerController player)
        {
            if (!base.CanInteract(player)) return false;
            if (_cooldownRemaining > 0f) return false;
            return !On || decoyRadius > 0f;
        }

        void Update()
        {
            if (_cooldownRemaining > 0f) _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - Time.deltaTime);
            if (!bell || moving == null || _swing <= 0f) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            moving.localRotation = _rest * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 22f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            if (GameSession.Instance == null || _cooldownRemaining > 0f) return;
            bool firstTime = !On;
            if (!firstTime && decoyRadius <= 0f) return;

            if (firstTime)
            {
                GameSession.Instance.SetFlag(flagId);
                GameSession.Instance.Save();
            }

            if (decoyRadius > 0f)
            {
                _cooldownRemaining = Mathf.Max(0.1f, cooldownSeconds);
                foreach (var e in EnemyBrain.All)
                {
                    if (e == null || e.Vitals == null || e.Vitals.IsDead || e.GetComponent<BossEncounter>() != null) continue;
                    if (Mathf.Abs(e.transform.position.y - transform.position.y) > 10f) continue;
                    if (Vector3.Distance(e.transform.position, transform.position) <= decoyRadius)
                        e.Hold(decoySeconds, transform.position);
                }
            }

            if (bell)
            {
                _swing = 1f;
                AudioService.Play(Sfx.Bell, transform.position);
            }
            else
            {
                if (moving != null) moving.localRotation = _rest * Quaternion.Euler(onEuler);
                AudioService.Play(Sfx.Gate, transform.position);
            }

            HUDMessages.Show(firstTime ? doneMessage : "El eco del bronce atrae a quienes rondan el osario.");
        }
    }
}
