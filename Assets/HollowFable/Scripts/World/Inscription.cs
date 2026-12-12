using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Texto legible del mundo (epitafio, códice, letrero): se lee con Interactuar.</summary>
    public sealed class Inscription : Interactable
    {
        public string title = "Inscripción";
        [TextArea] public string text;
        public string verb = "Leer";
        [Tooltip("Registro: al leerlo queda en Testimonios del libro de la Mesa.")]
        public bool record;

        public override string Prompt => verb;

        public override void Interact(PlayerController player)
        {
            HUDMessages.ShowItem(title, text, 7f);
            var s = HollowFable.Core.GameSession.Instance;
            if (!record || s == null || s.HasFlag(MarginBook.LogPrefix + title)) return;
            s.SetFlag(MarginBook.LogPrefix + title);
            s.Save();
        }
    }
}
