using System.Text;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Libro de la Mesa (H00). Cinco pestañas que solo muestran lo que el jugador ya ha visto o hecho:
    /// fábulas y su estado, testimonios leídos, criaturas vencidas, personajes conocidos y preguntas abiertas.
    /// </summary>
    public sealed class MarginBook : Interactable
    {
        public const string LogPrefix = "LOG:"; // flag que pone una Inscription con record al leerse: LOG:<título>

        static readonly string[] Tabs = { "Fábulas", "Testimonios", "Criaturas", "Personajes", "Preguntas", "Cerrar" };

        public override string Prompt => "Abrir el libro";

        public override bool CanInteract(PlayerController player) => base.CanInteract(player) && !MenuState.AnyOpen;

        public override void Interact(PlayerController player) => Show(0);

        static void Show(int tab) =>
            ChoiceMenu.Open("Libro de la Mesa", Page(tab), Tabs, i => { if (i >= 0 && i < Tabs.Length - 1) Show(i); }, tab);

        public static string Page(int tab)
        {
            var s = GameSession.Instance;
            if (s == null) return "";
            var d = s.Data;
            var sb = new StringBuilder();
            switch (tab)
            {
                case 0:
                    int sealedCount = 0;
                    string firstSealed = null, lastSealed = null;
                    foreach (var def in FableCatalog.Current.fables)
                    {
                        if (def == null) continue;
                        var st = FableProgressionService.FrameStateOf(def.id);
                        if (st == FrameState.Sealed)
                        {
                            sealedCount++;
                            firstSealed ??= def.id;
                            lastSealed = def.id;
                            continue;
                        }
                        string state = st == FrameState.Repaired ? Loc.T("reparada") + " · " + Loc.T(def.sealName)
                                     : !def.IsPlayable ? Loc.T("abierta, sin camino aún")
                                     : st == FrameState.InProgress ? Loc.T("en curso") : Loc.T("abierta");
                        sb.Append(def.id).Append(" · ").Append(Loc.T(def.displayName)).Append(" — ").AppendLine(state);
                    }
                    if (sealedCount > 0)
                        sb.Append(sealedCount == 1 ? firstSealed : firstSealed + "–" + lastSealed).Append(" · ").AppendLine(Loc.T("sellados"));
                    if (s.HasFlag(Maevra.PortalsReal)) sb.AppendLine(Loc.T("Hecho: los cuadros llevan a lugares que existen."));
                    if (s.HasFlag("K_P00_END_INTERRUPTED")) sb.AppendLine(Loc.T("Hecho: la Capilla del Silencio aguardaba una última campanada que nunca llegó a darse."));
                    if (d.HasKeyItem(Gear.ItemCatalog.P00Resonance)) sb.AppendLine(Loc.T("Reliquia: Reliquia de Resonancia (Capilla del Silencio)."));
                    if (s.HasFlag(LogPrefix + "Orden de la corona")) sb.AppendLine(Loc.T("Hecho: la corona exige que ninguna procesión se disuelva antes del toque real."));
                    if (FableProgressionService.State("P01").conclusionActed)
                        sb.AppendLine(Loc.T("Hecho: la campana real dirigía la marcha incluso después de que ya no hubiera destino."));
                    break;
                case 1:
                    foreach (var f in d.flags)
                        if (f.StartsWith(LogPrefix)) sb.Append("· ").AppendLine(Loc.T(f.Substring(LogPrefix.Length)));
                    if (s.HasFlag("K_OSRIC_ROAD")) sb.Append("· ").AppendLine(Loc.T("Osric: la marca que dejó en la piedra apareció delante de él."));
                    break;
                case 2:
                    foreach (var def in FableCatalog.Current.fables)
                        if (def != null && !string.IsNullOrEmpty(def.bossId) && d.bosses.Contains(def.bossId))
                            sb.Append("· ").Append(Loc.T(def.bossName)).Append(" — ").AppendLine(Loc.T("en paz"));
                    if (s.HasFlag("C_ELITE_DEFEATED")) sb.Append("· ").AppendLine(Loc.T("Sepulcro de párpados — vencido"));
                    break;
                case 3:
                    if (s.HasFlag(Maevra.Greeted)) sb.Append("· ").AppendLine(Loc.T("Maevra — espera junto a la mesa."));
                    if (s.HasFlag("NYM_MET")) sb.Append("· ").AppendLine(Loc.T("Nym — no compra nombres."));
                    if (s.HasFlag("OSRIC_INVITED")) sb.Append("· ").AppendLine(Loc.T("Osric — junto al fuego del patio del Atrio."));
                    else if (s.HasFlag("OSRIC_MET")) sb.Append("· ").AppendLine(Loc.T("Osric — sentado junto al mojón del Valle."));
                    if (s.HasFlag("V_VILLAGER_MET")) sb.Append("· ").AppendLine(Loc.T("Una aldeana — espera a alguien con la marca de su umbral."));
                    if (s.HasFlag("V_PASTOR_MET")) sb.Append("· ").AppendLine(Loc.T("Pastor de Hueso — cuida de sus ovejas."));
                    break;
                case 4:
                    var p01 = FableProgressionService.State("P01");
                    if (p01.resolutionCommitted) sb.AppendLine(Loc.T("¿Quién dio la orden?"));
                    else if (FableProgressionService.FrameStateOf("P01") == FrameState.InProgress)
                        sb.AppendLine(Loc.T("La campana que no calla — busca el origen de la procesión."));
                    break;
            }
            return sb.Length > 0 ? sb.ToString().TrimEnd() : Loc.T("Páginas en blanco, todavía.");
        }
    }
}
