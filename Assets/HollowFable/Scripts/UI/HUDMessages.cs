using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.UI
{
    /// <summary>Mensajes en pantalla (los dibuja PlayerHUD).</summary>
    public static class HUDMessages
    {
        public static string Message { get; private set; }
        public static float MessageUntil { get; private set; }

        public static string ItemName { get; private set; }
        public static string ItemLore { get; private set; }
        public static float ItemUntil { get; private set; }

        public static bool DeathShown { get; private set; }
        public static float DeathSince { get; private set; }

        public static float FlashUntil { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Message = ItemName = ItemLore = null;
            MessageUntil = ItemUntil = FlashUntil = 0f;
            DeathShown = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => ClearDeath();

        public static void Show(string text, float seconds = 3f)
        {
            Message = text;
            MessageUntil = Time.unscaledTime + seconds;
        }

        public static void ShowItem(string name, string lore, float seconds = 6f)
        {
            ItemName = name;
            ItemLore = lore;
            ItemUntil = Time.unscaledTime + seconds;
        }

        public static void ShowDeath()
        {
            DeathShown = true;
            DeathSince = Time.unscaledTime;
        }

        public static void ClearDeath() => DeathShown = false;

        public static void Flash(float seconds) => FlashUntil = Time.unscaledTime + seconds;
    }
}
