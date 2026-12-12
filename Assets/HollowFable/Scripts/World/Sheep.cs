using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Oveja esquelética del prado (V05), pacífica. Al oír la campana del pastor camina hasta el cercado; cada llegada
    /// guarda su ID (SHEEP:&lt;id&gt;), así que no cuenta dos veces. Con las tres: 100 Ecos y SHEEP_REUNITED.
    /// </summary>
    public sealed class Sheep : MonoBehaviour
    {
        public const string Prefix = "SHEEP:", Reunited = "SHEEP_REUNITED";
        public const int Total = 3;
        public static readonly List<Sheep> All = new List<Sheep>();

        public string sheepId;
        [Tooltip("Su sitio dentro del cercado.")]
        public Vector3 pen;
        public float speed = 1.8f;

        public bool Called { get; private set; }
        public bool Home => GameSession.Instance != null && GameSession.Instance.HasFlag(Prefix + sheepId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            if (Home) transform.position = pen;
        }

        public static void Call(Vector3 from, float radius)
        {
            foreach (var s in All)
                if (!s.Home && Vector3.Distance(s.transform.position, from) <= radius) s.Called = true;
        }

        void Update()
        {
            if (!Called) return;
            Vector3 to = pen - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.4f)
            {
                Called = false;
                Arrive();
                return;
            }
            Vector3 next = transform.position + to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
            if (Physics.Raycast(next + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) next.y = hit.point.y;
            transform.SetPositionAndRotation(next, Quaternion.LookRotation(to));
        }

        void Arrive()
        {
            var s = GameSession.Instance;
            if (s == null || Home) return;
            s.SetFlag(Prefix + sheepId);
            int home = 0;
            foreach (var f in s.Data.flags) if (f.StartsWith(Prefix)) home++;
            if (home >= Total && !s.HasFlag(Reunited))
            {
                s.SetFlag(Reunited);
                s.AddEchoes(100);
                HUDMessages.ShowItem("Pastor de Hueso", Loc.T("«Ya recuerdan dónde dormir».") + " · " + Loc.F("{0} ecos", 100));
            }
            s.Save();
        }
    }
}
