using System.Collections.Generic;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Utilidades IMGUI con coordenadas virtuales (altura 360) y escalado entero:
    /// todo el HUD comparte el mismo tamaño de "píxel".
    /// </summary>
    public static class RetroGUI
    {
        public const float VirtualHeight = 360f;

        public static float Scale => Mathf.Max(1f, Mathf.Floor(Screen.height / VirtualHeight));
        public static float VW => Screen.width / Scale;
        public static float VH => Screen.height / Scale;

        static Texture2D _white;
        public static Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    _white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
                    _white.SetPixel(0, 0, Color.white);
                    _white.Apply();
                }
                return _white;
            }
        }

        static readonly Dictionary<long, GUIStyle> Styles = new Dictionary<long, GUIStyle>();

        public static Rect R(float x, float y, float w, float h)
        {
            float s = Scale;
            return new Rect(Mathf.Round(x * s), Mathf.Round(y * s), Mathf.Round(w * s), Mathf.Round(h * s));
        }

        public static GUIStyle Style(int size, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle fontStyle = FontStyle.Normal, bool wrap = false)
        {
            float s = Scale;
            long key = ((long)size << 32) ^ ((long)anchor << 24) ^ ((long)fontStyle << 16) ^ ((long)(s * 4f) << 2) ^ (wrap ? 1 : 0);
            if (!Styles.TryGetValue(key, out var st))
            {
                // Lora del kit (la cursiva tiene su propio archivo); si falta, la fuente por defecto.
                bool italic = fontStyle == FontStyle.Italic && UIKit.Italic != null;
                st = new GUIStyle(GUI.skin.label)
                {
                    font = italic ? UIKit.Italic : UIKit.Body,
                    fontSize = Mathf.RoundToInt(size * s),
                    alignment = anchor,
                    fontStyle = italic ? FontStyle.Normal : fontStyle,
                    wordWrap = wrap,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                };
                Styles[key] = st;
            }
            return st;
        }

        public static void Text(Rect virtualRect, string text, int size, Color color,
                                TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle fontStyle = FontStyle.Normal,
                                bool shadow = true, bool wrap = false)
        {
            var st = Style(size, anchor, fontStyle, wrap);
            var r = R(virtualRect.x, virtualRect.y, virtualRect.width, virtualRect.height);
            if (shadow)
            {
                float s = Scale;
                st.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a);
                GUI.Label(new Rect(r.x + s, r.y + s, r.width, r.height), text, st);
            }
            st.normal.textColor = color;
            GUI.Label(r, text, st);
        }

        static readonly Dictionary<long, GUIStyle> SerifStyles = new Dictionary<long, GUIStyle>();

        /// <summary>Texto con la serif del sistema (UITheme.Serif); si no hay, la fuente normal.</summary>
        public static void SerifText(Rect virtualRect, string text, int size, Color color,
                                     TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle fontStyle = FontStyle.Normal, bool shadow = true)
        {
            var font = UITheme.Serif;
            if (font == null) { Text(virtualRect, text, size, color, anchor, fontStyle, shadow); return; }
            float s = Scale;
            long key = ((long)size << 32) ^ ((long)anchor << 24) ^ ((long)fontStyle << 16) ^ ((long)(s * 4f) << 2);
            if (!SerifStyles.TryGetValue(key, out var st))
            {
                st = new GUIStyle(Style(size, anchor, fontStyle)) { font = font };
                SerifStyles[key] = st;
            }
            var r = R(virtualRect.x, virtualRect.y, virtualRect.width, virtualRect.height);
            if (shadow)
            {
                st.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a);
                GUI.Label(new Rect(r.x + s, r.y + s, r.width, r.height), text, st);
            }
            st.normal.textColor = color;
            GUI.Label(r, text, st);
        }

        public static float SerifWidth(string text, int size, FontStyle fontStyle = FontStyle.Normal)
        {
            var font = UITheme.Serif;
            if (font == null) return TextWidth(text, size, fontStyle);
            var st = new GUIStyle(Style(size, TextAnchor.MiddleLeft, fontStyle)) { font = font };
            return st.CalcSize(new GUIContent(text)).x / Scale;
        }

        public static float TextWidth(string text, int size, FontStyle fontStyle = FontStyle.Normal)
        {
            return Style(size, TextAnchor.MiddleLeft, fontStyle).CalcSize(new GUIContent(text)).x / Scale;
        }

        public static void Fill(Rect virtualRect, Color color)
        {
            var c = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(R(virtualRect.x, virtualRect.y, virtualRect.width, virtualRect.height), White);
            GUI.color = c;
        }

        public static void Frame(Rect v, Color color)
        {
            Fill(new Rect(v.x, v.y, v.width, 1), color);
            Fill(new Rect(v.x, v.yMax - 1, v.width, 1), color);
            Fill(new Rect(v.x, v.y, 1, v.height), color);
            Fill(new Rect(v.xMax - 1, v.y, 1, v.height), color);
        }

        /// <summary>Barra con marco, fondo, "fantasma" de daño reciente y relleno.</summary>
        public static void Bar(Rect v, float value01, Color fill, float ghost01 = -1f)
        {
            Fill(v, new Color(0f, 0f, 0f, 0.65f));
            var inner = new Rect(v.x + 1, v.y + 1, v.width - 2, v.height - 2);
            if (ghost01 > value01)
                Fill(new Rect(inner.x, inner.y, Mathf.Round(inner.width * Mathf.Clamp01(ghost01)), inner.height), new Color(0.9f, 0.85f, 0.7f, 0.7f));
            Fill(new Rect(inner.x, inner.y, Mathf.Round(inner.width * Mathf.Clamp01(value01)), inner.height), fill);
            // Brillo superior y sombra inferior de 1 px (barra satinada de los 90).
            float fw = Mathf.Round(inner.width * Mathf.Clamp01(value01));
            Fill(new Rect(inner.x, inner.y, fw, 1), new Color(1f, 1f, 1f, 0.3f));
            if (inner.height > 3) Fill(new Rect(inner.x, inner.yMax - 1, fw, 1), new Color(0f, 0f, 0f, 0.35f));
            Frame(v, UITheme.BarFrame);
            // Remates dorados en los extremos.
            Fill(new Rect(v.x - 1, v.y + 1, 1, v.height - 2), UITheme.Gold);
            Fill(new Rect(v.xMax, v.y + 1, 1, v.height - 2), UITheme.Gold);
        }
    }
}
