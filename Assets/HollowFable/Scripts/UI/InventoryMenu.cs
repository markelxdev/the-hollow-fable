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

        bool _open;
        int _tab;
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

        public static void Open(int initialTab = 0)
        {
            var ui = EnsureInstance();
            if (GameSession.Instance == null) return;
            ui._open = true;
            ui._tab = Mathf.Clamp(initialTab, 0, TabNames.Length - 1);
            ui._index = 0;
            ui._slotPickMode = -1;
            ui._inputAt = Time.unscaledTime + 0.14f;
            ui.RebuildEntries();
            InputRouter.SetGameplayEnabled(false);
            HitStop.BaseScale = 0f;
            Time.timeScale = 0f;
        }

        public static void Close(bool resumeGameplay = true)
        {
            if (_instance == null || !_instance._open) return;
            _instance._open = false;
            _instance._slotPickMode = -1;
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

            Vector2 nav = InputRouter.Navigate.ReadValue<Vector2>();
            bool navTriggered = InputRouter.Navigate.WasPressedThisFrame();
            if (navTriggered && Mathf.Abs(nav.x) > 0.5f)
            {
                _tab = (_tab + (nav.x > 0f ? 1 : TabNames.Length - 1)) % TabNames.Length;
                _index = 0;
                RebuildEntries();
                AudioService.Play(Sfx.UIMove);
                _inputAt = Time.unscaledTime + 0.12f;
                return;
            }
            if (navTriggered && Mathf.Abs(nav.y) > 0.5f && _entries.Count > 0)
            {
                _index = (_index + (nav.y < 0f ? 1 : _entries.Count - 1)) % _entries.Count;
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
                    Close(resumeGameplay: false);
                    GearMenu.Open();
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

        static string WeaponDescription(string defId, GearDefinition d)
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

            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            var veil = RetroPalette.AbyssBlack; veil.a = 0.68f;
            RetroGUI.Fill(new Rect(0, 0, vw, vh), veil);

            float x = Mathf.Round((vw - WinW) * 0.5f), y = Mathf.Round((vh - WinH) * 0.5f);
            var panel = new Rect(x, y, WinW, WinH);
            UITheme.Panel(panel);
            UITheme.Title(new Rect(x, y + 6f, WinW, 14f), Loc.T("INVENTARIO"));

            var d = GameSession.Instance.Data;
            var ev = GearService.Evaluate(d.gear, GearService.Strength);
            string capStr = (ev.Capacity2 % 2 == 0) ? (ev.Capacity2 / 2).ToString() : (ev.Capacity2 * 0.5f).ToString("0.0");
            string headStat = Loc.F("Fuerza {0} · Carga {1}/{2} ({3}) · FF {4}",
                GearService.Strength, ev.Weight, capStr, GearMenu.TierName(ev.Tier), d.fableShards);
            RetroGUI.Text(new Rect(x, y + 20f, WinW, 10f), headStat, 7, ControlGlyphs.Bone * 0.85f, TextAnchor.MiddleCenter);

            // Barra de 5 pestañas
            float tabW = (WinW - 24f) / TabNames.Length;
            for (int t = 0; t < TabNames.Length; t++)
            {
                var tr = new Rect(x + 12f + t * tabW, y + 33f, tabW - 2f, 15f);
                bool sel = t == _tab;
                RetroGUI.Fill(tr, sel ? new Color(0.28f, 0.22f, 0.14f, 0.9f) : new Color(0.05f, 0.04f, 0.07f, 0.6f));
                RetroGUI.Frame(tr, sel ? RetroPalette.AgedGold : UITheme.BarFrame);
                RetroGUI.Text(tr, Loc.T(TabNames[t]), 7, sel ? RetroPalette.AgedGold : ControlGlyphs.Bone * 0.78f,
                              TextAnchor.MiddleCenter, sel ? FontStyle.Bold : FontStyle.Normal);
            }

            // Columna izquierda: lista de objetos
            var listRect = new Rect(x + 12f, y + 52f, 182f, 138f);
            RetroGUI.Fill(listRect, new Color(0.03f, 0.025f, 0.045f, 0.65f));
            RetroGUI.Frame(listRect, UITheme.BarFrame);

            if (_entries.Count == 0)
            {
                RetroGUI.Text(new Rect(listRect.x + 8f, listRect.y + 56f, listRect.width - 16f, 24f),
                    Loc.T("Ningún objeto en esta categoría."), 8, ControlGlyphs.Bone * 0.6f, TextAnchor.MiddleCenter);
            }
            else
            {
                int maxRows = 7;
                int start = Mathf.Clamp(_index - maxRows / 2, 0, Mathf.Max(0, _entries.Count - maxRows));
                int end = Mathf.Min(_entries.Count, start + maxRows);
                for (int i = start; i < end; i++)
                {
                    int row = i - start;
                    var rr = new Rect(listRect.x + 3f, listRect.y + 4f + row * 18.5f, listRect.width - 6f, 17f);
                    bool sel = i == _index;
                    if (sel) RetroGUI.Fill(rr, new Color(0.32f, 0.25f, 0.14f, 0.75f));
                    var e = _entries[i];
                    Color tc = e.locked ? new Color(0.92f, 0.48f, 0.44f, 1f) : (sel ? Color.white : ControlGlyphs.Bone);
                    RetroGUI.Text(new Rect(rr.x + 5f, rr.y, rr.width - 48f, rr.height), e.title, 8, tc, TextAnchor.MiddleLeft);
                    if (!string.IsNullOrEmpty(e.badge))
                    {
                        Color bc = e.locked ? new Color(0.95f, 0.42f, 0.38f, 1f) : RetroPalette.AgedGold;
                        RetroGUI.Text(new Rect(rr.x, rr.y, rr.width - 5f, rr.height), e.badge, 7, bc, TextAnchor.MiddleRight, FontStyle.Bold);
                    }
                }
            }

            // Columna derecha: tarjeta de inspección con icono 2D propio + 4 ranuras rápidas de consumibles
            var detailRect = new Rect(x + 200f, y + 52f, WinW - 212f, 138f);
            RetroGUI.Fill(detailRect, new Color(0.03f, 0.025f, 0.045f, 0.65f));
            RetroGUI.Frame(detailRect, UITheme.BarFrame);

            if (_entries.Count > 0)
            {
                var cur = _entries[Mathf.Clamp(_index, 0, _entries.Count - 1)];
                var iconBox = new Rect(detailRect.x + 8f, detailRect.y + 8f, 28f, 28f);
                RetroGUI.Fill(iconBox, new Color(0.07f, 0.06f, 0.11f, 0.95f));
                RetroGUI.Frame(iconBox, cur.locked ? RetroPalette.HealthRed : RetroPalette.AgedGold);
                GUI.DrawTexture(new Rect(iconBox.x + 2f, iconBox.y + 2f, 24f, 24f).ScaleRect(RetroGUI.Scale), GetIcon(cur.iconStyle), ScaleMode.ScaleToFit);

                RetroGUI.Text(new Rect(detailRect.x + 42f, detailRect.y + 7f, detailRect.width - 48f, 14f),
                    cur.title, 9, cur.locked ? new Color(0.95f, 0.52f, 0.46f) : RetroPalette.AgedGold, TextAnchor.MiddleLeft, FontStyle.Bold);
                RetroGUI.Text(new Rect(detailRect.x + 42f, detailRect.y + 21f, detailRect.width - 48f, 12f),
                    cur.subtitle, 7, ControlGlyphs.Bone * 0.78f, TextAnchor.MiddleLeft);

                RetroGUI.Text(new Rect(detailRect.x + 8f, detailRect.y + 40f, detailRect.width - 16f, 14f),
                    cur.statsLine, 7, ControlGlyphs.Bone, TextAnchor.MiddleLeft, FontStyle.Bold);

                RetroGUI.Text(new Rect(detailRect.x + 8f, detailRect.y + 56f, detailRect.width - 16f, 52f),
                    cur.description, 7, ControlGlyphs.Bone * 0.9f, TextAnchor.UpperLeft, FontStyle.Normal, true, false);
            }

            // Tira inferior derecha: las 4 ranuras rápidas de consumibles
            DrawQuickslotsStrip(d, new Rect(detailRect.x + 8f, detailRect.y + 109f, detailRect.width - 16f, 24f));

            // Pie con glifos
            DrawFooter(panel);
        }

        void DrawQuickslotsStrip(SaveData d, Rect r)
        {
            d.EnsureConsumableSlots();
            float sw = (r.width - 9f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var sr = new Rect(r.x + i * (sw + 3f), r.y, sw, r.height);
                bool picking = _slotPickMode == i;
                bool active = d.selectedConsumable == i && !string.IsNullOrEmpty(d.consumableSlots[i]);
                RetroGUI.Fill(sr, picking ? new Color(0.38f, 0.28f, 0.14f, 0.95f) : new Color(0.05f, 0.04f, 0.07f, 0.85f));
                RetroGUI.Frame(sr, picking ? Color.white : active ? RetroPalette.AgedGold : UITheme.BarFrame);
                string cid = d.consumableSlots[i];
                string txt = "R" + (i + 1) + ": ";
                if (string.IsNullOrEmpty(cid)) txt += "—";
                else if (cid == ItemCatalog.LifeFlask) txt += $"{d.flasks}/{d.maxFlasks}";
                else if (cid == ItemCatalog.ManaFlask) txt += $"{d.manaFlasks}/{d.maxManaFlasks}";
                else txt += "×" + d.ConsumableCount(cid);
                RetroGUI.Text(sr, txt, 6, string.IsNullOrEmpty(cid) ? ControlGlyphs.Bone * 0.5f : ControlGlyphs.Bone, TextAnchor.MiddleCenter);
            }
        }

        void DrawFooter(Rect r)
        {
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = r.x + 12f, fy = r.y + r.height - 26f;

            string actionLabel = _slotPickMode >= 0 ? Loc.T("Asignar ranura")
                               : (_tab == 0 || _tab == 1) ? Loc.T("Ranuras de mano")
                               : _tab == 2 ? Loc.T("Asignar R1–R4") : "";
            if (!string.IsNullOrEmpty(actionLabel) && _entries.Count > 0)
            {
                var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
                fx += ControlGlyphs.Draw(fx, fy, 20f, g1, _glyphLight, _glyphDark, sc) + 4f;
                RetroGUI.Text(new Rect(fx, fy, 110f, 20f), actionLabel, 8, ControlGlyphs.Bone);
                fx += RetroGUI.TextWidth(actionLabel, 8) + 14f;
            }

            var g2 = ControlGlyphs.ForAction(InputRouter.Cancel, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 20f, g2, _glyphLight, _glyphDark, sc) + 4f;
            RetroGUI.Text(new Rect(fx, fy, 80f, 20f), Loc.T(_slotPickMode >= 0 ? "Cancelar" : "Cerrar"), 8, ControlGlyphs.Bone);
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
