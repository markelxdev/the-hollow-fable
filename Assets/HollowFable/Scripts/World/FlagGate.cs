using HollowFable.Core;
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

        void Update()
        {
            bool open = GameSession.Instance != null && GameSession.Instance.HasFlag(gateId);
            if (blocker != null && blocker.activeSelf == open) blocker.SetActive(!open);
        }

        // Estado de prueba del blockout (bloque B): abrir sin el mecanismo que aún no existe.
        [ContextMenu("Test: abrir (pone el flag)")]
        void TestOpen() => GameSession.Instance?.SetFlag(gateId);
    }
}
