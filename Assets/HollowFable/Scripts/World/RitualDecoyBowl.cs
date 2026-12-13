using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Cuencos rituales laterales de la Catedral Violeta (C07: BOWL_1 y BOWL_2).
    /// Al golpearlos resuenan y distraen al Sacristán Ciego durante 2,5 s con enfriamiento de 12 s.
    /// </summary>
    public sealed class RitualDecoyBowl : Interactable
    {
        public EnemyBrain targetBoss;
        public Transform bowlMesh;
        public float distractSeconds = 2.5f;
        public float cooldown = 12f;

        float _readyAt;
        float _ring;
        Vector3 _baseScale = Vector3.one;

        public override string Prompt => "Hacer sonar el cuenco";

        void Start()
        {
            if (bowlMesh != null) _baseScale = bowlMesh.localScale;
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && Time.time >= _readyAt && !MenuState.AnyOpen;

        void Update()
        {
            if (bowlMesh == null || _ring <= 0f) return;
            _ring = Mathf.MoveTowards(_ring, 0f, Time.deltaTime * 0.9f);
            float w = 1f + Mathf.Sin(Time.time * 28f) * 0.045f * _ring;
            bowlMesh.localScale = new Vector3(_baseScale.x * w, _baseScale.y / w, _baseScale.z * w);
        }

        public override void Interact(PlayerController player)
        {
            _readyAt = Time.time + cooldown;
            _ring = 1f;
            AudioService.Play(Sfx.Bell, transform.position);
            if (targetBoss != null && targetBoss.isActiveAndEnabled && !targetBoss.Vitals.IsDead)
            {
                targetBoss.Hold(distractSeconds, transform.position);
                HUDMessages.Show("El bronce resuena en la nave. El Sacristán vuelve el rostro hacia el sonido.");
            }
            else
            {
                HUDMessages.Show("El cuenco vibra con una nota hueca.");
            }
        }
    }
}
