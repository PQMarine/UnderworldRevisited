using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A GAME'S SCREEN AS ITS KEYS KNOW IT (UWGameKeys): whether its map and its options panel are up, and what only the screen
    /// can open and turn. Each game's screen is one (UWGameUI, UWGameScreenUw2).
    /// </summary>
    internal interface IUWKeyedScreen
    {
        /// <summary>The big map is up.</summary>
        bool IsMapOpen { get; }

        /// <summary>The classic options panel is up.</summary>
        bool IsOptionsOpen { get; }

        /// <summary>The map key: closes the map when it is up, else opens it - only with a map carried, as it can otherwise be opened
        /// by using one alone. The original has no key for it.</summary>
        void ToggleMap();

        void CloseMap();

        /// <summary>The options icon's key: the panel as a click on the icon opens it, silent partway through an action
        /// (deal_with_icons).</summary>
        void OpenOptions();

        /// <summary>A Ctrl shortcut (do_option_shortcut): the panel on the page of the option's act, OptSave to OptQuit; partway
        /// through an action it says why not.</summary>
        void ChooseOption(UWAct option);

        /// <summary>pull_chain: the right panel turns.</summary>
        void TurnPanel();
    }
}
