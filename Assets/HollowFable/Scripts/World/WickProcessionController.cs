using System.Collections;
using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    public sealed class WickProcessionController : MonoBehaviour
    {
        public const string CompleteFlag = "Q2_NICHE";
        public const string LogTitle = "P00-L04 · Procesión sumergida";
        public const string LogText = "«Las pequeñas siguieron andando cuando el agua dejó de empujar.»";
        public static readonly string[] RequiredFlags = { "Q2_D1", "Q2_D2", "Q2_F1", "Q2_F2", "Q2_F3", "Q2_CLEAR" };

        public Vector3[] waypoints = new Vector3[0];
        public Transform[] escortWicks = new Transform[0];
        public float speed = 1.9f;

        float[] _progress;

        void Start()
        {
            if (escortWicks == null) return;
            _progress = new float[escortWicks.Length];
            bool done = FableProgressionService.Flag(CompleteFlag);
            for (int i = 0; i < escortWicks.Length; i++)
            {
                _progress[i] = done ? Mathf.Max(0, waypoints.Length - 1) : -i * 0.35f;
                if (done && escortWicks[i] != null && waypoints.Length > 0)
                    escortWicks[i].position = waypoints[waypoints.Length - 1] + new Vector3((i - 2) * 0.42f, 0f, 0f);
            }
        }

        public static bool AllPrerequisitesMet(SaveData d)
        {
            if (d == null) return false;
            foreach (var f in RequiredFlags)
                if (!d.flags.Contains(f)) return false;
            return true;
        }

        public static bool TryComplete(SaveData d, GameSession session = null)
        {
            if (d == null || !AllPrerequisitesMet(d)) return false;
            bool firstReward = !d.rewards.Contains(CompleteFlag);
            if (firstReward)
            {
                d.rewards.Add(CompleteFlag);
                if (session != null) session.AddEchoes(120);
                else d.progression.echoes += 120;
            }
            if (!d.flags.Contains(CompleteFlag))
            {
                if (session != null) session.SetFlag(CompleteFlag);
                else d.flags.Add(CompleteFlag);
            }
            string logFlag = MarginBook.LogPrefix + LogTitle;
            if (!d.flags.Contains(logFlag)) d.flags.Add(logFlag);
            if (session != null) session.Save();
            return firstReward;
        }

        int LastLitCheckpointWaypoint(SaveData d)
        {
            if (d == null) return 0;
            if (d.flags.Contains("Q2_F2") && d.flags.Contains("Q2_D1") && d.flags.Contains("Q2_F1")) return 5;
            if (d.flags.Contains("Q2_F1")) return 1;
            return 0;
        }

        int MaxReachableWaypoint(SaveData d)
        {
            if (d == null) return 1;
            if (!d.flags.Contains("Q2_F1")) return 1;
            if (!d.flags.Contains("Q2_D1")) return 2; // el chorro JET1 las apaga en el tramo 1->2
            if (!d.flags.Contains("Q2_F2")) return 5;
            if (!d.flags.Contains("Q2_D2")) return 6; // el chorro JET2 las apaga en el tramo 5->6
            if (!d.flags.Contains("Q2_CLEAR")) return 6; // la reja caída detiene el paso en 6->7
            if (!d.flags.Contains("Q2_F3")) return 9;
            return waypoints.Length - 1;
        }

        void Update()
        {
            var s = GameSession.Instance;
            if (s == null || waypoints == null || waypoints.Length < 2 || escortWicks == null || _progress == null) return;
            if (s.HasFlag(CompleteFlag)) return;

            var d = s.Data;
            int maxWp = MaxReachableWaypoint(d);
            bool jet1Blocked = d.flags.Contains("Q2_F1") && !d.flags.Contains("Q2_D1");
            bool jet2Blocked = d.flags.Contains("Q2_F1") && d.flags.Contains("Q2_D1") && d.flags.Contains("Q2_F2") && !d.flags.Contains("Q2_D2");
            int arrivedCount = 0;

            for (int i = 0; i < escortWicks.Length; i++)
            {
                var tr = escortWicks[i];
                if (tr == null) continue;

                float p = _progress[i];
                if (p < 0f)
                {
                    _progress[i] = p + Time.deltaTime * 0.8f;
                    tr.position = waypoints[0] + new Vector3(i * 0.45f, 0f, 0f);
                    continue;
                }

                int seg = Mathf.Clamp(Mathf.FloorToInt(p), 0, waypoints.Length - 2);
                float segLen = Mathf.Max(0.25f, Vector3.Distance(waypoints[seg], waypoints[seg + 1]));
                float nextP = Mathf.Min(maxWp, p + (speed * Time.deltaTime) / segLen);

                // Si alcanzan un chorro activo, el agua las apaga y resurgen en el último brasero encendido (o la grieta)
                if ((jet1Blocked && nextP >= 1.55f) || (jet2Blocked && nextP >= 5.45f))
                {
                    nextP = LastLitCheckpointWaypoint(d) - i * 0.18f;
                }

                _progress[i] = nextP;
                int s0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, nextP)), 0, waypoints.Length - 2);
                float t = Mathf.Clamp01(Mathf.Max(0f, nextP) - s0);
                Vector3 pos = Vector3.Lerp(waypoints[s0], waypoints[s0 + 1], t);
                Vector3 dir = waypoints[s0 + 1] - waypoints[s0];
                dir.y = 0f;
                tr.position = pos + new Vector3((i - 2) * 0.16f, 0f, 0f);
                if (dir.sqrMagnitude > 0.001f) tr.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

                if (nextP >= waypoints.Length - 1.02f) arrivedCount++;
            }

            if (arrivedCount >= escortWicks.Length && AllPrerequisitesMet(d))
            {
                if (TryComplete(d, s))
                {
                    AudioService.Play(Sfx.Bell, waypoints[waypoints.Length - 1], 1.15f);
                    HUDMessages.ShowItem("Procesión concluida", "+120 Ecos · Atajo de las cisternas abierto · " + Loc.T(LogText), 6f);
                }
            }
        }
    }
}
