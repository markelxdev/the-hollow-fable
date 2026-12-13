using HollowFable.Combat;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Destello universal sobrio de objeto recogible (Anexo P00 §03.2):
    /// rombo azul-blanco pálido de 0,10–0,18 m con pulso lento (1,8 s), alcance máximo 15 m y
    /// comprobación de línea de visión (nunca brilla a través de muros ni puertas cerradas).
    /// </summary>
    public sealed class LootGlint : MonoBehaviour
    {
        public Renderer quadRenderer;
        public Renderer coreRenderer;
        public float baseSize = 0.14f;
        public float pulseAmplitude = 0.03f;
        public float pulsePeriod = 1.85f;
        public float maxDistance = 15.5f;
        [Tooltip("Modo ambiental tenue no interactivo (p. ej. C05 antes de vencer a SEP_01).")]
        public bool ambientOnly;

        Vector3 _baseLocalPos;
        float _phase;
        float _losTimer;
        bool _hasLos = true;

        static readonly RaycastHit[] LosHits = new RaycastHit[12];

        void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _phase = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.23f);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 worldPos = transform.parent != null ? transform.parent.TransformPoint(_baseLocalPos) : transform.position;
            float dist = Vector3.Distance(cam.transform.position, worldPos);
            if (dist > maxDistance)
            {
                SetVisible(false);
                return;
            }

            _losTimer -= Time.unscaledDeltaTime;
            if (_losTimer <= 0f)
            {
                _losTimer = 0.12f;
                _hasLos = HasLineOfSight(cam.transform.position, worldPos);
            }

            if (!_hasLos)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);
            float t = (Time.unscaledTime + _phase) * (Mathf.PI * 2f / Mathf.Max(0.4f, pulsePeriod));
            float wave = Mathf.Sin(t);
            float scale = ambientOnly ? baseSize * 0.45f : baseSize + pulseAmplitude * wave;
            float bob = ambientOnly ? 0f : 0.018f * wave;

            transform.localPosition = _baseLocalPos + Vector3.up * bob;
            // Billboard hacia cámara con giro de 45° para formar el pequeño rombo noventero.
            Vector3 toCam = cam.transform.position - transform.position;
            if (toCam.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up) * Quaternion.Euler(0f, 0f, 45f);
            transform.localScale = new Vector3(scale, scale * 1.25f, scale);
        }

        public static bool HasLineOfSight(Vector3 observerPos, Vector3 targetPos)
        {
            Vector3 dir = targetPos - observerPos;
            float len = dir.magnitude;
            if (len < 0.15f) return true;
            int count = Physics.RaycastNonAlloc(observerPos, dir / len, LosHits, len - 0.12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var col = LosHits[i].collider;
                if (col == null) continue;
                // Ignorar cápsulas de actores/jugador y el propio pickup si tuviera algún hijo.
                if (col.GetComponentInParent<Damageable>() != null) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<WorldPickup>() != null) continue;
                return false;
            }
            return true;
        }

        void SetVisible(bool v)
        {
            if (quadRenderer != null && quadRenderer.enabled != v) quadRenderer.enabled = v;
            if (coreRenderer != null && coreRenderer.enabled != v) coreRenderer.enabled = v && !ambientOnly;
        }
    }
}
