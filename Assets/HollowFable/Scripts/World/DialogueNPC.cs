using System;
using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Personaje con preguntas (Osric, la aldeana, el pastor). Abre con un saludo (o el que toque según flags),
    /// ofrece las preguntas disponibles y nunca encierra: Despedirse o Cancelar cierran. Una pregunta puede poner
    /// un flag y dar Ecos una sola vez.
    /// </summary>
    public sealed class DialogueNPC : Interactable
    {
        [Serializable]
        public class Topic
        {
            public string label;
            [TextArea] public string line;
            [Tooltip("Solo aparece con este flag.")] public string requires;
            [Tooltip("Desaparece con este flag.")] public string hiddenIf;
            [Tooltip("Flag que pone al preguntarla.")] public string sets;
            public int echoes;
        }

        [Serializable]
        public class Override
        {
            public string flag;
            [TextArea] public string line;
        }

        public string displayName = "Desconocido";
        public string verb = "Hablar";
        public string metFlag;
        [TextArea] public string greeting;
        [Tooltip("Saludo en visitas posteriores (si vacío, el mismo).")]
        [TextArea] public string repeat;
        [Tooltip("Saludos que sustituyen a los anteriores si se cumple su flag (el primero que cumpla).")]
        public Override[] overrides = new Override[0];
        public Topic[] topics = new Topic[0];

        public override string Prompt => verb;

        /// <summary>Flag o varios unidos con «+» (todos deben cumplirse).</summary>
        static bool All(string flags)
        {
            foreach (var f in flags.Split('+'))
                if (!FableProgressionService.Flag(f.Trim())) return false;
            return true;
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            string open = greeting;
            if (!string.IsNullOrEmpty(metFlag) && s.HasFlag(metFlag) && !string.IsNullOrEmpty(repeat)) open = repeat;
            foreach (var o in overrides)
                if (All(o.flag)) { open = o.line; break; }
            if (!string.IsNullOrEmpty(metFlag) && !s.HasFlag(metFlag))
            {
                s.SetFlag(metFlag);
                s.Save();
            }
            Show(open);
        }

        void Show(string line)
        {
            var visible = new List<Topic>();
            foreach (var t in topics)
                if ((string.IsNullOrEmpty(t.requires) || FableProgressionService.Flag(t.requires))
                    && (string.IsNullOrEmpty(t.hiddenIf) || !FableProgressionService.Flag(t.hiddenIf)))
                    visible.Add(t);
            var labels = new string[visible.Count + 1];
            for (int i = 0; i < visible.Count; i++) labels[i] = visible[i].label;
            labels[visible.Count] = "Despedirse";
            ChoiceMenu.Speak(displayName, line, labels, i => { if (i >= 0 && i < visible.Count) Ask(visible[i]); });
        }

        void Ask(Topic t)
        {
            var s = GameSession.Instance;
            if (!string.IsNullOrEmpty(t.sets) && !s.HasFlag(t.sets))
            {
                s.SetFlag(t.sets);
                if (t.echoes > 0) s.AddEchoes(t.echoes);
                s.Save();
            }
            Show(t.line);
        }
    }
}
