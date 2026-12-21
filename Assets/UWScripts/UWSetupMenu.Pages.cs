using UnityEngine;
using UWDataImport.UWData;
using Defs = UWDataImport.UWData.UWUserSettingsTable;
using Kind = UWDataImport.UWData.UWSetupRow.KindEnum;

/// <summary>
/// THE SETUP BAR'S DIALOGS AS PAGES (cleanup step 8.4, 2026-10-24; section 8.7 of the cleanup plan): each
/// dialog's rows from its title down, as a list the one drawer walks (UWSetupPageDrawer). The places
/// and steps are the numbers the dialogs drew with; the texts, choices, formats and the greying of
/// a row come from its setting's entry (UWUserSettingsTable) where the row is a setting. What hangs
/// from a dialog's bottom edge - a list down to it, Back to default, the flask preview, Done - stays
/// with the dialog's frame (fDrawColoursDialog and the others).
///
/// Built once per bar (Awake): the rows' delegates read the bar's own state (the tab, the key being
/// awaited, the mode the Display dialog shows) when they are drawn.
/// </summary>
public partial class UWSetupMenu
{
    private UWSetupPage mOColoursPage;

    private UWSetupPage mOControlsTabsPage;

    private UWSetupPage mOKeyboardPage;

    private UWSetupPage mOGamepadPage;

    private UWSetupPage mODebugKeysPage;

    private UWSetupPage mOMotionPage;

    private UWSetupPage mODisplayPage;

    private UWSetupPage mOSoundPage;

    private UWSetupPage mOPaletteEffectsPage;

    private UWSetupPage mOFolderPage;

    private UWSetupPage mOGraphicsPage;

    private UWSetupPage mOGamePage;

    /// <summary>The Game window's page, built when the window first opens (issue 49 follow-up, 2026-12-05): its
    /// installation list searches the common folders on every drive, which a start without the window needs not.</summary>
    private UWSetupPage fGamePage
    {
        get
        {
            if (mOGamePage == null)
            {
                System.Diagnostics.Stopwatch lOWatch = System.Diagnostics.Stopwatch.StartNew();

                mOGamePage = fBuildGamePage();
                mdGamePageMs = lOWatch.Elapsed.TotalMilliseconds;
            }

            return mOGamePage;
        }
    }

    private UWSetupPage mOGameplayPage;

    private UWSetupPage mOInterfacePage;

    /// <summary>The mode and the size the Display dialog shows in this pass, read once before its
    /// rows as the dialog always did (in the editor the saved choice, in the game what is on screen).</summary>
    private UWDisplayMode.ModeEnum meShownMode;

    private Vector2Int mOShownSize;

    private void fBuildPages()
    {
        mOColoursPage = fBuildColoursPage();
        mOControlsTabsPage = fBuildControlsTabsPage();
        mOKeyboardPage = fBuildKeyboardPage();
        mOGamepadPage = fBuildGamepadPage();
        mODebugKeysPage = fBuildDebugKeysPage();
        mOMotionPage = fBuildMotionPage();
        mODisplayPage = fBuildDisplayPage();
        mOSoundPage = fBuildSoundPage();
        mOPaletteEffectsPage = fBuildPaletteEffectsPage();
        mOFolderPage = fBuildFolderPage();
        mOGraphicsPage = fBuildGraphicsPage();
        mOGamePage = null;
        mOGameplayPage = fBuildGameplayPage();
        mOInterfacePage = fBuildInterfacePage();
    }

    private static UWSetupRow fTitle(string psId, string psText)
    {
        return new UWSetupRow { Kind = Kind.Title, Id = psId, Text = psText, Advance = 28f };
    }

    private static UWSetupRow fHint(string psId, string psText, float pfGap)
    {
        return new UWSetupRow { Kind = Kind.Hint, Id = psId, Text = psText, Advance = pfGap };
    }

    /// <summary>The hint of a setting, greyed with its row.</summary>
    private static UWSetupRow fHint(UWSettingDef pODef, float pfGap)
    {
        return new UWSetupRow { Kind = Kind.Hint, Id = pODef.HintId, Def = pODef, Advance = pfGap };
    }

    /// <summary>A switch over the page's width.</summary>
    private static UWSetupRow fToggle(UWSettingDef pODef, float pfAdvance)
    {
        return new UWSetupRow { Kind = Kind.Toggle, Id = pODef.LabelId, Def = pODef, Advance = pfAdvance };
    }

    /// <summary>A toggle under a line that names the group (the Interface window's free-pointer windows).</summary>
    private static UWSetupRow fIndentedToggle(UWSettingDef pODef)
    {
        return new UWSetupRow { Kind = Kind.Toggle, Id = pODef.LabelId, Def = pODef, X = ToggleIndent, WidthLess = ToggleIndent, Advance = 30f };
    }

    private const float ToggleIndent = 24f;

    // ------------------------------------------------- Colours

    private UWSetupPage fBuildColoursPage()
    {
        return new UWSetupPage("colours")
            .Add(fTitle("colours.title", UWText.T("setup.colours.title")))
            .Add(fHint("colours.hint", UWText.T("setup.colours.hint"), 8f))
            // The four modes as buttons 155 wide every 160, the one in force in the accent colour; a
            // click on it sets it again.
            .Add(new UWSetupRow
            {
                Kind = Kind.Choices, Id = Defs.ColourMode.LabelId, Def = Defs.ColourMode, Width = 160f * 4f, Height = 28f, Gap = 5f,
                Faced = true, PressCurrent = true, Advance = 40f,
                GetIndex = () => (int)UWColourVision.Mode,
                Choose = piMode => fSetColours(piMode, UWColourVision.Strength, UWColourVision.Brightness, UWColourVision.Contrast)
            })
            .Add(fColourSlider(Defs.ColourStrength, 0f, 1f, 34f,
                pfValue => fSetColours((int)UWColourVision.Mode, pfValue, UWColourVision.Brightness, UWColourVision.Contrast), () => UWColourVision.Strength))
            .Add(fColourSlider(Defs.ColourBrightness, 0.5f, 2f, 34f,
                pfValue => fSetColours((int)UWColourVision.Mode, UWColourVision.Strength, pfValue, UWColourVision.Contrast), () => UWColourVision.Brightness))
            .Add(fColourSlider(Defs.ColourContrast, 0.5f, 2f, 40f,
                pfValue => fSetColours((int)UWColourVision.Mode, UWColourVision.Strength, UWColourVision.Brightness, pfValue), () => UWColourVision.Contrast))
            .Add(fToggle(Defs.MarkPoison, 30f))
            .Add(fHint(Defs.MarkPoison, 0f));
    }

    // ------------------------------------------------- Interface

