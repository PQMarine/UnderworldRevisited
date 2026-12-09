using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnderworldRevisited;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

/// <summary>
/// The menu bar at the top edge and its dialogs (per user, 2026-09-17).
///
/// FIRST RUN: when no game data is found, the game no longer stays on a black screen. It shows
/// this bar over a plain background and opens the game folder dialog; once a folder with a
/// usable game.gog is chosen, it is remembered (UWUserSettings) and the scene starts again -
/// now with the company logos and the real main menu.
///
/// THE LOOK is deliberately plain and modern: at this point there is no game data, so neither
/// the original's pictures nor its fonts exist. Drawn with IMGUI until phase 8b, because the scene
/// has no EventSystem on purpose (see UWItemDrag) and IMGUI brought text field and scroll list
/// along; on the uGUI kit (UWKitRows) since cleanup 8b.1-8b.2, which brings its own.
///
/// OVER THE MAIN MENU (phase 2): the same bar folds out when the mouse reaches the top edge, with
/// the game folder and the detail levels; the Remastered effects (UWEffectsScreen) are a window of the
/// bar since cleanup 8d.3. Meanwhile UWMainMenu ignores the mouse (IsCapturingInput). Controls, text
/// and colour settings follow (Todo.md).
/// </summary>
public partial class UWSetupMenu : MonoBehaviour
{
    private const float BarHeight = 30f;

    /// <summary>The bar as it stands: one row of BarHeight, more where its items wrap (fDrawBar).</summary>
    private float mfBarBottom = BarHeight;

    /// <summary>Where this pass's items end, for mfBarBottom in the next.</summary>
    private float mfBarEnd;

    /// <summary>The row the next item stands on.</summary>
    private float mfBarRowTop;

    /// <summary>
    /// THE BAR'S DIALOGS IN ONE STATE (cleanup 8.1, 2026-10-24): one dialog at a time, so one value
    /// instead of a flag per dialog. Until 2026-10-11 Controls and Colours could be open at once
    /// and the Motion item left the palette dialog standing (fCloseDialogs); the Display and Sound
    /// items still left the folder dialog open under them until this enum.
    ///
    /// GAME AND GRAPHICS ARE WINDOWS TOO (per user, 2026-10-24, cleanup step 8.4): until then the
    /// bar's two drop-down menus, which could lie over an open dialog and closed on a click outside
    /// them; now they open, close and step like the other items' dialogs, one at a time.
    /// </summary>
    private enum DialogEnum
    {
        None,
        Folder,
        Controls,
        Colours,
        Sound,
        Motion,
        Display,
        PaletteEffects,
        Game,
        Graphics,

        /// <summary>How the game plays (2026-11-08, per user): the original's switches and the aids.</summary>
        Gameplay,

        /// <summary>How the interface looks and behaves (2026-11-19, per user): texts, the modern pointer, the windows.</summary>
        Interface,

        /// <summary>The mods in the folder Mods, their load order and switches (UWSetupMenu.Mods.cs, 2026-11-09).</summary>
        Mods,

        /// <summary>The Remastered effects (UWEffectsScreen): a window of the bar since cleanup 8d.3
        /// (2026-10-25), until then a 320x200 picture of its own over everything.</summary>
        RemasteredEffects
    }

    /// <summary>From this height at the top of the screen (reference units) the bar folds out
    /// over the main menu.</summary>
    private const float RevealZone = 6f;

    private static UWSetupMenu msMainMenuInstance;

    /// <summary>The bar, a menu or a dialog has the mouse - the main menu must not react to
    /// clicks meanwhile (UWMainMenu).</summary>
    public static bool IsCapturingInput { get; private set; }

    /// <summary>The bar's Remastered effects window is up - UWBack: Escape, the pad's B and Start close
    /// it first (the chain's SetupEffects row), the bar's keyboard navigation's Escape waits for it.</summary>
    public static bool IsEffectsScreenOpen => msMainMenuInstance != null
        && msMainMenuInstance.meOpenDialog == DialogEnum.RemasteredEffects;

    /// <summary>
    /// THE BAR AND ITS WINDOWS ON THE KIT (cleanup 8b.1, 2026-10-24; phase 8b): the bar - with the
    /// first-run screen's ground and title - and the Sound window are drawn on the uGUI kit
    /// (UWKitRows) in LateUpdate, fed by the same page tables through a page drawer of their own.
    ///
    /// EVERY WINDOW ON THE KIT since cleanup 8b.2 (2026-10-24): Game, Motion, Graphics, Display,
    /// Controls, Colours, Palette effects, the folder dialog and the first-run screen followed Sound.
    /// Since cleanup 8b.4 the IMGUI form is gone (UWGuiRows, UWImguiKeyNav, the side-by-side switch):
    /// the bar has no OnGUI any more.
    ///
    /// THE ARROW KEYS STEER THE BAR AND ITS DIALOGS (per user 2026-10-12: a fallback for when the
    /// mouse cannot click them, as on Linux in a downscaled fullscreen; the kit's UWKitKeyNav since
    /// 8b.1). F10 over the main menu or an in-game menu shows the bar with the focus on its first
    /// item; the arrows step, Enter or Space presses, Escape or F10 again leaves.
    /// </summary>
    private UWKitRows mOKitRows;

    private UWSetupPageDrawer mOKitPages;

    /// <summary>
    /// THE DRAWER THE WINDOWS DRAW THROUGH (cleanup 8b.2, 2026-10-24): every window of the bar - its
    /// page and the rows it draws itself (the key lists, the flask preview, the folder's list and
    /// path, the view angle) - draws through these two, which served the kit's and the IMGUI form in
    /// turn; since cleanup 8b.4 the kit's (mOKitRows, mOKitPages), set in Awake.
    /// </summary>
    private IUWRows mOPassRows;

    private UWSetupPageDrawer mOPassPages;

    /// <summary>The bar's keyboard navigation is on - the modern game menu leaves the keys to it.</summary>
    public static bool KeyNavActive { get; private set; }

    /// <summary>The bar's keyboard navigation is on, asked now (KeyNavActive is put once a frame in
    /// Update) - UWBack: the bar is drawn over the game menu and the classic options, so its Escape
    /// is theirs no more (cleanup 7, wave 2b).</summary>
    public static bool IsKeyNavOn => msMainMenuInstance != null && msMainMenuInstance.mOKitRows != null
        && msMainMenuInstance.fKeyNavIsActive;

    /// <summary>One of the bar's menus or dialogs is open - the in-game menus under it stand
    /// back then (UWModernGameMenu, UWHudOptions).</summary>
    public static bool HasOpenPanel { get; private set; }

    /// <summary>
    /// THE BAR IN THE GAME (per user, 2026-10-06: "dann muss man nicht immer ins Hauptmenue"):
    /// while the modern scheme's game menu (Escape) or the classic options panel is open, the
    /// bar stays folded out over it, with everything it offers. Outside those, as before: only
    /// over the main menu, and folded out by the mouse at the top.
    /// </summary>
    private static bool fInGameMenuOpen()
    {
        UWModernHud lOModern = UWModernHud.Instance;

        if (lOModern != null && lOModern.Menu.ShowsMenuPage)
            return true;

        // The second game's options panel (G0 of the 2026-11-06 sweep, per user 2026-11-07: the bar never showed
        // in its session - only the first game's menus were asked, whose parts sit idle there).
        if (UWGameRun.IsSecondGameWorld)
            return UWGameScreenUw2.IsOptionsOpen;

        UWGameUI lOGameUi = UWScene.GameUi;

        return lOGameUi != null && lOGameUi.Classic.IsOptionsOpen;
    }

    private DataImport mOData;

    /// <summary>The Remastered effects window (cleanup 8d.3: the one, the bar's, whoever opens it).</summary>
    private readonly UWEffectsScreen mOEffects = new UWEffectsScreen();

    private bool mbBarShown;

    private bool mbFirstRun;

    private DialogEnum meOpenDialog = DialogEnum.None;

    private readonly UWGameFolderBrowser mOBrowser = new UWGameFolderBrowser();

    private List<string> mODrives = new List<string>();

    private string msTypedPath = string.Empty;

    private Vector2 mOScroll;

    private bool mbApplyPending;

    /// <summary>The bar over the real main menu (phase 2): hidden until the mouse reaches the top
    /// edge, with the game folder and the graphics detail. Called by UWMainMenu whenever its
    /// buttons show; creates the bar once per scene. (The main menu's frame it took until cleanup 8d.3
    /// was the effects screen's.)</summary>
    public static void EnsureForMainMenu(DataImport pOData)
    {
        if (msMainMenuInstance != null)
            return;

        GameObject lOObject = new GameObject("Menu Bar");

        msMainMenuInstance = lOObject.AddComponent<UWSetupMenu>();
        msMainMenuInstance.mOData = pOData;
    }

    /// <summary>
    /// THE BAR EXISTS IN THE GAME TOO (2026-10-06, per user: it was not visible in either scheme).
    /// Loading a save or starting a character reloads the scene, which destroyed the "Menu Bar"
    /// object made for the main menu, and nothing made it again - the bar only ever came back
    /// with the main menu. The level loader asks for it when a level is up.
    /// </summary>
    public static void EnsureInGame(DataImport pOData)
    {
        EnsureForMainMenu(pOData);
    }

    private void Awake()
    {
        mOKitRows = new UWKitRows(transform, UWUiSorting.KitWindows);
        // The bar's one text field is the folder path: any character a path may hold (cleanup 8b.2).
        mOKitRows.TypesAnyText = true;
        mOKitPages = new UWSetupPageDrawer(mOKitRows);
        mOPassRows = mOKitRows;
        mOPassPages = mOKitPages;
        fBuildPages();
        miPagesLanguage = UWText.LanguageVersion;
    }

    /// <summary>The language the pages were built in (UWText.LanguageVersion).</summary>
    private int miPagesLanguage;

    private void OnDestroy()
    {
        UWUserSettings.FlushPending();

        if (msMainMenuInstance == this || mbFirstRun)
        {
            if (msMainMenuInstance == this)
                msMainMenuInstance = null;

            IsCapturingInput = false;
            HasOpenPanel = false;
        }

        // The effects window's values are saved when it closes - with the scene too.
        mOEffects.Close();

        fClearFlaskPreview();

        if (mOKitRows != null)
            mOKitRows.Dispose();
    }

    /// <summary>The first-run screen: no game data found.</summary>
    public static void ShowFirstRun()
    {
        GameObject lOObject = new GameObject("Setup Menu");
        UWSetupMenu lOMenu = lOObject.AddComponent<UWSetupMenu>();

        lOMenu.mbFirstRun = true;
        lOMenu.fOpenFolderDialog(false);
    }

