using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Estatua que observa (evento local, sin estadística del jugador): gira la cabeza para
    /// seguir al Desnombrado cuando entra en su radio; de cerca, le arden los ojos.
    /// </summary>
    public sealed class WatchingStatue : MonoBehaviour
    {
        public Transform head;
        public GameObject eyes;
        public float range = 16f;
        [Tooltip("Distancia a la que se encienden los ojos.")]
        public float eyesRange = 6f;
        public float maxYaw = 85f;
        public float turnSpeed = 70f;

        Quaternion _rest;

        void Start()
        {
            if (head != null) _rest = head.localRotation;
            if (eyes != null) eyes.SetActive(false);
        }

        void Update()
        {
            var p = PlayerController.Instance;
            float d = p != null ? Vector3.Distance(p.transform.position, transform.position) : float.MaxValue;
            if (eyes != null) eyes.SetActive(d < eyesRange);
            if (head == null) return;

            Quaternion target = _rest;
            if (d < range)
            {
                Vector3 local = transform.InverseTransformPoint(p.transform.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
                target = _rest * Quaternion.Euler(0f, yaw, 0f);
            }
            head.localRotation = Quaternion.RotateTowards(head.localRotation, target, turnSpeed * Time.deltaTime);
        }
    }
}
