using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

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
/// BEHIND IT there is no world at launch (UWLevelLoader.HasWorld): the last save game is no
/// longer loaded automatically, a game is started from here only (per user, 2026-09-14).
/// The static data is prepared meanwhile and reused by the game that is started.
///
///   Introduction      plays the introduction (CS000) and comes back
///   Create Character  UWCharacterCreationScreen
///   Acknowledgements  sequence 0xA (CS012), the acknowledgements
///   Journey Onward    the four savegame slots, a click loads
///
/// Escape does not close the menu - as in the original there is no world to return to.
///
/// SCREEN ONLY (UW2 plan phase 0 step 5, 2026-10-28): for a game the port cannot play yet
/// (IUWGameProfile.IsPlayable), the level loader hands over its main menu screen and nothing else -
/// no buttons, no music, no data behind it; the menu bar over it offers the Game window only, to
/// switch back (UWGameSwitch).
///
/// THE SECOND GAME'S MAIN MENU (UW2 plan phase 2 step 3, 2026-10-29): the second game's main menu with its own
/// screen and OPBTN.GR's buttons at the first game's places (Underworld Exhumed uw2 ui/MAINMENU.C:131,
/// the same four as uw1's) - three of them, as the original shows without a saved game. Create
/// Character opens the second game's creation (UWCharacterCreationScreenUw2, phase 3 step 5); the
/// introduction and the acknowledgements are the second game's cutscenes, which come later, so they do
/// not answer yet. No music (the second game's themes come with its sound), the menu bar offers the
/// Game window only.
///
/// ITS RULES (phase 3 step 5 part C, MAINMENU.C real_start, parse_start_input, parse_start_mouse,
/// do_journey; UWClassicLayoutUw2.MainMenu): one button is always lit - Create Character without a
/// save, Journey Onward with one; the cursor keys (and Ctrl+F, N, B, P) move the light, Home and Page Up
/// to the first, End and Page Down to the last, Enter presses; a mouse press lights what is under the
/// pointer while it is held and letting go on a button presses it - no light on a pointer only passing.
/// Journey Onward lists the saves found, only those, centred in FONT_BIG (lit colour 7, the rest 0xCD),
/// with the same keys, Escape and Alt+X back; the one chosen shows "You reenter the Underworld . . ." a
/// moment and starts the session from it. Escape on the buttons does nothing, as there; Alt+X there would
/// end the program and is left out.
/// </summary>
public class UWMainMenu : MonoBehaviour
{
    /// <summary>Where the four buttons sit (the reference's scene, divided by four).</summary>
    private static readonly Vector2Int[] miButtonPositions =
        System.Array.ConvertAll(UWClassicLayout.MainMenu.Buttons, pyButton => new Vector2Int(pyButton.X, pyButton.Y));

    private const int ButtonCount = 4;

    private const int IntroductionButton = 0;

    private const int CreateCharacterButton = 1;

    private const int AcknowledgementsButton = 2;

    private const int JourneyOnwardButton = 3;

    private const int IntroductionCutscene = 0;

    private const int AcknowledgementsCutscene = 0xA;

    /// <summary>The list of savegames, centred below the lettering.</summary>
    private const int SaveListTop = UWClassicLayout.MainMenu.SaveListTop;

    private const int SaveListPitch = UWClassicLayout.MainMenu.SaveListPitch;

    /// <summary>Palette of the screen and the two text colours of the list (the reference:
    /// PaletteIndexSaveGameSelected 0xA2, ...UnSelected 0xAA).</summary>
    private const int ScreenPalette = UWClassicLayout.MainMenu.Palette;

    private const int SelectedColourIndex = UWClassicLayout.MainMenu.SelectedColourIndex;

    private const int UnselectedColourIndex = UWClassicLayout.MainMenu.UnselectedColourIndex;

    private enum Mode
    {
        Hidden,
        Buttons,
        SaveList,
        Cutscene,
        CharacterCreation,

        /// <summary>A screen without buttons (ShowScreenOnly).</summary>
        ScreenOnly
    }

    /// <summary>Is the menu up - or something it has called?</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>
    /// A SESSION STARTS: the menu is gone (per user 2026-11-17: after Create Character N did nothing in the session). The
    /// creation starts the session and the scene rebuilds at the end of that frame; when the menu's Update had already run
    /// in it, it never saw IsStartingGame, and the static IsOpen stayed set through the session - the screen-menu gate held
    /// N, B, F11 and Shift+F11, and the second game's music took the session for a menu (loop only).
    /// </summary>
    public static void ForgetOpen()
    {
        IsOpen = false;
    }

    /// <summary>Whether the menu bar may fold out now: only over the buttons and the save list,
    /// not during a cutscene or character creation (see UWSetupMenu).</summary>
    public static bool AcceptsMenuBar { get; private set; }

    /// <summary>Whether the menu shows a screen only - the main menu of a game the port cannot play
    /// yet (ShowScreenOnly); the menu bar offers the Game window only then.</summary>
    public static bool IsScreenOnly { get; private set; }

    /// <summary>Whether the menu is the second game's main menu (InitUw2Menu).</summary>
    public static bool IsUw2Menu { get; private set; }

    /// <summary>The buttons the main menu shows: Journey Onward is left out, as the original does
    /// without a saved game.</summary>
    private const int Uw2ButtonCount = 3;

    /// <summary>ASKED ONCE WHEN THE BUTTONS SHOW (2026-12-05, file accesses reviewed per user): ShownButtons is asked
    /// several times a frame, and each ask looked for the saves on disk - the save folder worked out anew and up to four
    /// slots' LEV.ARK checked, every frame while the second game's menu showed.</summary>
    private int ShownButtons => IsUw2Menu && !mbUw2SaveWhenShown ? Uw2ButtonCount : ButtonCount;

    private bool mbUw2SaveWhenShown;

    /// <summary>Whether the save folder holds a save of the running game (the main menu offers Journey
    /// Onward then, as the original with a saved game; UW2 plan phase 2 step 6).</summary>
    /// <summary>Has the second game a save (MAINMENU.C get_save_descs)? Also the opening's question
    /// (UWSplashSequence: do_intro_scene).</summary>
    internal static bool AnyUw2Save => fAnyUw2Save();

    private static bool fAnyUw2Save()
    {
        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        for (int liSlot = 1; liSlot <= UWSavegameSlots.SlotCount; liSlot++)
        {
            if (UWSavegameSlots.Exists(lsRoot, liSlot))
                return true;
        }

        return false;
    }

    /// <summary>Does the menu come up by itself on this launch? The same rule as in
    /// fAutoShow - for the music while loading (see UWLevelLoader.Start).</summary>
    public static bool WillAutoShow
    {
        get { return UWGameStart.StartedFrom == UWGameStart.KindEnum.None; }
    }

    private DataImport mOData;
    private Canvas mOCanvas;
    private RectTransform mOFrame;
    private RawImage mOBackground;
    private readonly RawImage[] mOButtons = new RawImage[ButtonCount];
    private readonly Texture2D[] mOButtonOff = new Texture2D[ButtonCount];
    private readonly Texture2D[] mOButtonOn = new Texture2D[ButtonCount];
    private readonly RawImage[] mOSaveLabels = new RawImage[UWSavegameSlots.SlotCount];
    private readonly string[] msSaveNames = new string[UWSavegameSlots.SlotCount];
    private int miHover = -1;
    private Mode meMode = Mode.Hidden;
    private bool mbAutoShowDone;

    /// <summary>A sequence played last frame (UWScene.IntroPlayer), for the second game's menu theme after it.</summary>
    private bool mbSequenceWasPlaying;
    private int miStartFrame;
    private UWIntroPlayer mOIntro;
    private UWCharacterCreationScreen mOCharacterCreation;

    /// <summary>The second game's creation (UW2 plan phase 3 step 5), made by the main menu when first asked.</summary>
    private UWCharacterCreationScreenUw2 mOCharacterCreationUw2;

    /// <summary>The second game's lit button or description (parse_start_input's cur), the press it
    /// follows, the slots its list shows, the description drawn lit, and the save being re-entered.</summary>
    private int miUw2Lit;

    /// <summary>The buttons shown, counted once when they show (ShownButtons looks for saves on disk).</summary>
    private int miUw2Shown;

    /// <summary>A press of the pointer's button is held over the second game's buttons: the one under it is lit, and it
    /// chooses on the release (mousopt; the walk's press until cleanup plan 2 phase B step 10).</summary>
    private bool mbButtonPress;

