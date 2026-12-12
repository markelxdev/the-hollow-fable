using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Mercader (el duende boticario de la caseta). Interactuar abre la tienda de pociones.
    /// Animación procedural sobre su esqueleto: respira, cambia el peso de pie, sigue al jugador con cuello
    /// y cabeza, tamborilea en el mostrador y gesticula con todo el brazo al hablar. Las orejas las mueve
    /// <see cref="SpringChains"/>.
    /// </summary>
    public sealed class Merchant : Interactable
    {
        public string displayName = "Gúmer, el boticario";

        [Header("Piezas")]
        public Transform body;
        public Transform head;
        public Transform armL;
        public Transform armR;
        [Tooltip("Opcionales (esqueleto con piel).")]
        public Transform chest;
        public Transform neck;
        public Transform forearmL;
        public Transform forearmR;

        [Tooltip("Distancia desde la raíz hasta el punto de compra (delante del mostrador).")]
        public float counterDistance = 1.1f;

        [Tooltip("Saludos al acercarse, en orden; el último se repite.")]
        public string[] greetings = { "¡Psst! ¡Caballero! Pociones frescas, casi sin moho." };
        public string shopLine = "Mira, mira. Todo recién destilado.";
        public string farewell = "Vuelve antes de pudrirte.";
        [Tooltip("Flag que se pone al hablar por primera vez (personajes del libro).")]
        public string metFlag = "";

        Quaternion _head0, _armL0, _armR0, _chest0, _neck0, _foreL0, _foreR0, _body0r;
        Vector3 _body0;
        float _fidgetAt, _fidgetUntil;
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
            if (body) { _body0 = body.localPosition; _body0r = body.localRotation; }
            if (chest) _chest0 = chest.localRotation;
            if (neck) _neck0 = neck.localRotation;
            if (forearmL) _foreL0 = forearmL.localRotation;
            if (forearmR) _foreR0 = forearmR.localRotation;
            _fidgetAt = Time.time + Random.Range(3f, 7f);
        }

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player)
        {
            Talk();
            var s = GameSession.Instance;
            if (!string.IsNullOrEmpty(metFlag) && s != null && !s.HasFlag(metFlag)) { s.SetFlag(metFlag); s.Save(); }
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
                    HUDMessages.Show(Loc.T(displayName) + ": " + Loc.T(greetings[Mathf.Min(_greet++, greetings.Length - 1)]), 3.5f);
                    Talk();
                    _nextGreet = t + 25f;
                }
                _playerNear = near;
            }

            bool talking = t < _talkUntil || ShopMenu.IsOpenWith(this);
            float dt = Time.deltaTime;
            float soft = 1f - Mathf.Exp(-6f * dt);
            float quick = 1f - Mathf.Exp(-12f * dt);

            // Tamborileo impaciente de vez en cuando (si no habla).
            if (t > _fidgetAt)
            {
                _fidgetUntil = t + Random.Range(1.6f, 2.6f);
                _fidgetAt = _fidgetUntil + Random.Range(4f, 9f);
            }
            float fidget = !talking && t < _fidgetUntil ? 1f : 0f;

            // Cuerpo: rebote al hablar, cambio de peso lento en reposo.
            float shift = Mathf.Sin(t * 0.55f);
            if (body)
            {
                float bounce = talking ? Mathf.Abs(Mathf.Sin(t * 9f)) * 0.03f : Mathf.Sin(t * 1.9f) * 0.006f;
                body.localPosition = Vector3.Lerp(body.localPosition, _body0 + new Vector3(shift * 0.012f, bounce, 0f), quick);
                body.localRotation = Quaternion.Slerp(body.localRotation, _body0r * Quaternion.Euler(0f, shift * 4f, -shift * 3f), soft);
            }
            if (chest)
            {
                float breath = Mathf.Sin(t * (talking ? 5f : 1.8f)) * (talking ? 3f : 2.2f);
                chest.localRotation = Quaternion.Slerp(chest.localRotation, _chest0 * Quaternion.Euler(-breath + (talking ? -6f : 0f), 0f, shift * 2.5f), soft);
            }

            // Mirada: el cuello hace parte del giro y la cabeza el resto, con un poco de retraso.
            Quaternion look = Quaternion.identity;
            if (player != null && head)
            {
                Vector3 local = transform.InverseTransformPoint(player.transform.position + Vector3.up * 1.4f) - transform.InverseTransformPoint(head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -75f, 75f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -20f, 20f);
                if (local.z > -0.5f) look = Quaternion.Euler(pitch, yaw, 0f);
            }
            float tilt = Mathf.Sin(t * 1.3f) * 6f + (talking ? Mathf.Sin(t * 14f) * 7f : 0f);
            if (neck)
            {
                var n = _neck0 * Quaternion.Slerp(Quaternion.identity, look, 0.4f);
                neck.localRotation = Quaternion.Slerp(neck.localRotation, n, soft * 0.8f);
                look = Quaternion.Slerp(Quaternion.identity, look, 0.6f);
            }
            if (head)
            {
                var target = _head0 * look * Quaternion.Euler(talking ? Mathf.Sin(t * 11f) * 5f : 0f, 0f, tilt);
                head.localRotation = Quaternion.Slerp(head.localRotation, target, soft);
            }

            // Brazo izquierdo: apoyado; tamborilea con los dedos (antebrazo) cuando se impacienta.
            if (armL)
                armL.localRotation = Quaternion.Slerp(armL.localRotation,
                    _armL0 * Quaternion.Euler(Mathf.Sin(t * 1.7f) * 4f - fidget * 10f, 0f, Mathf.Sin(t * 1.1f) * 3f), soft);
            if (forearmL)
                forearmL.localRotation = Quaternion.Slerp(forearmL.localRotation,
                    _foreL0 * Quaternion.Euler(-fidget * (12f + Mathf.Abs(Mathf.Sin(t * 16f)) * 14f) + Mathf.Sin(t * 1.4f) * 3f, 0f, 0f), quick);

            // Brazo derecho: al hablar señala y agita la mano hacia el cliente; en reposo, se frota la barbilla a ratos.
            if (armR)
            {
                float k = talking ? 1f : 0f;
                var gesture = Quaternion.Euler(-55f * k + Mathf.Sin(t * 7f) * 12f * k + Mathf.Sin(t * 1.5f + 1f) * 4f, 0f, 20f * k);
                armR.localRotation = Quaternion.Slerp(armR.localRotation, _armR0 * gesture, 1f - Mathf.Exp(-10f * dt));
            }
            if (forearmR)
            {
                float k = talking ? 1f : 0f;
                var bend = Quaternion.Euler(-30f * k - Mathf.Max(0f, Mathf.Sin(t * 7f + 0.8f)) * 30f * k + Mathf.Sin(t * 1.2f) * 3f, 0f, 0f);
                forearmR.localRotation = Quaternion.Slerp(forearmR.localRotation, _foreR0 * bend, 1f - Mathf.Exp(-10f * dt));
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(InteractionPoint, radius);
        }
    }
}
