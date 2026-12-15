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
    public sealed class MuteChainGalleryController : MonoBehaviour
    {
        public Bounds galleryBounds = new Bounds(new Vector3(44f, 19f, 244f), new Vector3(8.5f, 8f, 96f));
        public Vector2[] feltRangesZ =
        {
            new Vector2(203f, 210f),
            new Vector2(236f, 243f),
            new Vector2(268f, 274f),
        };
        public float walkHearingMeters = 4f;
        public float runHearingMeters = 12f;
        public EnemyBrain[] sentries = new EnemyBrain[0];

        public bool IsOnFelt(Vector3 worldPos)
        {
            if (feltRangesZ == null) return false;
            for (int i = 0; i < feltRangesZ.Length; i++)
                if (worldPos.z >= feltRangesZ[i].x && worldPos.z <= feltRangesZ[i].y)
                    return true;
            return false;
        }

        /// <summary>Calcula el radio efectivo de escucha (0 m en fieltro, 4 m andando, 12 m corriendo).</summary>
        public float EffectiveHearingMeters(Vector3 playerPos, bool sprinting)
        {
            if (IsOnFelt(playerPos)) return 0f;
            return sprinting ? runHearingMeters : walkHearingMeters;
        }

        public void SyncSentryHearing(Vector3 playerPos, bool sprinting)
        {
            if (sentries == null) return;
            bool onFelt = IsOnFelt(playerPos);
            // Perception multiplica hearingRange por 2,2 cuando targetIsLoud (sprinting) es true
            float rawRange = onFelt ? 0f : (sprinting ? runHearingMeters / 2.2f : walkHearingMeters);
            for (int i = 0; i < sentries.Length; i++)
            {
                if (sentries[i] == null) continue;
                var per = sentries[i].GetComponent<Perception>();
                if (per != null) per.hearingRange = rawRange;
            }
        }

        public bool IsClearToSteal(Vector3 keyPos)
        {
            if (sentries == null) return true;
            for (int i = 0; i < sentries.Length; i++)
            {
                var s = sentries[i];
                if (s == null || !s.gameObject.activeInHierarchy || s.Vitals == null || s.Vitals.IsDead) continue;
                if (s.Held) continue;
                // Si el centinela está a menos de 4,5 m mirando hacia el pedestal sin estar distraído, bloquea el hurto
                Vector3 toKey = keyPos - s.transform.position;
                if (toKey.magnitude < 4.5f && Vector3.Dot(s.transform.forward, toKey.normalized) > 0.2f)
                    return false;
            }
            return true;
        }

        void Update()
        {
            var pc = PlayerController.Instance;
            if (pc == null) return;
            SyncSentryHearing(pc.transform.position, pc.SprintHeld);
        }
    }
}
