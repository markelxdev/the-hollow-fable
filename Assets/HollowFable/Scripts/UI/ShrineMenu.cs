using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Menú del santuario: "Invertir Ecos → Alterar Lucidez" (bucle del GDD).
    ///   - Aferrarse a la vigilia: Ecos → +Lucidez.
    ///   - Entregarse al sueño: −Lucidez gratis (revela entradas imposibles y secretos).
    ///   - Avivar el frasco: Ecos → +1 frasco máximo.
    /// </summary>
    public sealed class ShrineMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public const float PanelHeight = 132f;

        static ShrineMenu _instance;
        Shrine _shrine;
        readonly MenuNavigator _nav = new MenuNavigator();
        float _openedAt;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        const int WakeCost = 120;
        const float WakeAmount = 12f;
        const float DreamAmount = 15f;
        const int MaxFlasksCap = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            _instance = null;
        }

        void Awake() => _instance = this;

        public static void Open(Shrine shrine)
        {
            if (_instance == null) return;
            _instance._shrine = shrine;
            _instance._nav.Index = 0;
            _instance._openedAt = Time.unscaledTime;
            IsOpen = true;
            InputRouter.SetGameplayEnabled(false);
        }

        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            InputRouter.SetGameplayEnabled(true);
        }

        static int FlaskCost(GameSession s) => 300 * Mathf.Max(1, s.MaxFlasks - 2);

        void Update()
        {
            if (!IsOpen) return;
            var s = GameSession.Instance;
            if (s == null || _shrine == null) { Close(); return; }
            if (Time.unscaledTime - _openedAt < 0.2f) return; // evita que el mismo botón active una opción

            _nav.Tick(4);
            if (InputRouter.Cancel.WasPressedThisFrame()) { AudioService.Play(Sfx.UISelect); Close(); return; }
            if (!InputRouter.Submit.WasPressedThisFrame()) return;

            switch (_nav.Index)
            {
                case 0:
                    if (s.Lucidity >= GameSession.MaxLucidity) { HUDMessages.Show("Tu mente ya está despierta."); break; }
                    if (!s.TrySpendEchoes(WakeCost)) { HUDMessages.Show("No tienes ecos suficientes."); break; }
                    s.AddLucidity(WakeAmount);
                    s.Save();
                    AudioService.Play(Sfx.Heal);
                    break;
                case 1:
                    s.AddLucidity(-DreamAmount);
                    s.Save();
                    AudioService.Play(Sfx.Whisper);
                    HUDMessages.Show("El mundo se pliega sobre sí mismo.");
                    break;
                case 2:
                    if (s.MaxFlasks >= MaxFlasksCap) { HUDMessages.Show("El frasco no admite más."); break; }
                    if (!s.TrySpendEchoes(FlaskCost(s))) { HUDMessages.Show("No tienes ecos suficientes."); break; }
                    s.AddMaxFlask();
                    s.Save();
                    AudioService.Play(Sfx.Pickup);
                    break;
                default:
                    AudioService.Play(Sfx.UISelect);
                    Close();
                    break;
            }
        }

        void OnGUI()
        {
            if (!IsOpen || _shrine == null) return;
            GUI.depth = 5;
            var s = GameSession.Instance;
            if (s == null) return;
            EnsureGlyphStyles();

            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            float w = 230f, h = PanelHeight;
            float x = Mathf.Round((vw - w) * 0.5f), y = Mathf.Round(vh * 0.28f);

            GUI.DrawTexture(RetroGUI.R(x, y, w, h), ControlGlyphs.GetPanelTexture((int)w, (int)h));
            RetroGUI.Text(new Rect(x, y + 6, w, 14), _shrine.displayName.ToUpperInvariant(), 10, RetroPalette.AgedGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            RetroGUI.Text(new Rect(x, y + 19, w, 10), "Lucidez " + Mathf.CeilToInt(s.Lucidity) + " · " + GameSession.TierName(s.Tier) + " · Ecos " + s.Echoes,
                          7, ControlGlyphs.Bone * 0.8f, TextAnchor.MiddleCenter);

            string[] labels =
            {
                "Aferrarse a la vigilia  (+" + WakeAmount + " Lucidez · " + WakeCost + " ecos)",
                "Entregarse al sueño  (−" + DreamAmount + " Lucidez)",
                s.MaxFlasks >= MaxFlasksCap ? "Avivar el frasco  (máximo)" : "Avivar el frasco  (+1 frasco · " + FlaskCost(s) + " ecos)",
                "Levantarse",
            };
            for (int i = 0; i < labels.Length; i++)
            {
                float ry = y + 34 + i * 16;
                bool sel = i == _nav.Index;
                if (sel) RetroGUI.Fill(new Rect(x + 6, ry, w - 12, 14), new Color(0.19f, 0.08f, 0.37f, 0.9f));
                var c = sel ? Color.white : ControlGlyphs.Bone * 0.85f;
                c.a = 1f;
                RetroGUI.Text(new Rect(x + 12, ry, w - 20, 14), (sel ? "› " : "  ") + labels[i], 8, c);
            }

            // Pie con glifos del dispositivo activo: ✕ Elegir   ○ Levantarse.
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + h - 26;
            var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 50, 22), "Elegir", 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth("Elegir", 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Cancel, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 60, 22), "Levantarse", 8, ControlGlyphs.Bone);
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
