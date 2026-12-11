using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Mercader (el duende boticario de la caseta). Interactuar abre la tienda de pociones.
    /// Animación procedural por piezas: respira, sigue al jugador con la cabeza y gesticula al hablar.
    /// </summary>
    public sealed class Merchant : Interactable
    {
        public string displayName = "Gúmer, el boticario";

        [Header("Piezas")]
        public Transform body;
        public Transform head;
        public Transform armL;
        public Transform armR;

        [Tooltip("Distancia desde la raíz hasta el punto de compra (delante del mostrador).")]
        public float counterDistance = 1.1f;

        static readonly string[] Greetings =
        {
            "¡Psst! ¡Caballero! Pociones frescas, casi sin moho.",
            "Ecos por brebajes. Trato justo… para mí.",
            "Je, je. Huelo a ecos en tus bolsillos.",
        };

        Quaternion _head0, _armL0, _armR0;
        Vector3 _body0;
        float _talkUntil = -10f, _nextGreet;
        int _greet;
        bool _playerNear;

        public override string Prompt => "Comerciar";

        public override Vector3 InteractionPoint => transform.position + transform.forward * counterDistance;

        void Awake()
        {
            if (head) _head0 = head.localRotation;
            if (armL) _armL0 = armL.localRotation;
            if (armR) _armR0 = armR.localRotation;
            if (body) _body0 = body.localPosition;
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player)
        {
            Talk();
            ShopMenu.Open(this);
        }

        public void Talk()
        {
            _talkUntil = Time.time + 1.2f;
            AudioService.Play(Sfx.Goblin, transform.position + Vector3.up, 0.9f, 0.12f);
        }

        void Update()
        {
            var player = PlayerController.Instance;
            float t = Time.time;

            // Saludo al acercarse (con pausa entre saludos).
            if (player != null)
            {
                float d = Vector3.Distance(player.transform.position, transform.position);
                bool near = d < 6f;
                if (near && !_playerNear && t >= _nextGreet && !MenuState.AnyOpen)
                {
                    HUDMessages.Show(displayName + ": " + Greetings[_greet++ % Greetings.Length], 3.5f);
                    Talk();
                    _nextGreet = t + 25f;
                }
                _playerNear = near;
            }

            bool talking = t < _talkUntil || ShopMenu.IsOpenWith(this);

            if (body)
                body.localPosition = _body0 + new Vector3(0f, Mathf.Abs(Mathf.Sin(t * (talking ? 9f : 2.2f))) * (talking ? 0.035f : 0.015f), 0f);

            if (head)
            {
                Quaternion look = Quaternion.identity;
                if (player != null)
                {
                    Vector3 local = transform.InverseTransformPoint(player.transform.position + Vector3.up * 1.4f) - head.localPosition;
                    float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
                    float pitch = Mathf.Clamp(-Mathf.Atan2(local.y - 0.6f, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -20f, 20f);
                    if (local.z > -0.5f) look = Quaternion.Euler(pitch, yaw, 0f);
                }
                float tilt = Mathf.Sin(t * 1.3f) * 6f + (talking ? Mathf.Sin(t * 14f) * 7f : 0f);
                var target = _head0 * look * Quaternion.Euler(0f, 0f, tilt);
                head.localRotation = Quaternion.Slerp(head.localRotation, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }

            // Brazos: balanceo leve; al hablar, el derecho gesticula hacia el cliente.
            if (armL) armL.localRotation = _armL0 * Quaternion.Euler(Mathf.Sin(t * 1.7f) * 5f, 0f, Mathf.Sin(t * 1.1f) * 4f);
            if (armR)
            {
                float k = talking ? 1f : 0f;
                var gesture = Quaternion.Euler(-55f * k + Mathf.Sin(t * 12f) * 18f * k + Mathf.Sin(t * 1.5f + 1f) * 5f, 0f, 20f * k);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, _armR0 * gesture, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(InteractionPoint, radius);
        }
    }
}
