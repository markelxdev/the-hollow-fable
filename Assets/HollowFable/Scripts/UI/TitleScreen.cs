using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.Input;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Menú principal (escena MainMenu, Pase 5): escaparate 3D en tiempo real con deriva lenta de cámara,
    /// título en serif dorada, música propia y el menú Nueva partida / Continuar / Cargar partida /
    /// Opciones / Créditos / Salir. Entra con un fundido desde negro y sale con fundido y música apagándose.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public string firstScene = "SilentChapel";
        [Tooltip("Cámara del escaparate; deriva alrededor de su pose inicial.")]
        public Transform cameraRig;
        [Tooltip("Amplitud de la deriva (m) y del giro (grados).")]
        public float driftMeters = 0.45f, driftDegrees = 2.2f;
        [Tooltip("Compatibilidad con escenas antiguas: giro continuo del pivote.")]
        public float orbitDegreesPerSecond = 0f;

        enum Panel { Main, Options, Load, Credits }
        const int ItemNew = 0, ItemContinue = 1, ItemLoad = 2, ItemOptions = 3, ItemIntro = 4, ItemCredits = 5;
        static readonly string[] Items = { "Nueva partida", "Continuar", "Cargar partida", "Opciones", "Prólogo", "Créditos", "Salir" };

        // Prólogo (spec §03): 0–3 s negro y campana; tres láminas; 22–26 s negro y última línea. Saltable desde el inicio.
        const float IntroLength = 26f;
        static readonly (float from, float to, string line)[] IntroLines =
        {
            (3f, 10f, "Hubo un tiempo en que los caminos llegaban a algún lugar."),
            (10f, 16f, "Las campanas despedían a los muertos."),
            (16f, 22f, "Y hasta los cuentos más tristes tenían un final."),
            (22f, 26f, "Ahora, escucha."),
        };
        static readonly string[] Credits =
        {
            "Un prototipo de fábula oscura en tiempo real",
            "",
            "El Desnombrado · Gúmer, el boticario",
            "Animaciones de captura: Mixamo (Sword and Shield Pack)",
            "Motor: Unity 6 · URP",
            "Música y sonido sintetizados en el propio juego",
            "",
            "Gracias por jugar.",
        };

        static TitleScreen _active;
        public static bool Active => _active != null;

        readonly MenuNavigator _nav = new MenuNavigator();
        readonly MenuNavigator _loadNav = new MenuNavigator();
        readonly OptionsPanel _options = new OptionsPanel();
        Panel _panel = Panel.Main;
        bool _hasSave, _starting;
        float _startedAt, _leavingAt = -1f, _drift, _introAt = -1f;
        bool _introThenStart, _introBell;
        Vector3 _basePos;
        Quaternion _baseRot;
        AudioSource _music;
        SaveData _slot;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _active = null;

        void Awake() => _active = this;
        void OnDestroy() { if (_active == this) _active = null; }

        void Start()
        {
            _hasSave = SaveService.Exists && SaveService.TryLoad(out _slot);
            _nav.Index = _hasSave ? ItemContinue : ItemNew;
            InputRouter.SetGameplayEnabled(false);
            _startedAt = Time.unscaledTime;
            _drift = GameSettings.MenuCameraDrift ? 1f : 0f;
            if (cameraRig != null) { _basePos = cameraRig.localPosition; _baseRot = cameraRig.localRotation; }

            _music = gameObject.AddComponent<AudioSource>();
            _music.clip = AmbientLoops.Get(LoopSfx.MenuMusic);
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.volume = 0f;
            _music.outputAudioMixerGroup = AudioService.Group("Music");
            _music.Play();
        }

        /// <summary>Abre un panel (también lo usa la prueba automática): 0 menú, 1 opciones, 2 cargar, 3 créditos.</summary>
        public void ShowPanel(int panel)
        {
            _panel = (Panel)Mathf.Clamp(panel, 0, 3);
            _options.Reset();
            _loadNav.Index = 0;
        }

        /// <summary>Compatibilidad con la prueba del Pase 4.</summary>
        public void ShowOptions(bool show) => ShowPanel(show ? 1 : 0);

        public static bool ContinueEnabled => _active != null && _active._hasSave;
        public static bool IntroPlaying => _active != null && _active._introAt >= 0f;

        /// <summary>Reproduce el prólogo; con thenStart, al terminar o saltarlo empieza la partida nueva.</summary>
        public void PlayIntro(bool thenStart)
        {
            _introAt = Time.unscaledTime;
            _introThenStart = thenStart;
            _introBell = false;
        }

        /// <summary>Saltar o terminar el prólogo (también lo usa la prueba automática).</summary>
        public void EndIntro()
        {
            if (_introAt < 0f) return;
            _introAt = -1f;
            if (!_introThenStart) return;
            Leave();
            GameSession.Instance.NewGame();
            GameSession.Instance.Data.introSeen = true;
            SceneTransition.Load(firstScene, "START_C00");
        }

        void Update()
        {
            UpdateCamera();
            UpdateMusic();
            if (_starting || SceneTransition.IsBusy) return;
            if (Time.unscaledTime - _startedAt < 0.6f) return; // no aceptar pulsaciones durante el fundido de entrada
            if (_introAt >= 0f)
            {
                float t = Time.unscaledTime - _introAt;
                if (!_introBell && t > 0.8f) { _introBell = true; AudioService.Play(Sfx.Bell); }
                bool skip = t > 0.4f && (InputRouter.Submit.WasPressedThisFrame() || InputRouter.Cancel.WasPressedThisFrame());
                if (skip || t >= IntroLength) EndIntro();
                return;
            }

            switch (_panel)
            {
                case Panel.Options:
                    if (_options.Tick()) _panel = Panel.Main;
                    return;
                case Panel.Credits:
                    if (InputRouter.Cancel.WasPressedThisFrame() || InputRouter.Submit.WasPressedThisFrame())
                    {
                        AudioService.Play(Sfx.UISelect);
                        _panel = Panel.Main;
                    }
                    return;
                case Panel.Load:
                    _loadNav.Tick(2);
                    if (InputRouter.Cancel.WasPressedThisFrame() || (InputRouter.Submit.WasPressedThisFrame() && _loadNav.Index == 1))
                    {
                        AudioService.Play(Sfx.UISelect);
                        _panel = Panel.Main;
                    }
                    else if (InputRouter.Submit.WasPressedThisFrame())
                    {
                        if (_hasSave) { AudioService.Play(Sfx.UISelect); Continue(); }
                        else AudioService.Play(Sfx.UIMove);
                    }
                    return;
            }

            _nav.Tick(Items.Length);
            if (!InputRouter.Submit.WasPressedThisFrame()) return;
            if (_nav.Index == ItemContinue && !_hasSave) { AudioService.Play(Sfx.UIMove); return; }
            AudioService.Play(Sfx.UISelect);
            switch (_nav.Index)
            {
                case ItemNew: PlayIntro(true); break;
                case ItemIntro: PlayIntro(false); break;
                case ItemContinue: Continue(); break;
                case ItemLoad: ShowPanel(2); break;
                case ItemOptions: ShowPanel(1); break;
                case ItemCredits: ShowPanel(3); break;
                default:
                    Application.Quit();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }
        }

        void Continue()
        {
            Leave();
            var s = GameSession.Instance;
            s.LoadGame();
            string scene = string.IsNullOrEmpty(s.Data.sceneName) ? firstScene : s.Data.sceneName;
            SceneTransition.Load(scene, s.Data.shrineId);
        }

        void Leave()
        {
            _starting = true;
            _leavingAt = Time.unscaledTime;
        }

        void UpdateCamera()
        {
            if (cameraRig == null) return;
            if (orbitDegreesPerSecond != 0f) cameraRig.Rotate(0f, orbitDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            _drift = Mathf.MoveTowards(_drift, GameSettings.MenuCameraDrift ? 1f : 0f, Time.unscaledDeltaTime * 0.5f);
            float t = Time.unscaledTime;
            // Lissajous muy lento (periodos de 23 y 31 s): la cámara respira, nunca se repite a la vista.
            var offset = new Vector3(Mathf.Sin(t * 0.27f) * driftMeters, Mathf.Sin(t * 0.2f + 1.1f) * driftMeters * 0.35f,
                                     Mathf.Sin(t * 0.13f + 0.4f) * driftMeters * 0.6f) * _drift;
            var turn = Quaternion.Euler(Mathf.Sin(t * 0.17f + 0.7f) * driftDegrees * 0.4f * _drift,
                                        Mathf.Sin(t * 0.21f) * driftDegrees * _drift, 0f);
            cameraRig.localPosition = _basePos + _baseRot * offset;
            cameraRig.localRotation = _baseRot * turn;
        }

        void UpdateMusic()
        {
            if (_music == null) return;
            float target = 0.75f * GameSettings.Volume01("Music");
            if (_leavingAt >= 0f || _introAt >= 0f) target = 0f;
            float speed = _leavingAt >= 0f ? 1.2f : 0.25f; // entra en ~3 s y se apaga en ~0,8 s
            _music.volume = Mathf.MoveTowards(_music.volume, target, Time.unscaledDeltaTime * speed);
        }

        // ------------------------------------------------------------------ GUI

        void OnGUI()
        {
            GUI.depth = 20;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            EnsureGlyphStyles();
            float since = Time.unscaledTime - _startedAt;
            if (_introAt >= 0f) { DrawIntro(vw, vh, Time.unscaledTime - _introAt); return; }

            // Portada (vista 10): columna a la izquierda sobre la escena 3D, con un velo violáceo que la hace legible.
            float ta = Mathf.Clamp01((since - 0.5f) / 1.6f);
            float cx = Mathf.Round(vw * 0.28f), colW = 300f, colX = cx - colW * 0.5f;
            for (int i = 0; i < 8; i++)
                RetroGUI.Fill(new Rect(i * vw * 0.07f, 0, vw * 0.07f, vh), new Color(UIKit.Velvet.r, UIKit.Velvet.g, UIKit.Velvet.b, 0.62f * ta * (1f - i / 8f)));
            float pulse = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 1.1f);
            var gold = Color.Lerp(UIKit.Gold, UIKit.GoldHighlight, 0.35f) * pulse; gold.a = ta;
            float ty = Mathf.Round(vh * 0.08f);
            UIKit.Glyph(new Rect(cx - 20, ty, 40, 40), "emblema", new Color(1f, 1f, 1f, ta));
            var line = UIKit.GoldDark; line.a = ta * 0.8f;
            RetroGUI.Fill(new Rect(cx - 78, ty + 52, 54, 1), line);
            RetroGUI.Fill(new Rect(cx + 24, ty + 52, 54, 1), line);
            RetroGUI.SerifText(new Rect(colX, ty + 44, colW, 16), "T H E", 9, gold, TextAnchor.MiddleCenter);
            RetroGUI.SerifText(new Rect(colX - 40, ty + 58, colW + 80, 34), "HOLLOW FABLE", 26, gold, TextAnchor.MiddleCenter);
            RetroGUI.Fill(new Rect(cx - 110, ty + 96, 220, 1), line);
            UIKit.Diamond(cx, ty + 96, 6f, ta);
            var ivory = UIKit.Secondary; ivory.a = ta * 0.9f;
            RetroGUI.Text(new Rect(colX, ty + 100, colW, 14), Loc.T("Un mundo que olvidó cómo terminar"), 8, ivory, TextAnchor.MiddleCenter, FontStyle.Italic);

            float ma = Mathf.Clamp01((since - 1.4f) / 1.0f);
            if (_starting) ma = Mathf.Clamp01(1f - (Time.unscaledTime - _leavingAt) / 0.4f);
            if (ma > 0f)
            {
                switch (_panel)
                {
                    case Panel.Options:
                        _options.Draw(28f, Mathf.Round(vh - OptionsPanel.Height - 22f), _glyphLight, _glyphDark);
                        break;
                    case Panel.Load: DrawLoad(vh, ma); break;
                    case Panel.Credits: DrawCredits(vw, vh, ma); break;
                    default: DrawMain(vh, ma); break;
                }
            }

            // Fundido de entrada desde negro abisal.
            float fade = 1f - Mathf.Clamp01(since / 1.8f);
            if (fade > 0f)
            {
                var c = UITheme.Backdrop; c.a = fade;
                RetroGUI.Fill(new Rect(0, 0, vw, vh), c);
            }
        }

        /// <summary>Láminas provisionales dibujadas con rectángulos (sin ilustraciones finales) y subtítulos.</summary>
        void DrawIntro(float vw, float vh, float t)
        {
            RetroGUI.Fill(new Rect(0, 0, vw, vh), Color.black);
            float cx = Mathf.Round(vw * 0.5f), cy = Mathf.Round(vh * 0.42f);
            var bone = ControlGlyphs.Bone;
            for (int i = 0; i < IntroLines.Length; i++)
            {
                var (from, to, line) = IntroLines[i];
                if (t < from || t >= to) continue;
                float a = Mathf.Clamp01((t - from) / 0.8f) * Mathf.Clamp01((to - t) / 0.8f);
                var ink = new Color(0.32f, 0.3f, 0.42f, a);
                switch (i)
                {
                    case 0: // procesión de figuras de hábito
                        for (int k = 0; k < 7; k++)
                        {
                            float x = cx - 120 + k * 36 + (t - from) * 4f;
                            RetroGUI.Fill(new Rect(Mathf.Round(x), cy - 18, 12, 34), ink);
                            RetroGUI.Fill(new Rect(Mathf.Round(x) + 2, cy - 26, 8, 9), ink);
                        }
                        RetroGUI.Fill(new Rect(cx - 150, cy + 16, 300, 1), ink * 0.7f);
                        break;
                    case 1: // puerta cerrada y una vela
                        RetroGUI.Fill(new Rect(cx - 28, cy - 46, 56, 70), ink);
                        RetroGUI.Fill(new Rect(cx - 1, cy - 46, 2, 70), new Color(0f, 0f, 0f, a));
                        RetroGUI.Fill(new Rect(cx + 46, cy + 6, 5, 18), new Color(0.85f, 0.8f, 0.7f, a));
                        float f = 0.8f + 0.2f * Mathf.Sin(t * 9f);
                        RetroGUI.Fill(new Rect(cx + 47, cy - 1, 3, 6), new Color(1f, 0.7f, 0.3f, a * f));
                        break;
                    case 2: // página en blanco
                        RetroGUI.Fill(new Rect(cx - 44, cy - 54, 88, 112), new Color(0.86f, 0.82f, 0.72f, a * 0.85f));
                        break;
                }
                var c = bone; c.a = a;
                RetroGUI.SerifText(new Rect(0, Mathf.Round(vh * 0.74f), vw, 20), Loc.T(line), 11, c, TextAnchor.MiddleCenter, FontStyle.Italic);
            }
            if (t > 0.4f)
            {
                var r = new Rect(vw - 120f, vh - 30f, 100f, 1f);
                Footer(r, null, Loc.T("Saltar"));
            }
        }

        void DrawMain(float vh, float a)
        {
            // Filas centradas bajo el título, sin panel; la elegida lleva la franja con rombos.
            float cx = Mathf.Round(RetroGUI.VW * 0.28f), w = 180f;
            float y0 = Mathf.Round(vh * 0.08f) + 124f;
            for (int i = 0; i < Items.Length; i++)
            {
                bool sel = i == _nav.Index;
                bool dim = i == ItemContinue && !_hasSave;
                var row = new Rect(cx - w * 0.5f, y0 + i * 19, w, 17);
                if (sel)
                {
                    RetroGUI.Fill(new Rect(row.x - 20, row.y, row.width + 40, row.height), new Color(UIKit.Focus.r, UIKit.Focus.g, UIKit.Focus.b, 0.5f * a));
                    float tw = RetroGUI.TextWidth(Loc.T(Items[i]), 10);
                    UIKit.Diamond(cx - tw * 0.5f - 12, row.center.y, 7f, a);
                    UIKit.Diamond(cx + tw * 0.5f + 12, row.center.y, 7f, a);
                }
                var c = sel ? UIKit.Gold : UIKit.Ink * (dim ? 0.5f : 1f);
                if (sel && dim) c = UIKit.Secondary * 0.7f;
                c.a = a;
                RetroGUI.Text(row, Loc.T(Items[i]), 10, c, TextAnchor.MiddleCenter);
            }
            Footer(new Rect(16f, vh - 30f, 100f, 1f), Loc.T("Elegir"), null);
        }

        void DrawLoad(float vh, float a)
        {
            float w = 260f, h = 112f;
            var r = new Rect(28f, Mathf.Round(vh - h - 22f), w, h);
            UITheme.Panel(r, a);
            UITheme.Title(new Rect(r.x, r.y + 6, w, 14), Loc.T("CARGAR PARTIDA"));
            string right = null, place = Loc.T("Ranura vacía");
            if (_hasSave && _slot != null)
            {
                right = Loc.F("Nivel {0}", _slot.progression.level);
                place = Loc.T(PlaceName(_slot)) + " · " + Loc.F("{0} ecos", _slot.progression.echoes);
            }
            OptionsPanel.MenuRow(r, r.y + 30, _loadNav.Index == 0, Loc.T("Ranura 1"), right, !_hasSave);
            RetroGUI.Text(new Rect(r.x + 24, r.y + 45, w - 36, 12), place, 7, ControlGlyphs.Bone * 0.75f);
            OptionsPanel.MenuRow(r, r.y + 60, _loadNav.Index == 1, Loc.T("Volver"), null);
            Footer(r, Loc.T("Cargar"), Loc.T("Volver"));
        }

        void DrawCredits(float vw, float vh, float a)
        {
            float w = 300f, h = 52f + Credits.Length * 12f;
            var r = new Rect(28f, Mathf.Round(vh - h - 22f), w, h);
            UITheme.Panel(r, a);
            UITheme.Title(new Rect(r.x, r.y + 6, w, 14), Loc.T("CRÉDITOS"));
            for (int i = 0; i < Credits.Length; i++)
            {
                if (Credits[i].Length == 0) continue;
                var c = i == 0 ? (Color)UITheme.GoldLight : ControlGlyphs.Bone * 0.85f; c.a = a;
                RetroGUI.Text(new Rect(r.x, r.y + 28 + i * 12, w, 12), Loc.T(Credits[i]), 7, c, TextAnchor.MiddleCenter,
                              i == 0 ? FontStyle.Italic : FontStyle.Normal);
            }
            Footer(r, null, Loc.T("Volver"));
        }

        /// <summary>Nombre del lugar de la partida guardada (santuario o escena).</summary>
        internal static string PlaceName(SaveData d)
        {
            var cat = FableCatalog.Current;
            if (cat != null && !string.IsNullOrEmpty(d.shrineId))
                foreach (var f in cat.fables)
                    if (f != null)
                        foreach (var sh in f.shrines)
                            if (sh.shrineId == d.shrineId) return sh.displayName;
            switch (d.sceneName)
            {
                case "SilentChapel": return "Capilla del Silencio";
                case FableCatalog.AtriumScene: return "Atrio de las Fábulas";
                case "ValleDeLasCampanas": return "Valle de las Campanas";
                default: return string.IsNullOrEmpty(d.sceneName) ? "Cripta del despertar" : d.sceneName;
            }
        }

        void Footer(Rect r, string accept, string back)
        {
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = r.x + 12, fy = r.yMax + 1;
            if (accept != null)
            {
                fx += ControlGlyphs.Draw(fx, fy, 20, ControlGlyphs.ForAction(InputRouter.Submit, scheme), _glyphLight, _glyphDark, sc) + 4;
                RetroGUI.Text(new Rect(fx, fy, 70, 20), accept, 8, UIKit.Ink);
                fx += RetroGUI.TextWidth(accept, 8) + 14;
            }
            if (back != null)
            {
                fx += ControlGlyphs.Draw(fx, fy, 20, ControlGlyphs.ForAction(InputRouter.Cancel, scheme), _glyphLight, _glyphDark, sc) + 4;
                RetroGUI.Text(new Rect(fx, fy, 70, 20), back, 8, UIKit.Ink);
            }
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
