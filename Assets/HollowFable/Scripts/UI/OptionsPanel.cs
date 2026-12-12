using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Panel de opciones compartido por el título y la pausa: idioma (ES/EN), temblor de cámara y
    /// volúmenes (general, música, ambiente, efectos). ↑↓ elige, ←→ o ✕ cambia, ○ vuelve.
    /// </summary>
    public sealed class OptionsPanel
    {
        public const float Width = 260f, Height = 194f;
        const int RowLang = 0, RowShake = 1, RowDrift = 2, RowVol0 = 3, RowBack = 7;
        static readonly string[] VolumeLabels = { "Volumen general", "Música", "Ambiente", "Efectos" };

        readonly MenuNavigator _nav = new MenuNavigator();
        public int Index { get => _nav.Index; set => _nav.Index = value; }

        public void Reset() => _nav.Index = 0;

        /// <summary>Procesa la entrada; devuelve true cuando el jugador sale del panel.</summary>
        public bool Tick()
        {
            _nav.Tick(RowBack + 1);
            int h = _nav.TickHorizontal();
            bool submit = InputRouter.Submit.WasPressedThisFrame();
            if (InputRouter.Cancel.WasPressedThisFrame() || (submit && _nav.Index == RowBack))
            {
                AudioService.Play(Sfx.UISelect);
                return true;
            }
            int i = _nav.Index;
            if (i == RowLang && (submit || h != 0))
            {
                GameSettings.Language = GameSettings.Language == "en" ? "es" : "en";
                AudioService.Play(Sfx.UISelect);
            }
            else if (i == RowShake && (submit || h != 0))
            {
                GameSettings.CameraShake = !GameSettings.CameraShake;
                AudioService.Play(Sfx.UISelect);
            }
            else if (i == RowDrift && (submit || h != 0))
            {
                GameSettings.MenuCameraDrift = !GameSettings.MenuCameraDrift;
                AudioService.Play(Sfx.UISelect);
            }
            else if (i >= RowVol0 && i < RowBack && h != 0)
            {
                string g = GameSettings.VolumeGroups[i - RowVol0];
                int before = GameSettings.GetVolume(g);
                GameSettings.SetVolume(g, before + h);
                if (GameSettings.GetVolume(g) != before) AudioService.Play(Sfx.UIMove);
            }
            return false;
        }

        public void Draw(float x, float y, GUIStyle glyphLight, GUIStyle glyphDark)
        {
            var r = new Rect(x, y, Width, Height);
            UITheme.Panel(r);
            UITheme.Title(new Rect(x, y + 6, Width, 14), Loc.T("OPCIONES"));

            float ry = y + 30;
            Row(r, ry, RowLang, Loc.T("Idioma"), GameSettings.Language == "en" ? "English" : "Español");
            Row(r, ry + 16, RowShake, Loc.T("Temblor de cámara"), Loc.T(GameSettings.CameraShake ? "Sí" : "No"));
            Row(r, ry + 32, RowDrift, Loc.T("Cámara del menú en movimiento"), Loc.T(GameSettings.MenuCameraDrift ? "Sí" : "No"));
            for (int k = 0; k < VolumeLabels.Length; k++)
            {
                float yy = ry + 48 + k * 16;
                Row(r, yy, RowVol0 + k, Loc.T(VolumeLabels[k]), null);
                VolumeBar(new Rect(x + Width - 92, yy + 4, 80, 6), GameSettings.GetVolume(GameSettings.VolumeGroups[k]), _nav.Index == RowVol0 + k);
            }
            Row(r, ry + 48 + VolumeLabels.Length * 16, RowBack, Loc.T("Volver"), null);

            // Pie: ←→ cambiar · ○ volver.
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + Height - 28;
            var g1 = ControlGlyphs.ForAction(InputRouter.Navigate, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, glyphLight, glyphDark, sc) + 4;
            string change = Loc.T("Cambiar");
            RetroGUI.Text(new Rect(fx, fy, 70, 22), change, 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth(change, 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Cancel, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, glyphLight, glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 70, 22), Loc.T("Volver"), 8, ControlGlyphs.Bone);
        }

        void Row(Rect panel, float ry, int index, string left, string right)
        {
            bool sel = _nav.Index == index;
            MenuRow(panel, ry, sel, left, right);
        }

        /// <summary>Fila de menú con el estilo del tema (selección violeta ritual con filete dorado).</summary>
        public static void MenuRow(Rect panel, float ry, bool sel, string left, string right, bool dim = false)
        {
            if (sel)
            {
                RetroGUI.Fill(new Rect(panel.x + 8, ry, panel.width - 16, 14), new Color(0.19f, 0.08f, 0.37f, 0.9f));
                RetroGUI.Fill(new Rect(panel.x + 8, ry, 2, 14), UITheme.Gold);
            }
            var c = sel ? Color.white : ControlGlyphs.Bone * (dim ? 0.5f : 0.85f);
            c.a = 1f;
            RetroGUI.Text(new Rect(panel.x + 14, ry, panel.width - 24, 14), (sel ? "› " : "  ") + left, 8, c);
            if (!string.IsNullOrEmpty(right))
            {
                var rc = sel ? RetroPalette.AgedGold * 1.15f : RetroPalette.AgedGold * 0.85f;
                rc.a = 1f;
                RetroGUI.Text(new Rect(panel.x + 12, ry, panel.width - 24, 14), right, 7, rc, TextAnchor.MiddleRight);
            }
        }

        static void VolumeBar(Rect v, int steps, bool sel)
        {
            for (int k = 0; k < 10; k++)
            {
                var cell = new Rect(v.x + k * 8, v.y, 6, v.height);
                RetroGUI.Fill(cell, new Color(0f, 0f, 0f, 0.6f));
                if (k < steps) RetroGUI.Fill(new Rect(cell.x + 1, cell.y + 1, 4, cell.height - 2), sel ? UITheme.GoldLight : UITheme.Gold);
            }
        }
    }
}
