using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowFable.Input
{
    public enum GlyphStyle
    {
        Icon,         // textura sola (✕ ○ □ △, ratón, cruceta)
        IconWithText, // textura + letra encima (sticks L / R)
        Pill,         // píldora oscura con texto (L1, R1, L2, R2, OPTIONS, SHARE…)
        Keycap,       // tecla clara con texto (W, ESPACIO, F1…)
    }

    /// <summary>Representación visual de un control: icono, texto y nombre legible.</summary>
    public readonly struct ControlGlyph
    {
        public readonly GlyphStyle Style;
        public readonly Texture2D Icon; // null en Pill / Keycap (se generan según el ancho)
        public readonly string Text;    // texto dibujado sobre el glifo
        public readonly string Name;    // nombre para prompts de texto: "X", "Círculo", "R1", "ESPACIO"…

        public ControlGlyph(GlyphStyle style, Texture2D icon, string text, string name)
        {
            Style = style;
            Icon = icon;
            Text = text;
            Name = name;
        }

        public bool IsValid => Name != null;
    }

    /// <summary>
    /// Traduce bindings del Input System a glifos. Cualquier mando se muestra con la
    /// nomenclatura de PS4 (✕, Círculo, Cuadrado, Triángulo, L1/R1, L2/R2, L3/R3,
    /// OPTIONS, SHARE, cruceta) y los iconos se generan por código en pixel art,
    /// sin depender de fuentes ni de assets externos.
    ///
    /// Lee los bindings efectivos de cada acción, así que si en el futuro hay
    /// remapeo de botones, los glifos se actualizan solos.
    /// </summary>
    public static class ControlGlyphs
    {
        // Colores oficiales de los símbolos de DualShock 4.
        static readonly Color32 PsCross = new Color32(124, 178, 232, 255);
        static readonly Color32 PsCircle = new Color32(255, 102, 102, 255);
        static readonly Color32 PsSquare = new Color32(255, 105, 248, 255);
        static readonly Color32 PsTriangle = new Color32(64, 226, 160, 255);

        // Paleta del HUD (hueso / pergamino sobre negro).
        public static readonly Color Bone = new Color32(214, 204, 180, 255);
        public static readonly Color Ink = new Color32(30, 26, 24, 255);
        static readonly Color32 BtnFill = new Color32(28, 26, 30, 255);
        static readonly Color32 BtnRim = new Color32(96, 90, 100, 255);
        static readonly Color32 PillRim = new Color32(150, 140, 125, 255);
        static readonly Color32 KeyFill = new Color32(196, 186, 164, 255);
        static readonly Color32 KeyShade = new Color32(128, 118, 102, 255);
        static readonly Color32 KeyRim = new Color32(40, 36, 34, 255);
        static readonly Color32 Accent = new Color32(214, 204, 180, 255);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        const int IconSize = 20;
        const int PillHeight = 16;
        const int KeycapHeight = 18;

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
        }

        // ------------------------------------------------------------------ API

        /// <summary>Glifo del primer binding de la acción para el esquema dado.</summary>
        public static ControlGlyph ForAction(InputAction action, ControlScheme scheme)
        {
            if (action == null) return default;
            string group = scheme == ControlScheme.Gamepad ? InputRouter.GamepadGroup : InputRouter.KeyboardMouseGroup;
            var bindings = action.bindings;

            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                if (b.isPartOfComposite) continue;

                if (b.isComposite)
                {
                    var parts = new List<InputBinding>();
                    for (int j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                        if (InGroup(bindings[j], group)) parts.Add(bindings[j]);
                    if (parts.Count > 0) return ForComposite(parts);
                    continue;
                }

                if (InGroup(b, group)) return ForControlPath(b.effectivePath);
            }
            return default;
        }

        /// <summary>Nombre legible (para prompts de texto): "X", "Círculo", "R1", "ESPACIO"…</summary>
        public static string NameFor(InputAction action, ControlScheme scheme)
        {
            var g = ForAction(action, scheme);
            return g.IsValid ? g.Name : "?";
        }

        /// <summary>Glifo para una ruta de control concreta, p. ej. "&lt;Gamepad&gt;/buttonSouth".</summary>
        public static ControlGlyph ForControlPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return default;
            SplitPath(path, out string device, out string control);

            if (device == "Keyboard") return KeyGlyph(path);
            if (device == "Mouse") return MouseGlyph(control);
            return PadGlyph(control); // Cualquier otro dispositivo → mando, con nomenclatura PS4.
        }

        // -------------------------------------------------------- mando (PS4)

        static ControlGlyph PadGlyph(string control)
        {
            switch (control)
            {
                case "buttonSouth": return Icon("ps_cross", "X", DrawCross);
                case "buttonEast": return Icon("ps_circle", "Círculo", DrawCircle);
                case "buttonWest": return Icon("ps_square", "Cuadrado", DrawSquare);
                case "buttonNorth": return Icon("ps_triangle", "Triángulo", DrawTriangle);

                case "leftShoulder": return Pill("L1");
                case "rightShoulder": return Pill("R1");
                case "leftTrigger": return Pill("L2");
                case "rightTrigger": return Pill("R2");
                case "leftStickPress": return Pill("L3");
                case "rightStickPress": return Pill("R3");
                case "start": return Pill("OPTIONS");
                case "select": return Pill("SHARE");
                case "touchpadButton": return Pill("PANEL");
                case "systemButton": return Pill("PS");

                case "leftStick": return Stick("L", "Stick izq.");
                case "rightStick": return Stick("R", "Stick der.");

                case "dpad": return Dpad(-1, "Cruceta");
                case "dpad/up": return Dpad(0, "Cruceta arriba");
                case "dpad/right": return Dpad(1, "Cruceta derecha");
                case "dpad/down": return Dpad(2, "Cruceta abajo");
                case "dpad/left": return Dpad(3, "Cruceta izquierda");
            }

            if (control.StartsWith("leftStick/")) return Stick("L", "Stick izq.");
            if (control.StartsWith("rightStick/")) return Stick("R", "Stick der.");
            return Pill(control.ToUpperInvariant());
        }

        static ControlGlyph Icon(string key, string name, Action<PixelCanvas> draw)
        {
            return new ControlGlyph(GlyphStyle.Icon, GetIcon(key, draw), null, name);
        }

        static ControlGlyph Pill(string text) => new ControlGlyph(GlyphStyle.Pill, null, text, text);

        static ControlGlyph Stick(string letter, string name)
        {
            return new ControlGlyph(GlyphStyle.IconWithText, GetIcon("ps_stick", DrawStick), letter, name);
        }

        static ControlGlyph Dpad(int highlight, string name)
        {
            return new ControlGlyph(GlyphStyle.Icon, GetIcon("ps_dpad_" + highlight, c => DrawDpad(c, highlight)), null, name);
        }

        // ------------------------------------------------- teclado y ratón

        static ControlGlyph KeyGlyph(string path)
        {
            string text = KeyLabel(path);
            return new ControlGlyph(GlyphStyle.Keycap, null, text, text);
        }

        static ControlGlyph MouseGlyph(string control)
        {
            switch (control)
            {
                case "leftButton":
                    return new ControlGlyph(GlyphStyle.Icon, GetIcon("mouse_l", c => DrawMouse(c, -1)), null, "Clic izq.");
                case "rightButton":
                    return new ControlGlyph(GlyphStyle.Icon, GetIcon("mouse_r", c => DrawMouse(c, 1)), null, "Clic der.");
                case "middleButton":
                    return new ControlGlyph(GlyphStyle.Icon, GetIcon("mouse_m", c => DrawMouse(c, 2)), null, "Botón central");
                default:
                    return new ControlGlyph(GlyphStyle.Icon, GetIcon("mouse", c => DrawMouse(c, 0)), null, "Ratón");
            }
        }

        static ControlGlyph ForComposite(List<InputBinding> parts)
        {
            // Teclas de movimiento en orden W A S D (arriba, izquierda, abajo, derecha).
            parts.Sort((a, b) => PartOrder(a.name).CompareTo(PartOrder(b.name)));

            bool allKeys = true;
            foreach (var p in parts)
            {
                SplitPath(p.effectivePath, out string device, out _);
                if (device != "Keyboard") { allKeys = false; break; }
            }
            if (!allKeys) return ForControlPath(parts[0].effectivePath);

            var sb = new StringBuilder();
            bool singleChars = true;
            foreach (var p in parts) if (KeyLabel(p.effectivePath).Length != 1) singleChars = false;
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0 && !singleChars) sb.Append('/');
                sb.Append(KeyLabel(parts[i].effectivePath));
            }
            string text = sb.ToString();
            return new ControlGlyph(GlyphStyle.Keycap, null, text, text);
        }

        static bool InGroup(InputBinding binding, string group)
        {
            string groups = binding.groups;
            if (string.IsNullOrEmpty(groups)) return false;
            foreach (var g in groups.Split(InputBinding.Separator))
                if (string.Equals(g.Trim(), group, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static int PartOrder(string partName)
        {
            switch ((partName ?? "").ToLowerInvariant())
            {
                case "up": return 0;
                case "left": return 1;
                case "down": return 2;
                case "right": return 3;
                default: return 4;
            }
        }

        static string KeyLabel(string path)
        {
            string s = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            switch (s)
            {
                case "Space": return "ESPACIO";
                case "Escape": return "ESC";
                case "Enter": return "INTRO";
                case "Left Shift": case "Right Shift": case "Shift": return "SHIFT";
                case "Left Control": case "Right Control": case "Control": return "CTRL";
                case "Left Alt": case "Right Alt": case "Alt": return "ALT";
                case "Backspace": return "BORRAR";
                case "Up Arrow": return "ARRIBA";
                case "Down Arrow": return "ABAJO";
                case "Left Arrow": return "IZQ.";
                case "Right Arrow": return "DER.";
            }
            return s.ToUpperInvariant();
        }

        // ---------------------------------------------------------- dibujo

        /// <summary>Ancho del glifo en unidades virtuales (el HUD escala por un entero).</summary>
        public static int MeasureWidth(ControlGlyph g, GUIStyle textStyle, float scale)
        {
            switch (g.Style)
            {
                case GlyphStyle.Pill:
                    return Mathf.Max(PillHeight + 4, TextWidth(g.Text, textStyle, scale) + 10);
                case GlyphStyle.Keycap:
                    return Mathf.Max(KeycapHeight, TextWidth(g.Text, textStyle, scale) + 10);
                default:
                    return IconSize;
            }
        }

        /// <summary>
        /// Dibuja el glifo centrado verticalmente en una fila. Coordenadas virtuales;
        /// llamar desde OnGUI. Devuelve el ancho virtual ocupado.
        /// </summary>
        public static int Draw(float x, float rowY, float rowHeight, ControlGlyph g,
                               GUIStyle lightText, GUIStyle darkText, float scale)
        {
            if (!g.IsValid) return 0;
            int w = MeasureWidth(g, lightText, scale);
            int h;
            Texture2D tex;
            GUIStyle textStyle = lightText;

            switch (g.Style)
            {
                case GlyphStyle.Pill:
                    h = PillHeight;
                    tex = GetPillTexture(w);
                    break;
                case GlyphStyle.Keycap:
                    h = KeycapHeight;
                    tex = GetKeycapTexture(w);
                    textStyle = darkText;
                    break;
                default:
                    h = IconSize;
                    tex = g.Icon;
                    break;
            }

            float y = rowY + Mathf.Floor((rowHeight - h) * 0.5f);
            var rect = new Rect(x * scale, y * scale, w * scale, h * scale);
            if (tex != null) GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill);

            if (!string.IsNullOrEmpty(g.Text))
            {
                // Las teclas tienen el borde inferior "hundido": subimos un poco el texto.
                if (g.Style == GlyphStyle.Keycap) rect.height -= 2 * scale;
                GUI.Label(rect, g.Text, textStyle);
            }
            return w;
        }

        static int TextWidth(string text, GUIStyle style, float scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return Mathf.CeilToInt(style.CalcSize(new GUIContent(text)).x / scale);
        }

        /// <summary>Panel de fondo semitransparente con borde (para el HUD).</summary>
        public static Texture2D GetPanelTexture(int w, int h)
        {
            return GetIcon("panel_" + w + "x" + h, c =>
            {
                var fill = new Color32(8, 6, 10, 200);
                var rim = new Color32(120, 110, 95, 230);
                c.Fill((x, y) => RoundRect(x, y, 0, 0, w, h, 3), rim);
                c.Fill((x, y) => RoundRect(x, y, 1, 1, w - 1, h - 1, 2), fill);
            }, w, h);
        }

        static Texture2D GetPillTexture(int w)
        {
            return GetIcon("pill_" + w, c =>
            {
                c.Fill((x, y) => RoundRect(x, y, 0, 0, w, PillHeight, 6), PillRim);
                c.Fill((x, y) => RoundRect(x, y, 1, 1, w - 1, PillHeight - 1, 5), BtnFill);
            }, w, PillHeight);
        }

        static Texture2D GetKeycapTexture(int w)
        {
            const int h = KeycapHeight;
            return GetIcon("key_" + w, c =>
            {
                c.Fill((x, y) => RoundRect(x, y, 0, 0, w, h, 3), KeyRim);
                c.Fill((x, y) => RoundRect(x, y, 1, 1, w - 1, h - 1, 2), KeyShade);
                c.Fill((x, y) => RoundRect(x, y, 1, 1, w - 1, h - 4, 2), KeyFill);
            }, w, h);
        }

        // Botones frontales: disco oscuro con aro y símbolo de color.
        static void DrawFaceBase(PixelCanvas c)
        {
            c.Fill((x, y) => Disc(x, y, 10, 10, 9.6f), BtnRim);
            c.Fill((x, y) => Disc(x, y, 10, 10, 8.6f), BtnFill);
        }

        static void DrawCross(PixelCanvas c)
        {
            DrawFaceBase(c);
            c.Fill((x, y) => SegDist(x, y, 6, 6, 14, 14) <= 1.15f || SegDist(x, y, 14, 6, 6, 14) <= 1.15f, PsCross);
        }

        static void DrawCircle(PixelCanvas c)
        {
            DrawFaceBase(c);
            c.Fill((x, y) => Disc(x, y, 10, 10, 5.3f) && !Disc(x, y, 10, 10, 3.4f), PsCircle);
        }

        static void DrawSquare(PixelCanvas c)
        {
            DrawFaceBase(c);
            c.Fill((x, y) => Box(x, y, 5.5f, 5.5f, 14.5f, 14.5f) && !Box(x, y, 7.4f, 7.4f, 12.6f, 12.6f), PsSquare);
        }

        static void DrawTriangle(PixelCanvas c)
        {
            DrawFaceBase(c);
            var a = new Vector2(10f, 4.2f);
            var b = new Vector2(15.8f, 14.2f);
            var d = new Vector2(4.2f, 14.2f);
            var ctr = (a + b + d) / 3f;
            const float k = 0.5f;
            var ia = ctr + (a - ctr) * k;
            var ib = ctr + (b - ctr) * k;
            var id = ctr + (d - ctr) * k;
            c.Fill((x, y) => InTri(x, y, a, b, d) && !InTri(x, y, ia, ib, id), PsTriangle);
        }

        static void DrawStick(PixelCanvas c)
        {
            c.Fill((x, y) => Disc(x, y, 10, 10, 9.6f), BtnRim);
            c.Fill((x, y) => Disc(x, y, 10, 10, 8.6f), BtnFill);
            c.Fill((x, y) => Disc(x, y, 10, 10, 7.2f) && !Disc(x, y, 10, 10, 6.2f), new Color32(70, 66, 74, 255));
        }

        static void DrawDpad(PixelCanvas c, int highlight)
        {
            Func<float, float, float, bool> plus = (x, y, inset) =>
                Box(x, y, 7 + inset, 2 + inset, 13 - inset, 18 - inset) ||
                Box(x, y, 2 + inset, 7 + inset, 18 - inset, 13 - inset);

            c.Fill((x, y) => plus(x, y, 0f), BtnRim);
            c.Fill((x, y) => plus(x, y, 1f), BtnFill);

            Func<float, float, bool> arm;
            switch (highlight)
            {
                case 0: arm = (x, y) => Box(x, y, 8, 3, 12, 7); break;   // arriba
                case 1: arm = (x, y) => Box(x, y, 13, 8, 17, 12); break; // derecha
                case 2: arm = (x, y) => Box(x, y, 8, 13, 12, 17); break; // abajo
                case 3: arm = (x, y) => Box(x, y, 3, 8, 7, 12); break;   // izquierda
                default: return;
            }
            c.Fill(arm, Accent);
        }

        /// <param name="button">-1 izquierdo, 1 derecho, 2 central (rueda), 0 ninguno.</param>
        static void DrawMouse(PixelCanvas c, int button)
        {
            const float cx = 10f, cy = 10.5f, rx = 6.6f, ry = 8.8f;
            const float split = 8.5f;
            c.Fill((x, y) => Ellipse(x, y, cx, cy, rx, ry), BtnRim);
            c.Fill((x, y) => Ellipse(x, y, cx, cy, rx - 1.1f, ry - 1.1f), BtnFill);
            if (button == -1 || button == 1)
            {
                c.Fill((x, y) => Ellipse(x, y, cx, cy, rx - 1.1f, ry - 1.1f) && y < split &&
                                 (button < 0 ? x < cx : x > cx), Accent);
            }
            // Separación de botones.
            c.Fill((x, y) => Ellipse(x, y, cx, cy, rx, ry) &&
                             ((Mathf.Abs(y - split) < 0.5f) || (y < split && Mathf.Abs(x - cx) < 0.5f)), BtnRim);
            if (button == 2)
                c.Fill((x, y) => Box(x, y, cx - 1.2f, 3.2f, cx + 1.2f, 7.6f), Accent); // rueda
        }

        // ------------------------------------------------ utilidades raster

        static Texture2D GetIcon(string key, Action<PixelCanvas> draw, int w = IconSize, int h = IconSize)
        {
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;
            var canvas = new PixelCanvas(w, h);
            draw(canvas);
            tex = canvas.ToTexture("HollowGlyph_" + key);
            Cache[key] = tex;
            return tex;
        }

        static bool Disc(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        static bool Box(float x, float y, float x0, float y0, float x1, float y1)
        {
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }

        static bool RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            if (!Box(x, y, x0, y0, x1, y1)) return false;
            float cx = Mathf.Clamp(x, x0 + r, x1 - r);
            float cy = Mathf.Clamp(y, y0 + r, y1 - r);
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(px, py);
            var a = new Vector2(ax, ay);
            var ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static bool InTri(float x, float y, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(x, y, a, b), d2 = Cross(x, y, b, c), d3 = Cross(x, y, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0;
            bool pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Cross(float x, float y, Vector2 a, Vector2 b)
        {
            return (x - b.x) * (a.y - b.y) - (a.x - b.x) * (y - b.y);
        }

        static void SplitPath(string path, out string device, out string control)
        {
            device = "";
            control = path;
            if (path.Length > 0 && path[0] == '<')
            {
                int close = path.IndexOf('>');
                if (close > 0)
                {
                    device = path.Substring(1, close - 1);
                    control = close + 2 <= path.Length ? path.Substring(close + 2) : "";
                }
            }
            else
            {
                int slash = path.IndexOf('/');
                if (slash > 0)
                {
                    device = path.Substring(0, slash);
                    control = path.Substring(slash + 1);
                }
            }
        }

        /// <summary>Lienzo de píxeles con origen arriba-izquierda (y hacia abajo).</summary>
        sealed class PixelCanvas
        {
            readonly int _w, _h;
            readonly Color32[] _px;

            public PixelCanvas(int w, int h)
            {
                _w = w;
                _h = h;
                _px = new Color32[w * h];
                for (int i = 0; i < _px.Length; i++) _px[i] = Clear;
            }

            /// <summary>Pinta cada píxel cuyo centro (x+0.5, y+0.5) cumple la forma.</summary>
            public void Fill(Func<float, float, bool> shape, Color32 color)
            {
                for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                    if (shape(x + 0.5f, y + 0.5f))
                        _px[(_h - 1 - y) * _w + x] = color; // Texture2D tiene la fila 0 abajo.
            }

            public Texture2D ToTexture(string name)
            {
                var tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false)
                {
                    name = name,
                    filterMode = FilterMode.Point, // pixel art nítido, estilo N64/PS1
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                tex.SetPixels32(_px);
                tex.Apply(false, true);
                return tex;
            }
        }
    }
}
