using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Volumen que erosiona la Lucidez mientras el jugador está dentro.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DreamZone : MonoBehaviour
    {
        public float drainPerSecond = 2.5f;
        [Tooltip("No baja de este valor (para que la zona no sea letal).")]
        public float floor = 10f;
        public string enterMessage = "Algo te observa desde dentro de tus párpados.";

        BoxCollider _box;
        bool _inside;

        void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        void Update()
        {
            var p = PlayerController.Instance;
            var s = GameSession.Instance;
            if (p == null || s == null) return;

            bool inside = _box.bounds.Contains(p.transform.position + Vector3.up * 0.5f) && !p.Vitals.IsDead;
            if (inside && !_inside && !string.IsNullOrEmpty(enterMessage)) HUDMessages.Show(enterMessage);
            _inside = inside;

            if (inside && s.Lucidity > floor)
                s.SetLucidity(Mathf.Max(floor, s.Lucidity - drainPerSecond * Time.deltaTime));
        }
    }
}
