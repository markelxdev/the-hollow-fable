using HollowFable.Core;
using HollowFable.Fables;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Bloqueo físico de un enlace del layout (reja, niebla, puerta sellada) que desaparece cuando el flag
    /// <see cref="gateId"/> está en la partida. Sin interacción: lo abre el mecanismo que pone el flag.
    /// </summary>
    public sealed class FlagGate : MonoBehaviour
    {
        public string gateId;
        [Tooltip("Lo que se aparta al abrir (barrotes y su collider).")]
        public GameObject blocker;
        [Tooltip("Al revés: el objeto aparece cuando se cumple el flag (vela nueva, señal).")]
        public bool showWhenOpen;

        void Update()
        {
            bool open = FableProgressionService.Flag(gateId);
            bool show = open == showWhenOpen;
            if (blocker != null && blocker.activeSelf != show) blocker.SetActive(show);
        }

        // Estado de prueba del blockout (bloque B): abrir sin el mecanismo que aún no existe.
        [ContextMenu("Test: abrir (pone el flag)")]
        void TestOpen() => GameSession.Instance?.SetFlag(gateId);
    }
}
