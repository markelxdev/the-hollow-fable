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

        public static void Open(string title, string body, string[] options, Action<int> onPick, int selected = 0)
        {
            if (_i == null) return;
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
