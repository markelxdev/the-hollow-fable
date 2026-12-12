using System.Collections;
using HollowFable.Core;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Primera llegada al Atrio (canon V3, P00 §6): título de capítulo y el diálogo breve de Maevra.
    /// Al volver de un cuadro reparado por primera vez, una línea distinta. Las respuestas silenciosas
    /// del Desnombrado (menú) quedan pendientes.
    /// </summary>
    public sealed class AtriumIntro : MonoBehaviour
    {
        const string IntroFlag = "atrium_intro";

        IEnumerator Start()
        {
            var s = GameSession.Instance;
            if (s == null || s.HasFlag(IntroFlag)) yield break;
            s.SetFlag(IntroFlag);
            s.Save();
            yield return new WaitForSeconds(1.2f);
            HUDMessages.ShowItem("El Atrio de las Fábulas", "Es el primer lugar donde no oyes enemigos.", 4.5f);
            yield return new WaitForSeconds(4.8f);
            string[] lines =
            {
                "Maevra: «No esperaba que nadie atravesara ese marco».",
                "Maevra: «Un refugio. Aquello era una capilla, no un sueño. Algo allí no sabía terminar. Tú has dejado que terminara».",
                "Maevra: «Hay otros lugares. Los llamamos fábulas porque nadie ha podido llevarlos más allá de la misma página».",
                "Maevra: «Si vuelves de ellos, la mesa seguirá aquí».",
            };
            foreach (var l in lines)
            {
                HUDMessages.Show(l, 4.2f);
                yield return new WaitForSeconds(4.4f);
            }
        }
    }
}
