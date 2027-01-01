#nullable enable

using System;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT EACH SETTING IS TO THE ONE WHO CHANGES IT: the label, the hint and the choice texts of its row, how its number
    /// is shown, when the row is greyed or left out. The page tables (UWSetupPage) and the inspector's element lists take
    /// these from the entries, so no dialog writes them out beside its rows.
    ///
    /// THE TEXTS ARE IDS: a stable id each ("setting." and the key, ".hint", ".choice." and a short name), the English
    /// words in the text table (UWTextEnglish.Settings.cs; a toggle's leading spaces are the drawer's, not the text's). The
    /// def's Label, Hint and ChoiceLabels read them through UWText in the language in force.
    ///
    /// Only the settings a row of the setup bar or the inspector shows are described; the others (paths, the help window's
    /// state, the pinned panels) keep empty texts.
    /// </summary>
    public static partial class UWUserSettingsTable
    {
        static UWUserSettingsTable()
        {
            DescribeSetup();
            DescribeMotion();
            DescribeLayout();
        }

        /// <summary>A switch: a bool setting, or one kept as 0 or 1 (MotionSmoothing).</summary>
        public static bool ReadSwitch(UWSettingDef def, UWUserData data)
        {
            if (def is UWBoolSettingDef boolDef)
                return boolDef.Read(data);

            return ((UWIntSettingDef)def).ReadOn(data);
        }

        public static void WriteSwitch(UWSettingDef def, UWUserData data, bool on)
        {
            if (def is UWBoolSettingDef boolDef)
                boolDef.Write(data, on);
            else
                ((UWIntSettingDef)def).WriteOn(data, on);
        }

        /// <summary>The choice a switch's row shows: 1 for on, 0 for off - the other way round where
        /// the entry is inverted.</summary>
        public static int SwitchIndex(UWSettingDef def, UWUserData data)
        {
            return ReadSwitch(def, data) != def.Invert ? 1 : 0;
        }

        // ------------------------------------------------- Describing

        /// <summary>The label's id, and the hint's where the row has one.</summary>
        private static void Text(UWSettingDef def, bool hint = false)
        {
            def.LabelId = "setting." + def.Key;

            if (hint)
                def.HintId = "setting." + def.Key + ".hint";
        }

        /// <summary>The choice texts' ids; ids are the short names the ids end with.</summary>
        private static void Choices(UWSettingDef def, string[] ids)
        {
            def.ChoiceIds = new string[ids.Length];

            for (int at = 0; at < ids.Length; at++)
                def.ChoiceIds[at] = "setting." + def.Key + ".choice." + ids[at];
        }

        private static readonly string[] s_offOn = { "off", "on" };

        private static readonly string[] s_modes = { "off", "original", "smooth" };

        private static void DescribeSetup()
        {
            // The game.
            Text(GogInstallPath);
            Text(GogInstallPathUw2);
            Text(ControlScheme);
            Choices(ControlScheme, new[] { "original", "modern" });
            Text(ShowOpeningSequence);
            Text(CutsceneSubtitles, true);
            Choices(CutsceneSubtitles, new[] { "auto", "off", "on" });
            Text(RunInBackground);
            Text(CheckForUpdates, true);
            Text(ManualAttributes);
            Text(FixOriginalBugs, true);
            Text(RemoveExploits, true);
            Text(KnowledgeShowAll, true);
            Text(QuestLog, true);
            Text(LizardWords, true);
            Choices(LizardWords, new[] { "off", "learned", "all" });
            Text(SkillRaises, true);
            Choices(SkillRaises, new[] { "off", "highest", "fixed" });
            Text(IceGrip, true);
            Choices(IceGrip, new[] { "off", "half", "full" });
            Text(PassPeaceful, true);
            Text(PassPeacefulUw1);
            Text(CombatLog, true);
            // The language: its choices are the files found beside the game, listed by the Game window
            // (UWLanguage.Available), not a fixed set.
            Text(Language, true);
            // The game: its choices are the games the installation holds, listed by the Game window
            // (UWInstallation.Offered), named by their short ids.
            Text(Game, true);
            Choices(Game, new[] { "uw1", "uw2" });
            // Where the GOG installation's saves are (UWGogInstall.SaveFolderModeEnum).
            Text(SaveFolder, true);
            Choices(SaveFolder, new[] { "automatic", "cloudsaves", "installation" });

            // The colours.
            Text(ColourMode);
            Choices(ColourMode, new[] { "off", "red", "green", "blue" });

            // The windows' theme and the Stone theme's ground, in the Colours window; the ground is greyed while the theme is
            // Plain, which has none.
            Text(WindowTheme, true);
            Choices(WindowTheme, new[] { "plain", "stone" });
            Text(WindowBackground);
            Choices(WindowBackground, new[] { "gradient", "clouds" });
            WindowBackground.EnabledWhen = d => WindowTheme.Read(d) != (int)UWWindowThemeEnum.Plain;
            Text(ColourStrength);
            ColourStrength.Format = UWSettingFormat.TwoDecimals;
            Text(ColourBrightness);
            ColourBrightness.Format = UWSettingFormat.TwoDecimals;
            Text(ColourContrast);
            ColourContrast.Format = UWSettingFormat.TwoDecimals;
            Text(MarkPoison, true);

            // The controls, keyboard and mouse.
            Text(EasyMovementInterval);
            EasyMovementInterval.Format = UWSettingFormat.Milliseconds;
            Text(MouseLookSpeed);
            MouseLookSpeed.Format = UWSettingFormat.Percent;
            Text(MouseInvertY);
            Text(PointerSpeed, true);
            PointerSpeed.Format = UWSettingFormat.Percent;
            Text(WalkSlowToggle);
            Text(AutoKey, true);
            Text(ShowWardRunes, true);
            Text(ModernFont, true);
            Text(ModernPointerHold, true);
            Text(FreeOpensCharacter, true);
            Text(FreeOpensRunes);
            Text(FreeOpensBags);
            Text(DebugKeys, true);

            // The gamepad.
            Text(GamepadButtonStyle);
            Choices(GamepadButtonStyle, new[] { "xbox", "playstation", "nintendo", "steamdeck" });
            Text(StickLookSpeed);
            StickLookSpeed.Format = UWSettingFormat.Percent;
            Text(GamepadSwapSticks);
            Text(StickInvertY);
            Text(GamepadButtonHints);
            Text(LeftStickDeadzone);
            LeftStickDeadzone.Format = UWSettingFormat.Percent;
            Text(RightStickDeadzone);
            RightStickDeadzone.Format = UWSettingFormat.Percent;

            // The display.
            Text(DisplayMode);
            Choices(DisplayMode, new[] { "window", "borderless" });
            Text(VSync);
            Text(FrameRateLimit, true);
            Choices(FrameRateLimit, new[] { "30", "60", "120", "144", "none" });

            // The sound: a volume is greyed while its switch is off.
            Text(MusicEnabled);
            Text(MusicVolume);
            MusicVolume.Format = UWSettingFormat.Percent;
            MusicVolume.EnabledWhen = d => MusicEnabled.Read(d);
            Text(SoundEnabled);
            Text(SoundVolume);
            SoundVolume.Format = UWSettingFormat.Percent;
            SoundVolume.EnabledWhen = d => SoundEnabled.Read(d);
            Text(MusicDevice, true);
            Choices(MusicDevice, new[] { "adlib", "gm", "mt32" });
            Text(MusicRecordings, true);

            // The graphics: the factor's slider only while the world is at the original's resolution.
            Text(ClassicWidescreen);
            Text(ViewAngle);
            ViewAngle.Format = UWSettingFormat.Degrees;
            Text(ViewGamma, true);
            ViewGamma.Format = UWSettingFormat.TwoDecimals;
            Text(TextureLook, true);
            Choices(TextureLook, new[] { "pixels", "smooth", "xbr" });
            Text(OriginalWorldResolution);
            Text(OriginalWorldResolutionFactor);
            OriginalWorldResolutionFactor.Format = UWSettingFormat.Factor;
            OriginalWorldResolutionFactor.VisibleWhen = d => OriginalWorldResolution.Read(d);

            // The palette effects.
            Text(PaletteAmbientOcclusion, true);
            Text(PaletteGrime, true);
            Text(PaletteGrimeTone);
            Choices(PaletteGrimeTone, new[] { "none", "dirt", "moss", "soot" });
            Text(PaletteDepth, true);
            Text(PaletteCavity, true);
            Text(PaletteGroundShadows, true);
            Text(PaletteGlow);
            Text(PaletteLightSources, true);
            Text(PaletteDitherCell, true);

            // The light of the Remastered paths.
            Text(AmbientLight, true);
            AmbientLight.Format = UWSettingFormat.Percent;
            Text(IceRelief, true);
            IceRelief.Format = UWSettingFormat.Percent;
            Text(LightTone, true);
            Choices(LightTone, new[] { "warm", "cool", "white" });

            foreach (UWFloatSettingDef def in new[] { PaletteAmbientOcclusion, PaletteGrime, PaletteDepth, PaletteCavity, PaletteGroundShadows })
                def.Format = UWSettingFormat.ShadeSteps;
        }

        /// <summary>
        /// THE MOTION DIALOG'S SETTINGS, each with an explanation. The ramp belongs to Smooth and Modern - each its own
        /// value, the row of the mode in force shown (Smooth's greyed under Original) -, the picture
        /// and the frame rate to Original: each is greyed under the other modes (a setting
        /// without effect is greyed). A strength row is there only while its mode is Smooth.
        /// </summary>
        private static void DescribeMotion()
        {
            Text(MotionSmoothing, true);
            Choices(MotionSmoothing, new[] { "original", "smooth", "modern" });

            Text(SmoothRampTicks, true);
            Choices(SmoothRampTicks, new[] { "16", "8", "4", "0" });
            SmoothRampTicks.EnabledWhen = d => MotionSmoothing.Read(d) == MotionSmooth;
            SmoothRampTicks.VisibleWhen = d => MotionSmoothing.Read(d) != MotionModern;

            Text(ModernRampTicks, true);
            Choices(ModernRampTicks, new[] { "16", "8", "4", "0" });
            ModernRampTicks.VisibleWhen = d => MotionSmoothing.Read(d) == MotionModern;

            Text(MotionViewStepped, true);
            Choices(MotionViewStepped, new[] { "even", "stepped" });
            MotionViewStepped.EnabledWhen = d => !MotionSmoothing.ReadOn(d);

            // 256 ticks a second over each frame length: 64, 32, 21, 16.
            string[] frames = Array.ConvertAll(OriginalFrameChoices, ticks => (256 / ticks).ToString());

            Text(OriginalFrameTicks, true);
            Choices(OriginalFrameTicks, frames);
            OriginalFrameTicks.EnabledWhen = d => !MotionSmoothing.ReadOn(d);

            Mode(HeadBobMode, HeadBobStrength);
            Mode(WeaponJitterMode, WeaponJitterStrength);
            Mode(SwimViewMode, SwimViewStrength);
        }

        /// <summary>An Off/Original/Smooth row and the strength row under it, there only in Smooth.</summary>
        private static void Mode(UWIntSettingDef mode, UWFloatSettingDef strength)
        {
            Text(mode);
            Choices(mode, s_modes);

            Text(strength);
            strength.Format = UWSettingFormat.Percent;
            strength.VisibleWhen = d => mode.Read(d) == (int)UWHeadBobRules.ModeEnum.Smooth;
        }

        /// <summary>
        /// THE LAYOUT EDITOR'S SETTINGS (its inspector, UWModernLayoutEditor): a switch is a row of
        /// two named segments, like a property grid. The stored "hidden"
        /// and "no outline" switches show as Shown On / Off and Outline On / Off; a part's own Shown
        /// row reads On first, so those entries are inverted.
        /// </summary>
        private static void DescribeLayout()
        {
            Text(ModernUiPercent);
            ModernUiPercent.Format = UWSettingFormat.WholePercent;
            Text(InterfaceFont, true);
            Choices(InterfaceFont, new[] { "modern", "original" });

            Text(MinimapHidden);
            Choices(MinimapHidden, new[] { "on", "off" });
            Text(ActionBarHidden);
            Choices(ActionBarHidden, new[] { "on", "off" });
            Text(MinimapTurns);
            Choices(MinimapTurns, new[] { "up", "turns" });

            Shown(ModernCompass);
            Text(ModernCompassDisc);
            Choices(ModernCompassDisc, new[] { "cross", "disc" });
            Text(ModernCompassOutline);
            Choices(ModernCompassOutline, s_offOn);

            Text(ModernGemApart);
            Choices(ModernGemApart, new[] { "shelf", "apart" });
            Text(ModernFlasksApart);
            Choices(ModernFlasksApart, new[] { "shelf", "apart" });

            Text(ModernConversationOriginal);
            Choices(ModernConversationOriginal, new[] { "modern", "original" });
            Text(ModernConversationNoOutline);
            Choices(ModernConversationNoOutline, new[] { "on", "off" });
            Text(ConversationTextPercent);
            ConversationTextPercent.Format = UWSettingFormat.WholePercent;

            Shown(ModernCharacterPage);
            Shown(ModernStatsPanel);
            Shown(ModernRuneTablet);
            Shown(ModernRuneHollow);
            Text(ModernRuneHollowOutline);
            Choices(ModernRuneHollowOutline, s_offOn);
            Text(ModernSpellHollow);
            Choices(ModernSpellHollow, new[] { "row", "hollow" });

            Shown(ModernStoneShelf);
            Text(ModernStoneShelfWidth);
            ModernStoneShelfWidth.Format = UWSettingFormat.Number;

            Text(ModernScroll);
            Choices(ModernScroll, new[] { "modern", "scroll" });
            Text(ModernScrollLines);
            ModernScrollLines.Format = UWSettingFormat.Number;
            Text(ModernScrollWidth);
            ModernScrollWidth.Format = UWSettingFormat.Number;
            Text(ModernMessageLines);
            ModernMessageLines.Format = UWSettingFormat.Number;
            // Its value is shown by the layout editor's own row ("Never", "10 s").
            Text(ModernMessageFade);
        }

        /// <summary>A part shown or not, Shown On / Off - true is the first choice.</summary>
        private static void Shown(UWBoolSettingDef def)
        {
            Text(def);
            Choices(def, new[] { "on", "off" });
            def.Invert = true;
        }
    }
}
