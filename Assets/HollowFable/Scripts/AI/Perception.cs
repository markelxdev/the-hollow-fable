using HollowFable.Combat;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.AI
{
    /// <summary>
    /// Percepción: vista (cono + línea de visión) y oído (radio corto, o mayor si el
    /// jugador corre). El alcance crece al bajar la Lucidez: el sueño te delata.
    /// </summary>
    public sealed class Perception : MonoBehaviour
    {
        public float sightRange = 11f;
        [Range(10f, 360f)] public float fieldOfView = 120f;
        public float hearingRange = 3f;
        public float eyeHeight = 1.5f;

        static readonly RaycastHit[] Hits = new RaycastHit[12];

        public static float TierMultiplier
        {
            get
            {
                var s = GameSession.Instance;
                if (s == null) return 1f;
                switch (s.Tier)
                {
                    case LucidityTier.Stable: return 0.9f;  // menor hostilidad anómala
                    case LucidityTier.Altered: return 1.1f;
                    case LucidityTier.Disfigured: return 1.3f;
                    default: return 1.55f;
                }
            }
        }

        public bool CanPerceive(Damageable target, bool targetIsLoud)
        {
            if (target == null || target.IsDead) return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 to = target.Center - eye;
            float dist = to.magnitude;
            float mult = TierMultiplier;

            if (dist <= hearingRange * mult * (targetIsLoud ? 2.2f : 1f)) return true;
            if (dist > sightRange * mult) return false;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (Vector3.Angle(transform.forward, flat) > fieldOfView * 0.5f) return false;

            return HasLineOfSight(eye, target);
        }

        public bool HasLineOfSight(Vector3 eye, Damageable target)
        {
            Vector3 to = target.Center - eye;
            int n = Physics.RaycastNonAlloc(eye, to.normalized, Hits, to.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var d = Hits[i].collider.GetComponentInParent<Damageable>();
                if (d != null) continue; // personajes no bloquean
                return false;
            }
            return true;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, sightRange);
            Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, hearingRange);
        }
#endif
    }
}
