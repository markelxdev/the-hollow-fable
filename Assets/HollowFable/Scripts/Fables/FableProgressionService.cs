using System;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Fables
{
    /// <summary>
    /// Desbloqueo lineal estricto por ID (canon V3, Parte IV): P00 siempre; Pn solo si P(n-1) está reparado
    /// (y todos sus predecesores); P01 además exige el Atrio desbloqueado. El desbloqueo se deduce de las
    /// reparaciones guardadas, nunca se guarda aparte: no hay forma de abrir un cuadro por nivel, objeto,
    /// atajo ni moneda.
    /// </summary>
    public static class FableProgressionService
    {
        public static event Action<string> BossResolved;
        public static event Action<string> ConclusionActed;
        public static event Action<string> Repaired;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            BossResolved = null;
            ConclusionActed = null;
            Repaired = null;
        }

        static FableCatalog Catalog => FableCatalog.Current;
        static SaveData Data => GameSession.Instance != null ? GameSession.Instance.Data : null;

        public static bool HubUnlocked => Data != null && Data.hubUnlocked;

        /// <summary>Estado guardado (lo crea si falta). Null si no hay partida.</summary>
        public static FableRuntimeState State(string id)
        {
            var d = Data;
            if (d == null || string.IsNullOrEmpty(id)) return null;
            foreach (var f in d.fables) if (f.id == id) return f;
            var s = new FableRuntimeState(id);
            d.fables.Add(s);
            return s;
        }

        static bool Committed(string id)
        {
            var d = Data;
            if (d == null) return false;
            foreach (var f in d.fables) if (f.id == id) return f.resolutionCommitted;
            return false;
        }

        public static bool IsUnlocked(string id)
        {
            int index = Catalog.IndexOf(id);
            if (index < 0) return false;
            if (index == 0) return true;
            for (int i = 0; i < index; i++)
                if (!Committed(Catalog.fables[i].id)) return false;
            return index != 1 || HubUnlocked;
        }

        public static FrameState FrameStateOf(string id)
        {
            if (!IsUnlocked(id)) return FrameState.Sealed;
            var s = State(id);
            if (s == null) return FrameState.Sealed;
            if (s.resolutionCommitted) return FrameState.Repaired;
            return s.visited ? FrameState.InProgress : FrameState.Open;
        }

        public static void MarkVisited(string id)
        {
            if (!IsUnlocked(id)) return;
            var s = State(id);
            if (s != null) s.visited = true;
        }

        /// <summary>Derrota del encuentro principal: se guarda al momento; no abre ningún cuadro.</summary>
        public static bool MarkBossResolved(string id, string bossId)
        {
            if (!IsUnlocked(id)) return false;
            var s = State(id);
            if (s == null || s.bossResolved) return false;
            s.bossResolved = true;
            if (!string.IsNullOrEmpty(bossId) && !Data.bosses.Contains(bossId)) Data.bosses.Add(bossId);
            BossResolved?.Invoke(id);
            GameSession.Instance.Save();
            return true;
        }

        /// <summary>Acción de conclusión local (campana…). Requiere el encuentro principal resuelto.</summary>
        public static bool ActConclusion(string id)
        {
            if (!IsUnlocked(id)) return false;
            var s = State(id);
            if (s == null || !s.bossResolved) return false;
            if (s.conclusionActed) return true;
            s.conclusionActed = true;
            ConclusionActed?.Invoke(id);
            GameSession.Instance.Save();
            return true;
        }

        /// <summary>
        /// Confirma la reparación al cruzar la salida: concede el Sello (una sola vez) y, con ello,
        /// abre exactamente el siguiente cuadro. Tras P00 se desbloquea el Atrio.
        /// </summary>
        public static bool CommitResolution(string id)
        {
            if (!IsUnlocked(id)) return false;
            var s = State(id);
            if (s == null || !s.bossResolved || !s.conclusionActed) return false;
            if (s.resolutionCommitted) return true; // revisitar no concede un sello duplicado
            s.resolutionCommitted = true;
            if (Catalog.IndexOf(id) == 0) Data.hubUnlocked = true;
            Repaired?.Invoke(id);
            GameSession.Instance.Save();
            return true;
        }

        /// <summary>
        /// Flags semánticos del capítulo (Layout JSON / prompt §11) mapeados una sola vez al estado del repo:
        /// la derrota y la conclusión viven en <see cref="FableRuntimeState"/>; el resto son flags de la partida.
        /// </summary>
        public static bool Flag(string id)
        {
            switch (id)
            {
                case "C_BOSS_DEFEATED": return State("P00")?.bossResolved == true;
                case "C_RITE_DONE": return State("P00")?.conclusionActed == true;
                case "V_BOSS_DEFEATED": return State("P01")?.bossResolved == true;
                case "V_ROPE_RELEASED": return State("P01")?.conclusionActed == true;
            }
            return GameSession.Instance != null && GameSession.Instance.HasFlag(id);
        }

        /// <summary>Desbloqueado y con la apertura aún sin presentar en el Atrio (P02 tras liberar la cuerda de P01).</summary>
        public static bool PendingPresentation(string id)
        {
            // P00 no se presenta y P01 lo presenta Maevra en la primera llegada (AtriumIntro).
            if (Catalog.IndexOf(id) < 2 || !IsUnlocked(id)) return false;
            var s = State(id);
            return s != null && !s.presentationShown;
        }

        /// <summary>Marca la apertura como vista (al llegar a salvo al Atrio). Devuelve false si no tocaba.</summary>
        public static bool MarkPresentationShown(string id)
        {
            if (!PendingPresentation(id)) return false;
            State(id).presentationShown = true;
            GameSession.Instance.Save();
            return true;
        }

        /// <summary>Siguiente cuadro en el orden, o null al final.</summary>
        public static FableDefinition Next(string id)
        {
            int i = Catalog.IndexOf(id);
            return i >= 0 && i + 1 < Catalog.fables.Length ? Catalog.fables[i + 1] : null;
        }
    }
}
