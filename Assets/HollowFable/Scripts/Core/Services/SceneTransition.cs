using System;
using System.Collections;
using HollowFable.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.Core
{
    /// <summary>
    /// Transiciones con fundido a negro: carga de escena y "fundido-acción-fundido"
    /// (p. ej. reaparecer tras morir). Bloquea el input de juego mientras dura.
    /// </summary>
    public sealed class SceneTransition : MonoBehaviour
    {
        const float FadeSeconds = 0.6f;

        static SceneTransition _instance;
        static Texture2D _black;

        /// <summary>Id de SpawnPoint donde debe aparecer el jugador tras cargar la escena.</summary>
        public static string PendingSpawnId { get; set; }
        public static bool IsBusy { get; private set; }

        float _alpha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            PendingSpawnId = null;
            IsBusy = false;
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
            if (_black == null)
            {
                _black = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                _black.SetPixel(0, 0, Color.black);
                _black.Apply();
            }
        }

        public static void Load(string sceneName, string spawnId = null)
        {
            if (_instance == null || IsBusy) return;
            _instance.StartCoroutine(_instance.LoadRoutine(sceneName, spawnId));
        }

        public static void FadeThrough(Action midpoint, float holdSeconds = 0.3f)
        {
            if (_instance == null || IsBusy) { midpoint?.Invoke(); return; }
            _instance.StartCoroutine(_instance.FadeRoutine(midpoint, holdSeconds));
        }

        IEnumerator LoadRoutine(string sceneName, string spawnId)
        {
            IsBusy = true;
            InputRouter.SetGameplayEnabled(false);
            yield return Fade(0f, 1f);

            PendingSpawnId = spawnId;
            var op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone) yield return null;
            yield return null; // dejar que los Start() coloquen al jugador

            InputRouter.SetGameplayEnabled(true);
            yield return Fade(1f, 0f);
            IsBusy = false;
        }

        IEnumerator FadeRoutine(Action midpoint, float hold)
        {
            IsBusy = true;
            InputRouter.SetGameplayEnabled(false);
            yield return Fade(0f, 1f);
            midpoint?.Invoke();
            yield return new WaitForSecondsRealtime(hold);
            InputRouter.SetGameplayEnabled(true);
            yield return Fade(1f, 0f);
            IsBusy = false;
        }

        IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                _alpha = Mathf.Lerp(from, to, t / FadeSeconds);
                yield return null;
            }
            _alpha = to;
        }

        void OnGUI()
        {
            if (_alpha <= 0.001f) return;
            GUI.depth = -1000; // por delante de todo el HUD
            var c = GUI.color;
            // Fundido escalonado (8 niveles) para un tacto de hardware antiguo.
            GUI.color = new Color(1f, 1f, 1f, Mathf.Round(_alpha * 8f) / 8f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _black);
            GUI.color = c;
        }
    }
}
