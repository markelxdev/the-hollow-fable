using HollowFable.AI;
using HollowFable.Gear;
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
            DrawCross(p, vh);
            DrawEchoes(vw, vh);
            DrawHints(vw);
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
        /// Arriba a la izquierda (kit, vista 07): emblema del Desnombrado y exactamente tres barras (canon V3), Vida
        /// (roja), Estamina (verde) y Maná (azul). Su longitud crece con el máximo, como en los soulslike.
        /// </summary>
        void DrawVitals(PlayerController p)
        {
            float x = 16f, y = 14f;
            float hx = x + 24f;
            UIKit.Bar(new Rect(hx, y + 5, BarWidth(p.Vitals.maxHealth, 1.37f), 7), p.Vitals.Health01, UIKit.BarKind.Health, _hpGhost);
            UIKit.Bar(new Rect(hx, y + 14, BarWidth(p.Stamina.max, 1.15f), 5), p.Stamina.Value01, UIKit.BarKind.Stamina);
            UIKit.Bar(new Rect(hx, y + 21, BarWidth(p.Mana.max, 1.25f), 5), p.Mana.Value01, UIKit.BarKind.Mana);
            // El emblema va encima del arranque de las barras, como un broche.
            UIKit.Glyph(new Rect(x - 6, y - 6, 40, 40), "emblema", Color.white);
        }

        static float BarWidth(float max, float pxPerPoint) => Mathf.Round(Mathf.Min(max * pxPerPoint, 300f));

        // ------------------------------------------------------------ cruceta

        string _lastRight, _lastLeft, _lastCons;
        bool _lastTwoHand;
        string _changedName;
        float _changedUntil;

        /// <summary>
        /// Cruceta funcional abajo a la izquierda: derecha e izquierda muestran las piezas activas, arriba el agarre y
        /// abajo el consumible con su cantidad. Rombos de posición para las tres entradas de cada mano y los cuatro
        /// accesos. La izquierda guardada a dos manos se ve atenuada con candado. Al cambiar, se nombra la pieza.
        /// </summary>
        void DrawCross(PlayerController p, float vh)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var d = s.Data;
            var g = d.gear;
            if (g == null) return;
            d.EnsureConsumableSlots();
            string cons = d.ActiveConsumableId;
            TrackChanges(g, d, cons);

            float ox = 18f, oy = Mathf.Round(vh - 14f - 122f);
            UIKit.Glyph(new Rect(ox + 38, oy + 32, 34, 34), "roseton", new Color(1f, 1f, 1f, 0.35f));

            // Arriba: agarre.
            var up = new Rect(ox + 39, oy, 26, 26);
            UIKit.Slot(up, UIKit.SlotState.Normal, 0.95f);
            UIKit.Glyph(UIKit.Center(up, 14), g.twoHand ? "dual" : "grip", UIKit.Ink);
            RetroGUI.Text(new Rect(up.xMax - 9, up.yMax - 10, 7, 8), g.twoHand ? "II" : "I", 6, UIKit.Secondary, TextAnchor.MiddleRight);
            Arrow(up.x - 2, up.yMax - 2, 270f);

            // Izquierda: escudo, arma o hechizo (atenuado y con candado si está guardado por el agarre a dos manos).
            var left = new Rect(ox, oy + 28, 34, 34);
            string leftId = EntryItemId(g, g.LeftEntry);
            UIKit.Slot(left, leftId == null ? UIKit.SlotState.Empty : UIKit.SlotState.Normal, 0.95f);
            if (leftId != null)
            {
                UIKit.ItemIcon(UIKit.Center(left, 28), leftId, g.twoHand ? 0.35f : 1f);
                if (g.twoHand) UIKit.Glyph(new Rect(left.xMax - 11, left.y + 3, 8, 8), "lock", UIKit.Secondary);
            }
            Arrow(left.x - 2, left.yMax - 2, 180f);
            Dots(left.center.x, left.yMax + 4, GearSave.SlotsPerHand, g.leftIndex);

            // Derecha: arma.
            var right = new Rect(ox + 71, oy + 28, 34, 34);
            string rightId = EntryItemId(g, g.RightEntry);
            UIKit.Slot(right, rightId == null ? UIKit.SlotState.Empty : UIKit.SlotState.Normal, 0.95f);
            if (rightId != null) UIKit.ItemIcon(UIKit.Center(right, 28), rightId);
            Arrow(right.xMax + 2, right.yMax - 2, 0f);
            Dots(right.center.x, right.yMax + 4, GearSave.SlotsPerHand, g.rightIndex);

            // Abajo: consumible activo y su cantidad.
            var down = new Rect(ox + 36, oy + 66, 34, 34);
            UIKit.Slot(down, string.IsNullOrEmpty(cons) ? UIKit.SlotState.Empty : UIKit.SlotState.Normal, 0.95f);
            if (!string.IsNullOrEmpty(cons))
            {
                UIKit.ItemIcon(UIKit.Center(down, 28), cons);
                string count = cons == Gear.ItemCatalog.LifeFlask ? d.flasks + "/" + d.maxFlasks
                             : cons == Gear.ItemCatalog.ManaFlask ? d.manaFlasks + "/" + d.maxManaFlasks
                             : "×" + d.ConsumableCount(cons);
                RetroGUI.Text(new Rect(down.x, down.yMax - 11, down.width - 3, 9), count, 7, UIKit.Ink, TextAnchor.MiddleRight);
            }
            Arrow(down.x - 2, down.yMax - 2, 90f);
            Dots(down.center.x, down.yMax + 4, d.consumableSlots.Count, d.selectedConsumable);

            // Debajo: botón de uso y nombre del consumible.
            if (!string.IsNullOrEmpty(cons))
            {
                float sc = RetroGUI.Scale;
                var glyph = ControlGlyphs.ForAction(InputRouter.Heal, InputDeviceTracker.Current);
                float gx = ox + 8;
                gx += ControlGlyphs.Draw(gx, oy + 108, 14, glyph, _glyphLight, _glyphDark, sc) + 3;
                RetroGUI.Text(new Rect(gx, oy + 108, 140, 14), ItemName(cons), 8, UIKit.Ink);
            }

            // Nombre de la pieza recién cambiada, junto a la cruceta.
            if (_changedName != null && Time.unscaledTime < _changedUntil)
            {
                float a = Mathf.Clamp01((_changedUntil - Time.unscaledTime) / 0.4f);
                var c = UIKit.Gold; c.a = a;
                RetroGUI.Text(new Rect(ox + 110, oy + 38, 160, 14), _changedName, 8, c);
            }
        }

        void TrackChanges(GearSave g, SaveData d, string cons)
        {
            string r = g.RightEntry, l = g.LeftEntry;
            if (_lastRight == null && _lastLeft == null && _lastCons == null)
            {
                _lastRight = r ?? ""; _lastLeft = l ?? ""; _lastCons = cons ?? ""; _lastTwoHand = g.twoHand;
                return;
            }
            string changed = null;
            if ((r ?? "") != _lastRight) changed = ItemName(EntryItemId(g, r)) ?? Loc.T("Mano vacía");
            else if ((l ?? "") != _lastLeft) changed = ItemName(EntryItemId(g, l)) ?? Loc.T("Mano vacía");
            else if (g.twoHand != _lastTwoHand) changed = Loc.T(g.twoHand ? "Dos manos" : "Una mano");
            else if ((cons ?? "") != _lastCons) changed = ItemName(cons);
            _lastRight = r ?? ""; _lastLeft = l ?? ""; _lastCons = cons ?? ""; _lastTwoHand = g.twoHand;
            if (changed != null) { _changedName = changed; _changedUntil = Time.unscaledTime + 1.6f; }
        }

        /// <summary>ID de catálogo de una entrada de mano (GUID de arma o ID de objeto); null si está libre o vacía.</summary>
        static string EntryItemId(GearSave g, string entry)
        {
            if (string.IsNullOrEmpty(entry) || entry == GearSave.Empty) return null;
            var w = g.Weapon(entry);
            return w != null ? w.defId : entry;
        }

        static string ItemName(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var gd = Gear.GearCatalog.Def(id);
            if (gd != null) return Loc.T(gd.name);
            var it = Gear.ItemCatalog.Def(id);
            return it != null ? Loc.T(it.name) : id;
        }

        /// <summary>Flecha de la cruceta en un círculo pequeño (0° derecha, 90° abajo, 180° izquierda, 270° arriba).</summary>
        static void Arrow(float cx, float cy, float degrees)
        {
            RetroGUI.Fill(new Rect(cx - 4, cy - 4, 8, 8), new Color(0.06f, 0.055f, 0.12f, 0.9f));
            RetroGUI.Frame(new Rect(cx - 4, cy - 4, 8, 8), UIKit.GoldDark);
            var t = UIKit.Glyph("right");
            if (t == null) return;
            var m = GUI.matrix;
            var r = RetroGUI.R(cx - 3, cy - 3, 6, 6);
            GUIUtility.RotateAroundPivot(degrees, r.center);
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
            GUI.matrix = m;
        }

        /// <summary>Rombos de posición: el activo en oro, el resto apagados.</summary>
        static void Dots(float cx, float y, int count, int active)
        {
            float x0 = cx - (count - 1) * 3f;
            for (int i = 0; i < count; i++) UIKit.Diamond(x0 + i * 6f, y, 5f, i == active ? 1f : 0.3f);
        }

        // --------------------------------------------------------------- Ecos

        void DrawEchoes(float vw, float vh)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            string n = s.Echoes.ToString();
            float w = Mathf.Max(84f, RetroGUI.TextWidth(n, 12) + 58f);
            var r = new Rect(vw - 18f - w, vh - 18f - 22f, w, 22f);
            var bg = UIKit.Piece("eco_fondo");
            if (bg != null) UIKit.Draw(r, bg, Color.white);
            else UITheme.Panel(r, 0.92f);
            UIKit.Glyph(new Rect(r.x + 12, r.y + 5, 12, 12), "echo", UIKit.Gold);
            RetroGUI.SerifText(new Rect(r.x + 28, r.y, 30, r.height), Loc.T("ECOS"), 7, UIKit.GoldDark, TextAnchor.MiddleLeft);
            RetroGUI.Text(new Rect(r.x, r.y, r.width - 7, r.height), n, 12, UIKit.Ink, TextAnchor.MiddleRight);
        }

        /// <summary>Arriba a la derecha: cómo abrir la guía de controles y el menú (sustituye a la lista fija).</summary>
        void DrawHints(float vw)
        {
            if (MenuState.AnyOpen || ControlsHUD.Showing) return;
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            var gm = ControlGlyphs.ForAction(InputRouter.Pause, scheme);
            var gc = ControlGlyphs.ForAction(InputRouter.ToggleControls, scheme);
            string menu = Loc.T("Menú"), ctl = Loc.T("Controles");
            float wm = ControlGlyphs.MeasureWidth(gm, _glyphLight, sc) / sc, wc = ControlGlyphs.MeasureWidth(gc, _glyphLight, sc) / sc;
            float x = vw - 16f - wm - 4 - RetroGUI.TextWidth(menu, 8);
            ControlGlyphs.Draw(x, 12, 16, gm, _glyphLight, _glyphDark, sc);
            RetroGUI.Text(new Rect(x + wm + 4, 12, 60, 16), menu, 8, UIKit.Ink);
            x -= 14 + wc + 4 + RetroGUI.TextWidth(ctl, 8);
            ControlGlyphs.Draw(x, 12, 16, gc, _glyphLight, _glyphDark, sc);
            RetroGUI.Text(new Rect(x + wc + 4, 12, 70, 16), ctl, 8, UIKit.Ink);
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
                UIKit.Bar(new Rect(Mathf.Round(x - 20), Mathf.Round(y), 40, 4), d.Health01, UIKit.BarKind.Health);
            }

            var t = p.LockTarget;
            if (t != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(t.Center);
                if (vp.z > 0f)
                {
                    float x = Mathf.Round(vp.x * vw), y = Mathf.Round((1f - vp.y) * vh);
                    // Rombo del kit sobre el punto de objetivo real.
                    UIKit.Diamond(x, y, 9f);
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
            // Franja de la vista 07: velo oscuro con filetes dorados que se apagan hacia los lados.
            RetroGUI.Fill(new Rect(x - 30, y, w + 60, 24), new Color(0.06f, 0.055f, 0.12f, 0.55f));
            RetroGUI.Fill(r, new Color(0.06f, 0.055f, 0.12f, 0.35f));
            RetroGUI.Fill(new Rect(x - 30, y, w + 60, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.45f));
            RetroGUI.Fill(new Rect(x - 30, y + 23, w + 60, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.45f));
            RetroGUI.Fill(new Rect(x, y, w, 1), UIKit.GoldDark);
            RetroGUI.Fill(new Rect(x, y + 23, w, 1), UIKit.GoldDark);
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
