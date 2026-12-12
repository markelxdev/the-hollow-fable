using System;

namespace HollowFable.Fables
{
    /// <summary>Estado visible del marco en el Atrio (canon V3).</summary>
    public enum FrameState
    {
        Sealed,     // SELLADO: no se puede entrar
        Open,       // ABIERTO: aún no se ha entrado
        InProgress, // EN CURSO: visitado, sin conclusión
        Repaired,   // REPARADO: conclusión confirmada (Sello del Margen)
    }

    /// <summary>
    /// Estado de partida de una fábula. La derrota del encuentro principal (<see cref="bossResolved"/>)
    /// se guarda aparte de la reparación (<see cref="resolutionCommitted"/>): vencer al jefe no abre nada.
    /// </summary>
    [Serializable]
    public sealed class FableRuntimeState
    {
        public string id;
        public bool visited;
        /// <summary>Encuentro principal vencido o resuelto (se guarda en el momento).</summary>
        public bool bossResolved;
        /// <summary>Acción de conclusión hecha (p. ej. tocar la campana), salida aún sin confirmar.</summary>
        public bool conclusionActed;
        /// <summary>Reparación confirmada: concede el Sello y abre exactamente el siguiente cuadro.</summary>
        public bool resolutionCommitted;
        /// <summary>Apertura de este cuadro ya presentada en el Atrio (una sola vez; aparte de estar desbloqueado).</summary>
        public bool presentationShown;

        public FableRuntimeState() { }
        public FableRuntimeState(string id) { this.id = id; }
    }
}
