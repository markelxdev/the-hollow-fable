using System.Collections;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Primera llegada al Atrio: solo el título (Maevra habla al acercarse, ver <see cref="Maevra"/>).
    /// En llegadas posteriores presenta una vez los cuadros recién abiertos.
    /// </summary>
    public sealed class AtriumIntro : MonoBehaviour
    {
        const string IntroFlag = "atrium_intro";

        IEnumerator Start()
        {
            var s = GameSession.Instance;
            if (s == null) yield break;

            // Anexo P00 §04.13: al llegar a salvo al Atrio (H01) tras reparar P00, comprometer de forma atómica
            // los dos objetos clave narrativos del cierre (KEY_P00_RESONANCE y KEY_P00_MARGIN_SEAL) una sola vez.
            CommitP00ArrivalRewards(s.Data);

            if (s.HasFlag(IntroFlag)) { yield return PresentOpenedFrames(); yield break; }
            s.SetFlag(IntroFlag);
            s.Save();
            yield return new WaitForSeconds(1.2f);
            HUDMessages.ShowItem("El Atrio de las Fábulas", "Es el primer lugar donde no oyes enemigos.", 4.5f);
        }

        public static bool CommitP00ArrivalRewards(SaveData d)
        {
            if (d == null) return false;
            bool p00Done = d.hubUnlocked || d.fables.Exists(f => f.id == "P00" && f.resolutionCommitted);
            if (!p00Done) return false;
            if (d.rewards.Contains("REWARD_P00_CONCLUSION_ARRIVAL")) return false;
            d.rewards.Add("REWARD_P00_CONCLUSION_ARRIVAL");
            d.AddKeyItem(Gear.ItemCatalog.P00Resonance);
            d.AddKeyItem(Gear.ItemCatalog.P00MarginSeal);
            return true;
        }

        /// <summary>Llegada a salvo con un cuadro recién desbloqueado (P02 tras P01): se presenta una sola vez.</summary>
        IEnumerator PresentOpenedFrames()
        {
            foreach (var def in FableCatalog.Current.fables)
            {
                if (def == null || !FableProgressionService.PendingPresentation(def.id)) continue;
                yield return new WaitForSeconds(1.2f);
                if (!FableProgressionService.MarkPresentationShown(def.id)) continue;
                HUDMessages.ShowItem(Loc.F("{0} · la tela ha caído", def.id), Loc.T(def.displayName), 5f);
                yield return new WaitForSeconds(5.2f);
            }
        }
    }
}
