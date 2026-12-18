using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Pausa en partida (OPTIONS / Esc), vista 09 del kit: filas con icono a la izquierda y ficha del personaje
    /// a la derecha. Equipo, Inventario, Estado, Habilidades y Ajustes abren el menú de personaje en esa pestaña.
    /// Detiene el tiempo y bloquea el control del caballero mientras está abierta.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        static PauseMenu _instance;
        static readonly string[] Labels = { "Continuar", "Equipo", "Inventario", "Estado", "Habilidades", "Ajustes", "Volver al título" };
        static readonly string[] Glyphs = { "right", "equipment", "bag", "knight", "skill", "settings", "exit" };
        const float MainW = 200f, MainH = 196f, CardW = 170f;

        readonly MenuNavigator _nav = new MenuNavigator();
        readonly OptionsPanel _options = new OptionsPanel();
        bool _open, _inOptions, _gameplayWas, _hidden;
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
            // Al volver de una pestaña el control ya está apagado: se conserva el valor de la primera apertura.
            if (!i._hidden) i._gameplayWas = InputRouter.GameplayEnabled;
            i._hidden = false;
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
            bool others = ShrineMenu.IsOpen || ShopMenu.IsOpen || ChoiceMenu.IsOpen || InventoryMenu.IsOpen || CharacterMenu.IsOpen;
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
            // L1 / R1 saltan directamente a las pestañas del menú de personaje.
            if (InputRouter.TabNext.WasPressedThisFrame() || InputRouter.TabPrev.WasPressedThisFrame())
            {
                AudioService.Play(Sfx.UIMove);
                OpenTab(InputRouter.TabNext.WasPressedThisFrame() ? CharacterMenu.TabEquip : CharacterMenu.TabSettings);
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
                case 1: case 2: case 3: case 4: case 5:
                    OpenTab(_nav.Index - 1); // mismo orden que las pestañas
                    break;
                default:
                    Close();
                    InputRouter.SetGameplayEnabled(false);
                    SceneTransition.Load(TitleScene);
                    break;
            }
        }

        public const string TitleScene = "MainMenu";

        /// <summary>
        /// Oculta la pausa sin reanudar y abre una pestaña del menú de personaje, que vuelve aquí al salir.
        /// Pública para la prueba automática.
        /// </summary>
        public static void OpenTab(int tab)
        {
            var i = _instance;
            if (i == null) return;
            i._open = false;
            i._inOptions = false;
            i._hidden = true;
            CharacterMenu.Open(tab, true);
        }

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
            // Velo violáceo del kit sobre la escena.
            var veil = UIKit.Velvet; veil.a = 0.62f;
            RetroGUI.Fill(new Rect(0, 0, vw, vh), veil);

            if (_inOptions)
            {
                _options.Draw(Mathf.Round((vw - OptionsPanel.Width) * 0.5f), Mathf.Round(vh * 0.28f), _glyphLight, _glyphDark);
                return;
            }

            float x = Mathf.Round((vw - MainW - CardW - 12) * 0.5f), y = Mathf.Round((vh - MainH) * 0.45f);
            var r = new Rect(x, y, MainW, MainH);
            UITheme.Panel(r);
            UITheme.Title(new Rect(x, y + 6, MainW, 14), Loc.T("PAUSA"));
            for (int i = 0; i < Labels.Length; i++)
            {
                bool sel = i == _nav.Index;
                var row = new Rect(x + 12, y + 32 + i * 18, MainW - 24, 16);
                UIKit.Row(row, sel);
                UIKit.Glyph(new Rect(row.x + 14, row.y + 3, 10, 10), Glyphs[i], sel ? UIKit.Gold : UIKit.Secondary);
                RetroGUI.Text(new Rect(row.x + 30, row.y, row.width - 34, row.height), Loc.T(Labels[i]), 9, sel ? UIKit.Ink : UIKit.Secondary);
            }
            DrawCard(new Rect(x + MainW + 12, y, CardW, MainH));

            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + MainH - 28;
            var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, _glyphLight, _glyphDark, sc) + 4;
            string a = Loc.T("Elegir");
            RetroGUI.Text(new Rect(fx, fy, 70, 22), a, 8, UIKit.Ink);
            fx += RetroGUI.TextWidth(a, 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Pause, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 70, 22), Loc.T("Continuar"), 8, UIKit.Ink);
        }

        /// <summary>Ficha lateral: nombre, nivel, lugar, vida y monedas de la partida.</summary>
        static void DrawCard(Rect r)
        {
            var s = GameSession.Instance;
            UITheme.Panel(r);
            if (s == null) return;
            var d = s.Data;
            RetroGUI.SerifText(new Rect(r.x, r.y + 10, r.width, 14), Loc.T("El Desnombrado").ToUpperInvariant(), 9, UIKit.Gold);
            RetroGUI.Text(new Rect(r.x, r.y + 24, r.width, 12), Loc.F("Nivel {0}", d.progression.level), 8, UIKit.Secondary, TextAnchor.MiddleCenter);
            UIKit.Separator(new Rect(r.x + 30, r.y + 38, r.width - 60, 5));
            var portrait = Resources.Load<Texture2D>("UI/Arte/Desnombrado");
            if (portrait != null) UIKit.Draw(new Rect(r.center.x - 33, r.y + 46, 66, 88), portrait, Color.white);
            float y = r.y + 138;
            void Line(string glyph, string label, string value)
            {
                UIKit.Glyph(new Rect(r.x + 12, y + 3, 9, 9), glyph, UIKit.Secondary);
                RetroGUI.Text(new Rect(r.x + 25, y, r.width - 36, 14), label, 8, UIKit.Ink);
                RetroGUI.Text(new Rect(r.x + 12, y, r.width - 24, 14), value, 8, UIKit.Gold, TextAnchor.MiddleRight);
                y += 14;
            }
            RetroGUI.Text(new Rect(r.x + 8, y, r.width - 16, 14), Loc.T(TitleScreen.PlaceName(d)), 8, UIKit.Ink, TextAnchor.MiddleCenter);
            y += 15;
            Line("echo", Loc.T("Ecos"), s.Echoes.ToString());
            Line("ff", Loc.T("Fragmentos"), d.fableShards.ToString());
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
