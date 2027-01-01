#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.Presentation;
using Defs = UWDataImport.UWData.UWUserSettingsTable;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ENGINE'S SIDE OF THE PLAYER'S SETTINGS: the file they are kept in, and what a changed setting does at once.
    /// Without a port (a check, a tool) the settings start from their defaults and nothing is kept.
    /// </summary>
    public interface IUWUserSettingsPort
    {
        /// <summary>The settings from the file; null where there is none or it cannot be read.</summary>
        UWUserData? Load();

        /// <summary>Writes the settings to the file.</summary>
        void Save(UWUserData data);

        /// <summary>Settings as text, as the file holds them, on one line (the other game's layout).</summary>
        string ToText(UWUserData data);

        /// <summary>Settings from such a text; null where it cannot be read.</summary>
        UWUserData? FromText(string text);

        /// <summary>A path the player chose, as the file keeps it.</summary>
        string? StorePath(string? path);

        /// <summary>A path of the file, as the disk knows it.</summary>
        string? ResolvePath(string? path);

        /// <summary>A setting was changed: what shows or acts on it at once follows (the frame rate, the windows' theme,
        /// the key bindings).</summary>
        void Changed(UWUserSettings settings, UWSettingDef setting);

        /// <summary>All settings were replaced (UWUserSettings.UseDefaultsKeepingPlaces).</summary>
        void Replaced(UWUserSettings settings);
    }

    /// <summary>
    /// WHAT THE PLAYER SETS UP, kept in settings.json: one property for each entry of UWUserSettingsTable, which says how
    /// a stored value reads - the clamps, the legacy quirks of older files, "not chosen yet". The data is UWUserData, the file
    /// format itself; the file is the port's (IUWUserSettingsPort).
    ///
    /// ONE FOR THE PROGRAM, made at its start and handed on with the scene's objects; the file is read when the first setting
    /// is asked for. Its choices that change a rule are the program run's (IUWChoicesPort).
    ///
    /// Most properties only read and write. With an effect of their own: the installations' paths save at once,
    /// RunInBackground, VSync, FrameRateLimit and the windows' theme apply at once (the port's Changed).
    /// </summary>
    public sealed class UWUserSettings : IUWChoicesPort
    {
        private readonly IUWUserSettingsPort? _port;

        private UWUserData? _data;

        /// <summary>The settings over a file (the port), or over given data (a check).</summary>
        public UWUserSettings(IUWUserSettingsPort? port = null, UWUserData? data = null)
        {
            _port = port;
            _data = data;
        }

        /// <summary>The settings themselves, for the rows that read and write them through the table
        /// (UWSetupPageDrawer, the layout editor's inspector).</summary>
        public UWUserData Data => _data ??= _port?.Load() ?? new UWUserData();

        /// <summary>A setting was changed, by its property here or by a row through the table: its effect follows.</summary>
        public void Changed(UWSettingDef setting)
        {
            _port?.Changed(this, setting);
        }

        private string? Resolved(string? path)
        {
            return _port != null ? _port.ResolvePath(path) : path;
        }

        private string? Stored(string? path)
        {
            return _port != null ? _port.StorePath(path) : path;
        }

        /// <summary>Walking through peaceful people in a game: a switch each.</summary>
        public bool PassesPeaceful(UWGame game)
        {
            return Defs.PassPeacefulOf[game].Read(Data);
        }

        // THE PATHS THE PLAYER CHOSE are kept relative to the program while portable and on its drive, so a
        // stick with the game on it may change its letter (the port's StorePath / ResolvePath).
        public string? GogInstallPath
        {
            get { return Resolved(Defs.GogInstallPath.Read(Data)); }
            set
            {
                Defs.GogInstallPath.Write(Data, Stored(value));
                Save();
            }
        }

        public string? GogInstallPathUw2
        {
            get { return Resolved(Defs.GogInstallPathUw2.Read(Data)); }
            set
            {
                Defs.GogInstallPathUw2.Write(Data, Stored(value));
                Save();
            }
        }

        /// <summary>The folder chosen for a game alone; null for the first game, which has the installation folder itself.</summary>
        public string? OwnInstallPath(UWGame game)
        {
            return Defs.OwnInstallPathOf.TryGetValue(game, out UWTextSettingDef? own) ? Resolved(own.Read(Data)) : null;
        }

        /// <summary>The installation folder the common folders' search found last (UWInstallation, issue 49 follow-up):
        /// not the player's choice, only where the next start looks first.</summary>
        public string? FoundInstallPath
        {
            get { return Resolved(Defs.FoundInstallPath.Read(Data)); }
            set
            {
                Defs.FoundInstallPath.Write(Data, Stored(value));
                Save();
            }
        }

        public List<string> KeyBindings => Defs.KeyBindings.Read(Data) ?? new List<string>();

        public int ColourMode { get => Defs.ColourMode.Read(Data); set => Defs.ColourMode.Write(Data, value); }

        public float ColourStrength { get => Defs.ColourStrength.Read(Data); set => Defs.ColourStrength.Write(Data, value); }

        public float ColourBrightness { get => Defs.ColourBrightness.Read(Data); set => Defs.ColourBrightness.Write(Data, value); }

        public float ColourContrast { get => Defs.ColourContrast.Read(Data); set => Defs.ColourContrast.Write(Data, value); }

        public bool MarkPoison { get => Defs.MarkPoison.Read(Data); set => Defs.MarkPoison.Write(Data, value); }

        public bool ManualAttributes { get => Defs.ManualAttributes.Read(Data); set => Defs.ManualAttributes.Write(Data, value); }

        public bool FixOriginalBugs { get => Defs.FixOriginalBugs.Read(Data); set => Defs.FixOriginalBugs.Write(Data, value); }

        public bool RemoveExploits { get => Defs.RemoveExploits.Read(Data); set => Defs.RemoveExploits.Write(Data, value); }

        /// <summary>The help's quest log (UWUserData.QuestLog).</summary>
        public bool QuestLog { get => Defs.QuestLog.Read(Data); set => Defs.QuestLog.Write(Data, value); }

        public bool KnowledgeShowAll { get => Defs.KnowledgeShowAll.Read(Data); set => Defs.KnowledgeShowAll.Write(Data, value); }

        public UWLizardWordsEnum LizardWords
        {
            get => (UWLizardWordsEnum)Defs.LizardWords.Read(Data);
            set => Defs.LizardWords.Write(Data, (int)value);
        }

        public bool ModernFont { get => Defs.ModernFont.Read(Data); set => Defs.ModernFont.Write(Data, value); }

        public string? ModernFontLanguage { get => Defs.ModernFontLanguage.Read(Data); set => Defs.ModernFontLanguage.Write(Data, value); }

        public UWSkillRaiseEnum SkillRaises
        {
            get => (UWSkillRaiseEnum)Defs.SkillRaises.Read(Data);
            set => Defs.SkillRaises.Write(Data, (int)value);
        }

        public UWIceGripEnum IceGrip
        {
            get => (UWIceGripEnum)Defs.IceGrip.Read(Data);
            set => Defs.IceGrip.Write(Data, (int)value);
        }

        public bool HelpOpen { get => Defs.HelpOpen.Read(Data); set => Defs.HelpOpen.Write(Data, value); }

        public int HelpTab { get => Defs.HelpTab.Read(Data); set => Defs.HelpTab.Write(Data, value); }

        public bool CluebookConfirmed { get => Defs.CluebookConfirmed.Read(Data); set => Defs.CluebookConfirmed.Write(Data, value); }

        public int HelpMapSpan { get => Defs.HelpMapSpan.Read(Data); set => Defs.HelpMapSpan.Write(Data, value); }

        public int MinimapZoom { get => Defs.MinimapZoom.Read(Data); set => Defs.MinimapZoom.Write(Data, value); }

        public bool MinimapTurns { get => Defs.MinimapTurns.Read(Data); set => Defs.MinimapTurns.Write(Data, value); }

        public int ModernUiPercent { get => Defs.ModernUiPercent.Read(Data); set => Defs.ModernUiPercent.Write(Data, value); }

        public bool MinimapHidden { get => Defs.MinimapHidden.Read(Data); set => Defs.MinimapHidden.Write(Data, value); }

        public bool ActionBarHidden { get => Defs.ActionBarHidden.Read(Data); set => Defs.ActionBarHidden.Write(Data, value); }

        public bool ModernCompass { get => Defs.ModernCompass.Read(Data); set => Defs.ModernCompass.Write(Data, value); }

        public bool ModernCompassDisc { get => Defs.ModernCompassDisc.Read(Data); set => Defs.ModernCompassDisc.Write(Data, value); }

        public bool ModernCompassOutline { get => Defs.ModernCompassOutline.Read(Data); set => Defs.ModernCompassOutline.Write(Data, value); }

        public string? ModernBacks { get => Defs.ModernBacks.Read(Data); set => Defs.ModernBacks.Write(Data, value); }

        public bool ModernScroll { get => Defs.ModernScroll.Read(Data); set => Defs.ModernScroll.Write(Data, value); }

        public int ModernScrollLines { get => Defs.ModernScrollLines.Read(Data); set => Defs.ModernScrollLines.Write(Data, value); }

        public int ModernScrollWidth { get => Defs.ModernScrollWidth.Read(Data); set => Defs.ModernScrollWidth.Write(Data, value); }

        public int ModernMessageLines { get => Defs.ModernMessageLines.Read(Data); set => Defs.ModernMessageLines.Write(Data, value); }

        public int ModernMessageFade { get => Defs.ModernMessageFade.Read(Data); set => Defs.ModernMessageFade.Write(Data, value); }

        public int InterfaceFont { get => Defs.InterfaceFont.Read(Data); set => Defs.InterfaceFont.Write(Data, value); }

        public bool ModernGemApart { get => Defs.ModernGemApart.Read(Data); set => Defs.ModernGemApart.Write(Data, value); }

        public bool ModernStoneShelf { get => Defs.ModernStoneShelf.Read(Data); set => Defs.ModernStoneShelf.Write(Data, value); }

        public int ModernStoneShelfWidth { get => Defs.ModernStoneShelfWidth.Read(Data); set => Defs.ModernStoneShelfWidth.Write(Data, value); }

        public bool ModernFlasksApart { get => Defs.ModernFlasksApart.Read(Data); set => Defs.ModernFlasksApart.Write(Data, value); }

        public bool ModernRuneHollow { get => Defs.ModernRuneHollow.Read(Data); set => Defs.ModernRuneHollow.Write(Data, value); }

        public bool ModernSpellHollow { get => Defs.ModernSpellHollow.Read(Data); set => Defs.ModernSpellHollow.Write(Data, value); }

        public bool ModernRuneHollowOutline { get => Defs.ModernRuneHollowOutline.Read(Data); set => Defs.ModernRuneHollowOutline.Write(Data, value); }

        public bool ModernRuneTablet { get => Defs.ModernRuneTablet.Read(Data); set => Defs.ModernRuneTablet.Write(Data, value); }

        public bool ModernStatsPanel { get => Defs.ModernStatsPanel.Read(Data); set => Defs.ModernStatsPanel.Write(Data, value); }

        public bool ModernCharacterPage { get => Defs.ModernCharacterPage.Read(Data); set => Defs.ModernCharacterPage.Write(Data, value); }

        public bool ModernConversationOriginal { get => Defs.ModernConversationOriginal.Read(Data); set => Defs.ModernConversationOriginal.Write(Data, value); }

        public bool ModernConversationNoOutline { get => Defs.ModernConversationNoOutline.Read(Data); set => Defs.ModernConversationNoOutline.Write(Data, value); }

        public string? ModernLayout { get => Defs.ModernLayout.Read(Data); set => Defs.ModernLayout.Write(Data, value); }

        /// <summary>The interface preset; -1 in the file reads as Custom or Modern (the table's entry).</summary>
        public int InterfacePreset { get => Defs.InterfacePreset.Read(Data); set => Defs.InterfacePreset.Write(Data, value); }

        /// <summary>Whose the layout's settings and the preset are now, and the other game's (UseLayoutOf; the layout per game,
        /// UW2 plan part U4e step 3).</summary>
        public int LayoutGame { get => Defs.LayoutGame.Read(Data); set => Defs.LayoutGame.Write(Data, value); }

        public string? OtherGameLayout { get => Defs.OtherGameLayout.Read(Data); set => Defs.OtherGameLayout.Write(Data, value); }

        public bool ClassicWide4By3 { get => Defs.ClassicWide4By3.Read(Data); set => Defs.ClassicWide4By3.Write(Data, value); }

        public int ConversationTextPercent { get => Defs.ConversationTextPercent.Read(Data); set => Defs.ConversationTextPercent.Write(Data, value); }

        public bool ModernPointerHold { get => Defs.ModernPointerHold.Read(Data); set => Defs.ModernPointerHold.Write(Data, value); }

        /// <summary>The mouse look's speed factor, clamped; UWPlayerLook reads it every frame.</summary>
        public float MouseLookSpeed { get => Defs.MouseLookSpeed.Read(Data); set => Defs.MouseLookSpeed.Write(Data, value); }

        public bool MouseInvertY { get => Defs.MouseInvertY.Read(Data); set => Defs.MouseInvertY.Write(Data, value); }

        /// <summary>The combat log: its switch, the views' filters (UWCombatFilter), the modern window's place.</summary>
        public bool CombatLog { get => Defs.CombatLog.Read(Data); set => Defs.CombatLog.Write(Data, value); }

        public int CombatLogFilter { get => Defs.CombatLogFilter.Read(Data); set => Defs.CombatLogFilter.Write(Data, value); }

        public string? CombatLogWindow { get => Defs.CombatLogWindow.Read(Data); set => Defs.CombatLogWindow.Write(Data, value); }

        /// <summary>The modern window's ground in percent (0 to 100) and its settings unfolded (hand test 353).</summary>
        public int CombatLogOpacity { get => Defs.CombatLogOpacity.Read(Data); set => Defs.CombatLogOpacity.Write(Data, value); }

        public bool CombatLogSettingsOpen { get => Defs.CombatLogSettingsOpen.Read(Data); set => Defs.CombatLogSettingsOpen.Write(Data, value); }

        public bool PassPeaceful { get => Defs.PassPeaceful.Read(Data); set => Defs.PassPeaceful.Write(Data, value); }

        /// <summary>The first game's switch of the aid (UWCreaturePass); PassPeaceful is the second game's.</summary>
        public bool PassPeacefulUw1 { get => Defs.PassPeacefulUw1.Read(Data); set => Defs.PassPeacefulUw1.Write(Data, value); }

        public bool AutoKey { get => Defs.AutoKey.Read(Data); set => Defs.AutoKey.Write(Data, value); }

        public bool ShowWardRunes { get => Defs.ShowWardRunes.Read(Data); set => Defs.ShowWardRunes.Write(Data, value); }

        public bool FreeOpensCharacter { get => Defs.FreeOpensCharacter.Read(Data); set => Defs.FreeOpensCharacter.Write(Data, value); }

        public bool FreeOpensRunes { get => Defs.FreeOpensRunes.Read(Data); set => Defs.FreeOpensRunes.Write(Data, value); }

        public bool FreeOpensBags { get => Defs.FreeOpensBags.Read(Data); set => Defs.FreeOpensBags.Write(Data, value); }

        public bool WalkSlowToggle { get => Defs.WalkSlowToggle.Read(Data); set => Defs.WalkSlowToggle.Write(Data, value); }

        public bool DebugKeys { get => Defs.DebugKeys.Read(Data); set => Defs.DebugKeys.Write(Data, value); }

        public int GamepadButtonStyle { get => Defs.GamepadButtonStyle.Read(Data); set => Defs.GamepadButtonStyle.Write(Data, value); }

        /// <summary>The stick's look speed factor, clamped; UWPlayerLook reads it every frame.</summary>
        public float StickLookSpeed { get => Defs.StickLookSpeed.Read(Data); set => Defs.StickLookSpeed.Write(Data, value); }

        public bool GamepadSwapSticks { get => Defs.GamepadSwapSticks.Read(Data); set => Defs.GamepadSwapSticks.Write(Data, value); }

        public bool StickInvertY { get => Defs.StickInvertY.Read(Data); set => Defs.StickInvertY.Write(Data, value); }

        public bool GamepadButtonHints { get => Defs.GamepadButtonHints.Read(Data); set => Defs.GamepadButtonHints.Write(Data, value); }

        public float LeftStickDeadzone { get => Defs.LeftStickDeadzone.Read(Data); set => Defs.LeftStickDeadzone.Write(Data, value); }

        public float RightStickDeadzone { get => Defs.RightStickDeadzone.Read(Data); set => Defs.RightStickDeadzone.Write(Data, value); }

        public bool ModernPanelPinned { get => Defs.ModernPanelPinned.Read(Data); set => Defs.ModernPanelPinned.Write(Data, value); }

        public bool ModernRunesPinned { get => Defs.ModernRunesPinned.Read(Data); set => Defs.ModernRunesPinned.Write(Data, value); }

        public int ControlScheme { get => Defs.ControlScheme.Read(Data); set => Defs.ControlScheme.Write(Data, value); }

        /// <summary>Seconds between two steps of the easy movement while the key or arrow stays
        /// down (UWEasyMovement). Settings written by an older build have a zero here, which is
        /// read as the default.</summary>
        public float EasyMovementInterval { get => Defs.EasyMovementInterval.Read(Data); set => Defs.EasyMovementInterval.Write(Data, value); }

        /// <summary>The logos, the title and the intro at startup - see the field.</summary>
        public bool ShowOpeningSequence { get => Defs.ShowOpeningSequence.Read(Data); set => Defs.ShowOpeningSequence.Write(Data, value); }

        public UWCutsceneSubtitlesEnum CutsceneSubtitles
        {
            get => (UWCutsceneSubtitlesEnum)Defs.CutsceneSubtitles.Read(Data);
            set => Defs.CutsceneSubtitles.Write(Data, (int)value);
        }

        /// <summary>The main menu checks for a newer release (UWUpdateChecker, GitHub issue 36).</summary>
        public bool CheckForUpdates { get => Defs.CheckForUpdates.Read(Data); set => Defs.CheckForUpdates.Write(Data, value); }

        /// <summary>Keep running without the focus - see the field. Setting it applies at once.</summary>
        public bool RunInBackground
        {
            get { return Defs.RunInBackground.Read(Data); }
            set
            {
                Defs.RunInBackground.Write(Data, value);
                Changed(Defs.RunInBackground);
            }
        }

        /// <summary>Window or borderless fullscreen, -1 not chosen yet - see UWDisplayMode.</summary>
        public int DisplayMode { get => Defs.DisplayMode.Read(Data); set => Defs.DisplayMode.Write(Data, value); }

        public int ResolutionWidth { get => Defs.ResolutionWidth.Read(Data); set => Defs.ResolutionWidth.Write(Data, value); }

        public int ResolutionHeight { get => Defs.ResolutionHeight.Read(Data); set => Defs.ResolutionHeight.Write(Data, value); }

        /// <summary>Vertical sync (UWFrameRateRules); setting it applies at once (the port's Changed).</summary>
        public bool VSync
        {
            get => Defs.VSync.Read(Data);
            set
            {
                Defs.VSync.Write(Data, value);
                Changed(Defs.VSync);
            }
        }

        /// <summary>The frame limit without vertical sync, 0 none; setting it applies at once.</summary>
        public int FrameRateLimit
        {
            get => Defs.FrameRateLimit.Read(Data);
            set
            {
                Defs.FrameRateLimit.Write(Data, value);
                Changed(Defs.FrameRateLimit);
            }
        }

        /// <summary>The 4:3 switch - kept for the settings.json field only (always on, see UWDisplayAspect);
        /// nothing reads or changes it.</summary>
        public bool DisplayAs4By3 { get => Defs.DisplayAs4By3.Read(Data); set => Defs.DisplayAs4By3.Write(Data, value); }

        public bool ClassicWidescreen { get => Defs.ClassicWidescreen.Read(Data); set => Defs.ClassicWidescreen.Write(Data, value); }

        public float ViewAngle { get => Defs.ViewAngle.Read(Data); set => Defs.ViewAngle.Write(Data, value); }

        public float ViewGamma { get => Defs.ViewGamma.Read(Data); set => Defs.ViewGamma.Write(Data, value); }

        /// <summary>The world at the original's resolution. Everything that reads or changes it goes
        /// through UWWorldResolution.</summary>
        public bool OriginalWorldResolution { get => Defs.OriginalWorldResolution.Read(Data); set => Defs.OriginalWorldResolution.Write(Data, value); }

        /// <summary>Retired (TextureLook took their place, which reads them while not chosen); kept for the file.</summary>
        public bool XbrTextures { get => Defs.XbrTextures.Read(Data); set => Defs.XbrTextures.Write(Data, value); }

        public bool XbrSprites { get => Defs.XbrSprites.Read(Data); set => Defs.XbrSprites.Write(Data, value); }

        /// <summary>The textures' look in Remastered (UWUserData.TextureLook, UWTextureLook): the walls' array at once
        /// (UWLevelMaterials.ApplyTextureLook), the sprites' and the weapon's filter at once (UWRemasterRenderPath), their xBR from
        /// the next load on. Writing it retires the two xBR switches of 0.23.0.</summary>
        public UWTextureLookEnum TextureLook
        {
            get => UWTextureLook.Of(Defs.TextureLook.Read(Data));
            set
            {
                Defs.TextureLook.Write(Data, (int)value);
                Defs.XbrTextures.Write(Data, false);
                Defs.XbrSprites.Write(Data, false);
            }
        }

        /// <summary>The palette renderer's ambient occlusion in shade steps, 0 = off - see UWPaletteEffects.</summary>
        public float PaletteAmbientOcclusion { get => Defs.PaletteAmbientOcclusion.Read(Data); set => Defs.PaletteAmbientOcclusion.Write(Data, value); }

        /// <summary>The palette renderer's grime along the walls in shade steps, 0 = off - see UWPaletteEffects.</summary>
        public float PaletteGrime { get => Defs.PaletteGrime.Read(Data); set => Defs.PaletteGrime.Write(Data, value); }

        /// <summary>The grime's colour - see UWGrimeTint.ToneEnum.</summary>
        public int PaletteGrimeTone { get => Defs.PaletteGrimeTone.Read(Data); set => Defs.PaletteGrimeTone.Write(Data, value); }

        public float AmbientLight { get => Defs.AmbientLight.Read(Data); set => Defs.AmbientLight.Write(Data, value); }

        /// <summary>The second game's ice textures' relief depth in Remastered, a factor on the walls' (UWUserData.IceRelief).</summary>
        public float IceRelief { get => Defs.IceRelief.Read(Data); set => Defs.IceRelief.Write(Data, value); }

        public int LightTone { get => Defs.LightTone.Read(Data); set => Defs.LightTone.Write(Data, value); }

        /// <summary>The palette renderer's ground shadows in shade steps, 0 = off - see UWPaletteEffects.</summary>
        public float PaletteGroundShadows { get => Defs.PaletteGroundShadows.Read(Data); set => Defs.PaletteGroundShadows.Write(Data, value); }

        /// <summary>The palette renderer's hollows in shade steps, 0 = off - see UWPaletteEffects.</summary>
        public float PaletteCavity { get => Defs.PaletteCavity.Read(Data); set => Defs.PaletteCavity.Write(Data, value); }

        public float PaletteDitherCell { get => Defs.PaletteDitherCell.Read(Data); set => Defs.PaletteDitherCell.Write(Data, value); }

        /// <summary>The palette renderer's depth (parallax and self shadow), 0 = off - see UWPaletteEffects.</summary>
        public float PaletteDepth { get => Defs.PaletteDepth.Read(Data); set => Defs.PaletteDepth.Write(Data, value); }

        /// <summary>The palette renderer's glow - see UWPaletteEffects.</summary>
        public bool PaletteGlow { get => Defs.PaletteGlow.Read(Data); set => Defs.PaletteGlow.Write(Data, value); }

        /// <summary>The palette renderer's light sources - see UWPaletteEffects.</summary>
        public bool PaletteLightSources { get => Defs.PaletteLightSources.Read(Data); set => Defs.PaletteLightSources.Write(Data, value); }

        /// <summary>The multiple of the original's resolution - see UWWorldResolution.Factor.</summary>
        public int OriginalWorldResolutionFactor { get => Defs.OriginalWorldResolutionFactor.Read(Data); set => Defs.OriginalWorldResolutionFactor.Write(Data, value); }

        /// <summary>The head bob setting (UWHeadBobRules.ModeEnum); read every frame. An unknown
        /// number from the file reads as Original.</summary>
        public UWHeadBobRules.ModeEnum HeadBobMode
        {
            get => (UWHeadBobRules.ModeEnum)Defs.HeadBobMode.Read(Data);
            set => Defs.HeadBobMode.Write(Data, (int)value);
        }

        /// <summary>The Smooth head bob's strength, clamped to 0.1 - 1; Original always has the full one.</summary>
        public float HeadBobStrength { get => Defs.HeadBobStrength.Read(Data); set => Defs.HeadBobStrength.Write(Data, value); }

        /// <summary>The weapon jitter setting, like HeadBobMode.</summary>
        public UWHeadBobRules.ModeEnum WeaponJitterMode
        {
            get => (UWHeadBobRules.ModeEnum)Defs.WeaponJitterMode.Read(Data);
            set => Defs.WeaponJitterMode.Write(Data, (int)value);
        }

        /// <summary>Whether the player's motion runs in the precision mode (true, Smooth) or as the
        /// original's arithmetic call by call at its frame length (false, Original).</summary>
        public bool MotionSmooth { get => Defs.MotionSmoothing.ReadOn(Data); set => Defs.MotionSmoothing.WriteOn(Data, value); }

        /// <summary>The motion mode as its number: 0 Original, 1 Smooth, 2 Modern (another stored number
        /// reads as Smooth).</summary>
        public int MotionMode { get => Defs.MotionSmoothing.Read(Data); set => Defs.MotionSmoothing.Write(Data, value); }

        /// <summary>Whether the player's motion is Modern, the character motor (the precision mode's
        /// frame on the motor; MotionSmooth is true for it as well).</summary>
        public bool MotionModern => Defs.MotionSmoothing.Read(Data) == Defs.MotionModern;

        /// <summary>Modern's ramp in ticks, one of SmoothRampChoices (0 at once by default).</summary>
        public int ModernRampTicks { get => Defs.ModernRampTicks.Read(Data); set => Defs.ModernRampTicks.Write(Data, value); }

        /// <summary>Whether the view is set once per simulation step (true, the original's picture
        /// rate) or drawn between the steps (false, even).</summary>
        public bool MotionViewStepped { get => Defs.MotionViewStepped.ReadOn(Data); set => Defs.MotionViewStepped.WriteOn(Data, value); }

        /// <summary>The Original motion's frame length in ticks, one of OriginalFrameChoices.</summary>
        public int OriginalFrameTicks { get => Defs.OriginalFrameTicks.Read(Data); set => Defs.OriginalFrameTicks.Write(Data, value); }

        /// <summary>The Smooth ramp's frame in ticks, one of SmoothRampChoices.</summary>
        public int SmoothRampTicks { get => Defs.SmoothRampTicks.Read(Data); set => Defs.SmoothRampTicks.Write(Data, value); }

        /// <summary>The Smooth weapon jitter's strength, clamped like HeadBobStrength.</summary>
        public float WeaponJitterStrength { get => Defs.WeaponJitterStrength.Read(Data); set => Defs.WeaponJitterStrength.Write(Data, value); }

        /// <summary>The swimmer's view (UWSwimViewRules), like HeadBobMode.</summary>
        public UWHeadBobRules.ModeEnum SwimViewMode
        {
            get => (UWHeadBobRules.ModeEnum)Defs.SwimViewMode.Read(Data);
            set => Defs.SwimViewMode.Write(Data, (int)value);
        }

        /// <summary>The Smooth swimming view's strength, clamped like HeadBobStrength.</summary>
        public float SwimViewStrength { get => Defs.SwimViewStrength.Read(Data); set => Defs.SwimViewStrength.Write(Data, value); }

        /// <summary>Music and sound. Everything that changes them goes through UWSoundOptions,
        /// which also puts them into the live settings.</summary>
        public bool MusicEnabled { get => Defs.MusicEnabled.Read(Data); set => Defs.MusicEnabled.Write(Data, value); }

        public bool SoundEnabled { get => Defs.SoundEnabled.Read(Data); set => Defs.SoundEnabled.Write(Data, value); }

        public float MusicVolume { get => Defs.MusicVolume.Read(Data); set => Defs.MusicVolume.Write(Data, value); }

        public float SoundVolume { get => Defs.SoundVolume.Read(Data); set => Defs.SoundVolume.Write(Data, value); }

        public int MusicDevice { get => Defs.MusicDevice.Read(Data); set => Defs.MusicDevice.Write(Data, value); }

        public string? Mt32RomPath { get => Resolved(Defs.Mt32RomPath.Read(Data)); set => Defs.Mt32RomPath.Write(Data, Stored(value)); }

        /// <summary>The player's recordings of the music in place of the device (UWMusicRecordings).</summary>
        public bool MusicRecordings { get => Defs.MusicRecordings.Read(Data); set => Defs.MusicRecordings.Write(Data, value); }

        /// <summary>The debug panel's folded sections (UWDebugFolds' text).</summary>
        public string? DebugFolded { get => Defs.DebugFolded.Read(Data); set => Defs.DebugFolded.Write(Data, value); }

        /// <summary>The game's own pointer: screen pixels per mouse count, clamped (UWPointer reads it every
        /// frame it is captured).</summary>
        public float PointerSpeed { get => Defs.PointerSpeed.Read(Data); set => Defs.PointerSpeed.Write(Data, value); }

        /// <summary>The look of the game's own windows (UWGuiTheme reads it and is told of a change, here
        /// as through the Colours window's row).</summary>
        public UWWindowThemeEnum WindowTheme
        {
            get => (UWWindowThemeEnum)Defs.WindowTheme.Read(Data);
            set
            {
                Defs.WindowTheme.Write(Data, (int)value);
                Changed(Defs.WindowTheme);
            }
        }

        /// <summary>The Stone theme's ground behind the windows (as WindowTheme).</summary>
        public UWWindowBackgroundEnum WindowBackground
        {
            get => (UWWindowBackgroundEnum)Defs.WindowBackground.Read(Data);
            set
            {
                Defs.WindowBackground.Write(Data, (int)value);
                Changed(Defs.WindowBackground);
            }
        }

        /// <summary>The language code chosen in the Game window, empty for English; UWLanguage reads it
        /// at startup, so a change takes effect at the next start.</summary>
        public string? Language { get => Defs.Language.Read(Data); set => Defs.Language.Write(Data, value); }

        /// <summary>The game chosen in the Game window, empty for the first (UW2 plan phase 0 step 5);
        /// UWGameStart.SwitchGame reads and writes it.</summary>
        public string? Game { get => Defs.Game.Read(Data); set => Defs.Game.Write(Data, value); }

        /// <summary>Where a GOG installation's save games are (UWGogInstall.SaveFolderModeEnum by name; empty automatic).</summary>
        public string? SaveFolder { get => Defs.SaveFolder.Read(Data); set => Defs.SaveFolder.Write(Data, value); }

        // ------------------------------------------------- The layout

        /// <summary>
        /// THE LAYOUT EDITOR'S SESSION: the layout is saved only when one leaves
        /// the editor and confirms the save, so a preset can be a starting point and one can still go
        /// back to one's own. While true nothing is written to the file; the changes live in memory and
        /// the editor writes them, or puts the snapshot back, when it is left (UWModernLayoutEditor).
        /// </summary>
        public bool SaveSuspended { get; set; }

        /// <summary>
        /// THE SESSION TRACE'S SETTINGS: every setting at its
        /// default, only where the games, their installations and their saves are taken from the player's file. The trace's
        /// pictures must not follow the player's own settings (the modern minimap's zoom, say), and the per-game layout never swaps while nothing is written
        /// (UseLayoutOf), so the layout of the game played last would be drawn. The rules' switches (the original's bugs,
        /// walking through peaceful people, the ice grip ...) are their defaults too. Nothing is written (SaveSuspended); the
        /// layout and the windows' theme are read anew. graphics.json (UWGraphicsDetail) is a file of its own: the trace ignores it
        /// (UWRunScript.IgnoresGraphicsFile).
        /// TWO NOT AT THEIR DEFAULTS: the combat log on, so the save's COMBAT.GZ stays in the trace, and the recorded music off,
        /// so no file the player put into the music folder decides when a piece ends and the next begins (a recording runs
        /// longer than the AdLib's piece).
        /// </summary>
        public void UseDefaultsKeepingPlaces()
        {
            UWUserData mine = Data;

            _data = new UWUserData
            {
                GogInstallPath = mine.GogInstallPath,
                GogInstallPathUw2 = mine.GogInstallPathUw2,
                FoundInstallPath = mine.FoundInstallPath,
                SaveFolder = mine.SaveFolder,
                CombatLog = true,
                MusicRecordings = false
            };

            LayoutStamp++;
            _port?.Replaced(this);
        }

        /// <summary>The layout's settings at one moment (TakeLayoutSnapshot).</summary>
        public sealed class LayoutSnapshot
        {
            internal readonly object?[] _values;

            internal LayoutSnapshot(object?[] values)
            {
                _values = values;
            }
        }

        /// <summary>Everything the layout editor sets: the parts' places and sizes, their backs, the
        /// UI size, every part's switches and looks, the font - the table's Layout entries.</summary>
        private static readonly UWSettingDef[] s_layoutDefs = Defs.InStore(UWSettingStore.Layout);

        /// <summary>The settings kept per game: the layout's and the preset.</summary>
        private static readonly UWSettingDef[] s_perGameDefs = new List<UWSettingDef>(s_layoutDefs) { Defs.InterfacePreset }.ToArray();

        /// <summary>Counts the times the layout's settings were replaced whole: the layout in force is read anew
        /// (UWModernLayout).</summary>
        public int LayoutStamp { get; private set; }

        /// <summary>
        /// THE RUNNING GAME'S LAYOUT (each game keeps its own layout and preset in its interface): the layout's settings and the preset in the file are always the running
        /// game's; the other game's wait in UWUserData.OtherGameLayout. When another game's session takes the modern windows
        /// (UWModernUi.Session), the two swap and the file is written. A game that has none yet starts from the defaults. Not
        /// while the layout editor holds the file.
        /// </summary>
        public void UseLayoutOf(UWGame game)
        {
            UWUserData data = Data;
            UWGame holds = data.LayoutGame == 0 ? UWGame.Uw1 : (UWGame)data.LayoutGame;

            if (holds == game || SaveSuspended)
                return;

            UWUserData other = (string.IsNullOrEmpty(data.OtherGameLayout) ? null : _port?.FromText(data.OtherGameLayout)) ?? new UWUserData();

            foreach (UWSettingDef def in s_perGameDefs)
            {
                object? mine = def.RawOf(data);

                def.SetRaw(data, def.RawOf(other));
                def.SetRaw(other, mine);
            }

            other.OtherGameLayout = null;
            other.LayoutGame = (int)holds;
            data.OtherGameLayout = _port?.ToText(other);
            data.LayoutGame = (int)game;

            LayoutStamp++;
            Save();
        }

        public LayoutSnapshot TakeLayoutSnapshot()
        {
            UWUserData data = Data;

            return new LayoutSnapshot(Array.ConvertAll(s_layoutDefs, def => def.RawOf(data)));
        }

        public void RestoreLayout(LayoutSnapshot? snapshot)
        {
            if (snapshot == null)
                return;

            for (int at = 0; at < s_layoutDefs.Length; at++)
                s_layoutDefs[at].SetRaw(Data, snapshot._values[at]);
        }

        /// <summary>Whether the layout's settings are what the snapshot holds.</summary>
        public bool LayoutEquals(LayoutSnapshot? snapshot)
        {
            if (snapshot == null)
                return true;

            for (int at = 0; at < s_layoutDefs.Length; at++)
            {
                if (!Equals(s_layoutDefs[at].RawOf(Data), snapshot._values[at]))
                    return false;
            }

            return true;
        }

        // ------------------------------------------------- Saving

        /// <summary>
        /// A SLIDER'S DRAG WRITES ONCE: settings.json would otherwise be written in every frame
        /// whose drag changed the value. Inside SaveWhenSettled a Save only marks the file as pending; FlushPending writes it
        /// once the pointer's button is up (the menu bar asks every frame, UWSetupMenu.LateUpdate) and when the program loses
        /// the focus or ends.
        /// </summary>
        public void SaveWhenSettled(Action change)
        {
            _deferring++;

            try
            {
                change();
            }
            finally
            {
                _deferring--;
            }
        }

        /// <summary>Writes the settings a SaveWhenSettled left pending.</summary>
        public void FlushPending()
        {
            if (HasPendingSave && _deferring == 0)
                Save();
        }

        public bool HasPendingSave { get; private set; }

        private int _deferring;

        public void Save()
        {
            if (SaveSuspended)
                return;

            HasPendingSave = _deferring > 0;

            if (!HasPendingSave)
                _port?.Save(Data);
        }
    }
}
