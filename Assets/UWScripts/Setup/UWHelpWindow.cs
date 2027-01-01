using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE HELP WINDOW: Tab opens it beside the picture - the classic frame goes to 4:3 and slides left
    /// (UWHelpLayout), the help takes the freed width. Seven tabs: the character's STATS, a live
    /// cut-out of the MAP, free NOTES of the player (kept per save game, UWHelpNotes), the known
    /// SPELLS, the known MANTRAS, the game's MANUAL (the GOG PDF, rendered by UWManual, with a reading
    /// mode over the whole picture) and the CONTROLS of the scheme in force (UWHelpControls).
    ///
    /// THE LOOK is modern and readable, the same as the setup bar. The scene has no EventSystem on
    /// purpose (see UWItemDrag).
    ///
    /// Not in a screen menu: those are centred canvases of their own that do not follow the frame, so
    /// the help closes when one opens. A CONVERSATION keeps it: the conversation's frame slides with
    /// the game frame (UWClassicConversationRenderer.Tick) and leaves the keys to the help while it
    /// has them.
    ///
    /// THE TABS ARE CLASSES: each tab draws itself (UWHelpTab and its kinds); the window keeps
    /// the frame - where the help lies in each scheme and preset, the scaling, the tab row, the
    /// reading mode's state and hold - and draws the active tab into it.
    ///
    /// ON THE KIT: the window, its tab row, the tabs and the reading mode are drawn on the uGUI
    /// kit (UWKitRows, its own canvas UWUiSorting.HelpWindow) in LateUpdate. The notes type into a
    /// text area of the kit (UWTextEntry, UWTypedKeys); the clicks come from the Input System through
    /// the modern root's gate (UWModernUi.WindowTakesPointer), the pad's pointer pressing the real
    /// button.
    /// </summary>
    public class UWHelpWindow : UWSceneBehaviour
    {
        private const float CanvasHeight = 200f;

        /// <summary>The tabs do not fit in one row beside the 4:3 frame - rows of four.</summary>
        private const int TabsPerRow = 4;

        /// <summary>Whether the player types in the notes - then the game's keys stay silent (see
        /// UWInputLayers.HoldsLetters).</summary>
        public bool IsTyping { get; private set; }

        /// <summary>The tabs in the order of their saved numbers (UWHelpTabId), made in Awake.</summary>
        private UWHelpTab[] _tabs;

        private UWHelpTab _active;

        /// <summary>The tabs the row shows this frame (UWHelpTab.IsOffered), in their order.</summary>
        private readonly System.Collections.Generic.List<UWHelpTab> _offered = new System.Collections.Generic.List<UWHelpTab>();

        /// <summary>The manual's tab, which also draws the reading mode.</summary>
        private UWHelpManualTab _manual;

        private UWHelpContext _context;

        /// <summary>The kit's pieces on the help's own canvas, and the flow that lays the tabs out on
        /// them.</summary>
        private UWKitRows _kit;

        private UWHelpKitFlow _kitFlow;

        /// <summary>A screen menu, the intro or a cutscene takes the picture.</summary>
        internal static bool IsCovered(UWSceneObjects scene)
        {
            UWIntroPlayer intro = scene.IntroPlayer;

            return scene.IsScreenMenuOpen || (intro != null && intro.IsPlaying);
        }

        private void Awake()
        {
            _manual = new UWHelpManualTab();
            _tabs = new UWHelpTab[]
            {
                new UWHelpStatsTab(), new UWHelpMapTab(), new UWHelpNotesTab(), new UWHelpSpellsTab(),
                new UWHelpMantrasTab(), _manual, new UWHelpControlsTab(), new UWHelpCombatTab(),
                new UWHelpQuestsTab()
            };
            _context = new UWHelpContext(this);

            foreach (UWHelpTab tab in _tabs)
                tab.Window = this;

            // Each tab at its saved number - a wrong order would mix up the settings file's tab.
            for (int at = 0; at < _tabs.Length; at++)
            {
                if ((int)_tabs[at].Id != at)
                    Debug.LogError("UWHelpWindow: the tab " + _tabs[at].TitleId + " stands at " + at);
            }
        }

        protected override void Entered()
        {
            _active = _tabs[(int)UWHelpTabIds.FromSaved(Settings.HelpTab)];
            _kit = new UWKitRows(Scene, transform, UWUiSorting.HelpWindow, UWPointerLayer.Help);
            _kitFlow = new UWHelpKitFlow(_kit);
            JoinInput(UWInputLayer.Help, () => BlocksGameKeys);
            JoinPointer(UWPointerLayer.Help, Covers);
        }

        // ------------------------------------------------- The manual's reading mode

        /// <summary>The name of the modal hold while reading (UWControlScheme.HoldUiModal).</summary>
        private const string ReadingHold = "help reading";

        /// <summary>
        /// THE READING MODE: a click on the page lays the manual over the
        /// whole picture at screen height, two pages side by side like the open booklet where the
        /// width allows. Beside the frame the page is only good for leafing through below about
        /// 1080 lines. While it is open the game hears neither keys
        /// nor clicks.
        /// </summary>
        public bool IsReading { get; private set; }

        /// <summary>The help has the keyboard - typing in the notes or reading the manual (see
        /// UWInputLayers.HoldsLetters).</summary>
        public bool BlocksGameKeys => IsTyping || IsReading;

        /// <summary>Where the help lies on the screen (pixels, top left), for keeping the game's
        /// clicks off it.</summary>
        private Rect _panelOnScreen;

        private void Update()
        {
            UWHelpLayout.Tick(Time.unscaledDeltaTime);

            // A screen menu takes the whole picture - the help steps aside. A conversation does not.
            // A CUTSCENE TOO: it steps aside without changing the wish and comes back afterwards.
            if (UWHelpLayout.IsOpen && IsCovered(Scene))
            {
                SetOpen(false, false);
                UWHelpLayout.ReopenPending = Settings.HelpOpen;
            }
            else if (UWHelpLayout.ReopenPending && !IsCovered(Scene))
            {
                UWHelpLayout.ReopenPending = false;

                if (Settings.HelpOpen && !UWHelpLayout.IsOpen)
                    SetOpen(true, false);
            }

            UpdateReadingEnd();

            if (BlocksGameKeys)
                return;

            // TAB, NOT WITH ALT: Alt+Tab switches to another program and must
            // not open or close anything on the way. Nor with Shift - Shift+Tab is left alone.
            // In the modern scheme the character panel takes Tab and opens on its Help tab
            // (UWModernPanel); the help is drawn inside it. Not in Classic Wide,
            // which has no such panel (UWModernUi.PanelHoldsHelp). Not under a setup-menu panel either -
            // the Game-folder dialog takes Tab as help. The row is UWHotkeys'.
            if (_keys == null)
                _keys = new HelpKeys(this);

            if (_keys.Scheme != null && _keys.Scheme.Controls != null)
                UWHotkeys.Route(UWHotkeySite.Help, _keys);
        }

        private HelpKeys _keys;

        /// <summary>The help's hotkey (UWHotkeys): Tab opens and closes it.</summary>
        private sealed class HelpKeys : UWHotkeyPort
        {
            private readonly UWHelpWindow _help;

            public HelpKeys(UWHelpWindow help)
                : base(help.Scene)
            {
                _help = help;
            }

            public UWControlScheme Scheme => _help.Scene.ControlScheme;

            protected override UWControls Controls => Scheme != null ? Scheme.Controls : null;

            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                switch (gate)
                {
                    case UWHotkeyGate.HelpKeys: return _help.BlocksGameKeys;
                    case UWHotkeyGate.PanelHoldsHelp: return Scheme != null && _help.Modern.PanelHoldsHelp;
                    case UWHotkeyGate.KeysLocked: return Input.IsTextEntryActive;
                    case UWHotkeyGate.SetupPanel: return _help.Scene.Screens.MenuBarHasPanel;
                    case UWHotkeyGate.HelpCovered: return IsCovered(_help.Scene);
                    default: return false;
                }
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                if (handler != UWHotkeyHandler.ToggleHelp)
                    return false;

                _help.SetOpen(!UWHelpLayout.IsOpen, true);
                return true;
            }
        }

        /// <summary>The quest log's tab, for the smoke run to show its entries' lines.</summary>
        internal UWHelpQuestsTab Quests => (UWHelpQuestsTab)_tabs[(int)UWHelpTabId.Quests];

        /// <summary>Turns to a tab - the map's for a click on the modern scheme's minimap (UWModernMinimap), which opens the
        /// panel's Help tab on it.</summary>
        internal void ShowTab(UWHelpTabId id)
        {
            Show(_tabs[(int)id]);
        }

        /// <summary>Turns to a tab - its list back at the top - and stores it as the one to come back
        /// to.</summary>
        private void Show(UWHelpTab tab)
        {
            // The tab left behind types no more (the kit's notes area lets go).
            if (_active != tab)
                _active.OnHidden();

            if (_kit != null)
                _kit.LetGoOfArea();

            _active = tab;
            tab.OnShown();

            int tabId = (int)tab.Id;

            if (Settings.HelpTab != tabId)
            {
                Settings.HelpTab = tabId;
                Settings.Save();
            }
        }

        /// <summary>The notes' Tab while typing closes the help - the player's own Tab.</summary>
        internal void CloseByPlayer()
        {
            SetOpen(false, true);
        }

        /// <summary>The modern character panel opens or closes the help with its Help tab - the
        /// player's own choice, stored as the wish like Tab.</summary>
        internal void SetOpenFromPanel(bool open)
        {
            if (UWHelpLayout.IsOpen != open || Settings.HelpOpen != open)
                SetOpen(open, true);
        }

        /// <summary>byPlayer: the player's own Tab - stored as the wish.</summary>
        private void SetOpen(bool open, bool byPlayer)
        {
            UWHelpLayout.SetOpen(open);

            if (byPlayer && Settings.HelpOpen != open)
            {
                Settings.HelpOpen = open;
                UWHelpLayout.ReopenPending = false;
                Settings.Save();
            }

            if (!open)
            {
                IsTyping = false;
                SetReading(false);

                // The kit's notes let go at once, not after the slide.
                _active.OnHidden();

                if (_kit != null)
                    _kit.LetGoOfArea();
            }
        }

        /// <summary>The reading mode was closed by a click: its modal hold stays until every button is up, as the click itself
        /// stays the help's (UWPointerLayers), so the release does not use, drop or walk anything.</summary>
        private bool _readingEnds;

        internal void SetReading(bool reading, bool byClick = false)
        {
            if (IsReading == reading)
                return;

            IsReading = reading;

            if (!reading && byClick)
            {
                _readingEnds = true;
                return;
            }

            SetReadingHold(reading);
        }

        private void SetReadingHold(bool hold)
        {
            UWControlScheme scheme = Scene.ControlScheme;

            if (scheme != null)
                scheme.SetUiModal(ReadingHold, hold);
        }

        /// <summary>Lets the reading's hold go once the click that closed it is over.</summary>
        private void UpdateReadingEnd()
        {
            if (!_readingEnds || Scene.PointerLayers.KeepsPress(UWPointerLayer.Help))
                return;

            _readingEnds = false;

            if (!IsReading)
                SetReadingHold(false);
        }

        /// <summary>What the help covers: its panel while it shows - it lies over the picture on 4:3 screens and in the modern
        /// scheme -, everything while the manual is read large.</summary>
        private bool Covers(Vector2 at)
        {
            return IsReading || (UWHelpLayout.Blend > 0f && _panelOnScreen.Contains(new Vector2(at.x, Screen.height - at.y)));
        }

        private void OnDisable()
        {
            IsTyping = false;
            SetReading(false);

            if (_readingEnds)
            {
                _readingEnds = false;
                SetReadingHold(false);
            }

            // The kit's canvas goes dark with the window.
            HideKit();
        }

        private void OnDestroy()
        {
            if (_kit != null)
            {
                _kit.LetGoOfArea();
                _kit.Dispose();
            }
        }

        // ------------------------------------------------- Drawing

        /// <summary>
        /// WHERE THE HELP LIES THIS FRAME: in the windows' layout units (UWGuiTheme, 720 lines) the left edge it is
        /// cut off at (clipX - the sliding classic frame's right edge), its area and its top and height
        /// (the modern panel's inner area on its Help tab). False while the modern panel is closed or still
        /// sliding - then nothing is drawn.
        /// </summary>
        private bool Place(out float clipX, out float areaX, out float areaWidth, out float areaTop, out float areaHeight)
        {
            float unit = Screen.height / CanvasHeight;
            float canvasWidth = Screen.width / unit;

            clipX = 0f;
            areaX = 0f;
            areaWidth = 0f;

            UWHelpLayout.OpenLayout(canvasWidth, out float _, out float left, out float width);

            // In the modern scheme there is no classic frame to slide: the help lies over the picture.
            UWControlScheme scheme = Scene.ControlScheme;
            bool besideFrame = UWHelpLayout.FitsBeside(canvasWidth);

            // THE MODERN CHARACTER PANEL holds the help on its Help tab (UWModernPanel): drawn into
            // the panel's inner area, and not at all while the panel is closed or still sliding.
            float scale = UWGuiTheme.Scale;

            areaTop = 0f;
            areaHeight = UWGuiTheme.ReferenceHeight;

            if (scheme != null && Scene.UiScheme.Policy.HelpOverPicture)
            {
                width = Mathf.Min(UWHelpLayout.MaxWidthPerHeight * CanvasHeight, canvasWidth * UWHelpLayout.OverlayShare);
                left = canvasWidth - width;
                besideFrame = false;

                // Classic Wide has no panel for it: the help lies right of the frame, which closes up
                // to leave it room (UWModernClassicArea.HelpBeside), or over the
                // picture's right side where the screen is too narrow for that.
                if (Modern.ClassicArea.HelpBeside)
                {
                    left = Modern.ClassicArea.RightEdge / unit;
                    width = Mathf.Min(canvasWidth - left, UWHelpLayout.MaxWidthPerHeight * CanvasHeight);
                }

                if (Modern.PanelHoldsHelp)
                {
                    if (!Modern.Panel.TryGetHelpArea(out Rect inPanel))
                        return false;

                    left = inPanel.x / unit;
                    width = inPanel.width / unit;
                    areaTop = (Screen.height - inPanel.yMax) / scale;
                    areaHeight = inPanel.height / scale;
                }
            }

            // Beside the sliding frame the help lies BEHIND it: cut off at the frame's right edge,
            // so the frame uncovers it while sliding left. The kit's canvas lies over the
            // frame's (UWUiSorting.HelpWindow), hence the clip instead of a draw order.
            float clipLeft = left;

            if (besideFrame)
                clipLeft = Mathf.Clamp(UWHelpLayout.FrameRightEdge(canvasWidth, UWClassicScreen.HorizontalPixelFactor),
                    left, left + width);

            clipX = clipLeft * unit / scale;
            areaX = left * unit / scale;
            areaWidth = width * unit / scale;

            return true;
        }

        /// <summary>The help is not drawn: nothing typed or read, no panel to keep the clicks off.</summary>
        private void NotDrawn()
        {
            IsTyping = false;
            _panelOnScreen = Rect.zero;
            SetReading(false);
        }

        /// <summary>
        /// THE HELP ON THE KIT: after Update decided whether it is open and where the frame stands, the
        /// window, its tab row and the active tab are drawn on the kit (UWKitRows on its own canvas,
        /// UWUiSorting.HelpWindow) - the same place in every scheme and preset, the same clip at the
        /// sliding frame's edge, the same scaling, faded with the slide. The tabs draw through DrawKit
        /// (UWHelpKitFlow); the reading mode over everything after them.
        /// </summary>
        private void LateUpdate()
        {
            if (_kit == null)
                return;

            if (UWHelpLayout.Blend <= 0f || Screen.height <= 0
                || !Place(out float clipX, out float areaX, out float areaWidth, out float areaTop, out float areaHeight))
            {
                HideKit();
                NotDrawn();
                return;
            }

            float scale = UWGuiTheme.Scale;

            _kit.Begin(true, false, false, false);

            _kit.SetAlpha(UWHelpLayout.Blend);

            _panelOnScreen = new Rect(clipX * scale, areaTop * scale, (areaX + areaWidth - clipX) * scale,
                areaHeight * scale);
            _context.Scale = scale;
            _context.ClipPixels = clipX * scale;

            // While reading, the overlay has the mouse - the panel below must not react to it.
            _kit.Enabled = !IsReading;

            _kit.BeginClipArea(new Rect(clipX, areaTop, areaX + areaWidth - clipX, areaHeight));
            // The window's ground in the theme in force (Plain: the overlay's fill).
            _kit.Ground(new Rect(areaX, areaTop, areaWidth, areaHeight), UWWindowGroundEnum.Overlay);

            Rect inner = new Rect(areaX + 12f, areaTop + 12f, areaWidth - 24f, areaHeight - 24f);

            _kit.BeginClipArea(inner);

            float top = DrawKitTabs(inner) + 10f;
            Rect body = new Rect(inner.x, top, inner.width, Mathf.Max(0f, inner.yMax - top));
            UWHelpTab tab = _active;

            if (tab.Scrolls)
            {
                // The tab's list in a scroll list as IMGUI's scroll view: its height from the last frame,
                // the bar's room taken from the list's width while it is taller than the room.
                float content = tab.KitContentHeight;
                bool bar = content > body.height;

                tab.Scroll = _kit.BeginScroll(body, tab.Scroll, new Rect(0f, 0f, body.width, content));
                _kitFlow.Begin(0f, 0f, body.width - (bar ? UWKitRows.ScrollBarRoom : 0f), body.height);
                tab.DrawKit(_context, _kitFlow);
                tab.KitContentHeight = _kitFlow.Y;
                _kit.EndScroll();
            }
            else
            {
                _kitFlow.Begin(body.x, body.y, body.width, body.yMax);
                tab.DrawKit(_context, _kitFlow);
            }

            // CapturesKeys is the notes and the quest log while typing and the manual while it is read large; the
            // reading counts on its own (IsReading, set the moment it opens or closes), so IsTyping
            // stays the typing alone.
            IsTyping = tab.CapturesKeys && !IsReading;

            _kit.EndClipArea();
            _kit.EndClipArea();

            _kit.Enabled = true;

            if (IsReading)
                _manual.DrawReadingKit(_context, _kit);

            _kit.End();
        }

        /// <summary>The kit's canvas goes dark and its text area lets go.</summary>
        private void HideKit()
        {
            if (_kit == null)
                return;

            _kit.LetGoOfArea();
            _kit.Begin(false, false, false, false);
        }

        /// <summary>
        /// The tab row on the kit: rows of four, the current tab in gold on the
        /// lit face, the others lighting under the pointer. SIZED BY TEXT: each row shares its width by
        /// UWRowSizing (the even shares while every title fits its share), and a row whose titles do not
        /// fit side by side at all breaks into more rows, so a longer language or a narrow help does not
        /// clip them. Returns the row's bottom.
        /// </summary>
        private float DrawKitTabs(Rect inner)
        {
            UWKitRows.HelpLook look = UWHelpKitFlow.ButtonLook(UWGuiTheme.HelpTabSize);
            float y = inner.y;

            // THE TABS ON OFFER (the combat log's and the quest log's only while they are switched on): a tab no longer offered
            // gives way to the default one.
            _offered.Clear();

            foreach (UWHelpTab offered in _tabs)
                if (offered.IsOffered)
                    _offered.Add(offered);

            if (!_active.IsOffered)
                Show(_tabs[(int)UWHelpTabIds.Default]);

            for (int rowStart = 0; rowStart < _offered.Count; rowStart += TabsPerRow)
            {
                int end = Mathf.Min(rowStart + TabsPerRow, _offered.Count);
                int at = rowStart;

                while (at < end)
                {
                    int take = end - at;

                    while (take > 1 && TabsWidth(at, take, look) > inner.width)
                        take--;

                    float[] texts = new float[take];
                    float[] widths = new float[take];

                    for (int tab = 0; tab < take; tab++)
                        texts[tab] = _kit.HelpTextWidth(UWText.T(_offered[at + tab].TitleId), look);

                    UWRowSizing.SegmentWidths(inner.width, texts, widths);

                    float x = inner.x;

                    for (int tabIndex = 0; tabIndex < take; tabIndex++)
                    {
                        UWHelpTab tab = _offered[at + tabIndex];
                        bool current = tab == _active;
                        UWKitRows.HelpLook tabLook = look;

                        tabLook.Colour = current ? UWGuiTheme.Accent : UWGuiTheme.Text;

                        if (_kit.HelpButton(new Rect(x, y, widths[tabIndex], TabHeight), UWText.T(tab.TitleId), tabLook,
                            current ? UWGuiTheme.Hover : UWGuiTheme.Panel, UWGuiTheme.Hover, current ? UWGuiTheme.Accent : UWGuiTheme.Text))
                        {
                            _kit.LetGoOfArea();
                            Show(tab);
                        }

                        x += widths[tabIndex];
                    }

                    y += TabHeight;
                    at += take;
                }
            }

            return y;
        }

        /// <summary>The width count tabs from first need side by side: their titles and padding.</summary>
        private float TabsWidth(int first, int count, in UWKitRows.HelpLook look)
        {
            float width = 0f;

            for (int tab = first; tab < first + count; tab++)
                width += _kit.HelpTextWidth(UWText.T(_offered[tab].TitleId), look) + (2f * UWRowSizing.Padding);

            return width;
        }

        /// <summary>A tab button's height.</summary>
        private const float TabHeight = 28f;
    }
}
