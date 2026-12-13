using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Pausa en partida (OPTIONS / Esc): Reanudar, Equipo, Habilidades, Opciones y Volver al título. Detiene el tiempo
    /// y bloquea el control del caballero mientras está abierta.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        static PauseMenu _instance;
        static readonly string[] Labels = { "Reanudar", "Inventario", "Equipo", "Habilidades", "Opciones", "Volver al título" };
        const float MainW = 220f, MainH = 162f;

        readonly MenuNavigator _nav = new MenuNavigator();
        readonly OptionsPanel _options = new OptionsPanel();
        bool _open, _inOptions, _gameplayWas;
        int _openedFrame = -10, _otherMenuFrame = -10;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static bool IsOpen => _instance != null && _instance._open;
        public static bool InOptions => IsOpen && _instance._inOptions;
        public static float PanelHeight => _instance != null && _instance._inOptions ? OptionsPanel.Height : MainH;

        void Awake() => _instance = this;

        /// <summary>Abre la pausa (también la usa la prueba automática).</summary>
        public static void Open(bool showOptions = false)
        {
            var i = _instance;
            if (i == null || i._open) return;
            i._open = true;
            i._inOptions = showOptions;
            i._openedFrame = Time.frameCount;
            i._nav.Index = 0;
            i._options.Reset();
            i._gameplayWas = InputRouter.GameplayEnabled;
            InputRouter.SetGameplayEnabled(false);
            HitStop.BaseScale = 0f;
            Time.timeScale = 0f;
            AudioListener.pause = false;
            AudioService.Play(Sfx.UISelect);
        }

        public static void Close()
        {
            var i = _instance;
            if (i == null || !i._open) return;
            i._open = false;
            i._inOptions = false;
            HitStop.BaseScale = 1f;
            Time.timeScale = 1f;
            if (i._gameplayWas) InputRouter.SetGameplayEnabled(true);
        }

        void Update()
        {
            bool others = ShrineMenu.IsOpen || ShopMenu.IsOpen || ChoiceMenu.IsOpen || InventoryMenu.IsOpen;
            if (others) _otherMenuFrame = Time.frameCount;

            if (!_open)
            {
                // Solo en partida, con el caballero en control y sin otro menú en este u el anterior fotograma
                // (Esc también cierra el santuario y la tienda).
                if (PlayerController.Instance == null || others || Time.frameCount <= _otherMenuFrame + 1) return;
                if (!InputRouter.GameplayEnabled || SceneTransition.IsBusy || HUDMessages.DeathShown) return;
                if (InputRouter.Pause.WasPressedThisFrame()) Open();
                return;
            }

            if (Time.frameCount == _openedFrame) return;
            if (_inOptions)
            {
                if (_options.Tick()) _inOptions = false;
                return;
            }
            if (InputRouter.Pause.WasPressedThisFrame() || InputRouter.Cancel.WasPressedThisFrame())
            {
                AudioService.Play(Sfx.UISelect);
                Close();
                return;
            }
            _nav.Tick(Labels.Length);
            if (!InputRouter.Submit.WasPressedThisFrame()) return;
            AudioService.Play(Sfx.UISelect);
            switch (_nav.Index)
            {
                case 0: Close(); break;
                case 1: Close(); InventoryMenu.Open(); break;
                // Equipo y habilidades usan el panel de elección con el tiempo en marcha, como el resto de menús de mundo.
                case 2: Close(); GearMenu.Open(); break;
                case 3: Close(); SkillMenu.Open(); break;
                case 4: _inOptions = true; _options.Reset(); break;
                default:
                    Close();
                    InputRouter.SetGameplayEnabled(false);
                    SceneTransition.Load(TitleScene);
                    break;
            }
        }

        public const string TitleScene = "MainMenu";

        void OnDisable()
        {
            if (_open) { HitStop.BaseScale = 1f; Time.timeScale = 1f; }
        }

        void OnGUI()
        {
            if (!_open) return;
            GUI.depth = 4;
            EnsureGlyphStyles();
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            // Velo oscuro sobre la escena (#08070B).
            var veil = RetroPalette.AbyssBlack; veil.a = 0.55f;
            RetroGUI.Fill(new Rect(0, 0, vw, vh), veil);

            if (_inOptions)
            {
                _options.Draw(Mathf.Round((vw - OptionsPanel.Width) * 0.5f), Mathf.Round(vh * 0.28f), _glyphLight, _glyphDark);
                return;
            }

            float x = Mathf.Round((vw - MainW) * 0.5f), y = Mathf.Round(vh * 0.28f);
            var r = new Rect(x, y, MainW, MainH);
            UITheme.Panel(r);
            UITheme.Title(new Rect(x, y + 6, MainW, 14), Loc.T("PAUSA"));
            for (int i = 0; i < Labels.Length; i++)
                OptionsPanel.MenuRow(r, y + 30 + i * 16, i == _nav.Index, Loc.T(Labels[i]), null);

            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + MainH - 28;
            var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, _glyphLight, _glyphDark, sc) + 4;
            string a = Loc.T("Elegir");
            RetroGUI.Text(new Rect(fx, fy, 70, 22), a, 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth(a, 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Pause, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 70, 22), Loc.T("Reanudar"), 8, ControlGlyphs.Bone);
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
