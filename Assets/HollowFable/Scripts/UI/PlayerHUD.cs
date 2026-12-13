using HollowFable.AI;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// HUD de juego: vida, estamina, maná y frascos (arriba izq.),
    /// Ecos (abajo der.), prompt de interacción con el glifo del dispositivo activo
    /// (p. ej. △ Descansar), marcador de fijado, barras de enemigos y pantalla de muerte.
    /// </summary>
    public sealed class PlayerHUD : MonoBehaviour
    {
        float _hpGhost = 1f;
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
            if (p == null || HollowFable.World.CryptAwakening.IsPlaying) return;
            EnsureGlyphStyles();

            DrawVitals(p);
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

        /// <summary>
        /// Arriba a la izquierda, exactamente tres barras (canon V3): Vida (roja), Estamina (verde)
        /// y Maná (azul). Su longitud crece con el máximo, como en los soulslike; debajo, los frascos.
        /// </summary>
        void DrawVitals(PlayerController p)
        {
            float x = 10f, y = 10f;
            // Sombra suave detrás de las barras: separa el azul del maná del cielo nocturno.
            float plateW = Mathf.Max(BarWidth(p.Vitals.maxHealth, 1.3f), BarWidth(p.Stamina.max, 1.1f)) + 8f;
            RetroGUI.Fill(new Rect(x - 4, y - 3, plateW, 28), new Color(0.03f, 0.027f, 0.043f, 0.45f));
            RetroGUI.Bar(new Rect(x, y, BarWidth(p.Vitals.maxHealth, 1.3f), 7), p.Vitals.Health01, RetroPalette.HealthRed, _hpGhost);
            RetroGUI.Bar(new Rect(x, y + 9, BarWidth(p.Stamina.max, 1.1f), 5), p.Stamina.Value01, RetroPalette.StaminaGreen);
            RetroGUI.Bar(new Rect(x, y + 16, BarWidth(p.Mana.max, 1.1f), 5), p.Mana.Value01, RetroPalette.ManaBlue);

            var s = GameSession.Instance;
            if (s == null) return;
            var d = s.Data;
            d.EnsureConsumableSlots();
            string activeCons = d.ActiveConsumableId;

            // Consumibles: Frasco de vida (oro), poción de maná fuera de P00 (azul) y consumible finito activo (lino).
            float cx = x;
            if (s.MaxFlasks > 0)
            {
                for (int i = 0; i < s.MaxFlasks; i++) Charge(cx + i * 9f, y + 25f, i < s.Flasks, RetroPalette.AgedGold);
                if (activeCons == Gear.ItemCatalog.LifeFlask)
                    RetroGUI.Frame(new Rect(cx - 2f, y + 23f, s.MaxFlasks * 9f + 2f, 13f), ControlGlyphs.Bone);
                cx += s.MaxFlasks * 9f + 6f;
            }
            if (d.maxManaFlasks > 0)
            {
                for (int i = 0; i < d.maxManaFlasks; i++) Charge(cx + i * 9f, y + 25f, i < d.manaFlasks, RetroPalette.ManaBlue);
                if (activeCons == Gear.ItemCatalog.ManaFlask)
                    RetroGUI.Frame(new Rect(cx - 2f, y + 23f, d.maxManaFlasks * 9f + 2f, 13f), ControlGlyphs.Bone);
                cx += d.maxManaFlasks * 9f + 6f;
            }
            int bandageCount = d.ConsumableCount(Gear.ItemCatalog.LinenBandage);
            if (bandageCount > 0)
            {
                Charge(cx, y + 25f, true, new Color(0.84f, 0.80f, 0.70f, 1f));
                if (activeCons == Gear.ItemCatalog.LinenBandage)
                    RetroGUI.Frame(new Rect(cx - 2f, y + 23f, 11f, 13f), ControlGlyphs.Bone);
                cx += 13f;
            }

            // Línea compacta inferior: consumible activo (o mano vacía), L2 física si existe y clase de carga.
            var g = d.gear;
            var sp = Gear.SpecialResolver.Resolve(g, Gear.GearService.Strength);
            string consPart = string.IsNullOrEmpty(activeCons) ? "" : PlayerController.ConsumableLabel(d) + " · ";
            string spPart = sp.kind == Gear.SpecialKind.None ? "" : "L2 " + Loc.T(sp.name) + " · ";
            string line = consPart + spPart + Loc.F("carga {0}", GearMenu.TierName(p.Profile.tier));
            float textY = (s.MaxFlasks > 0 || d.maxManaFlasks > 0 || bandageCount > 0) ? y + 38f : y + 25f;
            RetroGUI.Text(new Rect(x, textY, 280f, 10f), line, 7, ControlGlyphs.Bone);
        }

        static void Charge(float x, float y, bool full, Color c)
        {
            var r = new Rect(x, y, 7, 9);
            RetroGUI.Fill(r, new Color(0, 0, 0, 0.6f));
            RetroGUI.Frame(r, UITheme.BarFrame);
            if (full) RetroGUI.Fill(new Rect(r.x + 2, r.y + 3, 3, 5), c);
        }

        static float BarWidth(float max, float pxPerPoint) => Mathf.Round(Mathf.Min(max * pxPerPoint, 300f));

        // --------------------------------------------------------------- Ecos

        void DrawEchoes(float vw, float vh)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            string n = s.Echoes.ToString();
            float w = Mathf.Max(60f, RetroGUI.TextWidth(n, 10, FontStyle.Bold) + 40f);
            var r = new Rect(vw - 10f - w, vh - 26f, w, 16f);
            UITheme.Panel(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), 0.92f);
            RetroGUI.Text(new Rect(r.x + 5, r.y, 30, r.height), Loc.T("ECOS"), 7, RetroPalette.AgedGold);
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
            string text = Loc.T(it.Prompt);
            float tw = RetroGUI.TextWidth(text, 9);
            float w = gw + 6 + tw + 16;
            float x = Mathf.Round(vw * 0.5f - w * 0.5f), y = Mathf.Round(vh * 0.72f);
            var r = new Rect(x, y, w, 24);
            UITheme.Panel(r, 0.95f);
            ControlGlyphs.Draw(x + 8, y, 24, glyph, _glyphLight, _glyphDark, s);
            RetroGUI.Text(new Rect(x + 8 + gw + 6, y, tw + 4, 24), text, 9, ControlGlyphs.Bone);
        }

        // ------------------------------------------------------------ mensajes

        static string _lootTitle, _lootSubtitle, _lootLock;
        static float _lootUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBannerStatics()
        {
            _lootTitle = _lootSubtitle = _lootLock = null;
            _lootUntil = 0f;
        }

        /// <summary>Banner compacto de adquisición de loot (~2,5 s, Anexo P00 §03.3 / §06.3): no bloquea el combate.</summary>
        public static void NotifyLootBanner(string title, string subtitle, string lockBadge = null, float seconds = 2.5f)
        {
            _lootTitle = title;
            _lootSubtitle = subtitle;
            _lootLock = lockBadge;
            _lootUntil = Time.unscaledTime + seconds;
        }

        void DrawMessages(float vw, float vh)
        {
            float now = Time.unscaledTime;

            if (_lootTitle != null && now < _lootUntil)
            {
                float a = Mathf.Clamp01((_lootUntil - now) / 0.45f);
                bool hasLock = !string.IsNullOrEmpty(_lootLock);
                float bw = 216f, bh = hasLock ? 44f : 32f;
                var br = new Rect(vw - bw - 12f, 12f, bw, bh);
                UITheme.Panel(br, 0.92f * a);
                var subC = ControlGlyphs.Bone * 0.78f; subC.a = a;
                var titleC = RetroPalette.AgedGold; titleC.a = a;
                RetroGUI.Text(new Rect(br.x + 8f, br.y + 4f, bw - 16f, 10f), _lootSubtitle ?? Loc.T("Nuevo objeto"), 7, subC, TextAnchor.MiddleLeft);
                RetroGUI.Text(new Rect(br.x + 8f, br.y + 15f, bw - 16f, 13f), _lootTitle, 8, titleC, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (hasLock)
                {
                    var lockC = new Color(0.95f, 0.46f, 0.42f, a);
                    RetroGUI.Text(new Rect(br.x + 8f, br.y + 29f, bw - 16f, 11f), _lootLock, 7, lockC, TextAnchor.MiddleLeft, FontStyle.Bold);
                }
            }
            if (HUDMessages.Message != null && now < HUDMessages.MessageUntil)
            {
                float a = Mathf.Clamp01((HUDMessages.MessageUntil - now) / 0.5f);
                // Con el menú del santuario abierto, el aviso va justo debajo del panel.
                float my = MenuState.AnyOpen ? Mathf.Round(vh * 0.28f) + MenuState.OpenPanelHeight + 8f : vh * 0.6f;
                RetroGUI.Text(new Rect(0, my, vw, 14), Loc.T(HUDMessages.Message), 9,
                              new Color(ControlGlyphs.Bone.r, ControlGlyphs.Bone.g, ControlGlyphs.Bone.b, a), TextAnchor.MiddleCenter);
            }

            if (HUDMessages.ItemName != null && now < HUDMessages.ItemUntil)
            {
                float a = Mathf.Clamp01((HUDMessages.ItemUntil - now) / 0.6f);
                float w = 240f, h = 62f;
                var r = new Rect(Mathf.Round((vw - w) * 0.5f), Mathf.Round(vh * 0.22f), w, h);
                UITheme.Panel(r, a);
                var gold = RetroPalette.AgedGold; gold.a = a;
                var bone = ControlGlyphs.Bone; bone.a = a;
                RetroGUI.Text(new Rect(r.x + 10, r.y + 7, w - 20, 14), Loc.T(HUDMessages.ItemName), 10, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
                RetroGUI.Text(new Rect(r.x + 14, r.y + 23, w - 28, h - 28), Loc.T(HUDMessages.ItemLore ?? ""), 8, bone,
                              TextAnchor.UpperCenter, FontStyle.Italic, true, true);
            }
        }

        void DrawDeath(float vw, float vh)
        {
            if (!HUDMessages.DeathShown) return;
            float a = Mathf.Clamp01((Time.unscaledTime - HUDMessages.DeathSince - 0.4f) / 1.2f);
            // Franja negra con filetes dorados y el lema del canon.
            RetroGUI.Fill(new Rect(0, vh * 0.4f, vw, 44), new Color(0.03f, 0.027f, 0.043f, 0.85f * a));
            var gold = UITheme.Gold; gold.a = a * 0.8f;
            RetroGUI.Fill(new Rect(vw * 0.2f, vh * 0.4f + 2, vw * 0.6f, 1), gold);
            RetroGUI.Fill(new Rect(vw * 0.2f, vh * 0.4f + 41, vw * 0.6f, 1), gold);
            var red = new Color32(0xC0, 0x30, 0x48, 255); var rc = (Color)red; rc.a = a;
            RetroGUI.Text(new Rect(0, vh * 0.4f, vw, 44), Loc.T("TU FÁBULA AÚN NO HA TERMINADO"), 16, rc, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
