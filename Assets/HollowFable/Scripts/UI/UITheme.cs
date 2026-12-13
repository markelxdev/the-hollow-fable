using HollowFable.Core.Retro;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Tema de la interfaz. Con el kit (Resources/UI) los paneles, la paleta y las fuentes salen de <see cref="UIKit"/>;
    /// lo de abajo es el respaldo si falta el arte. Tema anterior (Pase 4): panel 9-slice con marco de oro envejecido #BA9355 (filete claro,
    /// línea oscura de relieve y rombos en las esquinas) sobre fondo #15131C → #08070B.
    /// Las esquinas y bordes se dibujan a tamaño fijo (en píxeles virtuales) y el centro se estira,
    /// así cualquier tamaño de panel conserva el mismo marco.
    /// </summary>
    public static class UITheme
    {
        public static readonly Color Gold = UIKit.Gold;
        public static readonly Color GoldLight = UIKit.GoldHighlight;
        public static readonly Color GoldDark = UIKit.GoldDark;
        public static readonly Color BgTop = new Color32(0x15, 0x13, 0x1C, 255);
        public static readonly Color BgBottom = new Color32(0x08, 0x07, 0x0B, 255);

        const int Size = 32, Border = 10;

        static Font _serif;
        static bool _serifTried;

        /// <summary>
        /// Serif clásica del sistema para títulos (Georgia, Palatino, Book Antiqua o Times); no se
        /// incluye en el juego, se pide al sistema operativo. Null si no hay ninguna.
        /// </summary>
        public static Font Serif
        {
            get
            {
                if (_serifTried) return _serif;
                _serifTried = true;
                _serif = UIKit.Heading; // Cinzel del kit
                if (_serif != null) return _serif;
                var wanted = new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Times New Roman" };
                var installed = Font.GetOSInstalledFontNames();
                foreach (var w in wanted)
                    if (System.Array.IndexOf(installed, w) >= 0) { _serif = Font.CreateDynamicFontFromOSFont(w, 32); break; }
                return _serif;
            }
        }
        static Texture2D _panel;

        static Texture2D PanelTexture
        {
            get
            {
                if (_panel != null) return _panel;
                _panel = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var px = new Color[Size * Size];
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    px[y * Size + x] = PanelPixel(x, Size - 1 - y);
                _panel.SetPixels(px);
                _panel.Apply();
                return _panel;
            }
        }

        // (x, y) con y hacia abajo. Capas de fuera a dentro: sombra, oro oscuro, oro, filete claro, oro oscuro, fondo.
        static Color PanelPixel(int x, int y)
        {
            int d = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y));
            // Rombo de esquina (centro en 4,4 de cada esquina).
            int cx = x < Size / 2 ? x : Size - 1 - x, cy = y < Size / 2 ? y : Size - 1 - y;
            int diamond = Mathf.Abs(cx - 4) + Mathf.Abs(cy - 4);
            if (diamond <= 1) return GoldLight;
            if (diamond == 2) return Gold;
            if (diamond == 3) return GoldDark;
            if (d == 0) return new Color(0f, 0f, 0f, 0.55f);
            if (d == 1) return GoldDark;
            if (d == 2) return Gold;
            if (d == 3) return GoldLight;
            if (d == 4) return Gold;
            if (d == 5) return GoldDark;
            float t = Mathf.InverseLerp(6f, Size - 7f, y);
            var c = Color.Lerp(BgTop, BgBottom, t);
            c.a = 0.93f;
            return c;
        }

        /// <summary>Panel en coordenadas virtuales (las de RetroGUI).</summary>
        public static void Panel(Rect v, float alpha = 1f)
        {
            if (!UIKit.Panel(v, alpha)) PanelScreen(RetroGUI.R(v.x, v.y, v.width, v.height), RetroGUI.Scale, alpha);
        }

        /// <summary>Panel en píxeles de pantalla con el factor de escala dado.</summary>
        public static void PanelScreen(Rect r, float scale, float alpha = 1f)
        {
            var tex = PanelTexture;
            float b = Mathf.Min(Border * scale, Mathf.Floor(Mathf.Min(r.width, r.height) * 0.5f));
            float u = (float)Border / Size;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            float[] xs = { r.x, r.x + b, r.xMax - b, r.xMax };
            float[] ys = { r.y, r.y + b, r.yMax - b, r.yMax };
            float[] us = { 0f, u, 1f - u, 1f };
            for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
            {
                var dst = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix], ys[iy + 1] - ys[iy]);
                if (dst.width <= 0f || dst.height <= 0f) continue;
                // Las UV de textura van de abajo arriba.
                var uv = new Rect(us[ix], 1f - us[iy + 1], us[ix + 1] - us[ix], us[iy + 1] - us[iy]);
                GUI.DrawTextureWithTexCoords(dst, tex, uv);
            }
            GUI.color = old;
        }

        /// <summary>Título de panel en oro con línea separadora.</summary>
        public static void Title(Rect v, string text, int size = 10)
        {
            RetroGUI.SerifText(new Rect(v.x, v.y, v.width, size + 4), text, size + 1, Gold, TextAnchor.MiddleCenter);
            float lw = Mathf.Min(v.width - 40f, RetroGUI.SerifWidth(text, size + 1) + 60f);
            UIKit.Separator(new Rect(Mathf.Round(v.x + (v.width - lw) * 0.5f), v.y + size + 3, Mathf.Round(lw), 5));
        }

        /// <summary>Marco dorado fino para barras y casillas.</summary>
        public static Color BarFrame => GoldDark * 1.3f;

        /// <summary>Color de fondo de pantallas completas (menús, carga).</summary>
        public static Color Backdrop => RetroPalette.AbyssBlack;
    }
}
