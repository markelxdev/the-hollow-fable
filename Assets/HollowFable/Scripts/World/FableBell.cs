using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Acción de conclusión de P00: la campana funeraria pequeña del altar. Bloqueada por el oficio
    /// mientras el encuentro principal siga sin resolver. Al tocarla se abre el pasaje tras el altar
    /// (el estado se guarda: si el jugador vuelve más tarde, pasaje y campana siguen así).
    /// La fábula NO se repara aquí: eso ocurre al confirmar la salida por el marco.
    /// </summary>
    public sealed class FableBell : Interactable
    {
        public string fableId = "P00";
        [Tooltip("Muro que oculta el pasaje; se desactiva al tocar la campana.")]
        public GameObject passageWall;
        [Tooltip("Objetos que aparecen al tocarla (dibujo legible, luz del pasaje, marco…).")]
        public GameObject[] revealed = new GameObject[0];
        public Transform bell;
        public string verb = "Tocar la campana";
        [TextArea] public string lockedText = "El oficio la retiene. Algo aún vela junto al altar.";
        [TextArea] public string doneText = "La campana ya no llama a nadie.";
        public string actedTitle = "Última campanada";
        [TextArea] public string actedText = "Las velas dejan de parpadear al mismo ritmo. Un dibujo en la pared se vuelve legible: una puerta con un paisaje dentro.";
        [Tooltip("P01: la acción de conclusión confirma también la reparación (cuerda mayor).")]
        public bool commitNow;

        float _swing;

        public override string Prompt => verb;

        void Start() => Apply(Acted);

        bool Acted
        {
            get
            {
                var s = FableProgressionService.State(fableId);
                return s != null && s.conclusionActed;
            }
        }

        void Apply(bool open)
        {
            if (passageWall != null) passageWall.SetActive(!open);
            foreach (var r in revealed) if (r != null) r.SetActive(open);
        }

        void Update()
        {
            if (bell == null) return;
            _swing = Mathf.MoveTowards(_swing, 0f, Time.deltaTime * 0.5f);
            bell.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 22f * _swing, 0f, 0f);
        }

        public override void Interact(PlayerController player)
        {
            var s = FableProgressionService.State(fableId);
            if (s == null) return;
            _swing = 1f;
            AudioService.Play(Sfx.Bell, transform.position);
            if (!s.bossResolved)
            {
                HUDMessages.Show(lockedText);
                return;
            }
            if (s.conclusionActed)
            {
                HUDMessages.Show(doneText);
                return;
            }
            FableProgressionService.ActConclusion(fableId);
            if (fableId == "P00" && GameSession.Instance != null)
            {
                GameSession.Instance.SetFlag("K_P00_END_INTERRUPTED");
                GameSession.Instance.Save();
            }
            if (commitNow) FableProgressionService.CommitResolution(fableId);
            Apply(true);
            HUDMessages.Flash(0.25f);
            HUDMessages.ShowItem(actedTitle, actedText);
        }
    }
}
