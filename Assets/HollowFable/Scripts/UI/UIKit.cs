using System.Collections.Generic;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Capa visual compartida del kit de interfaz (Resources/UI): paleta, fuentes (Cinzel, Lora e Inter, OFL), piezas
    /// en nueve cortes (panel, fila, ranura, barra), iconos de objetos por ID y glifos. Todo se dibuja en las
    /// coordenadas virtuales de <see cref="RetroGUI"/> (360 líneas, escala entera); las texturas vienen reducidas y
    /// suavizadas por el constructor, que es lo que da el aire de 1999. Se carga una vez y se reutiliza.
    /// </summary>
    public static class UIKit
    {
        public static readonly Color Ink = new Color32(0xF2, 0xEC, 0xDC, 255);
        public static readonly Color Secondary = new Color32(0xC0, 0xB9, 0xBB, 255);
        public static readonly Color Gold = new Color32(0xE4, 0xC4, 0x87, 255);
        public static readonly Color GoldHighlight = new Color32(0xFF, 0xDF, 0xA0, 255);
        public static readonly Color GoldDark = new Color32(0xA2, 0x8B, 0x67, 255);
        public static readonly Color Velvet = new Color32(0x10, 0x0F, 0x20, 255);
        public static readonly Color Focus = new Color32(0x49, 0x2B, 0x63, 255);
        public static readonly Color Health = new Color32(0xAE, 0x1F, 0x3A, 255);
        public static readonly Color Stamina = new Color32(0x5D, 0xBA, 0x74, 255);
        public static readonly Color Mana = new Color32(0x4C, 0x93, 0xED, 255);
        public static readonly Color Increase = new Color32(0xAC, 0xE8, 0xC6, 255);
        public static readonly Color Decrease = new Color32(0xFF, 0xA0, 0x92, 255);

        public enum BarKind { Health, Stamina, Mana, Boss }
        public enum SlotState { Normal, Focused, Empty }

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        static Texture2D Load(string path)
        {
            if (!Cache.TryGetValue(path, out var t))
            {
                t = Resources.Load<Texture2D>(path);
                Cache[path] = t; // también los que faltan: no se vuelve a buscar cada fotograma
            }
            return t;
        }

        static Font LoadFont(string name)
        {
            if (!Fonts.TryGetValue(name, out var f))
            {
                f = Resources.Load<Font>("UI/Fuentes/" + name);
                Fonts[name] = f;
            }
            return f;
        }

        /// <summary>Cinzel: cabeceras y títulos.</summary>
        public static Font Heading => LoadFont("Cinzel");
        /// <summary>Lora: nombres, filas y cifras (fuente por defecto de la interfaz).</summary>
        public static Font Body => LoadFont("Lora");
        /// <summary>Lora cursiva: textos de ambientación.</summary>
        public static Font Italic => LoadFont("LoraItalic");
        /// <summary>Inter: leyendas y etiquetas pequeñas.</summary>
        public static Font Label => LoadFont("Inter");

        public static Texture2D Piece(string name) => Load("UI/Piezas/" + name);
        public static Texture2D Glyph(string name) => Load("UI/Glifos/" + name);

        /// <summary>Icono de un objeto por su ID del catálogo; los Fragmentos de Fábula usan UI_FABLE_SHARD.</summary>
        public static Texture2D Icon(string itemId) => string.IsNullOrEmpty(itemId) ? null : Load("UI/Objetos/" + itemId);

        // ------------------------------------------------------------ dibujo

        /// <summary>
        /// Textura en nueve cortes: <paramref name="uv"/> son los bordes en fracción de la textura (izq., arriba, der.,
        /// abajo) y <paramref name="border"/> su tamaño en píxeles virtuales (se reduce si el rectángulo es pequeño).
        /// </summary>
        public static void Sliced(Rect v, Texture2D tex, Vector4 uv, float border, Color tint)
        {
            if (tex == null) return;
            var r = RetroGUI.R(v.x, v.y, v.width, v.height);
            float s = RetroGUI.Scale;
            float bx = Mathf.Min(border * s, Mathf.Floor(r.width * 0.5f)), by = Mathf.Min(border * s, Mathf.Floor(r.height * 0.5f));
            float b = Mathf.Min(bx, by);
            // Bordes horizontales y verticales proporcionales a la textura (las filas no son cuadradas).
            float aspect = (uv.x * tex.width) > 0f ? (uv.y * tex.height) / (uv.x * tex.width) : 1f;
            float bl = b, br = b, bt = Mathf.Min(b * aspect, Mathf.Floor(r.height * 0.5f)), bb = bt;
            if (uv.x <= 0f) { bl = br = 0f; }
            float[] xs = { r.x, r.x + bl, r.xMax - br, r.xMax };
            float[] ys = { r.y, r.y + bt, r.yMax - bb, r.yMax };
            float[] us = { 0f, uv.x, 1f - uv.z, 1f };
            float[] vs = { 0f, uv.y, 1f - uv.w, 1f };
            var old = GUI.color;
            GUI.color = tint;
            for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
            {
                var dst = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix], ys[iy + 1] - ys[iy]);
                if (dst.width <= 0f || dst.height <= 0f) continue;
                var tc = new Rect(us[ix], 1f - vs[iy + 1], us[ix + 1] - us[ix], vs[iy + 1] - vs[iy]);
                GUI.DrawTextureWithTexCoords(dst, tex, tc);
            }
            GUI.color = old;
        }

        static readonly Vector4 PanelUV = new Vector4(64f / 300f, 64f / 300f, 64f / 300f, 64f / 300f);
        static readonly Vector4 RowUV = new Vector4(12f / 600f, 4f / 84f, 12f / 600f, 4f / 84f);
        static readonly Vector4 SlotUV = new Vector4(14f / 128f, 14f / 128f, 14f / 128f, 14f / 128f);
        static readonly Vector4 BarUV = new Vector4(10f / 440f, 0f, 10f / 440f, 0f);

        /// <summary>Panel con marco de oro viejo y esquinas labradas. Devuelve false si falta el arte.</summary>
        public static bool Panel(Rect v, float alpha = 1f)
        {
            var t = Piece("panel");
            if (t == null) return false;
            Sliced(v, t, PanelUV, 11f, new Color(1f, 1f, 1f, alpha));
            return true;
        }

        /// <summary>Fila de lista; enfocada: relleno violeta con filete dorado y rombo a la izquierda.</summary>
        public static void Row(Rect v, bool focused, float alpha = 1f)
        {
            Sliced(v, Piece(focused ? "fila_seleccionada" : "fila"), RowUV, 4f, new Color(1f, 1f, 1f, alpha));
            if (focused) Diamond(v.x, v.y + v.height * 0.5f, 6f, alpha);
        }

        /// <summary>Ranura de objeto: normal, enfocada (violeta y doble filete dorado) o vacía.</summary>
        public static void Slot(Rect v, SlotState state, float alpha = 1f)
        {
            string n = state == SlotState.Focused ? "ranura_seleccionada" : state == SlotState.Empty ? "ranura_vacia" : "ranura";
            Sliced(v, Piece(n), SlotUV, 4f, new Color(1f, 1f, 1f, alpha));
            if (state == SlotState.Empty) Glyph(Center(v, 8f), "mark", new Color(1f, 1f, 1f, 0.35f * alpha));
        }

        /// <summary>Rombo dorado centrado en (x, y): marca la entrada activa.</summary>
        public static void Diamond(float x, float y, float size, float alpha = 1f)
        {
            var t = Piece("rombo");
            if (t == null) return;
            Draw(new Rect(Mathf.Round(x - size * 0.5f), Mathf.Round(y - size * 0.5f), size, size), t, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Separador dorado fino con rombo central.</summary>
        public static void Separator(Rect v, float alpha = 1f)
        {
            var t = Piece("separador");
            if (t == null) { RetroGUI.Fill(new Rect(v.x, Mathf.Round(v.center.y), v.width, 1), GoldDark); return; }
            float h = Mathf.Max(4f, Mathf.Round(v.width * t.height / t.width));
            Draw(new Rect(v.x, Mathf.Round(v.center.y - h * 0.5f), v.width, h), t, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Barra de recurso: fondo con marco y relleno recortado sin deformar sus remates.</summary>
        public static void Bar(Rect v, float value01, BarKind kind, float ghost01 = -1f, float alpha = 1f)
        {
            var bg = Piece("barra_fondo");
            var fill = Piece(kind == BarKind.Stamina ? "barra_estamina" : kind == BarKind.Mana ? "barra_mana" : "barra_salud");
            if (bg == null || fill == null)
            {
                RetroGUI.Bar(v, value01, kind == BarKind.Stamina ? Stamina : kind == BarKind.Mana ? Mana : Health, ghost01);
                return;
            }
            var white = new Color(1f, 1f, 1f, alpha);
            Sliced(v, bg, BarUV, 3f, white);
            if (ghost01 > value01)
                RetroGUI.Fill(new Rect(v.x + 1, v.y + 1, Mathf.Round((v.width - 2) * Mathf.Clamp01(ghost01)), v.height - 2), new Color(0.95f, 0.88f, 0.72f, 0.55f * alpha));
            float w = Mathf.Round(v.width * Mathf.Clamp01(value01));
            if (w < 1f) return;
            // Se recorta la textura (no se estira): el remate derecho se pierde como en una barra de la época.
            var r = RetroGUI.R(v.x, v.y, w, v.height);
            var tint = kind == BarKind.Boss ? new Color(0.62f, 0.5f, 0.55f, alpha) : white;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, fill, new Rect(0f, 0f, Mathf.Clamp01(value01), 1f));
            GUI.color = old;
        }

        public static void Draw(Rect v, Texture2D t, Color tint)
        {
            if (t == null) return;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(RetroGUI.R(v.x, v.y, v.width, v.height), t, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        /// <summary>Icono de objeto (o nada si no hay dibujo para ese ID).</summary>
        public static bool ItemIcon(Rect v, string itemId, float alpha = 1f)
        {
            var t = Icon(itemId);
            if (t == null) return false;
            Draw(v, t, new Color(1f, 1f, 1f, alpha));
            return true;
        }

        public static void Glyph(Rect v, string name, Color tint) => Draw(v, Glyph(name), tint);

        public static Rect Center(Rect v, float size) =>
            new Rect(Mathf.Round(v.center.x - size * 0.5f), Mathf.Round(v.center.y - size * 0.5f), size, size);

        /// <summary>Número romano I–X para las ranuras.</summary>
        public static string Roman(int n)
        {
            switch (n)
            {
                case 1: return "I"; case 2: return "II"; case 3: return "III"; case 4: return "IV"; case 5: return "V";
                case 6: return "VI"; case 7: return "VII"; case 8: return "VIII"; case 9: return "IX"; case 10: return "X";
                default: return n.ToString();
            }
        }
    }
}