    /// <summary>
    /// THE INTERFACE WINDOW (2026-11-19, per user: the free pointer's windows had no fitting place): how the interface
    /// looks and behaves in both schemes - the game's texts in the modern font (until then only the key F), the modern
    /// pointer's mode (also the game menu's button) and the windows that come with the free pointer, and the windows'
    /// theme and ground (moved here from Colours, per user). Where things stand stays the layout editor's.
    /// </summary>
    private UWSetupPage fBuildInterfacePage()
    {
        return new UWSetupPage("interface")
            .Add(fTitle("interface.title", UWText.T("setup.interface.title")))
            .Add(fHint("interface.intro", UWText.T("setup.interface.intro"), 14f))
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.texts", Text = UWText.T("setup.interface.texts"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
            // THE GAME'S TEXTS IN THE MODERN FONT, the key F's switch (UWTextLabel caches it, so the row goes through it).
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.ModernFont.LabelId, Def = Defs.ModernFont, Advance = 30f,
                GetOn = () => UWTextLabel.UseModernFont, SetOn = pbOn => UWTextLabel.UseModernFont = pbOn
            })
            .Add(fHint(Defs.ModernFont, 10f))
            // THE MODERN INTERFACE'S FONT (per user 2026-11-19: until then only in the layout editor, which turns the preset
            // to Custom, so Modern and Classic Modular could not reach it; UWUiFonts.Face).
            .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.InterfaceFont.LabelId, Def = Defs.InterfaceFont, ChoiceColumns = FontChoiceColumns, Advance = 30f })
            .Add(fHint(Defs.InterfaceFont, 14f))
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.modern", Text = UWText.T("setup.interface.modern"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
            // THE MODERN POINTER: the right button toggles, or held looks around (UWModernPointer; the game menu too).
            .Add(fToggle(Defs.ModernPointerHold, 30f))
            .Add(fHint(Defs.ModernPointerHold, 10f))
            // WINDOWS THAT OPEN WITH THE FREE POINTER (2026-11-19, a wish from a forum post): each its own switch, off by
            // default (UWModernPointer); the hint under the three. A LINE OF THEIR OWN AND THE THREE INDENTED UNDER IT (per
            // user the same day: three times "Freeing the pointer opens" read long).
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.freeopens", Text = UWText.T("setup.interface.freeopens"), Advance = 28f })
            .Add(fIndentedToggle(Defs.FreeOpensCharacter))
            .Add(fIndentedToggle(Defs.FreeOpensRunes))
            .Add(fIndentedToggle(Defs.FreeOpensBags))
            .Add(fHint(Defs.FreeOpensCharacter, 14f))
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.windows", Text = UWText.T("setup.interface.windows"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
            // THE WINDOWS' THEME (cleanup phase 8d, per user 2026-10-25): Plain, the look of before, or Stone in the
            // application icon's colours, and the Stone theme's ground - greyed under Plain (the entry's EnabledWhen). A
            // choice is saved at once and shows at once, this window included (the entries' OnChange, UWGuiTheme.Changed).
            .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.WindowTheme.LabelId, Def = Defs.WindowTheme, ChoiceColumns = ThemeChoiceColumns, Advance = 30f })
            .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.WindowBackground.LabelId, Def = Defs.WindowBackground, ChoiceColumns = ThemeChoiceColumns, Advance = 30f })
            .Add(fHint(Defs.WindowTheme, 14f))
            // THE COMBAT LOG (Todo 11.11, step L2): off at first; on, it records, the modern scheme has its window and the
            // help its Combat tab in both schemes.
            .Add(fToggle(Defs.CombatLog, 30f))
            .Add(fHint(Defs.CombatLog, 0f));
    }

    /// <summary>The theme rows: the label in the sliders' column (140 wide), the choices from 150.</summary>
    private static readonly UWChoiceColumns ThemeChoiceColumns = new UWChoiceColumns(0f, 140f, 150f, 150f);

    /// <summary>The interface font's row: its label is longer than the theme's.</summary>
    private static readonly UWChoiceColumns FontChoiceColumns = new UWChoiceColumns(0f, 230f, 240f, 240f);

    /// <summary>A colour row: the live value of UWColourVision, set through it with the other two
    /// as they stand. The limits are the dialog's own (0 to 1, 0.5 to 2): the settings table keeps
    /// none for the colour entries.</summary>
    private static UWSetupRow fColourSlider(UWFloatSettingDef pODef, float pfMin, float pfMax, float pfAdvance,
        System.Action<float> pOSet, System.Func<float> pOGet)
    {
        return new UWSetupRow
        {
            Kind = Kind.Slider, Id = pODef.LabelId, Def = pODef, SliderColumns = ColourColumns, Min = pfMin, Max = pfMax, Step = 0f,
            Advance = pfAdvance, Get = pOGet, Set = pOSet
        };
    }

    // ------------------------------------------------- Controls

    /// <summary>TWO TABS (per user, 2026-10-07): the gamepad's buttons are bound on their own
    /// (UWSetupMenu.Gamepad.cs). Not switched while a key is awaited.</summary>
    private UWSetupPage fBuildControlsTabsPage()
    {
        return new UWSetupPage("controls.tabs")
            .Add(new UWSetupRow
            {
                Kind = Kind.Item, Id = "controls.tab.keyboard", Text = UWText.T("setup.controls.tab.keyboard"), Width = 200f, Height = 28f,
                EnabledWhen = () => mOListeningFor == null, IsCurrent = () => !mbControlsGamepadTab, Press = () => mbControlsGamepadTab = false
            })
            .Add(new UWSetupRow
            {
                Kind = Kind.Item, Id = "controls.tab.gamepad", Text = UWText.T("setup.controls.tab.gamepad"), X = 210f, Width = 140f, Height = 28f, Advance = 36f,
                EnabledWhen = () => mOListeningFor == null, IsCurrent = () => mbControlsGamepadTab, Press = () => mbControlsGamepadTab = true
            });
    }

    private UWSetupPage fBuildKeyboardPage()
    {
        return new UWSetupPage("controls.keyboard")
            .Add(fHint("controls.keyboard.hint", UWText.T("setup.controls.keyboard.hint") + " " + UWText.T("setup.controls.clear.hint"), 12f))
            // The easy movement repeats while a key or one of the three arrows under the compass
            // is held. The original's pace is too fast to aim with (per user, 2026-09-21: "one
            // overshoots the target very easily"), and whether that is the game or the DOSBox
            // cycles is open - so it is a setting here. The slider snaps to the same ten
            // milliseconds as the two arrows beside it, so a round value can be hit at all (per
            // user, 2026-09-21: dragging never landed on 250).
            .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.EasyMovementInterval.LabelId, Def = Defs.EasyMovementInterval, SliderColumns = ControlColumns, Advance = 30f })
            // THE MOUSE LOOK'S SPEED of the modern scheme (per user, 2026-10-06: "sehr direkt"),
            // a factor on the tuned default in steps of five per cent, the same row as above.
            .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.MouseLookSpeed.LabelId, Def = Defs.MouseLookSpeed, SliderColumns = ControlColumns, Advance = 30f })
            // THE MOUSE LOOK REVERSED up and down, as the gamepad tab offers for the stick (pull
            // request 3 by krispit-dev, 2026-10-13).
            .Add(fToggle(Defs.MouseInvertY, 30f))
            // THE POINTER'S SPEED in the running game, where the mouse moves the game's own pointer by
            // its counts without the system's acceleration (UWPointer, per user 2026-10-25): 25 to 400
            // per cent, 100 one count per screen pixel; the same row as the look speed, its hint below.
            .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.PointerSpeed.LabelId, Def = Defs.PointerSpeed, SliderColumns = ControlColumns, Advance = 30f })
            .Add(fHint(Defs.PointerSpeed, 8f))
            // THE SLOW-WALK KEY held or switched (issue 4, 2026-10-21).
            .Add(fToggle(Defs.WalkSlowToggle, 30f));
    }

    /// <summary>THE DEBUG KEYS' SECTION under the keyboard's keys (per user, 2026-11-05): a line, the
    /// switch and its hint; the keys follow, greyed while it is off (fDrawControlsDialog).</summary>
    private UWSetupPage fBuildDebugKeysPage()
    {
        return new UWSetupPage("controls.debug")
            .Add(new UWSetupRow { Kind = Kind.Space, Id = "controls.debug.space", Advance = 10f })
            .Add(new UWSetupRow { Kind = Kind.Separator, Id = "controls.debug.separator", Height = 1f, Advance = 8f })
            .Add(fToggle(Defs.DebugKeys, 30f))
            .Add(fHint(Defs.DebugKeys, 8f));
    }

    private UWSetupPage fBuildGamepadPage()
    {
        return new UWSetupPage("controls.gamepad")
            .Add(fHint("controls.gamepad.hint", UWText.T("setup.controls.gamepad.hint") + " " + UWText.T("setup.controls.clear.hint"), 12f))
            // THE BUTTON NAMES: chosen here, never detected (per user: a PlayStation controller often
            // reports as an Xbox one through Steam or DS4Windows).
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.GamepadButtonStyle.LabelId, Def = Defs.GamepadButtonStyle, ChoiceColumns = WideChoiceColumns,
                Advance = 32f, GetIndex = () => (int)UWGamepad.ButtonStyle
            })
            // THE STICK'S LOOK SPEED, the same row as the mouse's on the other tab (the same step of
            // five per cent, from the settings table since cleanup 8.2).
            .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.StickLookSpeed.LabelId, Def = Defs.StickLookSpeed, SliderColumns = ControlColumns, Advance = 32f })
            // THE STICKS: swapped for left-handed players, the look reversed up and down. The
            // sticks' presses go with them where the player has not changed them (UWKeyBindings);
            // the swap puts the bindings anew (the entry's OnChange).
            .Add(new UWSetupRow { Kind = Kind.Toggle, Id = Defs.GamepadSwapSticks.LabelId, Def = Defs.GamepadSwapSticks, Width = 300f })
            .Add(new UWSetupRow { Kind = Kind.Toggle, Id = Defs.StickInvertY.LabelId, Def = Defs.StickInvertY, X = 310f, WidthLess = 310f, Advance = 32f })
            // THE BUTTON HINTS in the modern interface (per user, 2026-10-08).
            .Add(fToggle(Defs.GamepadButtonHints, 32f))
            // THE DEADZONES, one per physical stick (per user, 2026-10-08: sooner or later every
            // controller drifts), with the stick's deflection right now beside them - at rest that
            // is the drift, and the deadzone goes a little above it.
            .Add(fDeadzoneRow(Defs.LeftStickDeadzone, true))
            .Add(fDeadzoneRow(Defs.RightStickDeadzone, false))
            .Add(new UWSetupRow { Kind = Kind.Space, Advance = 4f });
    }

    // ------------------------------------------------- Motion

    /// <summary>The motion dialog's rows, inside its scroll view; the choice and strength rows
    /// measure from 8 left of the text and are 16 wider (the panel lORows of before).</summary>
    private UWSetupPage fBuildMotionPage()
    {
        return new UWSetupPage("motion")
            .Add(fTitle("motion.title", UWText.T("setup.motion.title")))
            .Add(fHint("motion.hint", UWText.T("setup.motion.hint"), 10f))
            .Add(fMotionChoice(Defs.MotionSmoothing))
            .Add(fHint(Defs.MotionSmoothing, 10f))
            // THE SMOOTH RAMP (per user, 2026-10-06: "die Verzoegerung beim Anlaufen und Abbremsen
            // wirken dagegen"): how long starting and stopping take in Smooth. Greyed under Original
            // (per user: a setting without effect is greyed), as the fps row is under Smooth.
            .Add(fMotionChoice(Defs.SmoothRampTicks))
            .Add(fHint(Defs.SmoothRampTicks, 10f))
            // MODERN'S RAMP (decision 4 of the motor plan): its own value, at once by default; the
            // row stands in place of Smooth's while Modern is chosen.
            .Add(fMotionChoice(Defs.ModernRampTicks))
            .Add(fHint(Defs.ModernRampTicks, 10f))
            // The picture belongs to Original: Smooth is always even (greyed otherwise).
            .Add(fMotionChoice(Defs.MotionViewStepped))
            .Add(fHint(Defs.MotionViewStepped, 10f))
            .Add(fMotionChoice(Defs.OriginalFrameTicks))
            .Add(fHint(Defs.OriginalFrameTicks, 12f))
            .Add(new UWSetupRow { Kind = Kind.Separator, Id = "motion.separator", Height = 1f, Advance = 8f })
            // THE HEAD BOB AND THE WEAPON'S JITTER (UWHeadBobRules), three ways each (per user,
            // 2026-09-23): Off for everyone who cannot take it, Original, Smooth - ours - with a
            // strength slider under it.
            .Add(fMotionChoice(Defs.HeadBobMode))
            .Add(fStrengthRow(Defs.HeadBobStrength))
            .Add(fMotionChoice(Defs.WeaponJitterMode))
            .Add(fStrengthRow(Defs.WeaponJitterStrength))
            // THE SWIMMER'S VIEW (UWSwimViewRules), the same three ways (per user, 2026-10-15).
            .Add(fMotionChoice(Defs.SwimViewMode))
            .Add(fStrengthRow(Defs.SwimViewStrength))
            .Add(fHint("motion.bob.hint", UWText.T("setup.motion.bob.hint"), 0f));
    }

    /// <summary>A label and its choices (Original / Smooth, the ramp, the frame rate, the modes):
    /// the label at 8, 100 wide, the choices from 108 over the panel less 116.</summary>
    private static UWSetupRow fMotionChoice(UWSettingDef pODef)
    {
        return new UWSetupRow
        {
            Kind = Kind.ChoiceRow, Id = pODef.LabelId, Def = pODef, X = -8f, WidthLess = -16f, ChoiceColumns = MotionChoiceColumns, Advance = 30f
        };
    }

    /// <summary>The strength row under a Smooth setting: ten to a hundred per cent in steps of
    /// five like the volumes, so the file is written only when a step changes and not on every
    /// frame of the drag. The limits and the step are the setting's (0.1 to 1 by 0.05 for all
    /// three); the row is there only while its mode is Smooth (the entry's VisibleWhen).</summary>
    private static UWSetupRow fStrengthRow(UWFloatSettingDef pODef)
    {
        return new UWSetupRow
        {
            Kind = Kind.Slider, Id = pODef.LabelId, Def = pODef, X = -8f, WidthLess = -16f, SliderColumns = StrengthColumns,
            Indent = true, Clamp = true, Advance = 30f
        };
    }

    // ------------------------------------------------- Display

    private UWSetupPage fBuildDisplayPage()
    {
        return new UWSetupPage("display")
            .Add(fTitle("display.title", UWText.T("setup.display.title")))
            .Add(new UWSetupRow
            {
                Kind = Kind.Hint, Id = "display.hint", MinHeight = 40f, Advance = 4f,
                TextOf = () => Application.isEditor
                    ? UWText.T("setup.display.hint.editor")
                    : UWText.T("setup.display.hint")
            })
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.DisplayMode.LabelId, Def = Defs.DisplayMode, ChoiceColumns = DisplayModeColumns, Height = 28f,
                Advance = 40f, GetIndex = () => (int)meShownMode,
                Choose = piMode => UWDisplayMode.Apply((UWDisplayMode.ModeEnum)piMode, fSizeForMode((UWDisplayMode.ModeEnum)piMode, mOShownSize))
            })
            // VERTICAL SYNC AND THE FRAME LIMIT (UWFrameRateRules, per user 2026-11-29): at once and kept; the limit greyed
            // while vertical sync is on, which sets the pace itself.
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.VSync.LabelId, Def = Defs.VSync, Advance = 30f,
                GetOn = () => UWUserSettings.VSync,
                SetOn = pbOn =>
                {
                    UWUserSettings.VSync = pbOn;
                    UWUserSettings.Save();
                }
            })
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.FrameRateLimit.LabelId, Def = Defs.FrameRateLimit, ChoiceColumns = DisplayModeColumns, Height = 28f,
                Advance = 32f, EnabledWhen = () => !UWUserSettings.VSync,
                GetIndex = () => UWFrameRateRules.IndexOf(UWUserSettings.FrameRateLimit),
                Choose = piAt =>
                {
                    UWUserSettings.FrameRateLimit = UWFrameRateRules.Limits[piAt];
                    UWUserSettings.Save();
                }
            })
            .Add(new UWSetupRow { Kind = Kind.Hint, Id = Defs.FrameRateLimit.HintId, Def = Defs.FrameRateLimit, Advance = 10f,
                EnabledWhen = () => !UWUserSettings.VSync })
            // "Resolution" before the list the dialog draws, in the same column as "Mode".
            .AddColumnLabel(UWText.T("setup.display.resolution"), 110f);
    }

    // ------------------------------------------------- Sound

    private UWSetupPage fBuildSoundPage()
    {
        return new UWSetupPage("sound")
            .Add(fTitle("sound.title", UWText.T("setup.sound.title")))
            .Add(fHint("sound.hint", UWText.T("setup.sound.hint"), 8f))
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.MusicEnabled.LabelId, Def = Defs.MusicEnabled, Width = 220f,
                GetOn = () => UWSoundOptions.MusicEnabled, SetOn = pbOn => UWSoundOptions.MusicEnabled = pbOn
            })
            .Add(fVolumeRow(Defs.MusicVolume, 38f, () => UWSoundOptions.MusicVolume, pfValue => UWSoundOptions.MusicVolume = pfValue))
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.SoundEnabled.LabelId, Def = Defs.SoundEnabled, Width = 220f,
                GetOn = () => UWSoundOptions.SoundEnabled, SetOn = pbOn => UWSoundOptions.SoundEnabled = pbOn
            })
            .Add(fVolumeRow(Defs.SoundVolume, 44f, () => UWSoundOptions.SoundVolume, pfValue => UWSoundOptions.SoundVolume = pfValue))
            // THE MUSIC DEVICE (UWMusicDeviceId). General MIDI plays the MT-32 version on the
            // soundfont that ships with the game, the MT-32 on Munt's emulation with the player's
            // own ROMs. AdLib is always there; the other two are greyed without their sound.
            .Add(new UWSetupRow { Kind = Kind.Info, Id = Defs.MusicDevice.LabelId, Def = Defs.MusicDevice, Width = 220f, Look = UWSetupRow.LookEnum.Heading })
            .Add(new UWSetupRow
            {
                Kind = Kind.Choices, Id = Defs.MusicDevice.LabelId + ".choices", Def = Defs.MusicDevice, X = 230f, WidthLess = 230f, Gap = 4f, Advance = 36f,
                EnabledChoices = () => 1 | (mbGeneralMidiShown ? 2 : 0) | (mOMt32RomsShown != null ? 4 : 0)
            })
            .Add(fHint(Defs.MusicDevice, 6f))
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "sound.mt32roms", Draw = fDrawRomLine })
            // MUSIC FROM RECORDINGS (UWMusicRecordings, 2026-10-27): the player's own files in
            // place of the device, piece by piece.
            .Add(fToggle(Defs.MusicRecordings, 32f))
            // The hint names the running game's folder and pieces (per user 2026-11-19: in the second game it named
            // UW1/Music and the first game's numbers).
            .Add(new UWSetupRow
            {
                Kind = Kind.Hint, Id = Defs.MusicRecordings.HintId, Def = Defs.MusicRecordings, Advance = 6f,
                TextOf = () => UWText.T(UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2
                    ? "setting.MusicRecordings.hint.uw2" : Defs.MusicRecordings.HintId)
            })
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "sound.recordings", Draw = fDrawRecordingLine });
    }

    /// <summary>One volume right of its switch, greyed while the switch is off (the entry's
    /// EnabledWhen): a slider that snaps to the same five per cent its two arrows move by (the
    /// setting's step, UWSoundOptions.VolumeStep), and the value in per cent beside it. Set
    /// through UWSoundOptions, which saves it once it changes.</summary>
    private static UWSetupRow fVolumeRow(UWFloatSettingDef pODef, float pfAdvance, System.Func<float> pOGet, System.Action<float> pOSet)
    {
        return new UWSetupRow
        {
            Kind = Kind.Slider, Id = pODef.LabelId, Def = pODef, X = 230f, WidthLess = 230f, SliderColumns = VolumeColumns, Clamp = true,
            Advance = pfAdvance, Get = pOGet, Set = pOSet
        };
    }

    /// <summary>The MT-32 ROMs found, or why none, and the button that opens their folder - 140 wide,
    /// on the kit as wide as its text needs (2026-10-24), the line left of it 10 short of it. Drawn
    /// through the drawer the Sound window is drawn with (the pass's, cleanup 8b.2).</summary>
    private float fDrawRomLine(float pfLeft, float pfTop, float pfInner)
    {
        UWDataImport.Audio.UWMt32MusicDriver.RomSet lORoms = mOMt32RomsShown;
        string lsRomState = lORoms != null ? UWText.F("setup.sound.mt32_roms", lORoms.Description) : UWText.F("setup.sound.mt32_problem", msMt32ProblemShown);

        return fDrawFolderLine(pfLeft, pfTop, pfInner, lsRomState, UWAudioMixer.Mt32RomFolder);
    }

    /// <summary>How many pieces have a recording, and the button that opens their folder - laid
    /// out as the ROM line.</summary>
    private float fDrawRecordingLine(float pfLeft, float pfTop, float pfInner)
    {
        int liCount = miRecordingsShown;
        string lsState = liCount > 0 ? UWText.F("setup.sound.recordings", liCount) : UWText.T("setup.sound.recordings_none");

        return fDrawFolderLine(pfLeft, pfTop, pfInner, lsState, UWAudioMixer.RecordingFolder);
    }

    // THE SOUND WINDOW'S FILES, LOOKED AT WHEN IT OPENS (2026-12-05, file accesses reviewed per user): the soundfont, the
    // MT-32 ROMs' folder and the recordings' folder were asked every frame while the window showed. Looked at again when
    // the program gets the focus back (OnApplicationFocus), so ROMs or recordings put in through "Open folder" show on the
    // way back from the file manager.

    private bool mbGeneralMidiShown;

    private UWDataImport.Audio.UWMt32MusicDriver.RomSet mOMt32RomsShown;

    private string msMt32ProblemShown;

    private int miRecordingsShown;

    private void fLookAtSoundFiles()
    {
        mbGeneralMidiShown = UWAudioMixer.IsGeneralMidiAvailable;
        mOMt32RomsShown = UWAudioMixer.Mt32Roms;
        msMt32ProblemShown = mOMt32RomsShown == null ? UWAudioMixer.Mt32Problem : null;
        miRecordingsShown = UWAudioMixer.RecordingCount;
    }

    /// <summary>What "Make portable" answered, shown in the line until the window is closed.</summary>
    private static string msPortableAnswer;

    /// <summary>The portable folder (UWUserFolder): in use with its Open folder button, or offered with a
    /// Make portable button that writes portable.txt and copies the settings over, for the next start.</summary>
    private float fDrawPortableLine(float pfLeft, float pfTop, float pfInner)
    {
        if (UWUserFolder.ProgramFolder == null)
            return pfTop;

        if (UWUserFolder.IsPortable)
            return fDrawFolderLine(pfLeft, pfTop, pfInner, UWText.T("setup.game.portable"), UWUserFolder.Path, 0f, UWText.T("setup.game.open_userdata"));

        IUWRows lORows = mOPassRows;
        string lsMake = UWText.T("setup.game.make_portable");
        float lfButton = lORows.FitWidth(lsMake, 140f);
        string lsState = msPortableAnswer
            ?? (UWUserFolder.Problem != null ? UWText.F("setup.game.portable_problem", UWUserFolder.Problem) : UWText.T("setup.game.user_folder"));

        lORows.Info(new Rect(pfLeft, pfTop, pfInner - (lfButton + 10f), 26f), lsState, UWRowInfoEnum.Heading);

        if (msPortableAnswer == null && lORows.Action(new Rect(pfLeft + pfInner - lfButton, pfTop, lfButton, 26f), lsMake))
        {
            string lsError = UWUserFolder.MakePortable();

            msPortableAnswer = lsError == null ? UWText.T("setup.game.portable_restart") : UWText.F("setup.game.portable_failed", lsError);
            Debug.Log("[Portable] " + (lsError == null ? "made portable: " + UWUserFolder.PortableFolder + ", in force at the next start" : "not made portable: " + lsError));
        }

        return pfTop + FolderLineAdvance;
    }

    /// <summary>A state line and the button that opens psFolder (made if it is missing); the next
    /// row starts 36 lower (the line is 26 high). Until 2026-10-27 the ROM line was the window's
    /// last and returned its own top, which put the recordings' switch onto it (per user).</summary>
    private float fDrawFolderLine(float pfLeft, float pfTop, float pfInner, string psState, string psFolder, float pfTextKept = 0f,
        string psButton = null)
    {
        IUWRows lORows = mOPassRows;
        string lsOpen = psButton ?? UWText.T("setup.sound.open_folder");
        float lfButton = lORows.FitWidth(lsOpen, 140f);
        // The button at the right edge; pfTextKept more room taken from the text for a button left of it
        // (the mods line's log button; per user, 2026-11-09: kept at the edge the two lay on each other).
        lORows.Info(new Rect(pfLeft, pfTop, pfInner - (lfButton + 10f) - pfTextKept, 26f), psState, UWRowInfoEnum.Heading);

        if (lORows.Action(new Rect(pfLeft + pfInner - lfButton, pfTop, lfButton, 26f), lsOpen))
            fOpenFolder(psFolder);

        return pfTop + FolderLineAdvance;
    }

    /// <summary>Opens a folder in the system's file manager, made first if it is missing.</summary>
    private static void fOpenFolder(string psFolder)
    {
        try
        {
            System.IO.Directory.CreateDirectory(psFolder);
            Application.OpenURL((psFolder.StartsWith("/") ? "file://" : "file:///") + psFolder.Replace('\\', '/'));
        }
        catch (System.Exception lOError)
        {
            Debug.LogWarning("Folder not opened (" + psFolder + "): " + lOError.Message);
        }
    }

    /// <summary>A folder line's height, 26, and the gap under it.</summary>
    private const float FolderLineAdvance = 36f;

    // ------------------------------------------------- Palette effects

    /// <summary>The palette dialog's rows under its title row (which carries the drag handle and
    /// Done): the presets, the five effects in half shade steps up to UWPaletteEffects' maxima (the
    /// settings table keeps no limits for them), the grime's tones, Glow and Light sources.</summary>
    private UWSetupPage fBuildPaletteEffectsPage()
    {
        return new UWSetupPage("palette")
            .Add(new UWSetupRow
            {
                Kind = Kind.Hint, Id = "palette.hint", Advance = 10f,
                TextOf = () => UWGraphicsDetail.Mode == UWGraphicsDetail.ModeEnum.Palette
                    ? UWText.T("setup.palette.hint")
                    : UWText.T("setup.palette.hint.not_low")
            })
            // THE PRESETS (UWPaletteEffects.ApplyPreset): one click sets every effect; Own lights up
            // when the sliders hold something else.
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = "palette.preset", Text = UWText.T("setup.palette.preset"), Choices = System.Array.ConvertAll(msPresetIds, UWText.T),
                ChoiceColumns = WideChoiceColumns, Advance = 38f,
                GetIndex = () => (int)UWPaletteEffects.CurrentPreset, Choose = piPreset => UWPaletteEffects.ApplyPreset((UWPaletteEffects.PresetEnum)piPreset)
            })
            .Add(fEffectRow(Defs.PaletteAmbientOcclusion, UWPaletteEffects.MaxAmbientOcclusion))
            .Add(fHint(Defs.PaletteAmbientOcclusion, 10f))
            .Add(fEffectRow(Defs.PaletteGrime, UWPaletteEffects.MaxGrime))
            // The grime's colour (UWGrimeTint): four buttons, the current one in the accent colour.
            .Add(new UWSetupRow { Kind = Kind.Choices, Id = Defs.PaletteGrimeTone.LabelId, Def = Defs.PaletteGrimeTone, X = 230f, WidthLess = 230f, Advance = 28f })
            .Add(fHint(Defs.PaletteGrime, 10f))
            .Add(fEffectRow(Defs.PaletteDepth, UWPaletteEffects.MaxDepth))
            .Add(fHint(Defs.PaletteDepth, 10f))
            .Add(fEffectRow(Defs.PaletteCavity, UWPaletteEffects.MaxRelief))
            .Add(fHint(Defs.PaletteCavity, 10f))
            .Add(fEffectRow(Defs.PaletteGroundShadows, UWPaletteEffects.MaxGroundShadows))
            .Add(fHint(Defs.PaletteGroundShadows, 10f))
            .Add(fToggle(Defs.PaletteGlow, 32f))
            .Add(fToggle(Defs.PaletteLightSources, 28f))
            .Add(fHint(Defs.PaletteLightSources, 0f));
    }

    /// <summary>One effect: its name, a strength in shade steps from 0 to the maximum in half steps
    /// with the value beside it ("Off" at 0); stored and the file written once a step changes, not
    /// every frame.</summary>
    private static UWSetupRow fEffectRow(UWFloatSettingDef pODef, float pfMax)
    {
        return new UWSetupRow
        {
            Kind = Kind.Slider, Id = pODef.LabelId, Def = pODef, SliderColumns = EffectColumns, Min = 0f, Max = pfMax, Step = EffectStep,
            Clamp = true, Advance = 28f
        };
    }

    // ------------------------------------------------- Folder

    /// <summary>The folder dialog's rows from the title to the path: the folders found, a button per
    /// drive, Up and the path to type in. The list of the folder, the status and the buttons hang
    /// from the dialog's bottom edge (fDrawFolderDialog).</summary>
    private UWSetupPage fBuildFolderPage()
    {
        return new UWSetupPage("folder")
            .Add(fTitle("folder.title", UWText.T("setup.folder.title")))
            .Add(new UWSetupRow
            {
                Kind = Kind.Hint, Id = "folder.hint", MinHeight = 22f, Advance = 8f,
                TextOf = () => UWText.T(mbFolderOfSecondGame ? "setup.folder.hint2" : "setup.folder.hint")
            })
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.found", Draw = fDrawFoundFolders })
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.drives", Draw = fDrawDrives })
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.path", Draw = fDrawPathRow });
    }

    // ------------------------------------------------- Graphics

    /// <summary>The four detail levels, short, by LevelEnum; the hint under them says what each is (the
    /// drop-down menu's items said it in one line each: "Low - original palette" and so on). The last,
    /// VeryHigh, reads Custom since cleanup 8d.3 (per user, 2026-10-25): the viewer's own values.</summary>
    private static readonly string[] msModeIds = { "setup.graphics.mode.palette", "setup.graphics.mode.colours", "setup.graphics.mode.remastered" };

    /// <summary>The Graphics window's detail row and the Game window's scheme row: the label 80
    /// wide, the choices over the rest (four of 110 for the levels).</summary>
    private static readonly UWChoiceColumns WindowChoiceColumns = new UWChoiceColumns(0f, 80f, 80f, 80f);

    /// <summary>The detail row's Custom (VeryHigh), bit 3: a text, no choice (UWSetupRow.TextOnlyChoices).</summary>
    private const int OwnEffectsTextOnly = 1 << (int)UWGraphicsDetail.EffectsEnum.Own;

    private UWSetupPage fBuildGraphicsPage()
    {
        return new UWSetupPage("graphics")
            .Add(fTitle("graphics.title", UWText.T("setup.graphics.title")))
            // THE TWO AXES (per user, 2026-10-30, UWGraphicsDetail): the mode, and the effects, set the same
            // way in every mode. OWN is only a text, as Custom was since cleanup 8d.3: lit while the
            // viewer's own values are in force, no click - "Effects..." below sets it and opens their
            // window. The current choice in the accent colour; a click on it sets it again.
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = "graphics.mode", Text = UWText.T("setup.graphics.mode"), Choices = System.Array.ConvertAll(msModeIds, UWText.T),
                ChoiceColumns = WindowChoiceColumns, PressCurrent = true, Advance = 34f,
                GetIndex = () => (int)UWGraphicsDetail.Mode, Choose = piMode => UWGraphicsDetail.SetMode((UWGraphicsDetail.ModeEnum)piMode)
            })
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = "graphics.effects", Text = UWText.T("setup.graphics.effects"), Choices = System.Array.ConvertAll(msPresetIds, UWText.T),
                ChoiceColumns = WindowChoiceColumns, TextOnlyChoices = OwnEffectsTextOnly, PressCurrent = true, Advance = 34f,
                GetIndex = () => (int)UWGraphicsDetail.Effects, Choose = piEffects => UWGraphicsDetail.SetEffects((UWGraphicsDetail.EffectsEnum)piEffects)
            })
            .Add(fHint("graphics.mode.hint", UWText.T("setup.graphics.mode.hint"), 10f))
            // The one window of the mode's effects, the palette renderer's dialog (UWPaletteEffects) or the
            // effects window (UWEffectsScreen).
            .Add(new UWSetupRow
            {
                Kind = Kind.Action, Id = "graphics.effects.open", Text = UWText.T("setup.graphics.effects.open"), Width = 200f, Height = 30f,
                Advance = 40f, Press = fOpenModeEffects
            })
            .Add(new UWSetupRow { Kind = Kind.Separator, Id = "graphics.separator", Height = 1f, Advance = 8f })
            // THE 4:3 SWITCH lives here and not under Game (per user, 2026-09-22): it changes how
            // the picture looks, like the detail levels above it, and takes effect at once - the
            // game camera is set up anew every frame and every 320x200 frame follows it in
            // LateUpdate (UWPixelAspectFrame). The Game menu keeps what concerns the program. The
            // classic screen is always at 4:3 since 2026-10-10 (per user); the place is the classic
            // frame's widescreen now (UWClassicWide).
            .Add(fToggle(Defs.ClassicWidescreen, 30f))
            // The view angle's row under the widescreen switch (UWViewAngle), measured from 8 left
            // of the text as in the menu.
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.ViewAngle.LabelId, Draw = fDrawViewAngle })
            // The 3D view's gamma under it in the same columns (UWViewGamma; issue 9, 2026-10-30), and
            // a line on what it does.
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.ViewGamma.LabelId, Draw = fDrawViewGamma })
            .Add(fHint(Defs.ViewGamma, 10f))
            // The dither pattern's grain (UWShadePalette.GetDitherCell) in the same columns: here since
            // 2026-10-30 per user, it works in the palette mode and in demastering alike.
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.PaletteDitherCell.LabelId, Draw = fDrawDitherCell })
            .Add(fHint(Defs.PaletteDitherCell, 10f))
            // The world at the original's resolution (UWWorldResolution), asked for on Reddit
            // (2026-10-07): it takes effect at once as well, the interface stays sharp.
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.OriginalWorldResolution.LabelId, Def = Defs.OriginalWorldResolution, Advance = 30f,
                GetOn = () => UWWorldResolution.Enabled, SetOn = pbOn => UWWorldResolution.Enabled = pbOn
            })
            // The multiple's slider under the switch while it is on, and a line on the locked 4x
            // while the window is too small for it.
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.OriginalWorldResolutionFactor.LabelId, Draw = fDrawResolutionFactor });
    }

    private float fDrawViewAngle(float pfLeft, float pfTop, float pfInner)
    {
        fViewAngleRow(new Rect(pfLeft - 8f, 0f, pfInner + 16f, 0f), pfTop);

        return pfTop + 30f;
    }

    private float fDrawViewGamma(float pfLeft, float pfTop, float pfInner)
    {
        fViewGammaRow(new Rect(pfLeft - 8f, 0f, pfInner + 16f, 0f), pfTop);

        return pfTop + 30f;
    }

    private float fDrawDitherCell(float pfLeft, float pfTop, float pfInner)
    {
        fDitherCellRow(new Rect(pfLeft - 8f, 0f, pfInner + 16f, 0f), pfTop);

        return pfTop + 30f;
    }

    private float fDrawResolutionFactor(float pfLeft, float pfTop, float pfInner)
    {
        if (!UWWorldResolution.Enabled)
            return pfTop;

        bool lbMaxLocked = !UWWorldResolution.IsMaxFactorAllowed;

        fWorldResolutionFactorRow(new Rect(pfLeft - 8f, 0f, pfInner + 16f, 0f), pfTop, lbMaxLocked);

        return pfTop + (lbMaxLocked ? 60f : 30f);
    }

    // ------------------------------------------------- Game

    private UWSetupPage fBuildGamePage()
    {
        UWSetupPage lOPage = new UWSetupPage("game")
            .Add(fTitle("game.title", UWText.T("setup.game.title")))
            // THE GAME (UW2 plan phase 0 step 5, 2026-10-28): the games the installation holds; a
            // choice starts the scene again with it (UWGameSwitch). From the main menu only, as the
            // folder: in a running game it would end the game unasked.
            .Add(fGameRow())
            .Add(fHint(Defs.Game, 8f))
            .Add(fSaveFolderRow())
            .Add(fHint(Defs.SaveFolder, 8f));

        // THE INSTALLATIONS FOUND for the running game, by store, and the save folder in use (2026-11-12,
        // UWSetupMenu.Installations.cs). They replace the buttons "Game folder..." and "Folder of Ultima Underworld II...":
        // the second game's choice is its own folder, as that button's was (per user, 2026-10-31). Chosen only from the
        // main menu (and on the first-run screen, where the folder dialog is the one way on): in the game (the bar over
        // the in-game menus since 2026-10-06) a new folder would mean a new game.
        fAddInstallationRows(lOPage);

        return lOPage
            // THE MOD FOLDER (Docs/WIDESCREEN-WEAPONS-PLAN.md step 1, 2026-11-09): how many mods it holds and
            // the button that opens it (made if missing), as the MT-32 ROMs' line - here until the Mods
            // window takes it over.
            // PORTABLE (per user, 2026-11-09): everything of the port's in UserData beside the program
            // (UWUserFolder) - shown when it is, offered when it is not. Not in the editor.
            .Add(new UWSetupRow { Kind = Kind.Custom, Id = "game.portable", Draw = fDrawPortableLine })
            // THE CONTROL SCHEME WITHOUT A KEY (per user, 2026-10-09: a small keyboard could not reach Shift+F2) stood
            // here until 2026-11-09; it is the switch at the bar's right end now (fDrawSchemeSwitch).
            // THE WHOLE OPENING AT STARTUP: the two company logos, the animated title and the
            // intro. Off it goes straight to the main menu, which is what one wants while testing
            // (per user, 2026-09-22). It takes effect at the next start.
            .Add(fToggle(Defs.ShowOpeningSequence, 30f))
            // SUBTITLES WITH THE RECORDINGS (per user, 2026-11-08): Auto shows them where the language
            // translates the cutscene's texts (UWCutsceneSubtitles).
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.CutsceneSubtitles.LabelId, Def = Defs.CutsceneSubtitles, ChoiceColumns = WindowChoiceColumns,
                Advance = 30f
            })
            .Add(fHint(Defs.CutsceneSubtitles, 0f))
            // KEEP RUNNING WITHOUT THE FOCUS (per user, 2026-09-28: for idle tests beside the
            // original, but everyone should decide for themselves). Takes effect at once (the
            // facade's setter applies it).
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.RunInBackground.LabelId, Def = Defs.RunInBackground, Advance = 30f,
                GetOn = () => UWUserSettings.RunInBackground,
                SetOn = pbOn =>
                {
                    UWUserSettings.RunInBackground = pbOn;
                    UWUserSettings.Save();
                }
            })
            // A NEWER RELEASE (GitHub issue 36, per user 2026-11-11): opt-in, off by default, no question asked.
            .Add(new UWSetupRow
            {
                Kind = Kind.Toggle, Id = Defs.CheckForUpdates.LabelId, Def = Defs.CheckForUpdates, Advance = 30f,
                GetOn = () => UWUserSettings.CheckForUpdates,
                SetOn = pbOn =>
                {
                    UWUserSettings.CheckForUpdates = pbOn;
                    UWUserSettings.Save();
                }
            })
            .Add(fHint(Defs.CheckForUpdates, 0f))
            // The bug fixes, the exploits and choosing the attributes moved to the Gameplay window on
            // 2026-11-08 (fBuildGameplayPage, per user).
            // THE LANGUAGE (translation wave 1, 2026-10-26; decided by the user that day): English and
            // every language found in the Languages folder beside the game (UWLanguage.Available,
            // listed when the page is built), kept for the next start - and since translation step 3R
            // (per user, the same day) put in force AT ONCE (UWLanguage.Switch): the port's texts, the
            // game's texts laid over the data, every window and HUD part taking its texts anew. At the
            // next start the command line and UR_LANGUAGE still come first.
            .Add(fLanguageRow())
            .Add(fHint(Defs.Language, 0f));
    }

    /// <summary>
    /// THE GAMEPLAY WINDOW (2026-11-08, per user): how the game plays, in two sections under one line that says
    /// off is always the original - AS THE ORIGINAL (the bug fixes, the exploits; later more of the rule set's
    /// switches) and AIDS (what the help shows of the mantras and spells, choosing the attributes; the lizard
    /// words of issue 20 to come). Each row keeps its hint; the settings' keys did not move.
    /// </summary>
    private UWSetupPage fBuildGameplayPage()
    {
        return new UWSetupPage("gameplay")
            .Add(fTitle("gameplay.title", UWText.T("setup.gameplay.title")))
            .Add(fHint("gameplay.intro", UWText.T("setup.gameplay.intro"), 14f))
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.original", Text = UWText.T("setup.gameplay.original"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
            // FIX THE ORIGINAL'S BUGS THAT CAN COST THE GAME (bug plan, per user 2026-11-03: one option, on by
            // default): the deviation switches together, a rules.json key still decides one. Takes effect at the next
            // start or load, when the session's rules are made.
            .Add(fToggle(Defs.FixOriginalBugs, 30f))
            .Add(fHint(Defs.FixOriginalBugs, 10f))
            // REMOVE THE ORIGINAL'S HARMLESS EXPLOITS (per user 2026-11-07: an option of its own, off by default):
            // the debris that keeps a potion's spell. Takes effect at the next start or load, as the bug option.
            .Add(fToggle(Defs.RemoveExploits, 30f))
            .Add(fHint(Defs.RemoveExploits, 6f))
            // WHEN THE TWO TAKE EFFECT, set apart in the accent colour (per user 2026-12-18: the session's rules are made
            // at a start or load only, UWLevelLoader.ApplyRules; the hints no longer say it each).
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.next_load", Text = UWText.T("setup.gameplay.next_load"), Look = UWSetupRow.LookEnum.Accent, Advance = 30f })
            .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.aids", Text = UWText.T("setup.gameplay.aids"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
            // EVERY MANTRA AND SPELL IN THE HELP (GitHub issue 19, 2026-11-08): off the help shows what the
            // character has learned (UWKnowledge); at once.
            .Add(fToggle(Defs.KnowledgeShowAll, 30f))
            .Add(fHint(Defs.KnowledgeShowAll, 10f))
            // THE AUTOMATIC KEY of the modern scheme and its key at the crosshair, one switch (2026-11-19, a wish from a
            // forum post, one switch per user): off the key is used by hand as in the original; at once.
            .Add(fToggle(Defs.AutoKey, 30f))
            .Add(fHint(Defs.AutoKey, 10f))
            // THE LIZARD WORDS (GitHub issue 20, 2026-11-08): their meanings in brackets in the lizardmen's
            // conversations - the words Murgo has mimed, or all; at once.
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.LizardWords.LabelId, Def = Defs.LizardWords, ChoiceColumns = WindowChoiceColumns, Advance = 30f
            })
            .Add(fHint(Defs.LizardWords, 10f))
            // DEAL THE ATTRIBUTE POINTS AT CHARACTER CREATION ONESELF (per user, 2026-10-01: for
            // those who do not like their values to depend on luck; off by default). Takes effect at
            // the next character creation.
            .Add(fToggle(Defs.ManualAttributes, 30f))
            // A SKILL RAISE'S CHANCE POINT always or never (per user, 2026-11-08: Highest saves the reloading
            // before a shrine, like the attributes above; Fixed stops it). At once.
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.SkillRaises.LabelId, Def = Defs.SkillRaises, ChoiceColumns = WindowChoiceColumns, Advance = 30f
            })
            .Add(fHint(Defs.SkillRaises, 10f))
            // THE ICE GRIP (per user 2026-11-14): the second game's ice, for every motion mode; at once.
            .Add(new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.IceGrip.LabelId, Def = Defs.IceGrip, ChoiceColumns = WindowChoiceColumns, Advance = 30f
            })
            .Add(fHint(Defs.IceGrip, 10f))
            // WALK THROUGH PEACEFUL PEOPLE (per user 2026-11-19 in the second game's castle; since 2026-12-01 a switch per
            // game, every level): both schemes, at once; one hint under the two.
            .Add(fToggle(Defs.PassPeacefulUw1, 30f))
            .Add(fToggle(Defs.PassPeaceful, 30f))
            .Add(fHint(Defs.PassPeaceful, 10f));
    }

    /// <summary>The save folder row (per user, 2026-10-29): automatic, cloud_saves, the installation's
    /// folder - stored by name (UWGogInstall.SaveFolderModeEnum), asked anew at every save and load.</summary>
    private UWSetupRow fSaveFolderRow()
    {
        string[] lsNames = { string.Empty, nameof(UWDataImport.Install.UWGogInstall.SaveFolderModeEnum.CloudSaves),
            nameof(UWDataImport.Install.UWGogInstall.SaveFolderModeEnum.Installation) };
        string[] lsChoices =
        {
            UWText.T("setting.SaveFolder.choice.automatic"), UWText.T("setting.SaveFolder.choice.cloudsaves"),
            UWText.T("setting.SaveFolder.choice.installation")
        };

        return new UWSetupRow
        {
            Kind = Kind.ChoiceRow, Id = Defs.SaveFolder.LabelId, Def = Defs.SaveFolder, Choices = lsChoices, ChoiceColumns = WindowChoiceColumns,
            Advance = 36f,
            GetIndex = () => (int)UWDataImport.Install.UWGogInstall.ParseSaveFolderMode(UWUserSettings.SaveFolder),
            Choose = piChoice =>
            {
                if (piChoice < 0 || piChoice >= lsNames.Length)
                    return;

                UWUserSettings.SaveFolder = lsNames[piChoice];
                UWUserSettings.Save();
                // The save line follows the new folder (worked out once per opening otherwise).
                mbInstallationAsked = false;
            }
        };
    }

    /// <summary>The Game row: the games the installation holds (listed when the page is built), the
    /// running one marked.</summary>
    private UWSetupRow fGameRow()
    {
        System.Collections.Generic.IReadOnlyList<IUWGameProfile> lOGames = UWGameSwitch.Offered();
        string[] lsChoices = new string[lOGames.Count];

        for (int liAt = 0; liAt < lOGames.Count; liAt++)
            lsChoices[liAt] = UWText.T("setting.Game.choice." + lOGames[liAt].GameFolder.ToLowerInvariant());

        return new UWSetupRow
        {
            Kind = Kind.ChoiceRow, Id = Defs.Game.LabelId, Def = Defs.Game, Choices = lsChoices, ChoiceColumns = WindowChoiceColumns,
            Advance = 36f, EnabledWhen = fFolderReachable,
            GetIndex = () =>
            {
                for (int liAt = 0; liAt < lOGames.Count; liAt++)
                {
                    if (lOGames[liAt] == UnderworldRevisited.UWSettings.Game)
                        return liAt;
                }

                return -1;
            },
            Choose = piChoice =>
            {
                if (piChoice >= 0 && piChoice < lOGames.Count)
                    UWGameSwitch.Switch(lOGames[piChoice]);
            }
        };
    }

    /// <summary>The Language row: English first, then the languages found by their own names (their
    /// setting.Language.name, else the code); the stored code marked, or English when it is empty or no longer
    /// found.</summary>
    private static UWSetupRow fLanguageRow()
    {
        System.Collections.Generic.List<string> lsCodes = UWLanguage.Available();
        string[] lsChoices = new string[lsCodes.Count + 1];

        // Every language by its own name, English too (per user, 2026-11-08: in Japanese it read さをひて).
        lsChoices[0] = UWLanguage.EnglishName;

        for (int liAt = 0; liAt < lsCodes.Count; liAt++)
            lsChoices[liAt + 1] = UWLanguage.DisplayName(lsCodes[liAt]);

        return new UWSetupRow
        {
            Kind = Kind.ChoiceRow, Id = Defs.Language.LabelId, Def = Defs.Language, Choices = lsChoices, ChoiceColumns = WindowChoiceColumns,
            Advance = 36f,
            GetIndex = () => lsCodes.FindIndex(psCode => string.Equals(psCode, UWUserSettings.Language, System.StringComparison.OrdinalIgnoreCase)) + 1,
            Choose = piChoice =>
            {
                string lsCode = piChoice <= 0 || piChoice > lsCodes.Count ? string.Empty : lsCodes[piChoice - 1];

                UWUserSettings.Language = lsCode;
                UWUserSettings.Save();

                // At once (translation step 3R): this page is built anew in the new language.
                if (!string.Equals(lsCode, UWLanguage.Current, System.StringComparison.OrdinalIgnoreCase))
                    UWLanguage.Switch(lsCode);
            }
        };
    }

    /// <summary>The game folder can be chosen: over the main menu, or on the first-run screen.</summary>
    private bool fFolderReachable()
    {
        return UWMainMenu.AcceptsMenuBar || mbFirstRun;
    }
}
