using System;
using HollowFable.Core;
using HollowFable.Input;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Panel de elección genérico: diálogo (Maevra), libro de la Mesa, forja e inspección de cuadros.
    /// Elegir cierra el panel y llama a <c>onPick</c> (−1 = Cancelar), que puede volver a abrirlo con otro texto.
    /// </summary>
    public sealed class ChoiceMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static float PanelHeight => _i != null ? _i._h : 0f;
        public static string Body => IsOpen ? _i._body : null;
        public static string[] Options => IsOpen ? _i._options : null;

        static ChoiceMenu _i;
        readonly MenuNavigator _nav = new MenuNavigator();
        string _title, _body;
        bool _speech;
        string[] _options;
        Action<int> _onPick;
        float _openedAt, _h = 100f;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            _i = null;
        }

        void Awake() => _i = this;

        /// <summary>Diálogo: franja inferior con el nombre de quien habla (vista 08 del kit) en vez del panel centrado.</summary>
        public static void Speak(string speaker, string line, string[] options, Action<int> onPick, int selected = 0)
        {
            Open(speaker, line, options, onPick, selected);
            if (_i != null) _i._speech = true;
        }

        public static void Open(string title, string body, string[] options, Action<int> onPick, int selected = 0)
        {
            if (_i == null) return;
            _i._speech = false;
            _i._title = title;
            _i._body = body;
            _i._options = options;
            _i._onPick = onPick;
            _i._nav.Index = Mathf.Clamp(selected, 0, options.Length - 1);
            _i._openedAt = Time.unscaledTime;
            IsOpen = true;
            InputRouter.SetGameplayEnabled(false);
        }

        /// <summary>Elegir por código (QA automática).</summary>
        public static void Pick(int index)
        {
            if (IsOpen) _i.Choose(index);
        }

        void Choose(int index)
        {
            var cb = _onPick;
            IsOpen = false;
            InputRouter.SetGameplayEnabled(true);
            AudioService.Play(Sfx.UISelect);
            cb?.Invoke(index);
        }

        void Update()
        {
            if (!IsOpen || Time.unscaledTime - _openedAt < 0.2f) return;
            _nav.Tick(_options.Length);
            if (InputRouter.Cancel.WasPressedThisFrame()) Choose(-1);
            else if (InputRouter.Submit.WasPressedThisFrame()) Choose(_nav.Index);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = 5;
            EnsureGlyphStyles();
            float sc = RetroGUI.Scale, w = 300f;
            string body = string.IsNullOrEmpty(_body) ? "" : Loc.T(_body);
            if (_speech) { DrawSpeech(body, sc); return; }
            float bodyH = body.Length == 0 ? 0f
                : Mathf.Ceil(RetroGUI.Style(8, TextAnchor.UpperCenter, FontStyle.Italic, true).CalcHeight(new GUIContent(body), (w - 24f) * sc) / sc) + 6f;
            _h = 26f + bodyH + _options.Length * 16f + 30f;
            float x = Mathf.Round((RetroGUI.VW - w) * 0.5f), y = Mathf.Round(RetroGUI.VH * 0.28f);
            var panel = new Rect(x, y, w, _h);
            UITheme.Panel(panel);
            UITheme.Title(new Rect(x, y + 5, w, 14), Loc.T(_title).ToUpperInvariant());
            if (bodyH > 0f)
                RetroGUI.Text(new Rect(x + 12, y + 22, w - 24, bodyH), body, 8, ControlGlyphs.Bone, TextAnchor.UpperCenter, FontStyle.Italic, true, true);
            for (int i = 0; i < _options.Length; i++)
                OptionsPanel.MenuRow(panel, y + 24 + bodyH + i * 16, i == _nav.Index, Loc.T(_options[i]), null);

            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + _h - 28;
            fx += ControlGlyphs.Draw(fx, fy, 22, ControlGlyphs.ForAction(InputRouter.Submit, scheme), _glyphLight, _glyphDark, sc) + 4;
            string pick = Loc.T("Elegir");
            RetroGUI.Text(new Rect(fx, fy, 50, 22), pick, 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth(pick, 8) + 14;
            fx += ControlGlyphs.Draw(fx, fy, 22, ControlGlyphs.ForAction(InputRouter.Cancel, scheme), _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 60, 22), Loc.T("Cerrar"), 8, ControlGlyphs.Bone);
        }

        void DrawSpeech(string body, float sc)
        {
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            _h = Mathf.Max(Mathf.Round(vh * 0.35f), 40f + _options.Length * 18f);
            float y = vh - _h, colX = Mathf.Round(vw * 0.59f), colW = Mathf.Round(vw * 0.35f);
            RetroGUI.Fill(new Rect(0, y, vw, _h), new Color(UIKit.Velvet.r, UIKit.Velvet.g, UIKit.Velvet.b, 0.94f));
            RetroGUI.Fill(new Rect(0, y, vw, 1), UIKit.GoldDark);

            float x = Mathf.Round(vw * 0.06f);
            UIKit.Glyph(new Rect(x, y + 14, 10, 10), "star", UIKit.Gold);
            string name = Loc.T(_title).ToUpperInvariant();
            RetroGUI.SerifText(new Rect(x + 14, y + 11, 200, 16), name, 10, UIKit.Gold, TextAnchor.MiddleLeft);
            float nw = RetroGUI.SerifWidth(name, 10);
            RetroGUI.Fill(new Rect(x + 22 + nw, y + 19, Mathf.Max(0, colX - x - 50 - nw), 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.6f));
            RetroGUI.Text(new Rect(x, y + 32, colX - x - 30, _h - 64), body, 10, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Italic, true, true);

            for (int i = 0; i < _options.Length; i++)
            {
                bool sel = i == _nav.Index;
                var row = new Rect(colX, y + 14 + i * 18, colW, 16);
                UIKit.Row(row, sel);
                RetroGUI.Text(new Rect(row.x + 10, row.y, row.width - 12, row.height), Loc.T(_options[i]), 9, sel ? UIKit.Ink : UIKit.Secondary);
            }
            var scheme = InputDeviceTracker.Current;
            float fy = vh - 26f, fx = x;
            fx += ControlGlyphs.Draw(fx, fy, 18, ControlGlyphs.ForAction(InputRouter.Submit, scheme), _glyphLight, _glyphDark, sc) + 4;
            string pick = Loc.T("Elegir");
            RetroGUI.Text(new Rect(fx, fy, 50, 18), pick, 8, UIKit.Ink);
            fx += RetroGUI.TextWidth(pick, 8) + 14;
            fx += ControlGlyphs.Draw(fx, fy, 18, ControlGlyphs.ForAction(InputRouter.Cancel, scheme), _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 50, 18), Loc.T("Cerrar"), 8, UIKit.Ink);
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
