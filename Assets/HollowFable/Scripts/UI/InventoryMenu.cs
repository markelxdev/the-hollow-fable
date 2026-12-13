using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Gear;
using HollowFable.Input;
using HollowFable.Player;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Menú completo de Inventario e Inspección N64 (Anexo P00 §06.2–§06.4):
    /// 5 categorías (Armas, Escudos, Consumibles, Materiales, Objetos clave), iconos 2D retro propios,
    /// ficha de inspección con peso, requisitos F2/F1, daño/curación, descripción, carga activa y asignación
    /// a las 4 ranuras rápidas de consumibles o salto directo a las ranuras de mano (GearMenu).
    /// </summary>
    public sealed class InventoryMenu : MonoBehaviour
    {
        static InventoryMenu _instance;

        static readonly string[] TabNames = { "Armas", "Escudos", "Consumibles", "Materiales", "Objetos clave" };
        const float WinW = 420f, WinH = 224f;

        struct Entry
        {
            public string id;
            public string weaponGuid;
            public string title;
            public string badge;
            public string subtitle;
            public string description;
            public string statsLine;
            public string iconStyle;
            public bool locked;
            public ItemCategory category;
        }

        bool _open, _fromPause;
        int _tab;
        const int Cols = 6, Rows = 4;
        int _index;
        int _slotPickMode = -1; // >=0 cuando se elige en cuál de las 4 ranuras rápidas colocar un consumible
        float _inputAt;
        readonly List<Entry> _entries = new List<Entry>();
        readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static bool IsOpen => _instance != null && _instance._open;
        public static float PanelHeight => WinH;

        static InventoryMenu EnsureInstance()
        {
            if (_instance != null) return _instance;
            var host = GameSession.Instance != null ? GameSession.Instance.gameObject : new GameObject("[HollowFable.InventoryUI]");
            _instance = host.GetComponent<InventoryMenu>();
            if (_instance == null) _instance = host.AddComponent<InventoryMenu>();
            return _instance;
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
        }

        public static void Open(int initialTab = 0, bool fromPause = false)
        {
            var ui = EnsureInstance();
            if (GameSession.Instance == null) return;
            ui._open = true;
            ui._fromPause = fromPause;
            ui._tab = Mathf.Clamp(initialTab, 0, TabNames.Length - 1);
            ui._index = 0;
            ui._slotPickMode = -1;
            ui._inputAt = Time.unscaledTime + 0.14f;
            ui.RebuildEntries();
            InputRouter.SetGameplayEnabled(false);
            HitStop.BaseScale = 0f;
            Time.timeScale = 0f;
        }

        /// <summary>back = false: cambio de pestaña, el tiempo sigue parado. Si vino de la pausa, vuelve a ella.</summary>
        public static void Close(bool resumeGameplay = true, bool back = true)
        {
            if (_instance == null || !_instance._open) return;
            _instance._open = false;
            _instance._slotPickMode = -1;
            if (!back) return;
            if (_instance._fromPause) { CharacterMenu.Leave(true); return; }
            HitStop.BaseScale = 1f;
            Time.timeScale = 1f;
            if (resumeGameplay) InputRouter.SetGameplayEnabled(true);
        }

        void Update()
        {
            if (!_open) return;
            if (GameSession.Instance == null) { Close(); return; }
            if (Time.unscaledTime < _inputAt) return;

            if (_slotPickMode >= 0)
            {
                TickSlotPicker();
                return;
            }

            if (InputRouter.Cancel.WasPressedThisFrame() || InputRouter.Pause.WasPressedThisFrame())
            {
                AudioService.Play(Sfx.UISelect);
                Close();
                return;
            }
            if (CharacterMenu.TickTabs(CharacterMenu.TabInventory, _fromPause)) return;

            // L2 / R2: categoría; la cruceta se mueve por la cuadrícula.
            int page = InputRouter.PageNext.WasPressedThisFrame() ? 1 : InputRouter.PagePrev.WasPressedThisFrame() ? -1 : 0;
            if (page != 0)
            {
                _tab = (_tab + page + TabNames.Length) % TabNames.Length;
                _index = 0;
                RebuildEntries();
                AudioService.Play(Sfx.UIMove);
                _inputAt = Time.unscaledTime + 0.12f;
                return;
            }
            Vector2 nav = InputRouter.Navigate.ReadValue<Vector2>();
            if (InputRouter.Navigate.WasPressedThisFrame() && _entries.Count > 0)
            {
                int n = _entries.Count;
                if (Mathf.Abs(nav.x) > 0.5f) _index = (_index + (nav.x > 0f ? 1 : n - 1)) % n;
                else if (Mathf.Abs(nav.y) > 0.5f) _index = Mathf.Clamp(_index + (nav.y < 0f ? Cols : -Cols), 0, n - 1);
                AudioService.Play(Sfx.UIMove);
                _inputAt = Time.unscaledTime + 0.10f;
                return;
            }

            if (InputRouter.Submit.WasPressedThisFrame() && _entries.Count > 0)
            {
                var e = _entries[Mathf.Clamp(_index, 0, _entries.Count - 1)];
                if (e.category == ItemCategory.Weapon || e.category == ItemCategory.Shield)
                {
                    AudioService.Play(Sfx.UISelect);
                    Close(resumeGameplay: false, back: false);
                    CharacterMenu.Open(CharacterMenu.TabEquip, _fromPause); // las manos se asignan en Equipo
                }
                else if (e.category == ItemCategory.Consumable)
                {
                    AudioService.Play(Sfx.UISelect);
                    _slotPickMode = 0;
                    _inputAt = Time.unscaledTime + 0.12f;
                }
            }
        }

        void TickSlotPicker()
        {
            if (InputRouter.Cancel.WasPressedThisFrame())
            {
                AudioService.Play(Sfx.UISelect);
                _slotPickMode = -1;
                return;
            }
            if (InputRouter.Navigate.WasPressedThisFrame())
            {
                Vector2 nav = InputRouter.Navigate.ReadValue<Vector2>();
                if (Mathf.Abs(nav.y) > 0.5f || Mathf.Abs(nav.x) > 0.5f)
                {
                    int delta = (nav.y < -0.5f || nav.x > 0.5f) ? 1 : 3;
                    _slotPickMode = (_slotPickMode + delta) % 4;
                    AudioService.Play(Sfx.UIMove);
                }
            }
            if (InputRouter.Submit.WasPressedThisFrame() && _entries.Count > 0)
            {
                var d = GameSession.Instance.Data;
                var e = _entries[Mathf.Clamp(_index, 0, _entries.Count - 1)];
                d.EnsureConsumableSlots();
                for (int i = 0; i < 4; i++)
                    if (d.consumableSlots[i] == e.id) d.consumableSlots[i] = "";
                d.consumableSlots[_slotPickMode] = e.id;
                d.selectedConsumable = _slotPickMode;
                AudioService.Play(Sfx.UISelect);
                _slotPickMode = -1;
                RebuildEntries();
            }
        }

        void RebuildEntries()
        {
            _entries.Clear();
            var s = GameSession.Instance;
            if (s == null) return;
            var d = s.Data;
            var g = d.gear;
            int str = GearService.Strength;

            switch (_tab)
            {
                case 0: // Armas
                    foreach (var w in g.weapons)
                    {
                        var def = GearCatalog.Def(w.defId);
                        if (def == null) continue;
                        int f2 = GearCatalog.F2(def), f1 = GearCatalog.F1(def);
                        bool locked = str < f2;
                        bool activeR = g.RightEntry == w.guid;
                        bool activeL = !g.twoHand && g.LeftEntry == w.guid;
                        string badge = activeR ? (g.twoHand ? "2M" : "DER") : activeL ? "IZQ" : locked ? ("F" + f2) : "";
                        var art = SpecialResolver.Art(def.artId);
                        string artTxt = art.name != null ? $" · {Loc.T("Arte 2M")}: {Loc.T(art.name)} ({art.cost} MP)" : "";
                        var itemSpec = ItemCatalog.Def(w.defId);
                        _entries.Add(new Entry
                        {
                            id = w.defId,
                            weaponGuid = w.guid,
                            title = Loc.T(def.name) + (w.upgrade > 0 ? " +" + w.upgrade : ""),
                            badge = badge,
                            subtitle = Loc.T(GearCatalog.Family(def.familyId).name),
                            description = WeaponDescription(w.defId, def),
                            statsLine = Loc.F("Daño {0} · Peso {1} · F2 {2} / F1 {3}",
                                Mathf.RoundToInt(def.baseDamage * (1f + GearService.UpgradeStep * w.upgrade)), def.weight, f2, f1) + artTxt,
                            iconStyle = WeaponIcon(def),
                            locked = locked,
                            category = ItemCategory.Weapon,
                        });
                    }
                    break;

                case 1: // Escudos
                    foreach (var it in g.items)
                    {
                        var def = GearCatalog.Def(it);
                        if (def == null || def.kind != GearKind.Shield) continue;
                        bool active = !g.twoHand && g.LeftEntry == it;
                        bool inSlot = g.left.Contains(it);
                        _entries.Add(new Entry
                        {
                            id = it,
                            title = Loc.T(def.name),
                            badge = active ? "IZQ" : inSlot ? "RAN" : "",
                            subtitle = Loc.T("Escudo"),
                            description = Loc.T("Óvalo apuntado de tablones oscuros con umbo y aro de hierro remachado. En la mano izquierda permite desviar golpes con L1."),
                            statsLine = Loc.F("Peso {0} · Fuerza {1} · Parry (L1)", def.weight, def.requirement),
                            iconStyle = "wood_shield",
                            locked = str < def.requirement,
                            category = ItemCategory.Shield,
                        });
                    }
                    break;

                case 2: // Consumibles
                    d.EnsureConsumableSlots();
                    if (d.maxFlasks > 0)
                    {
                        var def = ItemCatalog.Def(ItemCatalog.LifeFlask);
                        int sl = d.consumableSlots.IndexOf(ItemCatalog.LifeFlask);
                        _entries.Add(new Entry
                        {
                            id = ItemCatalog.LifeFlask,
                            title = Loc.T(def.name),
                            badge = $"{d.flasks}/{d.maxFlasks}" + (sl >= 0 ? $" [R{sl + 1}]" : ""),
                            subtitle = Loc.T("Consumible recargable"),
                            description = Loc.T(def.description),
                            statsLine = Loc.F("+{0} Vida · {1} s · Recarga en Santuario", def.healHp, def.useDuration.ToString("0.0")),
                            iconStyle = def.iconStyle,
                            category = ItemCategory.Consumable,
                        });
                    }
                    if (d.maxManaFlasks > 0)
                    {
                        var def = ItemCatalog.Def(ItemCatalog.ManaFlask);
                        int sl = d.consumableSlots.IndexOf(ItemCatalog.ManaFlask);
                        _entries.Add(new Entry
                        {
                            id = ItemCatalog.ManaFlask,
                            title = Loc.T(def.name),
                            badge = $"{d.manaFlasks}/{d.maxManaFlasks}" + (sl >= 0 ? $" [R{sl + 1}]" : ""),
                            subtitle = Loc.T("Consumible recargable"),
                            description = Loc.T(def.description),
                            statsLine = Loc.F("+{0} Maná · Recarga en Santuario", def.healMana),
                            iconStyle = def.iconStyle,
                            category = ItemCategory.Consumable,
                        });
                    }
                    foreach (var c in d.consumables)
                    {
                        if (c == null || c.count <= 0 || c.id == ItemCatalog.LifeFlask || c.id == ItemCatalog.ManaFlask) continue;
                        var def = ItemCatalog.Def(c.id);
                        if (def == null) continue;
                        int sl = d.consumableSlots.IndexOf(c.id);
                        _entries.Add(new Entry
                        {
                            id = c.id,
                            title = Loc.T(def.name),
                            badge = "×" + c.count + (sl >= 0 ? $" [R{sl + 1}]" : ""),
                            subtitle = Loc.T("Consumible finito"),
                            description = Loc.T(def.description),
                            statsLine = Loc.F("+{0} Vida · {1} s · Uso único", def.healHp, def.useDuration.ToString("0.0")),
                            iconStyle = def.iconStyle,
                            category = ItemCategory.Consumable,
                        });
                    }
                    break;

                case 3: // Materiales
                    var matCounts = new Dictionary<string, int>();
                    foreach (var m in d.materials)
                    {
                        string norm = Smithing.NormalizeId(m);
                        matCounts[norm] = matCounts.TryGetValue(norm, out int n) ? n + 1 : 1;
                    }
                    foreach (var kv in matCounts)
                    {
                        var def = ItemCatalog.Def(kv.Key);
                        string name = def != null ? def.name : Smithing.MaterialName(kv.Key);
                        string desc = def != null ? def.description : "Material empleado en el yunque del Atrio.";
                        _entries.Add(new Entry
                        {
                            id = kv.Key,
                            title = Loc.T(name),
                            badge = "×" + kv.Value,
                            subtitle = Loc.T("Material"),
                            description = Loc.T(desc),
                            statsLine = Loc.F("Cantidad en posesión: {0}", kv.Value),
                            iconStyle = def != null ? def.iconStyle : "funerary_iron",
                            category = ItemCategory.Material,
                        });
                    }
                    break;

                case 4: // Objetos clave
                    foreach (var kid in d.keyItems)
                    {
                        var def = ItemCatalog.Def(kid);
                        if (def == null) continue;
                        _entries.Add(new Entry
                        {
                            id = kid,
                            title = Loc.T(def.name),
                            badge = Loc.T("Clave"),
                            subtitle = Loc.T("Objeto clave narrativo"),
                            description = Loc.T(def.description),
                            statsLine = Loc.T("No se pierde al morir ni se equipa en combate."),
                            iconStyle = def.iconStyle,
                            category = ItemCategory.KeyItem,
                        });
                    }
                    break;
            }

            if (_index >= _entries.Count) _index = Mathf.Max(0, _entries.Count - 1);
        }

        public static string WeaponDescription(string defId, GearDefinition d)
        {
            switch (defId)
            {
                case GearCatalog.StarterSword:
                case GearCatalog.LegacyStarterSword:
                    return Loc.T("Hoja corta de hierro apagado con pomo de bronce oscuro. Equilibrada para quien acaba de ponerse en pie.");
                case GearCatalog.VigilDagger:
                case "DAGA_CEREMONIAL":
                    return Loc.T("Hoja estrecha de doble filo usada en los oficios del osario. A dos manos ejecuta Paso Hendido; en pareja con espada a Fuerza 3 o más permite Corte Cruzado.");
                case GearCatalog.VigilRapier:
                case "ESTOQUE_GASTADO":
                    return Loc.T("Hoja fina y larga con guarda de lazo en bronce envejecido. Exige pulso firme antes de poder esgrimirse.");
                default:
                    return Loc.F("{0} ({1}).", Loc.T(d.name), Loc.T(GearCatalog.Family(d.familyId).name));
            }
        }

        static string WeaponIcon(GearDefinition d)
        {
            switch (d.familyId)
            {
                case "DAGA": return "vigil_dagger";
                case "FINA": return "vigil_rapier";
                default: return "short_sword";
            }
        }

        void OnGUI()
        {
            if (!_open || GameSession.Instance == null) return;
            GUI.depth = 3;
            EnsureGlyphStyles();
            float ox = CharacterMenu.Backdrop();
            CharacterMenu.DrawHeader(ox, CharacterMenu.TabInventory);
            var d = GameSession.Instance.Data;

            // Categorías con L2 / R2 (vista 03).
            var body = new Rect(ox + 24, 55, 395, 261);
            UITheme.Panel(body);
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            ControlGlyphs.Draw(body.x + 12, body.y + 8, 16, ControlGlyphs.ForAction(InputRouter.PagePrev, scheme), _glyphLight, _glyphDark, sc);
            float cw = (body.width - 80f) / TabNames.Length;
            for (int t = 0; t < TabNames.Length; t++)
            {
                var tr = new Rect(body.x + 40 + t * cw, body.y + 8, cw, 16);
                bool sel = t == _tab;
                RetroGUI.Text(tr, Loc.T(TabNames[t]), 7, sel ? UIKit.Gold : UIKit.Secondary, TextAnchor.MiddleCenter);
                if (sel) RetroGUI.Fill(new Rect(tr.x + 6, tr.yMax, tr.width - 12, 1), UIKit.Gold);
            }
            ControlGlyphs.Draw(body.xMax - 30, body.y + 8, 16, ControlGlyphs.ForAction(InputRouter.PageNext, scheme), _glyphLight, _glyphDark, sc);

            // Cuadrícula de 6 columnas; desplaza por filas si no cabe.
            const float S = 56f, Gap = 5f;
            float gx = body.x + Mathf.Round((body.width - (Cols * S + (Cols - 1) * Gap)) * 0.5f), gy = body.y + 32;
            int firstRow = Mathf.Max(0, _index / Cols - (Rows - 1));
            for (int k = 0; k < Cols * Rows; k++)
            {
                int i = firstRow * Cols + k;
                var r = new Rect(gx + (k % Cols) * (S + Gap), gy + (k / Cols) * (S + Gap) - 8, S, S - 8);
                if (i >= _entries.Count) { UIKit.Slot(r, UIKit.SlotState.Empty, 0.5f); continue; }
                var e = _entries[i];
                bool sel = i == _index;
                UIKit.Slot(r, sel ? UIKit.SlotState.Focused : UIKit.SlotState.Normal);
                if (!UIKit.ItemIcon(UIKit.Center(r, 36), e.id, e.locked ? 0.5f : 1f))
                    GUI.DrawTexture(UIKit.Center(r, 28).ScaleRect(sc), GetIcon(e.iconStyle), ScaleMode.ScaleToFit);
                if (!string.IsNullOrEmpty(e.badge))
                    RetroGUI.Text(new Rect(r.x, r.yMax - 11, r.width - 3, 9), e.badge, 6, e.locked ? UIKit.Decrease : UIKit.Ink, TextAnchor.MiddleRight);
                if (e.locked) UIKit.Glyph(new Rect(r.x + 3, r.y + 3, 8, 8), "lock", UIKit.Decrease);
            }
            if (_entries.Count == 0)
                RetroGUI.Text(new Rect(body.x, gy + 80, body.width, 14), Loc.T("Ningún objeto en esta categoría."), 8, UIKit.Secondary, TextAnchor.MiddleCenter, FontStyle.Italic);

            // Accesos rápidos de consumibles bajo la cuadrícula.
            d.EnsureConsumableSlots();
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(body.x + 14 + i * 40, body.yMax - 34, 34, 26);
                string cid = d.consumableSlots[i];
                UIKit.Slot(r, _slotPickMode == i ? UIKit.SlotState.Focused : string.IsNullOrEmpty(cid) ? UIKit.SlotState.Empty : UIKit.SlotState.Normal);
                if (!string.IsNullOrEmpty(cid)) UIKit.ItemIcon(UIKit.Center(r, 20), cid);
                RetroGUI.Text(new Rect(r.x + 2, r.y + 1, 14, 8), UIKit.Roman(i + 1), 5, UIKit.Secondary);
                if (d.selectedConsumable == i && !string.IsNullOrEmpty(cid)) UIKit.Diamond(r.center.x, r.yMax, 6f);
            }
            var ev = GearService.Evaluate(d.gear, GearService.Strength);
            RetroGUI.Text(new Rect(body.x + 180, body.yMax - 34, body.width - 194, 26),
                          Loc.F("Carga {0} / {1} · {2}", ev.Weight, ev.Capacity.ToString("0.#"), GearMenu.TierName(ev.Tier)), 7, UIKit.Secondary, TextAnchor.MiddleRight);

            // Ficha del objeto enfocado.
            var sheet = new Rect(ox + 427, 55, 189, 261);
            if (_entries.Count > 0)
            {
                var cur = _entries[Mathf.Clamp(_index, 0, _entries.Count - 1)];
                if (cur.category == ItemCategory.Weapon || cur.category == ItemCategory.Shield || cur.category == ItemCategory.Consumable)
                {
                    UITheme.Panel(sheet);
                    CharacterMenu.ItemSheet(sheet, d.gear, d, cur.id, d.gear.Weapon(cur.weaponGuid));
                }
                else DrawPlainSheet(sheet, cur);
            }
            else UITheme.Panel(sheet);

            string act = _slotPickMode >= 0 ? "Asignar acceso"
                       : _entries.Count == 0 ? null
                       : (_tab == 0 || _tab == 1) ? "Equipar" : _tab == 2 ? "Acceso rápido" : null;
            var acts = act != null
                ? new[] { (InputRouter.Submit, act), (InputRouter.Cancel, _slotPickMode >= 0 ? "Cancelar" : "Volver") }
                : new[] { (InputRouter.Cancel, "Volver") };
            CharacterMenu.DrawFooter(ox, acts, _glyphLight, _glyphDark);
        }

        /// <summary>Materiales y objetos clave: dibujo, nombre, tipo, cantidad y descripción.</summary>
        void DrawPlainSheet(Rect r, Entry e)
        {
            UITheme.Panel(r);
            RetroGUI.Text(new Rect(r.x + 8, r.y + 14, r.width - 16, 16), e.title, 11, UIKit.Ink, TextAnchor.MiddleCenter);
            UIKit.Glyph(new Rect(r.center.x - 40, r.y + 34, 80, 80), "roseton", new Color(1f, 1f, 1f, 0.18f));
            if (!UIKit.ItemIcon(new Rect(r.center.x - 36, r.y + 38, 72, 72), e.id))
                GUI.DrawTexture(new Rect(r.center.x - 24, r.y + 50, 48, 48).ScaleRect(RetroGUI.Scale), GetIcon(e.iconStyle), ScaleMode.ScaleToFit);
            RetroGUI.Text(new Rect(r.x, r.y + 114, r.width, 12), e.subtitle, 8, UIKit.Gold, TextAnchor.MiddleCenter);
            UIKit.Separator(new Rect(r.x + 40, r.y + 128, r.width - 80, 5));
            RetroGUI.Text(new Rect(r.x + 14, r.y + 138, r.width - 28, 24), e.statsLine, 8, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true, true);
            RetroGUI.Text(new Rect(r.x + 14, r.y + 166, r.width - 28, 86), e.description, 7, UIKit.Secondary, TextAnchor.UpperLeft, FontStyle.Italic, true, true);
        }

        Texture2D GetIcon(string style)
        {
            style = string.IsNullOrEmpty(style) ? "funerary_iron" : style;
            if (_icons.TryGetValue(style, out var tex) && tex != null) return tex;
            tex = BuildProceduralIcon(style);
            _icons[style] = tex;
            return tex;
        }

        static Texture2D BuildProceduralIcon(string style)
        {
            const int N = 16;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            void Set(int x, int y, Color c)
            {
                if (x >= 0 && x < N && y >= 0 && y < N) px[y * N + x] = c;
            }

            Color iron = new Color(0.76f, 0.80f, 0.86f, 1f);
            Color bronze = new Color(0.78f, 0.60f, 0.32f, 1f);
            Color wood = new Color(0.46f, 0.30f, 0.18f, 1f);
            Color amber = new Color(0.86f, 0.28f, 0.20f, 1f);
            Color linen = new Color(0.86f, 0.82f, 0.72f, 1f);
            Color nacre = new Color(0.72f, 0.84f, 0.98f, 1f);

            switch (style)
            {
                case "short_sword":
                    for (int i = 4; i <= 13; i++) { Set(i, i, iron); Set(i - 1, i, iron * 0.8f); }
                    for (int g = -2; g <= 2; g++) Set(4 - g, 4 + g, bronze);
                    Set(2, 2, wood); Set(3, 3, wood); Set(1, 1, bronze);
                    break;
                case "vigil_dagger":
                    for (int i = 5; i <= 11; i++) Set(i, i, iron);
                    Set(3, 5, bronze); Set(5, 3, bronze); Set(4, 4, bronze);
                    Set(2, 2, wood); Set(3, 3, wood);
                    break;
                case "vigil_rapier":
                    for (int i = 4; i <= 14; i++) Set(i, i, iron);
                    Set(3, 5, bronze); Set(5, 3, bronze); Set(4, 5, bronze); Set(5, 4, bronze); Set(3, 4, bronze);
                    Set(2, 2, wood); Set(1, 1, bronze);
                    break;
                case "wood_shield":
                    for (int y = 2; y <= 13; y++)
                    {
                        int hw = y < 6 ? y - 1 : 5;
                        for (int x = 8 - hw; x <= 7 + hw; x++)
                            Set(x, y, (x == 8 - hw || x == 7 + hw || y == 13) ? iron * 0.7f : wood);
                    }
                    Set(7, 8, iron); Set(8, 8, iron); Set(7, 7, iron); Set(8, 7, iron);
                    break;
                case "life_flask":
                    for (int y = 2; y <= 9; y++)
                        for (int x = 5; x <= 10; x++)
                            if (!((y == 2 || y == 9) && (x == 5 || x == 10))) Set(x, y, (x == 6 && y >= 5) ? amber * 1.25f : amber);
                    Set(7, 10, bronze); Set(8, 10, bronze); Set(7, 11, bronze); Set(8, 11, bronze);
                    Set(7, 12, wood); Set(8, 12, wood);
                    break;
                case "linen_bandage":
                    for (int y = 5; y <= 10; y++)
                        for (int x = 3; x <= 12; x++)
                            Set(x, y, x == 7 || x == 8 ? wood : linen);
                    break;
                case "resonant_scale":
                    for (int y = 3; y <= 12; y++)
                        for (int x = 4; x <= 11; x++)
                            if (Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f) < 5.2f) Set(x, y, (x + y) % 3 == 0 ? Color.white : nacre);
                    break;
                case "calcified_fragment":
                    for (int y = 3; y <= 12; y++)
                        for (int x = 5; x <= 11; x++)
                            if (Mathf.Abs(x - 8f) * 1.2f + Mathf.Abs(y - 7.5f) < 5.5f) Set(x, y, x == y - 1 ? linen : iron * 0.65f);
                    break;
                case "key_resonance":
                case "key_seal":
                    for (int y = 3; y <= 12; y++)
                        for (int x = 3; x <= 12; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f));
                            if (d < 4.6f) Set(x, y, style == "key_seal" ? amber : bronze);
                        }
                    break;
                default:
                    for (int y = 4; y <= 11; y++)
                        for (int x = 4; x <= 11; x++)
                            if (x <= 7 || y <= 6) Set(x, y, iron * 0.72f);
                    Set(6, 5, bronze); Set(9, 5, bronze);
                    break;
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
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
    }

    internal static class InventoryRectExt
    {
        public static Rect ScaleRect(this Rect r, float s) => new Rect(r.x * s, r.y * s, r.width * s, r.height * s);
    }
}
