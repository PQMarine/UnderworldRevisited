#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CLASSIC OPTIONS MENU'S STATE MACHINE (UWHudOptions keeps the drawing, the input, the holds and the messages):
    /// which screen the panel shows (the top menu, save, restore, detail, quit, music, sound),
    /// which picture of OPTBTNS.GR stands on each of its seven slots and which background behind
    /// them, which slot the key highlight lights and how the arrow keys move it, which slots can be
    /// chosen at all, and what a choice does - a page change here, or an outcome the view carries
    /// out (a save name to type, a slot to restore, a setting to switch, the detail level, the quit,
    /// the panel closed).
    ///
    /// The screens are the original's (ovr130_2AA and the entry table from 0x1A6D
    /// for the music and sound screens, ovr130_0 and ovr130_6F2 for the keys): the picture numbers
    /// in OPTBTNS.GR follow the reference (uimanager_options.OptionButtonIndices) - for uw1 they
    /// are directly the picture numbers, only uw2 first cuts its buttons to shape.
    /// </summary>
    public sealed class UWOptionsMenuModel
    {
        public enum PageEnum
        {
            Closed,
            Top,
            Restore,
            Save,
            Detail,
            Quit,
            Music,
            Sound
        }

        /// <summary>What the view has to do after a choice - the page is already changed.</summary>
        public enum ActionEnum
        {
            None,

            /// <summary>SAVE on the top menu: the view asks whether saving refuses (the Void,
            /// "partway"; UWHudOptions.RefusesToSave) and, if not, calls ShowSave and lists the
            /// games.</summary>
            AskSave,

            /// <summary>The restore screen is up: the view lists the four games in the scroll.</summary>
            ListSaves,

            /// <summary>A save slot (Value) was chosen: the view starts typing its name.</summary>
            BeginSaveName,

            /// <summary>A restore slot (Value) was chosen: the view restores it, or says nothing is
            /// there and stays on the screen.</summary>
            Restore,

            /// <summary>Music on (Value 1) or off (0); the screen shows the new state, unless the
            /// panel closes (ClosesPanel, opened by a Ctrl shortcut).</summary>
            SetMusic,

            SetSound,

            /// <summary>The detail level (Value, UWGraphicsDetail.LevelEnum's number); the view
            /// sets it and shows the screen anew with ShowDetail.</summary>
            SetDetail,

            /// <summary>VERY HIGH: the level set, then the effects window opens (the setup bar's, with
            /// the bar).</summary>
            SetDetailAndOpenEffects,

            /// <summary>YES on the quit question: back to the main menu (the panel closes).</summary>
            QuitToMainMenu
        }

        /// <summary>A choice's outcome: the action, its value, and whether the view closes the
        /// panel (which also closes this model, Close).</summary>
        public readonly struct Outcome
        {
            public readonly ActionEnum Action;

            public readonly int Value;

            public readonly bool ClosesPanel;

            public Outcome(ActionEnum action, int value, bool closesPanel)
            {
                Action = action;
                Value = value;
                ClosesPanel = closesPanel;
            }

            public static readonly Outcome None = new Outcome(ActionEnum.None, 0, false);
        }

        // ------------------------------------------------- Picture numbers in OPTBTNS.GR

        public const int AllOptionButtons = 1;

        public const int AllSaveButtons = 2;

        public const int SaveGame = 6;

        public const int RestoreGame = 8;

        public const int Music = 10;

        public const int Sound = 12;

        public const int Detail = 14;

        public const int DetailButtons = 5;

        public const int LowDetail = 38;

        /// <summary>"QUIT GAME: ARE YOU SURE?" with its two buttons - YES on slot 2, NO on slot 3
        /// (matched against the panel, OPTBTNS 3).</summary>
        public const int QuitBackground = 3;

        public const int Yes = 57;

        public const int No = 59;

        /// <summary>"DETAIL LEVEL IS: LOW" - the three others follow (53 to 56). 34 by 18, one pixel
        /// further up and left than the slot grid (matched against the detail panel, OPTBTNS 5).</summary>
        public const int DetailLabel = 53;

        public const int ReturnToGame = 16;

        public const int QuitGame = 18;

        public const int Cancel = 24;

        // THE MUSIC AND SOUND SCREENS (ovr130_2AA and the entry table from
        // 0x1A6D): background 4, the state at the top ("MUSIC IS ON." / "... OFF.", "SOUND IS
        // ON." / "... OFF"), under it "TURN MUSIC:" / "TURN SOUND:", then ON, OFF and DONE.

        public const int OnOffBackground = 4;

        public const int On = 20;

        public const int Off = 22;

        /// <summary>The DONE of the music and sound screens; the detail screen has its own
        /// (DetailDone).</summary>
        public const int OnOffDone = 26;

        public const int MusicIsOn = 47;

        public const int MusicIsOff = 48;

        public const int SoundIsOn = 49;

        public const int SoundIsOff = 50;

        public const int TurnMusic = 51;

        public const int TurnSound = 52;

        /// <summary>The detail screen's DONE: picture 28 in the original's table, not 26.</summary>
        public const int DetailDone = 28;

        public const int Save1 = 30;

        public const int RestoreGameLabel = 46;

        /// <summary>Each button has two pictures: the idle one and, one further, the
        /// highlighted one.</summary>
        public const int HighlightOffset = 1;

        /// <summary>No picture at this slot.</summary>
        public const int NoPicture = -1;

        /// <summary>The seven slots of the panel (UWClassicLayout.Options).</summary>
        public const int EntryCount = UWClassicLayout.Options.EntryCount;

        /// <summary>The entries of the top menu, counted from the top (the original counts them
        /// from the bottom: quit 0 ... save 6).</summary>
        public const int TopSave = 0;

        public const int TopRestore = 1;

        public const int TopMusic = 2;

        public const int TopSound = 3;

        public const int TopDetail = 4;

        public const int TopReturn = 5;

        public const int TopQuit = 6;

        /// <summary>The save and restore screens' slots: the first game on slot 1, cancel on 5.</summary>
        public const int SlotCount = 4;

        public const int SlotCancel = 5;

        // ------------------------------------------------- State

        public PageEnum Page { get; private set; } = PageEnum.Closed;

        /// <summary>The panel was opened by a Ctrl shortcut (the original's flag 0x1A34): then the
        /// music and sound screens close the whole panel after their choice instead of going back
        /// to the top menu.</summary>
        public bool OpenedByShortcut { get; private set; }

        /// <summary>The background picture of the screen, NoPicture while closed.</summary>
        public int Background { get; private set; } = NoPicture;

        private readonly int[] _entries = new int[EntryCount];

        /// <summary>Which picture lies on which slot - for highlighting and to know whether a slot
        /// is clickable at all; NoPicture leaves a slot empty.</summary>
        public int EntryAt(int entry)
        {
            return _entries[entry];
        }

        /// <summary>The entry the keys have highlighted, -1 for none (then the mouse's counts).</summary>
        public int KeyEntry { get; private set; } = -1;

        /// <summary>The menu the key highlight belongs to - a new menu starts without one.</summary>
        private PageEnum _keyMenu = PageEnum.Closed;

        public UWOptionsMenuModel()
        {
            SetEntries(NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture);
        }

        public bool IsOpen => Page != PageEnum.Closed;

        /// <summary>A slot moved away from its grid position: the detail screen's label lies one
        /// pixel further up and left; every other screen uses the grid.</summary>
        public (int DeltaX, int DeltaY) EntryOffset(int entry)
        {
            return Page == PageEnum.Detail && entry == 0 ? (-1, -1) : (0, 0);
        }

        // ------------------------------------------------- Opening and closing

        /// <summary>The panel opens on the top menu (the holds are the view's).</summary>
        public void Open()
        {
            OpenedByShortcut = false;
            ShowTop();
        }

        /// <summary>
        /// THE ORIGINAL'S CTRL SHORTCUTS (the key table sends Ctrl+S, R, M, F, D
        /// and Q to ovr130_7E8, which sets the top menu and has ovr130_6F2 choose its entry through
        /// ovr130_689 - s 6, r 5, m 4, f 3, d 2, q 0 from the bottom): they open the options and
        /// choose that entry as a click would, and the panel stays open on that entry's screen -
        /// the options loop ovr130_0 runs on. The flag 0x1A34 stays set meanwhile, so the music
        /// and sound screens then close the whole panel after their choice (OpenedByShortcut).
        /// The view opens (Open), marks this, then chooses the entry.
        /// </summary>
        public void MarkOpenedByShortcut()
        {
            OpenedByShortcut = true;
        }

        /// <summary>Closed: no screen, no pictures, the shortcut flag cleared.</summary>
        public void Close()
        {
            Page = PageEnum.Closed;
            OpenedByShortcut = false;
            SetEntries(NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture, NoPicture);
        }

        // ------------------------------------------------- The screens

        /// <summary>Fills the seven slots; NoPicture leaves a slot empty.</summary>
        private void SetEntries(int background, int entry0, int entry1, int entry2, int entry3, int entry4, int entry5, int entry6)
        {
            Background = background;
            _entries[0] = entry0;
            _entries[1] = entry1;
            _entries[2] = entry2;
            _entries[3] = entry3;
            _entries[4] = entry4;
            _entries[5] = entry5;
            _entries[6] = entry6;
        }

        /// <summary>
        /// THE HIGHLIGHT A SCREEN STARTS WITH (the original lights the top entry at once, as its
        /// screens' drawing routines show): the top menu
        /// SAVE, the save and load screens the first slot, the detail screen the current level,
        /// the quit question NO, the music and sound screens the button of the current state.
        /// </summary>
        private void SetKeyHighlight(int entry)
        {
            KeyEntry = entry;
            _keyMenu = Page;
        }

        /// <summary>The top screen: seven buttons, as in the original.</summary>
        public void ShowTop()
        {
            Page = PageEnum.Top;
            SetEntries(AllOptionButtons, SaveGame, RestoreGame, Music, Sound, Detail, ReturnToGame, QuitGame);
            SetKeyHighlight(0);
        }

        /// <summary>
        /// The save screen: heading, the four slots, cancel - the same layout as
        /// for loading, only with "Save Game" as heading. The reference puts exactly the
        /// picture of the topmost button on the first slot for it.
        /// </summary>
        public void ShowSave()
        {
            Page = PageEnum.Save;
            SetEntries(AllSaveButtons, SaveGame, Save1, Save1 + 2, Save1 + 4, Save1 + 6, Cancel, NoPicture);
            SetKeyHighlight(1);
        }

        /// <summary>
        /// The load screen: a heading, the four slots and cancel.
        ///
        /// The NAMES are not on the buttons but in the scroll - exactly that is
        /// how the reference does it (listsaves), and therefore the slots only have one
        /// picture each with "I" to "IV".
        /// </summary>
        public void ShowRestore()
        {
            Page = PageEnum.Restore;
            SetEntries(AllSaveButtons, RestoreGameLabel, Save1, Save1 + 2, Save1 + 4, Save1 + 6, Cancel, NoPicture);
            SetKeyHighlight(1);
        }

        /// <summary>
        /// The music or the sound screen (ovr130_2AA): the state and "TURN ...:" over ON, OFF and
        /// DONE, the button of the current state lit.
        /// </summary>
        public void ShowOnOff(bool music, bool on)
        {
            Page = music ? PageEnum.Music : PageEnum.Sound;

            int state = music ? (on ? MusicIsOn : MusicIsOff) : (on ? SoundIsOn : SoundIsOff);

            SetEntries(OnOffBackground, state, music ? TurnMusic : TurnSound, On, Off, OnOffDone, NoPicture, NoPicture);
            SetKeyHighlight(on ? 2 : 3);
        }

        /// <summary>
        /// The detail screen of the original, with new meanings: LOW the
        /// palette renderer, MEDIUM Remastered without effects, HIGH Remastered with all of them,
        /// VERY HIGH the viewer's own values on the effects screen (see UWGraphicsDetail). The
        /// panel carries "SET NEW LEVEL TO:" itself; the label at the top names the current level
        /// (0 to 3), one pixel up and left of the grid (EntryOffset).
        /// </summary>
        public void ShowDetail(int currentLevel)
        {
            Page = PageEnum.Detail;
            SetEntries(DetailButtons, DetailLabel + currentLevel, NoPicture, LowDetail, LowDetail + 2, LowDetail + 4, LowDetail + 6, DetailDone);
            SetKeyHighlight(2 + currentLevel);
        }

        /// <summary>
        /// "Quit Game" asks first, as in the original, and then goes BACK TO THE MAIN MENU instead of
        /// ending the program - from there one can load, start a new character
        /// or really quit. The panel is the same in both control schemes.
        /// </summary>
        public void ShowQuit()
        {
            Page = PageEnum.Quit;
            SetEntries(QuitBackground, NoPicture, NoPicture, Yes, No, NoPicture, NoPicture, NoPicture);
            SetKeyHighlight(3);
        }

        // ------------------------------------------------- The key highlight

        /// <summary>
        /// THE KEYS (as in the original's options loop ovr130_0 and ovr130_6F2: arrows and Enter work in the options):
        /// Up and Down move the
        /// highlight one entry - Space moves it down too -, Enter chooses it, Escape closes the
        /// panel (ovr130_1BE). The highlight stops at the ends and does not step onto an entry
        /// that cannot be chosen. NO MOUSE HOVER (as in the original): only
        /// this highlight is ever lit - the pointer over an entry lights nothing, a click just
        /// chooses the entry under it. A new menu starts without a highlight of the keys.
        /// </summary>
        public void ResetKeyEntryIfPageChanged()
        {
            if (_keyMenu != Page)
            {
                _keyMenu = Page;
                KeyEntry = -1;
            }
        }

        /// <summary>One step of the key highlight, Up (-1) or Down (1).</summary>
        public void StepKey(int step)
        {
            KeyEntry = StepKeyEntry(KeyEntry, step);
        }

        /// <summary>One step of the key highlight (entries counted from the top). Without a
        /// highlight yet, Down starts on the first entry that can be chosen and Up on the last;
        /// otherwise it moves one entry and stays where it is at the end or before an entry that
        /// cannot be chosen, as the original's ovr130_6F2 does.</summary>
        public int StepKeyEntry(int from, int step)
        {
            if (from < 0)
            {
                for (int at = step > 0 ? 0 : EntryCount - 1; at >= 0 && at < EntryCount; at += step)
                {
                    if (IsKeyEntryUsable(at))
                        return at;
                }

                return -1;
            }

            int to = from + step;

            return to >= 0 && to < EntryCount && IsKeyEntryUsable(to) ? to : from;
        }

        public bool IsKeyEntryUsable(int entry)
        {
            return _entries[entry] != NoPicture && IsEntryClickable(entry);
        }

        /// <summary>A CLICK MOVES THE HIGHLIGHT onto the entry it chooses, so the chosen save game
        /// stays lit while its name is typed or it loads.</summary>
        public void HighlightByClick(int entry)
        {
            KeyEntry = entry;
        }

        /// <summary>Only one is ever highlighted, and the heading never - it has no second picture
        /// at all.</summary>
        public bool IsLit(int entry)
        {
            return entry == KeyEntry && IsEntryClickable(entry);
        }

        /// <summary>The picture the slot shows: its own, one further when lit.</summary>
        public int PictureOf(int entry)
        {
            return _entries[entry] + (IsLit(entry) ? HighlightOffset : 0);
        }

        /// <summary>The heading of the load and save screens is not a button.</summary>
        public bool IsEntryClickable(int entry)
        {
            if (Page == PageEnum.Detail)
                return entry >= 2;

            if (Page == PageEnum.Quit)
                return entry == 2 || entry == 3;

            if (Page == PageEnum.Music || Page == PageEnum.Sound)
                return entry >= 2 && entry <= 4;

            return !((Page == PageEnum.Restore || Page == PageEnum.Save)
                && entry == 0);
        }

        // ------------------------------------------------- A choice

        /// <summary>The settings a screen is drawn from: the music and sound switches, the detail
        /// level (UWGraphicsDetail.LevelEnum's number).</summary>
        public readonly struct Settings
        {
            public readonly bool MusicOn;

            public readonly bool SoundOn;

            public readonly int DetailLevel;

            public Settings(bool musicOn, bool soundOn, int detailLevel)
            {
                MusicOn = musicOn;
                SoundOn = soundOn;
                DetailLevel = detailLevel;
            }
        }

        /// <summary>A click or Enter on an entry: the page changes here, the outcome tells the view
        /// what to carry out.</summary>
        public Outcome Choose(int entry, Settings settings)
        {
            if (Page == PageEnum.Top)
            {
                switch (entry)
                {
                    case TopSave:
                        // The Void and "partway" refuse here, not at the opener (check_save) - the
                        // view asks, then ShowSave.
                        return new Outcome(ActionEnum.AskSave, 0, false);

                    case TopRestore:
                        ShowRestore();
                        return new Outcome(ActionEnum.ListSaves, 0, false);

                    case TopReturn:
                        return new Outcome(ActionEnum.None, 0, true);

                    case TopQuit:
                        ShowQuit();
                        return Outcome.None;

                    // Music and sound: the original's own screens.
                    case TopMusic:
                        ShowOnOff(true, settings.MusicOn);
                        return Outcome.None;

                    case TopSound:
                        ShowOnOff(false, settings.SoundOn);
                        return Outcome.None;

                    case TopDetail:
                        ShowDetail(settings.DetailLevel);
                        return Outcome.None;
                }

                return Outcome.None;
            }

            if (Page == PageEnum.Detail)
                return ChooseDetailEntry(entry);

            if (Page == PageEnum.Music || Page == PageEnum.Sound)
                return ChooseOnOffEntry(entry, settings);

            if (Page == PageEnum.Quit)
            {
                if (entry == 2)
                    return new Outcome(ActionEnum.QuitToMainMenu, 0, true);

                if (entry == 3)
                    ShowTop();

                return Outcome.None;
            }

            if (Page == PageEnum.Save)
            {
                if (entry == SlotCancel)
                    ShowTop();
                else if (entry >= 1 && entry <= SlotCount)
                    return new Outcome(ActionEnum.BeginSaveName, entry, false);

                return Outcome.None;
            }

            if (Page != PageEnum.Restore)
                return Outcome.None;

            if (entry == SlotCancel)
            {
                ShowTop();

                return Outcome.None;
            }

            // Nothing on the slot - message, and stay on the load screen, just as in the original
            // (the view's part).
            return new Outcome(ActionEnum.Restore, entry, false);
        }

        /// <summary>LOW, MEDIUM and HIGH set the level and draw the screen anew (the view, with
        /// ShowDetail); VERY HIGH also opens the effects screen; DONE goes back to the top menu.</summary>
        private Outcome ChooseDetailEntry(int entry)
        {
            switch (entry)
            {
                case 2:
                case 3:
                case 4:
                    return new Outcome(ActionEnum.SetDetail, entry - 2, false);

                case 5:
                    return new Outcome(ActionEnum.SetDetailAndOpenEffects, 3, false);

                case 6:
                    ShowTop();
                    return Outcome.None;
            }

            return Outcome.None;
        }

        /// <summary>
        /// A choice on the music or sound screen (ovr130_3B5, ovr130_40D): ON and OFF switch and
        /// draw the screen anew, DONE switches nothing. Opened by a Ctrl shortcut, every one of
        /// the three closes the panel; otherwise ON and OFF stay on the screen and DONE goes back
        /// to the top menu.
        /// </summary>
        private Outcome ChooseOnOffEntry(int entry, Settings settings)
        {
            bool music = Page == PageEnum.Music;
            bool on = music ? settings.MusicOn : settings.SoundOn;
            ActionEnum action = ActionEnum.None;

            if (entry == 2 || entry == 3)
            {
                on = entry == 2;
                action = music ? ActionEnum.SetMusic : ActionEnum.SetSound;
            }

            if (OpenedByShortcut)
                return new Outcome(action, on ? 1 : 0, true);

            if (entry == 4)
                ShowTop();
            else
                ShowOnOff(music, on);

            return new Outcome(action, on ? 1 : 0, false);
        }
    }
}
