using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;
using Defs = UWDataImport.UWData.UWUserSettingsTable;
using Kind = UWDataImport.UWData.UWSetupRow.KindEnum;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE SETUP BAR'S DIALOGS AS PAGES: each
    /// dialog's rows from its title down, as a list the one drawer walks (UWSetupPageDrawer). The places
    /// and steps are the numbers the dialogs drew with; the texts, choices, formats and the greying of
    /// a row come from its setting's entry (UWUserSettingsTable) where the row is a setting. What hangs
    /// from a dialog's bottom edge - a list down to it, Back to default, the flask preview, Done - stays
    /// with the dialog's frame (DrawColoursDialog and the others).
    ///
    /// Built once per bar (Awake): the rows' delegates read the bar's own state (the tab, the key being
    /// awaited, the mode the Display dialog shows) when they are drawn.
    /// </summary>
    public partial class UWSetupMenu
    {
        private UWSetupPage _coloursPage;

        private UWSetupPage _controlsTabsPage;

        private UWSetupPage _keyboardPage;

        private UWSetupPage _gamepadPage;

        private UWSetupPage _debugKeysPage;

        private UWSetupPage _motionPage;

        private UWSetupPage _displayPage;

        private UWSetupPage _soundPage;

        private UWSetupPage _paletteEffectsPage;

        private UWSetupPage _folderPage;

        private UWSetupPage _graphicsPage;

        private UWSetupPage _gamePage;

        /// <summary>The Game window's page, built when the window first opens (GitHub issue 49): its
        /// installation list searches the common folders on every drive, which a start without the window needs not.</summary>
        private UWSetupPage GamePage
        {
            get
            {
                if (_gamePage == null)
                {
                    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

                    _gamePage = BuildGamePage();
                    _gamePageMs = watch.Elapsed.TotalMilliseconds;
                }

                return _gamePage;
            }
        }

        private UWSetupPage _gameplayPage;

        private UWSetupPage _interfacePage;

        /// <summary>The mode and the size the Display dialog shows in this pass, read once before its
        /// rows as the dialog always did (in the editor the saved choice, in the game what is on screen).</summary>
        private UWDisplayMode.ModeEnum _shownMode;

        private Vector2Int _shownSize;

        private void BuildPages()
        {
            _coloursPage = BuildColoursPage();
            _controlsTabsPage = BuildControlsTabsPage();
            _keyboardPage = BuildKeyboardPage();
            _gamepadPage = BuildGamepadPage();
            _debugKeysPage = BuildDebugKeysPage();
            _motionPage = BuildMotionPage();
            _displayPage = BuildDisplayPage();
            _soundPage = BuildSoundPage();
            _paletteEffectsPage = BuildPaletteEffectsPage();
            _folderPage = BuildFolderPage();
            _graphicsPage = BuildGraphicsPage();
            _gamePage = null;
            _gameplayPage = BuildGameplayPage();
            _interfacePage = BuildInterfacePage();
        }

        private static UWSetupRow Title(string id, string text)
        {
            return new UWSetupRow { Kind = Kind.Title, Id = id, Text = text, Advance = 28f };
        }

        private static UWSetupRow Hint(string id, string text, float gap)
        {
            return new UWSetupRow { Kind = Kind.Hint, Id = id, Text = text, Advance = gap };
        }

        /// <summary>The hint of a setting, greyed with its row.</summary>
        private static UWSetupRow Hint(UWSettingDef def, float gap)
        {
            return new UWSetupRow { Kind = Kind.Hint, Id = def.HintId, Def = def, Advance = gap };
        }

        /// <summary>A switch over the page's width.</summary>
        private static UWSetupRow Toggle(UWSettingDef def, float advance)
        {
            return new UWSetupRow { Kind = Kind.Toggle, Id = def.LabelId, Def = def, Advance = advance };
        }

        /// <summary>A toggle under a line that names the group (the Interface window's free-pointer windows).</summary>
        private static UWSetupRow IndentedToggle(UWSettingDef def)
        {
            return new UWSetupRow { Kind = Kind.Toggle, Id = def.LabelId, Def = def, X = ToggleIndent, WidthLess = ToggleIndent, Advance = 30f };
        }

        private const float ToggleIndent = 24f;

        // ------------------------------------------------- Colours

        private UWSetupPage BuildColoursPage()
        {
            return new UWSetupPage("colours")
                .Add(Title("colours.title", UWText.T("setup.colours.title")))
                .Add(Hint("colours.hint", UWText.T("setup.colours.hint"), 8f))
                // The four modes as buttons 155 wide every 160, the one in force in the accent colour; a
                // click on it sets it again.
                .Add(new UWSetupRow
                {
                    Kind = Kind.Choices, Id = Defs.ColourMode.LabelId, Def = Defs.ColourMode, Width = 160f * 4f, Height = 28f, Gap = 5f,
                    Faced = true, PressCurrent = true, Advance = 40f,
                    GetIndex = () => (int)UWColourVision.Mode,
                    Choose = mode => SetColours(mode, Settings.ColourStrength, UWColourVision.Brightness, UWColourVision.Contrast)
                })
                .Add(ColourSlider(Defs.ColourStrength, 0f, 1f, 34f,
                    value => SetColours((int)UWColourVision.Mode, value, UWColourVision.Brightness, UWColourVision.Contrast), () => Settings.ColourStrength))
                .Add(ColourSlider(Defs.ColourBrightness, 0.5f, 2f, 34f,
                    value => SetColours((int)UWColourVision.Mode, Settings.ColourStrength, value, UWColourVision.Contrast), () => UWColourVision.Brightness))
                .Add(ColourSlider(Defs.ColourContrast, 0.5f, 2f, 40f,
                    value => SetColours((int)UWColourVision.Mode, Settings.ColourStrength, UWColourVision.Brightness, value), () => UWColourVision.Contrast))
                .Add(Toggle(Defs.MarkPoison, 30f))
                .Add(Hint(Defs.MarkPoison, 0f));
        }

        // ------------------------------------------------- Interface

        /// <summary>
        /// THE INTERFACE WINDOW: how the interface
        /// looks and behaves in both schemes - the game's texts in the modern font, the modern
        /// pointer's mode (also the game menu's button) and the windows that come with the free pointer, and the windows'
        /// theme and ground. Where things stand stays the layout editor's.
        /// </summary>
        private UWSetupPage BuildInterfacePage()
        {
            return new UWSetupPage("interface")
                .Add(Title("interface.title", UWText.T("setup.interface.title")))
                .Add(Hint("interface.intro", UWText.T("setup.interface.intro"), 14f))
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.texts", Text = UWText.T("setup.interface.texts"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
                // THE GAME'S TEXTS IN THE MODERN FONT, the key F's switch (UWTextLabel caches it, so the row goes through it).
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.ModernFont.LabelId, Def = Defs.ModernFont, Advance = 30f,
                    GetOn = () => UWTextLabel.UseModernFont, SetOn = on => UWTextLabel.ChooseModernFont(Settings, on)
                })
                .Add(Hint(Defs.ModernFont, 10f))
                // THE MODERN INTERFACE'S FONT: set here because the layout editor turns the preset
                // to Custom, so Modern and Classic Modular could not reach it (UWModernUi.FontFace).
                .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.InterfaceFont.LabelId, Def = Defs.InterfaceFont, ChoiceColumns = s_fontChoiceColumns, Advance = 30f })
                .Add(Hint(Defs.InterfaceFont, 14f))
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.modern", Text = UWText.T("setup.interface.modern"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
                // THE MODERN POINTER: the right button toggles, or held looks around (UWModernPointer; the game menu too).
                .Add(Toggle(Defs.ModernPointerHold, 30f))
                .Add(Hint(Defs.ModernPointerHold, 10f))
                // WINDOWS THAT OPEN WITH THE FREE POINTER: each its own switch, off by
                // default (UWModernPointer); the hint under the three. A LINE OF THEIR OWN AND THE THREE INDENTED UNDER IT, so the
                // label does not repeat "Freeing the pointer opens" three times.
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.freeopens", Text = UWText.T("setup.interface.freeopens"), Advance = 28f })
                .Add(IndentedToggle(Defs.FreeOpensCharacter))
                .Add(IndentedToggle(Defs.FreeOpensRunes))
                .Add(IndentedToggle(Defs.FreeOpensBags))
                .Add(Hint(Defs.FreeOpensCharacter, 14f))
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "interface.windows", Text = UWText.T("setup.interface.windows"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
                // THE WINDOWS' THEME: Plain, or Stone in the
                // application icon's colours, and the Stone theme's ground - greyed under Plain (the entry's EnabledWhen). A
                // choice is saved at once and shows at once, this window included (UWUserSettingsPort.Changed).
                .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.WindowTheme.LabelId, Def = Defs.WindowTheme, ChoiceColumns = s_themeChoiceColumns, Advance = 30f })
                .Add(new UWSetupRow { Kind = Kind.ChoiceRow, Id = Defs.WindowBackground.LabelId, Def = Defs.WindowBackground, ChoiceColumns = s_themeChoiceColumns, Advance = 30f })
                .Add(Hint(Defs.WindowTheme, 14f))
                // THE COMBAT LOG: off at first; on, it records, the modern scheme has its window and the
                // help its Combat tab in both schemes.
                .Add(Toggle(Defs.CombatLog, 30f))
                .Add(Hint(Defs.CombatLog, 0f));
        }

        /// <summary>The theme rows: the label in the sliders' column (140 wide), the choices from 150.</summary>
        private static readonly UWChoiceColumns s_themeChoiceColumns = new UWChoiceColumns(0f, 140f, 150f, 150f);

        /// <summary>The interface font's row: its label is longer than the theme's.</summary>
        private static readonly UWChoiceColumns s_fontChoiceColumns = new UWChoiceColumns(0f, 230f, 240f, 240f);

        /// <summary>A colour row: the live value of UWColourVision, set through it with the other two
        /// as they stand. The limits are the dialog's own (0 to 1, 0.5 to 2): the settings table keeps
        /// none for the colour entries.</summary>
        private static UWSetupRow ColourSlider(UWFloatSettingDef def, float min, float max, float advance,
            System.Action<float> set, System.Func<float> get)
        {
            return new UWSetupRow
            {
                Kind = Kind.Slider, Id = def.LabelId, Def = def, SliderColumns = s_colourColumns, Min = min, Max = max, Step = 0f,
                Advance = advance, Get = get, Set = set
            };
        }

        // ------------------------------------------------- Controls

        /// <summary>TWO TABS: the gamepad's buttons are bound on their own
        /// (UWSetupMenu.Gamepad.cs). Not switched while a key is awaited.</summary>
        private UWSetupPage BuildControlsTabsPage()
        {
            return new UWSetupPage("controls.tabs")
                .Add(new UWSetupRow
                {
                    Kind = Kind.Item, Id = "controls.tab.keyboard", Text = UWText.T("setup.controls.tab.keyboard"), Width = 200f, Height = 28f,
                    EnabledWhen = () => _listeningFor == null, IsCurrent = () => !_controlsGamepadTab, Press = () => _controlsGamepadTab = false
                })
                .Add(new UWSetupRow
                {
                    Kind = Kind.Item, Id = "controls.tab.gamepad", Text = UWText.T("setup.controls.tab.gamepad"), X = 210f, Width = 140f, Height = 28f, Advance = 36f,
                    EnabledWhen = () => _listeningFor == null, IsCurrent = () => _controlsGamepadTab, Press = () => _controlsGamepadTab = true
                });
        }

        private UWSetupPage BuildKeyboardPage()
        {
            return new UWSetupPage("controls.keyboard")
                .Add(Hint("controls.keyboard.hint", UWText.T("setup.controls.keyboard.hint") + " " + UWText.T("setup.controls.clear.hint"), 12f))
                // The easy movement repeats while a key or one of the three arrows under the compass
                // is held. The original's pace is too fast to aim with (one
                // overshoots the target very easily), and whether that is the game or the DOSBox
                // cycles is open - so it is a setting here. The slider snaps to the same ten
                // milliseconds as the two arrows beside it, so a round value can be hit at all
                // (dragging would never land on 250 otherwise).
                .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.EasyMovementInterval.LabelId, Def = Defs.EasyMovementInterval, SliderColumns = s_controlColumns, Advance = 30f })
                // THE MOUSE LOOK'S SPEED of the modern scheme,
                // a factor on the tuned default in steps of five per cent, the same row as above.
                .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.MouseLookSpeed.LabelId, Def = Defs.MouseLookSpeed, SliderColumns = s_controlColumns, Advance = 30f })
                // THE MOUSE LOOK REVERSED up and down, as the gamepad tab offers for the stick.
                .Add(Toggle(Defs.MouseInvertY, 30f))
                // THE POINTER'S SPEED in the running game, where the mouse moves the game's own pointer by
                // its counts without the system's acceleration (UWPointer): 25 to 400
                // per cent, 100 one count per screen pixel; the same row as the look speed, its hint below.
                .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.PointerSpeed.LabelId, Def = Defs.PointerSpeed, SliderColumns = s_controlColumns, Advance = 30f })
                .Add(Hint(Defs.PointerSpeed, 8f))
                // THE SLOW-WALK KEY held or switched (GitHub issue 4).
                .Add(Toggle(Defs.WalkSlowToggle, 30f));
        }

        /// <summary>THE DEBUG KEYS' SECTION under the keyboard's keys: a line, the
        /// switch and its hint; the keys follow, greyed while it is off (DrawControlsDialog).</summary>
        private UWSetupPage BuildDebugKeysPage()
        {
            return new UWSetupPage("controls.debug")
                .Add(new UWSetupRow { Kind = Kind.Space, Id = "controls.debug.space", Advance = 10f })
                .Add(new UWSetupRow { Kind = Kind.Separator, Id = "controls.debug.separator", Height = 1f, Advance = 8f })
                .Add(Toggle(Defs.DebugKeys, 30f))
                .Add(Hint(Defs.DebugKeys, 8f));
        }

        private UWSetupPage BuildGamepadPage()
        {
            return new UWSetupPage("controls.gamepad")
                .Add(Hint("controls.gamepad.hint", UWText.T("setup.controls.gamepad.hint") + " " + UWText.T("setup.controls.clear.hint"), 12f))
                // THE BUTTON NAMES: chosen here, never detected (a PlayStation controller often
                // reports as an Xbox one through Steam or DS4Windows).
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.GamepadButtonStyle.LabelId, Def = Defs.GamepadButtonStyle, ChoiceColumns = s_wideChoiceColumns,
                    Advance = 32f, GetIndex = () => (int)Input.Pad.ButtonStyle
                })
                // THE STICK'S LOOK SPEED, the same row as the mouse's on the other tab (the same step of
                // five per cent, from the settings table).
                .Add(new UWSetupRow { Kind = Kind.Slider, Id = Defs.StickLookSpeed.LabelId, Def = Defs.StickLookSpeed, SliderColumns = s_controlColumns, Advance = 32f })
                // THE STICKS: swapped for left-handed players, the look reversed up and down. The
                // sticks' presses go with them where the player has not changed them (UWKeyBindings);
                // the swap puts the bindings anew (UWUserSettingsPort.Changed).
                .Add(new UWSetupRow { Kind = Kind.Toggle, Id = Defs.GamepadSwapSticks.LabelId, Def = Defs.GamepadSwapSticks, Width = 300f })
                .Add(new UWSetupRow { Kind = Kind.Toggle, Id = Defs.StickInvertY.LabelId, Def = Defs.StickInvertY, X = 310f, WidthLess = 310f, Advance = 32f })
                // THE BUTTON HINTS in the modern interface.
                .Add(Toggle(Defs.GamepadButtonHints, 32f))
                // THE DEADZONES, one per physical stick (sooner or later every
                // controller drifts), with the stick's deflection right now beside them - at rest that
                // is the drift, and the deadzone goes a little above it.
                .Add(DeadzoneRow(Defs.LeftStickDeadzone, true))
                .Add(DeadzoneRow(Defs.RightStickDeadzone, false))
                .Add(new UWSetupRow { Kind = Kind.Space, Advance = 4f });
        }

        // ------------------------------------------------- Motion

        /// <summary>The motion dialog's rows, inside its scroll view; the choice and strength rows
        /// measure from 8 left of the text and are 16 wider (the panel rows of before).</summary>
        private UWSetupPage BuildMotionPage()
        {
            return new UWSetupPage("motion")
                .Add(Title("motion.title", UWText.T("setup.motion.title")))
                .Add(Hint("motion.hint", UWText.T("setup.motion.hint"), 10f))
                .Add(MotionChoice(Defs.MotionSmoothing))
                .Add(Hint(Defs.MotionSmoothing, 10f))
                // THE SMOOTH RAMP: how long starting and stopping take in Smooth. Greyed under Original
                // (a setting without effect is greyed), as the fps row is under Smooth.
                .Add(MotionChoice(Defs.SmoothRampTicks))
                .Add(Hint(Defs.SmoothRampTicks, 10f))
                // MODERN'S RAMP (decision 4 of the motor plan): its own value, at once by default; the
                // row stands in place of Smooth's while Modern is chosen.
                .Add(MotionChoice(Defs.ModernRampTicks))
                .Add(Hint(Defs.ModernRampTicks, 10f))
                // The picture belongs to Original: Smooth is always even (greyed otherwise).
                .Add(MotionChoice(Defs.MotionViewStepped))
                .Add(Hint(Defs.MotionViewStepped, 10f))
                .Add(MotionChoice(Defs.OriginalFrameTicks))
                .Add(Hint(Defs.OriginalFrameTicks, 12f))
                .Add(new UWSetupRow { Kind = Kind.Separator, Id = "motion.separator", Height = 1f, Advance = 8f })
                // THE HEAD BOB AND THE WEAPON'S JITTER (UWHeadBobRules), three ways each:
                // Off for everyone who cannot take it, Original, Smooth - ours - with a
                // strength slider under it.
                .Add(MotionChoice(Defs.HeadBobMode))
                .Add(StrengthRow(Defs.HeadBobStrength))
                .Add(MotionChoice(Defs.WeaponJitterMode))
                .Add(StrengthRow(Defs.WeaponJitterStrength))
                // THE SWIMMER'S VIEW (UWSwimViewRules), the same three ways.
                .Add(MotionChoice(Defs.SwimViewMode))
                .Add(StrengthRow(Defs.SwimViewStrength))
                .Add(Hint("motion.bob.hint", UWText.T("setup.motion.bob.hint"), 0f));
        }

        /// <summary>A label and its choices (Original / Smooth, the ramp, the frame rate, the modes):
        /// the label at 8, 100 wide, the choices from 108 over the panel less 116.</summary>
        private static UWSetupRow MotionChoice(UWSettingDef def)
        {
            return new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = def.LabelId, Def = def, X = -8f, WidthLess = -16f, ChoiceColumns = s_motionChoiceColumns, Advance = 30f
            };
        }

        /// <summary>The strength row under a Smooth setting: ten to a hundred per cent in steps of
        /// five like the volumes, so the file is written only when a step changes and not on every
        /// frame of the drag. The limits and the step are the setting's (0.1 to 1 by 0.05 for all
        /// three); the row is there only while its mode is Smooth (the entry's VisibleWhen).</summary>
        private static UWSetupRow StrengthRow(UWFloatSettingDef def)
        {
            return new UWSetupRow
            {
                Kind = Kind.Slider, Id = def.LabelId, Def = def, X = -8f, WidthLess = -16f, SliderColumns = s_strengthColumns,
                Indent = true, Clamp = true, Advance = 30f
            };
        }

        // ------------------------------------------------- Display

        private UWSetupPage BuildDisplayPage()
        {
            return new UWSetupPage("display")
                .Add(Title("display.title", UWText.T("setup.display.title")))
                .Add(new UWSetupRow
                {
                    Kind = Kind.Hint, Id = "display.hint", MinHeight = 40f, Advance = 4f,
                    TextOf = () => Application.isEditor
                        ? UWText.T("setup.display.hint.editor")
                        : UWText.T("setup.display.hint")
                })
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.DisplayMode.LabelId, Def = Defs.DisplayMode, ChoiceColumns = s_displayModeColumns, Height = 28f,
                    Advance = 40f, GetIndex = () => (int)_shownMode,
                    Choose = mode => UWDisplayMode.Apply(Settings, (UWDisplayMode.ModeEnum)mode, SizeForMode((UWDisplayMode.ModeEnum)mode, _shownSize))
                })
                // VERTICAL SYNC AND THE FRAME LIMIT (UWFrameRateRules): at once and kept; the limit greyed
                // while vertical sync is on, which sets the pace itself.
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.VSync.LabelId, Def = Defs.VSync, Advance = 30f,
                    GetOn = () => Settings.VSync,
                    SetOn = on =>
                    {
                        Settings.VSync = on;
                        Settings.Save();
                    }
                })
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.FrameRateLimit.LabelId, Def = Defs.FrameRateLimit, ChoiceColumns = s_displayModeColumns, Height = 28f,
                    Advance = 32f, EnabledWhen = () => !Settings.VSync,
                    GetIndex = () => UWFrameRateRules.IndexOf(Settings.FrameRateLimit),
                    Choose = at =>
                    {
                        Settings.FrameRateLimit = UWFrameRateRules.Limits[at];
                        Settings.Save();
                    }
                })
                .Add(new UWSetupRow { Kind = Kind.Hint, Id = Defs.FrameRateLimit.HintId, Def = Defs.FrameRateLimit, Advance = 10f,
                    EnabledWhen = () => !Settings.VSync })
                // "Resolution" before the list the dialog draws, in the same column as "Mode".
                .AddColumnLabel(UWText.T("setup.display.resolution"), 110f);
        }

        // ------------------------------------------------- Sound

        private UWSetupPage BuildSoundPage()
        {
            return new UWSetupPage("sound")
                .Add(Title("sound.title", UWText.T("setup.sound.title")))
                .Add(Hint("sound.hint", UWText.T("setup.sound.hint"), 8f))
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.MusicEnabled.LabelId, Def = Defs.MusicEnabled, Width = 220f,
                    GetOn = () => Scene.SoundOptions.MusicEnabled, SetOn = on => Scene.SoundOptions.MusicEnabled = on
                })
                .Add(VolumeRow(Defs.MusicVolume, 38f, () => Scene.SoundOptions.MusicVolume, value => Scene.SoundOptions.MusicVolume = value))
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.SoundEnabled.LabelId, Def = Defs.SoundEnabled, Width = 220f,
                    GetOn = () => Scene.SoundOptions.SoundEnabled, SetOn = on => Scene.SoundOptions.SoundEnabled = on
                })
                .Add(VolumeRow(Defs.SoundVolume, 44f, () => Scene.SoundOptions.SoundVolume, value => Scene.SoundOptions.SoundVolume = value))
                // THE MUSIC DEVICE (UWMusicDeviceId). General MIDI plays the MT-32 version on the
                // soundfont that ships with the game, the MT-32 on Munt's emulation with the player's
                // own ROMs. AdLib is always there; the other two are greyed without their sound.
                .Add(new UWSetupRow { Kind = Kind.Info, Id = Defs.MusicDevice.LabelId, Def = Defs.MusicDevice, Width = 220f, Look = UWSetupRow.LookEnum.Heading })
                .Add(new UWSetupRow
                {
                    Kind = Kind.Choices, Id = Defs.MusicDevice.LabelId + ".choices", Def = Defs.MusicDevice, X = 230f, WidthLess = 230f, Gap = 4f, Advance = 36f,
                    EnabledChoices = () => 1 | (_generalMidiShown ? 2 : 0) | (_mt32RomsShown != null ? 4 : 0)
                })
                .Add(Hint(Defs.MusicDevice, 6f))
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "sound.mt32roms", Draw = DrawRomLine })
                // MUSIC FROM RECORDINGS (UWMusicRecordings): the player's own files in
                // place of the device, piece by piece.
                .Add(Toggle(Defs.MusicRecordings, 32f))
                // The hint names the running game's folder and pieces (in the second game UW2/Music, not the first game's UW1/Music).
                .Add(new UWSetupRow
                {
                    Kind = Kind.Hint, Id = Defs.MusicRecordings.HintId, Def = Defs.MusicRecordings, Advance = 6f,
                    TextOf = () => UWText.T(Scene.Installation.Game.Game == UWGame.Uw2
                        ? "setting.MusicRecordings.hint.uw2" : Defs.MusicRecordings.HintId)
                })
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "sound.recordings", Draw = DrawRecordingLine });
        }

        /// <summary>One volume right of its switch, greyed while the switch is off (the entry's
        /// EnabledWhen): a slider that snaps to the same five per cent its two arrows move by (the
        /// setting's step, UWSoundOptions.VolumeStep), and the value in per cent beside it. Set
        /// through UWSoundOptions, which saves it once it changes.</summary>
        private static UWSetupRow VolumeRow(UWFloatSettingDef def, float advance, System.Func<float> get, System.Action<float> set)
        {
            return new UWSetupRow
            {
                Kind = Kind.Slider, Id = def.LabelId, Def = def, X = 230f, WidthLess = 230f, SliderColumns = s_volumeColumns, Clamp = true,
                Advance = advance, Get = get, Set = set
            };
        }

        /// <summary>The MT-32 ROMs found, or why none, and the button that opens their folder - 140 wide,
        /// on the kit as wide as its text needs, the line left of it 10 short of it. Drawn
        /// through the drawer the Sound window is drawn with (the pass's).</summary>
        private float DrawRomLine(float left, float top, float inner)
        {
            UWDataImport.Audio.UWMt32MusicDriver.RomSet roms = _mt32RomsShown;
            string romState = roms != null ? UWText.F("setup.sound.mt32_roms", roms.Description) : UWText.F("setup.sound.mt32_problem", _mt32ProblemShown);

            return DrawFolderLine(left, top, inner, romState, Scene.Audio.Mt32.Path);
        }

        /// <summary>How many pieces have a recording, and the button that opens their folder - laid
        /// out as the ROM line.</summary>
        private float DrawRecordingLine(float left, float top, float inner)
        {
            int count = _recordingsShown;
            string state = count > 0 ? UWText.F("setup.sound.recordings", count) : UWText.T("setup.sound.recordings_none");

            return DrawFolderLine(left, top, inner, state, Scene.Audio.RecordingFolder);
        }

        // THE SOUND WINDOW'S FILES, LOOKED AT WHEN IT OPENS: the soundfont, the
        // MT-32 ROMs' folder and the recordings' folder are not asked every frame while the window shows. Looked at again when
        // the program gets the focus back (OnApplicationFocus), so ROMs or recordings put in through "Open folder" show on the
        // way back from the file manager.

        private bool _generalMidiShown;

        private UWDataImport.Audio.UWMt32MusicDriver.RomSet _mt32RomsShown;

        private string _mt32ProblemShown;

        private int _recordingsShown;

        private void LookAtSoundFiles()
        {
            _generalMidiShown = UWAudioMixer.IsGeneralMidiAvailable;
            _mt32RomsShown = Scene.Audio.Mt32.Roms;
            _mt32ProblemShown = _mt32RomsShown == null ? Scene.Audio.Mt32.Problem : null;
            _recordingsShown = Scene.Audio.RecordingCount;
        }

        /// <summary>The portable folder (UWUserFolder): in use with its Open folder button, or offered with a
        /// Make portable button that writes portable.txt and copies the settings over, for the next start.</summary>
        private float DrawPortableLine(float left, float top, float inner)
        {
            if (Scene.UserFolder.ProgramFolder == null)
                return top;

            if (Scene.UserFolder.IsPortable)
                return DrawFolderLine(left, top, inner, UWText.T("setup.game.portable"), Scene.UserFolder.Path, 0f, UWText.T("setup.game.open_userdata"));

            IUWRows rows = _passRows;
            string make = UWText.T("setup.game.make_portable");
            float button = rows.FitWidth(make, 140f);
            string state = Scene.UserFolder.PortableAnswer
                ?? (Scene.UserFolder.Problem != null ? UWText.F("setup.game.portable_problem", Scene.UserFolder.Problem) : UWText.T("setup.game.user_folder"));

            rows.Info(new Rect(left, top, inner - (button + 10f), 26f), state, UWRowInfoEnum.Heading);

            if (Scene.UserFolder.PortableAnswer == null && rows.Action(new Rect(left + inner - button, top, button, 26f), make))
            {
                string error = Scene.UserFolder.MakePortable();

                Scene.UserFolder.PortableAnswer = error == null ? UWText.T("setup.game.portable_restart") : UWText.F("setup.game.portable_failed", error);
                Debug.Log("[Portable] " + (error == null ? "made portable: " + Scene.UserFolder.PortableFolder + ", in force at the next start" : "not made portable: " + error));
            }

            return top + FolderLineAdvance;
        }

        /// <summary>A state line and the button that opens folder (made if it is missing); the next
        /// row starts 36 lower (the line is 26 high). The line returns its own bottom, so the recordings' switch
        /// does not land on it.</summary>
        private float DrawFolderLine(float left, float top, float inner, string state, string folder, float textKept = 0f,
            string button = null)
        {
            IUWRows rows = _passRows;
            string open = button ?? UWText.T("setup.sound.open_folder");
            float buttonWidth = rows.FitWidth(open, 140f);
            // The button at the right edge; textKept more room taken from the text for a button left of it
            // (the mods line's log button): kept at the edge the two would lie on each other.
            rows.Info(new Rect(left, top, inner - (buttonWidth + 10f) - textKept, 26f), state, UWRowInfoEnum.Heading);

            if (rows.Action(new Rect(left + inner - buttonWidth, top, buttonWidth, 26f), open))
                OpenFolder(folder);

            return top + FolderLineAdvance;
        }

        /// <summary>Opens a folder in the system's file manager, made first if it is missing.</summary>
        private static void OpenFolder(string folder)
        {
            try
            {
                System.IO.Directory.CreateDirectory(folder);
                Application.OpenURL((folder.StartsWith("/") ? "file://" : "file:///") + folder.Replace('\\', '/'));
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Folder not opened (" + folder + "): " + error.Message);
            }
        }

        /// <summary>A folder line's height, 26, and the gap under it.</summary>
        private const float FolderLineAdvance = 36f;

        // ------------------------------------------------- Palette effects

        /// <summary>The palette dialog's rows under its title row (which carries the drag handle and
        /// Done): the presets, the five effects in half shade steps up to UWPaletteEffects' maxima (the
        /// settings table keeps no limits for them), the grime's tones, Glow and Light sources.</summary>
        private UWSetupPage BuildPaletteEffectsPage()
        {
            return new UWSetupPage("palette")
                .Add(new UWSetupRow
                {
                    Kind = Kind.Hint, Id = "palette.hint", Advance = 10f,
                    TextOf = () => Scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.Palette
                        ? UWText.T("setup.palette.hint")
                        : UWText.T("setup.palette.hint.not_low")
                })
                // THE PRESETS (UWPaletteEffects.ApplyPreset): one click sets every effect; Own lights up
                // when the sliders hold something else.
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = "palette.preset", Text = UWText.T("setup.palette.preset"), Choices = System.Array.ConvertAll(s_presetIds, UWText.T),
                    ChoiceColumns = s_wideChoiceColumns, Advance = 38f,
                    GetIndex = () => (int)UWPaletteEffects.CurrentPreset(Settings), Choose = preset => UWPaletteEffects.ApplyPreset(Settings, (UWPaletteEffects.PresetEnum)preset)
                })
                .Add(EffectRow(Defs.PaletteAmbientOcclusion, UWPaletteEffects.MaxAmbientOcclusion))
                .Add(Hint(Defs.PaletteAmbientOcclusion, 10f))
                .Add(EffectRow(Defs.PaletteGrime, UWPaletteEffects.MaxGrime))
                // The grime's colour (UWGrimeTint): four buttons, the current one in the accent colour.
                .Add(new UWSetupRow { Kind = Kind.Choices, Id = Defs.PaletteGrimeTone.LabelId, Def = Defs.PaletteGrimeTone, X = 230f, WidthLess = 230f, Advance = 28f })
                .Add(Hint(Defs.PaletteGrime, 10f))
                .Add(EffectRow(Defs.PaletteDepth, UWPaletteEffects.MaxDepth))
                .Add(Hint(Defs.PaletteDepth, 10f))
                .Add(EffectRow(Defs.PaletteCavity, UWPaletteEffects.MaxRelief))
                .Add(Hint(Defs.PaletteCavity, 10f))
                .Add(EffectRow(Defs.PaletteGroundShadows, UWPaletteEffects.MaxGroundShadows))
                .Add(Hint(Defs.PaletteGroundShadows, 10f))
                .Add(Toggle(Defs.PaletteGlow, 32f))
                .Add(Toggle(Defs.PaletteLightSources, 28f))
                .Add(Hint(Defs.PaletteLightSources, 0f));
        }

        /// <summary>One effect: its name, a strength in shade steps from 0 to the maximum in half steps
        /// with the value beside it ("Off" at 0); stored and the file written once a step changes, not
        /// every frame.</summary>
        private static UWSetupRow EffectRow(UWFloatSettingDef def, float max)
        {
            return new UWSetupRow
            {
                Kind = Kind.Slider, Id = def.LabelId, Def = def, SliderColumns = s_effectColumns, Min = 0f, Max = max, Step = EffectStep,
                Clamp = true, Advance = 28f
            };
        }

        // ------------------------------------------------- Folder

        /// <summary>The folder dialog's rows from the title to the path: the folders found, a button per
        /// drive, Up and the path to type in. The list of the folder, the status and the buttons hang
        /// from the dialog's bottom edge (DrawFolderDialog).</summary>
        private UWSetupPage BuildFolderPage()
        {
            return new UWSetupPage("folder")
                .Add(Title("folder.title", UWText.T("setup.folder.title")))
                .Add(new UWSetupRow
                {
                    Kind = Kind.Hint, Id = "folder.hint", MinHeight = 22f, Advance = 8f,
                    TextOf = () => UWText.T(_folderOfSecondGame ? "setup.folder.hint2" : "setup.folder.hint")
                })
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.found", Draw = DrawFoundFolders })
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.drives", Draw = DrawDrives })
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "folder.path", Draw = DrawPathRow });
        }

        // ------------------------------------------------- Graphics

        /// <summary>The four detail levels, short, by LevelEnum; the hint under them says what each is.
        /// The last, VeryHigh, reads Custom: the viewer's own values.</summary>
        private static readonly string[] s_modeIds = { "setup.graphics.mode.palette", "setup.graphics.mode.colours", "setup.graphics.mode.remastered" };

        /// <summary>The Graphics window's detail row and the Game window's scheme row: the label 80
        /// wide, the choices over the rest (four of 110 for the levels).</summary>
        private static readonly UWChoiceColumns s_windowChoiceColumns = new UWChoiceColumns(0f, 80f, 80f, 80f);

        /// <summary>The detail row's Custom (VeryHigh), bit 3: a text, no choice (UWSetupRow.TextOnlyChoices).</summary>
        private const int OwnEffectsTextOnly = 1 << (int)UWGraphicsDetail.EffectsEnum.Own;

        private UWSetupPage BuildGraphicsPage()
        {
            return new UWSetupPage("graphics")
                .Add(Title("graphics.title", UWText.T("setup.graphics.title")))
                // THE TWO AXES (UWGraphicsDetail): the mode, and the effects, set the same
                // way in every mode. OWN is only a text, as Custom is: lit while the
                // viewer's own values are in force, no click - "Effects..." below sets it and opens their
                // window. The current choice in the accent colour; a click on it sets it again.
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = "graphics.mode", Text = UWText.T("setup.graphics.mode"), Choices = System.Array.ConvertAll(s_modeIds, UWText.T),
                    ChoiceColumns = s_windowChoiceColumns, PressCurrent = true, Advance = 34f,
                    GetIndex = () => (int)Scene.Graphics.Mode, Choose = mode => Scene.Graphics.SetMode((UWGraphicsDetail.ModeEnum)mode)
                })
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = "graphics.effects", Text = UWText.T("setup.graphics.effects"), Choices = System.Array.ConvertAll(s_presetIds, UWText.T),
                    ChoiceColumns = s_windowChoiceColumns, TextOnlyChoices = OwnEffectsTextOnly, PressCurrent = true, Advance = 34f,
                    GetIndex = () => (int)Scene.Graphics.Effects, Choose = effects => Scene.Graphics.SetEffects((UWGraphicsDetail.EffectsEnum)effects)
                })
                .Add(Hint("graphics.mode.hint", UWText.T("setup.graphics.mode.hint"), 10f))
                // The one window of the mode's effects, the palette renderer's dialog (UWPaletteEffects) or the
                // effects window (UWEffectsScreen).
                .Add(new UWSetupRow
                {
                    Kind = Kind.Action, Id = "graphics.effects.open", Text = UWText.T("setup.graphics.effects.open"), Width = 200f, Height = 30f,
                    Advance = 40f, Press = OpenModeEffects
                })
                .Add(new UWSetupRow { Kind = Kind.Separator, Id = "graphics.separator", Height = 1f, Advance = 8f })
                // THE 4:3 SWITCH lives here and not under Game: it changes how
                // the picture looks, like the detail levels above it, and takes effect at once - the
                // game camera is set up anew every frame and every 320x200 frame follows it in
                // LateUpdate (UWPixelAspectFrame). The Game menu keeps what concerns the program. The
                // classic screen is always at 4:3; the place is the classic
                // frame's widescreen (UWClassicWide).
                .Add(Toggle(Defs.ClassicWidescreen, 30f))
                // The view angle's row under the widescreen switch (UWViewAngle), measured from 8 left
                // of the text as in the menu.
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.ViewAngle.LabelId, Draw = DrawViewAngle })
                // The 3D view's gamma under it in the same columns (UWViewGamma; GitHub issue 9), and
                // a line on what it does.
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.ViewGamma.LabelId, Draw = DrawViewGamma })
                .Add(Hint(Defs.ViewGamma, 10f))
                // The dither pattern's grain (UWShadePalette.GetDitherCell) in the same columns: it works in the palette mode and in
                // demastering alike.
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.PaletteDitherCell.LabelId, Draw = DrawDitherCell })
                .Add(Hint(Defs.PaletteDitherCell, 10f))
                // The world at the original's resolution (UWWorldResolution): it takes effect at
                // once, the interface stays sharp.
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.OriginalWorldResolution.LabelId, Def = Defs.OriginalWorldResolution, Advance = 30f,
                    GetOn = () => UWWorldResolution.IsOn(Settings), SetOn = on => UWWorldResolution.Switch(Settings, on)
                })
                // The multiple's slider under the switch while it is on, and a line on the locked 4x
                // while the window is too small for it.
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = Defs.OriginalWorldResolutionFactor.LabelId, Draw = DrawResolutionFactor });
        }

        private float DrawViewAngle(float left, float top, float inner)
        {
            ViewAngleRow(new Rect(left - 8f, 0f, inner + 16f, 0f), top);

            return top + 30f;
        }

        private float DrawViewGamma(float left, float top, float inner)
        {
            ViewGammaRow(new Rect(left - 8f, 0f, inner + 16f, 0f), top);

            return top + 30f;
        }

        private float DrawDitherCell(float left, float top, float inner)
        {
            DitherCellRow(new Rect(left - 8f, 0f, inner + 16f, 0f), top);

            return top + 30f;
        }

        private float DrawResolutionFactor(float left, float top, float inner)
        {
            if (!UWWorldResolution.IsOn(Settings))
                return top;

            bool maxLocked = !UWWorldResolution.IsMaxFactorAllowed;

            WorldResolutionFactorRow(new Rect(left - 8f, 0f, inner + 16f, 0f), top, maxLocked);

            return top + (maxLocked ? 60f : 30f);
        }

        // ------------------------------------------------- Game

        private UWSetupPage BuildGamePage()
        {
            UWSetupPage page = new UWSetupPage("game")
                .Add(Title("game.title", UWText.T("setup.game.title")))
                // THE GAME: the games the installation holds; a
                // choice starts the scene again with it (UWGameStart.SwitchGame). From the main menu only, as the
                // folder: in a running game it would end the game unasked.
                .Add(GameRow())
                .Add(Hint(Defs.Game, 8f))
                .Add(SaveFolderRow())
                .Add(Hint(Defs.SaveFolder, 8f));

            // THE INSTALLATIONS FOUND for the running game, by store, and the save folder in use
            // (UWSetupMenu.Installations.cs). The second game's choice is its own folder.
            // Chosen only from the main menu (and on the first-run screen, where the folder dialog is the one way on): in the
            // game (the bar over the in-game menus) a new folder would mean a new game.
            AddInstallationRows(page);

            return page
                // THE MOD FOLDER (Docs/WIDESCREEN-WEAPONS-PLAN.md): how many mods it holds and
                // the button that opens it (made if missing), as the MT-32 ROMs' line.
                // PORTABLE: everything of the port's in UserData beside the program
                // (UWUserFolder) - shown when it is, offered when it is not. Not in the editor.
                .Add(new UWSetupRow { Kind = Kind.Custom, Id = "game.portable", Draw = DrawPortableLine })
                // THE WHOLE OPENING AT STARTUP: the two company logos, the animated title and the
                // intro. Off it goes straight to the main menu, which is what one wants while testing.
                // It takes effect at the next start. The control scheme switch is at the bar's right end (DrawSchemeSwitch).
                .Add(Toggle(Defs.ShowOpeningSequence, 30f))
                // SUBTITLES WITH THE RECORDINGS: Auto shows them where the language
                // translates the cutscene's texts (UWCutsceneSubtitles).
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.CutsceneSubtitles.LabelId, Def = Defs.CutsceneSubtitles, ChoiceColumns = s_windowChoiceColumns,
                    Advance = 30f
                })
                .Add(Hint(Defs.CutsceneSubtitles, 0f))
                // KEEP RUNNING WITHOUT THE FOCUS (for idle tests beside the
                // original, but everyone should decide for themselves). Takes effect at once 
                // (UWUserSettingsPort.Changed).
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.RunInBackground.LabelId, Def = Defs.RunInBackground, Advance = 30f,
                    GetOn = () => Settings.RunInBackground,
                    SetOn = on =>
                    {
                        Settings.RunInBackground = on;
                        Settings.Save();
                    }
                })
                // A NEWER RELEASE (GitHub issue 36): opt-in, off by default, no question asked.
                .Add(new UWSetupRow
                {
                    Kind = Kind.Toggle, Id = Defs.CheckForUpdates.LabelId, Def = Defs.CheckForUpdates, Advance = 30f,
                    GetOn = () => Settings.CheckForUpdates,
                    SetOn = on =>
                    {
                        Settings.CheckForUpdates = on;
                        Settings.Save();
                    }
                })
                .Add(Hint(Defs.CheckForUpdates, 0f))
                // THE LANGUAGE: English and
                // every language found in the Languages folder beside the game (UWLanguage.Available,
                // listed when the page is built), kept for the next start and put in force AT ONCE
                // (UWLanguage.Switch): the port's texts, the
                // game's texts laid over the data, every window and HUD part taking its texts anew. At the
                // next start the command line and UR_LANGUAGE still come first.
                .Add(LanguageRow())
                .Add(Hint(Defs.Language, 0f));
        }

        /// <summary>
        /// THE GAMEPLAY WINDOW: how the game plays, in two sections under one line that says
        /// off is always the original - AS THE ORIGINAL (the bug fixes, the exploits; later more of the rule set's
        /// switches) and AIDS (what the help shows of the mantras and spells, choosing the attributes; the lizard
        /// words of GitHub issue 20). Each row keeps its hint.
        /// </summary>
        private UWSetupPage BuildGameplayPage()
        {
            return new UWSetupPage("gameplay")
                .Add(Title("gameplay.title", UWText.T("setup.gameplay.title")))
                .Add(Hint("gameplay.intro", UWText.T("setup.gameplay.intro"), 14f))
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.original", Text = UWText.T("setup.gameplay.original"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
                // FIX THE ORIGINAL'S BUGS THAT CAN COST THE GAME (one option, on by
                // default): the deviation switches together, a rules.json key still decides one. Takes effect at the next
                // start or load, when the session's rules are made.
                .Add(Toggle(Defs.FixOriginalBugs, 30f))
                .Add(Hint(Defs.FixOriginalBugs, 10f))
                // REMOVE THE ORIGINAL'S HARMLESS EXPLOITS (an option of its own, off by default):
                // the debris that keeps a potion's spell. Takes effect at the next start or load, as the bug option.
                .Add(Toggle(Defs.RemoveExploits, 30f))
                .Add(Hint(Defs.RemoveExploits, 6f))
                // WHEN THE TWO TAKE EFFECT, set apart in the accent colour: the session's rules are made
                // at a start or load only (UWSceneStart.ApplyRules), so the hints do not say it each.
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.next_load", Text = UWText.T("setup.gameplay.next_load"), Look = UWSetupRow.LookEnum.Accent, Advance = 30f })
                .Add(new UWSetupRow { Kind = Kind.Info, Id = "gameplay.aids", Text = UWText.T("setup.gameplay.aids"), Look = UWSetupRow.LookEnum.Heading, Advance = 26f })
                // EVERY MANTRA AND SPELL IN THE HELP (GitHub issue 19): off the help shows what the
                // character has learned (UWKnowledge); at once.
                .Add(Toggle(Defs.KnowledgeShowAll, 30f))
                .Add(Hint(Defs.KnowledgeShowAll, 10f))
                // THE QUEST LOG (GitHub issue 35): the help's tab with the game's own lines on each task; at once.
                .Add(Toggle(Defs.QuestLog, 30f))
                .Add(Hint(Defs.QuestLog, 10f))
                // THE AUTOMATIC KEY of the modern scheme and its key at the crosshair, one switch: off the key is used by hand
                // as in the original; at once.
                .Add(Toggle(Defs.AutoKey, 30f))
                .Add(Hint(Defs.AutoKey, 10f))
                // THE LAID RUNES OF WARDING marked on the floor, in the modern scheme; at once.
                .Add(Toggle(Defs.ShowWardRunes, 30f))
                .Add(Hint(Defs.ShowWardRunes, 10f))
                // THE LIZARD WORDS (GitHub issue 20): their meanings in brackets in the lizardmen's
                // conversations - the words Murgo has mimed, or all; at once.
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.LizardWords.LabelId, Def = Defs.LizardWords, ChoiceColumns = s_windowChoiceColumns, Advance = 30f
                })
                .Add(Hint(Defs.LizardWords, 10f))
                // DEAL THE ATTRIBUTE POINTS AT CHARACTER CREATION ONESELF (for
                // those who do not like their values to depend on luck; off by default). Takes effect at
                // the next character creation.
                .Add(Toggle(Defs.ManualAttributes, 30f))
                // A SKILL RAISE'S CHANCE POINT always or never: Highest saves the reloading
                // before a shrine, like the attributes above; Fixed stops it. At once.
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.SkillRaises.LabelId, Def = Defs.SkillRaises, ChoiceColumns = s_windowChoiceColumns, Advance = 30f
                })
                .Add(Hint(Defs.SkillRaises, 10f))
                // THE ICE GRIP: the second game's ice, for every motion mode; at once.
                .Add(new UWSetupRow
                {
                    Kind = Kind.ChoiceRow, Id = Defs.IceGrip.LabelId, Def = Defs.IceGrip, ChoiceColumns = s_windowChoiceColumns, Advance = 30f
                })
                .Add(Hint(Defs.IceGrip, 10f))
                // WALK THROUGH PEACEFUL PEOPLE: a switch per
                // game, every level; both schemes, at once; one hint under the two.
                .Add(Toggle(Defs.PassPeacefulUw1, 30f))
                .Add(Toggle(Defs.PassPeaceful, 30f))
                .Add(Hint(Defs.PassPeaceful, 10f));
        }

        /// <summary>The save folder row: automatic, cloud_saves, the installation's
        /// folder - stored by name (UWGogInstall.SaveFolderModeEnum), asked anew at every save and load.</summary>
        private UWSetupRow SaveFolderRow()
        {
            string[] names = { string.Empty, nameof(UWDataImport.Install.UWGogInstall.SaveFolderModeEnum.CloudSaves),
                nameof(UWDataImport.Install.UWGogInstall.SaveFolderModeEnum.Installation) };
            string[] choices =
            {
                UWText.T("setting.SaveFolder.choice.automatic"), UWText.T("setting.SaveFolder.choice.cloudsaves"),
                UWText.T("setting.SaveFolder.choice.installation")
            };

            return new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.SaveFolder.LabelId, Def = Defs.SaveFolder, Choices = choices, ChoiceColumns = s_windowChoiceColumns,
                Advance = 36f,
                GetIndex = () => (int)UWDataImport.Install.UWGogInstall.ParseSaveFolderMode(Settings.SaveFolder),
                Choose = choice =>
                {
                    if (choice < 0 || choice >= names.Length)
                        return;

                    Settings.SaveFolder = names[choice];
                    Settings.Save();
                    // The save line follows the new folder (worked out once per opening otherwise).
                    _installationAsked = false;
                }
            };
        }

        /// <summary>The Game row: the games the installation holds (listed when the page is built), the
        /// running one marked.</summary>
        private UWSetupRow GameRow()
        {
            System.Collections.Generic.IReadOnlyList<IUWGameProfile> games = Scene.Installation.Offered();
            string[] choices = new string[games.Count];

            for (int at = 0; at < games.Count; at++)
                choices[at] = UWText.T("setting.Game.choice." + games[at].GameFolder.ToLowerInvariant());

            return new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.Game.LabelId, Def = Defs.Game, Choices = choices, ChoiceColumns = s_windowChoiceColumns,
                Advance = 36f, EnabledWhen = FolderReachable,
                GetIndex = () =>
                {
                    for (int at = 0; at < games.Count; at++)
                    {
                        if (games[at] == Scene.Installation.Game)
                            return at;
                    }

                    return -1;
                },
                Choose = choice =>
                {
                    if (choice >= 0 && choice < games.Count)
                        Scene.GameStart.SwitchGame(games[choice]);
                }
            };
        }

        /// <summary>The Language row: English first, then the languages found by their own names (their
        /// setting.Language.name, else the code); the stored code marked, or English when it is empty or no longer
        /// found.</summary>
        private UWSetupRow LanguageRow()
        {
            System.Collections.Generic.List<string> codes = UWLanguage.Available();
            string[] choices = new string[codes.Count + 1];

            // Every language by its own name, English too (a name in Japanese must show in its own script).
            choices[0] = UWLanguage.EnglishName;

            for (int at = 0; at < codes.Count; at++)
                choices[at + 1] = UWLanguage.DisplayName(codes[at]);

            return new UWSetupRow
            {
                Kind = Kind.ChoiceRow, Id = Defs.Language.LabelId, Def = Defs.Language, Choices = choices, ChoiceColumns = s_windowChoiceColumns,
                Advance = 36f,
                GetIndex = () => codes.FindIndex(code => string.Equals(code, Settings.Language, System.StringComparison.OrdinalIgnoreCase)) + 1,
                Choose = choice =>
                {
                    string code = choice <= 0 || choice > codes.Count ? string.Empty : codes[choice - 1];

                    Settings.Language = code;
                    Settings.Save();

                    // At once: this page is built anew in the new language.
                    if (!string.Equals(code, UWLanguage.Current, System.StringComparison.OrdinalIgnoreCase))
                        UWLanguage.Switch(Scene, code);
                }
            };
        }

        /// <summary>The game folder can be chosen: over the main menu, or on the first-run screen.</summary>
        private bool FolderReachable()
        {
            return Scene.Screens.MainMenuTakesBar || _firstRun;
        }
    }
}
