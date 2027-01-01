using System.Collections.Generic;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The original's main menu: OPSCR.BYT with the four buttons from OPBTN.GR -
    /// Introduction, Create Character, Acknowledgements, Journey Onward (the reference:
    /// uimanager_mainmenu). Each button has two images, the second lights up under the
    /// pointer.
    ///
    /// WHEN IT APPEARS: at every launch after the company logos (see UWIntroPlayer), and after
    /// the victory screens. Not after loading a save game or starting a new character - both
    /// are scene reloads that come from this menu.
    ///
    /// BEHIND IT there is no world at launch (UWSessionWorld.HasWorld): the last save game is not
    /// loaded automatically, a game is started from here only.
    /// The static data is prepared meanwhile and reused by the game that is started.
    ///
    ///   Introduction      plays the introduction (CS000) and comes back
    ///   Create Character  UWCharacterCreationScreen
    ///   Acknowledgements  sequence 0xA (CS012), the acknowledgements
    ///   Journey Onward    the four savegame slots, a click loads
    ///
    /// Escape does not close the menu - as in the original there is no world to return to.
    ///
    /// SCREEN ONLY: where the second game could not start (IUWGameProfile.IsPlayable), the scene's start hands over its main
    /// menu screen and nothing else - no buttons, no music, no data behind it; the menu bar over it offers the Game window
    /// only, to switch back (UWGameStart.SwitchGame).
    ///
    /// THE SECOND GAME'S MAIN MENU: the second game's main menu has its own
    /// screen and OPBTN.GR's buttons at the first game's places (Underworld Exhumed uw2 ui/MAINMENU.C:131,
    /// the same four as uw1's) - three of them, as the original shows without a saved game. Create
    /// Character opens the second game's creation (UWCharacterCreationScreenUw2). Its music
    /// is the second game's menu theme, which the game's part asks for (RequestTheme, MAINMENU.C:147); the menu bar offers the
    /// Game window only. ITS LINES are UWMainMenuUw2's, handed by its
    /// front end; this class keeps the shared machinery.
    ///
    /// ITS RULES (MAINMENU.C real_start, parse_start_input, parse_start_mouse,
    /// do_journey; UWClassicLayoutUw2.MainMenu): one button is always lit - Create Character without a
    /// save, Journey Onward with one; the cursor keys (and Ctrl+F, N, B, P) move the light, Home and Page Up
    /// to the first, End and Page Down to the last, Enter presses; a mouse press lights what is under the
    /// pointer while it is held and letting go on a button presses it - no light on a pointer only passing.
    /// Journey Onward lists the saves found, only those, centred in FONT_BIG (lit colour 7, the rest 0xCD),
    /// with the same keys, Escape and Alt+X back; the one chosen shows "You reenter the Underworld . . ." a
    /// moment and starts the session from it. Escape on the buttons does nothing, as there; Alt+X there would
    /// end the program and is left out.
    /// </summary>
    public class UWMainMenu : UWSceneBehaviour
    {
        /// <summary>Where the four buttons sit (the reference's scene, divided by four).</summary>
        private static readonly Vector2Int[] s_buttonPositions =
            System.Array.ConvertAll(UWClassicLayout.MainMenu.Buttons, button => new Vector2Int(button.X, button.Y));

        internal const int ButtonCount = 4;

        internal const int IntroductionButton = 0;

        internal const int CreateCharacterButton = 1;

        internal const int AcknowledgementsButton = 2;

        internal const int JourneyOnwardButton = 3;

        internal const int IntroductionCutscene = 0;

        internal const int AcknowledgementsCutscene = 0xA;

        /// <summary>The list of savegames, centred below the lettering.</summary>
        private const int SaveListTop = UWClassicLayout.MainMenu.SaveListTop;

        private const int SaveListPitch = UWClassicLayout.MainMenu.SaveListPitch;

        /// <summary>Palette of the screen and the two text colours of the list (the reference:
        /// PaletteIndexSaveGameSelected 0xA2, ...UnSelected 0xAA).</summary>
        private const int ScreenPalette = UWClassicLayout.MainMenu.Palette;

        private const int SelectedColourIndex = UWClassicLayout.MainMenu.SelectedColourIndex;

        private const int UnselectedColourIndex = UWClassicLayout.MainMenu.UnselectedColourIndex;

        internal enum Mode
        {
            Hidden,
            Buttons,
            SaveList,
            Cutscene,
            CharacterCreation,

            /// <summary>A screen without buttons (ShowScreenOnly).</summary>
            ScreenOnly
        }

        /// <summary>THE GAME'S OWN PART OF THE MENU: UWMainMenuUw2, handed by the
        /// second game's front end (InitWithPart), or null - the first game's lines are this class's own.</summary>
        private UWMainMenuUw2 _part;

        /// <summary>The buttons the menu shows: four, or as many as the game's part shows.</summary>
        private int ShownButtons => _part != null ? _part.ShownButtons : ButtonCount;

        private DataImport _data;
        private Canvas _canvas;
        private RectTransform _frame;
        private RawImage _background;
        private readonly RawImage[] _buttons = new RawImage[ButtonCount];
        private readonly Texture2D[] _buttonOff = new Texture2D[ButtonCount];
        private readonly Texture2D[] _buttonOn = new Texture2D[ButtonCount];
        private readonly RawImage[] _saveLabels = new RawImage[UWSavegameSlots.SlotCount];
        private readonly string[] _saveNames = new string[UWSavegameSlots.SlotCount];
        private int _hover = -1;
        private Mode _mode = Mode.Hidden;
        private bool _autoShowDone;

        /// <summary>A sequence played last frame (UWSceneObjects.IntroPlayer), for the second game's menu theme after it.</summary>
        private bool _sequenceWasPlaying;
        private int _startFrame;
        private UWIntroPlayer _intro;
        private UWCharacterCreationScreen _characterCreation;

        /// <summary>The port's version in the bottom right corner (Application.version, the player
        /// settings' bundleVersion), so a player can name it in a report.</summary>
        private Text _version;

        /// <summary>Its distance from the screen's right and bottom edge, in screen pixels.</summary>
        private const int VersionMargin = 2;

        /// <summary>
        /// THE OTHER GAME IN THE BOTTOM LEFT CORNER (the bar's Game window shows only with the mouse at the top, so players
        /// asked how to switch from UW1 to UW2): "> Ultima Underworld II" over the first game's buttons, "> Ultima Underworld" over the second's, in the version
        /// line's font and outline, lit under the pointer. A click or the pad's A is UWGameStart.SwitchGame, as the Game window's
        /// choice; the pad steps onto it after the buttons. Shown only when the installation holds the other game
        /// (UWInstallation.Offered) and only with the buttons, not over the save list.
        ///
        /// THE OTHER GAME'S TITLE PICTURE: the other game's animated title (CS011, page 1), its last frame before the
        /// loop back, 320x200 shrunk to 48x30 of the frame's units, in a one-pixel dark frame that turns gold under the
        /// pointer. A text caption would run into the second game's red "Beta (i)" and read as "Ultima Underworld Beta", and
        /// two lines do not suit the arrow. Read straight
        /// from the other game's image (UWGogInstall.ReadGameFile), whose extraction may not exist; nothing of it is
        /// shipped. Where it cannot be read, the name as a line of text ("> Ultima Underworld II") stands in its place.
        /// </summary>
        private Image _switchFrame;

        /// <summary>The title picture inside _switchFrame.</summary>
        private RawImage _switchPicture;

        /// <summary>The name as text, where the picture cannot be read.</summary>
        private Text _switch;

        /// <summary>What is shown now: _switchFrame or _switch (the pad stepper's and the hit test's rectangle).</summary>
        private Graphic _switchShown;

        private IUWGameProfile _switchTo;

        /// <summary>The picture's size in the frame's units (the original's pixels): 320x200 over 6.67.</summary>
        private const float SwitchPictureWidth = 48f;

        private const float SwitchPictureHeight = 30f;

        /// <summary>The frame around it, in the frame's units.</summary>
        private const float SwitchFrameWidth = 1f;

        /// <summary>The frame's lower left corner from the screen's, in the frame's units.</summary>
        private const float SwitchLeft = 2f;

        private const float SwitchBottom = 2f;

        private static readonly Color s_switchFrameColour = new Color32(0x14, 0x14, 0x14, 0xFF);

        /// <summary>The text's size in the frame's units, a step above the version's so it is seen.</summary>
        private const int SwitchFontSize = 8;

        private static readonly Color s_switchColour = new Color(0.92f, 0.92f, 0.92f);

        /// <summary>Lit under the pointer, in the newer release line's gold.</summary>
        private static readonly Color s_switchLitColour = new Color32(0xE8, 0xC2, 0x5A, 0xFF);

        /// <summary>The titles' pictures by game, read once per run (null: tried, not readable). Kept over the scene's
        /// restart at a switch.</summary>
        private static readonly Dictionary<IUWGameProfile, Texture2D> s_titlePictures = new Dictionary<IUWGameProfile, Texture2D>();

        /// <summary>The animated title, CS011 (octal), as UWSplashSequence plays it; page 1 is its picture.</summary>
        private const int TitleCutscene = 9;

        /// <summary>Its size in screen pixels: the modern font, readable over UW2's busy foot where the
        /// small pixel font is not.</summary>
        private const int VersionFontSize = 7;

        /// <summary>Its outline, in the frame's units (original pixels).</summary>
        private const float VersionOutline = 0.3f;

        /// <summary>The newer release's line above it, a little smaller than the version's size.</summary>
        private const int UpdateLineFontSize = 5;

        /// <summary>UWUpdateChecker.Version when the version line was last written - a newer one rewrites it.</summary>
        private int _versionShownFor = -1;

        /// <summary>Whether the option was on when the line was written - switched in the Game window over the menu, the
        /// line and the check follow at once.</summary>
        private bool _versionShownChecking;

        private UWControlScheme _controls;
        private Color32 _selectedColour;
        private Color32 _unselectedColour;

        protected override void Entered()
        {
            JoinInput(UWInputLayer.MainMenuSaves, () => _mode == Mode.SaveList);
            JoinInput(UWInputLayer.ScreenMenu, () => Scene.Screens.IsMainMenuOpen);
        }

        public void Init(DataImport data)
        {
            // The screens outlive the scene (UWOpenScreens): after "Journey Onward" it would otherwise
            // still be open, and the game would keep the cross pointer and locked keys.
            Scene.Screens.IsMainMenuOpen = false;
            Scene.Screens.IsMainMenuPictureOnly = false;
            _part = null;

            _data = data;
            _startFrame = Time.frameCount;
            _autoShowDone = false;

            ReadColours();
        }

        /// <summary>A game's own main menu over its data, with the part its front end hands (UWMainMenuUw2): shown at
        /// once.</summary>
        internal void InitWithPart(DataImport data, UWMainMenuUw2 part)
        {
            Init(data);

            _part = part;
            _autoShowDone = true;

            Show();
        }

        /// <summary>The menu's own pieces for its game's part (UWMainMenuUw2).</summary>
        internal DataImport Data => _data;

        internal RawImage[] Buttons => _buttons;

        internal RawImage[] SaveLabels => _saveLabels;

        internal string[] SaveNames => _saveNames;

        internal RawImage[] Captions => _buttonCaptions;

        internal RawImage[,] CaptionShadows => _buttonCaptionShadows;

        internal Mode MenuMode
        {
            get { return _mode; }
            set { _mode = value; }
        }

        /// <summary>The menu leaves for a session the part starts (its save list's reenter).</summary>
        internal void CloseForSession()
        {
            _mode = Mode.Hidden;
            Scene.Screens.IsMainMenuOpen = false;
            SetModal(false);
        }

        /// <summary>The two text colours of the save list, through the colour help (see
        /// UWColourVision).</summary>
        private void ReadColours()
        {
            if (_data == null)
                return;

            _selectedColour = UWColourVision.Apply(UWScreenUi.GetColour(_data.GameData.Palettes, ScreenPalette, SelectedColourIndex));
            _unselectedColour = UWColourVision.Apply(UWScreenUi.GetColour(_data.GameData.Palettes, ScreenPalette, UnselectedColourIndex));

            _colourVersion = UWColourVision.Version;
            _languageVersion = UWText.LanguageVersion;
        }

        /// <summary>Which state of the colour help the pictures were built from - they are built once
        /// and would otherwise keep their colours until the next start.</summary>
        private int _colourVersion = -1;

        /// <summary>Which language the pictures were built in: a language may bring its own captions
        /// (UWPicturePack, Languages/&lt;code&gt;/pictures), and the pictures are rebuilt when it changes.</summary>
        private int _languageVersion = -1;

        private void RefreshColours()
        {
            // The screen-only picture came with the colour help of its start (no data to build it anew).
            if (_canvas == null || (_colourVersion == UWColourVision.Version && _languageVersion == UWText.LanguageVersion)
                || _mode == Mode.ScreenOnly)
                return;

            ReadColours();

            FilterMode filter = Scene.Tuning != null
                ? Scene.Tuning.TextureFilterMode : FilterMode.Point;

            Texture2D background = UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPSCR, 0, filter);

            if (background != null)
            {
                Destroy(_background.texture);
                UWScreenUi.SetTexture(_background, background);
            }

            for (int at = 0; at < ButtonCount; at++)
            {
                Destroy(_buttonOff[at]);
                Destroy(_buttonOn[at]);

                _buttonOff[at] = UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPBTN, at * 2, filter);
                _buttonOn[at] = UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPBTN, (at * 2) + 1, filter);

                SetButton(at, at == _hover);
            }

            if (_mode == Mode.SaveList)
            {
                for (int slot = 0; slot < UWSavegameSlots.SlotCount; slot++)
                    DrawSaveLabel(slot, slot == _hover);
            }
        }

        /// <summary>The menu gone, the bar is not offered for it: the static would keep its last frame's yes. In the second game's session,
        /// whose scene has no running menu, the bar would open under the mouse as
        /// over the menu, and a switch to Modern there would hand the pointer to the mouse look under the open page.</summary>
        private void OnDisable()
        {
            Scene.Screens.MainMenuTakesBar = false;
        }

        private void Update()
        {
            RefreshColours();

            // The game's own pointer over its menu, save list and creation (UWMainMenuUw2.ApplyPointer).
            if (Scene.Screens.IsMainMenuOpen && _part != null && _mode != Mode.Hidden && _mode != Mode.Cutscene)
                _part.ApplyPointer();

            // THE SECOND GAME'S MENU THEME AFTER ANY SEQUENCE OVER IT: without a save the opening plays cutscenes 0 and 1 itself
            // (UWSplashSequence.AfterSplashScreens, real_start's do_intro_scene), past this menu's own Cutscene mode, which is
            // the only one that asked for theme 1 again (MAINMENU.C:147). Ended or cancelled, the menu asks for it now.
            UWIntroPlayer sequence = Scene.IntroPlayer;
            bool sequencePlaying = sequence != null && sequence.IsPlaying;

            if (_sequenceWasPlaying && !sequencePlaying && Scene.Screens.IsMainMenuOpen && _part != null && _mode != Mode.Cutscene
                && _mode != Mode.CharacterCreation)
                _part.RequestTheme();

            _sequenceWasPlaying = sequencePlaying;

            Scene.Screens.MainMenuTakesBar = Scene.Screens.IsMainMenuOpen && (_mode == Mode.Buttons || _mode == Mode.SaveList || _mode == Mode.ScreenOnly);

            // The menu bar, one of its menus or dialogs has the mouse.
            if (Scene.Screens.MainMenuTakesBar && Scene.Screens.MenuBarTakesInput)
                return;

            switch (_mode)
            {
                case Mode.Hidden:
                    AutoShow();
                    return;

                case Mode.Cutscene:
                    if (_intro == null || !_intro.IsPlaying)
                    {
                        ShowButtons();

                        // The second game's menu asks for its theme again after each choice (MAINMENU.C:147).
                        _part?.RequestTheme();
                    }

                    return;

                case Mode.CharacterCreation:
                    // If character creation has started the game, the scene is already being rebuilt.
                    // Opening again would mean timeScale 0 - and that survives the scene change:
                    // black intro, no movement.
                    if (Scene.GameStart.StartedFrom == UWGameStart.KindEnum.NewCharacter)
                    {
                        _mode = Mode.Hidden;
                        Scene.Screens.IsMainMenuOpen = false;
                        return;
                    }

                    if (_part != null ? !_part.IsCreationOpen
                        : _characterCreation == null || !_characterCreation.IsOpen)
                        ShowButtons();
                    return;

                case Mode.Buttons:
                    if (UpdateVersionLine())
                        return;

                    if (UpdateSwitchLine())
                        return;

                    if (_part != null && _part.UpdateAlphaInfo())
                        return;

                    if (_part != null)
                        _part.UpdateButtons();
                    else
                        UpdateButtons();
                    return;

                case Mode.SaveList:
                    if (_part != null)
                        _part.UpdateSaveList();
                    else
                        UpdateSaveList();
                    return;

                case Mode.ScreenOnly:
                    return;
            }
        }

        /// <summary>
        /// Shows screen (320 x 200, the main menu screen of a game the port cannot play yet) as the
        /// menu's background and nothing else; the bar over it can switch the game (UW2 plan phase 0
        /// step 5). Stays until the scene starts again.
        /// </summary>
        public void ShowScreenOnly(Texture2D screen)
        {
            Scene.Screens.IsMainMenuOpen = true;
            Scene.Screens.IsMainMenuPictureOnly = true;
            _autoShowDone = true;
            _mode = Mode.ScreenOnly;

            _canvas = UWScreenUi.CreateCanvas(transform, "UW Main Menu", UWUiSorting.MainMenu, out _frame);
            _background = UWUiKit.CreateRawImageAt(_frame, "Title Screen", 0, 0);
            UWScreenUi.SetTexture(_background, screen);
            _canvas.gameObject.SetActive(true);

            UWSetupMenu.EnsureForMainMenu(null, Scene);
            SetModal(true);
            Scene.Cover.Hide();
        }

        /// <summary>
        /// At launch, as soon as the logos are done. Waits two frames so that the start routines
        /// of the other components - the intro above all - have run first.
        /// </summary>
        private void AutoShow()
        {
            if (_autoShowDone || _data == null)
                return;

            if (Time.frameCount < _startFrame + 2)
                return;

            if (Scene.GameStart.StartedFrom != UWGameStart.KindEnum.None)
            {
                _autoShowDone = true;
                return;
            }

            if (_intro == null)
                _intro = Scene.IntroPlayer;

            // ALSO WAIT WHILE THE OPENING IS ONLY OWED, not yet running: it waits for the game
            // data, and two frames after the start it is usually not there. Without this the
            // menu would be up when the logos begin.
            if (_intro != null && (_intro.IsPlaying || _intro.IsOpeningPending))
                return;

            _autoShowDone = true;
            Show();
        }

        public void Show()
        {
            if (_data == null)
                return;

            EnsureCanvas();
            ShowButtons();

            // NO WATER BEHIND THE MENU: the second game leaves for its menu by loading the scene again,
            // and in the frame before, with every clock hold released, its terrain starts the rushing anew; the menu's
            // scene has no swimmer to end it. The menu ends it, for both games.
            Scene.Audio.StopWaterLoop();

            // The black cover of the start and of the step after the title (UWSceneStart,
            // UWSplashSequence.AfterSplashScreens) is there so that the game never shows before the
            // menu. Now the menu stands.
            Scene.Cover.Hide();

            float switchTime = Scene.GameStart.TakeSwitchTime();

            if (switchTime >= 0f)
                Debug.Log("[Game] Switched to " + Scene.Installation.Game.Title + ": the main menu stands " + Mathf.RoundToInt(switchTime * 1000f)
                    + " ms after the switch was asked for.");

            // The menu plays "Introduction" (the reference: main.cs, LoadXMI(IntroTheme)); the second game's menu its theme
            // 1, followed by 10 while the menu waits (MAINMENU.C:147, :297; UW2 plan phase 5 part A) - the game's director.
            Scene.Audio.Music.MainMenuShown();
        }

        public void Hide()
        {
            _mode = Mode.Hidden;
            Scene.Screens.IsMainMenuOpen = false;

            Scene.Audio.Music.MainMenuHidden();

            if (_canvas != null)
                _canvas.gameObject.SetActive(false);

            SetModal(false);
            Scene.Holds.ReleaseAll();
        }

        /// <summary>The version in the modern font with its outline, in the frame's bottom right corner;
        /// unsqueezed against the frame's 4:3 pixel proportion, so the letters keep their shape.</summary>
        private void ShowVersion()
        {
            if (_version == null)
                return;

            float factor = UWClassicScreen.HorizontalPixelFactor;

            // A NEWER RELEASE above it (GitHub issue 36, only with the Game window's option on): a click opens its page.
            UWUpdateCheck.State newer = Scene.Updates.Newer;

            _version.text = newer != null
                ? "<size=" + UpdateLineFontSize + "><color=#E8C25A>" + UWText.F("menu.update_available", string.IsNullOrEmpty(newer.Title) ? newer.Tag : newer.Title) + "</color></size>\nv" + Application.version
                : "v" + Application.version;
            _version.rectTransform.localScale = new Vector3(factor > 0f ? 1f / factor : 1f, 1f, 1f);
            // The rect as large as the text, so a click anywhere on the line hits it.
            _version.rectTransform.sizeDelta = new Vector2(_version.preferredWidth, _version.preferredHeight);
            _version.gameObject.SetActive(true);
            _versionShownFor = Scene.Updates.Version;
            _versionShownChecking = Settings.CheckForUpdates;
            Scene.Updates.CheckIfDue();
        }

        /// <summary>The version line while the buttons show: written anew when a check has answered, and a click on it
        /// opens the newer release's page (true: the click is taken).</summary>
        private bool UpdateVersionLine()
        {
            if (_version == null || !_version.gameObject.activeSelf)
                return false;

            if (_versionShownFor != Scene.Updates.Version || _versionShownChecking != Settings.CheckForUpdates)
                ShowVersion();

            if (!Input.Mouse.MouseLeftPressedFree || Scene.Updates.Newer == null
                || !RectTransformUtility.RectangleContainsScreenPoint(_version.rectTransform, Input.Pointer.Position, null))
                return false;

            Scene.Updates.OpenReleasePage();

            return true;
        }

        /// <summary>A text of the switch line: the version line's font and outline, at the bottom left of its parent.</summary>
        private static Text SwitchText(Transform parent, string name, TextAnchor anchor)
        {
            Text text = UWUiKit.CreateText(parent, name, new Vector2(0f, 0f), new Vector2(0f, 0f), anchor,
                s_switchColour, new UWUiKit.TextStyle { KeepsItsFont = true, Effect = UWUiKit.TextEffectEnum.None });

            text.fontSize = SwitchFontSize;

            Outline outline = text.gameObject.AddComponent<Outline>();

            outline.effectColor = UWModernPalette.Outline;
            outline.effectDistance = new Vector2(VersionOutline, -VersionOutline);

            return text;
        }

        /// <summary>The switch line shown (with the buttons, when the installation holds the other game) or hidden.</summary>
        internal void ShowSwitch(bool show)
        {
            if (_switch == null)
                return;

            _switchTo = null;

            if (show)
            {
                foreach (IUWGameProfile game in Scene.Installation.Offered())
                {
                    if (game != Scene.Installation.Game)
                    {
                        _switchTo = game;
                        break;
                    }
                }
            }

            if (_switchTo == null)
            {
                _switch.gameObject.SetActive(false);
                _switchFrame.gameObject.SetActive(false);
                _switchShown = null;
                Scene.Screens.MainMenuSwitchLine = null;
                return;
            }

            // The name before the subtitle: "Ultima Underworld II", not "... : Labyrinth of Worlds".
            string title = _switchTo.Title;
            int colon = title.IndexOf(':');
            string name = colon > 0 ? title.Substring(0, colon) : title;
            Texture2D picture = TitlePicture(_switchTo);

            if (picture != null)
            {
                Scene.Screens.MainMenuSwitchLine = "title picture of " + name;
                _switchPicture.texture = picture;
                _switchPicture.enabled = true;
                _switchShown = _switchFrame;
                _switch.gameObject.SetActive(false);
                _switchFrame.gameObject.SetActive(true);
            }
            else
            {
                float factor = UWClassicScreen.HorizontalPixelFactor;

                Scene.Screens.MainMenuSwitchLine = "> " + name;
                _switch.text = Scene.Screens.MainMenuSwitchLine;
                _switch.rectTransform.localScale = new Vector3(factor > 0f ? 1f / factor : 1f, 1f, 1f);
                _switch.rectTransform.sizeDelta = new Vector2(_switch.preferredWidth, _switch.preferredHeight);
                _switchShown = _switch;
                _switchFrame.gameObject.SetActive(false);
                _switch.gameObject.SetActive(true);
            }

            _switchOver = false;
            _switchKeyLit = false;
            LightSwitch(false);
        }

        /// <summary>The frame, or the text, lit under the pointer or by the keys.</summary>
        private void LightSwitch(bool lit)
        {
            if (_switchShown == _switchFrame)
                _switchFrame.color = lit ? s_switchLitColour : s_switchFrameColour;
            else
                _switch.color = lit ? s_switchLitColour : s_switchColour;
        }

        /// <summary>The game's title picture (CS011 page 1, its last frame before the loop back, by its own palette), read
        /// straight from its image once per run; null where it cannot be read.</summary>
        private Texture2D TitlePicture(IUWGameProfile game)
        {
            Texture2D picture;

            if (s_titlePictures.TryGetValue(game, out picture))
                return picture;

            string image = Scene.Installation.FindImage(game);
            string fileName = UWCutscene.FileName(TitleCutscene, 1);
            byte[] file = image != null ? UWDataImport.Install.UWGogInstall.ReadGameFile(image, game, "CUTS", fileName) : null;
            UWCutscene title = file != null ? new UWCutscene(file) : null;
            byte[] pixels = title != null && title.FrameCount > 0
                ? title.GetFrame(title.FrameCount - (title.HasLastDelta && title.FrameCount > 1 ? 2 : 1))
                : null;

            picture = null;

            if (pixels != null && pixels.Length == title.Width * title.Height)
            {
                int width = title.Width, height = title.Height;
                byte[] palette = title.PaletteRgb;
                Color32[] colours = new Color32[width * height];

                // The file's rows run top down, the texture's bottom up.
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int index = pixels[(y * width) + x] * 3;

                        colours[((height - 1 - y) * width) + x] = new Color32(palette[index], palette[index + 1],
                            palette[index + 2], 0xFF);
                    }
                }

                // Mip maps and a smooth filter: shrunk to a sixth or so, single pixels would flicker in and out.
                picture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                picture.name = "Title picture " + game.Title;
                picture.filterMode = FilterMode.Trilinear;
                picture.wrapMode = TextureWrapMode.Clamp;
                picture.SetPixels32(colours);
                picture.Apply(true, true);
                picture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }

            Debug.Log("[Game] Main menu: the title picture of " + game.Title + (picture != null
                ? " read from " + fileName + " in its image."
                : " not readable (" + (image == null ? "no image" : file == null ? fileName + " not in the image" : "no frame") + "), its name stands instead."));

            s_titlePictures[game] = picture;

            return picture;
        }

        /// <summary>The switch line while the buttons show: lit under the pointer, a click switches the game (true: the
        /// click is taken; the scene starts again).</summary>
        private bool UpdateSwitchLine()
        {
            if (!HasSwitch)
                return false;

            bool over = Input.Pointer.HasMouse
                && RectTransformUtility.RectangleContainsScreenPoint(_switchShown.rectTransform, Input.Pointer.Position, null);

            _switchOver = over;
            LightSwitch(over || _switchKeyLit);

            if (!over || !Input.Mouse.MouseLeftPressedFree)
                return false;

            Scene.GameStart.SwitchGame(_switchTo);

            return true;
        }

        /// <summary>The switch line is shown (with the buttons, when another game is offered).</summary>
        internal bool HasSwitch => _switchShown != null && _switchTo != null && _switchShown.gameObject.activeInHierarchy;

        /// <summary>
        /// THE SWITCH BY THE KEYS: the keys step
        /// onto it as one entry after the buttons, as the pad's stepper does (StepByPad). The menu's input says whether
        /// its light is on the switch; the pointer over it lights it too.
        /// </summary>
        internal void SetSwitchKeyLit(bool lit)
        {
            if (lit == _switchKeyLit)
                return;

            _switchKeyLit = lit;

            if (_switchShown != null)
                LightSwitch(_switchKeyLit || _switchOver);
        }

        /// <summary>Enter on the switch line: the other game, as its click.</summary>
        internal void ChooseSwitch()
        {
            if (HasSwitch)
                Scene.GameStart.SwitchGame(_switchTo);
        }

        private bool _switchOver;

        private bool _switchKeyLit;

        /// <summary>
        /// parse_start_input's keys (MAINMENU.C, the same in both games) over count entries: Right, Down, Ctrl+F and
        /// Ctrl+N step on, Left, Up, Ctrl+B and Ctrl+P back, Home and Page Up to the first, End and Page Down to the last,
        /// the light kept inside them; true when Enter chose the lit one. back: in a list Escape, the pad's B (UWInputLayers)
        /// or Alt+X. Nothing lit (-1, the first game's menu lights by the pointer): a step key lights an entry, Enter
        /// chooses nothing.
        /// </summary>
        internal bool StepByKeys(ref int lit, int count, bool list, out bool back)
        {
            back = false;

            Keyboard keys = Input.Keyboard;

            if (keys == null || count <= 0)
                return false;

            bool ctrl = keys.ctrlKey.isPressed;
            int next = lit;

            if (keys.rightArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame
                || (ctrl && (keys.fKey.wasPressedThisFrame || keys.nKey.wasPressedThisFrame)))
                next++;
            else if (keys.leftArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame
                || (ctrl && (keys.bKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame)))
                next--;
            else if (keys.homeKey.wasPressedThisFrame || keys.pageUpKey.wasPressedThisFrame)
                next = 0;
            else if (keys.endKey.wasPressedThisFrame || keys.pageDownKey.wasPressedThisFrame)
                next = count - 1;
            else if (UWTextEntry.EnterPressed)
            {
                if (lit < 0)
                    return false;

                lit = Mathf.Clamp(lit, 0, count - 1);

                return true;
            }
            else if (list && (Scene.InputLayers.Takes(UWInputLayer.MainMenuSaves) || (keys.altKey.isPressed && keys.xKey.wasPressedThisFrame)))
                back = true;

            if (next != lit || lit >= 0)
                lit = Mathf.Clamp(next, 0, count - 1);

            return false;
        }

        /// <summary>
        /// The first game's light follows the pointer (under, -1 off the entries) only when it moved (or the menu or
        /// list just opened), so a light the keys moved stays until the pointer moves again.
        /// </summary>
        private int FollowPointer(int under)
        {
            Vector2 at = Input.Pointer.Position;
            bool follow = _pointerFresh || at != _lastPointer;

            _pointerFresh = false;
            _lastPointer = at;

            return follow ? under : _hover;
        }

        private bool _pointerFresh = true;

        private Vector2 _lastPointer;

        internal void ShowButtons()
        {
            EnsureCanvas();

            // The second game's menu hands its data on too: the colour page's flask preview composes its
            // flasks through UWFlasksUw2 (the first game's composer does not fit them).
            UWSetupMenu.EnsureForMainMenu(_data, Scene);

            _part?.CountSaves();
            _mode = Mode.Buttons;
            Scene.Screens.IsMainMenuOpen = true;
            _hover = -1;
            _pointerFresh = true;

            _canvas.gameObject.SetActive(true);

            for (int at = 0; at < ButtonCount; at++)
            {
                SetButton(at, false);
                _buttons[at].gameObject.SetActive(at < ShownButtons);
            }

            foreach (RawImage label in _saveLabels)
                label.gameObject.SetActive(false);

            SetModal(true);
            Scene.Holds.Hold(UWClockHolds.MainMenuHold);

            ShowVersion();
            ShowSwitch(true);

            // The game's part: the second game's menu lights a button from the start (real_start's sel).
            _part?.ShowButtons();
        }

        /// <summary>The gamepad steps through the buttons and the save games (UWPadEntryStepper, as in the other
        /// menus); a new mode snaps the pointer onto its first.</summary>
        private readonly UWPadEntryStepper _padStepper = new UWPadEntryStepper();

        private readonly List<Rect> _padRects = new List<Rect>();

        private Mode _steppedMode = Mode.Hidden;

        internal void StepByPad(RawImage[] entries, int count)
        {
            _padRects.Clear();

            for (int at = 0; at < count; at++)
            {
                Rect rect = UWScreenUi.ScreenRectOf(entries[at]);

                if (rect.width > 0f)
                    _padRects.Add(rect);
            }

            // The switch line after the buttons (shown with them only).
            Rect switchRect = _mode == Mode.Buttons && _switchShown != null ? UWScreenUi.ScreenRectOf(_switchShown) : Rect.zero;

            if (switchRect.width > 0f)
                _padRects.Add(switchRect);

            if (_steppedMode != _mode)
            {
                _steppedMode = _mode;
                _padStepper.Opened(Input);
                return;
            }

            _padStepper.Update(Input, _padRects);
        }

        /// <summary>
        /// THE CAPTIONS AS TEXT: a button shows its picture (OPBTN.GR, idle or lit - a
        /// language's own one from its pictures folder, UWPicturePack); where the language has none but
        /// translates the caption (picture.menu.*), the picture is hidden and the caption written over the title
        /// screen's stone in the save list's style - FONTBIG, its two colours for idle and lit, centred on the
        /// picture's middle. The picture stays as the button's area for the pointer. English keeps the pictures.
        /// </summary>
        internal void SetButton(int button, bool lit)
        {
            RawImage buttonImage = _buttons[button];

            UWScreenUi.SetTexture(buttonImage, lit ? _buttonOn[button] : _buttonOff[button]);

            RawImage caption = _buttonCaptions[button];
            string id = button < s_captionIds.Length ? s_captionIds[button] : null;
            UWFont font = _data != null ? _data.GameData.Fonts.Get(UWFonts.FontType.Big) : null;
            bool text = id != null && font != null && buttonImage.texture != null && UWText.T(id) != UWText.English(id)
                && !(UWPictureWords.Files != null && UWPictureWords.Files.Has(UWPicturePack.FileName(UWTexture.TextureTypes.OPBTN, button * 2)));

            buttonImage.color = text ? new Color(1f, 1f, 1f, 0f) : Color.white;

            if (caption == null)
                return;

            if (!text)
            {
                UWTextLabel.Hide(caption);

                for (int shadow = 0; shadow < s_captionShadowOffsets.Length; shadow++)
                    UWTextLabel.Hide(_buttonCaptionShadows[button, shadow]);

                return;
            }

            int left = (buttonImage.texture.width - UWScreenUi.ScreenWidth) / 2;
            int top = (buttonImage.texture.height - CaptionInkRows) / 2 - CaptionInkTop;

            // The game's part draws its captions in its own colours (UWMainMenuUw2.SetCaption).
            if (_part != null)
            {
                _part.SetCaption(button, lit, id, font, left, top);

                return;
            }

            // A black shadow below and right of the letters, as the painted captions have it (measured on
            // OPBTN.GR: one and two pixels); it keeps the text readable on the stone.
            for (int shadowIndex = 0; shadowIndex < s_captionShadowOffsets.Length; shadowIndex++)
            {
                RawImage shadow = _buttonCaptionShadows[button, shadowIndex];

                UWScreenUi.SetText(shadow, font, UWText.T(id), new Color32(0, 0, 0, 255), UWScreenUi.ScreenWidth, true);
                UWScreenUi.Place(shadow, left + s_captionShadowOffsets[shadowIndex], top + s_captionShadowOffsets[shadowIndex]);
            }

            UWScreenUi.SetText(caption, font, UWText.T(id), lit ? _selectedColour : _unselectedColour, UWScreenUi.ScreenWidth, true);
            UWScreenUi.Place(caption, left, top);
        }

        /// <summary>The shadow's copies of a caption, right and down by these pixels.</summary>
        internal static readonly int[] s_captionShadowOffsets = { 1, 2 };

        private readonly RawImage[,] _buttonCaptionShadows = new RawImage[ButtonCount, 2];

        /// <summary>FONTBIG's ink: from its cell's second row, ten rows.</summary>
        private const int CaptionInkTop = 1;

        private const int CaptionInkRows = 10;

        /// <summary>The captions' texts, by button (Introduction, Create Character, Acknowledgements, Journey Onward).</summary>
        private static readonly string[] s_captionIds =
        {
            "picture.menu.introduction", "picture.menu.create_character", "picture.menu.acknowledgements", "picture.menu.journey_onward"
        };

        private readonly RawImage[] _buttonCaptions = new RawImage[ButtonCount];

        /// <summary>
        /// The first game's buttons: lit under the pointer (the pad steps it, StepByPad) and by the keys (StepByKeys, as the
        /// second game's menu has them), the
        /// switch line as one more entry; chosen by a click or by Enter.
        /// </summary>
        private void UpdateButtons()
        {
            StepByPad(_buttons, ShownButtons);

            int under = -1;

            for (int at = 0; at < ShownButtons; at++)
            {
                if (Input.Pointer.IsOver(_buttons[at]))
                {
                    under = at;
                    break;
                }
            }

            bool withSwitch = HasSwitch;
            int lit = FollowPointer(under);
            bool enter = StepByKeys(ref lit, ShownButtons + (withSwitch ? 1 : 0), false, out bool _);

            if (lit != _hover)
            {
                _hover = lit;

                for (int at = 0; at < ButtonCount; at++)
                    SetButton(at, at == _hover);
            }

            SetSwitchKeyLit(withSwitch && _hover == ShownButtons);

            int chosen = enter ? _hover : under >= 0 && Input.Pointer.HasMouse && Input.Mouse.LeftPressed ? under : -1;

            if (withSwitch && chosen == ShownButtons)
            {
                ChooseSwitch();

                return;
            }

            switch (chosen)
            {
                case IntroductionButton:
                    PlayCutscene(IntroductionCutscene);
                    break;

                case CreateCharacterButton:
                    OpenCharacterCreation();
                    break;

                case AcknowledgementsButton:
                    PlayCutscene(AcknowledgementsCutscene);
                    break;

                case JourneyOnwardButton:
                    ShowSaveList();
                    break;
            }
        }

        private void PlayCutscene(int cutscene)
        {
            if (_intro == null)
                _intro = Scene.IntroPlayer;

            if (_intro == null)
                return;

            _mode = Mode.Cutscene;
            _canvas.gameObject.SetActive(false);

            // The cutscene locks input itself and runs on the unscaled clock; whatever world
            // there is stays frozen.
            Scene.Holds.Hold(UWClockHolds.MainMenuHold);
            SetModal(false);

            _intro.PlayCutscene(cutscene);

            if (!_intro.IsPlaying)
                ShowButtons();
        }

        private void OpenCharacterCreation()
        {
            if (_characterCreation == null)
                _characterCreation = GetComponent<UWCharacterCreationScreen>();

            if (_characterCreation == null)
                return;

            _mode = Mode.CharacterCreation;
            _characterCreation.Show();

            if (!_characterCreation.IsOpen)
                ShowButtons();
        }

        /// <summary>Cutscenes one after another, the menu back after the last (UW2 plan phase 5 part C).</summary>
        internal void PlayCutscenes(params int[] cutscenes)
        {
            if (cutscenes == null || cutscenes.Length == 0)
                return;

            if (_intro == null)
                _intro = Scene.IntroPlayer;

            if (_intro == null)
                return;

            _mode = Mode.Cutscene;
            _canvas.gameObject.SetActive(false);
            Scene.Holds.Hold(UWClockHolds.MainMenuHold);
            SetModal(false);

            PlayFrom(cutscenes, 0);

            if (!_intro.IsPlaying)
                ShowButtons();
        }

        private void PlayFrom(int[] cutscenes, int at)
        {
            if (at >= cutscenes.Length)
                return;

            _intro.PlayCutscene(cutscenes[at], () => PlayFrom(cutscenes, at + 1));
        }

        // ------------------------------------------------------------------
        // Journey Onward
        // ------------------------------------------------------------------

        private void ShowSaveList()
        {
            _mode = Mode.SaveList;
            ShowSwitch(false);
            _hover = -1;
            _pointerFresh = true;

            for (int at = 0; at < ButtonCount; at++)
                _buttons[at].gameObject.SetActive(false);

            string root = Scene.Installation.SavegameRoot;

            for (int slot = 0; slot < UWSavegameSlots.SlotCount; slot++)
            {
                _saveNames[slot] = UWSavegameSlots.GetName(root, slot + 1);
                _saveLabels[slot].gameObject.SetActive(true);
                DrawSaveLabel(slot, false);
            }
        }

        private void DrawSaveLabel(int slot, bool selected)
        {
            UWFont font = _data.GameData.Fonts.Get(UWFonts.FontType.Big);

            UWScreenUi.SetText(_saveLabels[slot], font, _saveNames[slot],
                selected ? _selectedColour : _unselectedColour, UWScreenUi.ScreenWidth, true);
        }

        private void UpdateSaveList()
        {
            // B as Escape (UWInputLayers).
            if (Scene.InputLayers.Takes(UWInputLayer.MainMenuSaves))
            {
                ShowButtons();
                return;
            }

            StepByPad(_saveLabels, UWSavegameSlots.SlotCount);

            int under = -1;

            for (int slot = 0; slot < UWSavegameSlots.SlotCount; slot++)
            {
                if (Input.Pointer.IsOver(_saveLabels[slot]))
                {
                    under = slot;
                    break;
                }
            }

            // The keys as on the buttons (StepByKeys); Escape and B were taken above, Alt+X goes back too.
            int lit = FollowPointer(under);
            bool enter = StepByKeys(ref lit, UWSavegameSlots.SlotCount, true, out bool back);

            if (back)
            {
                ShowButtons();
                return;
            }

            if (lit != _hover)
            {
                int old = _hover;
                _hover = lit;

                if (old >= 0)
                    DrawSaveLabel(old, false);

                if (_hover >= 0)
                    DrawSaveLabel(_hover, true);
            }

            int chosen = enter ? _hover : under >= 0 && Input.Pointer.HasMouse && Input.Mouse.LeftPressed ? under : -1;

            if (chosen < 0)
                return;

            string root = Scene.Installation.SavegameRoot;

            // Time must run again before the restart - otherwise the scene starts frozen.
            Scene.Holds.ReleaseAll();

            if (!Scene.GameStart.LoadSlot(root, chosen + 1))
                Scene.Holds.Hold(UWClockHolds.MainMenuHold);
        }

        // ------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------

        internal void SetModal(bool modal)
        {
            if (_controls == null)
                _controls = GetComponentInParent<UWControlScheme>();

            if (_controls == null)
                _controls = Scene.ControlScheme;

            if (_controls != null)
                _controls.SetUiModal("main menu", modal);

            if (modal)
                Input.Pointer.IsShown = true;
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
                return;

            _canvas = UWScreenUi.CreateCanvas(transform, "UW Main Menu", UWUiSorting.MainMenu, out _frame);

            FilterMode filter = Scene.Tuning != null
                ? Scene.Tuning.TextureFilterMode : FilterMode.Point;

            _background = UWUiKit.CreateRawImageAt(_frame, "Title Screen", 0, 0);
            UWScreenUi.SetTexture(_background, UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPSCR, 0, filter));

            for (int at = 0; at < ButtonCount; at++)
            {
                _buttonOff[at] = UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPBTN, at * 2, filter);
                _buttonOn[at] = UWScreenUi.BuildTexture(_data.GameData.Textures, UWTexture.TextureTypes.OPBTN, (at * 2) + 1, filter);

                _buttons[at] = UWUiKit.CreateRawImageAt(_frame, "Button " + (at + 1),
                    s_buttonPositions[at].x, s_buttonPositions[at].y);
                // The shadow first, so the caption lies on it.
                for (int shadow = 0; shadow < s_captionShadowOffsets.Length; shadow++)
                {
                    _buttonCaptionShadows[at, shadow] = UWUiKit.CreateRawImageAt(_buttons[at].transform, "Caption shadow", 0, 0);
                    _buttonCaptionShadows[at, shadow].raycastTarget = false;
                }

                _buttonCaptions[at] = UWUiKit.CreateRawImageAt(_buttons[at].transform, "Caption", 0, 0);
                _buttonCaptions[at].raycastTarget = false;
            }

            for (int slot = 0; slot < UWSavegameSlots.SlotCount; slot++)
            {
                _saveLabels[slot] = UWUiKit.CreateRawImageAt(_frame, "Savegame " + (slot + 1),
                    0, SaveListTop + (slot * SaveListPitch));
                _saveLabels[slot].gameObject.SetActive(false);
            }

            // The game's part's own pieces (UWMainMenuUw2.Build): the reenter line, the work-in-progress line and its "i".
            _part?.Build(_frame);

            _version = UWUiKit.CreateText(_frame, "Version", new Vector2(1f, 0f), new Vector2(1f, 0f), TextAnchor.LowerRight,
                new Color(0.85f, 0.85f, 0.85f),
                new UWUiKit.TextStyle { KeepsItsFont = true, Effect = UWUiKit.TextEffectEnum.None });
            _version.fontSize = VersionFontSize;

            // A thin outline: the parts' OutlineDistance is in screen pixels, but this frame's units are the
            // original's pixels, several screen pixels each - at 1.5 the outline stood off like a shadow.
            Outline outline = _version.gameObject.AddComponent<Outline>();
            outline.effectColor = UWModernPalette.Outline;
            outline.effectDistance = new Vector2(VersionOutline, -VersionOutline);
            _version.rectTransform.anchoredPosition = new Vector2(-VersionMargin, VersionMargin);
            _version.gameObject.SetActive(false);

            _switch = SwitchText(_frame, "Switch game", TextAnchor.LowerLeft);
            _switch.rectTransform.anchoredPosition = new Vector2(VersionMargin, VersionMargin);
            _switch.gameObject.SetActive(false);

            // The picture in its frame, at the bottom left.
            _switchFrame = UWUiKit.CreateImage(_frame, "Switch game picture", s_switchFrameColour);
            _switchFrame.rectTransform.sizeDelta = new Vector2(SwitchPictureWidth + (2f * SwitchFrameWidth),
                SwitchPictureHeight + (2f * SwitchFrameWidth));
            _switchFrame.rectTransform.anchoredPosition = new Vector2(SwitchLeft, SwitchBottom);

            _switchPicture = UWUiKit.CreateRawImage(_switchFrame.transform, "Picture");
            _switchPicture.rectTransform.sizeDelta = new Vector2(SwitchPictureWidth, SwitchPictureHeight);
            _switchPicture.rectTransform.anchoredPosition = new Vector2(SwitchFrameWidth, SwitchFrameWidth);
            _switchFrame.gameObject.SetActive(false);

            _canvas.gameObject.SetActive(false);
        }
    }
}