    private void Update()
    {
        if (mbFirstRun)
        {
            // The pointer shows, out of any look mode (UWPointer writes the Cursor only on a change;
            // no game runs, so the system pointer is free).
            UWPointer.IsShown = true;
            UWPointer.IsLookLocked = false;

            // The folder dialog is a panel too: Tab must not open the help over it (seen on
            // Linux, 2026-10-06).
            IsCapturingInput = true;
            HasOpenPanel = true;
        }
        else
        {
            fUpdateOverMainMenu();
        }

        if (!mbApplyPending)
            return;

        // One frame after the click, so "Preparing the game data..." is on screen while the
        // image is extracted.
        mbApplyPending = false;
        fApplyFolder();
    }

    // ------------------------------------------------- Over the main menu

    /// <summary>Shows or hides the bar by the mouse, closes the effects window by the back keys, and
    /// tells the main menu whether it may use the mouse.</summary>
    private void fUpdateOverMainMenu()
    {
        bool lbInGameMenu = fInGameMenuOpen();

        if (!UWMainMenu.AcceptsMenuBar && !lbInGameMenu)
        {
            mbBarShown = false;
            meOpenDialog = DialogEnum.None;
            IsCapturingInput = false;
            HasOpenPanel = false;
            fLeaveKeyNav();

            return;
        }

        // THE EFFECTS WINDOW TAKES THE BACK KEYS FIRST (the chain's SetupEffects row): Escape, the pad's
        // B and Start close it, also over the game menu or the classic options, and its Escape is not the
        // keyboard navigation's (cleanup 7, wave 2b; since cleanup 8d.3 the one effects window, the bar's).
        if (meOpenDialog == DialogEnum.RemasteredEffects && UWBack.Takes(UWBackOwner.SetupEffects))
            meOpenDialog = DialogEnum.None;

        UnityEngine.InputSystem.Keyboard lOKeyboard = UnityEngine.InputSystem.Keyboard.current;

        // In the second game's session F10 makes camp as in the first game's play (per user, 2026-11-02: it opened the
        // bar and nobody slept); over its options panel it is the bar's. The bar shows over that panel only, as in
        // the first game (per user, 2026-11-07; until then a stale UWMainMenu.AcceptsMenuBar offered it everywhere).
        bool lbCampKey = UWGameRun.IsSecondGameWorld && !UWGameScreenUw2.IsOptionsOpen && !fKeyNavIsActive;

        if (lOKeyboard != null && lOKeyboard.f10Key.wasPressedThisFrame && !UWControls.IsShiftHeld && !lbCampKey)
        {
            if (fKeyNavIsActive)
                fLeaveKeyNav();
            else
            {
                mbBarShown = true;
                mOKitRows.KeyNav.Activate();
            }
        }
        else if (lOKeyboard != null && fKeyNavIsActive && UWBack.Takes(UWBackOwner.SetupKeyNav))
            fLeaveKeyNav();

        KeyNavActive = fKeyNavIsActive;

        // The pointer as the Input System reports it - right on Linux in a downscaled fullscreen
        // too, where IMGUI's was not (per user, 2026-10-12).
        float lfScale = UWGuiTheme.Scale;
        float lfMouseY = UWPointer.HasMouse ? (Screen.height - UWPointer.Position.y) / lfScale : UWGuiTheme.ReferenceHeight;

        bool lbSomethingOpen = meOpenDialog != DialogEnum.None;

        if (lfMouseY <= RevealZone || lbInGameMenu)
            mbBarShown = true;
        else if (!lbSomethingOpen && lfMouseY > mfBarBottom)
            mbBarShown = false;

        if (fKeyNavIsActive)
            mbBarShown = true;

        IsCapturingInput = lbSomethingOpen || fKeyNavIsActive || (mbBarShown && lfMouseY <= mfBarBottom);
        HasOpenPanel = lbSomethingOpen;
    }

    /// <summary>The bar's keyboard navigation is on.</summary>
    private bool fKeyNavIsActive => mOKitRows.KeyNav.IsActive;

    /// <summary>Leaves the keyboard navigation: the focus goes, the bar hides again unless the
    /// mouse holds it; an open dialog stays (Escape inside it is its own).</summary>
    private void fLeaveKeyNav()
    {
        mOKitRows.KeyNav.Reset();
        KeyNavActive = false;
    }

    /// <summary>The Graphics window's "Effects...", the one button for every mode: the palette mode's
    /// dialog, or the effects window on the mode's Own, which it switches to (the shipped values become
    /// the viewer's own the first time, UWGraphicsDetail).</summary>
    private void fOpenModeEffects()
    {
        if (UWGraphicsDetail.Mode == UWGraphicsDetail.ModeEnum.Palette)
        {
            fOpenPaletteEffectsDialog();
            return;
        }

        UWGraphicsDetail.SetEffects(UWGraphicsDetail.EffectsEnum.Own);
        fOpenEffectsWindow();
    }

    /// <summary>
    /// THE CLASSIC OPTIONS' VERY HIGH (cleanup 8d.3, per user 2026-10-25): the options set the level
    /// and open the bar's effects window, the bar with it - they keep no effects screen of their own any
    /// more. Nothing without the bar (it exists in the game, EnsureInGame).
    /// </summary>
    public static void OpenEffectsWindow()
    {
        if (msMainMenuInstance != null)
            msMainMenuInstance.fOpenEffectsWindow();
    }

    /// <summary>The Game window as the bar's one open window, the bar shown over it - for the smoke run (issue 49: opening
    /// it searches no drive). Nothing without the bar.</summary>
    public static void OpenGameWindow()
    {
        if (msMainMenuInstance == null)
            return;

        msMainMenuInstance.fOpenDialog(DialogEnum.Game);
        msMainMenuInstance.mbBarShown = true;
    }

    /// <summary>Closes the bar's open window, whichever it is.</summary>
    public static void CloseWindow()
    {
        if (msMainMenuInstance != null)
            msMainMenuInstance.fOpenDialog(DialogEnum.None);
    }

    /// <summary>The Game window is open and its page was built (drawn at least once).</summary>
    public static bool IsGameWindowShown => msMainMenuInstance != null && msMainMenuInstance.meOpenDialog == DialogEnum.Game
        && msMainMenuInstance.mOGamePage != null;

    /// <summary>The effects window as the bar's one open window, the bar shown over it.</summary>
    private void fOpenEffectsWindow()
    {
        fOpenDialog(DialogEnum.RemasteredEffects);
        mOEffects.Open();
        mbBarShown = true;
    }

    /// <summary>The effects window saves when it is no longer the open window, whatever closed it: Done,
    /// the back keys, another window of the bar, the bar going with the in-game menus.</summary>
    private void fCloseEffectsWhenGone()
    {
        if (mOEffects.IsOpen && meOpenDialog != DialogEnum.RemasteredEffects)
            mOEffects.Close();
    }

    /// <summary>The effects window (UWEffectsScreen.Draw) under the bar; Done closes it.</summary>
    private void fDrawRemasteredEffects(float pfWidth)
    {
        if (mOEffects.Draw(mOKitRows, mOKitPages, pfWidth, mfBarBottom))
            meOpenDialog = DialogEnum.None;
    }

    // ------------------------------------------------- Colours

    private void fOpenColoursDialog()
    {
        fOpenDialog(DialogEnum.Colours);
    }

    /// <summary>Every dialog of the bar shut, so that the one opened next is the only one (until
    /// 2026-10-11 Controls and Colours could be open at once, and the Motion item left the palette
    /// dialog standing).</summary>
    private void fCloseDialogs()
    {
        meOpenDialog = DialogEnum.None;
    }

    /// <summary>Opens the dialog as the only one.</summary>
    private void fOpenDialog(DialogEnum peDialog)
    {
        fCloseDialogs();

        if (peDialog == DialogEnum.Game)
            fStartGameWindowWatch();

        fOnOpening(peDialog);
        meOpenDialog = peDialog;
    }

    /// <summary>What a window works out once when it opens (2026-12-05, file accesses reviewed per user): the Game window
    /// its save line, the Sound window its devices and recordings, the Mods window its folder.</summary>
    private void fOnOpening(DialogEnum peDialog)
    {
        if (peDialog == DialogEnum.Game)
            mbInstallationAsked = false;
        else if (peDialog == DialogEnum.Sound)
            fLookAtSoundFiles();
        else if (peDialog == DialogEnum.Mods)
            UWMods.Rescan();
    }

    /// <summary>Back from another program (the file manager "Open folder" opened, the original saving in DOSBox): the open
    /// window's files looked at again, as when it opened - files put into its folder show without closing it.</summary>
    private void OnApplicationFocus(bool pbFocus)
    {
        if (!pbFocus)
            UWUserSettings.FlushPending();
        else if (meOpenDialog != DialogEnum.None)
            fOnOpening(meOpenDialog);
    }

    private void OnApplicationQuit()
    {
        UWUserSettings.FlushPending();
    }

    /// <summary>A bar item's click: its dialog closes when it is open, else opens as the only one.
    /// </summary>
    private void fToggleDialog(DialogEnum peDialog)
    {
        if (meOpenDialog == peDialog)
            meOpenDialog = DialogEnum.None;
        else
            fOpenDialog(peDialog);
    }

    /// <summary>The colour rows: the label 140 wide, the slider from 150 over the row less 230, the
    /// value with two decimals in the last 70; no arrows. The limits are the dialog's own (0 to 1,
    /// 0.5 to 2): the settings table keeps none for the colour entries.</summary>
    private static readonly UWSliderColumns ColourColumns = new UWSliderColumns(0f, 140f, 150f, 230f, 0f, 70f, 70f);

