using System;
using System.Collections;
using HollowFable.Fables;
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
        string _place, _line;

        /// <summary>Texto de la pantalla de carga (lugar y una línea según el estado), o null si no lleva.</summary>
        public static (string place, string line) Caption(string sceneName)
        {
            switch (sceneName)
            {
                case "SilentChapel":
                    return ("Capilla del Silencio", Repaired("P00") ? "El agua vuelve a correr." : "Allí abajo, una campana espera.");
                case "ValleDeLasCampanas":
                    return ("Valle de las Campanas", Repaired("P01") ? "El viento se oye sin campana." : "La campana aún marca el paso.");
                case FableCatalog.AtriumScene:
                    int lit = 0;
                    var cat = FableCatalog.Current;
                    if (cat != null) foreach (var f in cat.fables) if (f != null && Repaired(f.id)) lit++;
                    return ("Atrio de las Fábulas", lit == 0 ? "Las velas aguardan." : lit == 1 ? "Una vela arde en la mesa." : "Arden {0} velas en la mesa.");
                default: return (null, null);
            }
        }

        static bool Repaired(string id) { var st = FableProgressionService.State(id); return st != null && st.resolutionCommitted; }

        /// <summary>QA: texto que muestra ahora la pantalla de carga.</summary>
        public static string ShownCaption => _instance != null && _instance._place != null ? _instance._place + " · " + _instance._line : null;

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
            (_place, _line) = Caption(sceneName);
            float shownAt = Time.unscaledTime;
            var op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone) yield return null;
            yield return null; // dejar que los Start() coloquen al jugador
            if (_place != null) while (Time.unscaledTime - shownAt < 1.6f) yield return null; // que se pueda leer

            InputRouter.SetGameplayEnabled(true);
            yield return Fade(1f, 0f);
            _place = _line = null;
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
            if (_place == null || _alpha < 0.5f) return;
            float a = Mathf.Clamp01((_alpha - 0.5f) * 2f);
            float vw = UI.RetroGUI.VW, vh = UI.RetroGUI.VH;
            var gold = UI.UITheme.GoldLight; gold.a = a;
            UI.RetroGUI.SerifText(new Rect(0, Mathf.Round(vh * 0.44f), vw, 24), Loc.T(_place), 16, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            int lit = 0;
            if (_line.Contains("{0}")) { var cat = FableCatalog.Current; if (cat != null) foreach (var f in cat.fables) if (f != null && Repaired(f.id)) lit++; }
            var bone = new Color(0.86f, 0.82f, 0.72f, a * 0.9f);
            UI.RetroGUI.SerifText(new Rect(0, Mathf.Round(vh * 0.44f) + 26, vw, 16), Loc.F(_line, lit), 9, bone, TextAnchor.MiddleCenter, FontStyle.Italic);
        }
    }
}
