using System.Collections.Generic;
using HollowFable.AI;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Volumen seguro de Santuario (S1_SAFE, S2_SAFE, S3_SAFE en HF_P00_ARCH_2):
    /// impide que enemigos hostiles entren en la sala del santuario o persigan dentro de ella.
    /// </summary>
    public sealed class SanctuarySafeZone : MonoBehaviour
    {
        public string zoneId;
        public Vector3 size = new Vector3(28f, 6f, 28f);

        public Bounds WorldBounds => new Bounds(transform.position, size);

        public bool ContainsPoint(Vector3 worldPos) => WorldBounds.Contains(worldPos);

        void Update()
        {
            var b = WorldBounds;
            var expanded = new Bounds(b.center, b.size + new Vector3(0.9f, 0.5f, 0.9f));
            for (int i = 0; i < EnemyBrain.All.Count; i++)
            {
                var eb = EnemyBrain.All[i];
                if (eb == null || eb.passive || eb.Vitals == null || eb.Vitals.IsDead) continue;
                Vector3 p = eb.transform.position;
                if (!expanded.Contains(p)) continue;

                // Empujar suavemente hacia fuera del umbral del santuario y retener fuera
                Vector3 delta = p - b.center;
                Vector3 half = expanded.extents;
                float dx = half.x - Mathf.Abs(delta.x);
                float dz = half.z - Mathf.Abs(delta.z);
                Vector3 pushOut = p;
                if (dx < dz)
                    pushOut.x = b.center.x + Mathf.Sign(delta.x == 0f ? 1f : delta.x) * (half.x + 0.35f);
                else
                    pushOut.z = b.center.z + Mathf.Sign(delta.z == 0f ? 1f : delta.z) * (half.z + 0.35f);

                var motor = eb.GetComponent<HollowFable.Core.CharacterMotor>();
                if (motor != null) motor.Teleport(pushOut, eb.transform.rotation);
                eb.Hold(1.25f, pushOut);
            }
        }
    }
}
