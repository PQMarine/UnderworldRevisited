namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// EVERY CANVAS SORTING ORDER, in one table. A higher order lies over a lower one.
    ///
    /// THE CLICK AND THE WHEEL FOLLOW IT: UWPointerLayer lists the same windows in the same order, so what lies on top has them.
    /// Among canvases of the same order Unity draws in creation order; only what takes no click shares one.
    ///
    /// No IMGUI is left in the player: the debug panel and the debug
    /// tools' labels in the world are canvases here too.
    /// </summary>
    public static class UWUiSorting
    {
        /// <summary>The classic frame and HUD (UWGameUI): Unity's default order, under everything.</summary>
        public const int Classic = 0;

        /// <summary>
        /// THE DEBUG TOOLS' LABELS IN THE WORLD (UWDebugLabels): the names of the
        /// invisible traps and triggers in full-bright mode and the lines to their target tiles, where the
        /// world is - over the view and the classic frame, under the Classic Wide frame, the modern HUD and
        /// every window.
        /// </summary>
        public const int DebugLabels = 37;

        /// <summary>The Classic Wide frame of the modern classic look (UWModernClassicFrame): under the
        /// HUD's parts and the conversation.</summary>
        public const int ClassicWideFrame = 38;

        /// <summary>The modern conversation (UWModernConversation): under the character panel, the
        /// bags and the thing on the pointer.</summary>
        public const int ModernConversation = 39;

        /// <summary>The modern HUD (UWModernHud).</summary>
        public const int ModernHud = 40;

        /// <summary>The original's character page, on the frame's panel or as a part of its own.</summary>
        public const int ModernInventoryPage = 41;

        /// <summary>The Classic Wide dragons over the HUD's parts (the rune hollow lies under the right one's
        /// head): a canvas of their own above the HUD's.</summary>
        public const int ClassicWideDragons = 41;

        /// <summary>The same dragons while a conversation is open (GitHub issue 15): on the frame's order, drawn after it as
        /// their canvas is made after it, and under the modern conversation - at 4:3 their heads would lie over its answers'
        /// parchment.</summary>
        public const int ClassicWideDragonsTalking = ClassicWideFrame;

        public const int ModernMinimap = 42;

        public const int ModernActionBar = 43;

        /// <summary>The panels lie over the action bar and the minimap: they come out over what always stands there.</summary>
        public const int ModernCharacterPanel = 44;

        public const int ModernRunePanel = 45;

        /// <summary>The frame right of the second game's panel while it slides (UWModernClassicFrame): over the pages, which
        /// it cuts at the panel's edge as the original's slide does.</summary>
        public const int ClassicWideSlideCover = 46;

        /// <summary>The minimap in the pinned character panel's head: over the panel.</summary>
        public const int ModernMinimapInHead = 46;

        /// <summary>The active spells' hover text (UWModernActiveSpells): over the Classic frame's dragons, which the
        /// icons lie under as in the original.</summary>
        public const int ModernSpellTip = 47;

        /// <summary>The modern bags (UWModernBags).</summary>
        public const int ModernBags = 48;

        /// <summary>The combat log's window (UWModernCombatLog).</summary>
        public const int ModernCombatLog = 49;

        /// <summary>The spell dragged off the modern rune panel.</summary>
        public const int ModernRuneGhost = 50;

        /// <summary>The modern question box (UWModernQuestion).</summary>
        public const int ModernQuestion = 51;

        /// <summary>The modern HUD's view picture (a window or grave picture in its leather frame).</summary>
        public const int ModernViewPicture = 52;

        /// <summary>The gamepad hint strip (UWPadHintStrip).</summary>
        public const int PadHints = 52;

        /// <summary>The layout editor's conversation preview: over every part, under the editor's own
        /// frames.</summary>
        public const int ModernConversationPreview = 53;

        /// <summary>The modern layout editor (UWModernLayoutEditor).</summary>
        public const int LayoutEditor = 54;

        /// <summary>The modern scheme's black or coloured flash (UWHudPictures).</summary>
        public const int ModernFlash = 60;

        /// <summary>The classic conversation screen (UWClassicConversationRenderer).</summary>
        public const int ConversationScreen = 90;

        /// <summary>The main menu (UWMainMenu).</summary>
        public const int MainMenu = 95;

        /// <summary>The character creation (UWCharacterCreationScreen).</summary>
        public const int CharacterCreation = 96;

        /// <summary>The intro and the cutscenes (UWIntroPlayer).</summary>
        public const int Intro = 100;

        /// <summary>The second game's black of the night over the view window (UWViewBlackUw2): over the modern parts, whose
        /// view it is, under the help.</summary>
        public const int NightUw2 = 290;

        /// <summary>
        /// THE HELP WINDOW (UWHelpWindow): over the game, the classic frame (the help lies behind it while it slides, by its
        /// clip, not by this order), the modern parts, the conversation and the intro - with the setup bar and its windows
        /// over it (their clicks are theirs). The thing on the classic
        /// pointer, the bar's windows (the Remastered effects among them) and the loading cover lie over it.
        /// </summary>
        public const int HelpWindow = 300;

        /// <summary>
        /// THE LAYOUT EDITOR'S WINDOW (UWModernLayoutEditor): its window
        /// and save question lie over the editor's frames (LayoutEditor),
        /// the HUD, the panels, the bags and the help; under the setup bar's windows, which are not offered while
        /// the editor is open.
        /// </summary>
        public const int LayoutEditorWindow = 350;

        /// <summary>
        /// THE MODERN GAME MENU (UWModernGameMenu): over the game, the HUD, the panels and the help; under the setup bar and its
        /// windows (the menu is not drawn while one of them is open) and
        /// the letter grid. It shares the order with the editor's window: the editor is a page of the menu
        /// on which no page is drawn.
        /// </summary>
        public const int ModernGameMenu = 350;

        /// <summary>
        /// THE WINDOWS OF THE SETUP BAR (UWKitRows): over the game, the HUD, the conversation, the main
        /// menu, the character creation and the intro; under the thing on the classic pointer and the
        /// loading cover. The cover stands while a scene
        /// starts or a conversation fades out, when the bar is not offered (UWMainMenu.AcceptsMenuBar, the
        /// in-game menus), so nothing it covers shows differently.
        ///
        /// THE REMASTERED EFFECTS WINDOW TOO: a window of the bar, drawn by
        /// its kit drawer on this canvas after the bar.
        /// </summary>
        public const int KitWindows = 400;

        /// <summary>
        /// THE GAMEPAD'S LETTER GRID (UWLetterGrid): over the game menu with its
        /// save name, the conversation, the character creation and the setup bar's windows (the effects
        /// window among them); under the thing on the classic pointer and the loading
        /// cover, which do not stand while text is typed.
        /// </summary>
        public const int LetterGrid = 450;

        /// <summary>
        /// THE DEBUG PANEL (UWDebugPanel: the F1 report and the debug
        /// tools' tab): an overlay over everything, so its numbers stay readable
        /// over every window - the HUD, the help, the game menu, the setup bar and its windows (the effects
        /// window among them), the letter grid; under the thing on the classic pointer, which must stay visible where
        /// it is dragged, and the loading cover, which stands only while a scene starts.
        /// </summary>
        public const int DebugPanel = 900;

        /// <summary>The cinematic camera's window (UWCinematicCamera), a debug tool as well.</summary>
        public const int CinematicCamera = 901;

        /// <summary>The test marks' numbers over their squares (UWTestMarkView): over the game's windows like the debug
        /// panel, under it, so the panel's rows stay readable where a number stands behind them.</summary>
        public const int TestMarks = 899;

        /// <summary>The thing on the classic pointer (UWItemDrag).</summary>
        public const int ItemDrag = 1000;

        /// <summary>The loading cover (UWScreenUi): above everything, including the intro.</summary>
        public const int LoadingCover = 1000;

        /// <summary>OUR POINTER while the game captures the mouse (UWPointerDriver): over everything,
        /// the loading cover and the thing on the classic pointer included, as the system pointer is drawn.</summary>
        public const int Pointer = 2000;
    }
}
