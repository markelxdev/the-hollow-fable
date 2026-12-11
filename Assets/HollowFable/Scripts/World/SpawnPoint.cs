using System.Collections.Generic;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Punto de aparición del jugador. "default" = entrada de la escena; los santuarios usan su id.</summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        public const string DefaultId = "default";

        static readonly List<SpawnPoint> All = new List<SpawnPoint>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        public string id = DefaultId;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static SpawnPoint Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var s in All)
                if (s.id == id) return s;
            return null;
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.73f, 0.58f, 0.33f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.4f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward);
        }
#endif
    }
}
