using System.Collections;
using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    public sealed class ChainDecoyPull : Interactable
    {
        public MuteChainGalleryController gallery;
        public float decoySeconds = 2.5f;
        public float cooldownSeconds = 12f;
        public Transform chainMesh;

        float _cooldown;
        float _swing;

        public override string Prompt => "Tirar de cadena señuelo";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && _cooldown <= 0f;

        void Update()
        {
            if (_cooldown > 0f) _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
            if (chainMesh != null && _swing > 0f)
            {
                _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.6f);
                chainMesh.localEulerAngles = new Vector3(Mathf.Sin(Time.time * 11f) * 14f * _swing, 0f, 0f);
            }
        }

        public override void Interact(PlayerController player)
        {
            if (_cooldown > 0f) return;
            _cooldown = cooldownSeconds;
            _swing = 1f;
            AudioService.Play(Sfx.Bell, transform.position, 1.35f);
            if (gallery != null && gallery.sentries != null)
            {
                foreach (var s in gallery.sentries)
                {
                    if (s == null || s.Vitals == null || s.Vitals.IsDead) continue;
                    if (Vector3.Distance(s.transform.position, transform.position) <= 28f)
                        s.Hold(decoySeconds, transform.position);
                }
            }
            HUDMessages.Show("El tintineo lejano desvía la atención de los coristas.");
        }
    }
}
