using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Santuario del Silencio: al interactuar abre su menú (Descansar, Mejorar atributos…).
    /// Descansar restaura los tres recursos y los frascos, guarda y hace reaparecer a los enemigos.
    /// Tocarlo lo marca como descubierto (flag "shrine:&lt;id&gt;", para Viajar).
    /// Necesita un SpawnPoint con el mismo id delante.
    /// </summary>
    public sealed class Shrine : Interactable
    {
        public string shrineId = "shrine";
        public string displayName = "Santuario";
        [Tooltip("Llama que parpadea (escala).")]
        public Transform flame;

        Vector3 _flameScale;

        public override string Prompt => "Arrodillarse";

        void Start()
        {
            if (flame != null) _flameScale = flame.localScale;
        }

        void Update()
        {
            if (flame == null) return;
            float f = 1f + Mathf.Sin(Time.time * 13f) * 0.08f + Mathf.Sin(Time.time * 7.3f) * 0.06f;
            flame.localScale = new Vector3(_flameScale.x * (2f - f), _flameScale.y * f, _flameScale.z * (2f - f));
            flame.Rotate(0f, 90f * Time.deltaTime, 0f, Space.Self);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player)
        {
            if (GameSession.Instance != null) GameSession.Instance.SetFlag("shrine:" + shrineId);
            AudioService.Play(Sfx.Shrine);
            ShrineMenu.Open(this);
        }
    }
}
