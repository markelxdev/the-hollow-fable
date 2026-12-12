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
        public const float Bonus = 1.1f;
        public int cost = 150;

        public override string Prompt => "Forja menor";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        /// <summary>Multiplicador de daño del arma según la partida.</summary>
        public static float WeaponMultiplier => GameSession.Instance != null && GameSession.Instance.HasFlag(WeaponPlusOne) ? Bonus : 1f;

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s == null) return;
            if (s.HasFlag(WeaponPlusOne))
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
                    s.SetFlag(WeaponPlusOne);
                    s.Save();
                    if (player != null) player.Hitbox.damageMultiplier *= Bonus;
                    AudioService.Play(Sfx.Hit, transform.position);
                    HUDMessages.ShowItem("Arma +1", "El filo suena más limpio contra el yunque.");
                });
        }
    }
}
