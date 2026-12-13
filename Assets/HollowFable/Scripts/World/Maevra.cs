using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Maevra (H00). A menos de 5 m se gira hacia el jugador y dice su primera línea; con Interactuar, las
    /// respuestas silenciosas. Cerrar el diálogo no encierra a nadie: la línea esencial se repite. Tras la frase
    /// central queda el hecho K_PORTALS_REAL. Al volver con P01 reparado, dos líneas de retorno (una vez).
    /// </summary>
    public sealed class Maevra : Interactable
    {
        public const string Greeted = "MAEVRA_GREETED", PortalsReal = "K_PORTALS_REAL", ReturnedP01 = "MAEVRA_RETURN_P01";

        const string M01 = "«No esperaba que nadie atravesara ese marco».";
        const string M02 = "«Un refugio. Aquello era una capilla, no un sueño. Algo allí no sabía terminar. Tú has dejado que terminara».";
        const string M03 = "«Hay otros lugares. Los llamamos fábulas porque nadie ha podido llevarlos más allá de la misma página. Si vuelves de ellos, la mesa seguirá aquí».";
        const string Name = "«No puedo darte uno que no me pertenece».";
        const string Todo = "«Busca un camino que no pueda continuar. Averigua qué lo detiene».";
        const string BeforeP01 = "«El cuadro de las campanas ya no está cubierto».";
        const string Return1 = "«Has vuelto. Mira el marco. No estaba así cuando partiste».";
        const string Return2 = "«El camino ha vuelto a abrirse. Ahora escucha lo que dicen los árboles».";

        static readonly string[] Silent = { "¿Dónde estoy?", "¿Qué era ese lugar?", "No responder" };
        static readonly string[] Topics = { "¿Mi nombre?", "¿Qué debo hacer?", "Despedirse" };
        static readonly string[] Next = { "…" };

        bool _approached;

        public override string Prompt => "Hablar";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        static bool P01Repaired => FableProgressionService.State("P01").resolutionCommitted;

        void Update()
        {
            var p = PlayerController.Instance;
            if (p == null) return;
            Vector3 to = p.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 25f || to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 2.5f * Time.deltaTime); // gesto mínimo
            if (_approached || MenuState.AnyOpen) return;
            _approached = true;
            var s = GameSession.Instance;
            if (s == null) return;
            if (!s.HasFlag(Greeted))
            {
                s.SetFlag(Greeted);
                s.Save();
                Say(M01);
            }
            else if (P01Repaired && !s.HasFlag(ReturnedP01)) Say(Return1);
        }

        static void Say(string line) => HUDMessages.Show(Loc.T("Maevra") + ": " + Loc.T(line), 4.5f);

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (!s.HasFlag(PortalsReal))
            {
                ChoiceMenu.Speak("Maevra", M01, Silent, i => { if (i >= 0) Central(); });
                return;
            }
            if (P01Repaired && !s.HasFlag(ReturnedP01))
            {
                ChoiceMenu.Speak("Maevra", Return1, Next, i =>
                {
                    s.SetFlag(ReturnedP01);
                    s.Save();
                    if (i >= 0) Talk(Return2);
                });
                return;
            }
            Talk(P01Repaired ? Return2 : FableProgressionService.IsUnlocked("P01") ? BeforeP01 : M03);
        }

        /// <summary>Todas las respuestas llevan a M02 (no gastan nada ni cambian nada más).</summary>
        static void Central()
        {
            var s = GameSession.Instance;
            s.SetFlag(Greeted);
            s.SetFlag(PortalsReal);
            s.Save();
            ChoiceMenu.Speak("Maevra", M02, Next, i => { if (i >= 0) Talk(M03); });
        }

        static void Talk(string line) =>
            ChoiceMenu.Speak("Maevra", line, Topics, i =>
            {
                if (i == 0) Talk(Name);
                else if (i == 1) Talk(Todo);
            }, line == Todo ? 1 : 0);
    }
}
