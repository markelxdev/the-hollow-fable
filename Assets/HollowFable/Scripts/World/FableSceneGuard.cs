using System.Collections;
using HollowFable.Core;
using HollowFable.Fables;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Guardián de escena: si se llega a la escena de un cuadro todavía sellado (acceso directo,
    /// recarga de un guardado antiguo, depuración…), devuelve al jugador a un lugar válido.
    /// En el Atrio exige el Atrio desbloqueado. Además marca la fábula como visitada.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class FableSceneGuard : MonoBehaviour
    {
        [Tooltip("ID de la fábula de esta escena; vacío = el Atrio.")]
        public string fableId = "P00";

        public static bool Redirecting { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Redirecting = false;

        void Start()
        {
            Redirecting = false;
            if (GameSession.Instance == null) return;
            bool atrium = string.IsNullOrEmpty(fableId);
            bool allowed = atrium ? FableProgressionService.HubUnlocked : FableProgressionService.IsUnlocked(fableId);
            if (allowed)
            {
                if (!atrium) FableProgressionService.MarkVisited(fableId);
                return;
            }

            Redirecting = true;
            Debug.LogWarning("[Fábulas] Acceso bloqueado a " + (atrium ? "el Atrio" : fableId) + ": se devuelve al jugador.");
            UI.HUDMessages.Show(atrium ? "Ese lugar aún no te pertenece." : "El cuadro sigue sellado.");
            StartCoroutine(Redirect());
        }

        IEnumerator Redirect()
        {
            // La transición que trajo aquí sigue activa un fotograma: se espera a que termine.
            while (SceneTransition.IsBusy) yield return null;
            if (FableProgressionService.HubUnlocked)
                SceneTransition.Load(FableCatalog.AtriumScene, "atrium_center");
            else
                SceneTransition.Load("PrototypeArena", SpawnPoint.DefaultId);
        }
    }
}
