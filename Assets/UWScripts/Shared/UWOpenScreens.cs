using UnderworldRevisited.Setup;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT THE SCREEN SHOWS AND WHO HAS THE KEYS, of the screens that say so themselves: the main menu, the character
    /// creation, the conversation, the menu bar with its windows, the instrument. Each writes its own part when it
    /// comes and goes; the others only ask here, without knowing the screen's object.
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Screens): a screen's object goes with its scene, and in the frame of a restart
    /// somebody still asks. Who leaves a game says so (MainMenuGone, ConversationGone).
    /// </summary>
    public sealed class UWOpenScreens
    {
        // ------------------------------------------------- The main menu (UWMainMenu)

        /// <summary>Is the main menu up - or something it has called?</summary>
        public bool IsMainMenuOpen { get; set; }

        /// <summary>Whether the menu bar may fold out now: only over the main menu's buttons and the save list,
        /// not during a cutscene or character creation (see UWSetupMenu).</summary>
        public bool MainMenuTakesBar { get; set; }

        /// <summary>The main menu shows its screen without buttons (UWMainMenu.ShowScreenOnly).</summary>
        public bool IsMainMenuPictureOnly { get; set; }

        /// <summary>What the main menu's corner shows now - "title picture of Ultima Underworld II", or the text
        /// "> Ultima Underworld II" where the picture cannot be read - or null while hidden; for the smoke run.</summary>
        public string MainMenuSwitchLine { get; set; }

        /// <summary>
        /// A SESSION STARTS: the menu is gone. The
        /// creation starts the session and the scene rebuilds at the end of that frame; when the menu's Update had already run
        /// in it, it never saw IsStartingGame, and IsMainMenuOpen would stay set through the session - the screen-menu gate would
        /// hold N, B, F11 and Shift+F11, and the second game's music would take the session for a menu (loop only).
        /// </summary>
        public void MainMenuGone()
        {
            IsMainMenuOpen = false;
        }

        /// <summary>The main menu or a character creation: no game is in play, so its keys stay silent.</summary>
        public bool IsBeforeGame => IsMainMenuOpen || IsCreationOpen;

        // ------------------------------------------------- The character creation (UWCharacterCreationScreenBase)

        /// <summary>Is a character creation shown? See UWSceneObjects.IsScreenMenuOpen.</summary>
        public bool IsCreationOpen { get; set; }

        /// <summary>Is the player typing the name? Then Escape and the letter keys are the name's (UWInputLayers).</summary>
        public bool IsTypingName { get; set; }

        // ------------------------------------------------- The conversation of either game (UWConversationScreen)

        /// <summary>Is a conversation running? In the original the world stands still
        /// meanwhile - the creatures follow this as well (see UWCritter).</summary>
        public bool IsConversationOpen { get; set; }

        /// <summary>Is the player currently typing an answer (babl_ask)? Then the keys belong
        /// to the text, not to the commands (see UWGameKeys).</summary>
        public bool IsTypingAnswer { get; set; }

        /// <summary>The conversation is over, or the game is left with one open (UWGameStart.EndSession: the frame of a restart
        /// still asks before the old scene goes).</summary>
        public void ConversationGone()
        {
            IsConversationOpen = false;
            IsTypingAnswer = false;
        }

        // ------------------------------------------------- The instrument (UWInstrumentPlayer)

        /// <summary>Is someone playing right now? Locks the keyboard (see UWGameUI).</summary>
        public bool IsInstrumentPlaying { get; set; }

        // ------------------------------------------------- The menu bar (UWSetupMenu)

        /// <summary>The bar of this scene, null before its main menu or its level made one. Not the first-run screen.</summary>
        public UWSetupMenu MenuBar { get; set; }

        /// <summary>The bar, a menu or a dialog has the mouse - the main menu must not react to
        /// clicks meanwhile (UWMainMenu).</summary>
        public bool MenuBarTakesInput { get; set; }

        /// <summary>One of the bar's menus or dialogs is open - the in-game menus under it stand
        /// back then (UWModernGameMenu, UWHudOptions).</summary>
        public bool MenuBarHasPanel { get; set; }

        /// <summary>The bar's keyboard navigation is on, put once a frame - the modern game menu leaves the keys to it.</summary>
        public bool MenuBarKeyNavActive { get; set; }

        /// <summary>The bar's keyboard navigation is on, asked now (MenuBarKeyNavActive is put once a frame): the bar is
        /// drawn over the game menu and the classic options, so its Escape is theirs no more.</summary>
        public bool IsMenuBarKeyNavOn => MenuBar != null && MenuBar.IsKeyNavOn;

        /// <summary>The bar's Remastered effects window is up: Escape, the pad's B and Start close it first, the bar's keyboard navigation's Escape waits for it.</summary>
        public bool IsEffectsWindowOpen => MenuBar != null && MenuBar.IsEffectsWindowOpen;

        /// <summary>
        /// THE CLASSIC OPTIONS' VERY HIGH: the options set the level and open the bar's effects window,
        /// the bar with it. They keep no effects screen of their own. Nothing happens without the bar
        /// (it exists in the game, UWSetupMenu.EnsureInGame).
        /// </summary>
        public void OpenEffectsWindow()
        {
            if (MenuBar != null)
                MenuBar.ShowEffectsWindow();
        }

        // ------------------------------------------------- Where the player moved the windows to

        /// <summary>The effects window's top-left corner in the bar's layout units; NaN until first drawn (then centred
        /// under the bar). Kept while the program runs, as the palette dialog's.</summary>
        public Vector2 EffectsWindowAt { get; set; } = new Vector2(float.NaN, float.NaN);

        /// <summary>The layout editor's window, its top-left corner in reference units; negative until first drawn (then
        /// centred). Kept while the program runs.</summary>
        public Vector2 LayoutWindowAt { get; set; } = new Vector2(-1f, 70f);
    }
}
