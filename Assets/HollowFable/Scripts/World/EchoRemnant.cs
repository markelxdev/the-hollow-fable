using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.World
{
    /// <summary>
    /// Ecos perdidos al morir. Hay uno por escena (oculto); se coloca donde caíste.
    /// Si mueres antes de recogerlos, se pierden para siempre.
    /// </summary>
    public sealed class EchoRemnant : Interactable
    {
        static EchoRemnant _instance;

        public GameObject visual;

        public override string Prompt => "Recuperar ecos";

        void Awake() => _instance = this;

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Start() => Apply();

        void Update()
        {
            if (visual != null && visual.activeSelf) visual.transform.Rotate(0f, 120f * Time.deltaTime, 0f);
        }

        public static void Refresh()
        {
            if (_instance != null) _instance.Apply();
        }

        void Apply()
        {
            var d = GameSession.Instance != null ? GameSession.Instance.Data : null;
            bool here = d != null && d.hasRemnant && d.remnantScene == SceneManager.GetActiveScene().name;
            if (visual != null) visual.SetActive(here);
            if (here) transform.position = d.remnantPosition;
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && visual != null && visual.activeSelf;

        public override void Interact(PlayerController player)
        {
            int n = GameSession.Instance != null ? GameSession.Instance.CollectRemnant() : 0;
            AudioService.Play(Sfx.Pickup);
            HUDMessages.Show(Loc.F("Recuperas {0} ecos.", n));
            if (visual != null) visual.SetActive(false);
        }
    }
}