    private readonly List<int> mOUw2Slots = new List<int>();

    private int miUw2DrawnLit = -1;

    private RawImage mOReenter;

    /// <summary>The second game's menu says that it is not done (per user, 2026-11-01).</summary>
    private RawImage mOWorkInProgress;

    /// <summary>Where that line stands, under the buttons at the screen's foot.</summary>
    private const int WorkInProgressTop = 186;

    /// <summary>
    /// THE "i" BEHIND THAT LINE (per user 2026-11-19: "playable alpha", the work-in-progress line stays): a click shows
    /// what the alpha holds and lacks (menu.uw2_alpha_info) in a box over the menu; any click or Escape closes it.
    /// </summary>
    private RawImage mOAlphaInfoButton;

    private Image mOAlphaInfoBox;

    private Text mOAlphaInfoText;

    /// <summary>The gap between the line and its "i", in the original's pixels.</summary>
    private const int AlphaInfoGap = 6;

    /// <summary>The box's width and height in the original's pixels (it is unsqueezed against the 4:3 pixel).</summary>
    private const int AlphaInfoWidth = 236;

    private const int AlphaInfoHeight = 84;

    /// <summary>The box's text size in the frame's units, as the version line's.</summary>
    private const int AlphaInfoFontSize = 7;

    /// <summary>The port's version in the bottom right corner (Application.version, the player
    /// settings' bundleVersion), so a player can name it in a report (per user, 2026-11-04, after
    /// a Reddit report that could not say which release it came from).</summary>
    private Text mOVersion;

    /// <summary>Its distance from the screen's right and bottom edge, in screen pixels.</summary>
    private const int VersionMargin = 2;

    /// <summary>
    /// THE OTHER GAME IN THE BOTTOM LEFT CORNER (per user, 2026-12-04 and 2026-12-05: "Es gab schon zwei Anfragen wie man
    /// von UW1 nach UW2 wechselt"; the bar's Game window, the one way until then, shows only with the mouse at the top):
    /// "> Ultima Underworld II" over the first game's buttons, "> Ultima Underworld" over the second's, in the version
    /// line's font and outline, lit under the pointer. A click or the pad's A is UWGameSwitch.Switch, as the Game window's
    /// choice; the pad steps onto it after the buttons. Shown only when the installation holds the other game
    /// (UWGameSwitch.Offered) and only with the buttons, not over the save list.
    ///
    /// THE OTHER GAME'S TITLE PICTURE (per user, 2026-12-05: "> Ultima Underworld" ran into the second game's red
    /// "Beta (i)" and read as "Ultima Underworld Beta"; two lines did not suit the arrow; "Kannst du diese Bilder der
    /// Cutscene extrahieren und auf einen button packen?", then "mit Rahmen ... und eventuell Schlagschatten damit er zum
    /// Stil der Hauptmenü-Schrift passt"): the other game's animated title (CS011, page 1), its last frame before the
    /// loop back, 320x200 shrunk to 48x30 of the frame's units, in a one-pixel dark frame that turns gold under the
    /// pointer. The captions' black shadow beside it was tried and taken off again the same day (per user: "Sieht nicht
    /// so gut aus wie gedacht"). Read straight
    /// from the other game's image (UWGogInstall.ReadGameFile), whose extraction may not exist yet; nothing of it is
    /// shipped. Where it cannot be read, the name as a line of text ("> Ultima Underworld II") stands in its place.
    /// </summary>
    private Image mOSwitchFrame;

    /// <summary>The title picture inside mOSwitchFrame.</summary>
    private RawImage mOSwitchPicture;

    /// <summary>The name as text, where the picture cannot be read.</summary>
    private Text mOSwitch;

    /// <summary>What is shown now: mOSwitchFrame or mOSwitch (the pad stepper's and the hit test's rectangle).</summary>
    private Graphic mOSwitchShown;

    private IUWGameProfile mOSwitchTo;

    /// <summary>The picture's size in the frame's units (the original's pixels): 320x200 over 6.67.</summary>
    private const float SwitchPictureWidth = 48f;

    private const float SwitchPictureHeight = 30f;

    /// <summary>The frame around it, in the frame's units.</summary>
    private const float SwitchFrameWidth = 1f;

    /// <summary>The frame's lower left corner from the screen's, in the frame's units.</summary>
    private const float SwitchLeft = 2f;

    private const float SwitchBottom = 2f;

    private static readonly Color SwitchFrameColour = new Color32(0x14, 0x14, 0x14, 0xFF);

    /// <summary>The text's size in the frame's units, a step above the version's so it is seen.</summary>
    private const int SwitchFontSize = 8;

    private static readonly Color SwitchColour = new Color(0.92f, 0.92f, 0.92f);

    /// <summary>Lit under the pointer, in the newer release line's gold.</summary>
    private static readonly Color SwitchLitColour = new Color32(0xE8, 0xC2, 0x5A, 0xFF);

    /// <summary>The titles' pictures by game, read once per run (null: tried, not readable). Kept over the scene's
    /// restart at a switch.</summary>
    private static readonly Dictionary<IUWGameProfile, Texture2D> msTitlePictures = new Dictionary<IUWGameProfile, Texture2D>();

    /// <summary>The animated title, CS011 (octal), as UWSplashSequence plays it; page 1 is its picture.</summary>
    private const int TitleCutscene = 9;

    /// <summary>What the corner shows now - "title picture of Ultima Underworld II", or the text "> Ultima Underworld II"
    /// where the picture cannot be read - or null while hidden; for the smoke run.</summary>
    public static string SwitchLine { get; private set; }

    /// <summary>Its size in screen pixels: the modern font, readable over UW2's busy foot where the
    /// small pixel font was not (per user, 2026-11-04).</summary>
    private const int VersionFontSize = 7;

    /// <summary>Its outline, in the frame's units (original pixels).</summary>
    private const float VersionOutline = 0.3f;

    /// <summary>The newer release's line above it a little smaller (per user, 2026-11-11: at the version's size it was
    /// too large).</summary>
    private const int UpdateLineFontSize = 5;

    /// <summary>UWUpdateChecker.Version when the version line was last written - a newer one rewrites it.</summary>
    private int miVersionShownFor = -1;

    /// <summary>Whether the option was on when the line was written - switched in the Game window over the menu, the
    /// line and the check follow at once.</summary>
    private bool mbVersionShownChecking;

    private float mfReenterTime = -1f;

    private int miReenterSlot;

    /// <summary>How long "You reenter the Underworld . . ." stands before the session loads - the original
    /// shows it while it restores.</summary>
    public const float ReenterSeconds = 1.5f;
    private UWControlScheme mOControls;
    private Color32 mOSelectedColour;
    private Color32 mOUnselectedColour;

    public void Init(DataImport pOData)
    {
        // Static, so it survives the scene restart: after "Journey Onward" it would otherwise
        // still be open, and the game would keep the cross pointer and locked keys.
        IsOpen = false;
        IsScreenOnly = false;
        IsUw2Menu = false;

        mOData = pOData;
        miStartFrame = Time.frameCount;
        mbAutoShowDone = false;

        fReadColours();
    }

    /// <summary>The second game's main menu over its data (see the class comment): shown at once.</summary>
    public void InitUw2Menu(DataImport pOData)
    {
        Init(pOData);

        IsUw2Menu = true;
        mbAutoShowDone = true;

        Show();
    }

