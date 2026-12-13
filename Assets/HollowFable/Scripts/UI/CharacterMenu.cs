using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Gear;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.Progression;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowFable.UI
{
    /// <summary>
    /// Menú de personaje del kit de interfaz (vistas 01, 04, 05 y 06): pestañas Equipo, Inventario, Estado,
    /// Habilidades y Ajustes en este orden, con L1 / R1. Inventario es <see cref="InventoryMenu"/>, que comparte la
    /// cabecera y el pie de aquí; el resto se dibuja en esta clase. Detiene el tiempo y es el único menú activo.
    /// La validación del equipo y las compras siguen en GearService, GearValidator y SkillTree.
    /// Lienzo de referencia 1600 × 900 del kit escalado a 640 × 360 virtuales y centrado.
    /// </summary>
    public sealed class CharacterMenu : MonoBehaviour
    {
        public const int TabEquip = 0, TabInventory = 1, TabStatus = 2, TabSkills = 3, TabSettings = 4;
        static readonly string[] TabNames = { "Equipo", "Inventario", "Estado", "Habilidades", "Ajustes" };
        static readonly string[] TabGlyphs = { "equipment", "bag", "knight", "skill", "settings" };

        static CharacterMenu _instance;
        bool _open, _fromPause;
        int _tab;
        float _inputAt;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale = -1f;

        // Equipo: 0–2 mano derecha, 3–5 izquierda, 6–9 accesos rápidos.
        int _focus;
        bool _picking;
        int _pickIndex;
        readonly List<string> _candidates = new List<string>();

        // Habilidades.
        int _skill;
        bool _confirming;
        int _confirmIndex;

        readonly OptionsPanel _options = new OptionsPanel();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static bool IsOpen => _instance != null && _instance._open;

        /// <summary>Si vino de la pausa, Volver regresa a ella; si no, a la partida.</summary>
        public static bool FromPause => _instance != null && _instance._fromPause;

        static CharacterMenu EnsureInstance()
        {
            if (_instance != null) return _instance;
            var host = GameSession.Instance != null ? GameSession.Instance.gameObject : new GameObject("[HollowFable.CharacterMenu]");
            _instance = host.GetComponent<CharacterMenu>();
            if (_instance == null) _instance = host.AddComponent<CharacterMenu>();
            return _instance;
        }

        /// <summary>Abre el menú en una pestaña. Inventario abre <see cref="InventoryMenu"/> con la misma cabecera.</summary>
        public static void Open(int tab, bool fromPause)
        {
            if (GameSession.Instance == null) return;
            var m = EnsureInstance();
            m._fromPause = fromPause;
            if (tab == TabInventory)
            {
                m._open = false;
                InventoryMenu.Open(0, fromPause);
                return;
            }
            m._open = true;
            m._tab = tab;
            m._picking = m._confirming = false;
            m._inputAt = Time.unscaledTime + 0.14f;
            m._options.Reset();
            InputRouter.SetGameplayEnabled(false);
            HitStop.BaseScale = 0f;
            Time.timeScale = 0f;
        }

        /// <summary>Cierra sin más (cambio de pestaña) o vuelve a la pausa o a la partida.</summary>
        public static void Close(bool back)
        {
            if (_instance == null) return;
            bool wasOpen = _instance._open;
            _instance._open = false;
            if (!back || !wasOpen) return;
            Leave(_instance._fromPause);
        }

        /// <summary>Salida común del menú de personaje (también desde Inventario).</summary>
        public static void Leave(bool toPause)
        {
            HitStop.BaseScale = 1f;
            Time.timeScale = 1f;
            if (toPause) PauseMenu.Open();
            else InputRouter.SetGameplayEnabled(true);
        }

        /// <summary>L1 / R1: pestaña siguiente desde cualquier pestaña. Devuelve true si ha cambiado.</summary>
        public static bool TickTabs(int current, bool fromPause)
        {
            int dir = InputRouter.TabNext.WasPressedThisFrame() ? 1 : InputRouter.TabPrev.WasPressedThisFrame() ? -1 : 0;
            if (dir == 0) return false;
            int next = (current + dir + TabNames.Length) % TabNames.Length;
            AudioService.Play(Sfx.UIMove);
            if (current == TabInventory) InventoryMenu.Close(resumeGameplay: false, back: false);
            else Close(back: false);
            Open(next, fromPause);
            return true;
        }

        void Update()
        {
            if (!_open) return;
            if (GameSession.Instance == null) { _open = false; return; }
            if (Time.unscaledTime < _inputAt) return;
            if (!_picking && !_confirming && InputRouter.Pause.WasPressedThisFrame()) { Back(); return; }
            if (!_picking && !_confirming && TickTabs(_tab, _fromPause)) return;

            switch (_tab)
            {
                case TabEquip: TickEquip(); break;
                case TabStatus:
                    if (InputRouter.Cancel.WasPressedThisFrame()) Back();
                    break;
                case TabSkills: TickSkills(); break;
                case TabSettings:
                    if (_options.Tick()) Back();
                    break;
            }
        }

        void Back()
        {
            AudioService.Play(Sfx.UISelect);
            Close(back: true);
        }

        // ================================================================ Equipo

        GearSave G => GameSession.Instance.Data.gear;
        SaveData D => GameSession.Instance.Data;

        void TickEquip()
        {
            if (_picking) { TickPicker(); return; }
            if (InputRouter.Cancel.WasPressedThisFrame()) { Back(); return; }
            if (InputRouter.Navigate.WasPressedThisFrame())
            {
                Vector2 v = InputRouter.Navigate.ReadValue<Vector2>();
                int row = _focus < 3 ? 0 : _focus < 6 ? 1 : 2;
                int col = row == 2 ? _focus - 6 : _focus % 3;
                if (Mathf.Abs(v.x) > 0.5f)
                {
                    int n = row == 2 ? 4 : 3;
                    col = (col + (v.x > 0 ? 1 : n - 1)) % n;
                }
                else if (Mathf.Abs(v.y) > 0.5f)
                {
                    row = (row + (v.y < 0 ? 1 : 2)) % 3;
                    col = Mathf.Min(col, row == 2 ? 3 : 2);
                }
                _focus = row == 0 ? col : row == 1 ? 3 + col : 6 + col;
                AudioService.Play(Sfx.UIMove);
                return;
            }
            if (InputRouter.Submit.WasPressedThisFrame())
            {
                BuildCandidates();
                _picking = true;
                _pickIndex = 0;
                AudioService.Play(Sfx.UISelect);
                return;
            }
            if (InputRouter.MenuAlt.WasPressedThisFrame()) { ActivateFocused(); return; }
            if (InputRouter.MenuAlt2.WasPressedThisFrame())
            {
                if (!GearService.ToggleGrip(G, GearService.Strength)) HUDMessages.Show(Loc.T(GearService.Notice), 3f);
                AudioService.Play(Sfx.UISelect);
                GameSession.Instance.Save();
            }
        }

        /// <summary>□: activa la entrada enfocada (la mano pasa por las ranuras con el servicio, que salta las no válidas).</summary>
        void ActivateFocused()
        {
            var g = G;
            int f = GearService.Strength;
            if (_focus >= 6)
            {
                int i = _focus - 6;
                D.EnsureConsumableSlots();
                if (!string.IsNullOrEmpty(D.consumableSlots[i])) D.selectedConsumable = i;
            }
            else
            {
                bool right = _focus < 3;
                int slot = _focus % 3;
                for (int k = 0; k < GearSave.SlotsPerHand && (right ? g.rightIndex : g.leftIndex) != slot; k++)
                    if (!(right ? GearService.CycleRight(g, f) : GearService.CycleLeft(g, f))) break;
                if ((right ? g.rightIndex : g.leftIndex) != slot)
                    HUDMessages.Show(Loc.T(string.IsNullOrEmpty(GearService.Notice) ? "Esa ranura no se puede activar ahora." : GearService.Notice), 3f);
            }
            AudioService.Play(Sfx.UISelect);
            GameSession.Instance.Save();
        }

        void BuildCandidates()
        {
            _candidates.Clear();
            var g = G;
            if (_focus >= 6)
            {
                var d = D;
                _candidates.Add("");
                if (d.maxFlasks > 0) _candidates.Add(ItemCatalog.LifeFlask);
                if (d.maxManaFlasks > 0) _candidates.Add(ItemCatalog.ManaFlask);
                foreach (var c in d.consumables)
                    if (c != null && c.count > 0 && c.id != ItemCatalog.LifeFlask && c.id != ItemCatalog.ManaFlask) _candidates.Add(c.id);
                return;
            }
            _candidates.Add(GearSave.Empty);
            foreach (var w in g.weapons) _candidates.Add(w.guid);
            if (_focus >= 3) foreach (var it in g.items) _candidates.Add(it);
        }

        void TickPicker()
        {
            if (InputRouter.Cancel.WasPressedThisFrame()) { _picking = false; AudioService.Play(Sfx.UISelect); return; }
            if (InputRouter.Navigate.WasPressedThisFrame() && _candidates.Count > 0)
            {
                Vector2 v = InputRouter.Navigate.ReadValue<Vector2>();
                if (Mathf.Abs(v.y) > 0.5f)
                {
                    _pickIndex = (_pickIndex + (v.y < 0 ? 1 : _candidates.Count - 1)) % _candidates.Count;
                    AudioService.Play(Sfx.UIMove);
                }
                return;
            }
            if (!InputRouter.Submit.WasPressedThisFrame() || _candidates.Count == 0) return;
            string entry = _candidates[_pickIndex];
            if (_focus >= 6)
            {
                var d = D;
                d.EnsureConsumableSlots();
                int slot = _focus - 6;
                if (!string.IsNullOrEmpty(entry))
                    for (int i = 0; i < d.consumableSlots.Count; i++)
                        if (d.consumableSlots[i] == entry) d.consumableSlots[i] = ""; // un consumible ocupa un solo acceso
                d.consumableSlots[slot] = entry;
                if (!string.IsNullOrEmpty(entry)) d.selectedConsumable = slot;
                else if (d.selectedConsumable == slot) d.selectedConsumable = -1;
            }
            else if (!GearService.AssignSlot(G, GearService.Strength, _focus < 3, _focus % 3, entry))
                HUDMessages.Show(Loc.T(GearService.Notice), 3f); // se conserva la configuración anterior
            _picking = false;
            AudioService.Play(Sfx.UISelect);
            GameSession.Instance.Save();
        }

        // ============================================================ Habilidades

        void TickSkills()
        {
            var nodes = SkillTree.Nodes;
            if (_confirming)
            {
                if (InputRouter.Cancel.WasPressedThisFrame()) { _confirming = false; AudioService.Play(Sfx.UISelect); return; }
                if (InputRouter.Navigate.WasPressedThisFrame() && Mathf.Abs(InputRouter.Navigate.ReadValue<Vector2>().x) > 0.5f)
                {
                    _confirmIndex = 1 - _confirmIndex;
                    AudioService.Play(Sfx.UIMove);
                    return;
                }
                if (!InputRouter.Submit.WasPressedThisFrame()) return;
                _confirming = false;
                if (_confirmIndex == 1 && SkillTree.TryBuy(D, nodes[_skill].id, SkillMenu.IsSafe()))
                {
                    GameSession.Instance.Save();
                    AudioService.Play(Sfx.Shrine);
                    HUDMessages.ShowItem(nodes[_skill].name, nodes[_skill].effect);
                }
                else AudioService.Play(Sfx.UISelect);
                return;
            }
            if (InputRouter.Cancel.WasPressedThisFrame()) { Back(); return; }
            if (InputRouter.Navigate.WasPressedThisFrame())
            {
                Vector2 v = InputRouter.Navigate.ReadValue<Vector2>();
                // Nodos en columnas por rama (3 por rama, en el orden del árbol).
                int branch = _skill / 3, tier = _skill % 3, branches = Mathf.Max(1, nodes.Length / 3);
                if (Mathf.Abs(v.x) > 0.5f) branch = (branch + (v.x > 0 ? 1 : branches - 1)) % branches;
                else if (Mathf.Abs(v.y) > 0.5f) tier = (tier + (v.y < 0 ? 1 : 2)) % 3;
                _skill = Mathf.Clamp(branch * 3 + tier, 0, nodes.Length - 1);
                AudioService.Play(Sfx.UIMove);
                return;
            }
            if (InputRouter.Submit.WasPressedThisFrame() && !SkillTree.Has(D, nodes[_skill].id))
            {
                _confirming = true;
                _confirmIndex = 0; // el foco empieza en Cancelar
                AudioService.Play(Sfx.UISelect);
            }
        }

        // ================================================================= dibujo

        void OnGUI()
        {
            if (!_open || GameSession.Instance == null) return;
            GUI.depth = 3;
            EnsureGlyphStyles();
            float ox = Backdrop();
            DrawHeader(ox, _tab);
            switch (_tab)
            {
                case TabEquip: DrawEquip(ox); break;
                case TabStatus: DrawStatus(ox); break;
                case TabSkills: DrawSkills(ox); break;
                case TabSettings:
                    _options.Draw(Mathf.Round(ox + 320f - OptionsPanel.Width * 0.5f), 70f, _glyphLight, _glyphDark);
                    break;
            }
            DrawFooter(ox, FooterFor(), _glyphLight, _glyphDark);
        }

        /// <summary>Velo violáceo y origen x del lienzo de 640 centrado. Común a todas las pestañas.</summary>
        public static float Backdrop()
        {
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            var veil = UIKit.Velvet; veil.a = 0.86f;
            RetroGUI.Fill(new Rect(0, 0, vw, vh), veil);
            return Mathf.Round((vw - 640f) * 0.5f);
        }

        /// <summary>Cabecera: L1, las cinco pestañas con su glifo, R1, Ecos y Fragmentos de Fábula a la derecha.</summary>
        public static void DrawHeader(float ox, int tab)
        {
            var s = GameSession.Instance;
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            var st = EnsureStatic();
            float y = 11f;
            ControlGlyphs.Draw(ox + 24, y + 6, 18, ControlGlyphs.ForAction(InputRouter.TabPrev, scheme), st.light, st.dark, sc);
            float x = ox + 56f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                string label = Loc.T(TabNames[i]).ToUpperInvariant();
                float w = RetroGUI.SerifWidth(label, 9) + 22f;
                bool sel = i == tab;
                if (sel)
                {
                    RetroGUI.Fill(new Rect(x - 4, y, w + 8, 30), new Color(UIKit.Focus.r, UIKit.Focus.g, UIKit.Focus.b, 0.45f));
                    RetroGUI.Fill(new Rect(x - 4, y + 29, w + 8, 1), UIKit.Gold);
                    UIKit.Diamond(x + w * 0.5f, y + 30, 6f);
                }
                UIKit.Glyph(new Rect(x, y + 9, 12, 12), TabGlyphs[i], sel ? UIKit.Gold : UIKit.Secondary);
                RetroGUI.SerifText(new Rect(x + 16, y, w, 30), label, 9, sel ? UIKit.Gold : UIKit.Secondary, TextAnchor.MiddleLeft);
                x += w + 10f;
            }
            ControlGlyphs.Draw(x, y + 6, 18, ControlGlyphs.ForAction(InputRouter.TabNext, scheme), st.light, st.dark, sc);
            if (s != null)
            {
                string ff = s.Data.fableShards.ToString(), ec = s.Echoes.ToString();
                float rx = ox + 616f - RetroGUI.TextWidth(ff, 11);
                RetroGUI.Text(new Rect(rx, y, 30, 30), ff, 11, UIKit.Ink);
                UIKit.ItemIcon(new Rect(rx - 16, y + 8, 13, 13), "UI_FABLE_SHARD");
                rx -= 26f + RetroGUI.TextWidth(ec, 11);
                RetroGUI.Text(new Rect(rx, y, 60, 30), ec, 11, UIKit.Ink);
                UIKit.Glyph(new Rect(rx - 16, y + 8, 13, 13), "echo", UIKit.Gold);
            }
            RetroGUI.Fill(new Rect(ox + 24, y + 31, 592, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.6f));
        }

        /// <summary>Pie: acciones del contexto con el glifo del último dispositivo y, a la derecha, la guía.</summary>
        public static void DrawFooter(float ox, (InputAction action, string label)[] actions, GUIStyle light, GUIStyle dark)
        {
            float sc = RetroGUI.Scale, y = 331f;
            var scheme = InputDeviceTracker.Current;
            RetroGUI.Fill(new Rect(ox + 24, y - 4, 592, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.6f));
            float x = ox + 24f;
            foreach (var (action, label) in actions)
            {
                x += ControlGlyphs.Draw(x, y, 18, ControlGlyphs.ForAction(action, scheme), light, dark, sc) + 4f;
                string t = Loc.T(label);
                RetroGUI.Text(new Rect(x, y, 120, 18), t, 8, UIKit.Ink);
                x += RetroGUI.TextWidth(t, 8) + 14f;
            }
            var gc = ControlGlyphs.ForAction(InputRouter.ToggleControls, scheme);
            string ctl = Loc.T("Controles");
            float cx = ox + 616f - RetroGUI.TextWidth(ctl, 8);
            RetroGUI.Text(new Rect(cx, y, 80, 18), ctl, 8, UIKit.Ink);
            ControlGlyphs.Draw(cx - 4 - ControlGlyphs.MeasureWidth(gc, light, sc), y, 18, gc, light, dark, sc);
        }

        (InputAction, string)[] FooterFor()
        {
            switch (_tab)
            {
                case TabEquip:
                    if (_picking) return new[] { (InputRouter.Submit, "Elegir"), (InputRouter.Cancel, "Volver") };
                    return new[] { (InputRouter.Submit, "Cambiar"), (InputRouter.MenuAlt, "Activar"), (InputRouter.MenuAlt2, "Cambiar agarre"), (InputRouter.Cancel, "Volver") };
                case TabSkills:
                    if (_confirming) return new[] { (InputRouter.Submit, "Elegir"), (InputRouter.Cancel, "Cancelar") };
                    return new[] { (InputRouter.Submit, "Aprender"), (InputRouter.Cancel, "Volver") };
                case TabSettings: return new[] { (InputRouter.Submit, "Cambiar"), (InputRouter.Cancel, "Volver") };
                default: return new[] { (InputRouter.Cancel, "Volver") };
            }
        }

        // ---------------------------------------------------------------- Equipo

        void DrawEquip(float ox)
        {
            var g = G;
            var d = D;
            d.EnsureConsumableSlots();
            var left = new Rect(ox + 24, 55, 189, 261);
            UITheme.Panel(left);
            Heading(left.x + 14, left.y + 10, "sword", "Mano derecha", left.width - 28);
            for (int i = 0; i < 3; i++)
                HandSlot(new Rect(left.x + 14 + i * 55, left.y + 26, 48, 42), g.right[i], i, i == g.rightIndex, _focus == i, false, g);
            Heading(left.x + 14, left.y + 80, "shield", "Mano izquierda", left.width - 28);
            for (int i = 0; i < 3; i++)
                HandSlot(new Rect(left.x + 14 + i * 55, left.y + 96, 48, 42), g.left[i], i, i == g.leftIndex, _focus == 3 + i, g.twoHand, g);
            Heading(left.x + 14, left.y + 150, "bottle", "Acceso rápido", left.width - 28);
            for (int i = 0; i < 4; i++)
                QuickSlot(new Rect(left.x + 14 + i * 41, left.y + 166, 36, 34), d, i, _focus == 6 + i);

            // Agarre y carga.
            float ry = left.y + 210;
            RetroGUI.Fill(new Rect(left.x + 14, ry - 3, left.width - 28, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.4f));
            UIKit.Glyph(new Rect(left.x + 14, ry + 2, 10, 10), "grip", UIKit.Secondary);
            RetroGUI.Text(new Rect(left.x + 28, ry, 60, 14), Loc.T("Agarre"), 8, UIKit.Ink);
            RetroGUI.Text(new Rect(left.x + 14, ry, left.width - 28, 14), Loc.T(g.twoHand ? "Dos manos" : "Una mano"), 8, UIKit.Gold, TextAnchor.MiddleRight);
            var ev = GearService.Evaluate(g, GearService.Strength);
            ry += 18;
            UIKit.Glyph(new Rect(left.x + 14, ry + 2, 10, 10), "weight", UIKit.Secondary);
            RetroGUI.Text(new Rect(left.x + 28, ry, 100, 14), Loc.F("Carga {0} / {1}", ev.Weight, ev.Capacity.ToString("0.#")), 8, UIKit.Ink);
            RetroGUI.Text(new Rect(left.x + 14, ry, left.width - 28, 14),
                          GearMenu.TierName(ev.Tier) + " · " + Mathf.RoundToInt(ev.Ratio * 100f) + " %", 8, ev.IsValid ? UIKit.Gold : UIKit.Decrease, TextAnchor.MiddleRight);
            LoadBar(new Rect(left.x + 14, ry + 16, left.width - 28, 3), ev.Ratio);

            DrawHero(ox, Loc.F("Nivel {0}", GameSession.Instance.Data.progression.level));
            DrawSheet(ox, g, d);
        }

        static void Heading(float x, float y, string glyph, string text, float w)
        {
            UIKit.Glyph(new Rect(x, y, 10, 10), glyph, UIKit.Gold);
            string t = Loc.T(text).ToUpperInvariant();
            RetroGUI.SerifText(new Rect(x + 14, y - 2, w, 14), t, 8, UIKit.Gold, TextAnchor.MiddleLeft);
            float tw = RetroGUI.SerifWidth(t, 8);
            RetroGUI.Fill(new Rect(x + 20 + tw, y + 5, Mathf.Max(0, w - tw - 20), 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.5f));
        }

        static void HandSlot(Rect r, string entry, int i, bool active, bool focused, bool stowed, GearSave g)
        {
            string id = EntryId(g, entry);
            UIKit.Slot(r, focused ? UIKit.SlotState.Focused : id == null && entry != GearSave.Empty ? UIKit.SlotState.Empty : UIKit.SlotState.Normal);
            RetroGUI.Text(new Rect(r.x + 4, r.y + 2, 20, 9), UIKit.Roman(i + 1), 6, UIKit.Secondary);
            float a = stowed ? 0.35f : 1f;
            if (id != null) UIKit.ItemIcon(UIKit.Center(r, 34), id, a);
            else if (entry == GearSave.Empty) UIKit.Glyph(UIKit.Center(r, 16), "grip", new Color(1f, 1f, 1f, 0.6f * a)); // mano vacía a propósito
            if (stowed && id != null) UIKit.Glyph(new Rect(r.xMax - 11, r.y + 3, 8, 8), "lock", UIKit.Secondary);
            // Aviso: la pieza no se puede empuñar con la Fuerza actual.
            var w = g.Weapon(entry);
            var def = GearCatalog.Def(w != null ? w.defId : entry);
            if (def != null && def.kind == GearKind.Weapon && GearService.Strength < GearCatalog.F2(def))
                RetroGUI.Text(new Rect(r.xMax - 9, r.yMax - 12, 6, 10), "!", 9, UIKit.Decrease, TextAnchor.MiddleCenter);
            if (active) UIKit.Diamond(r.center.x, r.yMax, 7f);
        }

        static void QuickSlot(Rect r, SaveData d, int i, bool focused)
        {
            string id = d.consumableSlots[i];
            bool has = !string.IsNullOrEmpty(id);
            UIKit.Slot(r, focused ? UIKit.SlotState.Focused : has ? UIKit.SlotState.Normal : UIKit.SlotState.Empty);
            RetroGUI.Text(new Rect(r.x + 3, r.y + 2, 20, 9), UIKit.Roman(i + 1), 6, UIKit.Secondary);
            if (has)
            {
                UIKit.ItemIcon(UIKit.Center(r, 26), id);
                RetroGUI.Text(new Rect(r.x, r.yMax - 11, r.width - 3, 9), CountText(d, id), 6, UIKit.Ink, TextAnchor.MiddleRight);
            }
            if (i == d.selectedConsumable && has) UIKit.Diamond(r.center.x, r.yMax, 7f);
        }

        static string CountText(SaveData d, string id) =>
            id == ItemCatalog.LifeFlask ? d.flasks + "/" + d.maxFlasks :
            id == ItemCatalog.ManaFlask ? d.manaFlasks + "/" + d.maxManaFlasks : "×" + d.ConsumableCount(id);

        static void LoadBar(Rect r, float ratio)
        {
            RetroGUI.Fill(r, new Color(0f, 0f, 0f, 0.6f));
            RetroGUI.Fill(new Rect(r.x, r.y, Mathf.Round(r.width * Mathf.Clamp01(ratio)), r.height), ratio > 1f ? UIKit.Decrease : UIKit.GoldDark);
            // Umbrales de 50 % y 75 % (ligera, media y pesada).
            RetroGUI.Fill(new Rect(Mathf.Round(r.x + r.width * 0.5f), r.y - 2, 1, r.height + 4), UIKit.Gold);
            RetroGUI.Fill(new Rect(Mathf.Round(r.x + r.width * 0.75f), r.y - 2, 1, r.height + 4), UIKit.Gold);
        }

        /// <summary>Centro: el Desnombrado bajo un arco con rosetón (retrato temporal del kit hasta tener vista 3D).</summary>
        public static void DrawHero(float ox, string subtitle)
        {
            var r = new Rect(ox + 225, 55, 190, 261);
            UIKit.Glyph(new Rect(r.x - 6, r.y - 4, r.width + 12, r.height - 10), "arco", new Color(1f, 1f, 1f, 0.55f));
            UIKit.Glyph(new Rect(r.x + 25, r.y + 40, 140, 140), "roseton", new Color(1f, 1f, 1f, 0.22f));
            var portrait = Resources.Load<Texture2D>("UI/Arte/Desnombrado");
            if (portrait != null) UIKit.Draw(new Rect(r.x + 20, r.y + 18, 150, 200), portrait, Color.white);
            RetroGUI.SerifText(new Rect(r.x, r.y + 222, r.width, 16), Loc.T("El Desnombrado").ToUpperInvariant(), 10, UIKit.Gold);
            RetroGUI.Text(new Rect(r.x, r.y + 238, r.width, 12), subtitle, 8, UIKit.Secondary, TextAnchor.MiddleCenter);
        }

        void DrawSheet(float ox, GearSave g, SaveData d)
        {
            var r = new Rect(ox + 427, 55, 189, 261);
            UITheme.Panel(r);
            string section = _focus < 3 ? Loc.T("Mano derecha") : _focus < 6 ? Loc.T("Mano izquierda") : Loc.T("Acceso rápido");
            int idx = _focus < 6 ? _focus % 3 : _focus - 6;
            RetroGUI.SerifText(new Rect(r.x, r.y + 10, r.width, 10), (section + " · " + UIKit.Roman(idx + 1)).ToUpperInvariant(), 6, UIKit.GoldDark);

            if (_picking) { DrawPicker(r, g, d); return; }

            string entry = _focus < 3 ? g.right[_focus] : _focus < 6 ? g.left[_focus - 3] : d.consumableSlots[_focus - 6];
            string id = _focus < 6 ? EntryId(g, entry) : string.IsNullOrEmpty(entry) ? null : entry;
            if (id == null)
            {
                RetroGUI.Text(new Rect(r.x, r.y + 30, r.width, 14), Loc.T(entry == GearSave.Empty ? "Mano vacía" : "Ranura libre"), 11, UIKit.Ink, TextAnchor.MiddleCenter);
                RetroGUI.Text(new Rect(r.x + 14, r.y + 60, r.width - 28, 60),
                              Loc.T(entry == GearSave.Empty ? "Una mano vacía a propósito también entra al alternar." : "Pulsa Cambiar para asignar una pieza. Las ranuras libres se saltan al alternar."),
                              7, UIKit.Secondary, TextAnchor.UpperCenter, FontStyle.Italic, true, true);
                return;
            }
            ItemSheet(r, g, d, id, g.Weapon(entry));
        }

        /// <summary>Ficha de una pieza: nombre, dibujo grande, familia y cifras (vista 01 y 03).</summary>
        public static void ItemSheet(Rect r, GearSave g, SaveData d, string id, WeaponInstance w)
        {
            var gd = GearCatalog.Def(id);
            var it = ItemCatalog.Def(id);
            string name = gd != null ? Loc.T(gd.name) : it != null ? Loc.T(it.name) : id;
            if (w != null && w.upgrade > 0) name += " +" + w.upgrade;
            RetroGUI.Text(new Rect(r.x + 8, r.y + 22, r.width - 16, 16), name, 11, UIKit.Ink, TextAnchor.MiddleCenter);
            UIKit.Glyph(new Rect(r.x + r.width * 0.5f - 40, r.y + 42, 80, 80), "roseton", new Color(1f, 1f, 1f, 0.18f));
            UIKit.ItemIcon(new Rect(r.x + r.width * 0.5f - 36, r.y + 46, 72, 72), id);
            string family = gd != null && gd.kind == GearKind.Weapon ? Loc.T(GearCatalog.Family(gd.familyId).name)
                          : gd != null && gd.kind == GearKind.Shield ? Loc.T("Escudo")
                          : gd != null && gd.kind == GearKind.Spell ? Loc.T("Hechizo") : Loc.T("Consumible");
            RetroGUI.Text(new Rect(r.x, r.y + 122, r.width, 12), family, 8, UIKit.Gold, TextAnchor.MiddleCenter);
            UIKit.Separator(new Rect(r.x + 40, r.y + 135, r.width - 80, 5));

            var rows = new List<(string glyph, string label, string value)>();
            if (gd != null && gd.kind == GearKind.Weapon)
            {
                rows.Add(("sword", Loc.T("Daño base"), Mathf.RoundToInt(gd.baseDamage * (1f + GearService.UpgradeStep * (w != null ? w.upgrade : 0))).ToString()));
                rows.Add(("weight", Loc.T("Peso"), gd.weight.ToString()));
                rows.Add(("grip", Loc.T("Fuerza · una mano"), GearCatalog.F1(gd).ToString()));
                rows.Add(("dual", Loc.T("Fuerza · dos manos"), GearCatalog.F2(gd).ToString()));
                var art = SpecialResolver.Art(gd.artId);
                if (art.name != null) rows.Add(("star", Loc.T(art.name), Loc.F("{0} maná", art.cost)));
            }
            else if (gd != null)
            {
                rows.Add(("weight", Loc.T("Peso"), gd.weight.ToString()));
                if (gd.kind == GearKind.Shield) { rows.Add(("dual", Loc.T("Fuerza"), gd.requirement.ToString())); rows.Add(("shield", Loc.T("Parry"), "L1")); }
            }
            else if (it != null)
            {
                rows.Add(("bag", Loc.T("Cantidad"), CountText(d, id)));
                if (it.healHp > 0) rows.Add(("hp", Loc.T("Curación"), "+" + it.healHp));
                if (it.healMana > 0) rows.Add(("mana", Loc.T("Maná"), "+" + it.healMana));
                bool refills = id == ItemCatalog.LifeFlask || id == ItemCatalog.ManaFlask;
                rows.Add(("bottle", Loc.T("Se recarga al descansar"), Loc.T(refills ? "Sí" : "No")));
            }
            float y = r.y + 144;
            foreach (var (glyph, label, value) in rows)
            {
                UIKit.Glyph(new Rect(r.x + 14, y + 3, 9, 9), glyph, UIKit.Secondary);
                RetroGUI.Text(new Rect(r.x + 27, y, r.width - 40, 15), label, 8, UIKit.Ink);
                RetroGUI.Text(new Rect(r.x + 14, y, r.width - 28, 15), value, 8, UIKit.Ink, TextAnchor.MiddleRight);
                RetroGUI.Fill(new Rect(r.x + 14, y + 15, r.width - 28, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.25f));
                y += 16;
            }
            string desc = gd != null && gd.kind == GearKind.Weapon ? InventoryMenu.WeaponDescription(id, gd) : it != null ? Loc.T(it.description) : "";
            if (!string.IsNullOrEmpty(desc))
                RetroGUI.Text(new Rect(r.x + 14, y + 3, r.width - 28, r.yMax - y - 12), desc, 7, UIKit.Secondary, TextAnchor.UpperLeft, FontStyle.Italic, true, true);
        }

        /// <summary>Lista de candidatos con la vista previa del cambio (cifras anteriores → nuevas) antes de confirmar.</summary>
        void DrawPicker(Rect r, GearSave g, SaveData d)
        {
            RetroGUI.SerifText(new Rect(r.x, r.y + 22, r.width, 14), Loc.T("Elegir pieza"), 10, UIKit.Ink);
            int first = Mathf.Clamp(_pickIndex - 4, 0, Mathf.Max(0, _candidates.Count - 8));
            float y = r.y + 42;
            for (int i = first; i < Mathf.Min(_candidates.Count, first + 8); i++)
            {
                string e = _candidates[i];
                var row = new Rect(r.x + 10, y, r.width - 20, 14);
                UIKit.Row(row, i == _pickIndex);
                string id = _focus < 6 ? EntryId(g, e) : string.IsNullOrEmpty(e) ? null : e;
                string label = id == null ? Loc.T(_focus < 6 ? (e == GearSave.Empty ? "Mano vacía" : "Sin asignar") : "Vacío") : Name(id, g.Weapon(e));
                if (id != null) UIKit.ItemIcon(new Rect(row.x + 4, row.y + 1, 12, 12), id);
                RetroGUI.Text(new Rect(row.x + 20, row.y, row.width - 24, 14), label, 8, i == _pickIndex ? UIKit.Ink : UIKit.Secondary);
                y += 15;
            }
            if (_focus >= 6 || _candidates.Count == 0) return;

            // Vista previa con el validador: daño, peso y carga antes → después.
            bool right = _focus < 3;
            int slot = _focus % 3;
            string cand = _candidates[_pickIndex];
            var p = GearService.Proposal(g);
            bool activeSlot = right ? slot == g.rightIndex : slot == g.leftIndex;
            if (activeSlot) { if (right) p.right = cand; else p.left = cand; }
            int f = GearService.Strength;
            var before = GearService.Evaluate(g, f);
            var after = GearValidator.Evaluate(p, f, g);
            float py = r.y + 168;
            UIKit.Separator(new Rect(r.x + 40, py - 6, r.width - 80, 5));
            var cw = g.Weapon(cand);
            var cd = GearCatalog.Def(cw != null ? cw.defId : cand);
            if (cd != null && cd.kind == GearKind.Weapon)
            {
                var cur = GearService.ActiveRightWeaponDef(g);
                if (right) Compare(r, ref py, Loc.T("Daño base"), cur != null ? cur.baseDamage : 0, cd.baseDamage);
                RetroGUI.Text(new Rect(r.x + 14, py, r.width - 28, 14), Loc.F("Fuerza: una mano {0} · dos manos {1}", GearCatalog.F1(cd), GearCatalog.F2(cd)), 7, UIKit.Secondary);
                py += 14;
            }
            Compare(r, ref py, Loc.T("Carga"), before.Weight, after.Weight);
            if (!activeSlot)
                RetroGUI.Text(new Rect(r.x + 14, py, r.width - 28, 24), Loc.T("Ranura en reserva: se puede guardar aunque aún no se pueda empuñar."), 7, UIKit.Secondary, TextAnchor.UpperLeft, FontStyle.Italic, true, true);
            else if (!after.IsValid)
            {
                UIKit.Glyph(new Rect(r.x + 14, py + 2, 9, 9), "warn", UIKit.Decrease);
                RetroGUI.Text(new Rect(r.x + 26, py, r.width - 40, 30), after.Message, 7, UIKit.Decrease, TextAnchor.UpperLeft, FontStyle.Normal, true, true);
            }
        }

        static void Compare(Rect r, ref float y, string label, float before, float after)
        {
            RetroGUI.Text(new Rect(r.x + 14, y, r.width - 28, 14), label, 8, UIKit.Ink);
            var c = after > before ? UIKit.Increase : after < before ? UIKit.Decrease : UIKit.Ink;
            if (label == Loc.T("Carga")) c = after > before ? UIKit.Decrease : after < before ? UIKit.Increase : UIKit.Ink; // menos peso es mejor
            RetroGUI.Text(new Rect(r.x + 14, y, r.width - 28, 14), Mathf.RoundToInt(before) + " → " + Mathf.RoundToInt(after), 8, c, TextAnchor.MiddleRight);
            y += 15;
        }

        static string Name(string id, WeaponInstance w)
        {
            var gd = GearCatalog.Def(id);
            var it = ItemCatalog.Def(id);
            string n = gd != null ? Loc.T(gd.name) : it != null ? Loc.T(it.name) : id;
            return w != null && w.upgrade > 0 ? n + " +" + w.upgrade : n;
        }

        static string EntryId(GearSave g, string entry)
        {
            if (string.IsNullOrEmpty(entry) || entry == GearSave.Empty) return null;
            var w = g.Weapon(entry);
            return w != null ? w.defId : entry;
        }

        // ----------------------------------------------------------------- Estado

        void DrawStatus(float ox)
        {
            var s = GameSession.Instance;
            var d = s.Data;
            var p = d.progression;
            var pc = PlayerController.Instance;
            var left = new Rect(ox + 24, 55, 189, 261);
            UITheme.Panel(left);
            Heading(left.x + 14, left.y + 10, "knight", "Atributos", left.width - 28);
            float y = left.y + 28;
            void Row(Rect panel, ref float yy, string glyph, string label, string value)
            {
                UIKit.Glyph(new Rect(panel.x + 14, yy + 3, 9, 9), glyph, UIKit.Secondary);
                RetroGUI.Text(new Rect(panel.x + 27, yy, panel.width - 40, 15), label, 8, UIKit.Ink);
                RetroGUI.Text(new Rect(panel.x + 14, yy, panel.width - 28, 15), value, 8, UIKit.Ink, TextAnchor.MiddleRight);
                RetroGUI.Fill(new Rect(panel.x + 14, yy + 15, panel.width - 28, 1), new Color(UIKit.GoldDark.r, UIKit.GoldDark.g, UIKit.GoldDark.b, 0.25f));
                yy += 16;
            }
            Row(left, ref y, "star", Loc.T("Nivel"), p.level.ToString());
            Row(left, ref y, "hp", Loc.T("Vida"), (1 + p.lifeRank).ToString());
            Row(left, ref y, "sword", Loc.T("Fuerza"), (1 + p.strengthRank).ToString());
            Row(left, ref y, "stamina", Loc.T("Resistencia"), (1 + p.enduranceRank).ToString());
            Row(left, ref y, "mana", Loc.T("Magia"), (1 + p.magicRank).ToString());
            y += 6;
            Heading(left.x + 14, y, "echo", "Monedas", left.width - 28);
            y += 18;
            Row(left, ref y, "echo", Loc.T("Ecos"), s.Echoes.ToString());
            Row(left, ref y, "ff", Loc.T("Fragmentos de Fábula"), d.fableShards.ToString());
            RetroGUI.Text(new Rect(left.x + 14, left.yMax - 30, left.width - 28, 20), Loc.T("Los atributos se suben en los Santuarios del Silencio."), 7, UIKit.Secondary, TextAnchor.UpperLeft, FontStyle.Italic, true, true);

            DrawHero(ox, Loc.F("Nivel {0}", p.level));

            var right = new Rect(ox + 427, 55, 189, 261);
            UITheme.Panel(right);
            Heading(right.x + 14, right.y + 10, "hp", "Recursos", right.width - 28);
            y = right.y + 28;
            if (pc != null)
            {
                Row(right, ref y, "hp", Loc.T("Vida"), Mathf.CeilToInt(pc.Vitals.Health) + " / " + Mathf.RoundToInt(pc.Vitals.maxHealth));
                Row(right, ref y, "stamina", Loc.T("Estamina"), Mathf.RoundToInt(pc.Stamina.max).ToString());
                Row(right, ref y, "mana", Loc.T("Maná"), Mathf.FloorToInt(pc.Mana.Value) + " / " + Mathf.RoundToInt(pc.Mana.max));
            }
            var g = d.gear;
            var ev = GearService.Evaluate(g, GearService.Strength);
            Row(right, ref y, "weight", Loc.T("Carga"), ev.Weight + " / " + ev.Capacity.ToString("0.#") + " · " + GearMenu.TierName(ev.Tier));
            y += 6;
            Heading(right.x + 14, y, "equipment", "Configuración activa", right.width - 28);
            y += 18;
            var rd = GearService.ActiveRightWeaponDef(g);
            var ld = GearService.ActiveLeftDef(g);
            Row(right, ref y, "sword", Loc.T("Derecha"), rd != null ? Loc.T(rd.name) : Loc.T("Vacía"));
            Row(right, ref y, "shield", Loc.T("Izquierda"), g.twoHand ? Loc.T("Guardada") : ld != null ? Loc.T(ld.name) : Loc.T("Vacía"));
            Row(right, ref y, "grip", Loc.T("Agarre"), Loc.T(g.twoHand ? "Dos manos" : "Una mano"));
            var sp = SpecialResolver.Resolve(g, GearService.Strength);
            Row(right, ref y, "star", "L2", sp.kind == SpecialKind.None ? Loc.T("Nada") : Loc.T(sp.name));
        }

        // ------------------------------------------------------------- Habilidades

        void DrawSkills(float ox)
        {
            var d = D;
            var nodes = SkillTree.Nodes;
            var body = new Rect(ox + 24, 55, 395, 261);
            UITheme.Panel(body);
            int branches = nodes.Length / 3;
            float cw = (body.width - 28) / Mathf.Max(1, branches);
            for (int b = 0; b < branches; b++)
            {
                float cx = body.x + 14 + b * cw;
                RetroGUI.SerifText(new Rect(cx, body.y + 10, cw - 6, 14), Loc.T(nodes[b * 3].branch).ToUpperInvariant(), 8, UIKit.Gold);
                for (int t = 0; t < 3; t++)
                {
                    int i = b * 3 + t;
                    var n = nodes[i];
                    var r = new Rect(cx + 2, body.y + 32 + t * 72, cw - 10, 64);
                    bool learned = SkillTree.Has(d, n.id);
                    bool open = !learned && (string.IsNullOrEmpty(n.prereq) || SkillTree.Has(d, n.prereq));
                    UIKit.Slot(r, i == _skill ? UIKit.SlotState.Focused : open || learned ? UIKit.SlotState.Normal : UIKit.SlotState.Empty);
                    UIKit.Glyph(new Rect(r.center.x - 9, r.y + 6, 18, 18), learned ? "star" : open ? "skill" : "lock",
                                learned ? UIKit.Gold : open ? UIKit.Ink : UIKit.Secondary * 0.7f);
                    RetroGUI.Text(new Rect(r.x + 2, r.y + 26, r.width - 4, 22), Loc.T(n.name), 7, learned ? UIKit.Gold : UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Normal, true, true);
                    RetroGUI.Text(new Rect(r.x, r.y + 48, r.width, 12), learned ? Loc.T("Aprendida") : Loc.F("{0} FF", n.cost), 7,
                                  learned ? UIKit.Increase : open ? UIKit.Gold : UIKit.Secondary, TextAnchor.MiddleCenter);
                    if (t < 2) RetroGUI.Fill(new Rect(r.center.x, r.yMax, 1, 8), UIKit.GoldDark);
                }
            }

            var sheet = new Rect(ox + 427, 55, 189, 261);
            UITheme.Panel(sheet);
            var node = nodes[_skill];
            bool has = SkillTree.Has(d, node.id);
            RetroGUI.SerifText(new Rect(sheet.x, sheet.y + 10, sheet.width, 10), Loc.T(node.branch).ToUpperInvariant(), 6, UIKit.GoldDark);
            RetroGUI.Text(new Rect(sheet.x + 8, sheet.y + 22, sheet.width - 16, 16), Loc.T(node.name), 11, UIKit.Ink, TextAnchor.MiddleCenter);
            UIKit.Separator(new Rect(sheet.x + 40, sheet.y + 42, sheet.width - 80, 5));
            RetroGUI.Text(new Rect(sheet.x + 14, sheet.y + 52, sheet.width - 28, 40), Loc.T(node.effect), 8, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true, true);
            float y = sheet.y + 100;
            RetroGUI.Text(new Rect(sheet.x + 14, y, sheet.width - 28, 15), Loc.T("Coste"), 8, UIKit.Ink);
            RetroGUI.Text(new Rect(sheet.x + 14, y, sheet.width - 28, 15), Loc.F("{0} FF (tienes {1})", node.cost, d.fableShards), 8, UIKit.Gold, TextAnchor.MiddleRight);
            y += 16;
            if (!string.IsNullOrEmpty(node.prereq))
            {
                var pre = SkillTree.Node(node.prereq);
                RetroGUI.Text(new Rect(sheet.x + 14, y, sheet.width - 28, 15), Loc.T("Requiere"), 8, UIKit.Ink);
                RetroGUI.Text(new Rect(sheet.x + 14, y, sheet.width - 28, 15), pre != null ? Loc.T(pre.name) : node.prereq, 8, UIKit.Secondary, TextAnchor.MiddleRight);
                y += 16;
            }
            string why = has ? null : SkillTree.Blocker(d, node.id, SkillMenu.IsSafe());
            string state = has ? Loc.T("Ya aprendida.") : why != null ? Loc.T(why) : Loc.T("Disponible.");
            RetroGUI.Text(new Rect(sheet.x + 14, y + 4, sheet.width - 28, 40), state, 7, has ? UIKit.Increase : why != null ? UIKit.Decrease : UIKit.Gold,
                          TextAnchor.UpperLeft, FontStyle.Italic, true, true);

            if (_confirming)
            {
                // Confirmación del gasto, con el foco inicial en Cancelar.
                float vw = RetroGUI.VW, vh = RetroGUI.VH;
                RetroGUI.Fill(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.45f));
                var c = new Rect(Mathf.Round((vw - 250) * 0.5f), Mathf.Round(vh * 0.36f), 250, 84);
                UITheme.Panel(c);
                RetroGUI.SerifText(new Rect(c.x, c.y + 10, c.width, 14), Loc.T("¿Aprender esta habilidad?"), 9, UIKit.Gold);
                RetroGUI.Text(new Rect(c.x, c.y + 28, c.width, 12), Loc.F("{0} · {1} FF", Loc.T(node.name), node.cost), 8, UIKit.Ink, TextAnchor.MiddleCenter);
                string[] opts = { Loc.T("Cancelar"), Loc.T("Aprender") };
                for (int i = 0; i < 2; i++)
                {
                    var b = new Rect(c.x + 20 + i * 110, c.y + 52, 100, 16);
                    UIKit.Row(b, i == _confirmIndex);
                    RetroGUI.Text(b, opts[i], 8, i == _confirmIndex ? UIKit.Ink : UIKit.Secondary, TextAnchor.MiddleCenter);
                }
            }
        }

        // ------------------------------------------------------------------ util

        struct GlyphStyles { public GUIStyle light, dark; public float scale; }
        static GlyphStyles _static;

        static GlyphStyles EnsureStatic()
        {
            float s = RetroGUI.Scale;
            if (_static.light != null && Mathf.Approximately(_static.scale, s)) return _static;
            _static.scale = s;
            _static.light = new GUIStyle(RetroGUI.Style(8, TextAnchor.MiddleCenter, FontStyle.Bold));
            _static.light.normal.textColor = ControlGlyphs.Bone;
            _static.dark = new GUIStyle(_static.light);
            _static.dark.normal.textColor = ControlGlyphs.Ink;
            return _static;
        }

        void EnsureGlyphStyles()
        {
            var st = EnsureStatic();
            _glyphLight = st.light;
            _glyphDark = st.dark;
            _glyphScale = st.scale;
        }
    }
}
