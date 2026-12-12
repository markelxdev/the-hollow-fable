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
        const int ItemNew = 0, ItemContinue = 1, ItemLoad = 2, ItemOptions = 3, ItemCredits = 4, ItemQuit = 5;
        static readonly string[] Items = { "Nueva partida", "Continuar", "Cargar partida", "Opciones", "Créditos", "Salir" };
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
        float _startedAt, _leavingAt = -1f, _drift;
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

        void Update()
        {
            UpdateCamera();
            UpdateMusic();
            if (_starting || SceneTransition.IsBusy) return;
            if (Time.unscaledTime - _startedAt < 0.6f) return; // no aceptar pulsaciones durante el fundido de entrada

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
                case ItemNew:
                    Leave();
                    GameSession.Instance.NewGame();
                    SceneTransition.Load(firstScene, "default");
                    break;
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
            if (_leavingAt >= 0f) target = 0f;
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

            // Título monumental: aparece con el fundido; dorado con un pulso muy leve.
            float ta = Mathf.Clamp01((since - 0.5f) / 1.6f);
            float pulse = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 1.1f);
            var gold = Color.Lerp(UITheme.Gold, UITheme.GoldLight, 0.35f) * pulse; gold.a = ta;
            float ty = Mathf.Round(vh * 0.1f);
            RetroGUI.SerifText(new Rect(0, ty, vw, 40), "THE HOLLOW FABLE", 32, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var line = UITheme.Gold; line.a = ta * 0.7f;
            float lw = Mathf.Round(RetroGUI.SerifWidth("THE HOLLOW FABLE", 32, FontStyle.Bold) * 0.6f);
            RetroGUI.Fill(new Rect(Mathf.Round((vw - lw) * 0.5f), ty + 41, lw, 1), line);
            RetroGUI.Fill(new Rect(Mathf.Round(vw * 0.5f) - 2, ty + 39, 5, 5), line);
            var ivory = new Color(0.93f, 0.89f, 0.8f, ta * 0.9f);
            RetroGUI.SerifText(new Rect(0, ty + 46, vw, 16), Loc.T("Un mundo que olvidó cómo terminar"), 10, ivory, TextAnchor.MiddleCenter, FontStyle.Italic);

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

        void DrawMain(float vh, float a)
        {
            float w = 168f, h = Items.Length * 17 + 20;
            var r = new Rect(28f, Mathf.Round(vh - h - 22f), w, h);
            UITheme.Panel(r, 0.94f * a);
            for (int i = 0; i < Items.Length; i++)
            {
                bool sel = i == _nav.Index;
                bool dim = i == ItemContinue && !_hasSave;
                float ry = r.y + 10 + i * 17;
                if (sel)
                {
                    RetroGUI.Fill(new Rect(r.x + 8, ry, w - 16, 15), new Color(0.19f, 0.08f, 0.37f, 0.9f * a));
                    var g = UITheme.Gold; g.a = a;
                    RetroGUI.Fill(new Rect(r.x + 8, ry, 2, 15), g);
                }
                var c = sel ? Color.white : ControlGlyphs.Bone * (dim ? 0.42f : 0.85f);
                if (sel && dim) c = ControlGlyphs.Bone * 0.6f;
                c.a = a;
                RetroGUI.SerifText(new Rect(r.x + 16, ry, w - 24, 15), (sel ? "› " : "") + Loc.T(Items[i]), 10, c, TextAnchor.MiddleLeft,
                                   sel ? FontStyle.Bold : FontStyle.Normal);
            }
            Footer(r, Loc.T("Elegir"), null);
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
        static string PlaceName(SaveData d)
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
                RetroGUI.Text(new Rect(fx, fy, 70, 20), accept, 8, ControlGlyphs.Bone);
                fx += RetroGUI.TextWidth(accept, 8) + 14;
            }
            if (back != null)
            {
                fx += ControlGlyphs.Draw(fx, fy, 20, ControlGlyphs.ForAction(InputRouter.Cancel, scheme), _glyphLight, _glyphDark, sc) + 4;
                RetroGUI.Text(new Rect(fx, fy, 70, 20), back, 8, ControlGlyphs.Bone);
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
