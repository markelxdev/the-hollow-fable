using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;

namespace HollowFable.World
{
    /// <summary>
    /// Forja menor (H04): un yunque que funciona sin herrero. Mejora el arma a +1 por Ecos, una sola vez.
    /// shortcut: sin sistema de materiales todavía, solo cobra Ecos; añadir el fragmento calcificado cuando exista.
    /// </summary>
    public sealed class Forge : Interactable
    {
        public const string WeaponPlusOne = "WEAPON_+1";
        /// <summary>Factor de +0 → +1 (V3.3: +15 % por mejora).</summary>
        public const float Bonus = 1f + Gear.GearService.UpgradeStep;
        public int cost = 150;

        public override string Prompt => "Forja menor";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;


        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            var weapon = s.Data.gear.Weapon(s.Data.gear.RightEntry);
            if (weapon == null)
            {
                ChoiceMenu.Open("Forja menor", "No llevas arma en la mano derecha.", new[] { "Apartarse" }, null);
                return;
            }
            if (weapon.upgrade >= 1)
            {
                ChoiceMenu.Open("Forja menor", "El filo ya está asentado. Más allá de +1 hace falta otro fuego.", new[] { "Apartarse" }, null);
                return;
            }
            ChoiceMenu.Open("Forja menor", Loc.F("Afilar el arma: +1 (daño ×{0}). Cuesta {1} ecos; tienes {2}.", Bonus, cost, s.Echoes),
                new[] { "Forjar +1", "Apartarse" }, i =>
                {
                    if (i != 0) return;
                    if (!s.TrySpendEchoes(cost))
                    {
                        HUDMessages.Show("No tienes ecos suficientes.");
                        return;
                    }
                    weapon.upgrade = 1;
                    s.SetFlag(WeaponPlusOne);
                    Gear.GearService.NotifyChanged(); // el jugador recalcula su daño
                    s.Save();
                    AudioService.Play(Sfx.Hit, transform.position);
                    HUDMessages.ShowItem("Arma +1", "El filo suena más limpio contra el yunque.");
                });
        }
    }
}
