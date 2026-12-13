using HollowFable.AI;
using HollowFable.Core;
using System.Collections.Generic;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.UI
{
    /// <summary>
    /// Menú del Santuario del Silencio (canon V3, Parte IV):
    ///   Descansar | Mejorar atributos | Equipamiento y hechizos | Viajar | Regresar al Atrio | Salir.
    /// "Mejorar atributos" muestra Ecos, coste del siguiente punto, nivel y las cuatro filas con el valor
    /// anterior → nuevo; cada compra se confirma, debita Ecos y guarda. Mejorar no cambia el progreso de cuadros.
    /// "Viajar" lleva a los santuarios ya descubiertos de la misma fábula; "Regresar al Atrio" se habilita
    /// tras el prólogo (P00 reparado). Equipamiento y hechizos aún no tiene sistema detrás.
    /// </summary>
    public sealed class ShrineMenu : MonoBehaviour
    {
        enum View { Main, Upgrade, Confirm, Travel }

        public static bool IsOpen { get; private set; }

        /// <summary>Alto (virtual) del panel visible.</summary>
        public static float PanelHeight => _instance == null ? 0f : _instance.CurrentHeight;

        static readonly string[] MainLabels =
        {
            "Descansar", "Mejorar atributos", "Equipamiento y hechizos", "Viajar", "Regresar al Atrio", "Salir",
        };
        const int OptRest = 0, OptUpgrade = 1, OptEquip = 2, OptTravel = 3, OptAtrium = 4;

        static readonly PlayerAttribute[] Attributes =
            { PlayerAttribute.Life, PlayerAttribute.Strength, PlayerAttribute.Endurance, PlayerAttribute.Magic };

        const float MainW = 230f, MainH = 34f + 6 * 16f + 32f;
        const float UpW = 330f, UpH = 46f + 5 * 18f + 32f;
        const float ConfirmH = 104f;

        static ShrineMenu _instance;
        Shrine _shrine;
        View _view;
        PlayerAttribute _pending;
        readonly MenuNavigator _nav = new MenuNavigator();
        readonly MenuNavigator _upNav = new MenuNavigator();
        float _inputAt;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        readonly MenuNavigator _travelNav = new MenuNavigator();
        readonly List<FableShrine> _destinations = new List<FableShrine>();

        float CurrentHeight => _view == View.Main ? MainH : _view == View.Upgrade ? UpH
                             : _view == View.Travel ? TravelHeight : ConfirmH;
        float TravelHeight => 40f + (_destinations.Count + 1) * 16f + 32f;

        static FableDefinition CurrentFable => FableCatalog.Current.ForScene(SceneManager.GetActiveScene().name);
        static bool InAtrium => SceneManager.GetActiveScene().name == FableCatalog.AtriumScene;
        static bool CanReturnToAtrium => FableProgressionService.HubUnlocked && !InAtrium;

        /// <summary>Santuarios descubiertos de esta fábula, sin contar en el que estás.</summary>
        void CollectDestinations()
        {
            _destinations.Clear();
            var fable = CurrentFable;
            var s = GameSession.Instance;
            if (fable == null || s == null) return;
            foreach (var sh in fable.shrines)
                if (sh.shrineId != _shrine.shrineId && s.HasFlag("shrine:" + sh.shrineId)) _destinations.Add(sh);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            _instance = null;
        }

        void Awake() => _instance = this;

        public static void Open(Shrine shrine)
        {
            if (_instance == null) return;
            _instance._shrine = shrine;
            _instance._nav.Index = 0;
            _instance._upNav.Index = 0;
            _instance.Show(View.Main);
            IsOpen = true;
            InputRouter.SetGameplayEnabled(false);

            // Anexo P00 §04.10: en C-S2 (SANT_C_02), si el jugador llega aún desarmado o sin frasco, sugerencia contextual no bloqueante.
            var gs = GameSession.Instance;
            if (shrine != null && shrine.shrineId == "SANT_C_02" && gs != null
                && (gs.Data.gear.IsRightEmpty || !gs.HasLifeFlask))
            {
                HUDMessages.Show("Puedes regresar al umbral a buscar equipo.", 4f);
            }
        }

        /// <summary>Abre directamente la vista de atributos (pruebas automáticas).</summary>
        public static void ShowUpgrade()
        {
            if (_instance != null && IsOpen) _instance.Show(View.Upgrade);
        }

        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            InputRouter.SetGameplayEnabled(true);
        }

        void Show(View v)
        {
            _view = v;
            _inputAt = Time.unscaledTime + 0.15f; // evita que el mismo botón active la vista nueva
        }

        void Update()
        {
            if (!IsOpen) return;
            var s = GameSession.Instance;
            if (s == null || _shrine == null) { Close(); return; }
            if (Time.unscaledTime < _inputAt) return;

            bool cancel = InputRouter.Cancel.WasPressedThisFrame();
            bool submit = InputRouter.Submit.WasPressedThisFrame();
            switch (_view)
            {
                case View.Main: TickMain(s, submit, cancel); break;
                case View.Upgrade: TickUpgrade(s, submit, cancel); break;
                case View.Travel: TickTravel(submit, cancel); break;
                default: TickConfirm(submit, cancel); break;
            }
        }

        void TickTravel(bool submit, bool cancel)
        {
            _travelNav.Tick(_destinations.Count + 1);
            if (cancel) { AudioService.Play(Sfx.UISelect); Show(View.Main); return; }
            if (!submit) return;
            if (_travelNav.Index >= _destinations.Count) { AudioService.Play(Sfx.UISelect); Show(View.Main); return; }
            var d = _destinations[_travelNav.Index];
            GameSession.Instance.Save();
            Close();
            AudioService.Play(Sfx.Shrine);
            SceneTransition.Load(d.scene, d.shrineId);
        }

        void TickMain(GameSession s, bool submit, bool cancel)
        {
            _nav.Tick(MainLabels.Length);
            if (cancel) { AudioService.Play(Sfx.UISelect); Close(); return; }
            if (!submit) return;

            switch (_nav.Index)
            {
                case OptRest:
                    var player = PlayerController.Instance;
                    if (player != null) player.RestoreAll();
                    EnemyBrain.ResetAll();
                    s.RestAt(_shrine.shrineId); // rellena frascos y guarda
                    AudioService.Play(Sfx.Shrine);
                    HUDMessages.Show("Descansas. Lo que yacía vuelve a levantarse.");
                    break;
                case OptUpgrade:
                    AudioService.Play(Sfx.UISelect);
                    Show(View.Upgrade);
                    break;
                case OptEquip:
                    if (s.Data.gear.weapons.Count == 0 && s.Data.gear.items.Count == 0)
                    {
                        HUDMessages.Show("Aún no llevas equipo que preparar.");
                        break;
                    }
                    AudioService.Play(Sfx.UISelect);
                    Close();
                    GearMenu.Open();
                    break;
                case OptTravel:
                    CollectDestinations();
                    if (_destinations.Count == 0)
                    {
                        HUDMessages.Show(InAtrium ? "Desde el Atrio se viaja por los cuadros." : "No conoces otros santuarios en esta fábula.");
                        break;
                    }
                    AudioService.Play(Sfx.UISelect);
                    _travelNav.Index = 0;
                    Show(View.Travel);
                    break;
                case OptAtrium:
                    if (!CanReturnToAtrium)
                    {
                        HUDMessages.Show(InAtrium ? "Ya estás en el Atrio." : "El Atrio de las Fábulas aún no se ha abierto.");
                        break;
                    }
                    var fable = CurrentFable;
                    s.Save();
                    Close();
                    AudioService.Play(Sfx.Canvas);
                    SceneTransition.Load(FableCatalog.AtriumScene, fable != null ? "frame_" + fable.id : "atrium_center");
                    break;
                default:
                    AudioService.Play(Sfx.UISelect);
                    Close();
                    break;
            }
        }

        void TickUpgrade(GameSession s, bool submit, bool cancel)
        {
            _upNav.Tick(Attributes.Length + 1);
            if (cancel) { AudioService.Play(Sfx.UISelect); Show(View.Main); return; }
            if (!submit) return;

            if (_upNav.Index >= Attributes.Length) { AudioService.Play(Sfx.UISelect); Show(View.Main); return; }
            if (s.Echoes < PlayerProgressionService.NextCost(s.Progression))
            {
                HUDMessages.Show("No tienes ecos suficientes.");
                return;
            }
            _pending = Attributes[_upNav.Index];
            AudioService.Play(Sfx.UISelect);
            Show(View.Confirm);
        }

        void TickConfirm(bool submit, bool cancel)
        {
            if (cancel) { AudioService.Play(Sfx.UISelect); Show(View.Upgrade); return; }
            if (!submit) return;
            if (PlayerProgressionService.TryUpgrade(_pending))
            {
                AudioService.Play(Sfx.Heal);
                HUDMessages.Show(Loc.F("{0} aumenta.", Name(_pending)));
            }
            else HUDMessages.Show("No tienes ecos suficientes.");
            Show(View.Upgrade);
        }

        // ------------------------------------------------------------------ textos

        static string Name(PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Life: return Loc.T("Vida");
                case PlayerAttribute.Strength: return Loc.T("Fuerza");
                case PlayerAttribute.Endurance: return Loc.T("Resistencia");
                default: return Loc.T("Magia");
            }
        }

        static float WeaponBase()
        {
            var p = PlayerController.Instance;
            return p != null && p.weapon != null ? p.weapon.light.damage * Gear.GearService.WeaponFactor(Gear.GearService.Current) : 1f;
        }

        static string Num(float v) => Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0");
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        /// <summary>Efecto de comprar un punto: "HP 100 → 110", etc.</summary>
        static string Effect(PlayerProgression p, PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Life:
                {
                    var (b, n) = PlayerProgressionService.Preview(p, a);
                    return "HP " + Num(b) + " → " + Num(n);
                }
                case PlayerAttribute.Strength:
                {
                    var (b, n) = PlayerProgressionService.Preview(p, a, WeaponBase());
                    // V3.3 §07: al subir Fuerza se ve también la carga máxima (C = 30 + 1,5 × (F − 1)).
                    float c = 30f + 1.5f * p.strengthRank;
                    return Loc.T("daño físico") + " " + Num(b) + " → " + Num(n) + " · " + Loc.T("carga máx.") + " " + Num(c) + " → " + Num(c + 1.5f);
                }
                case PlayerAttribute.Endurance:
                {
                    var (b, n) = PlayerProgressionService.Preview(p, a);
                    return Loc.T("estamina") + " " + Num(b) + " → " + Num(n);
                }
                default:
                {
                    var (b, n) = PlayerProgressionService.Preview(p, a);
                    var (pb, pn) = PlayerProgressionService.PreviewSpellPower(p);
                    return Loc.T("maná") + " " + Num(b) + " → " + Num(n) + " · " + Loc.T("potencia") + " " + Pct(pb) + " → " + Pct(pn);
                }
            }
        }

        // -------------------------------------------------------------------- GUI

        void OnGUI()
        {
            if (!IsOpen || _shrine == null) return;
            GUI.depth = 5;
            var s = GameSession.Instance;
            if (s == null) return;
            EnsureGlyphStyles();

            switch (_view)
            {
                case View.Main: DrawMain(s); break;
                case View.Upgrade: DrawUpgrade(s); break;
                case View.Travel: DrawTravel(); break;
                default: DrawConfirm(s); break;
            }
        }

        void DrawTravel()
        {
            var fable = CurrentFable;
            var r = Panel(MainW, TravelHeight, Loc.T("VIAJAR"), fable != null ? fable.id + " · " + Loc.T(fable.displayName) : "");
            for (int i = 0; i < _destinations.Count; i++)
                Row(r, r.y + 38 + i * 16, i == _travelNav.Index, _destinations[i].displayName, null, false);
            Row(r, r.y + 38 + _destinations.Count * 16, _travelNav.Index == _destinations.Count, "Volver", null, false);
            Footer(r, "Viajar", "Volver");
        }

        Rect Panel(float w, float h, string title, string subtitle)
        {
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            float x = Mathf.Round((vw - w) * 0.5f), y = Mathf.Round(vh * 0.28f);
            UITheme.Panel(new Rect(x, y, w, h));
            UITheme.Title(new Rect(x, y + 5, w, 14), title);
            RetroGUI.Text(new Rect(x, y + 20, w, 10), subtitle, 7, ControlGlyphs.Bone * 0.8f, TextAnchor.MiddleCenter);
            return new Rect(x, y, w, h);
        }

        static void Row(Rect panel, float ry, bool sel, string left, string right, bool dim)
            => OptionsPanel.MenuRow(panel, ry, sel, Loc.T(left), right, dim);

        void DrawMain(GameSession s)
        {
            var p = s.Progression;
            string flaskInfo = s.HasLifeFlask
                ? Loc.F("Nivel {0} · Ecos {1} · Frascos {2}/{3}", p.level, s.Echoes, s.Flasks, s.MaxFlasks)
                : Loc.F("Nivel {0} · Ecos {1} · Sin frasco", p.level, s.Echoes);
            var r = Panel(MainW, MainH, Loc.T(_shrine.displayName).ToUpperInvariant(), flaskInfo);
            bool noGear = s.Data.gear.weapons.Count == 0 && s.Data.gear.items.Count == 0;
            for (int i = 0; i < MainLabels.Length; i++)
            {
                bool unavailable = (i == OptEquip && noGear) || (i == OptAtrium && !CanReturnToAtrium) || (i == OptTravel && InAtrium);
                Row(r, r.y + 34 + i * 16, i == _nav.Index, MainLabels[i], null, unavailable);
            }
            Footer(r, "Elegir", "Levantarse");
        }

        void DrawUpgrade(GameSession s)
        {
            var p = s.Progression;
            int cost = PlayerProgressionService.NextCost(p);
            bool afford = s.Echoes >= cost;
            var r = Panel(UpW, UpH, Loc.T("MEJORAR ATRIBUTOS"), Loc.F("Nivel {0} · Ecos {1}", p.level, s.Echoes));
            var costColor = afford ? RetroPalette.AgedGold : RetroPalette.HealthRed * 1.4f;
            costColor.a = 1f;
            RetroGUI.Text(new Rect(r.x, r.y + 31, r.width, 10), Loc.F("Siguiente punto: {0} ecos", cost), 7, costColor, TextAnchor.MiddleCenter);

            for (int i = 0; i < Attributes.Length; i++)
            {
                var a = Attributes[i];
                OptionsPanel.MenuRow(r, r.y + 44 + i * 18, i == _upNav.Index, Name(a) + "  " + p.Rank(a), Effect(p, a));
            }
            Row(r, r.y + 44 + Attributes.Length * 18, _upNav.Index == Attributes.Length, "Volver", null, false);
            Footer(r, "Mejorar", "Volver");
        }

        void DrawConfirm(GameSession s)
        {
            var p = s.Progression;
            int cost = PlayerProgressionService.NextCost(p);
            var r = Panel(UpW, ConfirmH, Loc.F("¿MEJORAR {0}?", Name(_pending).ToUpperInvariant()),
                          Loc.F("Coste {0} ecos · te quedarán {1}", cost, s.Echoes - cost));
            RetroGUI.Text(new Rect(r.x, r.y + 36, r.width, 14), Effect(p, _pending), 8, Color.white, TextAnchor.MiddleCenter);
            RetroGUI.Text(new Rect(r.x, r.y + 50, r.width, 12), Loc.F("Nivel {0} → {1}", p.level, p.level + 1), 7,
                          ControlGlyphs.Bone * 0.8f, TextAnchor.MiddleCenter);
            Footer(r, "Confirmar", "Cancelar");
        }

        /// <summary>Pie con los glifos del dispositivo activo (✕ / ○ o Intro / Esc).</summary>
        void Footer(Rect r, string accept, string back)
        {
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = r.x + 12, fy = r.y + r.height - 28;
            var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, _glyphLight, _glyphDark, sc) + 4;
            accept = Loc.T(accept); back = Loc.T(back);
            RetroGUI.Text(new Rect(fx, fy, 70, 22), accept, 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth(accept, 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Cancel, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 70, 22), back, 8, ControlGlyphs.Bone);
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
}
