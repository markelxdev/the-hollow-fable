using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// HUD de juego: vida, estamina y frascos (arriba izq.), Lucidez y su tramo (arriba der.),
    /// Ecos (abajo der.), prompt de interacción con el glifo del dispositivo activo
    /// (p. ej. △ Descansar), marcador de fijado, barras de enemigos y pantalla de muerte.
    /// </summary>
    public sealed class PlayerHUD : MonoBehaviour
    {
        float _hpGhost = 1f;
        float _lucDisplay = -1f;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        void Update()
        {
            var p = PlayerController.Instance;
            if (p == null) return;
            float hp = p.Vitals.Health01;
            // La barra "fantasma" baja con retraso para leer el daño recibido.
            _hpGhost = hp > _hpGhost ? hp : Mathf.MoveTowards(_hpGhost, hp, Time.deltaTime * 0.35f);
        }

        void OnGUI()
        {
            GUI.depth = 10;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;

            if (HUDMessages.FlashUntil > Time.unscaledTime)
                RetroGUI.Fill(new Rect(0, 0, vw, vh), new Color(1f, 1f, 1f, 0.35f));

            var p = PlayerController.Instance;
            if (p == null) return;
            EnsureGlyphStyles();

            DrawVitals(p);
            DrawLucidity(vw);
            DrawEchoes(vw, vh);
            DrawWorldMarkers(p);
            DrawPrompt(p, vw, vh);
            DrawMessages(vw, vh);
            DrawDeath(vw, vh);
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

        // --------------------------------------------------------------- vida

        void DrawVitals(PlayerController p)
        {
            float x = 10f, y = 10f;
            float hpW = Mathf.Round(p.Vitals.maxHealth * 1.3f);
            RetroGUI.Bar(new Rect(x, y, hpW, 7), p.Vitals.Health01, RetroPalette.BloodRed, _hpGhost);
            RetroGUI.Bar(new Rect(x, y + 9, Mathf.Round(p.Stamina.max * 1.1f), 5), p.Stamina.Value01, RetroPalette.AgedGold);

            var s = GameSession.Instance;
            if (s == null) return;
            // Frascos: pequeños rombos llenos / vacíos.
            for (int i = 0; i < s.MaxFlasks; i++)
            {
                var r = new Rect(x + i * 9, y + 18, 7, 9);
                RetroGUI.Fill(r, new Color(0, 0, 0, 0.6f));
                RetroGUI.Frame(r, new Color32(120, 110, 95, 255));
                if (i < s.Flasks) RetroGUI.Fill(new Rect(r.x + 2, r.y + 3, 3, 5), RetroPalette.AgedGold);
            }
        }

        // ------------------------------------------------------------ Lucidez

        void DrawLucidity(float vw)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (_lucDisplay < 0f) _lucDisplay = s.Lucidity;
            _lucDisplay = Mathf.MoveTowards(_lucDisplay, s.Lucidity, Time.unscaledDeltaTime * 25f);

            float w = 96f, x = vw - 10f - w, y = 10f;
            float l01 = _lucDisplay / GameSession.MaxLucidity;
            Color c = l01 > 0.5f
                ? Color.Lerp(RetroPalette.RitualViolet * 1.6f, RetroPalette.SpectralWhite, (l01 - 0.5f) * 2f)
                : Color.Lerp(LucidityDirector.DreamBlue * 1.4f, RetroPalette.RitualViolet * 1.6f, l01 * 2f);
            c.a = 1f;

            RetroGUI.Text(new Rect(x, y - 1, w, 9), "LUCIDEZ", 7, ControlGlyphs.Bone * 0.85f);
            RetroGUI.Text(new Rect(x, y - 1, w, 9), Mathf.CeilToInt(_lucDisplay).ToString(), 7, ControlGlyphs.Bone, TextAnchor.MiddleRight);
            RetroGUI.Bar(new Rect(x, y + 9, w, 6), l01, c);

            // Marcas de los umbrales del GDD (75 / 40 / 15).
            foreach (float mark in new[] { 0.75f, 0.4f, 0.15f })
                RetroGUI.Fill(new Rect(x + 1 + Mathf.Round((w - 2) * mark), y + 9, 1, 6), new Color(0f, 0f, 0f, 0.8f));

            var tier = GameSession.TierFor(_lucDisplay);
            Color tc = tier == LucidityTier.DreamThreshold
                ? Color.Lerp(RetroPalette.SpectralWhite, RetroPalette.BloodRed * 1.6f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f))
                : RetroPalette.SpectralWhite * 0.9f;
            tc.a = 1f;
            RetroGUI.Text(new Rect(x, y + 16, w, 9), GameSession.TierName(tier), 7, tc, TextAnchor.MiddleRight, FontStyle.Italic);
        }

        // --------------------------------------------------------------- Ecos

        void DrawEchoes(float vw, float vh)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            string n = s.Echoes.ToString();
            float w = Mathf.Max(60f, RetroGUI.TextWidth(n, 10, FontStyle.Bold) + 40f);
            var r = new Rect(vw - 10f - w, vh - 26f, w, 16f);
            RetroGUI.Fill(r, new Color(0.03f, 0.02f, 0.04f, 0.75f));
            RetroGUI.Frame(r, new Color32(120, 110, 95, 230));
            RetroGUI.Text(new Rect(r.x + 5, r.y, 30, r.height), "ECOS", 7, RetroPalette.AgedGold);
            RetroGUI.Text(new Rect(r.x, r.y, r.width - 5, r.height), n, 10, ControlGlyphs.Bone, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // ------------------------------------------- fijado y barras enemigas

        void DrawWorldMarkers(PlayerController p)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;

            foreach (var e in EnemyBrain.All)
            {
                var d = e.Vitals;
                if (d == null || d.IsDead || d.Health01 >= 0.999f) continue;
                if (Vector3.Distance(p.transform.position, d.transform.position) > 15f) continue;
                Vector3 vp = cam.WorldToViewportPoint(d.Center + Vector3.up * 1.0f);
                if (vp.z <= 0f) continue;
                float x = vp.x * vw, y = (1f - vp.y) * vh;
                RetroGUI.Bar(new Rect(Mathf.Round(x - 20), Mathf.Round(y), 40, 4), d.Health01, RetroPalette.BloodRed);
            }

            var t = p.LockTarget;
            if (t != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(t.Center);
                if (vp.z > 0f)
                {
                    float x = Mathf.Round(vp.x * vw), y = Mathf.Round((1f - vp.y) * vh);
                    // Rombo de 5x5 px.
                    var c = RetroPalette.SpectralWhite;
                    RetroGUI.Fill(new Rect(x - 1, y - 3, 3, 1), c);
                    RetroGUI.Fill(new Rect(x - 2, y - 2, 5, 1), c);
                    RetroGUI.Fill(new Rect(x - 3, y - 1, 7, 3), c);
                    RetroGUI.Fill(new Rect(x - 2, y + 2, 5, 1), c);
                    RetroGUI.Fill(new Rect(x - 1, y + 3, 3, 1), c);
                    RetroGUI.Fill(new Rect(x - 1, y - 1, 3, 3), RetroPalette.RitualViolet);
                }
            }
        }

        // --------------------------------------------------------- interacción

        void DrawPrompt(PlayerController p, float vw, float vh)
        {
            var it = p.Interactor != null ? p.Interactor.Current : null;
            if (it == null || MenuState.AnyOpen || !InputRouter.GameplayEnabled) return;

            float s = RetroGUI.Scale;
            var glyph = ControlGlyphs.ForAction(InputRouter.Interact, InputDeviceTracker.Current);
            int gw = ControlGlyphs.MeasureWidth(glyph, _glyphLight, s);
            string text = it.Prompt;
            float tw = RetroGUI.TextWidth(text, 9);
            float w = gw + 6 + tw + 16;
            float x = Mathf.Round(vw * 0.5f - w * 0.5f), y = Mathf.Round(vh * 0.72f);
            var r = new Rect(x, y, w, 24);
            GUI.DrawTexture(RetroGUI.R(r.x, r.y, r.width, r.height), ControlGlyphs.GetPanelTexture((int)w, 24));
            ControlGlyphs.Draw(x + 8, y, 24, glyph, _glyphLight, _glyphDark, s);
            RetroGUI.Text(new Rect(x + 8 + gw + 6, y, tw + 4, 24), text, 9, ControlGlyphs.Bone);
        }

        // ------------------------------------------------------------ mensajes

        void DrawMessages(float vw, float vh)
        {
            float now = Time.unscaledTime;
            if (HUDMessages.Message != null && now < HUDMessages.MessageUntil)
            {
                float a = Mathf.Clamp01((HUDMessages.MessageUntil - now) / 0.5f);
                // Con el menú del santuario abierto, el aviso va justo debajo del panel.
                float my = MenuState.AnyOpen ? Mathf.Round(vh * 0.28f) + MenuState.OpenPanelHeight + 8f : vh * 0.6f;
                RetroGUI.Text(new Rect(0, my, vw, 14), HUDMessages.Message, 9,
                              new Color(ControlGlyphs.Bone.r, ControlGlyphs.Bone.g, ControlGlyphs.Bone.b, a), TextAnchor.MiddleCenter);
            }

            if (HUDMessages.ItemName != null && now < HUDMessages.ItemUntil)
            {
                float a = Mathf.Clamp01((HUDMessages.ItemUntil - now) / 0.6f);
                float w = 240f, h = 62f;
                var r = new Rect(Mathf.Round((vw - w) * 0.5f), Mathf.Round(vh * 0.22f), w, h);
                RetroGUI.Fill(r, new Color(0.03f, 0.02f, 0.05f, 0.85f * a));
                RetroGUI.Frame(r, new Color(0.73f, 0.58f, 0.33f, a));
                var gold = RetroPalette.AgedGold; gold.a = a;
                var bone = ControlGlyphs.Bone; bone.a = a;
                RetroGUI.Text(new Rect(r.x + 8, r.y + 4, w - 16, 14), HUDMessages.ItemName, 10, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
                RetroGUI.Text(new Rect(r.x + 10, r.y + 20, w - 20, h - 24), HUDMessages.ItemLore ?? "", 8, bone,
                              TextAnchor.UpperCenter, FontStyle.Italic, true, true);
            }
        }

        void DrawDeath(float vw, float vh)
        {
            if (!HUDMessages.DeathShown) return;
            float a = Mathf.Clamp01((Time.unscaledTime - HUDMessages.DeathSince - 0.4f) / 1.2f);
            RetroGUI.Fill(new Rect(0, vh * 0.42f, vw, 34), new Color(0f, 0f, 0f, 0.75f * a));
            var red = RetroPalette.BloodRed * 1.5f; red.a = a;
            RetroGUI.Text(new Rect(0, vh * 0.42f, vw, 34), "TE HAS PERDIDO EN EL SUEÑO", 16, red, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
