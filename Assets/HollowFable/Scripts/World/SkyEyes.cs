using HollowFable.Player;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Ojos enormes en el cielo nocturno del Patio que siguen al jugador: cada ojo gira hacia él con retraso,
    /// las pupilas se quedan atrás cuando se mueve y lo alcanzan, y parpadean a destiempo.
    /// Es ambientación pura: no detecta, no cambia enemigos ni ninguna estadística.
    /// </summary>
    public sealed class SkyEyes : MonoBehaviour
    {
        public Renderer[] eyes = new Renderer[0];
        [Tooltip("Velocidad con la que cada ojo alcanza la posición del jugador (más bajo = más retraso).")]
        public float followSpeed = 1.2f;
        [Tooltip("Cuánto se desplaza la pupila por el retraso de la mirada.")]
        public float lookGain = 9f;

        static readonly int LookId = Shader.PropertyToID("_Look");
        static readonly int BlinkId = Shader.PropertyToID("_Blink");
        static readonly int PupilId = Shader.PropertyToID("_Pupil");

        Vector3[] _gaze;
        float[] _nextBlink, _blinkStart;
        Vector3[] _basePos;
        MaterialPropertyBlock _mpb;

        void Start()
        {
            int n = eyes.Length;
            _gaze = new Vector3[n];
            _nextBlink = new float[n];
            _blinkStart = new float[n];
            _basePos = new Vector3[n];
            _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < n; i++)
            {
                _basePos[i] = eyes[i].transform.position;
                _gaze[i] = Target() - _basePos[i];
                _nextBlink[i] = Time.time + Random.Range(1f, 6f);
                _blinkStart[i] = -10f;
            }
        }

        Vector3 Target()
        {
            var p = PlayerController.Instance;
            return p != null ? p.transform.position + Vector3.up * 1.6f : transform.position;
        }

        void LateUpdate()
        {
            Vector3 target = Target();
            float t = Time.time;
            for (int i = 0; i < eyes.Length; i++)
            {
                var r = eyes[i];
                if (r == null) continue;
                var tr = r.transform;
                // Flotan muy despacio.
                tr.position = _basePos[i] + new Vector3(0f, Mathf.Sin(t * 0.21f + i * 1.7f) * 1.5f, 0f);

                Vector3 toPlayer = target - tr.position;
                _gaze[i] = Vector3.Slerp(_gaze[i], toPlayer, 1f - Mathf.Exp(-followSpeed * (0.7f + 0.15f * i) * Time.deltaTime));
                // El ojo encara al jugador; la pupila muestra hacia dónde mira de verdad (con retraso).
                tr.rotation = Quaternion.LookRotation(-toPlayer.normalized, Vector3.up);
                Vector3 local = Quaternion.Inverse(tr.rotation) * (-_gaze[i].normalized);
                // Pequeños movimientos sacádicos para que no parezca una pegatina.
                float sx = (Mathf.PerlinNoise(t * 0.6f, i * 3.1f) - 0.5f) * 0.25f;
                float sy = (Mathf.PerlinNoise(i * 2.3f, t * 0.6f) - 0.5f) * 0.2f;
                Vector2 look = new Vector2(-local.x * lookGain + sx, local.y * lookGain + sy);

                // Parpadeo: cierra y abre en ~0,25 s; a veces doble.
                if (t >= _nextBlink[i])
                {
                    _blinkStart[i] = t;
                    _nextBlink[i] = t + (Random.value < 0.2f ? 0.35f : Random.Range(2.5f, 8f));
                }
                float k = (t - _blinkStart[i]) / 0.25f;
                float blink = k < 0f || k > 1f ? 0f : Mathf.Sin(k * Mathf.PI);

                r.GetPropertyBlock(_mpb);
                _mpb.SetVector(LookId, look);
                _mpb.SetFloat(BlinkId, blink);
                _mpb.SetFloat(PupilId, 0.9f + 0.25f * Mathf.PerlinNoise(t * 0.3f, i));
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
