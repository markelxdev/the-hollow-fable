namespace HollowFable.UI
{
    /// <summary>Estado común de los menús en partida (santuario, tienda).</summary>
    public static class MenuState
    {
        public static bool AnyOpen => ShrineMenu.IsOpen || ShopMenu.IsOpen || PauseMenu.IsOpen || ChoiceMenu.IsOpen;

        /// <summary>Alto (virtual) del panel abierto, para colocar mensajes debajo.</summary>
        public static float OpenPanelHeight => ChoiceMenu.IsOpen ? ChoiceMenu.PanelHeight : ShopMenu.IsOpen ? ShopMenu.PanelHeight : PauseMenu.IsOpen ? PauseMenu.PanelHeight : ShrineMenu.PanelHeight;
    }
}
