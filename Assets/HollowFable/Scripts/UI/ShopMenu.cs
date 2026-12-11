using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>
    /// Tienda de pociones del duende (caseta del mercader). Se paga con Ecos.
    ///   - Poción de Ámbar: rellena un frasco ahora (sin descansar).
    ///   - Tónico de Vigilia: +Lucidez.
    ///   - Brebaje Turbio: restaura vida y estamina al momento.
    /// </summary>
    public sealed class ShopMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public const float PanelHeight = 164f;

        static ShopMenu _instance;
        Merchant _merchant;
        readonly MenuNavigator _nav = new MenuNavigator();
        float _openedAt;
        string _line;
        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale;

        struct Item
        {
            public string Name, Desc;
            public int Cost;
        }

        static readonly Item[] Items =
        {
            new Item { Name = "Poción de Ámbar", Desc = "Rellena un frasco sin tener que descansar.", Cost = 60 },
            new Item { Name = "Tónico de Vigilia", Desc = "Amargo y despierto: +10 Lucidez.", Cost = 110 },
            new Item { Name = "Brebaje Turbio", Desc = "Cierra las heridas y devuelve el aliento.", Cost = 90 },
        };

        const float TonicLucidity = 10f;

        static readonly string[] BuyLines =
        {
            "¡Trato hecho! No preguntes qué lleva.",
            "Agítala antes de beber. O no. Je, je.",
            "Gracias, gracias. Vuelve pronto… si sigues vivo.",
        };
        int _buyLine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            _instance = null;
        }

        void Awake() => _instance = this;

        public static bool IsOpenWith(Merchant m) => IsOpen && _instance != null && _instance._merchant == m;

        public static void Open(Merchant merchant)
        {
            if (_instance == null) return;
            _instance._merchant = merchant;
            _instance._nav.Index = 0;
            _instance._openedAt = Time.unscaledTime;
            _instance._line = "Mira, mira. Todo recién destilado.";
            IsOpen = true;
            InputRouter.SetGameplayEnabled(false);
        }

        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            InputRouter.SetGameplayEnabled(true);
        }

        void Update()
        {
            if (!IsOpen) return;
            var s = GameSession.Instance;
            if (s == null || _merchant == null) { Close(); return; }
            if (Time.unscaledTime - _openedAt < 0.2f) return;

            _nav.Tick(Items.Length + 1);
            if (InputRouter.Cancel.WasPressedThisFrame()) { Leave(); return; }
            if (!InputRouter.Submit.WasPressedThisFrame()) return;
            if (_nav.Index >= Items.Length) { Leave(); return; }

            var item = Items[_nav.Index];
            var player = PlayerController.Instance;

            // Comprobar antes de cobrar.
            switch (_nav.Index)
            {
                case 0 when s.Flasks >= s.MaxFlasks:
                    Say("Tus frascos ya rebosan, caballero.");
                    return;
                case 1 when s.Lucidity >= GameSession.MaxLucidity:
                    Say("Más despierto no se puede estar. Ni yo.");
                    return;
                case 2 when player != null && player.Vitals.Health01 >= 0.999f && player.Stamina.Value01 >= 0.999f:
                    Say("Estás entero. Guárdate los ecos… o no.");
                    return;
            }
            if (!s.TrySpendEchoes(item.Cost))
            {
                Say("Sin ecos no hay brebaje.");
                AudioService.Play(Sfx.UIMove);
                return;
            }

            switch (_nav.Index)
            {
                case 0: s.AddFlask(); break;
                case 1: s.AddLucidity(TonicLucidity); break;
                case 2: if (player != null) { player.Vitals.Heal(player.Vitals.maxHealth); player.Stamina.Refill(); } break;
            }
            s.Save();
            AudioService.Play(Sfx.Coins);
            Say(BuyLines[_buyLine++ % BuyLines.Length]);
        }

        void Say(string line)
        {
            _line = line;
            _merchant.Talk();
        }

        void Leave()
        {
            AudioService.Play(Sfx.UISelect);
            HUDMessages.Show(_merchant.displayName + ": Vuelve antes de pudrirte.", 2.5f);
            Close();
        }

        void OnGUI()
        {
            if (!IsOpen || _merchant == null) return;
            GUI.depth = 5;
            var s = GameSession.Instance;
            if (s == null) return;
            EnsureGlyphStyles();

            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            float w = 250f, h = PanelHeight;
            float x = Mathf.Round((vw - w) * 0.5f), y = Mathf.Round(vh * 0.28f);

            GUI.DrawTexture(RetroGUI.R(x, y, w, h), ControlGlyphs.GetPanelTexture((int)w, (int)h));
            RetroGUI.Text(new Rect(x, y + 6, w, 14), _merchant.displayName.ToUpperInvariant(), 10, RetroPalette.AgedGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            RetroGUI.Text(new Rect(x, y + 19, w, 10), "Ecos " + s.Echoes + " · Frascos " + s.Flasks + "/" + s.MaxFlasks + " · Lucidez " + Mathf.CeilToInt(s.Lucidity),
                          7, ControlGlyphs.Bone * 0.8f, TextAnchor.MiddleCenter);
            var speech = new Color(0.72f, 0.86f, 0.55f, 1f);
            RetroGUI.Text(new Rect(x + 8, y + 31, w - 16, 12), "«" + _line + "»", 8, speech, TextAnchor.MiddleCenter, FontStyle.Italic);

            for (int i = 0; i <= Items.Length; i++)
            {
                float ry = y + 47 + i * 16;
                bool sel = i == _nav.Index;
                if (sel) RetroGUI.Fill(new Rect(x + 6, ry, w - 12, 14), new Color(0.19f, 0.08f, 0.37f, 0.9f));
                var c = sel ? Color.white : ControlGlyphs.Bone * 0.85f;
                c.a = 1f;
                string label = i < Items.Length ? Items[i].Name : "Salir";
                RetroGUI.Text(new Rect(x + 12, ry, w - 20, 14), (sel ? "› " : "  ") + label, 8, c);
                if (i < Items.Length)
                {
                    bool afford = s.Echoes >= Items[i].Cost;
                    var pc = afford ? RetroPalette.AgedGold : new Color(0.55f, 0.3f, 0.3f, 1f);
                    RetroGUI.Text(new Rect(x + 12, ry, w - 26, 14), Items[i].Cost + " ecos", 8, pc, TextAnchor.MiddleRight);
                }
            }

            string desc = _nav.Index < Items.Length ? Items[_nav.Index].Desc : "Volver al camino.";
            RetroGUI.Text(new Rect(x + 8, y + 113, w - 16, 12), desc, 7, ControlGlyphs.Bone * 0.75f, TextAnchor.MiddleCenter, FontStyle.Italic);

            // Pie con glifos del dispositivo activo: ✕ Comprar   ○ Salir.
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            float fx = x + 12, fy = y + h - 28;
            var g1 = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g1, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 50, 22), "Comprar", 8, ControlGlyphs.Bone);
            fx += RetroGUI.TextWidth("Comprar", 8) + 14;
            var g2 = ControlGlyphs.ForAction(InputRouter.Cancel, scheme);
            fx += ControlGlyphs.Draw(fx, fy, 22, g2, _glyphLight, _glyphDark, sc) + 4;
            RetroGUI.Text(new Rect(fx, fy, 60, 22), "Salir", 8, ControlGlyphs.Bone);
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
