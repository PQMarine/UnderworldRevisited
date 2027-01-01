#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.Audio;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SETTINGS OF settings.json AS A TABLE: one UWSettingDef per field of UWUserData, in the file's order, with its
    /// kind, its store, its limits and the rule by which the game reads a stored value. UWUserSettings goes over
    /// this table and is the only place that holds the data; its properties are one line each.
    ///
    /// THE LEGACY QUIRKS ARE ENTRIES HERE, NOT CODE: a mouse or stick speed of 0 or below reads as 1
    /// and an easy movement interval of 0 or below as the default (older builds wrote no value);
    /// a frame or ramp length that is not one of the choices reads as 8; the Off/Original/Smooth
    /// modes out of range read Original; InterfacePreset -1 reads Custom where an own layout or a
    /// hidden minimap exists, else Modern; ControlScheme -1 and DisplayMode -1 are "not chosen yet"
    /// and read as they are; MotionSmoothing and MotionViewStepped are switches kept as 0 or 1.
    /// Tools/Fixtures/settings pins every one of them (UWSettingsFixtureCheck in the editor, the
    /// SettingsTable group of the self-check without it).
    ///
    /// A NEW SETTING is a field of UWUserData and an entry here at the same place; the self-check
    /// fails until both agree.
    /// </summary>
    public static partial class UWUserSettingsTable
    {
        /// <summary>The mouse look's speed factor in the modern scheme.</summary>
        public const float MinMouseLookSpeed = 0.05f;

        public const float MaxMouseLookSpeed = 2f;

        /// <summary>The slider's and the arrows' step: five per cent (the stick's speed too).</summary>
        public const float MouseLookSpeedStep = 0.05f;

        /// <summary>The game's own pointer: screen pixels per mouse count (UWPointer).</summary>
        public const float MinPointerSpeed = 0.25f;

        public const float MaxPointerSpeed = 4f;

        /// <summary>The right stick's look speed factor.</summary>
        public const float MinStickLookSpeed = 0.25f;

        public const float MaxStickLookSpeed = 2f;

        /// <summary>The sticks' deadzone, at most half the deflection.</summary>
        public const float MaxStickDeadzone = 0.5f;

        /// <summary>The deadzone sliders' step (UWSetupMenu.Gamepad DeadzoneRow).</summary>
        public const float StickDeadzoneStep = 0.01f;

        /// <summary>Below this the Smooth head bob is not worth having - Off is the switch for none.
        /// The weapon's jitter and the swimming sway take the same limits.</summary>
        public const float MinHeadBobStrength = 0.1f;

        /// <summary>The strength sliders' step (UWSetupMenu's HeadBobStrengthStep).</summary>
        public const float HeadBobStrengthStep = 0.05f;

        /// <summary>The volume sliders' step (UWSoundOptions.VolumeStep).</summary>
        public const float VolumeStep = 0.05f;

        /// <summary>The music devices, UWMusicDeviceId: AdLib, General MIDI, MT-32.</summary>
        public const int MaxMusicDevice = (int)UWMusicDeviceId.Mt32;

        /// <summary>The windows' themes and the Stone theme's grounds (UWWindowThemes).</summary>
        public const int MaxWindowTheme = (int)UWWindowThemeEnum.Stone;

        public const int MaxWindowBackground = (int)UWWindowBackgroundEnum.Clouds;

        /// <summary>4, 8, 12, 16 ticks: 64, 32, 21, 16 frames a second.</summary>
        public static readonly int[] OriginalFrameChoices = { 4, 8, 12, 16 };

        /// <summary>16, 8, 4, 0 ticks: 0.6 s, 0.3 s, 0.15 s, at once.</summary>
        public static readonly int[] SmoothRampChoices = { 16, 8, 4, 0 };

        /// <summary>What a frame or ramp length read from the file that is none of the choices
        /// reads as: 32 frames a second, and the ramp the user matched against his DOSBox.</summary>
        public const int TicksFallback = 8;

        /// <summary>"Not chosen yet" for the schemes, the display mode and the interface preset.</summary>
        public const int NotChosen = -1;

        public static readonly UWTextSettingDef GogInstallPath = Text(nameof(UWUserData.GogInstallPath), d => d.GogInstallPath, (d, v) => d.GogInstallPath = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        public static readonly UWTextSettingDef GogInstallPathUw2 = Text(nameof(UWUserData.GogInstallPathUw2), d => d.GogInstallPathUw2, (d, v) => d.GogInstallPathUw2 = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>The games with an installation folder of their own; the first game's is GogInstallPath.</summary>
        public static readonly IReadOnlyDictionary<UWGame, UWTextSettingDef> OwnInstallPathOf = new Dictionary<UWGame, UWTextSettingDef>
        {
            [UWGame.Uw2] = GogInstallPathUw2
        };

        /// <summary>The installation the common folders' search found last (UWSettings, issue 49 follow-up).</summary>
        public static readonly UWTextSettingDef FoundInstallPath = Text(nameof(UWUserData.FoundInstallPath), d => d.FoundInstallPath, (d, v) => d.FoundInstallPath = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        public static readonly UWListSettingDef KeyBindings = new UWListSettingDef(nameof(UWUserData.KeyBindings), d => d.KeyBindings, (d, v) => d.KeyBindings = v)
        {
            Normalize = UWSettingNormalize.NullIsNewList
        };

        public static readonly UWIntSettingDef ColourMode = Int(nameof(UWUserData.ColourMode), UWSettingKind.Choice, d => d.ColourMode, (d, v) => d.ColourMode = v);

        public static readonly UWFloatSettingDef ColourStrength = Float(nameof(UWUserData.ColourStrength), d => d.ColourStrength, (d, v) => d.ColourStrength = v);

        public static readonly UWFloatSettingDef ColourBrightness = Float(nameof(UWUserData.ColourBrightness), d => d.ColourBrightness, (d, v) => d.ColourBrightness = v);

        public static readonly UWFloatSettingDef ColourContrast = Float(nameof(UWUserData.ColourContrast), d => d.ColourContrast, (d, v) => d.ColourContrast = v);

        public static readonly UWBoolSettingDef MarkPoison = Bool(nameof(UWUserData.MarkPoison), d => d.MarkPoison, (d, v) => d.MarkPoison = v);

        public static readonly UWBoolSettingDef ManualAttributes = Bool(nameof(UWUserData.ManualAttributes), d => d.ManualAttributes, (d, v) => d.ManualAttributes = v);

        public static readonly UWBoolSettingDef FixOriginalBugs = Bool(nameof(UWUserData.FixOriginalBugs), d => d.FixOriginalBugs, (d, v) => d.FixOriginalBugs = v);

        public static readonly UWBoolSettingDef RemoveExploits = Bool(nameof(UWUserData.RemoveExploits), d => d.RemoveExploits, (d, v) => d.RemoveExploits = v);

        /// <summary>The lizardmen's words with their meanings: Off, Learned or All (UWLizardWordsEnum); an unknown one
        /// reads Off.</summary>
        public static readonly UWIntSettingDef LizardWords = new UWIntSettingDef(nameof(UWUserData.LizardWords), UWSettingKind.Choice,
            d => d.LizardWords, (d, v) => d.LizardWords = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = (int)UWLizardWordsEnum.All,
            Fallback = (int)UWLizardWordsEnum.Off
        };

        /// <summary>The classic texts in the modern font, and the language whose rule last switched it (UWTextLabel).</summary>
        public static readonly UWBoolSettingDef ModernFont = Bool(nameof(UWUserData.ModernFont), d => d.ModernFont, (d, v) => d.ModernFont = v);

        public static readonly UWTextSettingDef ModernFontLanguage = Text(nameof(UWUserData.ModernFontLanguage), d => d.ModernFontLanguage,
            (d, v) => d.ModernFontLanguage = v, UWSettingNormalize.None);

        /// <summary>A skill raise's chance point: Off, Highest or Fixed (UWSkillRaiseEnum); an unknown one reads Off.</summary>
        public static readonly UWIntSettingDef SkillRaises = new UWIntSettingDef(nameof(UWUserData.SkillRaises), UWSettingKind.Choice,
            d => d.SkillRaises, (d, v) => d.SkillRaises = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = (int)UWSkillRaiseEnum.Fixed,
            Fallback = (int)UWSkillRaiseEnum.Off
        };

        /// <summary>The ice grip: Off, Half or Full (UWIceGripEnum); an unknown one reads Off.</summary>
        public static readonly UWIntSettingDef IceGrip = new UWIntSettingDef(nameof(UWUserData.IceGrip), UWSettingKind.Choice,
            d => d.IceGrip, (d, v) => d.IceGrip = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = (int)UWIceGripEnum.Full,
            Fallback = (int)UWIceGripEnum.Off
        };

        /// <summary>The combat log's switch, its views' filters (UWCombatFilter; one out of range reads all four) and the modern
        /// window's place.</summary>
        public static readonly UWBoolSettingDef CombatLog = Bool(nameof(UWUserData.CombatLog), d => d.CombatLog, (d, v) => d.CombatLog = v);

        public static readonly UWIntSettingDef CombatLogFilter = new UWIntSettingDef(nameof(UWUserData.CombatLogFilter), UWSettingKind.Int, d => d.CombatLogFilter, (d, v) => d.CombatLogFilter = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = (int)UWCombatFilter.All,
            Fallback = (int)UWCombatFilter.All
        };

        public static readonly UWTextSettingDef CombatLogWindow = Text(nameof(UWUserData.CombatLogWindow), d => d.CombatLogWindow, (d, v) => d.CombatLogWindow = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>The modern window's ground in percent of the theme's, and its settings unfolded (hand test 353).</summary>
        public static readonly UWIntSettingDef CombatLogOpacity = new UWIntSettingDef(nameof(UWUserData.CombatLogOpacity), UWSettingKind.Int, d => d.CombatLogOpacity, (d, v) => d.CombatLogOpacity = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = 100,
            Fallback = 100
        };

        public static readonly UWBoolSettingDef CombatLogSettingsOpen = Bool(nameof(UWUserData.CombatLogSettingsOpen), d => d.CombatLogSettingsOpen, (d, v) => d.CombatLogSettingsOpen = v);

        public static readonly UWBoolSettingDef PassPeaceful = Bool(nameof(UWUserData.PassPeaceful), d => d.PassPeaceful, (d, v) => d.PassPeaceful = v);

        public static readonly UWBoolSettingDef PassPeacefulUw1 = Bool(nameof(UWUserData.PassPeacefulUw1), d => d.PassPeacefulUw1, (d, v) => d.PassPeacefulUw1 = v);

        /// <summary>Walking through peaceful people (UWCreaturePass) is a switch for each game.</summary>
        public static readonly IReadOnlyDictionary<UWGame, UWBoolSettingDef> PassPeacefulOf = new Dictionary<UWGame, UWBoolSettingDef>
        {
            [UWGame.Uw1] = PassPeacefulUw1,
            [UWGame.Uw2] = PassPeaceful
        };

        public static readonly UWBoolSettingDef KnowledgeShowAll = Bool(nameof(UWUserData.KnowledgeShowAll), d => d.KnowledgeShowAll, (d, v) => d.KnowledgeShowAll = v);

        public static readonly UWBoolSettingDef QuestLog = Bool(nameof(UWUserData.QuestLog), d => d.QuestLog, (d, v) => d.QuestLog = v);

        public static readonly UWBoolSettingDef HelpOpen = Bool(nameof(UWUserData.HelpOpen), d => d.HelpOpen, (d, v) => d.HelpOpen = v);

        /// <summary>UWHelpTabId as a number: Stats 0 to Quests 8 - the numbers are the file's.</summary>
        public static readonly UWIntSettingDef HelpTab = Int(nameof(UWUserData.HelpTab), UWSettingKind.Choice, d => d.HelpTab, (d, v) => d.HelpTab = v);

        public static readonly UWBoolSettingDef CluebookConfirmed = Bool(nameof(UWUserData.CluebookConfirmed), d => d.CluebookConfirmed, (d, v) => d.CluebookConfirmed = v);

        public static readonly UWIntSettingDef HelpMapSpan = Int(nameof(UWUserData.HelpMapSpan), UWSettingKind.Int, d => d.HelpMapSpan, (d, v) => d.HelpMapSpan = v);

        public static readonly UWIntSettingDef MinimapZoom = Int(nameof(UWUserData.MinimapZoom), UWSettingKind.Int, d => d.MinimapZoom, (d, v) => d.MinimapZoom = v);

        public static readonly UWBoolSettingDef MinimapTurns = Bool(nameof(UWUserData.MinimapTurns), d => d.MinimapTurns, (d, v) => d.MinimapTurns = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernUiPercent = Int(nameof(UWUserData.ModernUiPercent), UWSettingKind.Int, d => d.ModernUiPercent, (d, v) => d.ModernUiPercent = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ConversationTextPercent = Int(nameof(UWUserData.ConversationTextPercent), UWSettingKind.Int, d => d.ConversationTextPercent, (d, v) => d.ConversationTextPercent = v, UWSettingStore.Layout);

        /// <summary>The Custom preset's moved and sized parts, an opaque string of UWModernLayout's.</summary>
        public static readonly UWTextSettingDef ModernLayout = Text(nameof(UWUserData.ModernLayout), d => d.ModernLayout, (d, v) => d.ModernLayout = v, UWSettingNormalize.None, UWSettingStore.Layout);

        /// <summary>UWModernLayout.PresetEnum as a number; -1 = not chosen yet, which reads as Custom
        /// (1) where an own layout exists or the minimap was hidden, else Modern (0).</summary>
        public static readonly UWIntSettingDef InterfacePreset = new UWIntSettingDef(nameof(UWUserData.InterfacePreset), UWSettingKind.Choice, d => d.InterfacePreset, (d, v) => d.InterfacePreset = v)
        {
            Normalize = UWSettingNormalize.UnsetIsComputed,
            Unset = NotChosen,
            WhenUnset = d => string.IsNullOrEmpty(d.ModernLayout) && !d.MinimapHidden ? 0 : 1
        };

        /// <summary>The game the layout's entries and the preset belong to (UWGame, 0 the first's), and the other game's as
        /// JSON (UWUserSettings.UseLayoutOf, UW2 plan part U4e step 3). Kept by the swap, shown nowhere.</summary>
        public static readonly UWIntSettingDef LayoutGame = Int(nameof(UWUserData.LayoutGame), UWSettingKind.Int, d => d.LayoutGame, (d, v) => d.LayoutGame = v);

        public static readonly UWTextSettingDef OtherGameLayout = Text(nameof(UWUserData.OtherGameLayout), d => d.OtherGameLayout, (d, v) => d.OtherGameLayout = v, UWSettingNormalize.None);

        public static readonly UWBoolSettingDef ClassicWide4By3 = Bool(nameof(UWUserData.ClassicWide4By3), d => d.ClassicWide4By3, (d, v) => d.ClassicWide4By3 = v);

        public static readonly UWBoolSettingDef MinimapHidden = Bool(nameof(UWUserData.MinimapHidden), d => d.MinimapHidden, (d, v) => d.MinimapHidden = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ActionBarHidden = Bool(nameof(UWUserData.ActionBarHidden), d => d.ActionBarHidden, (d, v) => d.ActionBarHidden = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernCompass = Bool(nameof(UWUserData.ModernCompass), d => d.ModernCompass, (d, v) => d.ModernCompass = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernCompassDisc = Bool(nameof(UWUserData.ModernCompassDisc), d => d.ModernCompassDisc, (d, v) => d.ModernCompassDisc = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernCompassOutline = Bool(nameof(UWUserData.ModernCompassOutline), d => d.ModernCompassOutline, (d, v) => d.ModernCompassOutline = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernScroll = Bool(nameof(UWUserData.ModernScroll), d => d.ModernScroll, (d, v) => d.ModernScroll = v, UWSettingStore.Layout);

        /// <summary>The parts' generated backs, an opaque string of UWModernBacks'.</summary>
        public static readonly UWTextSettingDef ModernBacks = Text(nameof(UWUserData.ModernBacks), d => d.ModernBacks, (d, v) => d.ModernBacks = v, UWSettingNormalize.None, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernScrollLines = Int(nameof(UWUserData.ModernScrollLines), UWSettingKind.Int, d => d.ModernScrollLines, (d, v) => d.ModernScrollLines = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernScrollWidth = Int(nameof(UWUserData.ModernScrollWidth), UWSettingKind.Int, d => d.ModernScrollWidth, (d, v) => d.ModernScrollWidth = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernMessageLines = Int(nameof(UWUserData.ModernMessageLines), UWSettingKind.Int, d => d.ModernMessageLines, (d, v) => d.ModernMessageLines = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernMessageFade = Int(nameof(UWUserData.ModernMessageFade), UWSettingKind.Int, d => d.ModernMessageFade, (d, v) => d.ModernMessageFade = v, UWSettingStore.Layout);

        // NOT PART OF THE LAYOUT: set in the Interface window for every preset, not in the
        // layout editor, so a layout neither brings nor restores it. The key stays, so a saved value stays.
        public static readonly UWIntSettingDef InterfaceFont = Int(nameof(UWUserData.InterfaceFont), UWSettingKind.Choice, d => d.InterfaceFont, (d, v) => d.InterfaceFont = v);

        public static readonly UWBoolSettingDef ModernGemApart = Bool(nameof(UWUserData.ModernGemApart), d => d.ModernGemApart, (d, v) => d.ModernGemApart = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernStoneShelf = Bool(nameof(UWUserData.ModernStoneShelf), d => d.ModernStoneShelf, (d, v) => d.ModernStoneShelf = v, UWSettingStore.Layout);

        public static readonly UWIntSettingDef ModernStoneShelfWidth = Int(nameof(UWUserData.ModernStoneShelfWidth), UWSettingKind.Int, d => d.ModernStoneShelfWidth, (d, v) => d.ModernStoneShelfWidth = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernFlasksApart = Bool(nameof(UWUserData.ModernFlasksApart), d => d.ModernFlasksApart, (d, v) => d.ModernFlasksApart = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernRuneHollow = Bool(nameof(UWUserData.ModernRuneHollow), d => d.ModernRuneHollow, (d, v) => d.ModernRuneHollow = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernRuneHollowOutline = Bool(nameof(UWUserData.ModernRuneHollowOutline), d => d.ModernRuneHollowOutline, (d, v) => d.ModernRuneHollowOutline = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernSpellHollow = Bool(nameof(UWUserData.ModernSpellHollow), d => d.ModernSpellHollow, (d, v) => d.ModernSpellHollow = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernRuneTablet = Bool(nameof(UWUserData.ModernRuneTablet), d => d.ModernRuneTablet, (d, v) => d.ModernRuneTablet = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernStatsPanel = Bool(nameof(UWUserData.ModernStatsPanel), d => d.ModernStatsPanel, (d, v) => d.ModernStatsPanel = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernCharacterPage = Bool(nameof(UWUserData.ModernCharacterPage), d => d.ModernCharacterPage, (d, v) => d.ModernCharacterPage = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernConversationOriginal = Bool(nameof(UWUserData.ModernConversationOriginal), d => d.ModernConversationOriginal, (d, v) => d.ModernConversationOriginal = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernConversationNoOutline = Bool(nameof(UWUserData.ModernConversationNoOutline), d => d.ModernConversationNoOutline, (d, v) => d.ModernConversationNoOutline = v, UWSettingStore.Layout);

        public static readonly UWBoolSettingDef ModernPointerHold = Bool(nameof(UWUserData.ModernPointerHold), d => d.ModernPointerHold, (d, v) => d.ModernPointerHold = v);

        /// <summary>0.05 to 2; 0 or below (no value written yet) reads as 1.</summary>
        public static readonly UWFloatSettingDef MouseLookSpeed = new UWFloatSettingDef(nameof(UWUserData.MouseLookSpeed), d => d.MouseLookSpeed, (d, v) => d.MouseLookSpeed = v)
        {
            Normalize = UWSettingNormalize.NotPositiveIsFallback,
            Min = MinMouseLookSpeed,
            Max = MaxMouseLookSpeed,
            Fallback = 1f,
            Step = MouseLookSpeedStep
        };

        public static readonly UWBoolSettingDef MouseInvertY = Bool(nameof(UWUserData.MouseInvertY), d => d.MouseInvertY, (d, v) => d.MouseInvertY = v);

        public static readonly UWBoolSettingDef AutoKey = Bool(nameof(UWUserData.AutoKey), d => d.AutoKey, (d, v) => d.AutoKey = v);

        public static readonly UWBoolSettingDef ShowWardRunes = Bool(nameof(UWUserData.ShowWardRunes), d => d.ShowWardRunes, (d, v) => d.ShowWardRunes = v);

        public static readonly UWBoolSettingDef FreeOpensCharacter = Bool(nameof(UWUserData.FreeOpensCharacter), d => d.FreeOpensCharacter, (d, v) => d.FreeOpensCharacter = v);

        public static readonly UWBoolSettingDef FreeOpensRunes = Bool(nameof(UWUserData.FreeOpensRunes), d => d.FreeOpensRunes, (d, v) => d.FreeOpensRunes = v);

        public static readonly UWBoolSettingDef FreeOpensBags = Bool(nameof(UWUserData.FreeOpensBags), d => d.FreeOpensBags, (d, v) => d.FreeOpensBags = v);

        public static readonly UWBoolSettingDef WalkSlowToggle = Bool(nameof(UWUserData.WalkSlowToggle), d => d.WalkSlowToggle, (d, v) => d.WalkSlowToggle = v);

        public static readonly UWBoolSettingDef DebugKeys = Bool(nameof(UWUserData.DebugKeys), d => d.DebugKeys, (d, v) => d.DebugKeys = v);

        /// <summary>UWGamepad.ButtonStyleEnum as a number: Xbox, PlayStation, Nintendo, Steam Deck.</summary>
        public static readonly UWIntSettingDef GamepadButtonStyle = Int(nameof(UWUserData.GamepadButtonStyle), UWSettingKind.Choice, d => d.GamepadButtonStyle, (d, v) => d.GamepadButtonStyle = v);

        /// <summary>0.25 to 2; 0 or below reads as 1.</summary>
        public static readonly UWFloatSettingDef StickLookSpeed = new UWFloatSettingDef(nameof(UWUserData.StickLookSpeed), d => d.StickLookSpeed, (d, v) => d.StickLookSpeed = v)
        {
            Normalize = UWSettingNormalize.NotPositiveIsFallback,
            Min = MinStickLookSpeed,
            Max = MaxStickLookSpeed,
            Fallback = 1f,
            Step = MouseLookSpeedStep
        };

        public static readonly UWBoolSettingDef GamepadSwapSticks = Bool(nameof(UWUserData.GamepadSwapSticks), d => d.GamepadSwapSticks, (d, v) => d.GamepadSwapSticks = v);

        public static readonly UWBoolSettingDef StickInvertY = Bool(nameof(UWUserData.StickInvertY), d => d.StickInvertY, (d, v) => d.StickInvertY = v);

        public static readonly UWFloatSettingDef LeftStickDeadzone = Clamped(nameof(UWUserData.LeftStickDeadzone), d => d.LeftStickDeadzone, (d, v) => d.LeftStickDeadzone = v, 0f, MaxStickDeadzone, StickDeadzoneStep);

        public static readonly UWBoolSettingDef GamepadButtonHints = Bool(nameof(UWUserData.GamepadButtonHints), d => d.GamepadButtonHints, (d, v) => d.GamepadButtonHints = v);

        public static readonly UWFloatSettingDef RightStickDeadzone = Clamped(nameof(UWUserData.RightStickDeadzone), d => d.RightStickDeadzone, (d, v) => d.RightStickDeadzone = v, 0f, MaxStickDeadzone, StickDeadzoneStep);

        public static readonly UWBoolSettingDef ModernPanelPinned = Bool(nameof(UWUserData.ModernPanelPinned), d => d.ModernPanelPinned, (d, v) => d.ModernPanelPinned = v);

        public static readonly UWBoolSettingDef ModernRunesPinned = Bool(nameof(UWUserData.ModernRunesPinned), d => d.ModernRunesPinned, (d, v) => d.ModernRunesPinned = v);

        /// <summary>UWControlScheme.SchemeEnum as a number; -1 = not chosen yet, the scene's
        /// default (UWControlScheme decides), read as it is.</summary>
        public static readonly UWIntSettingDef ControlScheme = new UWIntSettingDef(nameof(UWUserData.ControlScheme), UWSettingKind.Choice, d => d.ControlScheme, (d, v) => d.ControlScheme = v)
        {
            Unset = NotChosen
        };

        /// <summary>UWEasyMovement's repeat, 0.1 to 0.5 s; 0 or below (an older build's file) reads
        /// as the default.</summary>
        public static readonly UWFloatSettingDef EasyMovementInterval = new UWFloatSettingDef(nameof(UWUserData.EasyMovementInterval), d => d.EasyMovementInterval, (d, v) => d.EasyMovementInterval = v)
        {
            Normalize = UWSettingNormalize.NotPositiveIsFallback,
            Min = UWEasyMovement.MinRepeatSeconds,
            Max = UWEasyMovement.MaxRepeatSeconds,
            Fallback = UWEasyMovement.DefaultRepeatSeconds,
            Step = UWEasyMovement.RepeatStepSeconds
        };

        public static readonly UWBoolSettingDef ShowOpeningSequence = Bool(nameof(UWUserData.ShowOpeningSequence), d => d.ShowOpeningSequence, (d, v) => d.ShowOpeningSequence = v);

        /// <summary>Subtitles while a cutscene's recording speaks: Auto, Off or On (UWCutsceneSubtitlesEnum); an
        /// unknown one reads Auto.</summary>
        public static readonly UWIntSettingDef CutsceneSubtitles = new UWIntSettingDef(nameof(UWUserData.CutsceneSubtitles), UWSettingKind.Choice,
            d => d.CutsceneSubtitles, (d, v) => d.CutsceneSubtitles = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = (int)UWCutsceneSubtitlesEnum.On,
            Fallback = (int)UWCutsceneSubtitlesEnum.Auto
        };

        public static readonly UWBoolSettingDef RunInBackground = Bool(nameof(UWUserData.RunInBackground), d => d.RunInBackground, (d, v) => d.RunInBackground = v);

        public static readonly UWBoolSettingDef CheckForUpdates = Bool(nameof(UWUserData.CheckForUpdates), d => d.CheckForUpdates, (d, v) => d.CheckForUpdates = v);

        /// <summary>Retired (the classic screen is always 4:3); kept for the file only.</summary>
        public static readonly UWBoolSettingDef DisplayAs4By3 = Bool(nameof(UWUserData.DisplayAs4By3), d => d.DisplayAs4By3, (d, v) => d.DisplayAs4By3 = v);

        public static readonly UWBoolSettingDef ClassicWidescreen = Bool(nameof(UWUserData.ClassicWidescreen), d => d.ClassicWidescreen, (d, v) => d.ClassicWidescreen = v);

        /// <summary>Degrees, 0 = each scheme's own; UWViewAngle keeps the limits.</summary>
        public static readonly UWFloatSettingDef ViewAngle = Float(nameof(UWUserData.ViewAngle), d => d.ViewAngle, (d, v) => d.ViewAngle = v);

        /// <summary>The 3D view's gamma, 1 = as drawn; UWViewGammaCurve keeps the limits.</summary>
        public static readonly UWFloatSettingDef ViewGamma = Float(nameof(UWUserData.ViewGamma), d => d.ViewGamma, (d, v) => d.ViewGamma = v);

        public static readonly UWBoolSettingDef OriginalWorldResolution = Bool(nameof(UWUserData.OriginalWorldResolution), d => d.OriginalWorldResolution, (d, v) => d.OriginalWorldResolution = v);

        /// <summary>Retired (TextureLook took their place); kept for the file only.</summary>
        public static readonly UWBoolSettingDef XbrTextures = Bool(nameof(UWUserData.XbrTextures), d => d.XbrTextures, (d, v) => d.XbrTextures = v);

        public static readonly UWBoolSettingDef XbrSprites = Bool(nameof(UWUserData.XbrSprites), d => d.XbrSprites, (d, v) => d.XbrSprites = v);

        /// <summary>The textures' look in Remastered (UWTextureLookEnum); -1 = not chosen yet, which reads xBR where one of the
        /// two retired xBR switches was on, else Pixels.</summary>
        public static readonly UWIntSettingDef TextureLook = new UWIntSettingDef(nameof(UWUserData.TextureLook), UWSettingKind.Choice,
            d => d.TextureLook, (d, v) => d.TextureLook = v)
        {
            Normalize = UWSettingNormalize.UnsetIsComputed,
            Unset = NotChosen,
            WhenUnset = d => UWTextureLook.FromXbrSwitches(d.XbrTextures, d.XbrSprites)
        };

        /// <summary>1 to 4; UWWorldResolution.Factor keeps the limits.</summary>
        public static readonly UWIntSettingDef OriginalWorldResolutionFactor = Int(nameof(UWUserData.OriginalWorldResolutionFactor), UWSettingKind.Int, d => d.OriginalWorldResolutionFactor, (d, v) => d.OriginalWorldResolutionFactor = v);

        /// <summary>The palette renderer's effects (UWPaletteEffects keeps their maxima).</summary>
        public static readonly UWFloatSettingDef PaletteAmbientOcclusion = Float(nameof(UWUserData.PaletteAmbientOcclusion), d => d.PaletteAmbientOcclusion, (d, v) => d.PaletteAmbientOcclusion = v);

        public static readonly UWBoolSettingDef PaletteLightSources = Bool(nameof(UWUserData.PaletteLightSources), d => d.PaletteLightSources, (d, v) => d.PaletteLightSources = v);

        public static readonly UWBoolSettingDef PaletteGlow = Bool(nameof(UWUserData.PaletteGlow), d => d.PaletteGlow, (d, v) => d.PaletteGlow = v);

        public static readonly UWFloatSettingDef PaletteGrime = Float(nameof(UWUserData.PaletteGrime), d => d.PaletteGrime, (d, v) => d.PaletteGrime = v);

        /// <summary>UWGrimeTint.ToneEnum as a number: none, dirt, moss, soot.</summary>
        public static readonly UWFloatSettingDef AmbientLight = Float(nameof(UWUserData.AmbientLight), d => d.AmbientLight, (d, v) => d.AmbientLight = v);

        /// <summary>0 to 1; more than 100 % does not look good.</summary>
        public static readonly UWFloatSettingDef IceRelief = new UWFloatSettingDef(nameof(UWUserData.IceRelief), d => d.IceRelief, (d, v) => d.IceRelief = v)
        {
            Normalize = UWSettingNormalize.Clamp,
            Min = 0f,
            Max = 1f
        };

        public static readonly UWIntSettingDef LightTone = Int(nameof(UWUserData.LightTone), UWSettingKind.Choice, d => d.LightTone, (d, v) => d.LightTone = v);

        public static readonly UWIntSettingDef PaletteGrimeTone = Int(nameof(UWUserData.PaletteGrimeTone), UWSettingKind.Choice, d => d.PaletteGrimeTone, (d, v) => d.PaletteGrimeTone = v);

        public static readonly UWFloatSettingDef PaletteGroundShadows = Float(nameof(UWUserData.PaletteGroundShadows), d => d.PaletteGroundShadows, (d, v) => d.PaletteGroundShadows = v);

        public static readonly UWFloatSettingDef PaletteCavity = Float(nameof(UWUserData.PaletteCavity), d => d.PaletteCavity, (d, v) => d.PaletteCavity = v);

        public static readonly UWFloatSettingDef PaletteDepth = Float(nameof(UWUserData.PaletteDepth), d => d.PaletteDepth, (d, v) => d.PaletteDepth = v);

        /// <summary>Pixels of the picture, 0 = the original's pixel; UWPaletteEffects keeps the maximum.</summary>
        public static readonly UWFloatSettingDef PaletteDitherCell = Float(nameof(UWUserData.PaletteDitherCell), d => d.PaletteDitherCell, (d, v) => d.PaletteDitherCell = v);

        /// <summary>UWDisplayMode.ModeEnum as a number; -1 = not chosen yet (a build then starts
        /// borderless at the desktop's size - UWDisplayMode decides), read as it is.</summary>
        public static readonly UWIntSettingDef DisplayMode = new UWIntSettingDef(nameof(UWUserData.DisplayMode), UWSettingKind.Choice, d => d.DisplayMode, (d, v) => d.DisplayMode = v)
        {
            Unset = NotChosen
        };

        public static readonly UWIntSettingDef ResolutionWidth = Int(nameof(UWUserData.ResolutionWidth), UWSettingKind.Int, d => d.ResolutionWidth, (d, v) => d.ResolutionWidth = v);

        public static readonly UWIntSettingDef ResolutionHeight = Int(nameof(UWUserData.ResolutionHeight), UWSettingKind.Int, d => d.ResolutionHeight, (d, v) => d.ResolutionHeight = v);

        /// <summary>Vertical sync (UWFrameRateRules), on by default.</summary>
        public static readonly UWBoolSettingDef VSync = Bool(nameof(UWUserData.VSync), d => d.VSync, (d, v) => d.VSync = v);

        /// <summary>The frame limit without vertical sync; a value not offered reads as the default.</summary>
        public static readonly UWIntSettingDef FrameRateLimit = new UWIntSettingDef(nameof(UWUserData.FrameRateLimit), UWSettingKind.Choice,
            d => d.FrameRateLimit, (d, v) => d.FrameRateLimit = v)
        {
            Normalize = UWSettingNormalize.OneOfOrFallback,
            Choices = UWFrameRateRules.Limits,
            Fallback = UWFrameRateRules.DefaultLimit
        };

        /// <summary>UWHeadBobRules.ModeEnum as a number; an unknown one reads as Original.</summary>
        public static readonly UWIntSettingDef HeadBobMode = Mode(nameof(UWUserData.HeadBobMode), d => d.HeadBobMode, (d, v) => d.HeadBobMode = v);

        public static readonly UWFloatSettingDef HeadBobStrength = Strength(nameof(UWUserData.HeadBobStrength), d => d.HeadBobStrength, (d, v) => d.HeadBobStrength = v);

        public static readonly UWIntSettingDef WeaponJitterMode = Mode(nameof(UWUserData.WeaponJitterMode), d => d.WeaponJitterMode, (d, v) => d.WeaponJitterMode = v);

        public static readonly UWFloatSettingDef WeaponJitterStrength = Strength(nameof(UWUserData.WeaponJitterStrength), d => d.WeaponJitterStrength, (d, v) => d.WeaponJitterStrength = v);

        public static readonly UWIntSettingDef SwimViewMode = Mode(nameof(UWUserData.SwimViewMode), d => d.SwimViewMode, (d, v) => d.SwimViewMode = v);

        public static readonly UWFloatSettingDef SwimViewStrength = Strength(nameof(UWUserData.SwimViewStrength), d => d.SwimViewStrength, (d, v) => d.SwimViewStrength = v);

        /// <summary>The motion modes: Original, Smooth, Modern.</summary>
        public const int MotionOriginal = 0;

        public const int MotionSmooth = 1;

        public const int MotionModern = 2;

        /// <summary>Original (0), Smooth (1) or Modern (2); another number reads as Smooth, as any
        /// non-zero did while it was a switch.</summary>
        public static readonly UWIntSettingDef MotionSmoothing = new UWIntSettingDef(nameof(UWUserData.MotionSmoothing), UWSettingKind.Choice,
            d => d.MotionSmoothing, (d, v) => d.MotionSmoothing = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = MotionOriginal,
            Max = MotionModern,
            Fallback = MotionSmooth
        };

        /// <summary>Stepped (1, anything but 0) or even (0).</summary>
        public static readonly UWIntSettingDef MotionViewStepped = Switch(nameof(UWUserData.MotionViewStepped), d => d.MotionViewStepped, (d, v) => d.MotionViewStepped = v);

        public static readonly UWIntSettingDef OriginalFrameTicks = Ticks(nameof(UWUserData.OriginalFrameTicks), d => d.OriginalFrameTicks, (d, v) => d.OriginalFrameTicks = v, OriginalFrameChoices);

        public static readonly UWIntSettingDef SmoothRampTicks = Ticks(nameof(UWUserData.SmoothRampTicks), d => d.SmoothRampTicks, (d, v) => d.SmoothRampTicks = v, SmoothRampChoices);

        public static readonly UWIntSettingDef ModernRampTicks = Ticks(nameof(UWUserData.ModernRampTicks), d => d.ModernRampTicks, (d, v) => d.ModernRampTicks = v, SmoothRampChoices);

        public static readonly UWBoolSettingDef MusicEnabled = Bool(nameof(UWUserData.MusicEnabled), d => d.MusicEnabled, (d, v) => d.MusicEnabled = v);

        public static readonly UWFloatSettingDef MusicVolume = Clamped(nameof(UWUserData.MusicVolume), d => d.MusicVolume, (d, v) => d.MusicVolume = v, 0f, 1f, VolumeStep);

        public static readonly UWBoolSettingDef SoundEnabled = Bool(nameof(UWUserData.SoundEnabled), d => d.SoundEnabled, (d, v) => d.SoundEnabled = v);

        public static readonly UWFloatSettingDef SoundVolume = Clamped(nameof(UWUserData.SoundVolume), d => d.SoundVolume, (d, v) => d.SoundVolume = v, 0f, 1f, VolumeStep);

        /// <summary>UWMusicDeviceId as a number, read and written within the three devices.</summary>
        public static readonly UWIntSettingDef MusicDevice = new UWIntSettingDef(nameof(UWUserData.MusicDevice), UWSettingKind.Choice, d => d.MusicDevice, (d, v) => d.MusicDevice = v)
        {
            Normalize = UWSettingNormalize.Clamp,
            Min = 0,
            Max = MaxMusicDevice
        };

        public static readonly UWTextSettingDef Mt32RomPath = Text(nameof(UWUserData.Mt32RomPath), d => d.Mt32RomPath, (d, v) => d.Mt32RomPath = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        public static readonly UWBoolSettingDef MusicRecordings = Bool(nameof(UWUserData.MusicRecordings), d => d.MusicRecordings, (d, v) => d.MusicRecordings = v);

        /// <summary>The debug panel's folded sections, UWDebugFolds' text.</summary>
        public static readonly UWTextSettingDef DebugFolded = Text(nameof(UWUserData.DebugFolded), d => d.DebugFolded, (d, v) => d.DebugFolded = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>0.25 to 4 in steps of five per cent; 0 or below reads as 1, and a file without the key reads 1 as well,
        /// the field's own value.</summary>
        public static readonly UWFloatSettingDef PointerSpeed = new UWFloatSettingDef(nameof(UWUserData.PointerSpeed), d => d.PointerSpeed, (d, v) => d.PointerSpeed = v)
        {
            Normalize = UWSettingNormalize.NotPositiveIsFallback,
            Min = MinPointerSpeed,
            Max = MaxPointerSpeed,
            Fallback = 1f,
            Step = MouseLookSpeedStep
        };

        /// <summary>The windows' theme: Plain or Stone; one the table does not know (a later build's) reads Stone, the
        /// default, as does a file without the key.</summary>
        public static readonly UWIntSettingDef WindowTheme = new UWIntSettingDef(nameof(UWUserData.WindowTheme), UWSettingKind.Choice, d => d.WindowTheme, (d, v) => d.WindowTheme = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = MaxWindowTheme,
            Fallback = (int)UWWindowThemeEnum.Stone
        };

        /// <summary>The Stone theme's ground: Gradient or Clouds; an unknown one reads Gradient.</summary>
        public static readonly UWIntSettingDef WindowBackground = new UWIntSettingDef(nameof(UWUserData.WindowBackground), UWSettingKind.Choice, d => d.WindowBackground, (d, v) => d.WindowBackground = v)
        {
            Normalize = UWSettingNormalize.InRangeOrFallback,
            Min = 0,
            Max = MaxWindowBackground,
            Fallback = (int)UWWindowBackgroundEnum.Gradient
        };

        /// <summary>The language code chosen in the Game window, empty for English; whether its files exist is UWLanguage's
        /// question, at startup.</summary>
        public static readonly UWTextSettingDef Language = Text(nameof(UWUserData.Language), d => d.Language, (d, v) => d.Language = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>The game chosen in the Game window, empty for the first; whether the installation holds it is
        /// UWGameStart.SwitchGame's question, at startup.</summary>
        public static readonly UWTextSettingDef Game = Text(nameof(UWUserData.Game), d => d.Game, (d, v) => d.Game = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>The save games' folder in a GOG installation: empty automatic, "CloudSaves" or
        /// "Installation" (UWGogInstall.SaveFolderModeEnum).</summary>
        public static readonly UWTextSettingDef SaveFolder = Text(nameof(UWUserData.SaveFolder), d => d.SaveFolder, (d, v) => d.SaveFolder = v ?? string.Empty, UWSettingNormalize.NullIsEmpty);

        /// <summary>Every setting, in the order of UWUserData's fields - the order of the file.</summary>
        public static readonly UWSettingDef[] All =
        {
            GogInstallPath, KeyBindings, ColourMode, ColourStrength, ColourBrightness, ColourContrast, MarkPoison, ManualAttributes,
            FixOriginalBugs, RemoveExploits, KnowledgeShowAll, QuestLog, LizardWords, ModernFont, ModernFontLanguage, SkillRaises, IceGrip, PassPeaceful, PassPeacefulUw1, CombatLog, CombatLogFilter, CombatLogWindow, CombatLogOpacity, CombatLogSettingsOpen, HelpOpen, HelpTab, CluebookConfirmed, HelpMapSpan, MinimapZoom, MinimapTurns, ModernUiPercent, ConversationTextPercent, ModernLayout,
            InterfacePreset, LayoutGame, OtherGameLayout, ClassicWide4By3, MinimapHidden, ActionBarHidden, ModernCompass, ModernCompassDisc, ModernCompassOutline, ModernScroll,
            ModernBacks, ModernScrollLines, ModernScrollWidth, ModernMessageLines, ModernMessageFade, InterfaceFont, ModernGemApart, ModernStoneShelf, ModernStoneShelfWidth,
            ModernFlasksApart, ModernRuneHollow, ModernRuneHollowOutline, ModernSpellHollow, ModernRuneTablet, ModernStatsPanel, ModernCharacterPage,
            ModernConversationOriginal, ModernConversationNoOutline, ModernPointerHold, MouseLookSpeed, MouseInvertY, WalkSlowToggle, AutoKey, ShowWardRunes, FreeOpensCharacter, FreeOpensRunes, FreeOpensBags, DebugKeys,
            GamepadButtonStyle, StickLookSpeed, GamepadSwapSticks, StickInvertY, LeftStickDeadzone, GamepadButtonHints,
            RightStickDeadzone, ModernPanelPinned, ModernRunesPinned, ControlScheme, EasyMovementInterval, ShowOpeningSequence,
            CutsceneSubtitles, RunInBackground, CheckForUpdates, DisplayAs4By3, ClassicWidescreen, ViewAngle, ViewGamma, OriginalWorldResolution, XbrTextures, XbrSprites, TextureLook, OriginalWorldResolutionFactor,
            PaletteAmbientOcclusion, PaletteLightSources, PaletteGlow, PaletteGrime, PaletteGrimeTone, AmbientLight, IceRelief, LightTone, PaletteGroundShadows,
            PaletteCavity, PaletteDepth, PaletteDitherCell, DisplayMode, ResolutionWidth, ResolutionHeight, VSync, FrameRateLimit, HeadBobMode, HeadBobStrength,
            WeaponJitterMode, WeaponJitterStrength, SwimViewMode, SwimViewStrength, MotionSmoothing, MotionViewStepped,
            OriginalFrameTicks, SmoothRampTicks, ModernRampTicks, MusicEnabled, MusicVolume, SoundEnabled, SoundVolume, MusicDevice, Mt32RomPath, MusicRecordings,
            DebugFolded, PointerSpeed, WindowTheme, WindowBackground, Language, Game, SaveFolder, GogInstallPathUw2, FoundInstallPath
        };

        /// <summary>The settings of one store, in the file's order (the layout editor's snapshot
        /// takes Layout).</summary>
        public static UWSettingDef[] InStore(UWSettingStore store)
        {
            List<UWSettingDef> found = new List<UWSettingDef>();

            foreach (UWSettingDef def in All)
            {
                if (def.Store == store)
                    found.Add(def);
            }

            return found.ToArray();
        }

        /// <summary>The setting of that key, or null.</summary>
        public static UWSettingDef? Find(string key)
        {
            foreach (UWSettingDef def in All)
            {
                if (def.Key == key)
                    return def;
            }

            return null;
        }

        private static UWBoolSettingDef Bool(string key, Func<UWUserData, bool> get, Action<UWUserData, bool> set,
            UWSettingStore store = UWSettingStore.User)
        {
            return new UWBoolSettingDef(key, get, set) { Store = store };
        }

        private static UWIntSettingDef Int(string key, UWSettingKind kind, Func<UWUserData, int> get, Action<UWUserData, int> set,
            UWSettingStore store = UWSettingStore.User)
        {
            return new UWIntSettingDef(key, kind, get, set) { Store = store };
        }

        private static UWFloatSettingDef Float(string key, Func<UWUserData, float> get, Action<UWUserData, float> set)
        {
            return new UWFloatSettingDef(key, get, set);
        }

        private static UWFloatSettingDef Clamped(string key, Func<UWUserData, float> get, Action<UWUserData, float> set,
            float min, float max, float step)
        {
            return new UWFloatSettingDef(key, get, set)
            {
                Normalize = UWSettingNormalize.Clamp,
                Min = min,
                Max = max,
                Step = step
            };
        }

        private static UWTextSettingDef Text(string key, Func<UWUserData, string?> get, Action<UWUserData, string?> set,
            UWSettingNormalize normalize, UWSettingStore store = UWSettingStore.User)
        {
            return new UWTextSettingDef(key, get, set) { Normalize = normalize, Store = store };
        }

        /// <summary>One of the three Off/Original/Smooth switches (UWHeadBobRules.ModeEnum).</summary>
        private static UWIntSettingDef Mode(string key, Func<UWUserData, int> get, Action<UWUserData, int> set)
        {
            return new UWIntSettingDef(key, UWSettingKind.Choice, get, set)
            {
                Normalize = UWSettingNormalize.InRangeOrFallback,
                Min = 0,
                Max = (int)UWHeadBobRules.ModeEnum.Smooth,
                Fallback = (int)UWHeadBobRules.ModeEnum.Original
            };
        }

        /// <summary>The Smooth strength beside a mode, 0.1 to 1 of the original's.</summary>
        private static UWFloatSettingDef Strength(string key, Func<UWUserData, float> get, Action<UWUserData, float> set)
        {
            return Clamped(key, get, set, MinHeadBobStrength, 1f, HeadBobStrengthStep);
        }

        /// <summary>A switch the file keeps as 0 or 1.</summary>
        private static UWIntSettingDef Switch(string key, Func<UWUserData, int> get, Action<UWUserData, int> set)
        {
            return new UWIntSettingDef(key, UWSettingKind.Bool, get, set) { Normalize = UWSettingNormalize.NonZeroIsOn };
        }

        /// <summary>A length in PIT ticks, one of the choices.</summary>
        private static UWIntSettingDef Ticks(string key, Func<UWUserData, int> get, Action<UWUserData, int> set, int[] choices)
        {
            return new UWIntSettingDef(key, UWSettingKind.Choice, get, set)
            {
                Normalize = UWSettingNormalize.OneOfOrFallback,
                Choices = choices,
                Fallback = TicksFallback
            };
        }
    }
}
