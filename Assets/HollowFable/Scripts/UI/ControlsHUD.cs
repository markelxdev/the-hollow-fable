using HollowFable.Core;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HollowFable.Input;

namespace HollowFable.UI
{
    /// <summary>
    /// Panel de controles en pantalla (abajo a la izquierda). Muestra los glifos del
    /// dispositivo activo: teclado y ratón, o mando con botones de PS4 (✕ ○ □ △, R1…).
    /// Cambia al instante al conectar/desconectar un mando o al usar otro dispositivo.
    ///
    /// F1 / SHARE lo oculta o lo muestra. Si está oculto y cambia el dispositivo,
    /// reaparece unos segundos para enseñar los nuevos controles.
    ///
    /// Escala por enteros sobre una altura virtual de 360 px → píxeles nítidos (look PS1/N64).
    /// </summary>
    public sealed class ControlsHUD : MonoBehaviour
    {
        const float VirtualHeight = 360f;
        const float Margin = 10f;
        const float Padding = 7f;
        const float HeaderHeight = 13f;
        const float RowHeight = 20f;
        const float FooterHeight = 12f;
        const float GlyphGap = 7f;
        const float AutoHideSeconds = 4f;
        const float FlashSeconds = 0.6f;

        struct Row
        {
            public string Label;
            public Func<InputAction> Action;
            public Row(string label, Func<InputAction> action) { Label = label; Action = action; }
        }

        static readonly Row[] Rows =
        {
            new Row("Mover", () => InputRouter.Move),
            new Row("Cámara", () => InputRouter.Look),
            new Row("Esquivar · mantener: correr", () => InputRouter.Dodge),
            new Row("Ataque ligero", () => InputRouter.LightAttack),
            new Row("Ataque pesado", () => InputRouter.HeavyAttack),
            new Row("Parry", () => InputRouter.Parry),
            new Row("Hechizo · arte", () => InputRouter.Special),
            new Row("Curarse (frasco)", () => InputRouter.Heal),
            new Row("Equipo: armas y agarre", () => InputRouter.CycleRight),
            new Row("Interactuar", () => InputRouter.Interact),
            new Row("Fijar objetivo", () => InputRouter.LockOn),
        };

        [Tooltip("Mostrar el panel al arrancar.")]
        public bool visibleOnStart = true;

        bool _visible;
        bool _autoHide;
        float _autoHideAt;
        float _schemeChangedAt = -100f;

        GUIStyle _label, _header, _hint, _glyphLight, _glyphDark;
        float _stylesScale = -1f;
        readonly ControlGlyph[] _glyphs = new ControlGlyph[Rows.Length];

        void Awake() => _visible = visibleOnStart;

        void OnEnable() => InputDeviceTracker.SchemeChanged += OnSchemeChanged;
        void OnDisable() => InputDeviceTracker.SchemeChanged -= OnSchemeChanged;

        void OnSchemeChanged(ControlScheme scheme)
        {
            _schemeChangedAt = Time.unscaledTime;
            if (!_visible)
            {
                _visible = true;
                _autoHide = true;
                _autoHideAt = Time.unscaledTime + AutoHideSeconds;
            }
        }

        void Update()
        {
            if (InputRouter.ToggleControls.WasPressedThisFrame())
            {
                _visible = !_visible;
                _autoHide = false;
            }

            if (_autoHide && Time.unscaledTime >= _autoHideAt)
            {
                _visible = false;
                _autoHide = false;
            }
        }

