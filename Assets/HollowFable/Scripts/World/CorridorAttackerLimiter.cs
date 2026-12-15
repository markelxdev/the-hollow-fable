using System.Collections.Generic;
using HollowFable.AI;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Regla de encuentro del Gran Corredor Violeta (C06): límite espacial dentro de C06
    /// y máximo 1 atacante simultáneo (CHOR_01 + PIL_03).
    /// </summary>
    public sealed class CorridorAttackerLimiter : MonoBehaviour
    {
        public Bounds corridorBounds = new Bounds(new Vector3(184f, 3f, 204f), new Vector3(103f, 8f, 7.2f));
        public int maxSimultaneousAttackers = 1;
        public EnemyBrain[] members = new EnemyBrain[0];

        void LateUpdate()
        {
            if (members == null || members.Length == 0) return;
            var pc = PlayerController.Instance;
            Vector3 playerPos = pc != null ? pc.transform.position : corridorBounds.center;

            // 1. Mantener a todos los miembros dentro de los límites de C06
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                if (m == null || m.Vitals == null || m.Vitals.IsDead) continue;
                Vector3 p = m.transform.position;
                Vector3 min = corridorBounds.min, max = corridorBounds.max;
                float cx = Mathf.Clamp(p.x, min.x, max.x);
                float cz = Mathf.Clamp(p.z, min.z, max.z);
                if (Mathf.Abs(cx - p.x) > 0.01f || Mathf.Abs(cz - p.z) > 0.01f)
                {
                    var motor = m.GetComponent<HollowFable.Core.CharacterMotor>();
                    Vector3 clamped = new Vector3(cx, p.y, cz);
                    if (motor != null) motor.Teleport(clamped, m.transform.rotation);
                    else m.transform.position = clamped;
                }
            }

            if (pc == null || pc.Vitals.IsDead || !corridorBounds.Contains(playerPos)) return;

            // 2. Ordenar miembros vivos por distancia al jugador; solo los primeros maxSimultaneousAttackers avanzan
            var alive = new List<EnemyBrain>();
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                if (m != null && m.gameObject.activeInHierarchy && m.Vitals != null && !m.Vitals.IsDead)
                    alive.Add(m);
            }
            if (alive.Count <= maxSimultaneousAttackers) return;

            alive.Sort((a, b) =>
                (a.transform.position - playerPos).sqrMagnitude.CompareTo((b.transform.position - playerPos).sqrMagnitude));

            for (int i = maxSimultaneousAttackers; i < alive.Count; i++)
            {
                var reserve = alive[i];
                Vector3 away = reserve.transform.position - playerPos;
                away.y = 0f;
                float dist = away.magnitude;
                Vector3 standoff = dist < 5.5f && dist > 0.01f
                    ? playerPos + away.normalized * 5.8f
                    : reserve.transform.position;
                standoff.x = Mathf.Clamp(standoff.x, corridorBounds.min.x, corridorBounds.max.x);
                standoff.z = Mathf.Clamp(standoff.z, corridorBounds.min.z, corridorBounds.max.z);
                reserve.Hold(0.30f, standoff);
            }
        }
    }
}