    /// <summary>
    /// The colour help (phase 5, per user, 2026-09-17): which deficiency to correct for, how
    /// strongly, plus brightness and contrast, and the hatched flask while poisoned. Everything
    /// takes effect at once - the palette table is rebuilt, the render pipeline follows the same
    /// matrix (see UWColourVision). The modes' texts are the settings table's (ColourMode).
    /// </summary>
    private void fDrawColoursDialog(float pfWidth)
    {
        // On the kit (cleanup 8b.2) as wide as its rows need - the four modes' texts in the pseudo-
        // language ran out of it - and as tall, the flask preview's 102 and a gap under the rows.
        Rect lODialog = fDialogOnScreen(pfWidth, fMaxWidth(680f, mOPassPages.InnerNeeded(mOColoursPage) + ScrollBarRoom), 150f, 420f, 110f);

        float lfLeft = lODialog.x + 20f;

        // The modes, the strength, brightness and contrast, the hatch switch and its hint: the
        // page (fBuildColoursPage); a change takes effect at once through UWColourVision.
        fDrawPageScrolled(lODialog, mOColoursPage, 110f);

        // Bottom edge level with the Done button (per user, 2026-09-17).
        fDrawFlaskPreview(lfLeft, lODialog.yMax - 16f - 20f - (33f * 2f));

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>
    /// The three flasks as they will look in the game (per user, 2026-09-17): health, health
    /// while poisoned - hatched when that switch is on - and mana. They are built through the
    /// same path as the pictures in the game (UWScreenUi.BuildTexture), so they carry the
    /// current correction.
    /// </summary>
    private void fDrawFlaskPreview(float pfLeft, float pfTop)
    {
        bool lbSecondGame = UWSettings.Game != null && UWSettings.Game.Game == UWGame.Uw2;

        // The second game's flasks are composed from its pictures (UWFlasksUw2), not from the first game's UWFlasks.
        if (mOData == null || (lbSecondGame ? mOData.Textures == null : mOData.Flasks == null))
            return;

        bool lbHatch = UWUserSettings.MarkPoison;

        if (mOFlaskPreview == null || miPreviewVersion != UWColourVision.Version || mbPreviewHatch != lbHatch)
        {
            fClearFlaskPreview();

            FilterMode leFilter = UWSettings.Instance != null
                ? UWSettings.Instance.TextureFilterMode : FilterMode.Point;

            mOFlaskPreview = new Texture2D[3];

            if (lbSecondGame)
            {
                // THE SECOND GAME'S FLASKS (per user 2026-11-23: its mana flask was wrong here - UWFlasks composes the
                // first game's FLASKS.GR): the empty flask and its twelve slices as the game draws them (UWFlasksUw2).
                mOFlaskPreview[0] = fFlaskPreviewUw2(UWClassicLayoutUw2.Flasks.HealthFirst, false, leFilter);
                mOFlaskPreview[1] = fFlaskPreviewUw2(UWClassicLayoutUw2.Flasks.PoisonFirst, lbHatch, leFilter);
                mOFlaskPreview[2] = fFlaskPreviewUw2(UWClassicLayoutUw2.Flasks.ManaFirst, false, leFilter);
            }
            else
            {
                // Index 3 is the panel stone around the flask - cut away, so it stands on the dark
                // dialog (per user, 2026-09-17).
                mOFlaskPreview[0] = UWScreenUi.BuildTexture(mOData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Red, 1f), leFilter, true, FlaskBackgroundIndex);
                mOFlaskPreview[1] = UWScreenUi.BuildTexture(mOData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Green, 1f, lbHatch), leFilter, true, FlaskBackgroundIndex);
                mOFlaskPreview[2] = UWScreenUi.BuildTexture(mOData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Blue, 1f), leFilter, true, FlaskBackgroundIndex);
            }

