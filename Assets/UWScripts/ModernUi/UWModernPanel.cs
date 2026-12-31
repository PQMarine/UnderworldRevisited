using System.Collections.Generic;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S CHARACTER PANEL: a panel
    /// at the right edge of the screen.
    ///
    ///   - Closed only its HANDLE shows, a tab of leather that is one piece with the panel (it lies
    ///     over the panel's left frame, whose lines it turns into, UWModernHudArt.BuildLeatherTab).
    ///   - With the pointer free (the right button, UWModernPointer) and near the handle the panel
    ///     peeks out a little; a click on the handle or the peeking edge opens it, a click on the
    ///     handle closes it again. C opens and closes it (UWModernBags), Tab opens it on the Help tab
    ///     (the help window, drawn inside - UWHelpWindow); Escape closes it after the bags. None of
    ///     them touches the pointer.
    ///   - Two tabs on top. CHARACTER: name, class and level; the original's inventory page with the
    ///     paperdoll - body and armour as UWCharacter draws them, the hands, shoulders and rings
    ///     with their things - whose slots take and give things like the bags (UWModernBags does
    ///     the dragging, TryGetEquipSlotAt); the attributes, vitality, mana and experience; the twenty
    ///     skills and the points to spend. HELP: the help window. THE BACKPACK stays with the bags
    ///     (a backpack under the paperdoll would make the panel hard to place beside the bag windows).
    ///   - The Character tab is only as tall as it needs (at small UI sizes the
    ///     stats need not reach down to the bottom); the Help tab takes the screen's height. Where the
    ///     screen is too low for it (large UI sizes) its content SCROLLS with the wheel, clipped at
    ///     the frame, a thin bar showing where.
    ///   - SLEEP AND TRACK (F10 and F9 have no other place in the modern
    ///     scheme): two round buttons left and right of the paperdoll's feet, the bedroll's and the
    ///     leather boots' pictures alone (a slot circle and a ring do not suit the page); a left click sleeps (as the bedroll and F10 do, also
    ///     without one) or reads the tracks (as F9); the pointer over one names it.
    ///   - PINNED (the pin on the tab row - UWUserSettings.ModernPanelPinned; at
    ///     half the UI size there is room to have the character in view all the time): the panel
    ///     stays out on its Character tab without the handle, the minimap in its head when the
    ///     screen has the rows (UWModernMinimap, TryGetMinimapArea). Tab widens it to the help for a
    ///     while; Tab or Escape go back to the Character tab.
    /// </summary>
    public class UWModernPanel : UWModernDockedPanel
    {
        public enum TabEnum
        {
            Character,
            Help
        }

        public TabEnum Tab => _tab;

        /// <summary>Pinned: always out on the Character tab (UWUserSettings.ModernPanelPinned).</summary>
        public bool Pinned => Settings.ModernPanelPinned;

        /// <summary>Whether Escape has something to close here: an open panel, a pinned one only on
        /// the Help tab.</summary>
        public override bool IsClosable => _open && (!Pinned || _tab == TabEnum.Help);

        /// <summary>At the right edge, its handle at its left (UWModernDockedPanel).</summary>
        protected override bool DockedLeft => false;

        protected override UWPointerLayer PointerLayer => UWPointerLayer.CharacterPanel;

        protected override UWModernLayout.ElementEnum Element => UWModernLayout.ElementEnum.CharacterPanel;

        protected override bool IsPinned => Pinned;

        /// <summary>The layout in original pixels (the docked panel's measures are UWModernDockedPanel's), the Character
        /// tab's rows from the core (UWCharacterRows).</summary>
        private const int CharacterWidth = UWCharacterRows.Width;

        private const int BottomMargin = UWCharacterRows.BottomMargin;

        private const int HeadSize = UWCharacterRows.HeadSize;

        private const int HeadRows = UWCharacterRows.HeadRows;

        private const int NameTop = UWCharacterRows.NameTop;

        private const int PageTop = UWCharacterRows.PageTop;

        private const float SkillRowHeight = UWCharacterRows.SkillRowHeight;

        /// <summary>
        /// THE PAGE'S MEASURES ARE THE RUNNING GAME'S (UWPaperdollGeometry): where the page lies on the game's screen,
        /// where the original draws the body and the armour, the six places with a thing's own picture and which place a
        /// point belongs to.
        /// </summary>
        private UWPaperdollGeometry Geometry()
        {
            DataImport data = Modern.Data;

            return UWPaperdollGeometry.Of(data != null ? data.GameData.Textures : null);
        }

        /// <summary>The page's place on the game's screen (rows from the top).</summary>
        private static RectInt Page(UWPaperdollGeometry geometry)
        {
            return new RectInt(geometry.Page.X, geometry.Page.Y, geometry.Page.Width, geometry.Page.Height);
        }

        /// <summary>Where the original draws a piece of armour (UWPaperdollGeometry.Helmet to Boots).</summary>
        private static Vector2Int ArmourAt(UWPaperdollGeometry geometry, int piece)
        {
            return new Vector2Int(geometry.ArmourX[piece], geometry.ArmourY[piece]);
        }

        private UWHelpWindow _help;

        private RectTransform _content;

        /// <summary>The Character tab's clipped view (RectMask2D) - its content scrolls in it.</summary>
        private RectTransform _viewport;

        private Image _scrollBar;

        /// <summary>How far the Character tab is scrolled down, original rows.</summary>
        private float _scroll;

        private Rect _viewRect;

        private const float ScrollStep = 18f;

        private Text _name;

        private Text _class;

        private RawImage _page;

        private RawImage[] _armour;

        private RawImage[] _icons;

        /// <summary>A stack's count at the bottom right of its hand, shoulder or ring slot, as the
        /// classic panel and the bags show it.</summary>
        private Text[] _counts;

        /// <summary>The slots' counts by the inventory page's one rule (UWInventoryView).</summary>
        private readonly UWInventoryView _view = new UWInventoryView();

        private Image[] _rules;

        private Text[] _statLabels;

        private Text[] _statValues;

        private Text _skillsHeading;

        private Text _skillPoints;

        private Text[] _skillNames;

        /// <summary>The language the skill names were written in (UWText.LanguageVersion): a switch while the game runs
        /// writes them anew (else they stay in the old language, as the help window's Stats tab changes).</summary>
        private int _skillNamesLanguage = -1;

        private Text[] _skillValues;

        /// <summary>What the Character tab says (UWCharacterSheet, readable).</summary>
        private readonly UWCharacterSheet _sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable);

        /// <summary>The figure without its copper (UWHudArt.ComposePaperdoll) for a back of the panel's
        /// own, where it lies on MAIN.BYT, stamped with the body, the armour and the colour help it was
        /// made from - UWVersionedTexture.</summary>
        private readonly UWVersionedTexture _freeBody = new UWVersionedTexture();

        private Vector2Int _freeBodyAt;

        private Texture2D _handleTexture;

        /// <summary>The page, built for the backs' and colours' version with the handle, tab and pin
        /// (EnsureArt) - its stamp says whether they are current.</summary>
        private readonly UWVersionedTexture _pageArt = new UWVersionedTexture();

        /// <summary>Sleep (left of the feet) and Track (right of them): the slot circles, the pictures,
        /// their places on the screen and the name shown under the pointer.</summary>
        private RawImage[] _footSlots;

        private RawImage[] _footIcons;

        private Text _footTip;

        private Texture2D _slotTexture;

        private readonly Rect[] _footRects = new Rect[2];

        private static readonly string[] s_footNames = { "Sleep", "Track" };

        /// <summary>The names shown over the two, by their ids in the text table (UWText);
        /// s_footNames stays the objects' names.</summary>
        private static readonly string[] s_footTipIds = { "hud.panel.sleep", "hud.panel.track" };

        /// <summary>The bedroll and the leather boots (OBJECTS.GR).</summary>
        private static readonly int[] s_footObjects = { 289, 41 };

        // On the page: the buttons' top row is the game's (UWPaperdollGeometry.FootButtonTop), their distance from the
        // page's sides below.

        /// <summary>Sleep sits two further right, off the page's frame.</summary>
        private const int SleepExtraInset = 2;

        private const int FootButtonInset = 3;

        private TabEnum _tab = TabEnum.Character;

        /// <summary>The panel's current width - it glides towards its target as how far it is out
        /// (UWModernDockedPanel._shown) does.</summary>
        private float _width;

        /// <summary>Pinned with the rows for the minimap in the head.</summary>
        private bool _head;

        // Screen rectangles (pixels, bottom-left origin) of the last layout, for the clicks (the
        // panel's, the handle's, the pin's and the tabs' are UWModernDockedPanel's).
        private Rect _headRect;

        private Rect _pageRect;

        private Rect _helpArea;

        private void OnDestroy()
        {
            DestroyTextures();
        }

        private void Start()
        {
            _help = GetComponent<UWHelpWindow>();
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        private void DestroyTextures()
        {
            DestroyChromeArt();
            _pageArt.Release();

            if (_handleTexture != null)
                Destroy(_handleTexture);

            _handleTexture = null;

            _freeBody.Release();

            if (_slotTexture != null)
                Destroy(_slotTexture);

            _slotTexture = null;

            _lowestRows.Clear();
        }

        protected override bool IsShown()
        {
            // In a conversation as well, for the trade (UWModernConversation).
            // Not in Classic Wide: the frame's panel is the original's (UWModernClassicFrame).
            return Modern.IsActive && Modern.IsShowingOrTalking && !Modern.Layout.IsClassic;
        }

        private DataImport Data()
        {
            return Modern.Data;
        }

        // ------------------------------------------------- For the bags and the help

        /// <summary>The panel's left edge with its handle, in screen pixels: the bags keep left of it.</summary>
        public float LeftEdge { get; private set; } = float.MaxValue;

        /// <summary>Where the Modern preset puts the handle - the panel stood on the bottom, the handle its
        /// distance below the Character tab's top: the layout editor keeps it when it starts from Modern.</summary>
        public Rect ModernHandleRect()
        {
            float scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.CharacterPanel);
            int room = Mathf.Max(60, Mathf.FloorToInt(Screen.height / scale) - TopMargin - BottomMargin);
            int characterTop = BottomMargin + Mathf.Min(room, CharacterRows(false));
            float bottom = Mathf.Max(BottomMargin, characterTop - (HandleTop - TopMargin) - HandleHeight) * scale;

            return new Rect(Screen.width - (HandleWidth * scale), bottom, HandleWidth * scale, HandleHeight * scale);
        }

        /// <summary>Where the panel would open with its handle at this bottom (the Character tab): the
        /// layout editor's outline while the handle is dragged.</summary>
        public Rect OpenRectAtHandle(float handleBottom)
        {
            float scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.CharacterPanel);
            int room = Mathf.Max(60, Mathf.FloorToInt(Screen.height / scale) - TopMargin - BottomMargin);
            float height = Mathf.Min(room, CharacterRows(false)) * scale;
            float top = Mathf.Min(Screen.height - (TopMargin * scale), handleBottom + ((HandleHeight + HandleTop - TopMargin) * scale));

            top = Mathf.Max(top, (BottomMargin * scale) + height);

            float width = CharacterWidth * scale;

            return new Rect(Screen.width - width, top - height, width, height);
        }

        /// <summary>The handle at the right edge as it lies while the panel is in (none while pinned or
        /// hidden): the minimap keeps left of it (a handle moved up would lie under it).</summary>
        public Rect EdgeHandleRect => _handleRect.width > 0f
            ? new Rect(Screen.width - _handleRect.width, _handleRect.y, _handleRect.width, _handleRect.height) : Rect.zero;

        /// <summary>The open panel on the screen with its tab row, empty while it is shut - the
        /// minimap hides under it, the bags keep beside it.</summary>
        public Rect OpenRect => IsShown() && !HiddenForPage() && _open && _shown > 0.5f && _panelRect.width > 0f
            ? new Rect(_panelRect.x, _panelRect.y, _panelRect.width, _panelRect.height + ((TabHeaderHeight - 2) * _scale))
            : Rect.zero;

        /// <summary>Whether the Character tab is out, its paperdoll taking things.</summary>
        private bool IsPageOut()
        {
            return IsShown() && !HiddenForPage() && _open && _tab == TabEnum.Character && _shown > _width * 0.5f;
        }

        /// <summary>With the original's character page (UWModernInventoryPage) this panel only shows
        /// the help (the original panels instead of ours).</summary>
        private bool HiddenForPage()
        {
            return Modern.Layout.IsCharacterPageShown && !(_open && _tab == TabEnum.Help);
        }

        /// <summary>The minimap's place in the pinned panel's head (screen pixels, bottom-left
        /// origin) - while the Character tab is out at its own width and the screen has the rows.</summary>
        public bool TryGetMinimapArea(out Rect area)
        {
            area = _headRect;

            return IsShown() && _headRect.width > 0f;
        }

        /// <summary>The help's area inside the open panel (screen pixels, bottom-left origin) - only
        /// while the Help tab is fully out.</summary>
        public bool TryGetHelpArea(out Rect area)
        {
            area = _helpArea;

            return IsShown() && _open && _tab == TabEnum.Help && _shown >= _width - 1f && _helpArea.width > 0f;
        }

        /// <summary>The equipment slot of the paperdoll under a screen point, by the original's table
        /// of the inventory page (UWClickRules.InventorySpotAt) - only while the Character tab is out.</summary>
        public bool TryGetEquipSlotAt(Vector2 pointer, out UWArmorItemMap.BodySlot slot)
        {
            slot = UWArmorItemMap.BodySlot.Helmet;

            if (!IsPageOut() || !_pageRect.Contains(pointer) || !_viewRect.Contains(pointer))
                return false;

            UWPaperdollGeometry geometry = Geometry();
            RectInt page = Page(geometry);
            int x = geometry.ColumnToScreen(Mathf.FloorToInt((pointer.x - _pageRect.xMin) / _scale));
            int row = page.y + Mathf.FloorToInt((_pageRect.yMax - pointer.y) / _scale);

            // The game's own table of the inventory page (UWPaperdollGeometry.SlotAt).
            UWArmorItemMap.BodySlot? found = geometry.SlotAt(x, row);

            if (!found.HasValue)
                return false;

            slot = found.Value;
            return true;
        }

        // ------------------------------------------------- Opening and closing

        public void Open(TabEnum tab)
        {
            _open = true;
            SetTab(tab);
        }

        /// <summary>Closes the panel; a thing on the pointer goes back first (UWModernBags) unless the
        /// bags stay open and keep it. A pinned panel goes back to its Character tab.</summary>
        public override void Close()
        {
            if (!_open)
                return;

            if (Pinned)
            {
                if (_tab == TabEnum.Character)
                    return;

                SetTab(TabEnum.Character);
                return;
            }

            UWModernBags bags = Modern.Bags;

            if (bags != null && !bags.IsOpen && !bags.ReturnCursorItem())
                return;

            _open = false;

            if (_tab == TabEnum.Help && _help != null)
                _help.SetOpenFromPanel(false);
        }

        private void SetTab(TabEnum tab)
        {
            _tab = tab;

            if (_help != null)
                _help.SetOpenFromPanel(_open && tab == TabEnum.Help);
        }

        /// <summary>Pins or unpins the panel by its pin; unpinned it stays out, now as an opened panel.</summary>
        protected override void SetPinnedSetting(bool pinned)
        {
            Settings.ModernPanelPinned = pinned;
            Settings.Save();
        }

        /// <summary>The handle or the closed panel's edge opens it on the Character tab.</summary>
        protected override void OpenByClick()
        {
            Open(TabEnum.Character);
        }

        // ------------------------------------------------- Input

        private PanelKeys _keys;

        /// <summary>The panel's hotkey (UWHotkeys): Tab opens and closes its Help tab.</summary>
        private sealed class PanelKeys : UWHotkeyPort
        {
            private readonly UWModernPanel _panel;

            public PanelKeys(UWModernPanel panel)
                : base(panel.Scene)
            {
                _panel = panel;
            }

            protected override UWControls Controls => _panel._scheme != null ? _panel._scheme.Controls : null;

            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                switch (gate)
                {
                    case UWHotkeyGate.MenuOpen: return _panel.Modern.IsMenuOpen;
                    case UWHotkeyGate.KeysLocked: return Input.IsTextEntryActive;
                    case UWHotkeyGate.HelpKeys: return _panel.Scene.HelpBlocksGameKeys;
                    case UWHotkeyGate.MapVisible: return _panel.Modern.IsMapOpen;
                    case UWHotkeyGate.SetupPanel: return _panel.Scene.Screens.MenuBarHasPanel;
                    default: return false;
                }
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                if (handler != UWHotkeyHandler.TogglePanelHelp)
                    return false;

                if (_panel._open && _panel._tab == TabEnum.Help)
                    _panel.Close();
                else
                    _panel.Open(TabEnum.Help);

                return true;
            }
        }

        private void Update()
        {
            if (!IsShown())
            {
                if (_open && !Modern.IsActive)
                    GiveUp();

                _peek = false;
                return;
            }

            // Pinned: out on the Character tab. The help is left alone -
            // restored open with a save game, the check below turns to it.
            if (Pinned && !_open && !Modern.Layout.IsCharacterPageShown)
            {
                _open = true;
                _tab = TabEnum.Character;
            }

            if (Modern.IsMenuOpen || Input.IsTextEntryActive || Scene.HelpBlocksGameKeys || Modern.IsMapOpen)
                return;

            UWControls controls = _scheme.Controls;

            if (controls == null)
                return;

            // TAB: the Help tab, not with Alt (switching programs) or Shift - as the help window,
            // and not under a setup-menu panel (the Game-folder dialog, UWSetupMenu).
            // Performed, not pressed: the pad's View opens the help when HELD (UWControls). The row is
            // UWHotkeys' (its gates repeat the return above).
            if (_keys == null)
                _keys = new PanelKeys(this);

            UWHotkeys.Route(UWHotkeySite.ModernPanel, _keys);

            // The help opened elsewhere (restored with a save game): the panel shows it.
            if (UWHelpLayout.IsOpen && !(_open && _tab == TabEnum.Help))
                Open(TabEnum.Help);

            _peek = false;

            if (!Input.Pointer.HasMouse || !_scheme.IsPointerFree)
                return;

            Vector2 pointer = Input.Pointer.Position;

            UpdatePeek(pointer);

            if (IsCovered)
                return;

            // The wheel scrolls the Character tab where it does not fit.
            float wheel = Input.Pointer.Scroll.y;

            if (_open && _tab == TabEnum.Character && Mathf.Abs(wheel) > 0.01f && _viewRect.Contains(pointer))
                _scroll -= Mathf.Sign(wheel) * ScrollStep;

            if (!controls.Player.CursorDrag.WasPressedThisFrame() || Modern.Pointer.SpellHolds)
                return;

            // The pin, the handle, the closed panel's edge (UWModernDockedPanel).
            if (ClickChrome(pointer))
                return;

            // Sleep and Track beside the paperdoll's feet - not with a thing on the pointer.
            for (int foot = 0; _open && _tab == TabEnum.Character && foot < _footRects.Length; foot++)
            {
                if (!_footRects[foot].Contains(pointer) || !_viewRect.Contains(pointer)
                    || (Modern.Inventory != null && Modern.Inventory.CursorItem != null))
                    continue;

                if (foot == 0 && Modern.Session.World.CanCamp)
                    Modern.Session.World.Camp();
                else if (foot == 1 && Modern.Session.Magic.IsReady)
                    Modern.Session.World.Track();

                return;
            }

            int tab = _open ? TabAt(pointer) : -1;

            if (tab >= 0)
                SetTab((TabEnum)tab);
        }

        /// <summary>Leaving the modern scheme: the pointer goes back, the help stays as it is.</summary>
        private void GiveUp()
        {
            _open = false;
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            // Hidden with the interface (H, UWInterfaceHide) too - a pinned panel; an open one wants it back.
            if (!IsShown() || HiddenForPage() || Modern.InterfaceHide.IsHidden)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                LeftEdge = float.MaxValue;
                _panelRect = Rect.zero;
                _handleRect = Rect.zero;
                _pinRect = Rect.zero;
                _headRect = Rect.zero;
                _helpArea = Rect.zero;
                _viewRect = Rect.zero;
                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;
            // Its own size (UWModernLayout - docked, never moved).
            _scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.CharacterPanel);

            EnsureArt();

            float scale = _scale;
            float helpWidth = Mathf.Round(Mathf.Min(UWHelpLayout.MaxWidthPerHeight * Screen.height,
                Screen.width * UWHelpLayout.OverlayShare) / scale) * scale;
            float targetWidth = _tab == TabEnum.Help ? Mathf.Max(helpWidth, CharacterWidth * scale) : CharacterWidth * scale;
            // Moved in the layout editor it is a free window: no handle, no peeking, no sliding.
            bool free = Modern.Layout.IsPlaced(UWModernLayout.ElementEnum.CharacterPanel);
            float targetShown = TargetShown(targetWidth, free);
            float step = TakeSlideStep();
            bool pinned = Pinned;

            // The rows: the Help tab the screen's, the Character tab what it needs - pinned with the
            // minimap in its head when that fits too. Its top under an action bar put over it (TopLimit).
            float topLimit = free ? Screen.height - (TopMargin * scale)
                : TopLimit(Screen.width - targetWidth - (HandleWidth * scale), Screen.width, scale);
            int room = Mathf.Max(60, Mathf.FloorToInt((topLimit - (BottomMargin * scale)) / scale));

            // NO MINIMAP IN THE HEAD: the minimap is placed freely with the layout editor instead of
            // going there by itself with the panel pinned.
            _head = false;

            int targetRows = _tab == TabEnum.Help ? room : Mathf.Min(room, CharacterRows(_head));

            if (_width <= 0f)
                _width = targetWidth;

            if (_rows <= 0f)
                _rows = targetRows;

            _width = Glide(_width, targetWidth, step, 1f);
            _shown = free ? targetShown : Glide(_shown, targetShown, step, 1f);
            _rows = Glide(_rows, targetRows, step, 0.5f);

            // Whole original pixels, so the leather stays sharp; hung from the top - or, docked in the
            // Modern preset, STOOD ON THE BOTTOM (hung from the top it would end far
            // above the backpack, which still moves aside, and the room between would look wasted; at the
            // bottom it takes the backpack's corner, the backpack beside it, the minimap left free).
            int width = Mathf.Max(CharacterWidth, Mathf.RoundToInt(_width / scale));
            int height = Mathf.Max(60, Mathf.RoundToInt(_rows));
            float left = Mathf.Round(Screen.width - _shown);
            // A HANDLE MOVED ALONG THE EDGE in the layout editor: the panel opens
            // at it - its top the handle's distance above, as at the default height - kept on the screen.
            float dockHandleBottom = 0f;
            bool dockMoved = !free && Modern.Layout.TryGetDockBottom(UWModernLayout.ElementEnum.CharacterPanel,
                HandleHeight * scale, BottomMargin * scale, topLimit - (HandleHeight * scale), out dockHandleBottom);
            bool fromBottom = !free && !dockMoved && Modern.Layout.Preset == UWModernLayout.PresetEnum.Modern;
            float top = fromBottom
                ? Mathf.Round((BottomMargin + height) * scale)
                : topLimit;

            if (dockMoved)
            {
                top = Mathf.Min(top, dockHandleBottom + ((HandleHeight + HandleTop - TopMargin) * scale));
                top = Mathf.Max(top, (BottomMargin + height) * scale);
            }

            float bottom = top - (height * scale);
            float tabRise = (TabHeaderHeight - 2) * scale;

            if (free)
            {
                // Where it was put (UWModernLayout), its tab row above it kept on the screen.
                Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.CharacterPanel,
                    new Rect(Screen.width - (width * scale), bottom, width * scale, (height * scale) + tabRise));

                left = placed.x;
                bottom = placed.y;
                top = placed.yMax - tabRise;
            }

            _panelRect = free && !_open ? Rect.zero : new Rect(left, bottom, width * scale, height * scale);

            // The leather.
            LayoutBack(width, height, left, bottom);

            // The handle, out of the panel's left edge and over its frame there - not when pinned. Stood
            // on the bottom, it keeps its distance below the Character tab's top edge (the target, not
            // the gliding height), so it stays put while the panel slides and opens on the same spot.
            float handleBottom = topLimit - ((HandleTop - TopMargin + HandleHeight) * scale);

            if (dockMoved)
                handleBottom = dockHandleBottom;
            else if (fromBottom)
            {
                int characterTop = BottomMargin + Mathf.Min(room, CharacterRows(_head));

                handleBottom = Mathf.Max(BottomMargin, characterTop - (HandleTop - TopMargin) - HandleHeight) * scale;
            }
            Rect handle = new Rect(left - (HandleWidth * scale), handleBottom, HandleWidth * scale, HandleHeight * scale);

            LayoutHandle(handle, pinned, free);
            // A free window leaves the right edge to the others (the bags, the spells, the conversation).
            LeftEdge = free ? float.MaxValue : pinned ? left : handle.xMin;

            // For the layout editor: the panel as far as it is out, with its handle.
            if (free)
            {
                if (_open)
                    Modern.Layout.Report(UWModernLayout.ElementEnum.CharacterPanel,
                        new Rect(left, bottom, width * scale, (top + tabRise) - bottom));
            }
            else
            {
                Modern.Layout.Report(UWModernLayout.ElementEnum.CharacterPanel, _shown > 0.5f
                    ? Rect.MinMaxRect(Mathf.Min(left, _handleRect.width > 0f ? _handleRect.xMin : left), bottom, Screen.width, top)
                    : handle);
            }

            // The tab headers over the top edge, once the panel is out, and the pin at the right end of
            // the row (UWModernDockedPanel).
            LayoutTabRow(left, top, width, (int)_tab, pinned);

            // The help's area, inside the frame.
            _helpArea = new Rect(left + (ContentPad * scale), bottom + (ContentPad * scale),
                (width - (2 * ContentPad)) * scale, (height - (2 * ContentPad)) * scale);

            bool character = _tab == TabEnum.Character && _shown > 0.5f;

            // The minimap's place in the head, once the panel has its own width again.
            bool head = character && _open && _head && Mathf.Abs(_width - (CharacterWidth * scale)) < 1f;

            Rect headPlace = new Rect(left + (UWModernHudArt.LeatherLeft * scale),
                top - ((UWModernHudArt.LeatherTop + HeadSize) * scale), HeadSize * scale, HeadSize * scale);

            _headRect = head ? headPlace : Rect.zero;

            _viewport.gameObject.SetActive(character);

            if (character)
            {
                // The clipped view inside the frame, below the head; the content scrolls in it.
                float viewTop = top - ((_head ? HeadRows : UWModernHudArt.LeatherTop) * scale);
                float viewBottom = bottom + (UWModernHudArt.LeatherBottom * scale);
                int needed = CharacterRows(_head);
                float maxScroll = Mathf.Max(0f, needed - height);

                _scroll = Mathf.Clamp(_scroll, 0f, maxScroll);
                _viewRect = new Rect(left + (UWModernHudArt.LeatherLeft * scale), viewBottom,
                    (width - UWModernHudArt.LeatherLeft - UWModernHudArt.LeatherRight) * scale, Mathf.Max(0f, viewTop - viewBottom));
                UWUiKit.SetRect(_viewport, _viewRect.x, _viewRect.y, _viewRect.width, _viewRect.height);

                // The content keeps screen coordinates inside the view.
                _content.anchoredPosition = -_viewRect.position;

                LayoutCharacter(left, top - ((_head ? HeadRows : 0) * scale) + (_scroll * scale), width);

                // The bar: where the view lies in the whole tab.
                _scrollBar.enabled = maxScroll > 0f;

                if (maxScroll > 0f)
                {
                    float bar = _viewRect.height * (height / (float)needed);
                    float barTop = _viewRect.yMax - ((_scroll / needed) * _viewRect.height);

                    UWUiKit.SetRect(_scrollBar.rectTransform, _viewRect.xMax - (1.5f * scale), barTop - bar, Mathf.Max(2f, scale * 0.75f), bar);
                }
            }
            else
            {
                _pageRect = Rect.zero;
                _viewRect = Rect.zero;
                _scrollBar.enabled = false;
                _footRects[0] = Rect.zero;
                _footRects[1] = Rect.zero;
                _footTip.enabled = false;
            }
        }

        /// <summary>The rows the Character tab needs, the frame included - with the minimap's head
        /// or without.</summary>
        private int CharacterRows(bool head)
        {
            return UWCharacterRows.Rows(head, Geometry().Page.Height);
        }

        /// <summary>What the name was last fitted for - see LayoutCharacter.</summary>
        private string _nameFitKey;

        /// <summary>The width the name may take beside the class, in whole pixels.</summary>
        private float NameRoom(float inner, float scale)
        {
            float classWidth = string.IsNullOrEmpty(_class.text) ? 0f : _class.preferredWidth + (2f * scale);

            return Mathf.Max(0f, Mathf.Floor(inner - classWidth));
        }

        /// <summary>Makes the name smaller, down to smallest, until it fits beside the class;
        /// whether it does.</summary>
        private bool ShrinkNameToFit(float inner, int smallest, float scale)
        {
            float nameRoom = NameRoom(inner, scale);

            while (_name.fontSize > smallest && _name.preferredWidth > nameRoom)
                _name.fontSize--;

            return _name.preferredWidth <= nameRoom;
        }

        /// <summary>The Character tab, laid out from the panel's top-left corner.</summary>
        private void LayoutCharacter(float left, float top, int width)
        {
            float scale = _scale;
            DataImport data = Data();
            IUWModernArt art = Modern.Session.Art;
            int font = Mathf.Max(10, Mathf.RoundToInt(4f * scale));
            int small = Mathf.Max(9, Mathf.RoundToInt(3.4f * scale));
            float inner = (width - (2 * ContentPad)) * scale;
            float x = left + (ContentPad * scale);

            // What the tab says: UWCharacterSheet, readable (title case, "level N", "a / b").
            UWCharacterSheet sheet = Modern.Session.Character.BindSheet(_sheet);

            // Name, class and level - one line, the name on the left, the class on the right.
            string className = sheet.ClassName;
            string classLine = sheet.ClassWithLevel;
            _class.fontSize = small;
            UWUiKit.SetRect(_class.rectTransform, x, top - ((NameTop + 9) * scale), inner, 9 * scale);

            string name = sheet.Name;
            int largest = Mathf.Max(12, Mathf.RoundToInt(6f * scale));

            // A name of up to 29 characters (UWPlayerFile.MaxNameLength) may not fit
            // beside the class (below 100 % interface scale the class would cover
            // the name). The name gets smaller, down to the class line's size; still too wide, the
            // class gives way first - without the word "level", then without the class name, the
            // number stays - and only then is the name cut with "...".
            // FITTED ONCE PER CHANGE, in whole pixels (else at one window size the
            // name flips between cut and whole every frame - the measurement sits on the edge).
            string fitKey = name + "|" + classLine + "|" + Mathf.RoundToInt(inner) + "|" + small + "|" + largest;

            if (fitKey != _nameFitKey)
            {
                _nameFitKey = fitKey;
                _name.text = name;

                string level = sheet.LevelText;

                foreach (string classText in UWCharacterRows.ClassLines(classLine, className, level))
                {
                    _class.text = classText;
                    _name.fontSize = largest;

                    if (ShrinkNameToFit(inner, small, scale))
                        break;
                }

                float nameRoom = NameRoom(inner, scale);

                for (int keep = name.Length - 1; keep > 0 && _name.preferredWidth > nameRoom; keep--)
                    _name.text = name.Substring(0, keep).TrimEnd() + "...";
            }

            UWUiKit.SetRect(_name.rectTransform, x, top - ((NameTop + 9) * scale), inner, 9 * scale);

            // The page, centred - as wide as the backpack below it, which it docks onto.
            UWPaperdollGeometry geometry = Geometry();
            RectInt page = Page(geometry);
            float pageLeft = left + (((width - geometry.PageWidth) / 2) * scale);
            float pageTop = top - (PageTop * scale);

            _pageRect = new Rect(pageLeft, pageTop - (page.height * scale), geometry.PageWidth * scale,
                page.height * scale);
            _page.texture = _pageArt.Texture;
            _page.enabled = true;
            UWUiKit.SetRect(_page.rectTransform, _pageRect.x, _pageRect.y, _pageRect.width, _pageRect.height);

            // Body and armour in the classic order (UWGameUI.BuildCanvas), put together as one picture
            // and freed from the page they were painted on. On a back of the panel's own and on the
            // leather as well: the body picture is a rectangle of the page with
            // the two ring holes at its edges, and narrowed to the original's proportion they would
            // stand beside the page's own, twice on each side.
            {
                // Built anew when the body, the armour (UWPaperdollView.LookVersion) or the colour
                // help changed (so the paperdoll follows the colour filter without a string key built every frame).
                UWArtStamp figureStamp = UWVersionedTexture.Colours(art.FigureBody, art.FigureVersion);

                if (!_freeBody.IsCurrent(figureStamp))
                {
                    UWTextures textures = Data().GameData.Textures;
                    UWTexture[] pieces =
                    {
                        art.FigureSource(UWModernFigurePiece.Helmet), art.FigureSource(UWModernFigurePiece.Gloves), art.FigureSource(UWModernFigurePiece.Legs),
                        art.FigureSource(UWModernFigurePiece.Chest), art.FigureSource(UWModernFigurePiece.Boots)
                    };

                    _freeBody.Set(figureStamp, UWModernHudArt.BuildFreeFigure(textures, art.FigureBody, pieces,
                        new[]
                        {
                            ArmourAt(geometry, UWPaperdollGeometry.Helmet), ArmourAt(geometry, UWPaperdollGeometry.Gloves),
                            ArmourAt(geometry, UWPaperdollGeometry.Legs) + new Vector2Int(0, art.FigureLegsDrop),
                            ArmourAt(geometry, UWPaperdollGeometry.Chest), ArmourAt(geometry, UWPaperdollGeometry.Boots)
                        }, Modern.Filter, out _freeBodyAt));
                }

                PlaceOnPage(_armour[0], _freeBody.Texture, _freeBodyAt);

                for (int part = 1; part < _armour.Length; part++)
                    _armour[part].enabled = false;
            }

            // The things in the hands, on the shoulders and on the fingers.
            UWInventoryModel inventory = Modern.Inventory;

            _view.Refresh(inventory != null ? inventory : null, Modern.Data);

            for (int slotIndex = 0; slotIndex < geometry.IconSlots.Length; slotIndex++)
            {
                (UWArmorItemMap.BodySlot slot, float slotX, float slotY, float size) = geometry.IconSlots[slotIndex];
                UWObject item = inventory != null ? inventory.GetEquipped(slot) : null;
                UWTexture source = item != null ? item.Icon ?? item.Texture : null;
                RawImage icon = _icons[slotIndex];

                if (source == null)
                {
                    icon.enabled = false;
                    _counts[slotIndex].enabled = false;
                    continue;
                }

                Texture2D texture = GetIcon(source);
                float centreX = slotX + (size * 0.5f) - page.x + geometry.Shift;
                float centreRow = slotY + (size * 0.5f) - page.y - (size < 16f ? geometry.RingIconYOffset : 0f);

                icon.texture = texture;
                icon.enabled = true;
                UWUiKit.SetRect(icon.rectTransform, Mathf.Round(_pageRect.xMin + ((centreX - (texture.width * UWModernHudArt.PixelAspectX * 0.5f)) * scale)),
                    Mathf.Round(_pageRect.yMax - ((centreRow + (texture.height * 0.5f)) * scale)),
                    texture.width * UWModernHudArt.PixelAspectX * scale, texture.height * scale);

                // THE STACK'S COUNT at the slot's bottom right, as the classic panel and the original page show it.
                UWInventoryView.Slot handSlot = _view.Hands[slotIndex];
                Text count = _counts[slotIndex];

                count.enabled = handSlot.ShowsCount;

                if (handSlot.ShowsCount)
                {
                    float right = slotX + Mathf.Max(size, 16f) - page.x + geometry.Shift;
                    float bottomRow = slotY + Mathf.Max(size, 16f) - page.y;

                    count.text = handSlot.Count.ToString();
                    count.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                    UWUiKit.SetRect(count.rectTransform, _pageRect.xMin + (right * scale) - (40f * scale) + scale,
                        _pageRect.yMax - (bottomRow * scale) - scale, 40f * scale, 10f * scale);
                }
            }

            LayoutFootButtons();

            // A rule, the attributes, a rule, the skills - right below the page; the backpack stays
            // with the bags.
            float y = _pageRect.yMin - (3 * scale);

            SetRule(_rules[0], x, y, inner);
            y -= 3 * scale;

            float column = inner / UWCharacterRows.ValueColumns;

            for (int stat = 0; stat < _statLabels.Length; stat++)
            {
                float statX = x + (UWCharacterRows.ValueColumn(stat) * column);
                float statY = y - (UWCharacterRows.ValueLine(stat) * UWCharacterRows.ValueLineRows * scale);

                // The label read on every pass as the values are (a language switched in the game shows at
                // once; Text keeps an unchanged string as it is).
                _statLabels[stat].text = UWCharacterSheet.ValueLabel(stat);
                _statLabels[stat].fontSize = small;
                UWUiKit.SetRect(_statLabels[stat].rectTransform, statX, statY - (5 * scale), column, 5 * scale);

                _statValues[stat].text = sheet.Value(stat);
                _statValues[stat].fontSize = font;
                UWUiKit.SetRect(_statValues[stat].rectTransform, statX, statY - (11 * scale), column, 6 * scale);
            }

            y -= 26 * scale;
            SetRule(_rules[1], x, y, inner);
            y -= 3 * scale;

            _skillsHeading.text = UWText.T("hud.panel.skills");
            _skillsHeading.fontSize = font;
            UWUiKit.SetRect(_skillsHeading.rectTransform, x, y - (7 * scale), inner, 7 * scale);

            _skillPoints.text = sheet.SkillPointsText;
            _skillPoints.enabled = sheet.SkillPoints > 0;
            _skillPoints.fontSize = small;
            UWUiKit.SetRect(_skillPoints.rectTransform, x, y - (7 * scale), inner, 7 * scale);

            y -= 8 * scale;

            // Attack and Defense first, then the eighteen skills - the order of the classic list. The names are written once
            // per language, the values every time.
            float skillColumn = (inner - (2 * scale)) / 2f;
            bool newLanguage = _skillNamesLanguage != UWText.LanguageVersion;

            _skillNamesLanguage = UWText.LanguageVersion;

            for (int entry = 0; entry < _skillNames.Length; entry++)
            {
                float skillX = x + (UWCharacterRows.SkillColumn(entry) * (skillColumn + (2 * scale)));
                float skillY = y - (UWCharacterRows.SkillRow(entry) * SkillRowHeight * scale);

                if (newLanguage || string.IsNullOrEmpty(_skillNames[entry].text))
                    _skillNames[entry].text = sheet.SkillName(entry);

                _skillNames[entry].fontSize = small;
                UWUiKit.SetRect(_skillNames[entry].rectTransform, skillX, skillY, skillColumn - (4 * scale), SkillRowHeight * scale);

                _skillValues[entry].text = sheet.SkillValue(entry);
                _skillValues[entry].fontSize = small;
                UWUiKit.SetRect(_skillValues[entry].rectTransform, skillX, skillY, skillColumn - (4 * scale), SkillRowHeight * scale);
            }
        }

        /// <summary>Sleep left of the feet, Track right of them, on the page's lower corners.</summary>
        private void LayoutFootButtons()
        {
            float scale = _scale;
            float slot = UWModernHudArt.SlotSize * scale;
            float top = _pageRect.yMax - ((Geometry().FootButtonTop + UWModernHudArt.SlotSize) * scale);
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            int hovered = -1;

            for (int foot = 0; foot < 2; foot++)
            {
                float x = foot == 0
                    ? _pageRect.xMin + ((FootButtonInset + SleepExtraInset) * scale)
                    : _pageRect.xMax - ((FootButtonInset + UWModernHudArt.SlotSize) * scale);
                Rect rect = new Rect(x, top, slot, slot);

                _footRects[foot] = rect;
                // Only the picture (neither the slot circle nor a ring suits the
                // page); the name shows under the pointer.
                _footSlots[foot].enabled = false;

                UWTexture source = Data().GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, s_footObjects[foot]);
                RawImage icon = _footIcons[foot];

                icon.enabled = source != null;

                if (source != null)
                {
                    Texture2D texture = GetIcon(source);

                    // Standing on one line: each picture's lowest visible row on the same baseline
                    // (else the boots sit higher than the bedroll).
                    icon.texture = texture;
                    UWUiKit.SetRect(icon.rectTransform, rect.x + ((UWModernHudArt.SlotSize - (texture.width * UWModernHudArt.PixelAspectX)) * 0.5f * scale),
                        rect.y + ((FootBaseline - LowestVisibleRow(texture)) * scale),
                        texture.width * UWModernHudArt.PixelAspectX * scale, texture.height * scale);
                }

                if (Modern.Pointer.IsFree && rect.Contains(pointer) && _viewRect.Contains(pointer))
                    hovered = foot;
            }

            // The name over the button under the pointer.
            _footTip.enabled = hovered >= 0;

            if (hovered >= 0)
            {
                Rect rect = _footRects[hovered];

                _footTip.text = UWText.T(s_footTipIds[hovered]);
                _footTip.fontSize = Mathf.Max(9, Mathf.RoundToInt(3.8f * scale));
                UWUiKit.SetRect(_footTip.rectTransform, rect.x - (10 * scale), rect.yMax, rect.width + (20 * scale), 7 * scale);
            }
        }

        /// <summary>The row above the button's bottom that the foot pictures stand on.</summary>
        private const int FootBaseline = 3;

        private readonly Dictionary<Texture2D, int> _lowestRows = new Dictionary<Texture2D, int>();

        /// <summary>The lowest row of a picture with a visible pixel, counted from its bottom.</summary>
        private int LowestVisibleRow(Texture2D texture)
        {
            if (_lowestRows.TryGetValue(texture, out int row))
                return row;

            row = 0;

            if (texture.isReadable)
            {
                Color32[] pixels = texture.GetPixels32();
                bool found = false;

                for (int y = 0; y < texture.height && !found; y++)
                {
                    for (int x = 0; x < texture.width; x++)
                    {
                        if (pixels[(y * texture.width) + x].a > 0)
                        {
                            row = y;
                            found = true;
                            break;
                        }
                    }
                }
            }

            _lowestRows[texture] = row;
            return row;
        }

        /// <summary>
        /// THE FIGURE AT THE ORIGINAL'S PROPORTION: next to the original with its
        /// 4:3 fix the figure would look "chubbier" - the modern scheme draws square pixels, the original's are 1.2
        /// times taller than wide on the screen it was made for. The same proportion without changing
        /// the panel's height: the figure and its armour are drawn 1/1.2 as wide, around the figure's
        /// middle (FigureAxisX); the page, its circles and the things in them stay as they are.
        /// </summary>
        private const float FigureWidthFactor = UWModernHudArt.PixelAspectX;

        /// <summary>A picture of the paperdoll's figure at its place in MAIN.BYT pixels, narrowed to the
        /// original's proportion (FigureWidthFactor); an empty slot's placeholder (1 x 1) is not
        /// shown.</summary>
        private void PlaceOnPage(RawImage image, Texture2D texture, Vector2Int at)
        {
            if (texture == null || texture.width <= 1)
            {
                image.enabled = false;
                return;
            }

            UWPaperdollGeometry geometry = Geometry();
            RectInt page = Page(geometry);
            float scale = _scale;

            image.texture = texture;
            image.enabled = true;
            // Narrowed round the figure's middle (the body picture's, the game's own).
            float left = geometry.FigureAxisX + ((at.x - geometry.FigureAxisX) * FigureWidthFactor);

            UWUiKit.SetRect(image.rectTransform, _pageRect.xMin + ((left - page.x + geometry.Shift) * scale),
                _pageRect.yMax - ((at.y - page.y + texture.height) * scale),
                texture.width * scale * FigureWidthFactor, texture.height * scale);
        }

        private void SetRule(Image rule, float x, float y, float width)
        {
            UWUiKit.SetRect(rule.rectTransform, x, y, width, Mathf.Max(2f, _scale * 0.75f));
        }

        private Texture2D GetIcon(UWTexture source)
        {
            return UWIconCache.Texture(source, Modern.Filter);
        }

        private void EnsureArt()
        {
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (_pageArt.IsCurrent(stamp))
                return;

            DestroyTextures();

            UWTextures textures = Data().GameData.Textures;
            FilterMode filter = Modern.Filter;

            _handleTexture = UWModernHudArt.BuildPartLeatherTab(Modern.BackOf(UWModernLayout.ElementEnum.CharacterPanel), textures, HandleWidth + UWModernHudArt.LeatherLeft, HandleHeight, filter);
            _pageArt.Set(stamp, UWModernHudArt.BuildPartPaperdollPage(Modern.BackOf(UWModernLayout.ElementEnum.CharacterPanel), textures, filter));
            _slotTexture = UWModernActionBar.BuildRing(128, 60f, 6f);

            // The tab headers, the pin and its icon (UWModernDockedPanel).
            BuildChromeArt(textures, filter);

            _handle.texture = _handleTexture;
        }

        /// <summary>A pushpin pointing down: a gold head with a dark rim on a grey needle - also the
        /// rune panel's (UWModernRunePanel).</summary>
        internal static Texture2D BuildPinIcon(int size)
        {
            Color32[] pixels = new Color32[size * size];
            Vector2 headCentre = new Vector2(0.5f, 0.66f);
            Vector2 needleTop = new Vector2(0.5f, 0.5f);
            Vector2 needleTip = new Vector2(0.5f, 0.06f);
            Color gold = UWModernPalette.Gold;
            Color shine = new Color(1f, 0.93f, 0.72f, 1f);
            Color rim = new Color(0.16f, 0.09f, 0.04f, 1f);
            Color steel = new Color(0.8f, 0.79f, 0.76f, 1f);
            float pixel = 1f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 at = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);

                    // Distances in pixels, smoothed over one.
                    float head = (Vector2.Distance(at, headCentre) - 0.3f) / pixel;
                    float needle = (DistanceToSegment(at, needleTop, needleTip) - 0.045f) / pixel;
                    Color colour = new Color(0f, 0f, 0f, 0f);

                    // The needle with its rim, the head over it.
                    colour = Over(colour, rim, Mathf.Clamp01(0.5f - (needle - 3f)));
                    colour = Over(colour, steel, Mathf.Clamp01(0.5f - needle));
                    colour = Over(colour, rim, Mathf.Clamp01(0.5f - (head - 3f)));

                    Color fill = Color.Lerp(shine, gold, Mathf.Clamp01(Vector2.Distance(at, headCentre + new Vector2(-0.08f, 0.08f)) / 0.28f));

                    colour = Over(colour, fill, Mathf.Clamp01(0.5f - head));
                    pixels[(y * size) + x] = colour;
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, "UWModernPanel pin");
        }

        private static Color Over(Color below, Color above, float cover)
        {
            float alpha = cover + (below.a * (1f - cover));

            if (alpha <= 0f)
                return new Color(0f, 0f, 0f, 0f);

            Color colour = ((above * cover) + (below * below.a * (1f - cover))) / alpha;

            colour.a = alpha;
            return colour;
        }

        private static float DistanceToSegment(Vector2 at, Vector2 a, Vector2 b)
        {
            Vector2 line = b - a;
            float along = Mathf.Clamp01(Vector2.Dot(at - a, line) / line.sqrMagnitude);

            return Vector2.Distance(at, a + (line * along));
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern character panel", UWUiSorting.ModernCharacterPanel);

            _root = (RectTransform)_canvas.transform;

            // The tab headers, the pin, the leather and the handle (UWModernDockedPanel).
            BuildChrome(_root, new[] { "hud.panel.tab.character", "hud.panel.tab.help" }, "hud.panel.handle");
            _handle.enabled = true;

            _viewport = UWUiKit.CreateClipArea(_root, "Character view");
            _content = UWUiKit.CreateGroup(_viewport, "Character");

            _scrollBar = UWUiKit.CreateImage(_root, "Scroll bar", UWModernPalette.WithAlpha(UWModernPalette.Accent, 0.85f));
            _scrollBar.enabled = false;

            _name = UWUiKit.CreateText(_content, "Name", TextAnchor.MiddleLeft, UWModernPalette.Text);
            _class = UWUiKit.CreateText(_content, "Class", TextAnchor.MiddleRight, UWModernPalette.Dim);

            _page = UWUiKit.CreateRawImage(_content, "Paperdoll page");
            UWPixelArtUI.Apply(_page);

            _footSlots = new RawImage[2];
            _footIcons = new RawImage[2];

            for (int foot = 0; foot < 2; foot++)
            {
                _footSlots[foot] = UWUiKit.CreateRawImage(_content, s_footNames[foot]);
                _footIcons[foot] = UWUiKit.CreateRawImage(_content, s_footNames[foot] + " picture");
                UWIconPalette.ApplySmooth(_footIcons[foot]);
            }

            _footTip = UWUiKit.CreateText(_root, "Foot button name", TextAnchor.LowerCenter, UWModernPalette.Text);

            _armour = new RawImage[6];

            string[] armour = { "Body", "Helmet", "Gloves", "Legs", "Chest", "Boots" };

            for (int part = 0; part < _armour.Length; part++)
            {
                _armour[part] = UWUiKit.CreateRawImage(_content, armour[part]);
                UWPixelArtUI.Apply(_armour[part]);
            }

            _icons = new RawImage[UWPaperdollLayout.IconSlots.Length];

            for (int slot = 0; slot < _icons.Length; slot++)
            {
                _icons[slot] = UWUiKit.CreateRawImage(_content, UWPaperdollLayout.IconSlots[slot].Slot.ToString());
                UWIconPalette.ApplySmooth(_icons[slot]);
            }

            // After the icons, so the counts lie over them.
            _counts = new Text[UWPaperdollLayout.IconSlots.Length];

            for (int slot = 0; slot < _counts.Length; slot++)
            {
                _counts[slot] = UWUiKit.CreateText(_content, "Count " + UWPaperdollLayout.IconSlots[slot].Slot, TextAnchor.LowerRight,
                    UWModernPalette.HudText);
                _counts[slot].enabled = false;
            }

            _rules = new Image[2];

            for (int rule = 0; rule < _rules.Length; rule++)
                _rules[rule] = UWUiKit.CreateImage(_content, "Rule", UWModernPalette.Rule);

            string[] stats = UWCharacterSheet.ValueLabels;

            _statLabels = new Text[stats.Length];
            _statValues = new Text[stats.Length];

            for (int stat = 0; stat < stats.Length; stat++)
            {
                _statLabels[stat] = UWUiKit.CreateText(_content, stats[stat], TextAnchor.LowerLeft, UWModernPalette.Dim);
                _statLabels[stat].text = UWCharacterSheet.ValueLabel(stat);

                _statValues[stat] = UWUiKit.CreateText(_content, stats[stat] + " value", TextAnchor.UpperLeft, UWModernPalette.Text);
            }

            _skillsHeading = UWUiKit.CreateText(_content, "Skills", TextAnchor.MiddleLeft, UWModernPalette.Text);
            _skillsHeading.text = UWText.T("hud.panel.skills");
            _skillPoints = UWUiKit.CreateText(_content, "Skill points", TextAnchor.MiddleRight, UWModernPalette.Dim);

            int skills = UWCharacterSheet.SkillEntries;

            _skillNames = new Text[skills];
            _skillValues = new Text[skills];

            for (int entry = 0; entry < skills; entry++)
            {
                _skillNames[entry] = UWUiKit.CreateText(_content, "Skill", TextAnchor.MiddleLeft, UWModernPalette.Text);
                _skillValues[entry] = UWUiKit.CreateText(_content, "Skill value", TextAnchor.MiddleRight, UWModernPalette.Text);
            }
        }
    }
}