    /// <summary>The two text colours of the save list, through the colour help (see
    /// UWColourVision).</summary>
    private void fReadColours()
    {
        if (mOData == null)
            return;

        mOSelectedColour = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, ScreenPalette, SelectedColourIndex));
        mOUnselectedColour = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, ScreenPalette, UnselectedColourIndex));

        miColourVersion = UWColourVision.Version;
        miLanguageVersion = UWText.LanguageVersion;
    }

    /// <summary>Which state of the colour help the pictures were built from - they are built once
    /// and would otherwise keep their colours until the next start (per user, 2026-09-17).</summary>
    private int miColourVersion = -1;

    /// <summary>Which language the pictures were built in: a language may bring its own captions
    /// (UWPicturePack, Languages/&lt;code&gt;/pictures) - until 2026-11-08 they showed only after a restart.</summary>
    private int miLanguageVersion = -1;

    private void fRefreshColours()
    {
        // The screen-only picture came with the colour help of its start (no data to build it anew).
        if (mOCanvas == null || (miColourVersion == UWColourVision.Version && miLanguageVersion == UWText.LanguageVersion)
            || meMode == Mode.ScreenOnly)
            return;

        fReadColours();

        FilterMode leFilter = UnderworldRevisited.UWSettings.Instance != null
            ? UnderworldRevisited.UWSettings.Instance.TextureFilterMode : FilterMode.Point;

        Texture2D lOBackground = UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPSCR, 0, leFilter);

        if (lOBackground != null)
        {
            Destroy(mOBackground.texture);
            UWScreenUi.SetTexture(mOBackground, lOBackground);
        }

        for (int liAt = 0; liAt < ButtonCount; liAt++)
        {
            Destroy(mOButtonOff[liAt]);
            Destroy(mOButtonOn[liAt]);

            mOButtonOff[liAt] = UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPBTN, liAt * 2, leFilter);
            mOButtonOn[liAt] = UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPBTN, (liAt * 2) + 1, leFilter);

            fSetButton(liAt, liAt == miHover);
        }

        if (meMode == Mode.SaveList)
        {
            for (int liSlot = 0; liSlot < UWSavegameSlots.SlotCount; liSlot++)
                fDrawSaveLabel(liSlot, liSlot == miHover);
        }
    }

    /// <summary>The menu gone, the bar is not offered for it: the static kept its last frame's yes (per user,
    /// 2026-11-07: in the second game's session, whose scene has no running menu, the bar opened under the mouse as
    /// over the menu, and a switch to Modern there handed the pointer to the mouse look under the open page).</summary>
    private void OnDisable()
    {
        AcceptsMenuBar = false;
    }

    private void Update()
    {
        fRefreshColours();

        // The second game's own pointer over its menu, save list and creation (UWMenuPointerUw2, per user 2026-11-19),
        // in place of the provisional system arrow.
        if (IsOpen && IsUw2Menu && meMode != Mode.Hidden && meMode != Mode.Cutscene)
            UWMenuPointerUw2.Apply(mOData);

        // THE SECOND GAME'S MENU THEME AFTER ANY SEQUENCE OVER IT (per user 2026-11-26, a first start on the Linux laptop:
        // after the introduction the menu kept its music): without a save the opening plays cutscenes 0 and 1 itself
        // (UWSplashSequence.AfterSplashScreens, real_start's do_intro_scene), past this menu's own Cutscene mode, which is
        // the only one that asked for theme 1 again (MAINMENU.C:147). Ended or cancelled, the menu asks for it now.
        UWIntroPlayer lOSequence = UWScene.IntroPlayer;
        bool lbSequencePlaying = lOSequence != null && lOSequence.IsPlaying;

        if (mbSequenceWasPlaying && !lbSequencePlaying && IsOpen && IsUw2Menu && meMode != Mode.Cutscene
            && meMode != Mode.CharacterCreation)
            UWAudioService.MusicUw2?.RequestNow(UWMusicSelectorUw2.MenuTheme);

        mbSequenceWasPlaying = lbSequencePlaying;

        AcceptsMenuBar = IsOpen && (meMode == Mode.Buttons || meMode == Mode.SaveList || meMode == Mode.ScreenOnly);

        // The menu bar, one of its menus or dialogs has the mouse.
        if (AcceptsMenuBar && UWSetupMenu.IsCapturingInput)
            return;

        switch (meMode)
        {
            case Mode.Hidden:
                fAutoShow();
                return;

            case Mode.Cutscene:
                if (mOIntro == null || !mOIntro.IsPlaying)
                {
                    fShowButtons();

                    // The second game's menu asks for its theme again after each choice (MAINMENU.C:147).
                    if (IsUw2Menu)
                        UWAudioService.MusicUw2?.RequestNow(UWMusicSelectorUw2.MenuTheme);
                }

                return;

            case Mode.CharacterCreation:
                // If character creation has started the game, the scene is already being rebuilt.
                // Opening again would mean timeScale 0 - and that survives the scene change:
                // black intro, no movement (per user, 2026-09-11).
                if (UWGameStart.StartedFrom == UWGameStart.KindEnum.NewCharacter)
                {
                    meMode = Mode.Hidden;
                    IsOpen = false;
                    return;
                }

                if (IsUw2Menu ? mOCharacterCreationUw2 == null || !mOCharacterCreationUw2.IsOpen
                    : mOCharacterCreation == null || !mOCharacterCreation.IsOpen)
                    fShowButtons();
                return;

            case Mode.Buttons:
                if (fUpdateVersionLine())
                    return;

                if (fUpdateSwitchLine())
                    return;

                if (IsUw2Menu && fUpdateAlphaInfo())
                    return;

                if (IsUw2Menu)
                    fUpdateUw2Buttons();
                else
                    fUpdateButtons();
                return;

            case Mode.SaveList:
                if (IsUw2Menu)
                    fUpdateUw2SaveList();
                else
                    fUpdateSaveList();
                return;

            case Mode.ScreenOnly:
                return;
        }
    }

    /// <summary>
    /// Shows pOScreen (320 x 200, the main menu screen of a game the port cannot play yet) as the
    /// menu's background and nothing else; the bar over it can switch the game (UW2 plan phase 0
    /// step 5). Stays until the scene starts again.
    /// </summary>
    public void ShowScreenOnly(Texture2D pOScreen)
    {
        IsOpen = true;
        IsScreenOnly = true;
        mbAutoShowDone = true;
        meMode = Mode.ScreenOnly;

        mOCanvas = UWScreenUi.CreateCanvas(transform, "UW Main Menu", UWUiSorting.MainMenu, out mOFrame);
        mOBackground = UWUiKit.CreateRawImageAt(mOFrame, "Title Screen", 0, 0);
        UWScreenUi.SetTexture(mOBackground, pOScreen);
        mOCanvas.gameObject.SetActive(true);

        UWSetupMenu.EnsureForMainMenu(null);
        fSetModal(true);
        UWScreenUi.HideLoadingCover();
    }

    /// <summary>
    /// At launch, as soon as the logos are done. Waits two frames so that the start routines
    /// of the other components - the intro above all - have run first.
    /// </summary>
    private void fAutoShow()
    {
        if (mbAutoShowDone || mOData == null)
            return;

        if (Time.frameCount < miStartFrame + 2)
            return;

        if (UWGameStart.StartedFrom != UWGameStart.KindEnum.None)
        {
            mbAutoShowDone = true;
            return;
        }

        if (mOIntro == null)
            mOIntro = UWScene.IntroPlayer;

        // ALSO WAIT WHILE THE OPENING IS ONLY OWED, not yet running: it waits for the game
        // data, and two frames after the start it is usually not there. Without this the
        // menu was already up when the logos began (per user, 2026-09-22).
        if (mOIntro != null && (mOIntro.IsPlaying || mOIntro.IsOpeningPending))
            return;

        mbAutoShowDone = true;
        Show();
    }

    public void Show()
    {
        if (mOData == null)
            return;

        fEnsureCanvas();
        fShowButtons();

        // NO WATER BEHIND THE MENU (per user 2026-11-28): the second game leaves for its menu by loading the scene again,
        // and in the frame before, with every clock hold released, its terrain started the rushing anew; the menu's
        // scene has no swimmer to end it. The menu ends it, for both games.
        UWAudioService.StopWaterLoop();

        // The black cover of the start and of the step after the title (UWLevelLoader.Start,
        // UWSplashSequence.AfterSplashScreens) is there so that the game never shows before the
        // menu. Now the menu stands.
        UWScreenUi.HideLoadingCover();

        float lfSwitch = UWGameSwitch.TakeSwitchTime();

        if (lfSwitch >= 0f)
            Debug.Log("[Game] Switched to " + UnderworldRevisited.UWSettings.Game.Title + ": the main menu stands " + Mathf.RoundToInt(lfSwitch * 1000f)
                + " ms after the switch was asked for.");

        // The menu plays "Introduction" (the reference: main.cs, LoadXMI(IntroTheme)); the second game's menu its theme
        // 1, followed by 10 while the menu waits (MAINMENU.C:147, :297; UW2 plan phase 5 part A) - the game's director.
        UWAudioService.Music.MainMenuShown();
    }

    public void Hide()
    {
        meMode = Mode.Hidden;
        IsOpen = false;

        UWAudioService.Music.MainMenuHidden();

        if (mOCanvas != null)
            mOCanvas.gameObject.SetActive(false);

        fSetModal(false);
        UWGameClock.ReleaseAll();
    }

    /// <summary>The version in the modern font with its outline, in the frame's bottom right corner;
    /// unsqueezed against the frame's 4:3 pixel proportion, so the letters keep their shape.</summary>
    private void fShowVersion()
    {
        if (mOVersion == null)
            return;

        float lfFactor = UWClassicScreen.HorizontalPixelFactor;

        // A NEWER RELEASE above it (GitHub issue 36, only with the Game window's option on): a click opens its page.
        UWUpdateCheck.State lONewer = UWUpdateChecker.Newer;

        mOVersion.text = lONewer != null
            ? "<size=" + UpdateLineFontSize + "><color=#E8C25A>" + UWText.F("menu.update_available", string.IsNullOrEmpty(lONewer.Title) ? lONewer.Tag : lONewer.Title) + "</color></size>\nv" + Application.version
            : "v" + Application.version;
        mOVersion.rectTransform.localScale = new Vector3(lfFactor > 0f ? 1f / lfFactor : 1f, 1f, 1f);
        // The rect as large as the text, so a click anywhere on the line hits it (per user: only part of it did).
        mOVersion.rectTransform.sizeDelta = new Vector2(mOVersion.preferredWidth, mOVersion.preferredHeight);
        mOVersion.gameObject.SetActive(true);
        miVersionShownFor = UWUpdateChecker.Version;
        mbVersionShownChecking = UWUserSettings.CheckForUpdates;
        UWUpdateChecker.CheckIfDue();
    }

    /// <summary>The version line while the buttons show: written anew when a check has answered, and a click on it
    /// opens the newer release's page (true: the click is taken).</summary>
    private bool fUpdateVersionLine()
    {
        if (mOVersion == null || !mOVersion.gameObject.activeSelf)
            return false;

        if (miVersionShownFor != UWUpdateChecker.Version || mbVersionShownChecking != UWUserSettings.CheckForUpdates)
            fShowVersion();

        if (!UWPointer.LeftPressed || UWUpdateChecker.Newer == null
            || !RectTransformUtility.RectangleContainsScreenPoint(mOVersion.rectTransform, UWPointer.Position, null))
            return false;

        UWUpdateChecker.OpenReleasePage();

        return true;
    }

    /// <summary>A text of the switch line: the version line's font and outline, at the bottom left of its parent.</summary>
    private static Text fSwitchText(Transform pOParent, string psName, TextAnchor peAnchor)
    {
        Text lOText = UWUiKit.CreateText(pOParent, psName, new Vector2(0f, 0f), new Vector2(0f, 0f), peAnchor,
            SwitchColour, null, new UWUiKit.TextStyle { KeepsItsFont = true, Effect = UWUiKit.TextEffectEnum.None });

        lOText.fontSize = SwitchFontSize;

        Outline lOOutline = lOText.gameObject.AddComponent<Outline>();

        lOOutline.effectColor = UWModernPalette.Outline;
        lOOutline.effectDistance = new Vector2(VersionOutline, -VersionOutline);

        return lOText;
    }

    /// <summary>The switch line shown (with the buttons, when the installation holds the other game) or hidden.</summary>
    private void fShowSwitch(bool pbShow)
    {
        if (mOSwitch == null)
            return;

        mOSwitchTo = null;

        if (pbShow)
        {
            foreach (IUWGameProfile lOGame in UWGameSwitch.Offered())
            {
                if (lOGame != UnderworldRevisited.UWSettings.Game)
                {
                    mOSwitchTo = lOGame;
                    break;
                }
            }
        }

        if (mOSwitchTo == null)
        {
            mOSwitch.gameObject.SetActive(false);
            mOSwitchFrame.gameObject.SetActive(false);
            mOSwitchShown = null;
            SwitchLine = null;
            return;
        }

        // The name before the subtitle: "Ultima Underworld II", not "... : Labyrinth of Worlds".
        string lsTitle = mOSwitchTo.Title;
        int liColon = lsTitle.IndexOf(':');
        string lsName = liColon > 0 ? lsTitle.Substring(0, liColon) : lsTitle;
        Texture2D lOPicture = fTitlePicture(mOSwitchTo);

        if (lOPicture != null)
        {
            SwitchLine = "title picture of " + lsName;
            mOSwitchPicture.texture = lOPicture;
            mOSwitchPicture.enabled = true;
            mOSwitchShown = mOSwitchFrame;
            mOSwitch.gameObject.SetActive(false);
            mOSwitchFrame.gameObject.SetActive(true);
        }
        else
        {
            float lfFactor = UWClassicScreen.HorizontalPixelFactor;

            SwitchLine = "> " + lsName;
            mOSwitch.text = SwitchLine;
            mOSwitch.rectTransform.localScale = new Vector3(lfFactor > 0f ? 1f / lfFactor : 1f, 1f, 1f);
            mOSwitch.rectTransform.sizeDelta = new Vector2(mOSwitch.preferredWidth, mOSwitch.preferredHeight);
            mOSwitchShown = mOSwitch;
            mOSwitchFrame.gameObject.SetActive(false);
            mOSwitch.gameObject.SetActive(true);
        }

        fLightSwitch(false);
    }

    /// <summary>The frame, or the text, lit under the pointer.</summary>
    private void fLightSwitch(bool pbLit)
    {
        if (mOSwitchShown == mOSwitchFrame)
            mOSwitchFrame.color = pbLit ? SwitchLitColour : SwitchFrameColour;
        else
            mOSwitch.color = pbLit ? SwitchLitColour : SwitchColour;
    }

    /// <summary>The game's title picture (CS011 page 1, its last frame before the loop back, by its own palette), read
    /// straight from its image once per run; null where it cannot be read.</summary>
    private static Texture2D fTitlePicture(IUWGameProfile pOGame)
    {
        Texture2D lOPicture;

        if (msTitlePictures.TryGetValue(pOGame, out lOPicture))
            return lOPicture;

        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;
        string lsImage = lOSettings != null ? lOSettings.FindGogImage(pOGame) : null;
        string lsFile = UWCutscene.FileName(TitleCutscene, 1);
        byte[] lyFile = lsImage != null ? UWDataImport.Install.UWGogInstall.ReadGameFile(lsImage, pOGame, "CUTS", lsFile) : null;
        UWCutscene lOTitle = lyFile != null ? new UWCutscene(lyFile) : null;
        byte[] lyPixels = lOTitle != null && lOTitle.FrameCount > 0
            ? lOTitle.GetFrame(lOTitle.FrameCount - (lOTitle.HasLastDelta && lOTitle.FrameCount > 1 ? 2 : 1))
            : null;

        lOPicture = null;

        if (lyPixels != null && lyPixels.Length == lOTitle.Width * lOTitle.Height)
        {
            int liWidth = lOTitle.Width, liHeight = lOTitle.Height;
            byte[] lyPalette = lOTitle.PaletteRgb;
            Color32[] lOColours = new Color32[liWidth * liHeight];

            // The file's rows run top down, the texture's bottom up.
            for (int liY = 0; liY < liHeight; liY++)
            {
                for (int liX = 0; liX < liWidth; liX++)
                {
                    int liIndex = lyPixels[(liY * liWidth) + liX] * 3;

                    lOColours[((liHeight - 1 - liY) * liWidth) + liX] = new Color32(lyPalette[liIndex], lyPalette[liIndex + 1],
                        lyPalette[liIndex + 2], 0xFF);
                }
            }

            // Mip maps and a smooth filter: shrunk to a sixth or so, single pixels would flicker in and out.
            lOPicture = new Texture2D(liWidth, liHeight, TextureFormat.RGBA32, true);
            lOPicture.name = "Title picture " + pOGame.Title;
            lOPicture.filterMode = FilterMode.Trilinear;
            lOPicture.wrapMode = TextureWrapMode.Clamp;
            lOPicture.SetPixels32(lOColours);
            lOPicture.Apply(true, true);
            lOPicture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        }

        Debug.Log("[Game] Main menu: the title picture of " + pOGame.Title + (lOPicture != null
            ? " read from " + lsFile + " in its image."
            : " not readable (" + (lsImage == null ? "no image" : lyFile == null ? lsFile + " not in the image" : "no frame") + "), its name stands instead."));

        msTitlePictures[pOGame] = lOPicture;

        return lOPicture;
    }

    /// <summary>The switch line while the buttons show: lit under the pointer, a click switches the game (true: the
    /// click is taken; the scene starts again).</summary>
    private bool fUpdateSwitchLine()
    {
        if (mOSwitchShown == null || mOSwitchTo == null || !mOSwitchShown.gameObject.activeInHierarchy)
            return false;

        bool lbOver = UWPointer.HasMouse
            && RectTransformUtility.RectangleContainsScreenPoint(mOSwitchShown.rectTransform, UWPointer.Position, null);

        fLightSwitch(lbOver);

        if (!lbOver || !UWPointer.LeftPressed)
            return false;

        UWGameSwitch.Switch(mOSwitchTo);

        return true;
    }

    private void fShowWorkInProgress()
    {
        UWFont lOFont = mOData.Fonts.Get(UWFonts.FontType.Big);
        string lsText = UWDataImport.UWData.UWText.T("menu.work_in_progress");
        const string InfoMark = "(i)";
        int liWidth = fBigWidth(lOFont, lsText);
        int liInfoWidth = fBigWidth(lOFont, InfoMark);
        int liLeft = (UWScreenUi.ScreenWidth - (liWidth + AlphaInfoGap + liInfoWidth)) / 2;
        Color lOColour = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, UWClassicLayoutUw2.MainMenu.Palette,
            UWClassicLayoutUw2.MainMenu.ListLitColour));

        mOWorkInProgress.gameObject.SetActive(true);
        UWScreenUi.Place(mOWorkInProgress, liLeft, WorkInProgressTop);
        UWScreenUi.SetText(mOWorkInProgress, lOFont, lsText, lOColour, liWidth + 1, false);

        mOAlphaInfoButton.gameObject.SetActive(true);
        UWScreenUi.Place(mOAlphaInfoButton, liLeft + liWidth + AlphaInfoGap, WorkInProgressTop);
        UWScreenUi.SetText(mOAlphaInfoButton, lOFont, InfoMark, lOColour, liInfoWidth + 1, false);

        fShowAlphaInfo(false);
    }

    /// <summary>The alpha's box shown or hidden; unsqueezed against the frame's 4:3 pixel like the version line.</summary>
    private void fShowAlphaInfo(bool pbShow)
    {
        if (mOAlphaInfoBox == null)
            return;

        if (pbShow)
        {
            float lfFactor = UWClassicScreen.HorizontalPixelFactor;

            mOAlphaInfoBox.rectTransform.localScale = new Vector3(lfFactor > 0f ? 1f / lfFactor : 1f, 1f, 1f);
            mOAlphaInfoBox.rectTransform.sizeDelta = new Vector2(AlphaInfoWidth * (lfFactor > 0f ? lfFactor : 1f), AlphaInfoHeight);
            mOAlphaInfoText.rectTransform.sizeDelta = mOAlphaInfoBox.rectTransform.sizeDelta - new Vector2(16f, 10f);
            mOAlphaInfoText.text = UWDataImport.UWData.UWText.T("menu.uw2_alpha_info");
        }

        mOAlphaInfoBox.gameObject.SetActive(pbShow);
    }

    /// <summary>The "i" and its box while the second game's buttons show (true: the click or key is taken).</summary>
    private bool fUpdateAlphaInfo()
    {
        if (mOAlphaInfoBox == null || mOAlphaInfoButton == null || !mOAlphaInfoButton.gameObject.activeSelf)
            return false;

        if (mOAlphaInfoBox.gameObject.activeSelf)
        {
            if (UWPointer.LeftPressed || UWPointer.RightPressed
                || (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame))
                fShowAlphaInfo(false);

            return true;
        }

        if (!UWPointer.LeftPressed
            || !RectTransformUtility.RectangleContainsScreenPoint(mOAlphaInfoButton.rectTransform, UWPointer.Position, null))
            return false;

        fShowAlphaInfo(true);

        return true;
    }

    private void fShowButtons()
    {
        fEnsureCanvas();

        // The second game's menu hands its data on too since 2026-11-23: the colour page's flask preview composes its
        // flasks through UWFlasksUw2 (it got none until then, the first game's composer does not fit them).
        UWSetupMenu.EnsureForMainMenu(mOData);

        mbUw2SaveWhenShown = IsUw2Menu && fAnyUw2Save();
        meMode = Mode.Buttons;
        IsOpen = true;
        miHover = -1;

        mOCanvas.gameObject.SetActive(true);

        for (int liAt = 0; liAt < ButtonCount; liAt++)
        {
            fSetButton(liAt, false);
            mOButtons[liAt].gameObject.SetActive(liAt < ShownButtons);
        }

        foreach (RawImage lOLabel in mOSaveLabels)
            lOLabel.gameObject.SetActive(false);

        fSetModal(true);
        UWGameClock.Hold(UWGameClock.MainMenuHold);

        fShowVersion();
        fShowSwitch(true);

        // The second game's menu lights a button from the start (real_start's sel).
        if (IsUw2Menu)
        {
            fShowWorkInProgress();
            mOReenter.gameObject.SetActive(false);
            mfReenterTime = -1f;
            mbButtonPress = false;
            miUw2Shown = ShownButtons;
            miUw2Lit = miUw2Shown == ButtonCount ? UWClassicLayoutUw2.MainMenu.LitWithSaves : UWClassicLayoutUw2.MainMenu.LitWithoutSaves;
            fLightUw2Buttons();
        }
    }

    /// <summary>The gamepad steps through the buttons and the save games (UWPadEntryStepper, per
    /// user 2026-10-08: as in the other menus); a new mode snaps the pointer onto its first.</summary>
    private readonly UWPadEntryStepper mOPadStepper = new UWPadEntryStepper();

    private readonly List<Rect> mOPadRects = new List<Rect>();

    private Mode meSteppedMode = Mode.Hidden;

    private void fStepByPad(RawImage[] pyEntries, int piCount)
    {
        mOPadRects.Clear();

        for (int liAt = 0; liAt < piCount; liAt++)
        {
            Rect lORect = UWScreenUi.ScreenRectOf(pyEntries[liAt]);

            if (lORect.width > 0f)
                mOPadRects.Add(lORect);
        }

        // The switch line after the buttons (shown with them only).
        Rect lOSwitch = meMode == Mode.Buttons && mOSwitchShown != null ? UWScreenUi.ScreenRectOf(mOSwitchShown) : Rect.zero;

        if (lOSwitch.width > 0f)
            mOPadRects.Add(lOSwitch);

        if (meSteppedMode != meMode)
        {
            meSteppedMode = meMode;
            mOPadStepper.Opened();
            return;
        }

        mOPadStepper.Update(mOPadRects);
    }

    /// <summary>
    /// THE CAPTIONS AS TEXT (per user, 2026-11-08): a button shows its picture (OPBTN.GR, idle or lit - a
    /// language's own one from its pictures folder, UWPicturePack); where the language has none but
    /// translates the caption (picture.menu.*), the picture is hidden and the caption written over the title
    /// screen's stone in the save list's style - FONTBIG, its two colours for idle and lit, centred on the
    /// picture's middle. The picture stays as the button's area for the pointer. English keeps the pictures.
    /// </summary>
    private void fSetButton(int piButton, bool pbLit)
    {
        RawImage lOButton = mOButtons[piButton];

        UWScreenUi.SetTexture(lOButton, pbLit ? mOButtonOn[piButton] : mOButtonOff[piButton]);

        RawImage lOCaption = mOButtonCaptions[piButton];
        string lsId = piButton < msCaptionIds.Length ? msCaptionIds[piButton] : null;
        UWFont lOFont = mOData != null ? mOData.Fonts.Get(UWFonts.FontType.Big) : null;
        bool lbText = lsId != null && lOFont != null && lOButton.texture != null && UWText.T(lsId) != UWText.English(lsId)
            && !(UWPictureWords.Files != null && UWPictureWords.Files.Has(UWPicturePack.FileName(UWTexture.TextureTypes.OPBTN, piButton * 2)));

        lOButton.color = lbText ? new Color(1f, 1f, 1f, 0f) : Color.white;

        if (lOCaption == null)
            return;

        if (!lbText)
        {
            UWTextLabel.Hide(lOCaption);

            for (int liShadow = 0; liShadow < CaptionShadowOffsets.Length; liShadow++)
                UWTextLabel.Hide(mOButtonCaptionShadows[piButton, liShadow]);

            return;
        }

        int liLeft = (lOButton.texture.width - UWScreenUi.ScreenWidth) / 2;
        int liTop = (lOButton.texture.height - CaptionInkRows) / 2 - CaptionInkTop;

        // THE SECOND GAME'S CAPTIONS in its buttons' own colours (UWClassicLayoutUw2.MainMenu.Caption*, per user 2026-11-26:
        // they came out green in the first game's colours): dark grey idle with a light edge, lavender lit with a dark red
        // edge, the edge one and two pixels left and one row below, as OPBTN.GR paints them.
        if (IsUw2Menu)
        {
            const int liPalette = UWClassicLayoutUw2.MainMenu.Palette;
            Color32 lOInk = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, liPalette,
                pbLit ? UWClassicLayoutUw2.MainMenu.CaptionLitColour : UWClassicLayoutUw2.MainMenu.CaptionColour));
            Color32 lOEdge = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, liPalette,
                pbLit ? UWClassicLayoutUw2.MainMenu.CaptionLitEdge : UWClassicLayoutUw2.MainMenu.CaptionEdge));
            int[] liEdgeLeft = UWClassicLayoutUw2.MainMenu.CaptionEdgeLeft;

            // BROAD LETTERS (per user 2026-11-26, "sieht trotzdem seltsam aus"): the painted captions are broad with the
            // edge as a thin rim, FONTBIG's strokes one pixel wide - the lit lavender drowned in its red edge. The first
            // copy is the edge left and below, the second the ink again one pixel right, under the caption: every stroke
            // two pixels wide, the edge showing only at its left and lower side.
            for (int liShadow = 0; liShadow < CaptionShadowOffsets.Length; liShadow++)
            {
                RawImage lOShadow = mOButtonCaptionShadows[piButton, liShadow];
                bool lbEdge = liShadow < liEdgeLeft.Length;

                UWScreenUi.SetText(lOShadow, lOFont, UWText.T(lsId), lbEdge ? lOEdge : lOInk, UWScreenUi.ScreenWidth, true);
                UWScreenUi.Place(lOShadow, lbEdge ? liLeft - liEdgeLeft[liShadow] : liLeft + 1, lbEdge ? liTop + 1 : liTop);
            }

            UWScreenUi.SetText(lOCaption, lOFont, UWText.T(lsId), lOInk, UWScreenUi.ScreenWidth, true);
            UWScreenUi.Place(lOCaption, liLeft, liTop);

            return;
        }

        // A black shadow below and right of the letters, as the painted captions have it (measured on
        // OPBTN.GR 2026-11-08: one and two pixels; per user, the text was hard to make out on the stone).
        for (int liShadow = 0; liShadow < CaptionShadowOffsets.Length; liShadow++)
        {
            RawImage lOShadow = mOButtonCaptionShadows[piButton, liShadow];

            UWScreenUi.SetText(lOShadow, lOFont, UWText.T(lsId), new Color32(0, 0, 0, 255), UWScreenUi.ScreenWidth, true);
            UWScreenUi.Place(lOShadow, liLeft + CaptionShadowOffsets[liShadow], liTop + CaptionShadowOffsets[liShadow]);
        }

        UWScreenUi.SetText(lOCaption, lOFont, UWText.T(lsId), pbLit ? mOSelectedColour : mOUnselectedColour, UWScreenUi.ScreenWidth, true);
        UWScreenUi.Place(lOCaption, liLeft, liTop);
    }

    /// <summary>The shadow's copies of a caption, right and down by these pixels.</summary>
    private static readonly int[] CaptionShadowOffsets = { 1, 2 };

    private readonly RawImage[,] mOButtonCaptionShadows = new RawImage[ButtonCount, 2];

    /// <summary>FONTBIG's ink: from its cell's second row, ten rows (measured on its letters 2026-11-08).</summary>
    private const int CaptionInkTop = 1;

    private const int CaptionInkRows = 10;

    /// <summary>The captions' texts, by button (Introduction, Create Character, Acknowledgements, Journey Onward).</summary>
    private static readonly string[] msCaptionIds =
    {
        "picture.menu.introduction", "picture.menu.create_character", "picture.menu.acknowledgements", "picture.menu.journey_onward"
    };

    private readonly RawImage[] mOButtonCaptions = new RawImage[ButtonCount];

    private void fUpdateButtons()
    {
        fStepByPad(mOButtons, ShownButtons);

        int liHover = -1;

        for (int liAt = 0; liAt < ShownButtons; liAt++)
        {
            if (UWScreenUi.IsMouseOver(mOButtons[liAt]))
            {
                liHover = liAt;
                break;
            }
        }

        if (liHover != miHover)
        {
            miHover = liHover;

            for (int liAt = 0; liAt < ButtonCount; liAt++)
                fSetButton(liAt, liAt == miHover);
        }

        if (miHover < 0 || !UWScreenUi.WasLeftClicked())
            return;

        switch (miHover)
        {
            case IntroductionButton:
                fPlayCutscene(IntroductionCutscene);
                break;

            case CreateCharacterButton:
                fOpenCharacterCreation();
                break;

            case AcknowledgementsButton:
                fPlayCutscene(AcknowledgementsCutscene);
                break;

            case JourneyOnwardButton:
                fShowSaveList();
                break;
        }
    }

    private void fPlayCutscene(int piCutscene)
    {
        if (mOIntro == null)
            mOIntro = UWScene.IntroPlayer;

        if (mOIntro == null)
            return;

        meMode = Mode.Cutscene;
        mOCanvas.gameObject.SetActive(false);

        // The cutscene locks input itself and runs on the unscaled clock; whatever world
        // there is stays frozen.
        UWGameClock.Hold(UWGameClock.MainMenuHold);
        fSetModal(false);

        mOIntro.PlayCutscene(piCutscene);

        if (!mOIntro.IsPlaying)
            fShowButtons();
    }

    private void fOpenCharacterCreation()
    {
        if (mOCharacterCreation == null)
            mOCharacterCreation = GetComponent<UWCharacterCreationScreen>();

        if (mOCharacterCreation == null)
            return;

        meMode = Mode.CharacterCreation;
        mOCharacterCreation.Show();

        if (!mOCharacterCreation.IsOpen)
            fShowButtons();
    }

    /// <summary>The second game's Create Character (UW2 plan phase 3 step 5): its own creation screen,
    /// whose "Yes" starts the session.</summary>
    private void fOpenCharacterCreationUw2()
    {
        if (mOCharacterCreationUw2 == null)
        {
            mOCharacterCreationUw2 = GetComponent<UWCharacterCreationScreenUw2>();

            if (mOCharacterCreationUw2 == null)
                mOCharacterCreationUw2 = gameObject.AddComponent<UWCharacterCreationScreenUw2>();

            mOCharacterCreationUw2.Init(mOData);
        }

        meMode = Mode.CharacterCreation;
        mOCharacterCreationUw2.Show();

        if (!mOCharacterCreationUw2.IsOpen)
            fShowButtons();
    }

    // ------------------------------------------------------------------
    // The second game's menu (UW2 plan phase 3 step 5 part C)
    // ------------------------------------------------------------------

    private void fUpdateUw2Buttons()
    {
        fStepByPad(mOButtons, miUw2Shown);

        int liChosen = fUw2Input(miUw2Shown, fUw2ButtonAt, false, out bool _);

        fLightUw2Buttons();

        if (liChosen == CreateCharacterButton)
            fOpenCharacterCreationUw2();
        else if (liChosen == JourneyOnwardButton)
            fShowUw2SaveList();
        else if (liChosen == IntroductionButton)
            fPlayCutscenes(IntroductionCutscene, IntroductionSecondCutscene);
        else if (liChosen == AcknowledgementsButton)
            fPlayCutscenes(AcknowledgementsCutscene);
    }

    /// <summary>The second game's introduction is two cutscenes, 0 then 1 (MAINMENU.C:211-212, do_intro_scene).</summary>
    private const int IntroductionSecondCutscene = 1;

    /// <summary>Cutscenes one after another, the menu back after the last (UW2 plan phase 5 part C).</summary>
    private void fPlayCutscenes(params int[] piCutscenes)
    {
        if (piCutscenes == null || piCutscenes.Length == 0)
            return;

        if (mOIntro == null)
            mOIntro = UWScene.IntroPlayer;

        if (mOIntro == null)
            return;

        meMode = Mode.Cutscene;
        mOCanvas.gameObject.SetActive(false);
        UWGameClock.Hold(UWGameClock.MainMenuHold);
        fSetModal(false);

        fPlayFrom(piCutscenes, 0);

        if (!mOIntro.IsPlaying)
            fShowButtons();
    }

    private void fPlayFrom(int[] piCutscenes, int piAt)
    {
        if (piAt >= piCutscenes.Length)
            return;

        mOIntro.PlayCutscene(piCutscenes[piAt], () => fPlayFrom(piCutscenes, piAt + 1));
    }

    private void fLightUw2Buttons()
    {
        for (int liAt = 0; liAt < ButtonCount; liAt++)
            fSetButton(liAt, liAt == miUw2Lit);
    }

    private int fUw2ButtonAt()
    {
        for (int liAt = 0; liAt < miUw2Shown; liAt++)
        {
            if (UWScreenUi.IsMouseOver(mOButtons[liAt]))
                return liAt;
        }

        return -1;
    }

    private int fUw2SaveAt()
    {
        for (int liAt = 0; liAt < mOUw2Slots.Count; liAt++)
        {
            if (UWScreenUi.IsMouseOver(mOSaveLabels[liAt]))
                return liAt;
        }

        return -1;
    }

    /// <summary>
    /// parse_start_input and parse_start_mouse over piCount entries: the light moved by the keys and kept
    /// inside them, a press followed (the entry under the pointer lit while held), and what was chosen -
    /// the entry let go on, or the lit one on Enter; -1 for none. pbBack: Escape or Alt+X in the list.
    /// </summary>
    private int fUw2Input(int piCount, System.Func<int> pFUnderPointer, bool pbList, out bool pbBack)
    {
        pbBack = false;

        // The gamepad steps the pointer over the buttons (fStepByPad): the light follows it, as the keys move it (per user
        // 2026-11-19: the pointer stood on one button and another stayed lit). The mouse lights only while pressed, as
        // the original's mousopt.
        if (UWGamepad.IsActive && !mbButtonPress)
        {
            int liUnderPad = pFUnderPointer();

            if (liUnderPad >= 0)
                miUw2Lit = liUnderPad;
        }

        // The buttons through UWPointer: the system mouse's and the gamepad's (A clicks; per user 2026-11-19 the pad
        // stepped through the menu but could not choose - Mouse.current is the system mouse alone).
        if (UWPointer.HasMouse)
        {
            if (!mbButtonPress && UWPointer.AnyPressed)
                mbButtonPress = true;

            if (mbButtonPress)
            {
                int liUnder = pFUnderPointer();

                if (liUnder >= 0)
                    miUw2Lit = liUnder;

                if (UWPointer.AnyHeld)
                    return -1;

                mbButtonPress = false;

                return liUnder;
            }
        }

        Keyboard lOKeys = Keyboard.current;

        if (lOKeys == null || piCount <= 0)
            return -1;

        bool lbCtrl = lOKeys.ctrlKey.isPressed;

        if (lOKeys.rightArrowKey.wasPressedThisFrame || lOKeys.downArrowKey.wasPressedThisFrame
            || (lbCtrl && (lOKeys.fKey.wasPressedThisFrame || lOKeys.nKey.wasPressedThisFrame)))
            miUw2Lit++;
        else if (lOKeys.leftArrowKey.wasPressedThisFrame || lOKeys.upArrowKey.wasPressedThisFrame
            || (lbCtrl && (lOKeys.bKey.wasPressedThisFrame || lOKeys.pKey.wasPressedThisFrame)))
            miUw2Lit--;
        else if (lOKeys.homeKey.wasPressedThisFrame || lOKeys.pageUpKey.wasPressedThisFrame)
            miUw2Lit = 0;
        else if (lOKeys.endKey.wasPressedThisFrame || lOKeys.pageDownKey.wasPressedThisFrame)
            miUw2Lit = piCount - 1;
        else if (UWTextEntry.EnterPressed)
            return Mathf.Clamp(miUw2Lit, 0, piCount - 1);
        else if (pbList && (UWBack.Takes(UWBackOwner.MainMenuSaves) || (lOKeys.altKey.isPressed && lOKeys.xKey.wasPressedThisFrame)))
            pbBack = true;

        miUw2Lit = Mathf.Clamp(miUw2Lit, 0, piCount - 1);

        return -1;
    }

    /// <summary>do_journey: the saves found, their descriptions in order, the first lit.</summary>
    private void fShowUw2SaveList()
    {
        meMode = Mode.SaveList;
        fShowSwitch(false);
        mbButtonPress = false;
        miUw2Lit = 0;
        miUw2DrawnLit = -1;

        for (int liAt = 0; liAt < ButtonCount; liAt++)
            mOButtons[liAt].gameObject.SetActive(false);

        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        mOUw2Slots.Clear();

        for (int liSlot = 1; liSlot <= UWSavegameSlots.SlotCount; liSlot++)
        {
            if (UWSavegameSlots.Exists(lsRoot, liSlot))
            {
                msSaveNames[mOUw2Slots.Count] = UWSavegameSlots.GetName(lsRoot, liSlot);
                mOUw2Slots.Add(liSlot);
            }
        }

        for (int liAt = 0; liAt < mOSaveLabels.Length; liAt++)
            mOSaveLabels[liAt].gameObject.SetActive(liAt < mOUw2Slots.Count);

        fDrawUw2SaveLabels();
    }

    /// <summary>draw_start_buttons with text: each description cut to 0x13E columns, centred on x 0xA0 at
    /// y 100 - i * 0x16, the lit one in colour 7, the others in 0xCD.</summary>
    private void fDrawUw2SaveLabels()
    {
        if (miUw2DrawnLit == miUw2Lit)
            return;

        miUw2DrawnLit = miUw2Lit;

        UWFont lOFont = mOData.Fonts.Get(UWFonts.FontType.Big);
        Color32 lOLit = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour));
        Color32 lOPlain = UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListColour));

        for (int liAt = 0; liAt < mOUw2Slots.Count; liAt++)
        {
            string lsName = msSaveNames[liAt] ?? string.Empty;

            while (lsName.Length > 0 && fBigWidth(lOFont, lsName) > UWClassicLayoutUw2.MainMenu.ListWidth)
                lsName = lsName.Substring(0, lsName.Length - 1);

            int liWidth = fBigWidth(lOFont, lsName);

            UWScreenUi.Place(mOSaveLabels[liAt], UWClassicLayoutUw2.MainMenu.ListCentre - (liWidth / 2),
                UWScreenUi.ScreenHeight - 1 - (UWClassicLayoutUw2.MainMenu.ListTop - (liAt * UWClassicLayoutUw2.MainMenu.ListStep)));
            UWScreenUi.SetText(mOSaveLabels[liAt], lOFont, lsName, liAt == miUw2Lit ? lOLit : lOPlain, liWidth + 1, false);
        }
    }

    private static int fBigWidth(UWFont pOFont, string psText)
    {
        return pOFont != null && !string.IsNullOrEmpty(psText) ? pOFont.MeasureText(psText, 0, UWFontRenderer.CharacterSpacing) : 0;
    }

    private void fUpdateUw2SaveList()
    {
        if (mfReenterTime >= 0f)
        {
            if (Time.unscaledTime - mfReenterTime < ReenterSeconds)
                return;

            string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

            mfReenterTime = -1f;
            meMode = Mode.Hidden;
            IsOpen = false;
            fSetModal(false);
            UWGameStart.LoadSave(UWSavegameSlots.GetSlotPath(lsRoot, miReenterSlot));

            return;
        }

        fStepByPad(mOSaveLabels, mOUw2Slots.Count);

        int liChosen = fUw2Input(mOUw2Slots.Count, fUw2SaveAt, true, out bool lbBack);

        if (lbBack)
        {
            fShowButtons();

            return;
        }

        fDrawUw2SaveLabels();

        if (liChosen < 0)
            return;

        // do_journey: the screen alone again and the message, then the restore.
        miReenterSlot = mOUw2Slots[liChosen];

        foreach (RawImage lOLabel in mOSaveLabels)
            lOLabel.gameObject.SetActive(false);

        UWFont lOFont = mOData.Fonts.Get(UWFonts.FontType.Big);
        string lsReenter = UWText.Block(mOData, 1, UWClassicLayoutUw2.MainMenu.ReenterString + 1, string.Empty);
        int liWidth = fBigWidth(lOFont, lsReenter);

        mOReenter.gameObject.SetActive(true);
        UWScreenUi.Place(mOReenter, ((UWScreenUi.ScreenWidth - liWidth) / 2) + UWClassicLayoutUw2.MainMenu.ReenterShift,
            UWScreenUi.ScreenHeight - 1 - UWClassicLayoutUw2.MainMenu.ReenterY);
        UWScreenUi.SetText(mOReenter, lOFont, lsReenter,
            UWColourVision.Apply(UWScreenUi.GetColour(mOData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour)),
            liWidth + 1, false);

        mfReenterTime = Time.unscaledTime;
    }

    // ------------------------------------------------------------------
    // Journey Onward
    // ------------------------------------------------------------------

    private void fShowSaveList()
    {
        meMode = Mode.SaveList;
        fShowSwitch(false);
        miHover = -1;

        for (int liAt = 0; liAt < ButtonCount; liAt++)
            mOButtons[liAt].gameObject.SetActive(false);

        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        for (int liSlot = 0; liSlot < UWSavegameSlots.SlotCount; liSlot++)
        {
            msSaveNames[liSlot] = UWSavegameSlots.GetName(lsRoot, liSlot + 1);
            mOSaveLabels[liSlot].gameObject.SetActive(true);
            fDrawSaveLabel(liSlot, false);
        }
    }

    private void fDrawSaveLabel(int piSlot, bool pbSelected)
    {
        UWFont lOFont = mOData.Fonts.Get(UWFonts.FontType.Big);

        UWScreenUi.SetText(mOSaveLabels[piSlot], lOFont, msSaveNames[piSlot],
            pbSelected ? mOSelectedColour : mOUnselectedColour, UWScreenUi.ScreenWidth, true);
    }

    private void fUpdateSaveList()
    {
        // B as Escape (UWScreenUi.WasPadBackPressed until cleanup step 7.5; the chain, UWBack).
        if (UWBack.Takes(UWBackOwner.MainMenuSaves))
        {
            fShowButtons();
            return;
        }

        fStepByPad(mOSaveLabels, UWSavegameSlots.SlotCount);

        int liHover = -1;

        for (int liSlot = 0; liSlot < UWSavegameSlots.SlotCount; liSlot++)
        {
            if (UWScreenUi.IsMouseOver(mOSaveLabels[liSlot]))
            {
                liHover = liSlot;
                break;
            }
        }

        if (liHover != miHover)
        {
            int liOld = miHover;
            miHover = liHover;

            if (liOld >= 0)
                fDrawSaveLabel(liOld, false);

            if (miHover >= 0)
                fDrawSaveLabel(miHover, true);
        }

        if (miHover < 0 || !UWScreenUi.WasLeftClicked())
            return;

        string lsRoot = UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

        // Time must run again before the restart - otherwise the scene starts frozen.
        UWGameClock.ReleaseAll();

        if (!UWGameStart.LoadSlot(lsRoot, miHover + 1))
            UWGameClock.Hold(UWGameClock.MainMenuHold);
    }

    // ------------------------------------------------------------------
    // Setup
    // ------------------------------------------------------------------

    private void fSetModal(bool pbModal)
    {
        if (mOControls == null)
            mOControls = GetComponentInParent<UWControlScheme>();

        if (mOControls == null)
            mOControls = UWScene.ControlScheme;

        if (mOControls != null)
            mOControls.SetUiModal("main menu", pbModal);

        if (pbModal)
            UWPointer.IsShown = true;
    }

    private void fEnsureCanvas()
    {
        if (mOCanvas != null)
            return;

        mOCanvas = UWScreenUi.CreateCanvas(transform, "UW Main Menu", UWUiSorting.MainMenu, out mOFrame);

        FilterMode leFilter = UnderworldRevisited.UWSettings.Instance != null
            ? UnderworldRevisited.UWSettings.Instance.TextureFilterMode : FilterMode.Point;

        mOBackground = UWUiKit.CreateRawImageAt(mOFrame, "Title Screen", 0, 0);
        UWScreenUi.SetTexture(mOBackground, UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPSCR, 0, leFilter));

        for (int liAt = 0; liAt < ButtonCount; liAt++)
        {
            mOButtonOff[liAt] = UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPBTN, liAt * 2, leFilter);
            mOButtonOn[liAt] = UWScreenUi.BuildTexture(mOData.Textures, UWTexture.TextureTypes.OPBTN, (liAt * 2) + 1, leFilter);

            mOButtons[liAt] = UWUiKit.CreateRawImageAt(mOFrame, "Button " + (liAt + 1),
                miButtonPositions[liAt].x, miButtonPositions[liAt].y);
            // The shadow first, so the caption lies on it.
            for (int liShadow = 0; liShadow < CaptionShadowOffsets.Length; liShadow++)
            {
                mOButtonCaptionShadows[liAt, liShadow] = UWUiKit.CreateRawImageAt(mOButtons[liAt].transform, "Caption shadow", 0, 0);
                mOButtonCaptionShadows[liAt, liShadow].raycastTarget = false;
            }

            mOButtonCaptions[liAt] = UWUiKit.CreateRawImageAt(mOButtons[liAt].transform, "Caption", 0, 0);
            mOButtonCaptions[liAt].raycastTarget = false;
        }

        for (int liSlot = 0; liSlot < UWSavegameSlots.SlotCount; liSlot++)
        {
            mOSaveLabels[liSlot] = UWUiKit.CreateRawImageAt(mOFrame, "Savegame " + (liSlot + 1),
                0, SaveListTop + (liSlot * SaveListPitch));
            mOSaveLabels[liSlot].gameObject.SetActive(false);
        }

        mOReenter = UWUiKit.CreateRawImageAt(mOFrame, "Reenter", 0, 0);
        mOReenter.gameObject.SetActive(false);

        mOWorkInProgress = UWUiKit.CreateRawImageAt(mOFrame, "Work in progress", 0, WorkInProgressTop);
        mOWorkInProgress.gameObject.SetActive(false);

        mOAlphaInfoButton = UWUiKit.CreateRawImageAt(mOFrame, "Alpha info button", 0, WorkInProgressTop);
        mOAlphaInfoButton.gameObject.SetActive(false);

        mOAlphaInfoBox = UWUiKit.CreateImage(mOFrame, "Alpha info", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Color(0.08f, 0.07f, 0.06f, 0.92f));
        mOAlphaInfoText = UWUiKit.CreateText(mOAlphaInfoBox.transform, "Alpha info text", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            TextAnchor.MiddleLeft, new Color(0.9f, 0.88f, 0.82f), null,
            new UWUiKit.TextStyle { KeepsItsFont = true, Wraps = true, Effect = UWUiKit.TextEffectEnum.None });
        mOAlphaInfoText.fontSize = AlphaInfoFontSize;
        mOAlphaInfoBox.gameObject.SetActive(false);

        mOVersion = UWUiKit.CreateText(mOFrame, "Version", new Vector2(1f, 0f), new Vector2(1f, 0f), TextAnchor.LowerRight,
            new Color(0.85f, 0.85f, 0.85f), null,
            new UWUiKit.TextStyle { KeepsItsFont = true, Effect = UWUiKit.TextEffectEnum.None });
        mOVersion.fontSize = VersionFontSize;

        // A thin outline: the parts' OutlineDistance is in screen pixels, but this frame's units are the
        // original's pixels, several screen pixels each - at 1.5 the outline stood off like a shadow.
        Outline lOOutline = mOVersion.gameObject.AddComponent<Outline>();
        lOOutline.effectColor = UWModernPalette.Outline;
        lOOutline.effectDistance = new Vector2(VersionOutline, -VersionOutline);
        mOVersion.rectTransform.anchoredPosition = new Vector2(-VersionMargin, VersionMargin);
        mOVersion.gameObject.SetActive(false);

        mOSwitch = fSwitchText(mOFrame, "Switch game", TextAnchor.LowerLeft);
        mOSwitch.rectTransform.anchoredPosition = new Vector2(VersionMargin, VersionMargin);
        mOSwitch.gameObject.SetActive(false);

        // The picture in its frame, at the bottom left.
        mOSwitchFrame = UWUiKit.CreateImage(mOFrame, "Switch game picture", SwitchFrameColour);
        mOSwitchFrame.rectTransform.sizeDelta = new Vector2(SwitchPictureWidth + (2f * SwitchFrameWidth),
            SwitchPictureHeight + (2f * SwitchFrameWidth));
        mOSwitchFrame.rectTransform.anchoredPosition = new Vector2(SwitchLeft, SwitchBottom);

        mOSwitchPicture = UWUiKit.CreateRawImage(mOSwitchFrame.transform, "Picture");
        mOSwitchPicture.rectTransform.sizeDelta = new Vector2(SwitchPictureWidth, SwitchPictureHeight);
        mOSwitchPicture.rectTransform.anchoredPosition = new Vector2(SwitchFrameWidth, SwitchFrameWidth);
        mOSwitchFrame.gameObject.SetActive(false);

        mOCanvas.gameObject.SetActive(false);
    }
}