        void OnGUI()
        {
            // En el menú principal la composición manda: el panel solo aparece en partida.
            if (!_visible || TitleScreen.Active) return;

            // Escalado entero para que cada "píxel" virtual sea un bloque nítido.
            float s = Mathf.Max(1f, Mathf.Floor(Screen.height / VirtualHeight));
            EnsureStyles(s);

            var scheme = InputDeviceTracker.Current;
            bool pad = scheme == ControlScheme.Gamepad;

            string header = Loc.T(pad ? "CONTROLES · MANDO" : "CONTROLES · TECLADO Y RATÓN");
            string hint = ControlGlyphs.NameFor(InputRouter.ToggleControls, scheme) + ": " + Loc.T("ocultar");

            // --- Medidas (unidades virtuales).
            float glyphCol = 0f, labelCol = 0f;
            for (int i = 0; i < Rows.Length; i++)
            {
                _glyphs[i] = ControlGlyphs.ForAction(Rows[i].Action(), scheme);
                glyphCol = Mathf.Max(glyphCol, ControlGlyphs.MeasureWidth(_glyphs[i], _glyphLight, s));
                labelCol = Mathf.Max(labelCol, TextWidth(Loc.T(Rows[i].Label), _label, s));
            }

            float contentW = Mathf.Max(glyphCol + GlyphGap + labelCol,
                             Mathf.Max(TextWidth(header, _header, s), TextWidth(hint, _hint, s)));
            int panelW = Mathf.CeilToInt(Padding * 2 + contentW);
            int panelH = Mathf.CeilToInt(Padding * 2 + HeaderHeight + Rows.Length * RowHeight + FooterHeight);

            float virtualH = Screen.height / s;
            float px = Margin;
            float py = Mathf.Floor(virtualH - Margin - panelH);

            // --- Panel.
            UITheme.PanelScreen(VRect(px, py, panelW, panelH, s), s, 0.92f);

            // --- Cabecera (parpadea al cambiar de dispositivo).
            float flash = Mathf.Clamp01(1f - (Time.unscaledTime - _schemeChangedAt) / FlashSeconds);
            _header.normal.textColor = Color.Lerp(ControlGlyphs.Bone * 0.75f, Color.white, flash);
            ShadowLabel(VRect(px + Padding, py + Padding - 2, contentW, HeaderHeight, s), header, _header, s);

            // --- Filas: glifo + acción.
            float rowY = py + Padding + HeaderHeight;
            for (int i = 0; i < Rows.Length; i++)
            {
                float y = rowY + i * RowHeight;
                float gx = px + Padding;
                int gw = ControlGlyphs.MeasureWidth(_glyphs[i], _glyphLight, s);
                // Glifos centrados en su columna.
                ControlGlyphs.Draw(gx + Mathf.Floor((glyphCol - gw) * 0.5f), y, RowHeight,
                                   _glyphs[i], _glyphLight, _glyphDark, s);
                ShadowLabel(VRect(gx + glyphCol + GlyphGap, y, labelCol + 4, RowHeight, s), Loc.T(Rows[i].Label), _label, s);
            }

            // --- Pie.
            ShadowLabel(VRect(px + Padding, rowY + Rows.Length * RowHeight, contentW, FooterHeight, s), hint, _hint, s);
        }

        // ------------------------------------------------------------ helpers

        static Rect VRect(float x, float y, float w, float h, float s) => new Rect(x * s, y * s, w * s, h * s);

        static float TextWidth(string text, GUIStyle style, float s) => style.CalcSize(new GUIContent(text)).x / s;

        static void ShadowLabel(Rect r, string text, GUIStyle style, float s)
        {
            var color = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + s, r.y + s, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        void EnsureStyles(float s)
        {
            if (_label != null && Mathf.Approximately(_stylesScale, s)) return;
            _stylesScale = s;

            _label = MakeStyle(9, s, ControlGlyphs.Bone, TextAnchor.MiddleLeft, FontStyle.Normal);
            _header = MakeStyle(8, s, ControlGlyphs.Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
            _hint = MakeStyle(7, s, ControlGlyphs.Bone * 0.65f, TextAnchor.MiddleLeft, FontStyle.Normal);
            _glyphLight = MakeStyle(8, s, ControlGlyphs.Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
            _glyphDark = MakeStyle(8, s, ControlGlyphs.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        static GUIStyle MakeStyle(int size, float s, Color color, TextAnchor anchor, FontStyle fontStyle)
        {
            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(size * s),
                alignment = anchor,
                fontStyle = fontStyle,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
            };
            color.a = 1f;
            st.normal.textColor = color;
            return st;
        }
    }
}
