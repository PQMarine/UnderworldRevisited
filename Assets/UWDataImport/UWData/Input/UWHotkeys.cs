#nullable enable

using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>Where a hotkey is routed: the component whose Update asks UWHotkeys.Route for it, each in
    /// its own place of the frame as before.</summary>
    public enum UWHotkeySite
    {
        /// <summary>The game's screen, either game's (UWGameKeys): F1 to F10, the Ctrl shortcuts, M, the modern back press.</summary>
        GameUi,

        /// <summary>UWControlScheme: Shift+F2 switches the scheme.</summary>
        Scheme,

        /// <summary>UWHelpWindow: Tab opens and closes the help (the classic scheme, Classic Wide).</summary>
        Help,

        /// <summary>UWModernPanel: Tab opens and closes the character panel's Help tab.</summary>
        ModernPanel,

        /// <summary>DebugFunctions: noclip, the level keys, the brightness, the dumps.</summary>
        DebugKeys,

        /// <summary>UWDebugOverlay: Shift+F1, the debug panel.</summary>
        DebugOverlay,

        /// <summary>UWDebugTools: Shift+F7 and Shift+F10, the debug panel's tools tab.</summary>
        DebugTools
    }

    /// <summary>The scheme a group of hotkeys belongs to.</summary>
    public enum UWHotkeyScheme
    {
        Both,
        Classic,
        Modern
    }

    /// <summary>The modifiers held now.</summary>
    [System.Flags]
    public enum UWHotkeyMods
    {
        None = 0,
        Shift = 1,
        Alt = 2,
        Ctrl = 4,

        /// <summary>The right Ctrl in particular (Ctrl is set with it).</summary>
        RightCtrl = 8
    }

    /// <summary>What a group or a row asks of the modifiers.</summary>
    public enum UWHotkeyModRule
    {
        /// <summary>Whatever is held (the debug map's own Shift lies in its bindings).</summary>
        Any,

        /// <summary>Not with Ctrl (Ctrl+F and Ctrl+M are the original's shortcuts).</summary>
        NoCtrl,

        /// <summary>Neither Shift nor Alt (Alt+Tab, Shift+Tab, our own Shift keys).</summary>
        NoShiftAlt,

        /// <summary>Ctrl, without Shift and Alt: the classic scheme's shortcuts.</summary>
        Ctrl,

        /// <summary>The right Ctrl, without Shift and Alt: the modern scheme's shortcuts (its left Ctrl
        /// sinks).</summary>
        RightCtrl,

        /// <summary>None of Shift, Alt and Ctrl: the original's function keys.</summary>
        Plain,

        /// <summary>Shift held: the debug tools' keys.</summary>
        Shift,

        /// <summary>From the keyboard only with Shift (Shift+F2; the gamepad's binding as it is).</summary>
        ShiftOnKeyboard,

        /// <summary>Not with Shift: a debug key whose Shift form is another debug key (F11 and Shift+F11:
        /// the plain binding fired with the Shift form as well).</summary>
        NoShift
    }

    /// <summary>What fires a row.</summary>
    public enum UWHotkeyTrigger
    {
        /// <summary>The act pressed this frame.</summary>
        Pressed,

        /// <summary>The act performed this frame (an interaction: the pad's View tapped or held).</summary>
        Performed,

        /// <summary>Always - a barrier: the row ends its group when its gates hold.</summary>
        Always,

        /// <summary>The modern scheme's back press (Escape and Start through Menu, the pad's B through
        /// PadBack) when the input layers give it to the row's BackLayer (UWInputLayers).</summary>
        Back,

        /// <summary>The act's key itself, pressed this frame, read off the device (the debug tools: their
        /// key must close their own tab while the typing lock silences every action). It is the key in
        /// force of the act's binding, which the player may change.</summary>
        RawKey
    }

    /// <summary>The states a hotkey's group or row asks about - each one a test the host makes live, at
    /// the moment the router asks.</summary>
    [System.Flags]
    public enum UWHotkeyGate : long
    {
        None = 0,

        /// <summary>Text is typed or something holds the keys as typing does (UWInputLayers.
        /// HoldsLetters - the debug tools' tab not counted).</summary>
        Typing = 1L << 0,

        /// <summary>The main menu or the character creation (the ScreenMenu context).</summary>
        ScreenMenu = 1L << 1,

        /// <summary>A sequence plays or ended this frame (the Cutscene context).</summary>
        Cutscene = 1L << 2,

        /// <summary>The modern HUD exists.</summary>
        ModernHud = 1L << 3,

        /// <summary>A conversation is open.</summary>
        Conversation = 1L << 4,

        /// <summary>The view roams (a roaming sight's spell or a trap's view).</summary>
        Roaming = 1L << 5,

        /// <summary>Escape ended the roaming view in this frame.</summary>
        RoamingEndedByEscape = 1L << 6,

        /// <summary>Any press pages a long text on or hides the picture over the view (the input layers Paging and WindowPicture),
        /// so no hotkey acts with it.</summary>
        AnyPressTaken = 1L << 7,

        /// <summary>The big map is up.</summary>
        MapVisible = 1L << 8,

        /// <summary>The modern game menu is open (the layout editor included).</summary>
        MenuOpen = 1L << 9,

        /// <summary>The classic options panel is up.</summary>
        OptionsOpen = 1L << 10,

        /// <summary>Camping is possible (UWSessionUse.CanCamp).</summary>
        CanCamp = 1L << 11,

        /// <summary>The gamepad's pointer takes the act's pad press (the PadPointer context,
        /// UWInputContexts.PadPointerTakes).</summary>
        PadPointerTakes = 1L << 12,

        /// <summary>The typing lock is in force for every UWControls (the TextEntry context:
        /// UWInput.IsTextEntryActive, the debug tools' tab counted).</summary>
        KeysLocked = 1L << 13,

        /// <summary>The help has the keyboard - its notes typed or the manual read.</summary>
        HelpKeys = 1L << 14,

        /// <summary>The modern character panel holds the help (UWModernUi.PanelHoldsHelp).</summary>
        PanelHoldsHelp = 1L << 15,

        /// <summary>A panel of the setup bar is open (UWOpenScreens.MenuBarHasPanel).</summary>
        SetupPanel = 1L << 16,

        /// <summary>The help steps aside for a screen menu or a cutscene.</summary>
        HelpCovered = 1L << 17,

        /// <summary>The noclip camera flies in a scene with a level.</summary>
        Noclip = 1L << 18,

        /// <summary>The lighting is there (the debug brightness).</summary>
        Lighting = 1L << 19,

        /// <summary>Text is typed elsewhere while the debug tools' tab is shut.</summary>
        OtherTyping = 1L << 20,

        /// <summary>The Controls window waits for a key or a button, or the wait ended in this frame
        /// (UWKeyBindings.HoldsKeys): the press is the wait's. Every group refuses it (Group).</summary>
        Rebinding = 1L << 21,

        /// <summary>The debug keys are switched off (UWUserSettings.DebugKeys, the Controls window; off
        /// by default). Every debug group refuses it.</summary>
        DebugKeysOff = 1L << 22,

        /// <summary>The world's input pauses (UWControlScheme.IsWorldInputBlocked): a modal hold - a menu, the options,
        /// the map, a question, a prompt, the help read, the main menu - or a conversation. Both games set it.</summary>
        WorldHeld = 1L << 23,

        /// <summary>Tracking is possible (UWSessionCasting.CanTrack).</summary>
        CanTrack = 1L << 24
    }

    /// <summary>What a row does - the host runs it.</summary>
    public enum UWHotkeyHandler
    {
        /// <summary>Nothing: a barrier row.</summary>
        None,
        ToggleFont,
        HideMap,
        ModernMenuSave,
        ModernMenuLoad,
        ModernMenuMain,

        /// <summary>Closes the next link of the modern closable chain (UWModernUi.CloseNext); declines
        /// when there is none, so the next row may take the press.</summary>
        CloseChain,
        ToggleModernMenu,
        Track,
        Camp,
        ToggleMap,
        ShortcutSave,
        ShortcutRestore,
        ShortcutMusic,
        ShortcutSound,
        ShortcutDetail,
        ShortcutQuit,
        TurnPanel,
        OpenOptions,
        ModeTalk,
        ModeGet,
        ModeLook,
        ModeFight,
        ModeUse,
        CastShelf,
        SwitchScheme,
        ToggleHelp,
        TogglePanelHelp,
        ToggleNoclip,
        NextLevel,
        PreviousLevel,
        ToggleBrightness,
        DumpShaderGlobals,
        ForceCast,
        ToggleOverlay,
        ToggleDebugJump,
        ToggleDebugSearch,

        /// <summary>The quick save and load (UWSessionSaves).</summary>
        QuickSave,
        QuickLoad,

        /// <summary>The quick load from the main menu: its buttons or its save list.</summary>
        QuickLoadFromMenu
    }

    /// <summary>
    /// A group of hotkeys: entered when its scheme, modifiers and gates hold; its rows tried in order.
    /// FirstMatch: the first row that fires ends the group (an else-if chain); otherwise every row may
    /// fire. StopsWhenEntered: once entered, nothing after it is routed (a return in the old code).
    /// </summary>
    public sealed class UWHotkeyGroup
    {
        public UWHotkeySite Site;

        public string Name = string.Empty;

        public UWHotkeyScheme Scheme;

        public UWHotkeyModRule Mods;

        public UWHotkeyGate Requires;

        public UWHotkeyGate Refuses;

        public bool FirstMatch;

        public bool StopsWhenEntered;
    }

    /// <summary>One hotkey: in a group, fired by its act (Trigger), with the modifiers and gates of its
    /// own, doing Handler. Keys says which keys and buttons it has by default, for the table.</summary>
    public sealed class UWHotkeyRow
    {
        public int Group;

        public string Keys = string.Empty;

        public UWAct Act;

        public UWHotkeyTrigger Trigger;

        public UWHotkeyModRule Mods;

        public UWHotkeyGate Requires;

        public UWHotkeyGate Refuses;

        public UWHotkeyHandler Handler;

        /// <summary>For the Back trigger: the layer whose back press it is (UWInputLayers).</summary>
        public UWInputLayer BackLayer;
    }

    /// <summary>The Unity side of a site: the modifiers, the triggers and the gates as they are now, and
    /// the handlers.</summary>
    public interface IUWHotkeyPort
    {
        bool IsModern { get; }

        UWHotkeyMods Mods { get; }

        /// <summary>Whether the row's trigger fired this frame.</summary>
        bool Fired(UWHotkeyRow row);

        /// <summary>Whether the act's press of this frame came from the keyboard (ShiftOnKeyboard).</summary>
        bool FromKeyboard(UWAct act);

        /// <summary>One gate, tested now.</summary>
        bool Gate(UWHotkeyGate gate, UWHotkeyRow? row);

        /// <summary>Runs a handler; false when it declined (the row did not fire).</summary>
        bool Run(UWHotkeyHandler handler);
    }

    /// <summary>
    /// THE HOTKEYS IN ONE TABLE, for both games: the game screen's keys (F1 to F10, the
    /// Ctrl shortcuts - the classic Ctrl, the modern right Ctrl -, M, F, the modern back press), Tab
    /// (UWHelpWindow, UWModernPanel), Shift+F2 (UWControlScheme) and the debug keys (DebugFunctions,
    /// UWDebugOverlay, UWDebugTools), each row with its scheme, modifiers, context (the gates) and
    /// handler. The groups are if-chains, in their order: a group that returned once entered stops
    /// the routing (StopsWhenEntered), an else-if chain ends with its first fired row (FirstMatch),
    /// a bare "return when X" is a barrier row. The gates are asked live, row by row, between the
    /// handlers. Each site routes its own rows from its own Update, so nothing moves in the frame.
    /// </summary>
    public static class UWHotkeys
    {
        /// <summary>The groups, in routing order.</summary>
        public static readonly UWHotkeyGroup[] Groups =
        {
            // 0 UWControlScheme: F (both schemes) - the original's Ctrl+F is its own. On the scheme's site: the font is the
            // program's, whatever the game's screen has up.
            Group(UWHotkeySite.Scheme, "font",UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None, Shut, false, false),

            // 1 The modern scheme, the big map up: M, Escape or the pad's B close it; nothing else.
            Group(UWHotkeySite.GameUi, "modern, map up", UWHotkeyScheme.Modern, UWHotkeyModRule.Any,
                ModernOpen | UWHotkeyGate.MapVisible, Shut | ModernShut, true, true),

            // 2 The modern scheme's shortcuts on the right Ctrl.
            Group(UWHotkeySite.GameUi, "modern, right Ctrl", UWHotkeyScheme.Modern, UWHotkeyModRule.RightCtrl,
                ModernOpen, Shut | ModernShut | UWHotkeyGate.MapVisible, true, true),

            // 3 The modern scheme's keys: back, F1, F9, F10, M.
            Group(UWHotkeySite.GameUi, "modern", UWHotkeyScheme.Modern, UWHotkeyModRule.NoShiftAlt,
                ModernOpen, Shut | ModernShut | UWHotkeyGate.MapVisible, true, true),

            // 4 The classic scheme's map key - not in a conversation (using the map is locked there), nor over the options.
            Group(UWHotkeySite.GameUi, "classic map", UWHotkeyScheme.Classic, UWHotkeyModRule.NoCtrl,
                UWHotkeyGate.None, Shut | UWHotkeyGate.Conversation | UWHotkeyGate.OptionsOpen, true, false),

            // 5 The original's Ctrl shortcuts: normal play; partway through an action and while the view roams the game says
            // why not (do_option_shortcut).
            Group(UWHotkeySite.GameUi, "classic Ctrl", UWHotkeyScheme.Classic, UWHotkeyModRule.Ctrl, UWHotkeyGate.None,
                Shut | UWHotkeyGate.Conversation | UWHotkeyGate.MapVisible | UWHotkeyGate.OptionsOpen, true, false),

            // 6 The original's function keys while the view roams: only F7 turns the panel.
            Group(UWHotkeySite.GameUi, "classic, roaming", UWHotkeyScheme.Classic, UWHotkeyModRule.Plain,
                UWHotkeyGate.Roaming, Shut | UWHotkeyGate.Conversation | UWHotkeyGate.MapVisible, true, true),

            // 7 The original's function keys.
            Group(UWHotkeySite.GameUi, "classic", UWHotkeyScheme.Classic, UWHotkeyModRule.Plain, UWHotkeyGate.None,
                Shut | UWHotkeyGate.Conversation | UWHotkeyGate.MapVisible | UWHotkeyGate.Roaming, true, false),

            // 8 UWControlScheme: Shift+F2.
            Group(UWHotkeySite.Scheme, "scheme", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None, UWHotkeyGate.None, false, false),

            // 9 UWHelpWindow: Tab, not where the modern panel holds the help.
            Group(UWHotkeySite.Help, "help", UWHotkeyScheme.Both, UWHotkeyModRule.NoShiftAlt, UWHotkeyGate.None,
                UWHotkeyGate.HelpKeys | UWHotkeyGate.PanelHoldsHelp | UWHotkeyGate.KeysLocked | UWHotkeyGate.SetupPanel | UWHotkeyGate.HelpCovered,
                false, false),

            // 10 UWModernPanel: Tab, its Help tab.
            Group(UWHotkeySite.ModernPanel, "panel help", UWHotkeyScheme.Modern, UWHotkeyModRule.NoShiftAlt, UWHotkeyGate.None,
                UWHotkeyGate.MenuOpen | UWHotkeyGate.KeysLocked | UWHotkeyGate.HelpKeys | UWHotkeyGate.MapVisible | UWHotkeyGate.SetupPanel,
                false, false),

            // 11 DebugFunctions: N. Groups 11 to 15 are the debug keys, silent while they are switched off
            // (DebugKeysOff, the Controls window).
            Group(UWHotkeySite.DebugKeys, "debug", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None, UWHotkeyGate.DebugKeysOff, false, false),

            // 12 The level keys, in noclip only (the player does not move along).
            Group(UWHotkeySite.DebugKeys, "debug levels", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.Noclip, UWHotkeyGate.DebugKeysOff, true, false),

            // 13 F11, Shift+F12, Shift+F11.
            Group(UWHotkeySite.DebugKeys, "debug more", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None, UWHotkeyGate.DebugKeysOff, false, false),

            // 14 UWDebugOverlay: Shift+F1.
            Group(UWHotkeySite.DebugOverlay, "overlay", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None, UWHotkeyGate.DebugKeysOff, false, false),

            // 15 UWDebugTools: Shift+F7, Shift+F10 - silent while typing elsewhere; they still close their own tab.
            Group(UWHotkeySite.DebugTools, "debug tools", UWHotkeyScheme.Both, UWHotkeyModRule.Shift, UWHotkeyGate.None,
                UWHotkeyGate.OtherTyping | UWHotkeyGate.DebugKeysOff, false, false),

            // 16 The quick save and load: both schemes, on the scheme's site: the main menu has no game's screen. No key of
            // their own; one press, one taker.
            Group(UWHotkeySite.Scheme, "quick", UWHotkeyScheme.Both, UWHotkeyModRule.Any, UWHotkeyGate.None,
                UWHotkeyGate.Typing | UWHotkeyGate.Cutscene, true, false)
        };

        /// <summary>The rows, by group, in each group's order.</summary>
        public static readonly UWHotkeyRow[] Rows =
        {
            Row(0, "F", UWAct.ToggleFont, UWHotkeyTrigger.Pressed, UWHotkeyModRule.NoCtrl, UWHotkeyHandler.ToggleFont),

            Row(1, "M, View tapped", UWAct.ToggleMap, UWHotkeyTrigger.Performed, UWHotkeyModRule.NoCtrl, UWHotkeyHandler.HideMap),
            Back(1, "Escape, Start, pad B", UWInputLayer.ModernMap, UWHotkeyModRule.NoCtrl, UWHotkeyHandler.HideMap),

            // With the menu open they rest: its layout editor asks before it is left.
            Row(2, "Right Ctrl+S", UWAct.OptSave, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuSave,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),
            Row(2, "Right Ctrl+R", UWAct.OptRestore, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuLoad,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),
            Row(2, "Right Ctrl+M", UWAct.OptMusic, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuMain,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),
            Row(2, "Right Ctrl+F", UWAct.OptSound, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuMain,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),
            Row(2, "Right Ctrl+D", UWAct.OptDetail, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuMain,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),
            Row(2, "Right Ctrl+Q", UWAct.OptQuit, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModernMenuMain,
                UWHotkeyGate.None, UWHotkeyGate.MenuOpen),

            Back(3, "Escape, Start, pad B", UWInputLayer.ModernChain, UWHotkeyModRule.Any, UWHotkeyHandler.CloseChain),
            Row(3, "F1", UWAct.KeyOptions, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleModernMenu),
            Back(3, "Escape, Start, pad B", UWInputLayer.ModernMenu, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleModernMenu),
            Back(3, "Escape, Start", UWInputLayer.ModernPlay, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleModernMenu),
            Row(3, "(menu open)", UWAct.Menu, UWHotkeyTrigger.Always, UWHotkeyModRule.Any, UWHotkeyHandler.None, UWHotkeyGate.MenuOpen),
            Row(3, "F9", UWAct.KeyTrack, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.Track, UWHotkeyGate.CanTrack),
            Row(3, "F10", UWAct.KeyCamp, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.Camp, UWHotkeyGate.CanCamp),
            Row(3, "M, View tapped", UWAct.ToggleMap, UWHotkeyTrigger.Performed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleMap,
                UWHotkeyGate.None, UWHotkeyGate.PadPointerTakes),

            // The map up: closed by M, the pad's pointer taking the press or not; else opened by M.
            Row(4, "M, View tapped", UWAct.ToggleMap, UWHotkeyTrigger.Performed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleMap,
                UWHotkeyGate.MapVisible),
            Row(4, "M, View tapped", UWAct.ToggleMap, UWHotkeyTrigger.Performed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleMap,
                UWHotkeyGate.None, UWHotkeyGate.MapVisible | UWHotkeyGate.PadPointerTakes),

            Row(5, "Ctrl+S", UWAct.OptSave, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutSave),
            Row(5, "Ctrl+R", UWAct.OptRestore, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutRestore),
            Row(5, "Ctrl+M", UWAct.OptMusic, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutMusic),
            Row(5, "Ctrl+F", UWAct.OptSound, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutSound),
            Row(5, "Ctrl+D", UWAct.OptDetail, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutDetail),
            Row(5, "Ctrl+Q", UWAct.OptQuit, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ShortcutQuit),

            Row(6, "F7", UWAct.KeyPanel, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.TurnPanel),

            Row(7, "F1", UWAct.KeyOptions, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.OpenOptions),
            Row(7, "(options up)", UWAct.KeyOptions, UWHotkeyTrigger.Always, UWHotkeyModRule.Any, UWHotkeyHandler.None, UWHotkeyGate.OptionsOpen),
            Row(7, "F2", UWAct.KeyTalk, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModeTalk),
            Row(7, "F3", UWAct.KeyGet, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModeGet),
            Row(7, "F4", UWAct.KeyLook, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModeLook),
            Row(7, "F5", UWAct.KeyFight, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModeFight),
            Row(7, "F6", UWAct.KeyUse, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ModeUse),
            Row(7, "F7", UWAct.KeyPanel, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.TurnPanel),
            Row(7, "F8", UWAct.KeyCast, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.CastShelf),
            Row(7, "F9", UWAct.KeyTrack, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.Track, UWHotkeyGate.CanTrack),
            Row(7, "F10", UWAct.KeyCamp, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.Camp, UWHotkeyGate.CanCamp),

            Row(8, "Shift+F2, pad View", UWAct.ToggleScheme, UWHotkeyTrigger.Pressed, UWHotkeyModRule.ShiftOnKeyboard, UWHotkeyHandler.SwitchScheme),

            Row(9, "Tab, View held", UWAct.ToggleHelp, UWHotkeyTrigger.Performed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleHelp),

            Row(10, "Tab, View held", UWAct.ToggleHelp, UWHotkeyTrigger.Performed, UWHotkeyModRule.Any, UWHotkeyHandler.TogglePanelHelp),

            // No key teleports to a fixed spot: one key without a modifier would move the character away unasked.
            Row(11, "N", UWAct.ToggleSpectator, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleNoclip,
                UWHotkeyGate.None, UWHotkeyGate.ScreenMenu),

            // Page Down goes a level deeper, 1 to 2 (the higher levels lie deeper in the Abyss); Page Up back up.
            Row(12, "Page Down", UWAct.NextLevel, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.NextLevel),
            Row(12, "Page Up", UWAct.PrevLevel, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.PreviousLevel),

            // F11 without Shift: Shift+F11 is the forced cast alone.
            Row(13, "F11", UWAct.ToggleBrightness, UWHotkeyTrigger.Pressed, UWHotkeyModRule.NoShift, UWHotkeyHandler.ToggleBrightness,
                UWHotkeyGate.Lighting, UWHotkeyGate.ScreenMenu),
            Row(13, "Shift+F12", UWAct.DumpShaderGlobals, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.DumpShaderGlobals),
            Row(13, "Shift+F11", UWAct.ForceCast, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ForceCast,
                UWHotkeyGate.None, UWHotkeyGate.ScreenMenu),

            Row(14, "Shift+F1", UWAct.ToggleOverlay, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleOverlay),

            // The keys themselves, not an act (the act names the debug map they would lie in).
            Row(15, "Shift+F7", UWAct.DebugJump, UWHotkeyTrigger.RawKey, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleDebugJump),
            Row(15, "Shift+F10", UWAct.DebugSearch, UWHotkeyTrigger.RawKey, UWHotkeyModRule.Any, UWHotkeyHandler.ToggleDebugSearch),

            // In the game where the world takes keys (no window, menu or conversation over it); saving not while the view
            // roams. In the main menu the load alone.
            Row(16, "(the player's)", UWAct.QuickSave, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.QuickSave,
                UWHotkeyGate.None, UWHotkeyGate.ScreenMenu | UWHotkeyGate.WorldHeld | UWHotkeyGate.Roaming),
            Row(16, "(the player's)", UWAct.QuickLoad, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.QuickLoad,
                UWHotkeyGate.None, UWHotkeyGate.ScreenMenu | UWHotkeyGate.WorldHeld),
            Row(16, "(the player's)", UWAct.QuickLoad, UWHotkeyTrigger.Pressed, UWHotkeyModRule.Any, UWHotkeyHandler.QuickLoadFromMenu,
                UWHotkeyGate.ScreenMenu)
        };

        /// <summary>The game's keys are shut: typing, a screen menu, a sequence, a long text's page.</summary>
        private const UWHotkeyGate Shut = UWHotkeyGate.Typing | UWHotkeyGate.ScreenMenu | UWHotkeyGate.Cutscene | UWHotkeyGate.AnyPressTaken;

        /// <summary>The modern routing needs the HUD ...</summary>
        private const UWHotkeyGate ModernOpen = UWHotkeyGate.ModernHud;

        /// <summary>... and is shut in a conversation, while the view roams, and in the frame Escape ended
        /// the roaming view.</summary>
        private const UWHotkeyGate ModernShut = UWHotkeyGate.Conversation | UWHotkeyGate.Roaming | UWHotkeyGate.RoamingEndedByEscape;

        /// <summary>A group. THE WAIT FOR A KEY HOLDS EVERY HOTKEY (one press, one taker): while the
        /// Controls window waits for a key or a button, and in the frame the wait ended, no group is
        /// entered, so the key that became a binding does not fire its old hotkey as well (F1 would
        /// close the modern game menu with the window).</summary>
        private static UWHotkeyGroup Group(UWHotkeySite site, string name, UWHotkeyScheme scheme, UWHotkeyModRule mods,
            UWHotkeyGate requires, UWHotkeyGate refuses, bool firstMatch, bool stops)
        {
            return new UWHotkeyGroup
            {
                Site = site, Name = name, Scheme = scheme, Mods = mods, Requires = requires,
                Refuses = refuses | UWHotkeyGate.Rebinding, FirstMatch = firstMatch, StopsWhenEntered = stops
            };
        }

        /// <summary>A row of the back press, given to its layer by the input layers.</summary>
        private static UWHotkeyRow Back(int group, string keys, UWInputLayer layer, UWHotkeyModRule mods, UWHotkeyHandler handler)
        {
            UWHotkeyRow row = Row(group, keys, UWAct.Menu, UWHotkeyTrigger.Back, mods, handler);

            row.BackLayer = layer;

            return row;
        }

        private static UWHotkeyRow Row(int group, string keys, UWAct act, UWHotkeyTrigger trigger, UWHotkeyModRule mods,
            UWHotkeyHandler handler, UWHotkeyGate requires = UWHotkeyGate.None, UWHotkeyGate refuses = UWHotkeyGate.None)
        {
            return new UWHotkeyRow
            {
                Group = group, Keys = keys, Act = act, Trigger = trigger, Mods = mods, Requires = requires,
                Refuses = refuses, Handler = handler
            };
        }

        /// <summary>
        /// Routes one site's hotkeys for this frame: each group of the site in order - its scheme, its
        /// modifiers and its gates asked now -, its rows in order (the trigger first, then the row's own
        /// modifiers and gates), the handler run; a handler that declines lets the next row try.
        /// </summary>
        public static void Route(UWHotkeySite site, IUWHotkeyPort host)
        {
            for (int groupIndex = 0; groupIndex < Groups.Length; groupIndex++)
            {
                UWHotkeyGroup group = Groups[groupIndex];

                if (group.Site != site || !SchemeHolds(group.Scheme, host.IsModern)
                    || !ModsHold(group.Mods, host, null) || !GatesHold(group.Requires, group.Refuses, host, null))
                    continue;

                for (int rowIndex = 0; rowIndex < Rows.Length; rowIndex++)
                {
                    UWHotkeyRow row = Rows[rowIndex];

                    if (row.Group != groupIndex || !host.Fired(row) || !ModsHold(row.Mods, host, row)
                        || !GatesHold(row.Requires, row.Refuses, host, row) || !host.Run(row.Handler))
                        continue;

                    if (group.FirstMatch)
                        break;
                }

                if (group.StopsWhenEntered)
                    return;
            }
        }

        private static bool SchemeHolds(UWHotkeyScheme scheme, bool modern)
        {
            return scheme == UWHotkeyScheme.Both || (scheme == UWHotkeyScheme.Modern) == modern;
        }

        private static bool ModsHold(UWHotkeyModRule rule, IUWHotkeyPort host, UWHotkeyRow? row)
        {
            UWHotkeyMods mods = host.Mods;
            bool shift = (mods & UWHotkeyMods.Shift) != 0;
            bool alt = (mods & UWHotkeyMods.Alt) != 0;
            bool ctrl = (mods & UWHotkeyMods.Ctrl) != 0;

            switch (rule)
            {
                case UWHotkeyModRule.NoCtrl: return !ctrl;
                case UWHotkeyModRule.NoShiftAlt: return !shift && !alt;
                case UWHotkeyModRule.Ctrl: return ctrl && !shift && !alt;
                case UWHotkeyModRule.RightCtrl: return (mods & UWHotkeyMods.RightCtrl) != 0 && !shift && !alt;
                case UWHotkeyModRule.Plain: return !shift && !alt && !ctrl;
                case UWHotkeyModRule.Shift: return shift;
                case UWHotkeyModRule.ShiftOnKeyboard: return row == null || shift || !host.FromKeyboard(row.Act);
                case UWHotkeyModRule.NoShift: return !shift;
                default: return true;
            }
        }

        /// <summary>Every gate of requires holds and none of refuses, asked one by one in the order of
        /// their bits (stopping at the first that fails).</summary>
        private static bool GatesHold(UWHotkeyGate requires, UWHotkeyGate refuses, IUWHotkeyPort host, UWHotkeyRow? row)
        {
            for (int bit = 0; bit < 63; bit++)
            {
                UWHotkeyGate gate = (UWHotkeyGate)(1L << bit);

                if ((requires & gate) != 0 && !host.Gate(gate, row))
                    return false;

                if ((refuses & gate) != 0 && host.Gate(gate, row))
                    return false;
            }

            return true;
        }

        /// <summary>The table as text, one line per row under its group: the record of what each hotkey
        /// does where (the self-check pins it).</summary>
        public static string Describe()
        {
            StringBuilder text = new StringBuilder();

            for (int groupIndex = 0; groupIndex < Groups.Length; groupIndex++)
            {
                UWHotkeyGroup group = Groups[groupIndex];

                text.Append("[").Append(groupIndex).Append("] ").Append(group.Site).Append(" / ").Append(group.Name)
                    .Append(" | ").Append(group.Scheme).Append(" | mods ").Append(group.Mods)
                    .Append(" | needs ").Append(group.Requires).Append(" | not ").Append(group.Refuses)
                    .Append(group.FirstMatch ? " | first match" : " | each")
                    .Append(group.StopsWhenEntered ? " | stops" : "").Append('\n');

                foreach (UWHotkeyRow row in Rows)
                {
                    if (row.Group != groupIndex)
                        continue;

                    bool byAct = row.Trigger == UWHotkeyTrigger.Pressed || row.Trigger == UWHotkeyTrigger.Performed;

                    text.Append("    ").Append(row.Keys).Append(" = ").Append(row.Trigger);

                    if (byAct)
                        text.Append(' ').Append(UWActionTable.MapOf(row.Act)).Append('|').Append(UWActionTable.NameOf(row.Act));
                    else if (row.Trigger == UWHotkeyTrigger.Back)
                        text.Append(" to ").Append(row.BackLayer);

                    text.Append(" | mods ").Append(row.Mods).Append(" | needs ").Append(row.Requires).Append(" | not ").Append(row.Refuses)
                        .Append(byAct && UWInputContexts.SilencedWhileTyping(row.Act) ? " | silent while typing" : "")
                        .Append(" -> ").Append(row.Handler).Append('\n');
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// THE SHORTCUT MODIFIER (the right Ctrl+R in the modern scheme must open the restore page and
        /// not also ready the weapon - ModernReady reads R without asking for a modifier): while the
        /// modifier of the scheme's Ctrl shortcuts is held - the group on Ctrl or on
        /// the right Ctrl, of the classic or the modern scheme -, the keys of those shortcuts' acts do
        /// nothing else. ONE RULE FOR EVERY READER: the Unity side switches the player's actions that
        /// share a key with them off while it is held (UWControls.SetShortcutModifierHeld, beside the
        /// typing lock), so no site checks a modifier for itself. The modern left Ctrl is not the
        /// modifier: it still sinks while flying, with S and D walking.
        /// </summary>
        public static UWHotkeyMods ShortcutModifier(bool modern)
        {
            UWHotkeyGroup? group = ShortcutGroup(modern);

            if (group == null)
                return UWHotkeyMods.None;

            return group.Mods == UWHotkeyModRule.RightCtrl ? UWHotkeyMods.RightCtrl : UWHotkeyMods.Ctrl;
        }

        /// <summary>Whether the scheme's shortcut modifier is held among mods (the keys alone, whatever
        /// else is held: a shortcut with Shift does nothing, its letter does nothing either).</summary>
        public static bool IsShortcutModifierHeld(bool modern, UWHotkeyMods mods)
        {
            UWHotkeyMods modifier = ShortcutModifier(modern);

            return modifier != UWHotkeyMods.None && (mods & modifier) == modifier;
        }

        /// <summary>The acts of the scheme's Ctrl shortcuts (S, R, M, F, D, Q by default): the rows of its
        /// shortcut group.</summary>
        public static List<UWAct> ShortcutActs(bool modern)
        {
            List<UWAct> acts = new List<UWAct>();
            int group = System.Array.IndexOf(Groups, ShortcutGroup(modern));

            foreach (UWHotkeyRow row in Rows)
            {
                if (row.Group == group && row.Trigger == UWHotkeyTrigger.Pressed && !acts.Contains(row.Act))
                    acts.Add(row.Act);
            }

            return acts;
        }

        /// <summary>The scheme's group of the Ctrl shortcuts: the game screen's group on Ctrl (classic) or on the
        /// right Ctrl (modern).</summary>
        private static UWHotkeyGroup? ShortcutGroup(bool modern)
        {
            foreach (UWHotkeyGroup group in Groups)
            {
                if (group.Site == UWHotkeySite.GameUi && SchemeHolds(group.Scheme, modern)
                    && group.Mods == (modern ? UWHotkeyModRule.RightCtrl : UWHotkeyModRule.Ctrl))
                    return group;
            }

            return null;
        }

        /// <summary>The rule as text, both schemes: the record the self-check holds.</summary>
        public static string DescribeShortcutModifier()
        {
            StringBuilder text = new StringBuilder();

            foreach (bool modern in new[] { false, true })
            {
                text.Append(modern ? "modern" : "classic").Append(": ").Append(ShortcutModifier(modern)).Append(" silences the other acts on the keys of ")
                    .Append(string.Join(", ", ShortcutActs(modern))).Append('\n');
            }

            return text.ToString();
        }

        /// <summary>The rows of a site, in routing order (for the host's and the self-check's lists).</summary>
        public static List<UWHotkeyRow> RowsOf(UWHotkeySite site)
        {
            List<UWHotkeyRow> rows = new List<UWHotkeyRow>();

            foreach (UWHotkeyRow row in Rows)
            {
                if (Groups[row.Group].Site == site)
                    rows.Add(row);
            }

            return rows;
        }
    }
}
