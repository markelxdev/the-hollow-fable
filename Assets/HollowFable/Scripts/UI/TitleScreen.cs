using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>Pantalla de título (escena Bootstrap): Continuar / Nueva partida / Salir.</summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public string firstScene = "PrototypeArena";
        public Transform cameraRig;
        public float orbitDegreesPerSecond = 6f;

        readonly MenuNavigator _nav = new MenuNavigator();
        bool _hasSave;
        bool _starting;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        void Start()
        {
            _hasSave = SaveService.Exists;
            _nav.Index = 0;
            InputRouter.SetGameplayEnabled(false);
        }

        readonly OptionsPanel _options = new OptionsPanel();
        bool _inOptions;

        /// <summary>Abre el panel de opciones (también lo usa la prueba automática).</summary>
        public void ShowOptions(bool show) { _inOptions = show; _options.Reset(); }

        string[] Options => _hasSave
            ? new[] { "Continuar", "Nueva partida", "Opciones", "Salir" }
            : new[] { "Nueva partida", "Opciones", "Salir" };

        void Update()
        {
            if (cameraRig != null) cameraRig.Rotate(0f, orbitDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            if (_starting || SceneTransition.IsBusy) return;

            if (_inOptions)
            {
                if (_options.Tick()) _inOptions = false;
                return;
            }

            var opts = Options;
            _nav.Tick(opts.Length);
            if (!InputRouter.Submit.WasPressedThisFrame()) return;

            AudioService.Play(Sfx.UISelect);
            switch (opts[_nav.Index])
            {
                case "Opciones":
                    ShowOptions(true);
                    break;
                case "Continuar":
                    _starting = true;
                    var s = GameSession.Instance;
                    s.LoadGame();
                    string scene = string.IsNullOrEmpty(s.Data.sceneName) ? firstScene : s.Data.sceneName;
                    SceneTransition.Load(scene, s.Data.shrineId);
                    break;
                case "Nueva partida":
                    _starting = true;
                    GameSession.Instance.NewGame();
                    SceneTransition.Load(firstScene, "default");
                    break;
                case "Salir":
                    Application.Quit();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }
        }

        void OnGUI()
        {
            GUI.depth = 20;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            EnsureGlyphStyles();

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 1.3f);
            var gold = RetroPalette.AgedGold * pulse; gold.a = 1f;
            RetroGUI.Text(new Rect(0, vh * 0.2f, vw, 30), "THE HOLLOW FABLE", 26, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            RetroGUI.Text(new Rect(0, vh * 0.2f + 28, vw, 12), Loc.T("— una fábula hueca —"), 8, RetroPalette.SpectralWhite * 0.85f, TextAnchor.MiddleCenter, FontStyle.Italic);

            if (_inOptions)
            {
                _options.Draw(Mathf.Round((vw - OptionsPanel.Width) * 0.5f), Mathf.Round(vh * 0.46f), _glyphLight, _glyphDark);
                return;
            }

            var opts = Options;
            // Placa 9-slice detrás de las opciones.
            float pw = 170f, ph = opts.Length * 16 + 14;
            UITheme.Panel(new Rect(Mathf.Round((vw - pw) * 0.5f), Mathf.Round(vh * 0.56f - 7), pw, ph), 0.88f);
            for (int i = 0; i < opts.Length; i++)
            {
                bool sel = i == _nav.Index;
                var c = sel ? Color.white : ControlGlyphs.Bone * 0.7f;
                c.a = 1f;
                string label = Loc.T(opts[i]);
                RetroGUI.Text(new Rect(0, vh * 0.56f + i * 16, vw, 14), sel ? "›  " + label + "  ‹" : label, 10, c,
                              TextAnchor.MiddleCenter, sel ? FontStyle.Bold : FontStyle.Normal);
            }

            // "Pulsa ✕ para elegir" con el glifo del dispositivo activo.
            float s = RetroGUI.Scale;
            var g = ControlGlyphs.ForAction(InputRouter.Submit, InputDeviceTracker.Current);
            int gw = ControlGlyphs.MeasureWidth(g, _glyphLight, s);
            string t = Loc.T("Elegir");
            float tw = RetroGUI.TextWidth(t, 9);
            float x = Mathf.Round((vw - (gw + 5 + tw)) * 0.5f);
            ControlGlyphs.Draw(x, vh * 0.56f + opts.Length * 16 + 8, 24, g, _glyphLight, _glyphDark, s);
            RetroGUI.Text(new Rect(x + gw + 5, vh * 0.56f + opts.Length * 16 + 8, tw + 4, 24), t, 9, ControlGlyphs.Bone);
        }

        void EnsureGlyphStyles()
        {
            float s = RetroGUI.Scale;
            if (_glyphLight != null && Mathf.Approximately(_glyphScale, s)) return;
            _glyphScale = s;
            _glyphLight = new GUIStyle(RetroGUI.Style(8, TextAnchor.MiddleCenter, FontStyle.Bold));
            _glyphLight.normal.textColor = ControlGlyphs.Bone;
            _glyphDark = new GUIStyle(_glyphLight);
            _glyphDark.normal.textColor = ControlGlyphs.Ink;
        }
    }
}