            miPreviewVersion = UWColourVision.Version;
            mbPreviewHatch = lbHatch;
        }

        string[] lsNames = msFlaskNameIds;

        // On the kit the names as wide as the widest needs, the flasks as far apart (cleanup 8b.2: a
        // longer name wrapped below its line); 76 wide every 80 as laid out.
        float lfShift = 0f;

        if (mOPassRows.SizesByText)
        {
            foreach (string lsName in lsNames)
                lfShift = Mathf.Max(lfShift, UWRowSizing.LabelShift(mOPassRows.TextWidth(UWText.T(lsName), UWRowInfoEnum.Dim), 76f));
        }

        for (int liAt = 0; liAt < mOFlaskPreview.Length; liAt++)
        {
            Texture2D lOTexture = mOFlaskPreview[liAt];

            if (lOTexture == null)
                continue;

            float lfLeft = pfLeft + (liAt * (80f + lfShift));

            mOPassRows.Picture(new Rect(lfLeft, pfTop, lOTexture.width * 2f, lOTexture.height * 2f), lOTexture);
            mOPassRows.Info(new Rect(lfLeft, pfTop + (lOTexture.height * 2f) + 2f, 76f + lfShift, 22f), UWText.T(lsNames[liAt]), UWRowInfoEnum.Dim);
        }
    }

    private static readonly string[] msFlaskNameIds = { "setup.colours.flask.health", "setup.colours.flask.poisoned", "setup.colours.flask.mana" };

    private void fClearFlaskPreview()
    {
        if (mOFlaskPreview == null)
            return;

        foreach (Texture2D lOTexture in mOFlaskPreview)
        {
            if (lOTexture != null)
                Destroy(lOTexture);
        }

        mOFlaskPreview = null;
    }

    /// <summary>The colour of the panel behind the flask pictures.</summary>
    private const int FlaskBackgroundIndex = 3;

    /// <summary>A full flask of the second game for the preview, standing free, through the colour help.</summary>
    private Texture2D fFlaskPreviewUw2(int piFirst, bool pbHatch, FilterMode peFilter)
    {
        UWTexture lOFlask = UWFlasksUw2.Compose(mOData.Textures, piFirst, UWClassicLayoutUw2.Flasks.Levels, pbHatch);

        return lOFlask != null
            ? UWTextureFactory.Upload(UWFlasksUw2.ToRgba(lOFlask, UWColourVision.Filter), lOFlask.Width, lOFlask.Height, peFilter, TextureWrapMode.Clamp,
                "UW2 flask preview " + piFirst)
            : null;
    }

    private Texture2D[] mOFlaskPreview;

    private int miPreviewVersion = -1;

    private bool mbPreviewHatch;

    private void fSetColours(int piMode, float pfStrength, float pfBrightness, float pfContrast)
    {
        UWColourVision.Set((UWDataImport.UWData.UWColourFilter.ModeEnum)piMode, pfStrength, pfBrightness, pfContrast);
    }

    // ------------------------------------------------- Controls

    /// <summary>Which key is being waited for, or null (phase 3).</summary>
    private UWKeyBindings.Entry mOListeningFor;

    private string msBindingNotice = string.Empty;

    private Vector2 mOControlsScroll;

    private void fOpenControlsDialog()
    {
        fOpenDialog(DialogEnum.Controls);
        mOListeningFor = null;
        msBindingNotice = string.Empty;
        mfControlsNeeded = -1f;
    }

    /// <summary>Waits for the next key; Escape keeps the old one. A key already used elsewhere is
    /// accepted, with a note saying where it also sits.</summary>
    private void fListenFor(UWKeyBindings.Entry pOEntry)
    {
        mOListeningFor = pOEntry;
        msBindingNotice = string.Empty;

        UWKeyBindings.Listen(psPath =>
        {
            mOListeningFor = null;

            if (psPath == null)
                return;

            UWKeyBindings.Entry lOConflict = UWKeyBindings.FindConflict(pOEntry, psPath);

            UWKeyBindings.Set(pOEntry, psPath);

            msBindingNotice = lOConflict != null
                ? UWText.F("setup.controls.conflict_key", lOConflict.Label)
                : string.Empty;
        });
    }

    /// <summary>A right-click on a key's button leaves it empty (per user, 2026-12-05), not while a
    /// key is awaited - then the right button is the key being bound.</summary>
    private void fClearBinding(UWKeyBindings.Entry pOEntry)
    {
        if (mOListeningFor != null || UWKeyBindings.HoldsKeys)
            return;

        UWKeyBindings.Clear(pOEntry);
        msBindingNotice = string.Empty;
    }

    /// <summary>The Controls dialog's slider rows (the easy movement, the mouse's and the stick's look
    /// speed): the label 220 wide, the slider from 230 over the row less 400, the arrows 160 and the
    /// value 95 from the right edge.</summary>
    private static readonly UWSliderColumns ControlColumns = new UWSliderColumns(0f, 220f, 230f, 400f, 160f, 95f, 95f);

    /// <summary>
    /// The inner width the Controls window needs on the kit (cleanup 8b.2, 2026-10-24): both tabs'
    /// pages and both lists of keys - each name beside its button, the button as wide as "Press a key
    /// or button..." - so the window keeps one width when the tab changes or a key is awaited; 0 in the
    /// IMGUI form. A list's names have its width less 20 (the scroll bar) less 180 (the button) on the
    /// keyboard tab, less 220 (the glyph too) on the gamepad tab.
    /// </summary>
    private float fControlsInnerNeeded()
    {
        IUWRows lORows = mOPassRows;

        if (!lORows.SizesByText)
            return 0f;

        // KEPT WHILE NOTHING IT HANGS ON CHANGES (GitHub issue 17, 2026-11-07: 0.9 ms a frame, every label measured
        // anew): the texts' language and the screen's size (the layout's scale follows it); the window's opening starts anew.
        int liKey = (UWText.LanguageVersion * 397) ^ (Screen.width * 31) ^ Screen.height;

        if (mfControlsNeeded >= 0f && liKey == miControlsNeededKey)
            return mfControlsNeeded;

        miControlsNeededKey = liKey;
        mfControlsNeeded = fMeasureControlsInner(lORows);

        return mfControlsNeeded;
    }

    private float mfControlsNeeded = -1f;

    private int miControlsNeededKey;

    /// <summary>The measuring itself (fControlsInnerNeeded keeps it).</summary>
    private float fMeasureControlsInner(IUWRows pORows)
    {
        IUWRows lORows = pORows;
        float lfNeeded = Mathf.Max(mOPassPages.InnerNeeded(mOControlsTabsPage),
            Mathf.Max(mOPassPages.InnerNeeded(mOKeyboardPage), mOPassPages.InnerNeeded(mOGamepadPage)));
        float lfKey = lORows.FitWidth(UWText.T("setup.controls.press_key"), 160f) - 160f;
        float lfButton = lORows.FitWidth(UWText.T("setup.gamepad.press_button"), 160f) - 160f;

        foreach (UWKeyBindings.Entry lOEntry in UWKeyBindings.Entries)
            lfNeeded = Mathf.Max(lfNeeded, lORows.LabelWidth(lOEntry.Label) + 200f + lfKey);

        foreach (UWKeyBindings.Entry lOEntry in UWKeyBindings.DebugEntries)
            lfNeeded = Mathf.Max(lfNeeded, lORows.LabelWidth(lOEntry.Label) + 200f + lfKey);

        lfNeeded = Mathf.Max(lfNeeded, mOPassPages.InnerNeeded(mODebugKeysPage));

        foreach (UWKeyBindings.Entry lOEntry in UWKeyBindings.PadEntries)
            lfNeeded = Mathf.Max(lfNeeded, lORows.LabelWidth(lOEntry.Label) + 240f + lfButton);

        return lfNeeded;
    }

    /// <summary>
    /// THE CONTROLS WINDOW AS TALL AS THE SCREEN ALLOWS (cleanup 8d.4, per user 2026-10-25: more of the
    /// keys to bind at once): from 8 under the bar to 8 above the screen's bottom edge, as the palette
    /// and the Remastered effects windows stand (90 to 630 until then). The layout is always 720 lines
    /// high (UWGuiTheme.ReferenceHeight), so a small window shows the same rows smaller.
    ///
    /// A TAB SCROLLS AS A WHOLE (per user, 2026-11-01): its rows and its list of keys in one view under
    /// the two tabs, above the notice and the buttons. Until then only the list scrolled, in what the
    /// rows above it left, so a long language's hint squeezed it to nothing. The height of what scrolls
    /// is the last pass's.
    /// </summary>
    private float fControlsTop => mfBarBottom + 8f;

    private float fControlsHeight => UWGuiTheme.ReferenceHeight - 8f - fControlsTop;

    private float mfKeyboardContent;

    /// <summary>What a tab's view leaves on the right for the scroll bar.</summary>
    private const float TabScrollBar = 20f;

    private void fDrawControlsDialog(float pfWidth)
    {
        Rect lODialog = mOPassRows.Dialog(pfWidth, fMaxWidth(680f, fControlsInnerNeeded() + TabScrollBar), fControlsTop, fControlsHeight);

        float lfLeft = lODialog.x + 20f;
        float lfInner = lODialog.width - 40f;
        float lfTop = lODialog.y + 16f;

        // The two tabs (fBuildControlsTabsPage), then the tab's rows and its list of keys.
        lfTop = mOPassPages.Draw(mOControlsTabsPage, lfLeft, lfTop, lfInner);

        if (mbControlsGamepadTab)
        {
            fDrawGamepadTab(lODialog, lfLeft, lfInner, lfTop);
            return;
        }

        Rect lOView = new Rect(lfLeft, lfTop, lfInner, lODialog.yMax - 90f - lfTop);
        float lfWidth = lOView.width - TabScrollBar;

        mOControlsScroll = mOPassRows.BeginScroll(lOView, mOControlsScroll, new Rect(0f, 0f, lfWidth, Mathf.Max(lOView.height, mfKeyboardContent)));

        float lfRowTop = mOPassPages.Draw(mOKeyboardPage, 0f, 0f, lfWidth);

        // A label too long for its room takes more lines, the rows under it move down (per user, 2026-11-01).
        foreach (UWKeyBindings.Entry lOEntry in UWKeyBindings.Entries)
        {
            string lsKey = fKeyName(lOEntry);
            float lfHeight = mOPassRows.RebindHeight(lfWidth, lOEntry.Label, lsKey, false, 28f);

            if (mOPassRows.Rebind(new Rect(0f, lfRowTop, lfWidth, lfHeight), lOEntry.Label, lsKey, null, false, out bool lbClear)
                && mOListeningFor == null)
                fListenFor(lOEntry);
            else if (lbClear)
                fClearBinding(lOEntry);

            lfRowTop += lfHeight;
        }

        // THE DEBUG KEYS (per user, 2026-11-05): their section under the keys - the switch, then their
        // keys, greyed and not to be changed while it is off.
        lfRowTop = mOPassPages.Draw(mODebugKeysPage, 0f, lfRowTop, lfWidth);

        bool lbDebugKeys = UWUserSettings.DebugKeys;

        mOPassRows.Enabled = lbDebugKeys;

        foreach (UWKeyBindings.Entry lOEntry in UWKeyBindings.DebugEntries)
        {
            string lsKey = fKeyName(lOEntry);
            float lfHeight = mOPassRows.RebindHeight(lfWidth, lOEntry.Label, lsKey, false, 28f);

            if (mOPassRows.Rebind(new Rect(0f, lfRowTop, lfWidth, lfHeight), lOEntry.Label, lsKey, null, false, out bool lbClear)
                && lbDebugKeys && mOListeningFor == null)
                fListenFor(lOEntry);
            else if (lbClear && lbDebugKeys)
                fClearBinding(lOEntry);

            lfRowTop += lfHeight;
        }

        mOPassRows.Enabled = true;

        // Switched on, the debug keys on keys used above were left empty: the notice names them.
        string lsCleared = UWKeyBindings.TakeClearedNotice();

        if (lsCleared != null)
            msBindingNotice = UWText.F("setup.controls.debug_cleared", lsCleared);

        mfKeyboardContent = lfRowTop;
        mOPassRows.EndScroll();

        mOPassRows.Info(new Rect(lfLeft, lODialog.yMax - 82f, lfInner, 22f), msBindingNotice, UWRowInfoEnum.Dim);

        float lfButtonTop = lODialog.yMax - 46f;

        mOPassRows.Enabled = UWKeyBindings.HasChanges;

        string lsDefault = UWText.T("setup.controls.back_to_default");

        if (mOPassRows.Action(new Rect(lfLeft, lfButtonTop, mOPassRows.FitWidth(lsDefault, 180f), 30f), lsDefault))
        {
            UWKeyBindings.ResetAll();
            msBindingNotice = string.Empty;
        }

        mOPassRows.Enabled = true;

        if (mOPassRows.Done(lODialog))
        {
            meOpenDialog = DialogEnum.None;
            mOListeningFor = null;
        }
    }

    private string fKeyName(UWKeyBindings.Entry pOEntry)
    {
        return mOListeningFor == pOEntry ? UWText.T("setup.controls.press_key") : UWBindingInfo.Name(pOEntry);
    }

    // ------------------------------------------------- Folder dialog

    /// <summary>The dialog chooses the second game's own folder, not the installation's.</summary>
    private bool mbFolderOfSecondGame;

    /// <summary>The most installations the folder dialog lists above the drives, so its folder list keeps room.</summary>
    private const int MaxFoundFolders = 5;

    private void fOpenFolderDialog(bool pbSecondGame)
    {
        fOpenDialog(DialogEnum.Folder);

        mbFolderOfSecondGame = pbSecondGame;
        mODrives = mOBrowser.GetDrives();

        // THE GAME'S INSTALLATIONS, EACH ONCE (2026-11-12, the user's screenshot: eleven found, D:\GOG Galaxy\Ultima
        // Underworld 2 twice - by the registry and as the first game's neighbour - and the list ran into the drives):
        // as the Game window lists them (UWInstallations), the first game's for the game folder, the second's for its own.
        // Opened on request (the first-run screen, "Other folder..."), so it may search; the game's own folders only.
        IUWGameProfile lOGame = pbSecondGame ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1;
        List<string> lOFound = UWDataImport.Install.UWInstallations.Find(lOGame, fInstallationFolders(lOGame, pbSecondGame)).ConvertAll(pOAt => pOAt.Folder);

        if (lOFound.Count > MaxFoundFolders)
            lOFound.RemoveRange(MaxFoundFolders, lOFound.Count - MaxFoundFolders);

        mOBrowser.Open(lOFound, pbSecondGame ? UWUserSettings.GogInstallPathUw2 : UWUserSettings.GogInstallPath);
        fAfterBrowse();
    }

    private void fBrowse(string psPath)
    {
        mOBrowser.Browse(psPath);
        fAfterBrowse();
    }

    private void fAfterBrowse()
    {
        msTypedPath = mOBrowser.CurrentPath;
        mOScroll = Vector2.zero;
    }

    /// <summary>Remembers the folder and checks that the data really comes out of it; then the
    /// scene starts again with the real launch.</summary>
    private void fApplyFolder()
    {
        if (mbFolderOfSecondGame)
        {
            string lsImage = UWDataImport.Install.UWGogInstall.FindImage(mOBrowser.CurrentPath);

            if (lsImage == null || !UWDataImport.Install.UWGogInstall.HasGame(lsImage, UWGameProfiles.Uw2))
            {
                mOBrowser.SetStatus(UWText.T("setup.folder.no_data"), true);

                return;
            }

            UWUserSettings.GogInstallPathUw2 = mOBrowser.CurrentPath;
            fRestartWithNewFolder();

            return;
        }

        UWUserSettings.GogInstallPath = mOBrowser.CurrentPath;

        string lsData = UWSettings.AutoDetectDataPath();

        if (lsData == null)
        {
            mOBrowser.SetStatus(UWSettings.LastGogError ?? UWText.T("setup.folder.no_data"), true);

            return;
        }

        fRestartWithNewFolder();
    }

    // ------------------------------------------------- Drawing

    /// <summary>The bar is on the screen: over the main menu only while it shows its buttons or the
    /// save list, over the in-game menus, and only when folded out - over the effects window too since
    /// cleanup 8d.3 (until then a picture of its own over everything, the bar hidden). Always on the
    /// first-run screen.</summary>
    private bool fBarDrawn()
    {
        return mbFirstRun || (mbBarShown && (UWMainMenu.AcceptsMenuBar || fInGameMenuOpen()));
    }

    /// <summary>
    /// THE KIT'S FRAME (cleanup 8b.1, 2026-10-24): after Update decided what shows, the bar - on the
    /// first-run screen with its ground and title - and the open window on the kit, in the order IMGUI
    /// drew them, the kit's navigation counting their entries in that order. The arrow keys leave the
    /// debug tools' tab alone (UWDebugTools.IsTyping; its fields are on the debug panel's own kit drawer
    /// since cleanup 8c - until 8b.4 any IMGUI field with the keyboard, GUIUtility.keyboardControl).
    /// </summary>
    private void LateUpdate()
    {
        // A slider's drag written once its button is up (UWUserSettings.SaveWhenSettled).
        if (UWUserSettings.HasPendingSave && !UWPointer.LeftHeld)
            UWUserSettings.FlushPending();

        // A language switched while the game runs (translation step 3R; the Language row): the pages
        // take their row texts and choices when they are built, so they are built anew.
        if (miPagesLanguage != UWText.LanguageVersion)
        {
            miPagesLanguage = UWText.LanguageVersion;
            fBuildPages();
        }

        fCloseEffectsWhenGone();

        bool lbShown = fBarDrawn();

        // The arrow keys only after F10 (or in the first-run screen, which has nothing else).
        mOKitRows.Begin(lbShown, mOKitRows.KeyNav.IsActive || mbFirstRun, mbFirstRun, UWDebugTools.IsTyping);

        if (!lbShown)
            return;

        float lfWidth = mOKitRows.Width;

        if (mbFirstRun)
            fDrawFirstRunGround(mOKitRows, lfWidth);

        fDrawBar(mOKitRows, lfWidth);
        fDrawOpenDialog(lfWidth);

        mOKitRows.End();
    }

    /// <summary>The open window, through the windows' drawer.</summary>
    private void fDrawOpenDialog(float pfWidth)
    {
        switch (meOpenDialog)
        {
            case DialogEnum.Folder: fDrawFolderDialog(pfWidth); break;
            case DialogEnum.Controls: fDrawControlsDialog(pfWidth); break;
            case DialogEnum.Colours: fDrawColoursDialog(pfWidth); break;
            case DialogEnum.Sound: fDrawSoundDialog(pfWidth); break;
            case DialogEnum.Motion: fDrawMotionDialog(pfWidth); break;
            case DialogEnum.Display: fDrawDisplayDialog(pfWidth); break;
            case DialogEnum.PaletteEffects: fDrawPaletteEffectsDialog(pfWidth); break;
            case DialogEnum.Game: fDrawGameDialog(pfWidth); break;
            case DialogEnum.Gameplay: fDrawGameplayDialog(pfWidth); break;
            case DialogEnum.Interface: fDrawInterfaceDialog(pfWidth); break;
            case DialogEnum.Mods: fDrawModsDialog(pfWidth); break;
            case DialogEnum.Graphics: fDrawGraphicsDialog(pfWidth); break;
            case DialogEnum.RemasteredEffects: fDrawRemasteredEffects(pfWidth); break;
        }
    }

    // ------------------------------------------------- A window sized by its rows on the kit

    /// <summary>The window whose rows ended at mfContentHeight below its top in its last pass.</summary>
    private DialogEnum meContentOf = DialogEnum.None;

    private float mfContentHeight;

    /// <summary>
    /// THE WINDOWS GROW WITH THEIR TEXT ON THE KIT (cleanup 8b.2, 2026-10-24; the rule of phase 8b that
    /// the pseudo-language must not clip): a window is as wide as laid out (pfMaxWidth), or wider by what
    /// its rows need (pfInnerNeeded, UWSetupPageDrawer.InnerNeeded; the 20 margins on both sides added)
    /// where the screen allows. The IMGUI form and English need nothing more.
    /// </summary>
    private static float fMaxWidth(float pfMaxWidth, float pfInnerNeeded)
    {
        return Mathf.Max(pfMaxWidth, pfInnerNeeded + 40f);
    }

    /// <summary>A window's height: as laid out, or on the kit down to where its rows ended in its last
    /// pass and pfBelow under them (what hangs from its bottom edge: Done, the flask preview) - the
    /// pseudo-language's longer hints pushed Sound's MT-32 line onto Done. One pass late, as the rows
    /// are measured while they are drawn.</summary>
    private float fHeight(float pfHeight, float pfBelow)
    {
        if (!mOPassRows.SizesByText || meContentOf != meOpenDialog)
            return pfHeight;

        return Mathf.Max(pfHeight, mfContentHeight + pfBelow);
    }

    /// <summary>What a window keeps free above the screen's bottom edge and under the bar.</summary>
    private const float ScreenMargin = 8f;

    /// <summary>What a scrolled page's rows give up on the right for the scroll bar, as the Motion window's.</summary>
    private const float ScrollBarRoom = 16f;

    /// <summary>
    /// A WINDOW STAYS ON THE SCREEN (per user, 2026-11-01, the Game window ran off the bottom; a player
    /// reported the same of a translation, with its buttons gone): fHeight's height, the top moved up as
    /// far as the bar so that it fits, and past that the window ends at the screen's bottom edge and its
    /// rows scroll (fDrawPageScrolled). The layout's 720 lines are the same at any resolution.
    ///
    /// A TALL WINDOW STANDS IN THE MIDDLE (per user, 2026-11-12, a Steam Deck photo: the Game window sat on the
    /// bottom edge with twice the room above it): the top is pfTop or, where the window centred between the bar and
    /// the bottom edge would stand higher, that centre - so a window grows from pfTop without a jump and ends with
    /// equal room above and below. Until then it moved up only as far as it had to and sat on the bottom.
    /// </summary>
    private Rect fDialogOnScreen(float pfWidth, float pfMaxWidth, float pfTop, float pfHeight, float pfBelow)
    {
        float lfBottom = UWGuiTheme.ReferenceHeight - ScreenMargin;
        float lfWanted = fHeight(pfHeight, pfBelow);
        float lfHighest = mfBarBottom + ScreenMargin;
        float lfCentred = lfHighest + ((lfBottom - lfHighest - lfWanted) * 0.5f);
        float lfTop = Mathf.Max(lfHighest, Mathf.Min(pfTop, lfCentred));

        return mOPassRows.Dialog(pfWidth, pfMaxWidth, lfTop, Mathf.Min(lfWanted, lfBottom - lfTop));
    }

    private Vector2 mOPageScroll;

    /// <summary>A window's page in a scroll view over all but its last pfBelow, which stays for Done and what
    /// hangs from the bottom edge; the bar shows only when the rows need it. Their end is kept for fHeight.</summary>
    private void fDrawPageScrolled(Rect pODialog, UWSetupPage pOPage, float pfBelow)
    {
        if (meContentOf != meOpenDialog)
            mOPageScroll = Vector2.zero;

        Rect lOView = new Rect(pODialog.x, pODialog.y, pODialog.width, pODialog.height - pfBelow);
        float lfContent = meContentOf == meOpenDialog ? mfContentHeight : 0f;

        mOPageScroll = mOPassRows.BeginScroll(lOView, mOPageScroll, new Rect(0f, 0f, lOView.width - 20f, Mathf.Max(lOView.height, lfContent)));

        float lfBottom = mOPassPages.Draw(pOPage, 20f, 16f, pODialog.width - 40f - ScrollBarRoom);

        mOPassRows.EndScroll();
        meContentOf = meOpenDialog;
        mfContentHeight = lfBottom;
    }

    /// <summary>Where the open window's rows ended (pfBottom), for fHeight in its next pass.</summary>
    private void fContentEnds(Rect pODialog, float pfBottom)
    {
        meContentOf = meOpenDialog;
        mfContentHeight = pfBottom - pODialog.y;
    }

    /// <summary>The first-run screen's ground and title, under the bar.</summary>
    private static void fDrawFirstRunGround(IUWRows pORows, float pfWidth)
    {
        pORows.ScreenGround(new Rect(0f, 0f, pfWidth, UWGuiTheme.ReferenceHeight));

        pORows.BigTitle(new Rect(0f, 150f, pfWidth, 50f), "Underworld Revisited");
    }

    /// <summary>
    /// The bar's items left to right from 8: Game 70 wide, the others 90 each - on the kit as wide
    /// as their text needs where that is more (IUWRows.FitWidth, 2026-10-24: the pseudo-language ran
    /// them into each other), each following the one before. WHAT NO LONGER FITS WRAPS to a row of
    /// its own (per user, 2026-11-01: at 1024 x 768 the long pseudo-language pushed Controls and what
    /// follows off the screen), so every item stays reachable; the bar and what stands under it follow
    /// one pass late, as a window's height does (fHeight).
    /// </summary>
    private void fDrawBar(IUWRows pORows, float pfWidth)
    {
        pORows.Bar(new Rect(0f, 0f, pfWidth, mfBarBottom));

        mfBarRowTop = 0f;
        fDrawBarItems(pORows, pfWidth);
        mfBarBottom = mfBarRowTop + BarHeight;
    }

    private void fDrawBarItems(IUWRows pORows, float pfWidth)
    {
        string lsGame = UWText.T("setup.bar.game");
        Rect lOGame = new Rect(8f, 0f, pORows.FitWidth(lsGame, 70f), BarHeight);

        if (pORows.BarItem(lOGame, lsGame, meOpenDialog == DialogEnum.Game))
            fToggleDialog(DialogEnum.Game);

        // Graphics needs the game data - not on the first-run screen. Controls do not, but there
        // is nothing to play yet either. The same over the main menu screen of a game the port cannot
        // play yet (UW2 plan phase 0 step 5): Game only, to switch back.
        // The second game's main menu has the whole bar too since 2026-11-07 (per user): it loads that game's data,
        // and the Game-only rule came from the time the port could not play it (phase 0 step 5).
        if (mbFirstRun || UWMainMenu.IsScreenOnly)
            return;

        float lfLeft = lOGame.xMax;

        // HOW THE GAME PLAYS beside Game (2026-11-08, per user: the Game window grew long, and the bug fixes,
        // the exploits and the aids belong together).
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.gameplay", meOpenDialog == DialogEnum.Gameplay))
            fToggleDialog(DialogEnum.Gameplay);

        // The second game's session has the whole bar since G0 of the 2026-11-06 sweep (until then Game and Graphics
        // only, from UW2 plan phase 2 step 3): motion, display, the key bindings, sound and colours are settings of
        // the port, not of the first game's play.

        // THE MOTION SECOND, right after Game (per user, 2026-10-06: "eine sehr wichtige
        // Einstellung"): the player's motion and the picture of it, with the explanations.
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.motion", meOpenDialog == DialogEnum.Motion))
            fToggleDialog(DialogEnum.Motion);

        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.graphics", meOpenDialog == DialogEnum.Graphics))
            fToggleDialog(DialogEnum.Graphics);

        // Beside Graphics: window or fullscreen and the resolution (per user, 2026-09-26).
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.display", meOpenDialog == DialogEnum.Display))
            fToggleDialog(DialogEnum.Display);

        // Closed from the bar, a key being waited for stays awaited (as before; Done drops it).
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.controls", meOpenDialog == DialogEnum.Controls))
        {
            if (meOpenDialog == DialogEnum.Controls)
                meOpenDialog = DialogEnum.None;
            else
                fOpenControlsDialog();
        }

        // THE INTERFACE beside the controls (2026-11-19, per user).
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.interface", meOpenDialog == DialogEnum.Interface))
            fToggleDialog(DialogEnum.Interface);

        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.sound", meOpenDialog == DialogEnum.Sound))
            fToggleDialog(DialogEnum.Sound);

        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.colours", meOpenDialog == DialogEnum.Colours))
            fToggleDialog(DialogEnum.Colours);

        // THE MODS last (per user, 2026-11-09: a window of its own, not the Game window's line).
        if (fBarItem(pORows, pfWidth, ref lfLeft, "setup.bar.mods", meOpenDialog == DialogEnum.Mods))
            fToggleDialog(DialogEnum.Mods);

        fDrawSchemeSwitch(pORows, pfWidth, lfLeft);
    }

    /// <summary>
    /// THE SCHEME SWITCH AT THE BAR'S RIGHT END (per user, 2026-11-09, after a Steam player looked for it: variant B,
    /// the two schemes side by side, each with a small picture, the one in force lit). A click is Shift+F2
    /// (fChooseScheme: at once in the game, kept over the main menu); it replaces the Game window's row and, being
    /// an item of the bar, the keyboard and the pad reach it as the others. The left end stays Game, where programs
    /// keep their File menu. Where the items leave no room it goes to the right end of a row of its own.
    /// </summary>
    private void fDrawSchemeSwitch(IUWRows pORows, float pfWidth, float pfLeft)
    {
        string lsOriginal = UWText.T("setting.ControlScheme.choice.original");
        string lsModern = UWText.T("setting.ControlScheme.choice.modern");
        float lfOriginal = pORows.BarChoiceWidth(lsOriginal);
        float lfModern = pORows.BarChoiceWidth(lsModern);
        float lfRight = pfWidth - 8f;

        if (lfRight - lfOriginal - lfModern < pfLeft + 16f)
            mfBarRowTop += BarHeight;

        int liScheme = fSchemeIndex();
        Rect lOModern = new Rect(lfRight - lfModern, mfBarRowTop, lfModern, BarHeight);
        Rect lOOriginal = new Rect(lOModern.x - lfOriginal, mfBarRowTop, lfOriginal, BarHeight);

        if (pORows.BarChoice(lOOriginal, lsOriginal, liScheme == (int)UWControlScheme.SchemeEnum.Original, UWBarPictureEnum.ClassicScreen))
            fChooseScheme((int)UWControlScheme.SchemeEnum.Original);

        if (pORows.BarChoice(lOModern, lsModern, liScheme == (int)UWControlScheme.SchemeEnum.Modern, UWBarPictureEnum.ModernScreen))
            fChooseScheme((int)UWControlScheme.SchemeEnum.Modern);
    }

    /// <summary>One of the bar's items after Game, at pfLeft, 90 wide (more for a longer text on
    /// the kit), on the next row where it would run past pfWidth; pfLeft moves to its right edge.</summary>
    private bool fBarItem(IUWRows pORows, float pfWidth, ref float pfLeft, string psTextId, bool pbOpen)
    {
        string lsText = UWText.T(psTextId);
        float lfWidth = pORows.FitWidth(lsText, 90f);

        if (pfLeft + lfWidth > pfWidth && pfLeft > 8f)
        {
            pfLeft = 8f;
            mfBarRowTop += BarHeight;
        }

        Rect lORect = new Rect(pfLeft, mfBarRowTop, lfWidth, BarHeight);

        pfLeft = lORect.xMax;

        return pORows.BarItem(lORect, lsText, pbOpen);
    }

    // ------------------------------------------------- Motion

    /// <summary>
    /// THE MOTION DIALOG (2026-10-06, per user: the motion switches "brauchen auf jeden Fall eine
    /// Erklaerung", "ein eigener Menuepunkt"). The player's motion is UW.EXE's own code in its
    /// units (UWPlayerMotion on UWMotionCore); these rows choose how often it runs and how the
    /// picture follows it, and say what each choice does - above all that in the Original mode
    /// more frames a second do NOT move faster but a little slower, because every call rounds
    /// down (the user: "Mir ist nicht sofort klar, dass mehr fps weniger Bewegung bedeutet").
    /// The head bob and the weapon's jitter moved here from the Graphics menu the same day.
    /// Everything is read every frame and takes effect at once.
    /// </summary>
    private Vector2 mOMotionScroll;

    /// <summary>The motion dialog's content height of the last frame, for its scroll view.</summary>
    private float mfMotionContentHeight;

    /// <summary>The motion rows, measured from 8 left of the text and 16 wider (the panel the row
    /// helpers measured from until cleanup 8.4): the label at 8, 100 wide, the choices from 108 over
    /// the panel less 116 (fMotionChoice: the two-way rows, the modes, the ramp and fps rows).</summary>
    private static readonly UWChoiceColumns MotionChoiceColumns = new UWChoiceColumns(8f, 100f, 108f, 116f);

    /// <summary>The strength row under a Smooth mode: the label at 8, 100 wide, the slider from 108
    /// over the panel less 170, the value in the last 56; no arrows.</summary>
    private static readonly UWSliderColumns StrengthColumns = new UWSliderColumns(8f, 100f, 108f, 170f, 0f, 56f, 56f);

    private void fDrawMotionDialog(float pfWidth)
    {
        // On the kit as wide as its rows need (cleanup 8b.2); they stand 56 short of its width.
        Rect lODialog = mOPassRows.Dialog(pfWidth, fMaxWidth(680f, mOPassPages.InnerNeeded(mOMotionPage) + 16f), 30f, 680f);

        // THE CONTENT SCROLLS above the Done button (2026-10-15, when the swimming row came in
        // under the head bob and the weapon): with all three on Smooth and their sliders it no
        // longer fits the dialog. Coordinates inside are the view's own; the scroll bar shows
        // only when it is needed.
        Rect lOView = new Rect(lODialog.x, lODialog.y, lODialog.width, lODialog.height - 56f);

        mOMotionScroll = mOPassRows.BeginScroll(lOView, mOMotionScroll,
            new Rect(0f, 0f, lOView.width - 20f, Mathf.Max(lOView.height, mfMotionContentHeight)));

        // The rows (fBuildMotionPage) in the view's own coordinates, 20 from its left edge.
        float lfTop = mOPassPages.Draw(mOMotionPage, 20f, 16f, lODialog.width - 56f);

        mfMotionContentHeight = lfTop + 10f;

        mOPassRows.EndScroll();

        if (mOPassRows.Done(lODialog))
        {
            meOpenDialog = DialogEnum.None;
        }
    }

    // ------------------------------------------------- Display

    private Vector2 mODisplayScroll;

    /// <summary>The mode row: the label 110 wide, the two modes over the rest.</summary>
    private static readonly UWChoiceColumns DisplayModeColumns = new UWChoiceColumns(0f, 110f, 110f, 110f);

    /// <summary>
    /// Window or borderless fullscreen and the resolution (per user, 2026-09-26) - see
    /// UWDisplayMode. A click switches at once; the choice is kept for the next start.
    /// On the kit (cleanup 8b.2) as wide as its rows need, "Resolution" in the label column of "Mode"
    /// (UWSetupPage.ColumnLabels), the list beside it.
    /// </summary>
    private void fDrawDisplayDialog(float pfWidth)
    {
        Rect lODialog = mOPassRows.Dialog(pfWidth, fMaxWidth(560f, mOPassPages.InnerNeeded(mODisplayPage)), 110f, 470f);

        float lfLeft = lODialog.x + 20f;
        float lfInner = lODialog.width - 40f;
        float lfTop = lODialog.y + 16f;

        // In the editor the saved choice, in the game what is on screen (Alt+Enter changes it too);
        // read once, before the rows (fBuildDisplayPage), as the list below shows the same.
        meShownMode = Application.isEditor ? UWDisplayMode.SavedMode : UWDisplayMode.CurrentMode;
        mOShownSize = Application.isEditor ? UWDisplayMode.SavedResolution : UWDisplayMode.CurrentResolution;

        UWDisplayMode.ModeEnum leMode = meShownMode;
        Vector2Int lOSize = mOShownSize;

        lfTop = mOPassPages.Draw(mODisplayPage, lfLeft, lfTop, lfInner);

        float lfShift = mOPassPages.LabelShift(mODisplayPage);

        mOPassRows.Label(new Rect(lfLeft, lfTop, 110f + lfShift, 28f), UWText.T("setup.display.resolution"));

        List<Vector2Int> lOSizes = UWDisplayMode.GetResolutions(leMode);
        Vector2Int lODesktop = UWDisplayMode.Desktop;
        Rect lOList = new Rect(lfLeft + 110f + lfShift, lfTop, lfInner - 110f - lfShift, lODialog.yMax - 62f - lfTop);

        mODisplayScroll = mOPassRows.BeginScroll(lOList, mODisplayScroll,
            new Rect(0f, 0f, lOList.width - 20f, lOSizes.Count * 28f));

        for (int liAt = 0; liAt < lOSizes.Count; liAt++)
        {
            Vector2Int lOEntry = lOSizes[liAt];
            string lsText = lOEntry.x + " x " + lOEntry.y + (lOEntry == lODesktop ? "   " + UWText.T("setup.display.desktop") : string.Empty);

            if (mOPassRows.Item(new Rect(0f, liAt * 28f, lOList.width - 20f, 28f), lsText, lOEntry == lOSize)
                && lOEntry != lOSize)
                UWDisplayMode.Apply(leMode, lOEntry);
        }

        mOPassRows.EndScroll();

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>The size to keep when the mode changes. A window as large as the desktop would
    /// hide its title bar under the task bar, so from fullscreen at the desktop's size a window
    /// starts at the largest offered size that leaves a margin.</summary>
    private static Vector2Int fSizeForMode(UWDisplayMode.ModeEnum peMode, Vector2Int pOSize)
    {
        Vector2Int lODesktop = UWDisplayMode.Desktop;

        if (peMode != UWDisplayMode.ModeEnum.Window || pOSize != lODesktop)
            return pOSize;

        foreach (Vector2Int lOEntry in UWDisplayMode.GetResolutions(peMode))
        {
            if (lOEntry.x <= lODesktop.x * 0.85f && lOEntry.y <= lODesktop.y * 0.85f)
                return lOEntry;
        }

        return pOSize;
    }

    // ------------------------------------------------- Sound

    /// <summary>A volume row right of its switch: no label of its own, the slider over the row less
    /// 170, the arrows 160 and the value 95 from its right edge.</summary>
    private static readonly UWSliderColumns VolumeColumns = new UWSliderColumns(0f, 0f, 0f, 170f, 160f, 95f, 95f);

    /// <summary>
    /// Music and sound (per user, 2026-09-21). THE ORIGINAL HAS ONLY ON AND OFF, in the
    /// options panel of the button bar - an AdLib card was set up outside the game, so there
    /// was nothing else to offer. THE VOLUMES ARE OURS. The two switches are the same ones as
    /// in the game, both go through UWSoundOptions, so the panel in the game and this dialog
    /// always show the same thing and it survives a restart.
    ///
    /// THE DETAIL LEVELS of the original's panel are deliberately not repeated here: ours mean
    /// something else and sit under Graphics (per user, same day).
    ///
    /// ON THE KIT since cleanup 8b.1 (2026-10-24): drawn by the windows' drawer (until 8b.4 also the
    /// IMGUI one in the side-by-side form) - the same page. On the kit as wide and as tall as
    /// its rows need (cleanup 8b.2: the pseudo-language's hints pushed the MT-32 line onto Done).
    /// </summary>
    private void fDrawSoundDialog(float pfWidth)
    {
        Rect lODialog = fDialogOnScreen(pfWidth, fMaxWidth(680f, mOPassPages.InnerNeeded(mOSoundPage) + ScrollBarRoom), 150f, 450f, 54f);

        // The switches with their volumes, the music device, its hint and the MT-32 line, the
        // recordings' switch, its hint and their line (fBuildSoundPage); each line advances past
        // itself (fDrawFolderLine), so the window grows with the rows.
        fDrawPageScrolled(lODialog, mOSoundPage, 54f);

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>The factor row under the resolution switch: no label, the slider from 32 over the
    /// panel less 94, the value in the last 56.</summary>
    private static readonly UWSliderColumns FactorColumns = new UWSliderColumns(0f, 0f, 32f, 94f, 0f, 56f, 56f);

    private static readonly System.Func<float, string> msFactor = pfValue => Mathf.RoundToInt(pfValue) + "x";

    /// <summary>The view angle's row: the label at 8, 50 wide, the slider from 58 over the panel less
    /// 186, the value 122 from the right edge, 66 wide - "Orig." takes the last 56.</summary>
    private static readonly UWSliderColumns ViewAngleColumns = new UWSliderColumns(8f, 50f, 58f, 186f, 0f, 122f, 66f);

    private static readonly System.Func<float, string> msDegrees = pfValue => Mathf.RoundToInt(pfValue) + "°";

    private static readonly System.Func<float, string> msOriginalAngle = pfValue => UWText.T("setup.graphics.view_original");

    /// <summary>The multiple of the original's resolution, 1x to 4x (UWWorldResolution.Factor), on
    /// a slider in whole steps. While 4x is locked the slider ends at 3x and a line says why. The
    /// limits are UWWorldResolution's: the settings table keeps none for the factor.
    /// </summary>
    private void fWorldResolutionFactorRow(Rect pOPanel, float pfTop, bool pbMaxLocked)
    {
        int liMax = pbMaxLocked ? UWWorldResolution.MaxFactor - 1 : UWWorldResolution.MaxFactor;
        int liShown = Mathf.Min(UWWorldResolution.Factor, liMax);

        // No label of its own (per user, 2026-10-07): under the switch it is clear what it sets.
        float lfWanted = mOPassRows.Slider(new Rect(pOPanel.x, pfTop, pOPanel.width, 26f), FactorColumns, null,
            liShown, 1f, liMax, 1f, true, msFactor);

        int liWanted = Mathf.RoundToInt(lfWanted);

        if (liWanted != liShown)
            UWWorldResolution.Factor = liWanted;

        if (pbMaxLocked)
            mOPassRows.Label(new Rect(pOPanel.x + 8f, pfTop + 30f, pOPanel.width - 16f, 26f), "  " + UWText.T("setup.graphics.factor_locked"));
    }

    /// <summary>
    /// THE VIEW ANGLE (UWViewAngle; per user, 2026-10-10: a slider, one for both schemes): the
    /// horizontal angle of the 3D view in whole degrees, and "Orig." back to each scheme's own. At
    /// the original's the slider stands at the angle shown now and the value reads "Original".
    /// The limits are UWViewAngle's (the settings table keeps none for the angle).
    ///
    /// SIZED BY ITS TEXT ON THE KIT (cleanup 8b.2, 2026-10-24; the pseudo-language ran the label over
    /// the slider and "Original" under "Orig."): the label column, the value column (wide enough for
    /// "Original" and the widest angle) and "Orig." take what their texts need, the slider gives it up.
    /// </summary>
    private void fViewAngleRow(Rect pOPanel, float pfTop)
    {
        IUWRows lORows = mOPassRows;
        bool lbOriginal = UWViewAngle.IsOriginal;
        float lfShown = Mathf.Clamp(lbOriginal ? UWViewAngle.HorizontalOf(Camera.main) : UWViewAngle.Horizontal, UWViewAngle.Min, UWViewAngle.Max);
        string lsLabel = UWText.T("setting.ViewAngle");
        string lsOrig = UWText.T("setup.graphics.view_orig");
        float lfOrigExtra = fOrigExtra(lORows, lsOrig);
        UWSliderColumns lOColumns = fViewColumns(lORows, lfOrigExtra);

        float lfWanted = lORows.Slider(new Rect(pOPanel.x, pfTop, pOPanel.width, 26f), lOColumns, lsLabel,
            lfShown, UWViewAngle.Min, UWViewAngle.Max, 1f, false, lbOriginal ? msOriginalAngle : msDegrees);
        int liWanted = Mathf.RoundToInt(lfWanted);

        if (liWanted != Mathf.RoundToInt(lfShown))
            UWViewAngle.Horizontal = liWanted;

        lORows.Enabled = !lbOriginal;

        if (lORows.Item(new Rect(pOPanel.x + pOPanel.width - 56f - lfOrigExtra, pfTop, 48f + lfOrigExtra, 26f), lsOrig))
            UWViewAngle.Horizontal = 0f;

        lORows.Enabled = true;
    }

    /// <summary>"Orig." is a list row, its text from the padding at its left: in English it fits its 48
    /// with a little room on the right, which FitWidth's padding on both sides would not leave.</summary>
    private static float fOrigExtra(IUWRows pORows, string psOrig)
    {
        return pORows.SizesByText ? Mathf.Max(0f, pORows.LabelWidth(psOrig) + UWRowSizing.Padding + 2f - 48f) : 0f;
    }

    /// <summary>The columns of the view angle's and the gamma's rows, alike so the two sliders stand
    /// one above the other: on the kit the label column as wide as the wider label, the value column
    /// as wide as "Original" or the widest angle, and "Orig." growing to the left with the value and
    /// the slider's right end moving along.</summary>
    private static UWSliderColumns fViewColumns(IUWRows pORows, float pfOrigExtra)
    {
        UWSliderColumns lOColumns = ViewAngleColumns;

        if (!pORows.SizesByText)
            return lOColumns;

        lOColumns = UWSetupPageDrawer.WithLabel(pORows, lOColumns, UWText.T("setting.ViewAngle"));
        lOColumns = UWSetupPageDrawer.WithLabel(pORows, lOColumns, UWText.T("setting.ViewGamma"));
        lOColumns = UWSetupPageDrawer.WithLabel(pORows, lOColumns, UWText.T("setting.PaletteDitherCell"));
        lOColumns = UWSetupPageDrawer.WithValueWidth(lOColumns,
            Mathf.Max(pORows.LabelWidth(msOriginalAngle(0f)), pORows.LabelWidth(msDegrees(UWViewAngle.Max))));

        return new UWSliderColumns(lOColumns.LabelLeft, lOColumns.LabelWidth, lOColumns.SliderLeft, lOColumns.SliderLess + pfOrigExtra,
            0f, lOColumns.ValueAt + pfOrigExtra, lOColumns.ValueWidth);
    }

    private static readonly System.Func<float, string> msDitherCell =
        pfValue => pfValue < 1f ? UWText.T("setting.PaletteDitherCell.original") : Mathf.RoundToInt(pfValue) + " px";

    /// <summary>The dither pattern's grain (UWShadePalette.GetDitherCell) in whole pixels of the picture,
    /// and "Orig." back to one pixel of the original's screen; the view angle's columns.</summary>
    private void fDitherCellRow(Rect pOPanel, float pfTop)
    {
        IUWRows lORows = mOPassRows;
        float lfShown = Mathf.Clamp(UWUserSettings.PaletteDitherCell, 0f, UWPaletteEffects.MaxDitherCell);
        string lsLabel = UWText.T("setting.PaletteDitherCell");
        string lsOrig = UWText.T("setup.graphics.view_orig");
        float lfOrigExtra = fOrigExtra(lORows, lsOrig);

        float lfWanted = lORows.Slider(new Rect(pOPanel.x, pfTop, pOPanel.width, 26f), fViewColumns(lORows, lfOrigExtra), lsLabel,
            lfShown, 0f, UWPaletteEffects.MaxDitherCell, 1f, true, msDitherCell);
        float lfRounded = Mathf.Round(lfWanted);

        if (!Mathf.Approximately(lfRounded, lfShown))
        {
            UWUserSettings.PaletteDitherCell = lfRounded;
            UWUserSettings.Save();
        }

        lORows.Enabled = lfShown >= 1f;

        if (lORows.Item(new Rect(pOPanel.x + pOPanel.width - 56f - lfOrigExtra, pfTop, 48f + lfOrigExtra, 26f), lsOrig))
        {
            UWUserSettings.PaletteDitherCell = 0f;
            UWUserSettings.Save();
        }

        lORows.Enabled = true;
    }

    private static readonly System.Func<float, string> msGamma =
        pfValue => pfValue.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// THE 3D VIEW'S GAMMA (UWViewGamma; issue 9 on GitHub, 2026-10-30, per user: one slider for both
    /// modes) in hundredths, and "Orig." back to 1, the picture as drawn. In the view angle's columns
    /// and sized by its text the same way, so the two sliders stand one above the other.
    /// </summary>
    private void fViewGammaRow(Rect pOPanel, float pfTop)
    {
        IUWRows lORows = mOPassRows;
        float lfShown = UWViewGamma.Value;
        string lsLabel = UWText.T("setting.ViewGamma");
        string lsOrig = UWText.T("setup.graphics.view_orig");
        float lfOrigExtra = fOrigExtra(lORows, lsOrig);
        UWSliderColumns lOColumns = fViewColumns(lORows, lfOrigExtra);

        float lfWanted = lORows.Slider(new Rect(pOPanel.x, pfTop, pOPanel.width, 26f), lOColumns, lsLabel,
            lfShown, UWViewGammaCurve.Min, UWViewGammaCurve.Max, 0.01f, true, msGamma);

        if (Mathf.Abs(lfWanted - lfShown) > 0.001f)
            UWViewGamma.Value = Mathf.Round(lfWanted * 100f) / 100f;

        lORows.Enabled = !UWViewGamma.IsNeutral;

        if (lORows.Item(new Rect(pOPanel.x + pOPanel.width - 56f - lfOrigExtra, pfTop, 48f + lfOrigExtra, 26f), lsOrig))
            UWViewGamma.Value = UWViewGammaCurve.Neutral;

        lORows.Enabled = true;
    }
    // ------------------------------------------------- Graphics

    /// <summary>
    /// THE GRAPHICS WINDOW (per user, 2026-10-24; until then a drop-down menu of the bar): the four
    /// detail levels (see UWGraphicsDetail) as a row of choices, the palette renderer's own effects
    /// (a dialog of their own), and set apart the classic screen's widescreen, the view angle and
    /// the world at the original's resolution - the rows of fBuildGraphicsPage. The motion rows that
    /// followed in the menu (head bob, weapon jitter, the motion modes) moved to the Motion dialog
    /// of the bar on 2026-10-06 (per user: they need an explanation, "ein eigener Menuepunkt").
    /// On the kit since cleanup 8b.2 (2026-10-24), as wide and as tall as its rows need.
    /// </summary>
    private void fDrawGraphicsDialog(float pfWidth)
    {
        float lfDialogWidth = Mathf.Min(fMaxWidth(560f, mOPassPages.InnerNeeded(mOGraphicsPage)), pfWidth - 40f);

        // MOVABLE by its title row (per user, 2026-10-30): on the classic screen it lay over the view,
        // and a change shows at once only where the view can be seen. The place is kept while the
        // program runs, as the palette effects dialog's.
        if (float.IsNaN(mOGraphicsDialogAt.x))
            mOGraphicsDialogAt = new Vector2((pfWidth - lfDialogWidth) / 2f, 110f);

        Vector2 lOMin = new Vector2(100f - lfDialogWidth, BarHeight);
        Vector2 lOMax = new Vector2(pfWidth - 100f, UWGuiTheme.ReferenceHeight - 44f);

        mOGraphicsDialogAt = mOPassRows.Drag(new Rect(mOGraphicsDialogAt.x, mOGraphicsDialogAt.y, lfDialogWidth, 44f), mOGraphicsDialogAt, lOMin, lOMax);

        // What the bar's items offered to show is not this window's to follow.
        mOKitRows.FocusToReveal(out Rect _);

        Rect lODialog = new Rect(mOGraphicsDialogAt.x, mOGraphicsDialogAt.y, lfDialogWidth, fHeight(400f, 54f));
        float lfTitleWidth = mOPassRows.TextWidth(UWText.T("setup.graphics.title"), UWRowInfoEnum.Heading);

        mOPassRows.Frame(lODialog);
        mOPassRows.Info(new Rect(lODialog.x + 40f + lfTitleWidth, lODialog.y + 18f, lODialog.width - 60f - lfTitleWidth, 22f), UWText.T("setup.palette.drag"),
            UWRowInfoEnum.Dim);

        fContentEnds(lODialog, mOPassPages.Draw(mOGraphicsPage, lODialog.x + 20f, lODialog.y + 16f, lODialog.width - 40f));

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;

        // The view follows the focus, as in the palette effects dialog (cleanup 8d.4): an entry the arrow
        // keys put the focus on off the screen moves the window by the least that shows it.
        if (mOKitRows.FocusToReveal(out Rect lOFocus))
        {
            Vector2 lOShift = new Vector2(UWKeyNavRules.RevealShift(lOFocus.xMin, lOFocus.xMax, 0f, pfWidth),
                UWKeyNavRules.RevealShift(lOFocus.yMin, lOFocus.yMax, BarHeight, UWGuiTheme.ReferenceHeight));

            mOGraphicsDialogAt = new Vector2(Mathf.Clamp(mOGraphicsDialogAt.x + lOShift.x, lOMin.x, lOMax.x),
                Mathf.Clamp(mOGraphicsDialogAt.y + lOShift.y, lOMin.y, lOMax.y));
        }
    }

    /// <summary>The Graphics window's top left corner in the menu's units; NaN until first drawn.</summary>
    private Vector2 mOGraphicsDialogAt = new Vector2(float.NaN, float.NaN);

    // ------------------------------------------------- Game

    /// <summary>
    /// THE GAME WINDOW (per user, 2026-10-24; until then a drop-down menu of the bar): the game
    /// folder, the scheme, the three switches of the program (fBuildGamePage), and Quit in the
    /// bottom left corner where the other dialogs keep Back to default - at once, as the menu's
    /// item quit. On the kit since cleanup 8b.2 (2026-10-24), as wide and as tall as its rows need,
    /// Quit as wide as its text. Wider since 2026-11-01, per user: the hints take fewer lines, and what
    /// still does not fit scrolls.
    /// </summary>
    private void fDrawGameDialog(float pfWidth)
    {
        fTakeInstallationSearch();

        Rect lODialog = fDialogOnScreen(pfWidth, fMaxWidth(800f, mOPassPages.InnerNeeded(fGamePage) + ScrollBarRoom), 150f, 280f, 54f);
        float lfLeft = lODialog.x + 20f;

        fDrawPageScrolled(lODialog, fGamePage, 54f);
        fReportGameWindowWatch();

        string lsQuit = UWText.T("setup.game.quit");

        if (mOPassRows.Action(new Rect(lfLeft, lODialog.yMax - 46f, mOPassRows.FitWidth(lsQuit, 180f), 30f), lsQuit))
            fQuit();

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>THE GAMEPLAY WINDOW (2026-11-08, per user): the page fBuildGameplayPage, scrolled when it does
    /// not fit, Done below - as the Game window without its Quit.</summary>
    private void fDrawGameplayDialog(float pfWidth)
    {
        Rect lODialog = fDialogOnScreen(pfWidth, fMaxWidth(800f, mOPassPages.InnerNeeded(mOGameplayPage) + ScrollBarRoom), 150f, 280f, 54f);

        fDrawPageScrolled(lODialog, mOGameplayPage, 54f);

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>THE INTERFACE WINDOW (2026-11-19, per user): the page fBuildInterfacePage, scrolled when it does not fit,
    /// Done below - as the Gameplay window.</summary>
    private void fDrawInterfaceDialog(float pfWidth)
    {
        Rect lODialog = fDialogOnScreen(pfWidth, fMaxWidth(800f, mOPassPages.InnerNeeded(mOInterfacePage) + ScrollBarRoom), 150f, 280f, 54f);

        fDrawPageScrolled(lODialog, mOInterfacePage, 54f);

        if (mOPassRows.Done(lODialog))
            meOpenDialog = DialogEnum.None;
    }

    /// <summary>The scheme in force: the scene's in the game, else the one kept (-1: not chosen
    /// yet, none marked).</summary>
    private static int fSchemeIndex()
    {
        UWControlScheme lOScheme = UWScene.ControlScheme;

        return lOScheme != null ? (int)lOScheme.Current : UWUserSettings.ControlScheme;
    }

    /// <summary>The same as Shift+F2 in the game (UWControlScheme.Choose), else kept for the next
    /// start.</summary>
    private static void fChooseScheme(int piScheme)
    {
        UWControlScheme lOScheme = UWScene.ControlScheme;

        if (lOScheme != null)
            lOScheme.Choose((UWControlScheme.SchemeEnum)piScheme);
        else
        {
            UWUserSettings.ControlScheme = piScheme;
            UWUserSettings.Save();
        }
    }

    /// <summary>
    /// The game folder dialog, also the first-run screen's. On the kit since cleanup 8b.2 (2026-10-24):
    /// the path is typed into the kit's text field (UWTextEntry and UWTypedKeys, so typing works on
    /// Linux too; Enter goes there, the game's keys stay silent meanwhile), the status in its colours;
    /// Up, the drives' label and the two buttons as wide as their texts, the buttons' right edges kept.
    /// </summary>
    private void fDrawFolderDialog(float pfWidth)
    {
        Rect lODialog = mOPassRows.Dialog(pfWidth, fMaxWidth(760f, mOPassPages.InnerNeeded(mOFolderPage)), 210f, 480f);

        float lfLeft = lODialog.x + 20f;
        float lfInner = lODialog.width - 40f;
        float lfTop = lODialog.y + 16f;

        // The title, the hint, the folders found, the drives and the path (fBuildFolderPage).
        lfTop = mOPassPages.Draw(mOFolderPage, lfLeft, lfTop, lfInner);

        float lfListBottom = lODialog.yMax - 90f;
        Rect lOListRect = new Rect(lfLeft, lfTop, lfInner, lfListBottom - lfTop);

        mOPassRows.Backdrop(lOListRect);

        Rect lOContent = new Rect(0f, 0f, lOListRect.width - 20f, Mathf.Max(lOListRect.height, mOBrowser.Entries.Count * 24f));

        mOScroll = mOPassRows.BeginScroll(lOListRect, mOScroll, lOContent);

        string lsGoTo = null;

        for (int liAt = 0; liAt < mOBrowser.Entries.Count; liAt++)
        {
            string lsEntry = mOBrowser.Entries[liAt];

            if (mOPassRows.Item(new Rect(0f, liAt * 24f, lOContent.width, 24f), mOBrowser.GetDisplayName(lsEntry)))
                lsGoTo = lsEntry;
        }

        mOPassRows.EndScroll();

        if (lsGoTo != null)
            fBrowse(lsGoTo);

        UWRowInfoEnum leStatus = mOBrowser.StatusIsError ? UWRowInfoEnum.Error
            : (mOBrowser.CanUseCurrent ? UWRowInfoEnum.Accent : UWRowInfoEnum.Dim);

        mOPassRows.Info(new Rect(lfLeft, lODialog.yMax - 82f, lfInner, 22f),
            mbApplyPending ? UWText.T("setup.folder.preparing") : mOBrowser.Status, leStatus);

        float lfButtonTop = lODialog.yMax - 46f;
        string lsUse = UWText.T("setup.folder.use");
        float lfUseExtra = mOPassRows.FitWidth(lsUse, 180f) - 180f;

        mOPassRows.Enabled = mOBrowser.CanUseCurrent && !mbApplyPending;

        if (mOPassRows.Action(new Rect(lODialog.xMax - 200f - lfUseExtra, lfButtonTop, 180f + lfUseExtra, 30f), lsUse))
            mbApplyPending = true;

        mOPassRows.Enabled = true;

        string lsCancel = mbFirstRun ? UWText.T("setup.game.quit") : UWText.T("setup.folder.cancel");
        float lfCancelExtra = mOPassRows.FitWidth(lsCancel, 110f) - 110f;

        if (mOPassRows.Action(new Rect(lODialog.xMax - 320f - lfUseExtra - lfCancelExtra, lfButtonTop, 110f + lfCancelExtra, 30f), lsCancel))
        {
            if (mbFirstRun)
                fQuit();
            else
                meOpenDialog = DialogEnum.None;
        }
    }

    /// <summary>The folder dialog's path field, by name for Enter (IUWRows.EnterIn).</summary>
    private const string PathField = "PathField";

    /// <summary>The folders a search found, one list item each; a click browses there.</summary>
    private float fDrawFoundFolders(float pfLeft, float pfTop, float pfInner)
    {
        float lfTop = pfTop;

        foreach (string lsFound in mOBrowser.Found)
        {
            if (mOPassRows.Item(new Rect(pfLeft, lfTop, pfInner, 26f), UWText.F("setup.folder.found", lsFound)))
                fBrowse(lsFound);

            lfTop += 28f;
        }

        return lfTop;
    }

    /// <summary>A button per drive, so another drive is one click away (per user, 2026-09-17). On the
    /// kit "Drives:" as wide as its text and the buttons after it (cleanup 8b.2: the pseudo-language
    /// wrapped it onto the found folder above); the buttons are sized by their labels as before.</summary>
    private float fDrawDrives(float pfLeft, float pfTop, float pfInner)
    {
        float lfTop = pfTop;
        string lsDrives = UWText.T("setup.folder.drives");
        float lfShift = mOPassRows.SizesByText ? UWRowSizing.LabelShift(mOPassRows.TextWidth(lsDrives, UWRowInfoEnum.Dim), 64f) : 0f;

        mOPassRows.Info(new Rect(pfLeft, lfTop, 60f + lfShift, 26f), lsDrives, UWRowInfoEnum.Dim);

        float lfDriveLeft = pfLeft + 64f + lfShift;

        foreach (string lsDrive in mODrives)
        {
            // The label: a Windows letter, or on Linux "/", "Home" and the mount's name - the
            // button as wide as its label needs (UWGameFolderBrowser.GetDriveLabel).
            string lsLabel = UWGameFolderBrowser.GetDriveLabel(lsDrive);
            float lfButtonWidth = Mathf.Max(44f, 16f + (lsLabel.Length * 9f));

            if (lfDriveLeft + lfButtonWidth > pfLeft + pfInner)
                break;

            if (mOPassRows.Action(new Rect(lfDriveLeft, lfTop, lfButtonWidth, 26f), lsLabel))
                fBrowse(lsDrive);

            lfDriveLeft += lfButtonWidth + 6f;
        }

        lfTop += 32f;

        return lfTop;
    }

    /// <summary>The path: typed or pasted, Enter goes there; Up beside it.</summary>
    private float fDrawPathRow(float pfLeft, float pfTop, float pfInner)
    {
        float lfTop = pfTop;
        string lsUp = UWText.T("setup.folder.up");
        float lfUpExtra = mOPassRows.FitWidth(lsUp, 50f) - 50f;

        // Up as wide as its text on the kit, the field after it (cleanup 8b.2).
        if (mOPassRows.Action(new Rect(pfLeft, lfTop, 50f + lfUpExtra, 26f), lsUp))
        {
            mOBrowser.Up();
            fAfterBrowse();
        }

        msTypedPath = mOPassRows.TextField(new Rect(pfLeft + 56f + lfUpExtra, lfTop, pfInner - 56f - lfUpExtra, 26f), PathField, msTypedPath ?? string.Empty);

        if (mOPassRows.EnterIn(PathField))
            fBrowse(msTypedPath);

        lfTop += 32f;

        return lfTop;
    }

    private static void fQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
