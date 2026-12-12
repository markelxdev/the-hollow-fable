using System.Collections;
using HollowFable.Core;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Título de lugar en la primera llegada (una sola vez por partida).</summary>
    public sealed class SceneTitle : MonoBehaviour
    {
        public string flag;
        public string title;
        [TextArea] public string subtitle;

        IEnumerator Start()
        {
            var s = GameSession.Instance;
            if (s == null || s.HasFlag(flag)) yield break;
            s.SetFlag(flag);
            s.Save();
            yield return new WaitForSeconds(1.2f);
            HUDMessages.ShowItem(title, subtitle, 5f);
        }
    }
}
