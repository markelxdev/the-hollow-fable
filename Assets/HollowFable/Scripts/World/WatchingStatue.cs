using HollowFable.Core;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Estatua que observa: con la percepción alterada (&lt; 75 de Lucidez) gira la cabeza
    /// para seguir al jugador; en la desfiguración le arden los ojos.
    /// </summary>
    public sealed class WatchingStatue : MonoBehaviour
    {
        public Transform head;
        public GameObject eyes;
        public float range = 16f;
        public float maxYaw = 85f;

        Quaternion _rest;

        void Start()
        {
            if (head != null) _rest = head.localRotation;
            if (eyes != null) eyes.SetActive(false);
        }

        void Update()
        {
            var s = GameSession.Instance;
            var p = PlayerController.Instance;
            var tier = s != null ? s.Tier : LucidityTier.Stable;
            if (eyes != null) eyes.SetActive(tier == LucidityTier.Disfigured || tier == LucidityTier.DreamThreshold);
            if (head == null) return;

            Quaternion target = _rest;
            if (tier != LucidityTier.Stable && p != null && Vector3.Distance(p.transform.position, transform.position) < range)
            {
                Vector3 local = transform.InverseTransformPoint(p.transform.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
                target = _rest * Quaternion.Euler(0f, yaw, 0f);
            }
            // Movimiento a saltos, como una animación de pocos fotogramas.
            float step = Mathf.Round(Time.time * 6f) != Mathf.Round((Time.time - Time.deltaTime) * 6f) ? 12f : 0f;
            head.localRotation = Quaternion.RotateTowards(head.localRotation, target, step);
        }
    }
}
