using HollowFable.Input;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Crea los servicios centrales persistentes antes de cargar la primera escena:
    /// GameSession, AudioService, SceneTransition, InputRouter + InputDeviceTracker,
    /// el HUD y los menús. Funciona con cualquier escena como punto de entrada.
    /// </summary>
    public static class ServiceBootstrap
    {
        public static GameObject Root { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Root = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Root != null) return;

            Root = new GameObject("[HollowFable.Services]");
            Object.DontDestroyOnLoad(Root);

            _ = InputRouter.PlayerMap; // crea y activa las acciones
            Root.AddComponent<GameSession>();
            Root.AddComponent<InputDeviceTracker>();
            Root.AddComponent<AudioService>();
            Root.AddComponent<HitStop>();
            Root.AddComponent<VfxService>();
            Root.AddComponent<SceneTransition>();
            Root.AddComponent<PlayerHUD>();
            Root.AddComponent<ShrineMenu>();
            Root.AddComponent<ShopMenu>();
            Root.AddComponent<ChoiceMenu>();
            Root.AddComponent<PauseMenu>();
            Root.AddComponent<ControlsHUD>();
            Root.AddComponent<AutoCapture>();
        }
    }
}
