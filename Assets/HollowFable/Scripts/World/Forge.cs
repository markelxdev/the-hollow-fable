using HollowFable.Core;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;

namespace HollowFable.World
{
    /// <summary>
    /// Forja menor (H04): un yunque que funciona sin herrero. Mejora el arma derecha hasta +3 con las recetas de
    /// <see cref="Smithing"/> (materiales y Ecos). shortcut: sin el Herrero de las Siete Manos como personaje.
    /// </summary>
    public sealed class Forge : Interactable
    {
        public const string WeaponPlusOne = "WEAPON_+1";
        /// <summary>Factor de +0 → +1 (V3.3: +15 % por mejora).</summary>
        public const float Bonus = 1f + Gear.GearService.UpgradeStep;
        /// <summary>Ecos de +0 → +1 (las demás recetas están en Smithing).</summary>
        public int cost => Smithing.Echoes(0);

        public override string Prompt => "Forja menor";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;


        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var d = s.Data;
            var weapon = d.gear.Weapon(d.gear.RightEntry);
            if (weapon == null || weapon.upgrade >= Smithing.MaxUpgrade)
            {
                ChoiceMenu.Open("Forja menor", Smithing.Blocker(d, weapon), new[] { "Apartarse" }, null);
                return;
            }
            int from = weapon.upgrade;
            string name = Loc.T(GearCatalog.Def(weapon.defId).name) + (from > 0 ? " +" + from : "");
            // Confirmación con receta, inventario y coste antes de descontar nada (V3.3 §08).
            ChoiceMenu.Open("Forja menor", Loc.F("{0} → +{1} (daño +15 %). {2}", name, from + 1, Smithing.Describe(d, from)),
                new[] { Loc.F("Forjar +{0}", from + 1), "Apartarse" }, i =>
                {
                    if (i != 0) return;
                    string why = Smithing.Blocker(d, weapon);
                    if (why != null || !Smithing.TryUpgrade(d, weapon))
                    {
                        HUDMessages.Show(Loc.T(why ?? "No se pudo forjar."));
                        return;
                    }
                    if (weapon.upgrade == 1) s.SetFlag(WeaponPlusOne);
                    GearService.NotifyChanged(); // el jugador recalcula su daño
                    s.Save();
                    AudioService.Play(Sfx.Hit, transform.position);
                    HUDMessages.ShowItem(Loc.F("Arma +{0}", weapon.upgrade), "El filo suena más limpio contra el yunque.");
                });
        }
    }
}
