using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// The menu bar at the top edge and its dialogs.
    ///
    /// FIRST RUN: when no game data is found, the game does not stay on a black screen. It shows
    /// this bar over a plain background and opens the game folder dialog; once a folder with a
    /// usable game.gog is chosen, it is remembered (UWUserSettings) and the scene starts again,
    /// now with the company logos and the real main menu.
    ///
    /// THE LOOK is deliberately plain and modern: on the first run there is no game data, so neither
    /// the original's pictures nor its fonts exist. It is drawn on the uGUI kit (UWKitRows), because the
    /// scene has no EventSystem on purpose (see UWItemDrag) and the kit brings its own text field and
    /// scroll list.
    ///
    /// OVER THE MAIN MENU: the same bar folds out when the mouse reaches the top edge, with
    /// the game folder and the detail levels; the Remastered effects (UWEffectsScreen) are a window of the
    /// bar. Meanwhile UWMainMenu ignores the mouse (UWOpenScreens.MenuBarTakesInput).
    /// </summary>
    public partial class UWSetupMenu : UWSceneBehaviour
    {
        private const float BarHeight = 30f;

        /// <summary>The bar as it stands: one row of BarHeight, more where its items wrap (DrawBar).</summary>
        private float _barBottom = BarHeight;

        /// <summary>Where this pass's items end, for _barBottom in the next.</summary>
        private float _barEnd;

        /// <summary>The row the next item stands on.</summary>
        private float _barRowTop;

        /// <summary>
        /// THE BAR'S DIALOGS IN ONE STATE: one dialog at a time, so one value instead of a flag per dialog.
        /// Opening one closes the one before.
        ///
        /// GAME AND GRAPHICS ARE WINDOWS TOO: they open, close and step like the other items' dialogs,
        /// one at a time, and do not lie over an open dialog.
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

            /// <summary>How the game plays: the original's switches and the aids.</summary>
            Gameplay,

            /// <summary>How the interface looks and behaves: texts, the modern pointer, the windows.</summary>
            Interface,

            /// <summary>The mods in the folder Mods, their load order and switches (UWSetupMenu.Mods.cs).</summary>
            Mods,

            /// <summary>The Remastered effects (UWEffectsScreen): a window of the bar.</summary>
            RemasteredEffects
        }

        /// <summary>From this height at the top of the screen (reference units) the bar folds out
        /// over the main menu.</summary>
        private const float RevealZone = 6f;

        /// <summary>The bar's Remastered effects window is up.</summary>
        public bool IsEffectsWindowOpen => _openDialog == DialogEnum.RemasteredEffects;

        /// <summary>
        /// THE BAR AND ITS WINDOWS ON THE KIT: the bar, with the first-run screen's ground and title, and
        /// every window (Game, Motion, Graphics, Display, Sound, Controls, Colours, Palette effects, the
        /// folder dialog and the first-run screen) are drawn on the uGUI kit (UWKitRows) in LateUpdate,
        /// fed by the same page tables through a page drawer of their own. The bar has no OnGUI.
        ///
        /// THE ARROW KEYS STEER THE BAR AND ITS DIALOGS (a fallback for when the mouse cannot click
        /// them, as on Linux in a downscaled fullscreen; the kit's UWKitKeyNav). F10 over the main menu or an
        /// in-game menu shows the bar with the focus on its first item; the arrows step, Enter or Space presses,
        /// Escape or F10 again leaves.
        /// </summary>
        private UWKitRows _kitRows;

        private UWSetupPageDrawer _kitPages;

        /// <summary>
        /// THE DRAWER THE WINDOWS DRAW THROUGH: every window of the bar, its page and the rows it draws
        /// itself (the key lists, the flask preview, the folder's list and path, the view angle), draws
        /// through these two, the kit's (_kitRows, _kitPages), set in Awake.
        /// </summary>
        private IUWRows _passRows;

        private UWSetupPageDrawer _passPages;

        /// <summary>The bar's keyboard navigation is on, asked now.</summary>
        public bool IsKeyNavOn => _kitRows != null && KeyNavIsActive;

        /// <summary>
        /// THE BAR IN THE GAME: while the modern scheme's game menu (Escape) or the classic options panel
        /// is open, the bar stays folded out over it, with everything it offers. Outside those it shows
        /// only over the main menu, and is folded out by the mouse at the top.
        /// </summary>
        private bool InGameMenuOpen()
        {
            UWModernHud modern = Modern.Hud;

            if (modern != null && modern.Menu.ShowsMenuPage)
                return true;

            // The second game's options panel: the bar shows over it, as over the first game's menus,
            // whose parts sit idle there.
            if (Scene.Game.IsSecondGameWorld)
                return Uw2.IsOptionsOpen;

            UWGameUI gameUi = Scene.GameUi;

            return gameUi != null && gameUi.Classic.IsOptionsOpen;
        }

        private DataImport _data;

        /// <summary>The Remastered effects window (the one, the bar's, whoever opens it).</summary>
        private UWEffectsScreen _effects;

        private bool _barShown;

        private bool _firstRun;

        private DialogEnum _openDialog = DialogEnum.None;

        private readonly UWGameFolderBrowser _browser = new UWGameFolderBrowser();

        private List<string> _drives = new List<string>();

        private string _typedPath = string.Empty;

        private Vector2 _scroll;

        private bool _applyPending;

        /// <summary>The bar over the real main menu (phase 2): hidden until the mouse reaches the top
        /// edge, with the game folder and the graphics detail. Called by UWMainMenu whenever its
        /// buttons show; creates the bar once per scene. (The main menu's frame it took
        /// was the effects screen's.)</summary>
        public static void EnsureForMainMenu(DataImport data, UWSceneObjects scene)
        {
            if (scene.Screens.MenuBar != null)
                return;

            GameObject menuObject = new GameObject("Menu Bar");
            UWSetupMenu bar = scene.Add<UWSetupMenu>(menuObject);

            bar._data = data;
            scene.Screens.MenuBar = bar;
        }

        /// <summary>
        /// THE BAR EXISTS IN THE GAME TOO. Loading a save or starting a character reloads the scene, which
        /// destroys the "Menu Bar" object made for the main menu, so the scene's start asks for it when a
        /// world comes up.
        /// </summary>
        public static void EnsureInGame(DataImport data, UWSceneObjects scene)
        {
            EnsureForMainMenu(data, scene);
        }

        protected override void Entered()
        {
            _effects = new UWEffectsScreen(this, Settings);
            _kitRows = new UWKitRows(Scene, transform, UWUiSorting.KitWindows, UWPointerLayer.SetupBar);
            // The bar's one text field is the folder path: any character a path may hold.
            _kitRows.TypesAnyText = true;
            _kitPages = new UWSetupPageDrawer(_kitRows, Settings);
            _passRows = _kitRows;
            _passPages = _kitPages;
            BuildPages();
            _pagesLanguage = UWText.LanguageVersion;
            JoinInput(UWInputLayer.SetupEffects, () => IsEffectsWindowOpen);
            JoinInput(UWInputLayer.SetupKeyNav, () => IsKeyNavOn);
            JoinInput(UWInputLayer.SetupWindow, () => Scene.Screens.MenuBarHasPanel);
            JoinInput(UWInputLayer.SetupBar, () => Scene.Screens.MenuBarTakesInput);
            JoinPointer(UWPointerLayer.SetupBar, Covers);
        }

        /// <summary>The language the pages were built in (UWText.LanguageVersion).</summary>
        private int _pagesLanguage;

        private void OnDestroy()
        {
            Settings.FlushPending();

            if (Scene.Screens.MenuBar == this || _firstRun)
            {
                if (Scene.Screens.MenuBar == this)
                    Scene.Screens.MenuBar = null;

                Scene.Screens.MenuBarTakesInput = false;
                Scene.Screens.MenuBarHasPanel = false;
            }

            // The effects window's values are saved when it closes - with the scene too.
            _effects.Close();

            ClearFlaskPreview();

            if (_kitRows != null)
                _kitRows.Dispose();
        }

        /// <summary>The first-run screen: no game data found.</summary>
        public static void ShowFirstRun(UWSceneObjects scene)
        {
            GameObject menuObject = new GameObject("Setup Menu");
            UWSetupMenu menu = scene.Add<UWSetupMenu>(menuObject);

            menu._firstRun = true;
            menu.OpenFolderDialog(false);
        }

        private void Update()
        {
            if (_firstRun)
            {
                // The pointer shows, out of any look mode (UWPointer writes the Cursor only on a change;
                // no game runs, so the system pointer is free).
                Input.Pointer.IsShown = true;
                Input.Pointer.IsLookLocked = false;

                // The folder dialog is a panel too: Tab must not open the help over it.
                Scene.Screens.MenuBarTakesInput = true;
                Scene.Screens.MenuBarHasPanel = true;
            }
            else
            {
                UpdateOverMainMenu();
            }

            if (!_applyPending)
                return;

            // One frame after the click, so "Preparing the game data..." is on screen while the
            // image is extracted.
            _applyPending = false;
            ApplyFolder();
        }

        // ------------------------------------------------- Over the main menu

        /// <summary>Shows or hides the bar by the mouse, closes the effects window by the back keys, and
        /// tells the main menu whether it may use the mouse.</summary>
        private void UpdateOverMainMenu()
        {
            bool inGameMenu = InGameMenuOpen();

            if (!Scene.Screens.MainMenuTakesBar && !inGameMenu)
            {
                _barShown = false;
                _openDialog = DialogEnum.None;
                Scene.Screens.MenuBarTakesInput = false;
                Scene.Screens.MenuBarHasPanel = false;
                LeaveKeyNav();

                return;
            }

            // THE EFFECTS WINDOW TAKES THE BACK KEYS FIRST (UWInputLayer.SetupEffects): Escape, the pad's
            // B and Start close it, also over the game menu or the classic options, and its Escape is not the
            // keyboard navigation's ( the one effects window, the bar's).
            if (_openDialog == DialogEnum.RemasteredEffects && Scene.InputLayers.Takes(UWInputLayer.SetupEffects))
                _openDialog = DialogEnum.None;

            UnityEngine.InputSystem.Keyboard keyboard = Input.Keyboard;

            // In the second game's session F10 makes camp as in the first game's play; over its options panel it is the bar's.
            // The bar shows over that panel only, as in the first game.
            bool campKey = Scene.Game.IsSecondGameWorld && !Uw2.IsOptionsOpen && !KeyNavIsActive;

            if (keyboard != null && keyboard.f10Key.wasPressedThisFrame && !Input.IsShiftHeld && !campKey
                && !Input.Bindings.HoldsKeys)
            {
                if (KeyNavIsActive)
                    LeaveKeyNav();
                else
                {
                    _barShown = true;
                    _kitRows.KeyNav.Activate();
                }
            }
            else if (keyboard != null && KeyNavIsActive && Scene.InputLayers.Takes(UWInputLayer.SetupKeyNav))
                LeaveKeyNav();

            Scene.Screens.MenuBarKeyNavActive = KeyNavIsActive;

            // The pointer as the Input System reports it - right on Linux in a downscaled fullscreen
            // too, where IMGUI's was not.
            float scale = UWGuiTheme.Scale;
            float mouseY = Input.Pointer.HasMouse ? (Screen.height - Input.Pointer.Position.y) / scale : UWGuiTheme.ReferenceHeight;

            bool somethingOpen = _openDialog != DialogEnum.None;

            if (mouseY <= RevealZone || inGameMenu)
                _barShown = true;
            else if (!somethingOpen && mouseY > _barBottom)
                _barShown = false;

            if (KeyNavIsActive)
                _barShown = true;

            Scene.Screens.MenuBarTakesInput = somethingOpen || KeyNavIsActive || (_barShown && mouseY <= _barBottom);
            Scene.Screens.MenuBarHasPanel = somethingOpen;
        }

        /// <summary>What it covers: the bar itself while it is out, the whole screen under an open window.</summary>
        private bool Covers(Vector2 at)
        {
            return _openDialog != DialogEnum.None || (_barShown && (Screen.height - at.y) / UWGuiTheme.Scale <= _barBottom);
        }

        /// <summary>The bar's keyboard navigation is on.</summary>
        private bool KeyNavIsActive => _kitRows.KeyNav.IsActive;

        /// <summary>Leaves the keyboard navigation: the focus goes, the bar hides again unless the
        /// mouse holds it; an open dialog stays (Escape inside it is its own).</summary>
        private void LeaveKeyNav()
        {
            _kitRows.KeyNav.Reset();
            Scene.Screens.MenuBarKeyNavActive = false;
        }

        /// <summary>The Graphics window's "Effects...", the one button for every mode: the palette mode's
        /// dialog, or the effects window on the mode's Own, which it switches to (the shipped values become
        /// the viewer's own the first time, UWGraphicsDetail).</summary>
        private void OpenModeEffects()
        {
            if (Scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.Palette)
            {
                OpenPaletteEffectsDialog();
                return;
            }

            Scene.Graphics.SetEffects(UWGraphicsDetail.EffectsEnum.Own);
            ShowEffectsWindow();
        }

        /// <summary>The Game window as the bar's one open window, the bar shown over it - for the smoke run (issue 49: opening
        /// it searches no drive).</summary>
        internal void OpenGameWindow()
        {
            OpenDialog(DialogEnum.Game);
            _barShown = true;
        }

        /// <summary>Closes the bar's open window, whichever it is.</summary>
        internal void CloseWindow()
        {
            OpenDialog(DialogEnum.None);
        }

        /// <summary>The Game window is open and its page was built (drawn at least once).</summary>
        internal bool IsGameWindowShown => _openDialog == DialogEnum.Game && _gamePage != null;

        /// <summary>The effects window as the bar's one open window, the bar shown over it.</summary>
        public void ShowEffectsWindow()
        {
            OpenDialog(DialogEnum.RemasteredEffects);
            _effects.Open();
            _barShown = true;
        }

        /// <summary>The effects window saves when it is no longer the open window, whatever closed it: Done,
        /// the back keys, another window of the bar, the bar going with the in-game menus.</summary>
        private void CloseEffectsWhenGone()
        {
            if (_effects.IsOpen && _openDialog != DialogEnum.RemasteredEffects)
                _effects.Close();
        }

        /// <summary>The effects window (UWEffectsScreen.Draw) under the bar; Done closes it.</summary>
        private void DrawRemasteredEffects(float width)
        {
            if (_effects.Draw(_kitRows, _kitPages, width, _barBottom))
                _openDialog = DialogEnum.None;
        }

        // ------------------------------------------------- Colours

        private void OpenColoursDialog()
        {
            OpenDialog(DialogEnum.Colours);
        }

        /// <summary>Every dialog of the bar shut, so that the one opened next is the only one.</summary>
        private void CloseDialogs()
        {
            _openDialog = DialogEnum.None;
        }

        /// <summary>Opens the dialog as the only one.</summary>
        private void OpenDialog(DialogEnum dialog)
        {
            CloseDialogs();

            if (dialog == DialogEnum.Game)
                StartGameWindowWatch();

            OnOpening(dialog);
            _openDialog = dialog;
        }

        /// <summary>What a window works out once when it opens: the Game window
        /// its save line, the Sound window its devices and recordings, the Mods window its folder.</summary>
        private void OnOpening(DialogEnum dialog)
        {
            if (dialog == DialogEnum.Game)
                _installationAsked = false;
            else if (dialog == DialogEnum.Sound)
                LookAtSoundFiles();
            else if (dialog == DialogEnum.Mods)
                Scene.Mods.Rescan();
        }

        /// <summary>Back from another program (the file manager "Open folder" opened, the original saving in DOSBox): the open
        /// window's files looked at again, as when it opened - files put into its folder show without closing it.</summary>
        private void OnApplicationFocus(bool focus)
        {
            if (!focus)
                Settings.FlushPending();
            else if (_openDialog != DialogEnum.None)
                OnOpening(_openDialog);
        }

        private void OnApplicationQuit()
        {
            Settings.FlushPending();
        }

        /// <summary>A bar item's click: its dialog closes when it is open, else opens as the only one.
        /// </summary>
        private void ToggleDialog(DialogEnum dialog)
        {
            if (_openDialog == dialog)
                _openDialog = DialogEnum.None;
            else
                OpenDialog(dialog);
        }

        /// <summary>The colour rows: the label 140 wide, the slider from 150 over the row less 230, the
        /// value with two decimals in the last 70; no arrows. The limits are the dialog's own (0 to 1,
        /// 0.5 to 2): the settings table keeps none for the colour entries.</summary>
        private static readonly UWSliderColumns s_colourColumns = new UWSliderColumns(0f, 140f, 150f, 230f, 0f, 70f, 70f);

        /// <summary>
        /// The colour help: which deficiency to correct for, how
        /// strongly, plus brightness and contrast, and the hatched flask while poisoned. Everything
        /// takes effect at once: the palette table is rebuilt, the render pipeline follows the same
        /// matrix (see UWColourVision). The modes' texts are the settings table's (ColourMode).
        /// </summary>
        private void DrawColoursDialog(float width)
        {
            // On the kit as wide as its rows need - the four modes' texts in the pseudo-
            // language ran out of it - and as tall, the flask preview's 102 and a gap under the rows.
            Rect dialog = DialogOnScreen(width, MaxWidth(680f, _passPages.InnerNeeded(_coloursPage) + ScrollBarRoom), 150f, 420f, 110f);

            float left = dialog.x + 20f;

            // The modes, the strength, brightness and contrast, the hatch switch and its hint: the
            // page (BuildColoursPage); a change takes effect at once through UWColourVision.
            DrawPageScrolled(dialog, _coloursPage, 110f);

            // Bottom edge level with the Done button.
            DrawFlaskPreview(left, dialog.yMax - 16f - 20f - (33f * 2f));

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>
        /// The three flasks as they will look in the game: health, health
        /// while poisoned (hatched when that switch is on) and mana. They are built through the
        /// same path as the pictures in the game (UWScreenUi.BuildTexture), so they carry the
        /// current correction.
        /// </summary>
        private void DrawFlaskPreview(float left, float top)
        {
            bool isUw2 = Scene.Installation.Game.Game == UWGame.Uw2;

            // The second game's flasks are composed from its pictures (UWFlasksUw2), not from the first game's UWFlasks.
            if (_data == null || (isUw2 ? _data.GameData.Textures == null : _data.GameData.Flasks == null))
                return;

            bool hatch = Settings.MarkPoison;

            if (_flaskPreview == null || _previewVersion != UWColourVision.Version || _previewHatch != hatch)
            {
                ClearFlaskPreview();

                FilterMode filter = Scene.Tuning != null
                    ? Scene.Tuning.TextureFilterMode : FilterMode.Point;

                _flaskPreview = new Texture2D[3];

                if (isUw2)
                {
                    // THE SECOND GAME'S FLASKS: UWFlasks composes the first game's FLASKS.GR, so this uses the empty flask
                    // and its twelve slices as the game draws them (UWFlasksUw2).
                    _flaskPreview[0] = FlaskPreviewUw2(UWClassicLayoutUw2.Flasks.HealthFirst, false, filter);
                    _flaskPreview[1] = FlaskPreviewUw2(UWClassicLayoutUw2.Flasks.PoisonFirst, hatch, filter);
                    _flaskPreview[2] = FlaskPreviewUw2(UWClassicLayoutUw2.Flasks.ManaFirst, false, filter);
                }
                else
                {
                    // Index 3 is the panel stone around the flask - cut away, so it stands on the dark
                    // dialog.
                    _flaskPreview[0] = UWScreenUi.BuildTexture(_data.GameData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Red, 1f), filter, true, FlaskBackgroundIndex);
                    _flaskPreview[1] = UWScreenUi.BuildTexture(_data.GameData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Green, 1f, hatch), filter, true, FlaskBackgroundIndex);
                    _flaskPreview[2] = UWScreenUi.BuildTexture(_data.GameData.Flasks.GetFlask(UWFlasks.FlaskTypeEnum.Blue, 1f), filter, true, FlaskBackgroundIndex);
                }

                _previewVersion = UWColourVision.Version;
                _previewHatch = hatch;
            }

            string[] names = s_flaskNameIds;

            // On the kit the names as wide as the widest needs, the flasks as far apart (a
            // longer name wrapped below its line); 76 wide every 80 as laid out.
            float shift = 0f;

            if (_passRows.SizesByText)
            {
                foreach (string name in names)
                    shift = Mathf.Max(shift, UWRowSizing.LabelShift(_passRows.TextWidth(UWText.T(name), UWRowInfoEnum.Dim), 76f));
            }

            for (int at = 0; at < _flaskPreview.Length; at++)
            {
                Texture2D texture = _flaskPreview[at];

                if (texture == null)
                    continue;

                float flaskLeft = left + (at * (80f + shift));

                _passRows.Picture(new Rect(flaskLeft, top, texture.width * 2f, texture.height * 2f), texture);
                _passRows.Info(new Rect(flaskLeft, top + (texture.height * 2f) + 2f, 76f + shift, 22f), UWText.T(names[at]), UWRowInfoEnum.Dim);
            }
        }

        private static readonly string[] s_flaskNameIds = { "setup.colours.flask.health", "setup.colours.flask.poisoned", "setup.colours.flask.mana" };

        private void ClearFlaskPreview()
        {
            if (_flaskPreview == null)
                return;

            foreach (Texture2D texture in _flaskPreview)
            {
                if (texture != null)
                    Destroy(texture);
            }

            _flaskPreview = null;
        }

        /// <summary>The colour of the panel behind the flask pictures.</summary>
        private const int FlaskBackgroundIndex = 3;

        /// <summary>A full flask of the second game for the preview, standing free, through the colour help.</summary>
        private Texture2D FlaskPreviewUw2(int first, bool hatch, FilterMode filter)
        {
            UWTexture flask = UWFlasksUw2.Compose(_data.GameData.Textures, first, UWClassicLayoutUw2.Flasks.Levels, hatch);

            return flask != null
                ? UWTextureFactory.Upload(UWFlasksUw2.ToRgba(flask, UWColourVision.Filter), flask.Width, flask.Height, filter, TextureWrapMode.Clamp,
                    "UW2 flask preview " + first)
                : null;
        }

        private Texture2D[] _flaskPreview;

        private int _previewVersion = -1;

        private bool _previewHatch;

        private void SetColours(int mode, float strength, float brightness, float contrast)
        {
            Settings.ColourMode = mode;
            Settings.ColourStrength = strength;
            Settings.ColourBrightness = brightness;
            Settings.ColourContrast = contrast;
            Settings.Save();

            UWColourVision.Follow(Settings);
        }

        // ------------------------------------------------- Controls

        /// <summary>Which key is being waited for, or null (phase 3).</summary>
        private UWKeyBindings.Entry _listeningFor;

        private string _bindingNotice = string.Empty;

        private Vector2 _controlsScroll;

        private void OpenControlsDialog()
        {
            OpenDialog(DialogEnum.Controls);
            _listeningFor = null;
            _bindingNotice = string.Empty;
            _controlsNeeded = -1f;
        }

        /// <summary>Waits for the next key; Escape keeps the old one. A key already used elsewhere is
        /// accepted, with a note saying where it also sits.</summary>
        private void ListenFor(UWKeyBindings.Entry entry)
        {
            _listeningFor = entry;
            _bindingNotice = string.Empty;

            Input.Bindings.Listen(path =>
            {
                _listeningFor = null;

                if (path == null)
                    return;

                UWKeyBindings.Entry conflict = Input.Bindings.FindConflict(entry, path);

                Input.Bindings.Set(entry, path);

                _bindingNotice = conflict != null
                    ? UWText.F("setup.controls.conflict_key", Input.Names.Label(conflict))
                    : string.Empty;
            });
        }

        /// <summary>A right-click on a key's button leaves it empty, not while a
        /// key is awaited - then the right button is the key being bound.</summary>
        private void ClearBinding(UWKeyBindings.Entry entry)
        {
            if (_listeningFor != null)
                return;

            Input.Bindings.Clear(entry);
            _bindingNotice = string.Empty;
        }

        /// <summary>The Controls dialog's slider rows (the easy movement, the mouse's and the stick's look
        /// speed): the label 220 wide, the slider from 230 over the row less 400, the arrows 160 and the
        /// value 95 from the right edge.</summary>
        private static readonly UWSliderColumns s_controlColumns = new UWSliderColumns(0f, 220f, 230f, 400f, 160f, 95f, 95f);

        /// <summary>
        /// The inner width the Controls window needs: both tabs'
        /// pages and both lists of keys - each name beside its button, the button as wide as "Press a key
        /// or button..." - so the window keeps one width when the tab changes or a key is awaited.
        /// A list's names have its width less 20 (the scroll bar) less 180 (the button) on the
        /// keyboard tab, less 220 (the glyph too) on the gamepad tab.
        /// </summary>
        private float ControlsInnerNeeded()
        {
            IUWRows rows = _passRows;

            if (!rows.SizesByText)
                return 0f;

            // KEPT WHILE NOTHING IT HANGS ON CHANGES (GitHub issue 17: 0.9 ms a frame, every label measured
            // anew): the texts' language and the screen's size (the layout's scale follows it); the window's opening starts anew.
            int key = (UWText.LanguageVersion * 397) ^ (Screen.width * 31) ^ Screen.height;

            if (_controlsNeeded >= 0f && key == _controlsNeededKey)
                return _controlsNeeded;

            _controlsNeededKey = key;
            _controlsNeeded = MeasureControlsInner(rows);

            return _controlsNeeded;
        }

        private float _controlsNeeded = -1f;

        private int _controlsNeededKey;

        /// <summary>The measuring itself (ControlsInnerNeeded keeps it).</summary>
        private float MeasureControlsInner(IUWRows rows)
        {
            IUWRows activeRows = rows;
            float needed = Mathf.Max(_passPages.InnerNeeded(_controlsTabsPage),
                Mathf.Max(_passPages.InnerNeeded(_keyboardPage), _passPages.InnerNeeded(_gamepadPage)));
            float key = activeRows.FitWidth(UWText.T("setup.controls.press_key"), 160f) - 160f;
            float button = activeRows.FitWidth(UWText.T("setup.gamepad.press_button"), 160f) - 160f;

            foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
                needed = Mathf.Max(needed, activeRows.LabelWidth(Input.Names.Label(entry)) + 200f + key);

            foreach (UWKeyBindings.Entry entry in UWKeyBindings.DebugEntries)
                needed = Mathf.Max(needed, activeRows.LabelWidth(Input.Names.Label(entry)) + 200f + key);

            needed = Mathf.Max(needed, _passPages.InnerNeeded(_debugKeysPage));

            foreach (UWKeyBindings.Entry entry in UWKeyBindings.PadEntries)
                needed = Mathf.Max(needed, activeRows.LabelWidth(Input.Names.Label(entry)) + 240f + button);

            return needed;
        }

        /// <summary>
        /// THE CONTROLS WINDOW AS TALL AS THE SCREEN ALLOWS: from 8 under the bar to 8 above the screen's
        /// bottom edge, as the palette and the Remastered effects windows stand, so more of the keys can be
        /// bound at once. The layout is always 720 lines high (UWGuiTheme.ReferenceHeight), so a small window
        /// shows the same rows smaller.
        ///
        /// A TAB SCROLLS AS A WHOLE: its rows and its list of keys in one view under
        /// the two tabs, above the notice and the buttons, so a long language's hint cannot squeeze the list
        /// to nothing. The height of what scrolls is the last pass's.
        /// </summary>
        private float ControlsTop => _barBottom + 8f;

        private float ControlsHeight => UWGuiTheme.ReferenceHeight - 8f - ControlsTop;

        private float _keyboardContent;

        /// <summary>What a tab's view leaves on the right for the scroll bar.</summary>
        private const float TabScrollBar = 20f;

        private void DrawControlsDialog(float width)
        {
            Rect dialog = _passRows.Dialog(width, MaxWidth(680f, ControlsInnerNeeded() + TabScrollBar), ControlsTop, ControlsHeight);

            float left = dialog.x + 20f;
            float inner = dialog.width - 40f;
            float top = dialog.y + 16f;

            // The two tabs (BuildControlsTabsPage), then the tab's rows and its list of keys.
            top = _passPages.Draw(_controlsTabsPage, left, top, inner);

            if (_controlsGamepadTab)
            {
                DrawGamepadTab(dialog, left, inner, top);
                return;
            }

            Rect view = new Rect(left, top, inner, dialog.yMax - 90f - top);
            float viewWidth = view.width - TabScrollBar;

            _controlsScroll = _passRows.BeginScroll(view, _controlsScroll, new Rect(0f, 0f, viewWidth, Mathf.Max(view.height, _keyboardContent)));

            float rowTop = _passPages.Draw(_keyboardPage, 0f, 0f, viewWidth);

            // A label too long for its room takes more lines, the rows under it move down.
            foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
            {
                string key = KeyName(entry);
                float height = _passRows.RebindHeight(viewWidth, Input.Names.Label(entry), key, false, 28f);

                if (_passRows.Rebind(new Rect(0f, rowTop, viewWidth, height), Input.Names.Label(entry), key, null, false, out bool clear)
                    && _listeningFor == null)
                    ListenFor(entry);
                else if (clear)
                    ClearBinding(entry);

                rowTop += height;
            }

            // THE DEBUG KEYS: their section under the keys - the switch, then their
            // keys, greyed and not to be changed while it is off.
            rowTop = _passPages.Draw(_debugKeysPage, 0f, rowTop, viewWidth);

            bool debugKeys = Settings.DebugKeys;

            _passRows.Enabled = debugKeys;

            foreach (UWKeyBindings.Entry entry in UWKeyBindings.DebugEntries)
            {
                string key = KeyName(entry);
                float height = _passRows.RebindHeight(viewWidth, Input.Names.Label(entry), key, false, 28f);

                if (_passRows.Rebind(new Rect(0f, rowTop, viewWidth, height), Input.Names.Label(entry), key, null, false, out bool clear)
                    && debugKeys && _listeningFor == null)
                    ListenFor(entry);
                else if (clear && debugKeys)
                    ClearBinding(entry);

                rowTop += height;
            }

            _passRows.Enabled = true;

            // Switched on, the debug keys on keys used above were left empty: the notice names them.
            string cleared = Input.Bindings.TakeClearedNotice();

            if (cleared != null)
                _bindingNotice = UWText.F("setup.controls.debug_cleared", cleared);

            _keyboardContent = rowTop;
            _passRows.EndScroll();

            _passRows.Info(new Rect(left, dialog.yMax - 82f, inner, 22f), _bindingNotice, UWRowInfoEnum.Dim);

            float buttonTop = dialog.yMax - 46f;

            _passRows.Enabled = Input.Bindings.HasChanges;

            string resetLabel = UWText.T("setup.controls.back_to_default");

            if (_passRows.Action(new Rect(left, buttonTop, _passRows.FitWidth(resetLabel, 180f), 30f), resetLabel))
            {
                Input.Bindings.ResetAll();
                _bindingNotice = string.Empty;
            }

            _passRows.Enabled = true;

            if (_passRows.Done(dialog))
            {
                _openDialog = DialogEnum.None;
                _listeningFor = null;
            }
        }

        private string KeyName(UWKeyBindings.Entry entry)
        {
            return _listeningFor == entry ? UWText.T("setup.controls.press_key") : Input.Names.Name(entry);
        }

        // ------------------------------------------------- Folder dialog

        /// <summary>The dialog chooses the second game's own folder, not the installation's.</summary>
        private bool _folderOfSecondGame;

        /// <summary>The most installations the folder dialog lists above the drives, so its folder list keeps room.</summary>
        private const int MaxFoundFolders = 5;

        private void OpenFolderDialog(bool isUw2)
        {
            OpenDialog(DialogEnum.Folder);

            _folderOfSecondGame = isUw2;
            _drives = _browser.GetDrives();

            // THE GAME'S INSTALLATIONS, EACH ONCE: an installation can be found twice (by the registry and as the first
            // game's neighbour, as with D:\GOG Galaxy\Ultima Underworld 2), and the list must not run into the drives.
            // As the Game window lists them (UWInstallations), the first game's for the game folder, the second's for its own.
            // Opened on request (the first-run screen, "Other folder..."), so it may search; the game's own folders only.
            IUWGameProfile game = isUw2 ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1;
            List<string> found = UWDataImport.Install.UWInstallations.Find(game, InstallationFolders(game, isUw2)).ConvertAll(at => at.Folder);

            if (found.Count > MaxFoundFolders)
                found.RemoveRange(MaxFoundFolders, found.Count - MaxFoundFolders);

            _browser.Open(found, isUw2 ? Settings.GogInstallPathUw2 : Settings.GogInstallPath);
            AfterBrowse();
        }

        private void Browse(string path)
        {
            _browser.Browse(path);
            AfterBrowse();
        }

        private void AfterBrowse()
        {
            _typedPath = _browser.CurrentPath;
            _scroll = Vector2.zero;
        }

        /// <summary>Remembers the folder and checks that the data really comes out of it; then the
        /// scene starts again with the real launch.</summary>
        private void ApplyFolder()
        {
            if (_folderOfSecondGame)
            {
                string image = UWDataImport.Install.UWGogInstall.FindImage(_browser.CurrentPath);

                if (image == null || !UWDataImport.Install.UWGogInstall.HasGame(image, UWGameProfiles.Uw2))
                {
                    _browser.SetStatus(UWText.T("setup.folder.no_data"), true);

                    return;
                }

                Settings.GogInstallPathUw2 = _browser.CurrentPath;
                RestartWithNewFolder();

                return;
            }

            Settings.GogInstallPath = _browser.CurrentPath;

            string data = Scene.Installation.DataPath;

            if (data == null)
            {
                _browser.SetStatus(Scene.Installation.LastError ?? UWText.T("setup.folder.no_data"), true);

                return;
            }

            RestartWithNewFolder();
        }

        // ------------------------------------------------- Drawing

        /// <summary>The bar is on the screen: over the main menu only while it shows its buttons or the
        /// save list, over the in-game menus, and only when folded out - over the effects window too.
        /// Always on the first-run screen.</summary>
        private bool BarDrawn()
        {
            return _firstRun || (_barShown && (Scene.Screens.MainMenuTakesBar || InGameMenuOpen()));
        }

        /// <summary>
        /// THE KIT'S FRAME: after Update decided what shows, the bar (on the
        /// first-run screen with its ground and title) and the open window are drawn on the kit, and
        /// the kit's navigation counts their entries in that order. The arrow keys leave the
        /// debug tools' tab alone while a field of it is being typed in (UWSceneObjects.IsDebugToolsOpen).
        /// </summary>
        private void LateUpdate()
        {
            // A slider's drag written once its button is up (UWUserSettings.SaveWhenSettled).
            if (Settings.HasPendingSave && !Input.Pointer.LeftHeld)
                Settings.FlushPending();

            // A language switched while the game runs (the Language row): the pages
            // take their row texts and choices when they are built, so they are built anew.
            if (_pagesLanguage != UWText.LanguageVersion)
            {
                _pagesLanguage = UWText.LanguageVersion;
                BuildPages();
            }

            CloseEffectsWhenGone();

            bool shown = BarDrawn();

            // The arrow keys only after F10 (or in the first-run screen, which has nothing else).
            _kitRows.Begin(shown, _kitRows.KeyNav.IsActive || _firstRun, _firstRun,
                Scene.IsDebugToolsOpen || Input.Bindings.HoldsKeys);

            if (!shown)
                return;

            float width = _kitRows.Width;

            if (_firstRun)
                DrawFirstRunGround(_kitRows, width);

            DrawBar(_kitRows, width);
            DrawOpenDialog(width);

            _kitRows.End();
        }

        /// <summary>The open window, through the windows' drawer.</summary>
        private void DrawOpenDialog(float width)
        {
            switch (_openDialog)
            {
                case DialogEnum.Folder: DrawFolderDialog(width); break;
                case DialogEnum.Controls: DrawControlsDialog(width); break;
                case DialogEnum.Colours: DrawColoursDialog(width); break;
                case DialogEnum.Sound: DrawSoundDialog(width); break;
                case DialogEnum.Motion: DrawMotionDialog(width); break;
                case DialogEnum.Display: DrawDisplayDialog(width); break;
                case DialogEnum.PaletteEffects: DrawPaletteEffectsDialog(width); break;
                case DialogEnum.Game: DrawGameDialog(width); break;
                case DialogEnum.Gameplay: DrawGameplayDialog(width); break;
                case DialogEnum.Interface: DrawInterfaceDialog(width); break;
                case DialogEnum.Mods: DrawModsDialog(width); break;
                case DialogEnum.Graphics: DrawGraphicsDialog(width); break;
                case DialogEnum.RemasteredEffects: DrawRemasteredEffects(width); break;
            }
        }

        // ------------------------------------------------- A window sized by its rows on the kit

        /// <summary>The window whose rows ended at _contentHeight below its top in its last pass.</summary>
        private DialogEnum _contentOf = DialogEnum.None;

        private float _contentHeight;

        /// <summary>
        /// THE WINDOWS GROW WITH THEIR TEXT ON THE KIT (the pseudo-language must not clip): a window is as
        /// wide as laid out (maxWidth), or wider by what its rows need (innerNeeded,
        /// UWSetupPageDrawer.InnerNeeded; the 20 margins on both sides added) where the screen allows.
        /// English needs nothing more.
        /// </summary>
        private static float MaxWidth(float maxWidth, float innerNeeded)
        {
            return Mathf.Max(maxWidth, innerNeeded + 40f);
        }

        /// <summary>A window's height: as laid out, or on the kit down to where its rows ended in its last
        /// pass and below under them (what hangs from its bottom edge: Done, the flask preview) - the
        /// pseudo-language's longer hints pushed Sound's MT-32 line onto Done. One pass late, as the rows
        /// are measured while they are drawn.</summary>
        private float Height(float height, float below)
        {
            if (!_passRows.SizesByText || _contentOf != _openDialog)
                return height;

            return Mathf.Max(height, _contentHeight + below);
        }

        /// <summary>What a window keeps free above the screen's bottom edge and under the bar.</summary>
        private const float ScreenMargin = 8f;

        /// <summary>What a scrolled page's rows give up on the right for the scroll bar, as the Motion window's.</summary>
        private const float ScrollBarRoom = 16f;

        /// <summary>
        /// A WINDOW STAYS ON THE SCREEN (also with a translation's long texts, so its buttons stay reachable): Height's height,
        /// the top moved up as far as the bar so that it fits, and past that the window ends at the screen's bottom edge
        /// and its rows scroll (DrawPageScrolled). The layout's 720 lines are the same at any resolution.
        ///
        /// A TALL WINDOW STANDS IN THE MIDDLE: the top is top or, where the window centred between the bar and
        /// the bottom edge would stand higher, that centre - so a window grows from top without a jump and ends with
        /// equal room above and below, and does not sit on the bottom edge with twice the room above it.
        /// </summary>
        private Rect DialogOnScreen(float width, float maxWidth, float top, float height, float below)
        {
            float bottom = UWGuiTheme.ReferenceHeight - ScreenMargin;
            float wanted = Height(height, below);
            float highest = _barBottom + ScreenMargin;
            float centred = highest + ((bottom - highest - wanted) * 0.5f);
            float placedTop = Mathf.Max(highest, Mathf.Min(top, centred));

            return _passRows.Dialog(width, maxWidth, placedTop, Mathf.Min(wanted, bottom - placedTop));
        }

        private Vector2 _pageScroll;

        /// <summary>A window's page in a scroll view over all but its last below, which stays for Done and what
        /// hangs from the bottom edge; the bar shows only when the rows need it. Their end is kept for Height.</summary>
        private void DrawPageScrolled(Rect dialog, UWSetupPage page, float below)
        {
            if (_contentOf != _openDialog)
                _pageScroll = Vector2.zero;

            Rect view = new Rect(dialog.x, dialog.y, dialog.width, dialog.height - below);
            float content = _contentOf == _openDialog ? _contentHeight : 0f;

            _pageScroll = _passRows.BeginScroll(view, _pageScroll, new Rect(0f, 0f, view.width - 20f, Mathf.Max(view.height, content)));

            float bottom = _passPages.Draw(page, 20f, 16f, dialog.width - 40f - ScrollBarRoom);

            _passRows.EndScroll();
            _contentOf = _openDialog;
            _contentHeight = bottom;
        }

        /// <summary>Where the open window's rows ended (bottom), for Height in its next pass.</summary>
        private void ContentEnds(Rect dialog, float bottom)
        {
            _contentOf = _openDialog;
            _contentHeight = bottom - dialog.y;
        }

        /// <summary>The first-run screen's ground and title, under the bar.</summary>
        private static void DrawFirstRunGround(IUWRows rows, float width)
        {
            rows.ScreenGround(new Rect(0f, 0f, width, UWGuiTheme.ReferenceHeight));

            rows.BigTitle(new Rect(0f, 150f, width, 50f), "Underworld Revisited");
        }

        /// <summary>
        /// The bar's items left to right from 8: Game 70 wide, the others 90 each - as wide as
        /// their text needs where that is more (IUWRows.FitWidth), each following the one before.
        /// WHAT NO LONGER FITS WRAPS to a row of its own (at 1024 x 768 a long pseudo-language
        /// would push Controls and what follows off the screen), so every item stays reachable; the bar and
        /// what stands under it follow one pass late, as a window's height does (Height).
        /// </summary>
        private void DrawBar(IUWRows rows, float width)
        {
            rows.Bar(new Rect(0f, 0f, width, _barBottom));

            _barRowTop = 0f;
            DrawBarItems(rows, width);
            _barBottom = _barRowTop + BarHeight;
        }

        private void DrawBarItems(IUWRows rows, float width)
        {
            string gameLabel = UWText.T("setup.bar.game");
            Rect game = new Rect(8f, 0f, rows.FitWidth(gameLabel, 70f), BarHeight);

            if (rows.BarItem(game, gameLabel, _openDialog == DialogEnum.Game))
                ToggleDialog(DialogEnum.Game);

            // Graphics needs the game data - not on the first-run screen. Controls do not, but there
            // is nothing to play yet either.
            // The second game's main menu has the whole bar too: it loads that game's data.
            if (_firstRun || Scene.Screens.IsMainMenuPictureOnly)
                return;

            float left = game.xMax;

            // HOW THE GAME PLAYS beside Game: the Game window would grow long, and the bug fixes,
            // the exploits and the aids belong together.
            if (BarItem(rows, width, ref left, "setup.bar.gameplay", _openDialog == DialogEnum.Gameplay))
                ToggleDialog(DialogEnum.Gameplay);

            // The second game's session has the whole bar: motion, display, the key bindings, sound and colours are
            // settings of the port, not of the first game's play.

            // THE MOTION SECOND, right after Game, as a very important setting: the player's motion and the
            // picture of it, with the explanations.
            if (BarItem(rows, width, ref left, "setup.bar.motion", _openDialog == DialogEnum.Motion))
                ToggleDialog(DialogEnum.Motion);

            if (BarItem(rows, width, ref left, "setup.bar.graphics", _openDialog == DialogEnum.Graphics))
                ToggleDialog(DialogEnum.Graphics);

            // Beside Graphics: window or fullscreen and the resolution.
            if (BarItem(rows, width, ref left, "setup.bar.display", _openDialog == DialogEnum.Display))
                ToggleDialog(DialogEnum.Display);

            // Closed from the bar, a key being waited for stays awaited (as before; Done drops it).
            if (BarItem(rows, width, ref left, "setup.bar.controls", _openDialog == DialogEnum.Controls))
            {
                if (_openDialog == DialogEnum.Controls)
                    _openDialog = DialogEnum.None;
                else
                    OpenControlsDialog();
            }

            // THE INTERFACE beside the controls.
            if (BarItem(rows, width, ref left, "setup.bar.interface", _openDialog == DialogEnum.Interface))
                ToggleDialog(DialogEnum.Interface);

            if (BarItem(rows, width, ref left, "setup.bar.sound", _openDialog == DialogEnum.Sound))
                ToggleDialog(DialogEnum.Sound);

            if (BarItem(rows, width, ref left, "setup.bar.colours", _openDialog == DialogEnum.Colours))
                ToggleDialog(DialogEnum.Colours);

            // THE MODS last: a window of their own, not a line of the Game window.
            if (BarItem(rows, width, ref left, "setup.bar.mods", _openDialog == DialogEnum.Mods))
                ToggleDialog(DialogEnum.Mods);

            DrawSchemeSwitch(rows, width, left);
        }

        /// <summary>
        /// THE SCHEME SWITCH AT THE BAR'S RIGHT END: the two schemes side by side, each with a small picture, the one
        /// in force lit. A click is Shift+F2 (ChooseScheme: at once in the game, kept over the main menu); it replaces
        /// the Game window's row and, being an item of the bar, the keyboard and the pad reach it as the others. The
        /// left end stays Game, where programs keep their File menu. Where the items leave no room it goes to the
        /// right end of a row of its own.
        /// </summary>
        private void DrawSchemeSwitch(IUWRows rows, float width, float left)
        {
            string originalLabel = UWText.T("setting.ControlScheme.choice.original");
            string modernLabel = UWText.T("setting.ControlScheme.choice.modern");
            float originalWidth = rows.BarChoiceWidth(originalLabel);
            float modernWidth = rows.BarChoiceWidth(modernLabel);
            float right = width - 8f;

            if (right - originalWidth - modernWidth < left + 16f)
                _barRowTop += BarHeight;

            int scheme = SchemeIndex();
            Rect modern = new Rect(right - modernWidth, _barRowTop, modernWidth, BarHeight);
            Rect original = new Rect(modern.x - originalWidth, _barRowTop, originalWidth, BarHeight);

            if (rows.BarChoice(original, originalLabel, scheme == (int)UWControlScheme.SchemeEnum.Original, UWBarPictureEnum.ClassicScreen))
                ChooseScheme((int)UWControlScheme.SchemeEnum.Original);

            if (rows.BarChoice(modern, modernLabel, scheme == (int)UWControlScheme.SchemeEnum.Modern, UWBarPictureEnum.ModernScreen))
                ChooseScheme((int)UWControlScheme.SchemeEnum.Modern);
        }

        /// <summary>One of the bar's items after Game, at left, 90 wide (more for a longer text on
        /// the kit), on the next row where it would run past width; left moves to its right edge.</summary>
        private bool BarItem(IUWRows rows, float width, ref float left, string textId, bool open)
        {
            string text = UWText.T(textId);
            float itemWidth = rows.FitWidth(text, 90f);

            if (left + itemWidth > width && left > 8f)
            {
                left = 8f;
                _barRowTop += BarHeight;
            }

            Rect rect = new Rect(left, _barRowTop, itemWidth, BarHeight);

            left = rect.xMax;

            return rows.BarItem(rect, text, open);
        }

        // ------------------------------------------------- Motion

        /// <summary>
        /// THE MOTION DIALOG. The player's motion is UW.EXE's own code in its
        /// units (UWPlayerMotion on UWMotionCore); these rows choose how often it runs and how the
        /// picture follows it, and say what each choice does - above all that in the Original mode
        /// more frames a second do NOT move faster but a little slower, because every call rounds
        /// down. The head bob and the weapon's jitter are here too.
        /// Everything is read every frame and takes effect at once.
        /// </summary>
        private Vector2 _motionScroll;

        /// <summary>The motion dialog's content height of the last frame, for its scroll view.</summary>
        private float _motionContentHeight;

        /// <summary>The motion rows, measured from 8 left of the text and 16 wider:
        /// the label at 8, 100 wide, the choices from 108 over
        /// the panel less 116 (MotionChoice: the two-way rows, the modes, the ramp and fps rows).</summary>
        private static readonly UWChoiceColumns s_motionChoiceColumns = new UWChoiceColumns(8f, 100f, 108f, 116f);

        /// <summary>The strength row under a Smooth mode: the label at 8, 100 wide, the slider from 108
        /// over the panel less 170, the value in the last 56; no arrows.</summary>
        private static readonly UWSliderColumns s_strengthColumns = new UWSliderColumns(8f, 100f, 108f, 170f, 0f, 56f, 56f);

        private void DrawMotionDialog(float width)
        {
            // On the kit as wide as its rows need; they stand 56 short of its width.
            Rect dialog = _passRows.Dialog(width, MaxWidth(680f, _passPages.InnerNeeded(_motionPage) + 16f), 30f, 680f);

            // THE CONTENT SCROLLS above the Done button: with the head bob, the weapon and the swimming row all on
            // Smooth and their sliders it does not fit the dialog. Coordinates inside are the view's own; the scroll bar shows
            // only when it is needed.
            Rect view = new Rect(dialog.x, dialog.y, dialog.width, dialog.height - 56f);

            _motionScroll = _passRows.BeginScroll(view, _motionScroll,
                new Rect(0f, 0f, view.width - 20f, Mathf.Max(view.height, _motionContentHeight)));

            // The rows (BuildMotionPage) in the view's own coordinates, 20 from its left edge.
            float top = _passPages.Draw(_motionPage, 20f, 16f, dialog.width - 56f);

            _motionContentHeight = top + 10f;

            _passRows.EndScroll();

            if (_passRows.Done(dialog))
            {
                _openDialog = DialogEnum.None;
            }
        }

        // ------------------------------------------------- Display

        private Vector2 _displayScroll;

        /// <summary>The mode row: the label 110 wide, the two modes over the rest.</summary>
        private static readonly UWChoiceColumns s_displayModeColumns = new UWChoiceColumns(0f, 110f, 110f, 110f);

        /// <summary>
        /// Window or borderless fullscreen and the resolution - see
        /// UWDisplayMode. A click switches at once; the choice is kept for the next start.
        /// As wide as its rows need, "Resolution" in the label column of "Mode"
        /// (UWSetupPage.ColumnLabels), the list beside it.
        /// </summary>
        private void DrawDisplayDialog(float width)
        {
            Rect dialog = _passRows.Dialog(width, MaxWidth(560f, _passPages.InnerNeeded(_displayPage)), 110f, 470f);

            float left = dialog.x + 20f;
            float inner = dialog.width - 40f;
            float top = dialog.y + 16f;

            // In the editor the saved choice, in the game what is on screen (Alt+Enter changes it too);
            // read once, before the rows (BuildDisplayPage), as the list below shows the same.
            _shownMode = Application.isEditor ? UWDisplayMode.SavedMode(Settings) : UWDisplayMode.CurrentMode;
            _shownSize = Application.isEditor ? UWDisplayMode.SavedResolution(Settings) : UWDisplayMode.CurrentResolution;

            UWDisplayMode.ModeEnum mode = _shownMode;
            Vector2Int size = _shownSize;

            top = _passPages.Draw(_displayPage, left, top, inner);

            float shift = _passPages.LabelShift(_displayPage);

            _passRows.Label(new Rect(left, top, 110f + shift, 28f), UWText.T("setup.display.resolution"));

            List<Vector2Int> sizes = UWDisplayMode.GetResolutions(mode);
            Vector2Int desktop = UWDisplayMode.Desktop;
            Rect list = new Rect(left + 110f + shift, top, inner - 110f - shift, dialog.yMax - 62f - top);

            _displayScroll = _passRows.BeginScroll(list, _displayScroll,
                new Rect(0f, 0f, list.width - 20f, sizes.Count * 28f));

            for (int at = 0; at < sizes.Count; at++)
            {
                Vector2Int entry = sizes[at];
                string text = entry.x + " x " + entry.y + (entry == desktop ? "   " + UWText.T("setup.display.desktop") : string.Empty);

                if (_passRows.Item(new Rect(0f, at * 28f, list.width - 20f, 28f), text, entry == size)
                    && entry != size)
                    UWDisplayMode.Apply(Settings, mode, entry);
            }

            _passRows.EndScroll();

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>The size to keep when the mode changes. A window as large as the desktop would
        /// hide its title bar under the task bar, so from fullscreen at the desktop's size a window
        /// starts at the largest offered size that leaves a margin.</summary>
        private static Vector2Int SizeForMode(UWDisplayMode.ModeEnum mode, Vector2Int size)
        {
            Vector2Int desktop = UWDisplayMode.Desktop;

            if (mode != UWDisplayMode.ModeEnum.Window || size != desktop)
                return size;

            foreach (Vector2Int entry in UWDisplayMode.GetResolutions(mode))
            {
                if (entry.x <= desktop.x * 0.85f && entry.y <= desktop.y * 0.85f)
                    return entry;
            }

            return size;
        }

        // ------------------------------------------------- Sound

        /// <summary>A volume row right of its switch: no label of its own, the slider over the row less
        /// 170, the arrows 160 and the value 95 from its right edge.</summary>
        private static readonly UWSliderColumns s_volumeColumns = new UWSliderColumns(0f, 0f, 0f, 170f, 160f, 95f, 95f);

        /// <summary>
        /// Music and sound. THE ORIGINAL HAS ONLY ON AND OFF, in the
        /// options panel of the button bar - an AdLib card was set up outside the game, so there
        /// was nothing else to offer. THE VOLUMES ARE OURS. The two switches are the same ones as
        /// in the game, both go through UWSoundOptions, so the panel in the game and this dialog
        /// always show the same thing and it survives a restart.
        ///
        /// THE DETAIL LEVELS of the original's panel are deliberately not repeated here: ours mean
        /// something else and sit under Graphics.
        ///
        /// It is as wide and as tall as its rows need (a pseudo-language's hints must not push the MT-32 line onto Done).
        /// </summary>
        private void DrawSoundDialog(float width)
        {
            Rect dialog = DialogOnScreen(width, MaxWidth(680f, _passPages.InnerNeeded(_soundPage) + ScrollBarRoom), 150f, 450f, 54f);

            // The switches with their volumes, the music device, its hint and the MT-32 line, the
            // recordings' switch, its hint and their line (BuildSoundPage); each row advances past
            // itself (UWSetupRow.Advance), so the window grows with the rows.
            DrawPageScrolled(dialog, _soundPage, 54f);

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>The factor row under the resolution switch: no label, the slider from 32 over the
        /// panel less 94, the value in the last 56.</summary>
        private static readonly UWSliderColumns s_factorColumns = new UWSliderColumns(0f, 0f, 32f, 94f, 0f, 56f, 56f);

        private static readonly System.Func<float, string> s_factor = value => Mathf.RoundToInt(value) + "x";

        /// <summary>The view angle's row: the label at 8, 50 wide, the slider from 58 over the panel less
        /// 186, the value 122 from the right edge, 66 wide - "Orig." takes the last 56.</summary>
        private static readonly UWSliderColumns s_viewAngleColumns = new UWSliderColumns(8f, 50f, 58f, 186f, 0f, 122f, 66f);

        private static readonly System.Func<float, string> s_degrees = value => Mathf.RoundToInt(value) + "°";

        private static readonly System.Func<float, string> s_originalAngle = value => UWText.T("setup.graphics.view_original");

        /// <summary>The multiple of the original's resolution, 1x to 4x (UWWorldResolution.Factor), on
        /// a slider in whole steps. While 4x is locked the slider ends at 3x and a line says why. The
        /// limits are UWWorldResolution's: the settings table keeps none for the factor.
        /// </summary>
        private void WorldResolutionFactorRow(Rect panel, float top, bool maxLocked)
        {
            int max = maxLocked ? UWWorldResolution.MaxFactor - 1 : UWWorldResolution.MaxFactor;
            int shown = Mathf.Min(UWWorldResolution.Factor(Settings), max);

            // No label of its own: under the switch it is clear what it sets.
            float sliderValue = _passRows.Slider(new Rect(panel.x, top, panel.width, 26f), s_factorColumns, null,
                shown, 1f, max, 1f, true, s_factor);

            int wanted = Mathf.RoundToInt(sliderValue);

            if (wanted != shown)
                UWWorldResolution.ChooseFactor(Settings, wanted);

            if (maxLocked)
                _passRows.Label(new Rect(panel.x + 8f, top + 30f, panel.width - 16f, 26f), "  " + UWText.T("setup.graphics.factor_locked"));
        }

        /// <summary>
        /// THE VIEW ANGLE (UWViewAngle): one slider for both schemes, the
        /// horizontal angle of the 3D view in whole degrees, and "Orig." back to each scheme's own. At
        /// the original's the slider stands at the angle shown now and the value reads "Original".
        /// The limits are UWViewAngle's (the settings table keeps none for the angle).
        ///
        /// SIZED BY ITS TEXT (a pseudo-language must not run the label over
        /// the slider, or "Original" under "Orig."): the label column, the value column (wide enough for
        /// "Original" and the widest angle) and "Orig." take what their texts need, the slider gives it up.
        /// </summary>
        private void ViewAngleRow(Rect panel, float top)
        {
            IUWRows rows = _passRows;
            float chosen = UWViewAngle.Horizontal(Settings);
            bool original = chosen <= 0f;
            float shown = Mathf.Clamp(original ? UWViewAngle.HorizontalOf(Camera.main) : chosen, UWViewAngle.Min, UWViewAngle.Max);
            string label = UWText.T("setting.ViewAngle");
            string orig = UWText.T("setup.graphics.view_orig");
            float origExtra = OrigExtra(rows, orig);
            UWSliderColumns columns = ViewColumns(rows, origExtra);

            float sliderValue = rows.Slider(new Rect(panel.x, top, panel.width, 26f), columns, label,
                shown, UWViewAngle.Min, UWViewAngle.Max, 1f, false, original ? s_originalAngle : s_degrees);
            int wanted = Mathf.RoundToInt(sliderValue);

            if (wanted != Mathf.RoundToInt(shown))
                UWViewAngle.Choose(Settings, wanted);

            rows.Enabled = !original;

            if (rows.Item(new Rect(panel.x + panel.width - 56f - origExtra, top, 48f + origExtra, 26f), orig))
                UWViewAngle.Choose(Settings, 0f);

            rows.Enabled = true;
        }

        /// <summary>"Orig." is a list row, its text from the padding at its left: in English it fits its 48
        /// with a little room on the right, which FitWidth's padding on both sides would not leave.</summary>
        private static float OrigExtra(IUWRows rows, string orig)
        {
            return rows.SizesByText ? Mathf.Max(0f, rows.LabelWidth(orig) + UWRowSizing.Padding + 2f - 48f) : 0f;
        }

        /// <summary>The columns of the view angle's and the gamma's rows, alike so the two sliders stand
        /// one above the other: on the kit the label column as wide as the wider label, the value column
        /// as wide as "Original" or the widest angle, and "Orig." growing to the left with the value and
        /// the slider's right end moving along.</summary>
        private static UWSliderColumns ViewColumns(IUWRows rows, float origExtra)
        {
            UWSliderColumns columns = s_viewAngleColumns;

            if (!rows.SizesByText)
                return columns;

            columns = UWSetupPageDrawer.WithLabel(rows, columns, UWText.T("setting.ViewAngle"));
            columns = UWSetupPageDrawer.WithLabel(rows, columns, UWText.T("setting.ViewGamma"));
            columns = UWSetupPageDrawer.WithLabel(rows, columns, UWText.T("setting.PaletteDitherCell"));
            columns = UWSetupPageDrawer.WithValueWidth(columns,
                Mathf.Max(rows.LabelWidth(s_originalAngle(0f)), rows.LabelWidth(s_degrees(UWViewAngle.Max))));

            return new UWSliderColumns(columns.LabelLeft, columns.LabelWidth, columns.SliderLeft, columns.SliderLess + origExtra,
                0f, columns.ValueAt + origExtra, columns.ValueWidth);
        }

        private static readonly System.Func<float, string> s_ditherCell =
            value => value < 1f ? UWText.T("setting.PaletteDitherCell.original") : Mathf.RoundToInt(value) + " px";

        /// <summary>The dither pattern's grain (UWShadePalette.GetDitherCell) in whole pixels of the picture,
        /// and "Orig." back to one pixel of the original's screen; the view angle's columns.</summary>
        private void DitherCellRow(Rect panel, float top)
        {
            IUWRows rows = _passRows;
            float shown = Mathf.Clamp(Settings.PaletteDitherCell, 0f, UWPaletteEffects.MaxDitherCell);
            string label = UWText.T("setting.PaletteDitherCell");
            string orig = UWText.T("setup.graphics.view_orig");
            float origExtra = OrigExtra(rows, orig);

            float wanted = rows.Slider(new Rect(panel.x, top, panel.width, 26f), ViewColumns(rows, origExtra), label,
                shown, 0f, UWPaletteEffects.MaxDitherCell, 1f, true, s_ditherCell);
            float rounded = Mathf.Round(wanted);

            if (!Mathf.Approximately(rounded, shown))
            {
                Settings.PaletteDitherCell = rounded;
                Settings.Save();
            }

            rows.Enabled = shown >= 1f;

            if (rows.Item(new Rect(panel.x + panel.width - 56f - origExtra, top, 48f + origExtra, 26f), orig))
            {
                Settings.PaletteDitherCell = 0f;
                Settings.Save();
            }

            rows.Enabled = true;
        }

        private static readonly System.Func<float, string> s_gamma =
            value => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// THE 3D VIEW'S GAMMA (UWViewGamma; GitHub issue 9): one slider for both
        /// modes, in hundredths, and "Orig." back to 1, the picture as drawn. In the view angle's columns
        /// and sized by its text the same way, so the two sliders stand one above the other.
        /// </summary>
        private void ViewGammaRow(Rect panel, float top)
        {
            IUWRows rows = _passRows;
            float shown = UWViewGamma.Value(Settings);
            string label = UWText.T("setting.ViewGamma");
            string orig = UWText.T("setup.graphics.view_orig");
            float origExtra = OrigExtra(rows, orig);
            UWSliderColumns columns = ViewColumns(rows, origExtra);

            float wanted = rows.Slider(new Rect(panel.x, top, panel.width, 26f), columns, label,
                shown, UWViewGammaCurve.Min, UWViewGammaCurve.Max, 0.01f, true, s_gamma);

            if (Mathf.Abs(wanted - shown) > 0.001f)
                UWViewGamma.Choose(Settings, Mathf.Round(wanted * 100f) / 100f);

            rows.Enabled = !UWViewGamma.IsNeutral(Settings);

            if (rows.Item(new Rect(panel.x + panel.width - 56f - origExtra, top, 48f + origExtra, 26f), orig))
                UWViewGamma.Choose(Settings, UWViewGammaCurve.Neutral);

            rows.Enabled = true;
        }
        // ------------------------------------------------- Graphics

        /// <summary>
        /// THE GRAPHICS WINDOW: the four
        /// detail levels (see UWGraphicsDetail) as a row of choices, the palette renderer's own effects
        /// (a dialog of their own), and set apart the classic screen's widescreen, the view angle and
        /// the world at the original's resolution - the rows of BuildGraphicsPage. The motion rows
        /// (head bob, weapon jitter, the motion modes) are in the Motion dialog of the bar, as they need
        /// an explanation. As wide and as tall as its rows need.
        /// </summary>
        private void DrawGraphicsDialog(float width)
        {
            float dialogWidth = Mathf.Min(MaxWidth(560f, _passPages.InnerNeeded(_graphicsPage)), width - 40f);

            // MOVABLE by its title row: on the classic screen it lies over the view,
            // and a change shows at once only where the view can be seen. The place is kept while the
            // program runs, as the palette effects dialog's.
            if (float.IsNaN(_graphicsDialogAt.x))
                _graphicsDialogAt = new Vector2((width - dialogWidth) / 2f, 110f);

            Vector2 min = new Vector2(100f - dialogWidth, BarHeight);
            Vector2 max = new Vector2(width - 100f, UWGuiTheme.ReferenceHeight - 44f);

            _graphicsDialogAt = _passRows.Drag(new Rect(_graphicsDialogAt.x, _graphicsDialogAt.y, dialogWidth, 44f), _graphicsDialogAt, min, max);

            // What the bar's items offered to show is not this window's to follow.
            _kitRows.FocusToReveal(out Rect _);

            Rect dialog = new Rect(_graphicsDialogAt.x, _graphicsDialogAt.y, dialogWidth, Height(400f, 54f));
            float titleWidth = _passRows.TextWidth(UWText.T("setup.graphics.title"), UWRowInfoEnum.Heading);

            _passRows.Frame(dialog);
            _passRows.Info(new Rect(dialog.x + 40f + titleWidth, dialog.y + 18f, dialog.width - 60f - titleWidth, 22f), UWText.T("setup.palette.drag"),
                UWRowInfoEnum.Dim);

            ContentEnds(dialog, _passPages.Draw(_graphicsPage, dialog.x + 20f, dialog.y + 16f, dialog.width - 40f));

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;

            // The view follows the focus, as in the palette effects dialog: an entry the arrow
            // keys put the focus on off the screen moves the window by the least that shows it.
            if (_kitRows.FocusToReveal(out Rect focus))
            {
                Vector2 shift = new Vector2(UWKeyNavRules.RevealShift(focus.xMin, focus.xMax, 0f, width),
                    UWKeyNavRules.RevealShift(focus.yMin, focus.yMax, BarHeight, UWGuiTheme.ReferenceHeight));

                _graphicsDialogAt = new Vector2(Mathf.Clamp(_graphicsDialogAt.x + shift.x, min.x, max.x),
                    Mathf.Clamp(_graphicsDialogAt.y + shift.y, min.y, max.y));
            }
        }

        /// <summary>The Graphics window's top left corner in the menu's units; NaN until first drawn.</summary>
        private Vector2 _graphicsDialogAt = new Vector2(float.NaN, float.NaN);

        // ------------------------------------------------- Game

        /// <summary>
        /// THE GAME WINDOW: the game
        /// folder, the scheme, the three switches of the program (BuildGamePage), and Quit in the
        /// bottom left corner where the other dialogs keep Back to default - at once, as the menu's
        /// item quit. As wide and as tall as its rows need, Quit as wide as its text. It is wide so
        /// that the hints take fewer lines, and what still does not fit scrolls.
        /// </summary>
        private void DrawGameDialog(float width)
        {
            TakeInstallationSearch();

            Rect dialog = DialogOnScreen(width, MaxWidth(800f, _passPages.InnerNeeded(GamePage) + ScrollBarRoom), 150f, 280f, 54f);
            float left = dialog.x + 20f;

            DrawPageScrolled(dialog, GamePage, 54f);
            ReportGameWindowWatch();

            string quit = UWText.T("setup.game.quit");

            if (_passRows.Action(new Rect(left, dialog.yMax - 46f, _passRows.FitWidth(quit, 180f), 30f), quit))
                Quit();

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>THE GAMEPLAY WINDOW: the page BuildGameplayPage, scrolled when it does
        /// not fit, Done below - as the Game window without its Quit.</summary>
        private void DrawGameplayDialog(float width)
        {
            Rect dialog = DialogOnScreen(width, MaxWidth(800f, _passPages.InnerNeeded(_gameplayPage) + ScrollBarRoom), 150f, 280f, 54f);

            DrawPageScrolled(dialog, _gameplayPage, 54f);

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>THE INTERFACE WINDOW: the page BuildInterfacePage, scrolled when it does not fit,
        /// Done below - as the Gameplay window.</summary>
        private void DrawInterfaceDialog(float width)
        {
            Rect dialog = DialogOnScreen(width, MaxWidth(800f, _passPages.InnerNeeded(_interfacePage) + ScrollBarRoom), 150f, 280f, 54f);

            DrawPageScrolled(dialog, _interfacePage, 54f);

            if (_passRows.Done(dialog))
                _openDialog = DialogEnum.None;
        }

        /// <summary>The scheme in force: the scene's in the game, else the one kept (-1: not chosen
        /// yet, none marked).</summary>
        private int SchemeIndex()
        {
            UWControlScheme scheme = Scene.ControlScheme;

            return scheme != null ? (int)scheme.Current : Settings.ControlScheme;
        }

        /// <summary>The same as Shift+F2 in the game (UWControlScheme.Choose), else kept for the next
        /// start.</summary>
        private void ChooseScheme(int scheme)
        {
            UWControlScheme controlScheme = Scene.ControlScheme;

            if (controlScheme != null)
                controlScheme.Choose((UWControlScheme.SchemeEnum)scheme);
            else
            {
                Settings.ControlScheme = scheme;
                Settings.Save();
            }
        }

        /// <summary>
        /// The game folder dialog, also the first-run screen's. The
        /// path is typed into the kit's text field (UWTextEntry and UWTypedKeys, so typing works on
        /// Linux too; Enter goes there, the game's keys stay silent meanwhile), the status in its colours;
        /// Up, the drives' label and the two buttons as wide as their texts, the buttons' right edges kept.
        /// </summary>
        private void DrawFolderDialog(float width)
        {
            Rect dialog = _passRows.Dialog(width, MaxWidth(760f, _passPages.InnerNeeded(_folderPage)), 210f, 480f);

            float left = dialog.x + 20f;
            float inner = dialog.width - 40f;
            float top = dialog.y + 16f;

            // The title, the hint, the folders found, the drives and the path (BuildFolderPage).
            top = _passPages.Draw(_folderPage, left, top, inner);

            float listBottom = dialog.yMax - 90f;
            Rect listRect = new Rect(left, top, inner, listBottom - top);

            _passRows.Backdrop(listRect);

            Rect content = new Rect(0f, 0f, listRect.width - 20f, Mathf.Max(listRect.height, _browser.Entries.Count * 24f));

            _scroll = _passRows.BeginScroll(listRect, _scroll, content);

            string goTo = null;

            for (int at = 0; at < _browser.Entries.Count; at++)
            {
                string entry = _browser.Entries[at];

                if (_passRows.Item(new Rect(0f, at * 24f, content.width, 24f), _browser.GetDisplayName(entry)))
                    goTo = entry;
            }

            _passRows.EndScroll();

            if (goTo != null)
                Browse(goTo);

            UWRowInfoEnum status = _browser.StatusIsError ? UWRowInfoEnum.Error
                : (_browser.CanUseCurrent ? UWRowInfoEnum.Accent : UWRowInfoEnum.Dim);

            _passRows.Info(new Rect(left, dialog.yMax - 82f, inner, 22f),
                _applyPending ? UWText.T("setup.folder.preparing") : _browser.Status, status);

            float buttonTop = dialog.yMax - 46f;
            string use = UWText.T("setup.folder.use");
            float useExtra = _passRows.FitWidth(use, 180f) - 180f;

            _passRows.Enabled = _browser.CanUseCurrent && !_applyPending;

            if (_passRows.Action(new Rect(dialog.xMax - 200f - useExtra, buttonTop, 180f + useExtra, 30f), use))
                _applyPending = true;

            _passRows.Enabled = true;

            string cancel = _firstRun ? UWText.T("setup.game.quit") : UWText.T("setup.folder.cancel");
            float cancelExtra = _passRows.FitWidth(cancel, 110f) - 110f;

            if (_passRows.Action(new Rect(dialog.xMax - 320f - useExtra - cancelExtra, buttonTop, 110f + cancelExtra, 30f), cancel))
            {
                if (_firstRun)
                    Quit();
                else
                    _openDialog = DialogEnum.None;
            }
        }

        /// <summary>The folder dialog's path field, by name for Enter (IUWRows.EnterIn).</summary>
        private const string PathField = "PathField";

        /// <summary>The folders a search found, one list item each; a click browses there.</summary>
        private float DrawFoundFolders(float left, float top, float inner)
        {
            float rowTop = top;

            foreach (string found in _browser.Found)
            {
                if (_passRows.Item(new Rect(left, rowTop, inner, 26f), UWText.F("setup.folder.found", found)))
                    Browse(found);

                rowTop += 28f;
            }

            return rowTop;
        }

        /// <summary>A button per drive, so another drive is one click away. "Drives:" is
        /// as wide as its text and the buttons come after it (a pseudo-language would otherwise wrap it onto
        /// the found folder above); the buttons are sized by their labels.</summary>
        private float DrawDrives(float left, float top, float inner)
        {
            float rowTop = top;
            string drives = UWText.T("setup.folder.drives");
            float shift = _passRows.SizesByText ? UWRowSizing.LabelShift(_passRows.TextWidth(drives, UWRowInfoEnum.Dim), 64f) : 0f;

            _passRows.Info(new Rect(left, rowTop, 60f + shift, 26f), drives, UWRowInfoEnum.Dim);

            float driveLeft = left + 64f + shift;

            foreach (string drive in _drives)
            {
                // The label: a Windows letter, or on Linux "/", "Home" and the mount's name - the
                // button as wide as its label needs (UWGameFolderBrowser.GetDriveLabel).
                string label = UWGameFolderBrowser.GetDriveLabel(drive);
                float buttonWidth = Mathf.Max(44f, 16f + (label.Length * 9f));

                if (driveLeft + buttonWidth > left + inner)
                    break;

                if (_passRows.Action(new Rect(driveLeft, rowTop, buttonWidth, 26f), label))
                    Browse(drive);

                driveLeft += buttonWidth + 6f;
            }

            rowTop += 32f;

            return rowTop;
        }

        /// <summary>The path: typed or pasted, Enter goes there; Up beside it.</summary>
        private float DrawPathRow(float left, float top, float inner)
        {
            float rowTop = top;
            string up = UWText.T("setup.folder.up");
            float upExtra = _passRows.FitWidth(up, 50f) - 50f;

            // Up as wide as its text on the kit, the field after it.
            if (_passRows.Action(new Rect(left, rowTop, 50f + upExtra, 26f), up))
            {
                _browser.Up();
                AfterBrowse();
            }

            _typedPath = _passRows.TextField(new Rect(left + 56f + upExtra, rowTop, inner - 56f - upExtra, 26f), PathField, _typedPath ?? string.Empty);

            if (_passRows.EnterIn(PathField))
                Browse(_typedPath);

            rowTop += 32f;

            return rowTop;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
