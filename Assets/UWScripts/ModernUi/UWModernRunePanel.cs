using System.Collections.Generic;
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
    /// THE MODERN SCHEME'S RUNE PANEL: at the
    /// left edge, the mirror of the character panel (UWModernPanel) - a handle at its right edge, it
    /// peeks out near the pointer and opens on a click; Y (the key left of X, Z on an English
    /// keyboard) opens and closes it; pinned by the pin on its tab row it stays out. Escape closes it
    /// after the bags and the character panel. Nothing here frees or locks the pointer.
    ///
    ///   - RUNES: the original's rune shelf (PANELS.GR picture 1) with the runes of the bag; a click
    ///     lays a rune into the hollow below (the fourth pushes out the first, UWRuneShelfModel.Add),
    ///     the right button looks at it, the strip at the bottom clears the hollow. The hollow IS the
    ///     game's rune shelf - the classic scheme sees the same runes, the save game keeps them. A
    ///     click on it casts; dragged by it, the spell goes onto the action bar (UWModernActionBar).
    ///   - SPELLS: every rune spell circle by circle, grey what cannot be cast now (a rune missing,
    ///     above the character's circle); a click lays the runes into the hollow (as the help's list),
    ///     dragged it goes onto the action bar too.
    ///   - The Runes tab is only as tall as it needs, the Spells tab takes the rows down to the
    ///     message box; the message box moves right of the panel while it covers it (UWModernHud).
    /// </summary>
    public class UWModernRunePanel : UWModernDockedPanel
    {
        public enum TabEnum
        {
            Runes,
            Spells
        }

        public bool Pinned => Settings.ModernRunesPinned;

        /// <summary>Whether Escape has it to close: open, not pinned, and not the original's tablet alone,
        /// which is always out (else Escape would close it, it would open again the next frame and the menu
        /// would never come).</summary>
        public override bool IsClosable => _open && !Pinned && !Modern.Layout.IsRuneTabletShown;

        /// <summary>At the left edge, its handle at its right - the character panel's mirror
        /// (UWModernDockedPanel).</summary>
        protected override bool DockedLeft => true;

        protected override UWPointerLayer PointerLayer => UWPointerLayer.RunePanel;

        protected override UWModernLayout.ElementEnum Element => UWModernLayout.ElementEnum.RunePanel;

        protected override bool IsPinned => Pinned;

        /// <summary>The panel with its handle on the screen (pixels, bottom-left origin), empty while
        /// nothing of it shows.</summary>
        public Rect ScreenRect { get; private set; }

        /// <summary>The layout in original pixels (the docked panel's measures are UWModernDockedPanel's).</summary>
        private const int PanelWidth = 96;

        /// <summary>A moved handle's panel reaches down to here (original pixels), the others make room.</summary>
        private const int DockFloor = 4;

        private const int TitleTop = 4;

        /// <summary>The rune shelf picture, centred in the frame; its grid, the compartments' hit test
        /// and the clear strip are the game's page's (UWRuneTabletGeometry, the classic shelf's).</summary>
        private const int TabletLeft = 7;

        private const int TabletTop = 15;

        /// <summary>The hollow with the chosen runes below the shelf.</summary>
        private const int HollowGap = 4;

        private const int HollowWidth = 52;

        private const int HollowHeight = 20;

        private const int HollowRunePitch = 16;

        /// <summary>Below the hollow: the spell's name, its circle and a hint.</summary>
        private const int InfoRows = 3 + 9 + 8 + 8;

        private const int BottomPad = 5;

        /// <summary>The spell list.</summary>
        private const int ListTop = 17;

        private const int RowRows = UWSpellList.SpellRows;

        private const float ClickMoveThreshold = 6f;

        private static readonly Color s_hollowFill = new Color(0.14f, 0.08f, 0.03f, 0.8f);

        private Text _title;

        private Text _titleRight;

        // The Runes tab.
        private RectTransform _runesContent;

        private RawImage _tablet;

        private RawImage[] _runes;

        private Image _hollow;

        private Image[] _hollowFrame;

        private RawImage[] _hollowRunes;

        private Text _spellName;

        private Text _spellCircle;

        private Text _hint;

        // The Spells tab.
        private RectTransform _listViewport;

        private RectTransform _listContent;

        private Image _rowHighlight;

        private readonly List<ListEntry> _entries = new List<ListEntry>();

        // The spell being dragged onto the action bar.
        private Canvas _ghostCanvas;

        private RawImage _ghostBack;

        private RawImage _ghostIcon;

        private Text _ghostText;

        /// <summary>The handle, built for the backs' and colours' version with the tab, pin and ghost
        /// (EnsureArt) - its stamp says whether they are current. The leather, the tab's and the
        /// pin's pictures are UWModernDockedPanel's.</summary>
        private readonly UWVersionedTexture _handleArt = new UWVersionedTexture();

        private Texture2D _tabletTexture;

        private Texture2D _ghostTexture;

        private Texture2D[] _runeTextures;

        private TabEnum _tab = TabEnum.Runes;

        /// <summary>The spell list scrolled down this many original rows.</summary>
        private float _scroll;

        private float _listRows;

        // Screen rectangles of the last layout, for the clicks (the panel's, the handle's, the pin's
        // and the tabs' are UWModernDockedPanel's).
        private Rect _tabletRect;

        private Rect _hollowRect;

        private Rect _listRect;

        /// <summary>A press on the hollow or a list row: a click acts, a drag takes the spell to the bar.</summary>
        private int _pressSequence = -1;

        private bool _pressHollow;

        private Vector2 _pressStart;

        private bool _dragging;

        private sealed class ListEntry
        {
            /// <summary>A circle's heading (Sequence -1) or a spell.</summary>
            public int Circle;

            public int Sequence = -1;

            public UWRunicMagic.Spell Spell;

            /// <summary>A heading's mana cost, for its text.</summary>
            public int ManaCost;

            public Text Name;

            public Text Runes;

            public RawImage Icon;

            public Image Rule;

            /// <summary>Its top in original rows from the list's top, and its height.</summary>
            public int Top;

            public int Rows;
        }

        private void OnDestroy()
        {
            DestroyTextures();
        }

        private void Start()
        {
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        private void DestroyTextures()
        {
            // The tablet and the runes are shared (UWGrTextures, UWIconCache) and not ours to destroy.
            DestroyChromeArt();
            _handleArt.Release();

            if (_ghostTexture != null)
                Destroy(_ghostTexture);

            _tabletTexture = null;
            _ghostTexture = null;
            _runeTextures = null;
        }

        protected override bool IsShown()
        {
            // In Classic Wide only as the frame's tablet page (UWModernClassicFrame), never as a panel.
            return Modern.IsActive && Modern.IsShowing
                && !(Modern.Layout.IsClassic && !Modern.Layout.IsRuneTabletShown);
        }

        private DataImport Data()
        {
            return Modern.Data;
        }

        /// <summary>The running game's rune page (PANELS.GR 1): its size, the runes' places and the cells (U4c step 1).</summary>
        private UWRuneTabletGeometry Tablet()
        {
            return UWRuneTabletGeometry.Of(Modern.Data != null ? Modern.Data.GameData.Textures : null);
        }


        // ------------------------------------------------- The spells, for the panel and the bar

        /// <summary>The running game's magic (IUWModernMagic), null without a game.</summary>
        private IUWModernMagic Magic()
        {
            return Modern.Session != null ? Modern.Session.Magic : null;
        }

        /// <summary>Whether every rune of the sequence is in the bag (IUWModernMagic.HasRunes).</summary>
        private bool HasRunes(int sequence)
        {
            IUWModernMagic magic = Magic();

            return magic != null && magic.HasRunes(sequence);
        }

        /// <summary>The highest circle the character can cast: its level halved, rounded up
        /// (UWSpellCasting.CircleOf).</summary>
        private int CharacterCircle
        {
            get
            {
                IUWModernMagic magic = Magic();

                return magic != null ? magic.Circle : 0;
            }
        }

        /// <summary>The panel's grey: a spell whose runes are in the bag and whose circle the
        /// character reaches - the mana left out (UWModernUi.CastCheck).</summary>
        private bool IsCastableOnPanel(int sequence)
        {
            UWSpellCasting.CastCheckEnum check = Modern.CastCheck(sequence);

            return check == UWSpellCasting.CastCheckEnum.Ok || check == UWSpellCasting.CastCheckEnum.NotEnoughMana;
        }

        private string SpellName(int sequence)
        {
            if (Modern.Data == null || !Scene.Session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell spell))
                return string.Empty;

            return UWRunicMagic.GetName(spell, Modern.Data.GameData.Strings);
        }

        /// <summary>The runes as a short label, one per line ("In|Lor" as "In\nLor").</summary>
        public static string RuneLabel(int sequence)
        {
            return UWRunicMagic.DescribeRunes(sequence).Replace(' ', '\n');
        }

        // ------------------------------------------------- Opening and closing

        public void Open(TabEnum tab)
        {
            // Classic Wide: the frame's panel turns to the tablet, else the rune bag would not open.
            if (Modern.Layout.IsClassic)
            {
                Modern.ClassicArea.TurnTo(UWModernClassicArea.PageEnum.Runes);
                return;
            }

            _open = true;
            _tab = tab;
        }

        public override void Close()
        {
            if (Pinned)
                return;

            _open = false;
            _dragging = false;
            _pressSequence = -1;
        }

        protected override void SetPinnedSetting(bool pinned)
        {
            Settings.ModernRunesPinned = pinned;
            Settings.Save();
        }

        /// <summary>The handle or the closed panel's edge opens it on the tab it last showed.</summary>
        protected override void OpenByClick()
        {
            Open(_tab);
        }

        // ------------------------------------------------- Input

        /// <summary>How long the gamepad's left trigger is held to open the panel instead of casting.</summary>
        private const float PadCastHoldSeconds = 0.35f;

        /// <summary>The left trigger's tap and hold (UWHoldTap): the hold due PadCastHoldSeconds after
        /// the press by the unscaled clock ends the press; the trigger up before that taps.</summary>
        private readonly UWHoldTap _padCast = new UWHoldTap(PadCastHoldSeconds, UWHoldTap.PadButton);

        /// <summary>
        /// THE GAMEPAD'S LEFT TRIGGER (UWGamepad): TAPPED it casts what lies in the hollow, as F8 does in
        /// the original (UWSessionCasting.CastShelf); HELD it opens or closes the panel, which is how runes
        /// get into the hollow.
        /// </summary>
        private void UpdatePadCast(UWControls controls)
        {
            UnityEngine.InputSystem.InputAction trigger = controls.Player.PadCast;

            // While the gamepad's pointer drives, LT is its right button (the PadPointer context,
            // UWInput.PadPointerTakes).
            if (trigger.WasPressedThisFrame())
            {
                if (Input.PadPointerTakes(trigger))
                    _padCast.Cancel();
                else
                    _padCast.Press(Time.unscaledTime);

                return;
            }

            switch (_padCast.Update(trigger.IsPressed(), trigger.WasReleasedThisFrame(), Time.unscaledTime))
            {
                case UWHoldTap.ResultEnum.Hold:
                    if (Pinned)
                        return;

                    if (_open)
                        Close();
                    else
                        Open(_tab);

                    break;
                case UWHoldTap.ResultEnum.Tap:
                    if (Magic() != null && Magic().IsReady)
                        Magic().CastShelf();

                    break;
            }
        }

        /// <summary>
        /// THE CAST KEY (G): casts what lies in the hollow, the panel open, closed or not
        /// shown at all (Classic Wide without its tablet page) and the pointer locked or free - the hollow's own cast
        /// (IUWModernMagic.CastShelf), so a projectile with the pointer locked flies at the crosshair and a target spell waits
        /// for its click, as from the action bar. Each press casts once, as each click on the hollow does; the rules refuse
        /// what the original refuses. Not under a menu, a window, typing, the help, the map or a conversation. Both games.
        /// </summary>
        private void UpdateCastKey()
        {
            UWControls controls = _scheme != null ? _scheme.Controls : null;

            if (controls == null || !controls.Player.ModernCast.WasPressedThisFrame() || !Modern.IsActive || _scheme.IsWorldInputBlocked
                || Modern.IsMenuOpen || Input.IsTextEntryActive || Scene.HelpBlocksGameKeys || Modern.IsMapOpen
                || Modern.IsConversationOpen)
                return;

            IUWModernMagic magic = Magic();

            if (magic != null && magic.IsReady)
                magic.CastShelf();
        }

        private void Update()
        {
            UpdateCastKey();

            if (!IsShown())
            {
                if (_open && !Modern.IsActive)
                    _open = false;

                _peek = false;
                _dragging = false;
                _pressSequence = -1;
                return;
            }

            // The original's tablet alone (UWModernLayout.IsRuneTabletShown) is always out on its runes.
            bool tablet = Modern.Layout.IsRuneTabletShown;

            if ((Pinned || tablet) && !_open)
                _open = true;

            if (tablet)
                _tab = TabEnum.Runes;

            if (Modern.IsMenuOpen || Input.IsTextEntryActive || Scene.HelpBlocksGameKeys || Modern.IsMapOpen)
            {
                _dragging = false;
                _pressSequence = -1;
                return;
            }

            UWControls controls = _scheme.Controls;

            if (controls == null)
                return;

            if (controls.Player.ModernRunes.WasPressedThisFrame() && !Pinned && !tablet && !Modern.Layout.IsClassic)
            {
                if (_open)
                    Close();
                else
                    Open(_tab);
            }

            UpdatePadCast(controls);

            _peek = false;

            if (!Input.Pointer.HasMouse || !Modern.Pointer.IsFree)
            {
                _dragging = false;
                _pressSequence = -1;
                return;
            }

            Vector2 pointer = Input.Pointer.Position;

            UpdatePeek(pointer);

            UpdateDrag(controls, pointer);

            // A drag already begun goes on.
            if (IsCovered)
                return;

            float wheel = Input.Pointer.Scroll.y;

            if (_open && _tab == TabEnum.Spells && Mathf.Abs(wheel) > 0.01f && _listRect.Contains(pointer))
                _scroll -= Mathf.Sign(wheel) * RowRows * 2;

            bool left = controls.Player.CursorDrag.WasPressedThisFrame();
            bool right = Input.PressedUnheld(controls, UWAct.Interact);

            if (!left && !right)
                return;

            // THE TABLET TAKES NO CLICKS WHILE THE CLASSIC WIDE PANEL TURNS,
            // as the classic shelf (UWHudRunes asks UWPanelTurn.IsAtRestOn): it stands squeezed then.
            if (tablet && Modern.ClassicArea.IsTurning)
                return;

            // A thing on the pointer is not put down through the panel (UWModernBags asks Contains).
            if (Modern.Inventory != null && Modern.Inventory.CursorItem != null)
                return;

            // The pin, the handle, the closed panel's edge (UWModernDockedPanel).
            if (left && ClickChrome(pointer))
                return;

            if (!_open)
                return;

            int tab = left ? TabAt(pointer) : -1;

            if (tab >= 0)
            {
                _tab = (TabEnum)tab;
                return;
            }

            if (_tab == TabEnum.Runes)
                ClickRunes(pointer, left);
            else if (left)
                ClickSpells(pointer);
        }

        private void ClickRunes(Vector2 pointer, bool left)
        {
            IUWModernMagic runes = Magic();

            // Another input mode holds the runes (mous_in_rune, UWHudRunes.InAnotherInputMode): no
            // clearing, no rune, no look, no cast.
            if (runes == null || !runes.IsReady || runes.IsHeldByAnotherInput)
                return;

            // The clear strip at the bottom of the shelf (UWRuneTabletGeometry.IsClearStrip).
            if (left && _tabletRect.Contains(pointer)
                && Tablet().IsClearStrip((_tabletRect.yMax - pointer.y) / _scale))
            {
                runes.ClearShelf();
                return;
            }

            int rune = RuneAt(pointer);

            if (rune >= 0)
            {
                if (left)
                    runes.AddToShelf(rune);
                else
                    runes.LookAtRune(rune);

                return;
            }

            if (left && _hollowRect.Contains(pointer))
            {
                _pressSequence = UWRuneShelfModel.SequenceOf(runes.Shelf);
                _pressHollow = true;
                _pressStart = pointer;
            }
        }

        private void ClickSpells(Vector2 pointer)
        {
            ListEntry entry = EntryAt(pointer);

            if (entry == null)
                return;

            _pressSequence = entry.Sequence;
            _pressHollow = false;
            _pressStart = pointer;
        }

        /// <summary>A press on the hollow or a row: moved far enough it becomes a drag to the action
        /// bar; released in place it casts (the hollow) or lays the runes into the hollow (a row).</summary>
        private void UpdateDrag(UWControls controls, Vector2 pointer)
        {
            if (_pressSequence < 0)
                return;

            if (!_dragging && controls.Player.CursorDrag.IsPressed()
                && Vector2.Distance(pointer, _pressStart) >= ClickMoveThreshold
                && Scene.Session.RunicMagic.TryGetSpell(_pressSequence, out UWRunicMagic.Spell _))
                _dragging = true;

            if (!controls.Player.CursorDrag.WasReleasedThisFrame())
                return;

            int sequence = _pressSequence;
            bool hollow = _pressHollow;
            bool dragged = _dragging;

            _pressSequence = -1;
            _dragging = false;

            if (dragged)
            {
                UWModernActionBar bar = Modern.ActionBar;

                if (bar != null && bar.TryGetSlotAt(pointer, out int slot))
                    bar.TryBindSpell(slot, sequence);

                return;
            }

            IUWModernMagic runes = Magic();

            if (runes == null || !runes.IsReady)
                return;

            if (hollow)
            {
                if (_hollowRect.Contains(pointer))
                    runes.CastShelf();
            }
            else if (HasRunes(sequence))
            {
                runes.PutOnShelf(UWRuneShelfModel.RunesOf(sequence));
            }
        }

        /// <summary>The rune of the bag under the pointer on the tablet, at the original's pixel
        /// proportion: the tablet is the page, so the original's gapless cells lie around its
        /// compartments as on the classic shelf (UWRuneTabletGeometry.RuneCellAt).</summary>
        private int RuneAt(Vector2 pointer)
        {
            IUWModernMagic magic = Magic();

            if (magic == null || !_tabletRect.Contains(pointer))
                return -1;

            float x = (pointer.x - _tabletRect.xMin) / (_scale * UWModernHudArt.PixelAspectX);
            float y = (_tabletRect.yMax - pointer.y) / _scale;

            return Tablet().RuneCellAt(x, y, rune => magic.HasRune(rune));
        }

        private ListEntry EntryAt(Vector2 pointer)
        {
            if (!_listRect.Contains(pointer))
                return null;

            float row = ((_listRect.yMax - pointer.y) / _scale) + _scroll;

            foreach (ListEntry entry in _entries)
            {
                if (entry.Sequence >= 0 && row >= entry.Top && row < entry.Top + entry.Rows)
                    return entry;
            }

            return null;
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            // Hidden with the interface (H, UWInterfaceHide) too - a pinned panel; an open one wants it back.
            if (!IsShown() || Modern.InterfaceHide.IsHidden)
            {
                if (_canvas != null)
                {
                    _canvas.enabled = false;
                    _ghostCanvas.enabled = false;
                }

                ScreenRect = Rect.zero;
                _panelRect = Rect.zero;
                _handleRect = Rect.zero;
                _pinRect = Rect.zero;
                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;
            // Its own size (UWModernLayout - docked, never moved).
            _scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.RunePanel);

            EnsureArt();

            Modern.ClassicArea.ApplySquash(_root);

            if (Modern.Layout.IsRuneTabletShown)
            {
                LayoutTabletOnly();
                return;
            }

            float scale = _scale;
            bool pinned = Pinned;

            // The rows: down to the message box at most (UWModernHud.LeftColumnBottom); the Runes tab
            // only what it needs. With its handle moved along the edge (the own layout) DOWN TO THE
            // BOTTOM: the message box and the flasks make room beside it.
            float floor = Modern.Layout.IsDockMoved(UWModernLayout.ElementEnum.RunePanel)
                ? DockFloor * scale : Modern.Hud.LeftColumnBottom;
            // Moved in the layout editor it is a free window: no handle, no peeking, no sliding.
            bool free = Modern.Layout.IsPlaced(UWModernLayout.ElementEnum.RunePanel);
            // Its top under an action bar put over it (TopLimit).
            float topLimit = free ? Screen.height - (TopMargin * scale)
                : TopLimit(0f, (PanelWidth + HandleWidth) * scale, scale);
            int room = Mathf.Max(60, Mathf.FloorToInt((topLimit - floor) / scale));
            int targetRows = _tab == TabEnum.Runes ? Mathf.Min(room, RunesRows()) : room;
            float targetShown = TargetShown(PanelWidth * scale, free);
            float step = TakeSlideStep();

            if (_rows <= 0f)
                _rows = targetRows;

            _shown = free ? targetShown : Glide(_shown, targetShown, step, 1f);
            _rows = Glide(_rows, targetRows, step, 0.5f);

            int height = Mathf.Max(60, Mathf.RoundToInt(_rows));
            float left = Mathf.Round(_shown - (PanelWidth * scale));
            float top = topLimit;

            // A HANDLE MOVED ALONG THE EDGE in the layout editor, as the character
            // panel's: the panel opens at it, above the message box, kept on the screen.
            float dockHandleBottom = 0f;
            bool dockMoved = !free && Modern.Layout.TryGetDockBottom(UWModernLayout.ElementEnum.RunePanel,
                HandleHeight * scale, floor, topLimit - (HandleHeight * scale), out dockHandleBottom);

            if (dockMoved)
            {
                top = Mathf.Min(top, dockHandleBottom + ((HandleHeight + HandleTop - TopMargin) * scale));
                top = Mathf.Max(top, floor + (height * scale));
            }

            float bottom = top - (height * scale);
            float width = PanelWidth * scale;
            float tabRise = (TabHeaderHeight - 2) * scale;

            if (free)
            {
                // Where it was put (UWModernLayout), its tab row above it kept on the screen.
                Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.RunePanel,
                    new Rect(0f, bottom, width, (height * scale) + tabRise));

                left = placed.x;
                bottom = placed.y;
                top = placed.yMax - tabRise;
            }

            _panelRect = _shown > 0.5f ? new Rect(left, bottom, width, height * scale) : Rect.zero;

            // The leather (UWModernDockedPanel).
            LayoutBack(PanelWidth, height, left, bottom);

            // The handle out of the right edge, mirrored, over the frame there - not when pinned.
            Rect handle = new Rect(left + width, dockMoved ? dockHandleBottom : topLimit - ((HandleTop - TopMargin + HandleHeight) * scale),
                HandleWidth * scale, HandleHeight * scale);

            LayoutHandle(handle, pinned, free);

            // The tab headers and the pin over the top edge, once the panel is out (UWModernDockedPanel).
            LayoutTabRow(left, top, PanelWidth, (int)_tab, pinned);

            ScreenRect = free
                ? (_panelRect.width > 0f ? Rect.MinMaxRect(_panelRect.xMin, _panelRect.yMin, _panelRect.xMax, top + tabRise) : Rect.zero)
                : _panelRect.width > 0f
                ? Rect.MinMaxRect(_panelRect.xMin, Mathf.Min(_panelRect.yMin, handle.yMin), handle.xMax, top + (7 * scale))
                : handle;

            if (ScreenRect.width > 0f)
                Modern.Layout.Report(UWModernLayout.ElementEnum.RunePanel, ScreenRect);

            // The title row and the tab's content.
            bool content = _shown > 0.5f;
            float innerX = left + (ContentPad * scale);
            float inner = (PanelWidth - (2 * ContentPad)) * scale;
            int font = Mathf.Max(10, Mathf.RoundToInt(4.4f * scale));
            int small = Mathf.Max(9, Mathf.RoundToInt(3.4f * scale));

            _title.enabled = content;
            _titleRight.enabled = content;
            _title.fontSize = Mathf.Max(11, Mathf.RoundToInt(5.2f * scale));
            _titleRight.fontSize = small;
            UWUiKit.SetRect(_title.rectTransform, innerX, top - ((TitleTop + 9) * scale), inner, 9 * scale);
            UWUiKit.SetRect(_titleRight.rectTransform, innerX, top - ((TitleTop + 9) * scale), inner - scale, 9 * scale);

            _runesContent.gameObject.SetActive(content && _tab == TabEnum.Runes);
            _listViewport.gameObject.SetActive(content && _tab == TabEnum.Spells);
            _tabletRect = Rect.zero;
            _hollowRect = Rect.zero;
            _listRect = Rect.zero;

            if (content && _tab == TabEnum.Runes)
                LayoutRunes(left, top, font, small);
            else if (content)
                LayoutSpells(left, top, bottom, font, small);

            LayoutGhost();
        }

        /// <summary>Where the panel would open with its handle at this bottom (the Runes tab): the layout
        /// editor's outline while the handle is dragged.</summary>
        public Rect OpenRectAtHandle(float handleBottom)
        {
            float scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.RunePanel);
            float floor = DockFloor * scale;
            int room = Mathf.Max(60, Mathf.FloorToInt((Screen.height - (TopMargin * scale) - floor) / scale));
            float height = Mathf.Min(room, RunesRows()) * scale;
            float top = Mathf.Min(Screen.height - (TopMargin * scale), handleBottom + ((HandleHeight + HandleTop - TopMargin) * scale));

            top = Mathf.Max(top, floor + height);

            return new Rect(0f, top - height, PanelWidth * scale, height);
        }

        /// <summary>The rows the Runes tab needs, the frame included.</summary>
        private int RunesRows()
        {
            return TabletTop + Tablet().PageHeight + HollowGap + HollowHeight + InfoRows + BottomPad;
        }

        /// <summary>
        /// THE ORIGINAL'S RUNE TABLET ALONE (Classic+): only the page with the runes of the bag, where the layout
        /// editor puts it (UWModernLayout.ElementEnum.RuneTablet; by default at the right edge, at mid
        /// height) - no leather, handle, tabs, pin, hollow or list; its clicks are the Runes tab's
        /// (ClickRunes: a rune onto the shelf, the right button looks, the clear area empties it).
        /// </summary>
        private void LayoutTabletOnly()
        {
            // Its own element's size, not the rune panel's.
            _scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.RuneTablet);

            float scale = _scale;
            UWRuneTabletGeometry tablet = Tablet();
            float width = tablet.PageWidth * scale * UWModernHudArt.PixelAspectX;
            float height = tablet.PageHeight * scale;
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.RuneTablet,
                new Rect(Screen.width - width - (4f * scale), (Screen.height - height) * 0.5f, width, height));

            Modern.Layout.Report(UWModernLayout.ElementEnum.RuneTablet, placed);

            _back.enabled = false;
            _handle.enabled = false;
            _handleText.enabled = false;
            _pin.enabled = false;
            _pinIcon.enabled = false;
            _title.enabled = false;
            _titleRight.enabled = false;

            for (int tab = 0; tab < _tabBacks.Length; tab++)
            {
                _tabBacks[tab].enabled = false;
                _tabTexts[tab].enabled = false;
                _tabRects[tab] = Rect.zero;
            }

            _handleRect = Rect.zero;
            _pinRect = Rect.zero;
            _hollowRect = Rect.zero;
            _listRect = Rect.zero;
            _runesContent.gameObject.SetActive(true);
            _listViewport.gameObject.SetActive(false);
            ShowHollow(false);

            _panelRect = placed;
            ScreenRect = placed;
            PlaceTablet(placed);
            LayoutGhost();
        }

        /// <summary>The hollow, its frame, runes and the spell's lines - not with the tablet alone.</summary>
        private void ShowHollow(bool shown)
        {
            _hollow.enabled = shown;

            foreach (Image line in _hollowFrame)
                line.enabled = shown;

            if (!shown)
            {
                foreach (RawImage rune in _hollowRunes)
                    rune.enabled = false;
            }

            _spellName.enabled = shown;
            _spellCircle.enabled = shown;
            _hint.enabled = shown;
        }

        /// <summary>The tablet at a rect and the runes of the bag on it; how many there are.</summary>
        private int PlaceTablet(Rect rect)
        {
            float scale = _scale;
            IUWModernMagic magic = Magic();
            UWRuneTabletGeometry tablet = Tablet();
            int ownedCount = 0;

            _tabletRect = rect;
            UWUiKit.SetRect(_tablet.rectTransform, _tabletRect.x, _tabletRect.y, _tabletRect.width, _tabletRect.height);

            for (int rune = 0; rune < _runes.Length; rune++)
            {
                bool owned = magic != null && magic.HasRune(rune);
                Texture2D texture = _runeTextures[rune];

                if (owned)
                    ownedCount++;

                _runes[rune].enabled = owned && texture != null;

                if (!_runes[rune].enabled)
                    continue;

                float x = _tabletRect.xMin + (tablet.SlotLeft(rune) * scale * UWModernHudArt.PixelAspectX);
                float rowTop = _tabletRect.yMax - (tablet.SlotTop(rune) * scale);

                UWUiKit.SetRect(_runes[rune].rectTransform, x, rowTop - (texture.height * scale),
                    texture.width * scale * UWModernHudArt.PixelAspectX, texture.height * scale);
            }

            return ownedCount;
        }

        private void LayoutRunes(float left, float top, int font, int small)
        {
            float scale = _scale;
            IUWModernMagic runes = Magic();

            _title.text = UWText.T("hud.runes.title");
            ShowHollow(true);

            // The shelf with the runes of the bag.
            // At the original's pixel proportion (UWModernHudArt.PixelAspectX), in the middle of its place; the second
            // game's page is narrower than the first game's the panel was laid out for, and stands in the middle too.
            UWRuneTabletGeometry tablet = Tablet();
            float tabletLeft = TabletLeft + ((UWTextures.PanelWidth - tablet.PageWidth) * 0.5f)
                + (tablet.PageWidth * (1f - UWModernHudArt.PixelAspectX) * 0.5f);
            int owned = PlaceTablet(new Rect(left + (tabletLeft * scale),
                top - ((TabletTop + tablet.PageHeight) * scale), tablet.PageWidth * scale * UWModernHudArt.PixelAspectX,
                tablet.PageHeight * scale));

            _titleRight.text = UWText.F("hud.runes.owned", owned, _runes.Length);

            // The hollow with the chosen runes.
            float hollowTop = top - ((TabletTop + tablet.PageHeight + HollowGap) * scale);

            _hollowRect = new Rect(left + (((PanelWidth - HollowWidth) / 2) * scale), hollowTop - (HollowHeight * scale),
                HollowWidth * scale, HollowHeight * scale);
            UWUiKit.SetRect(_hollow.rectTransform, _hollowRect.x, _hollowRect.y, _hollowRect.width, _hollowRect.height);

            IReadOnlyList<int> shelf = runes != null && runes.IsReady ? runes.Shelf : null;
            int sequence = UWRuneShelfModel.SequenceOf(shelf);
            bool isSpell = Scene.Session.RunicMagic.TryGetSpell(sequence, out UWRunicMagic.Spell spell);
            bool hover = Input.Pointer.HasMouse && Modern.Pointer.IsFree && _hollowRect.Contains(Input.Pointer.Position);

            for (int at = 0; at < _hollowRunes.Length; at++)
            {
                int rune = shelf != null && at < shelf.Count ? shelf[at] : -1;
                Texture2D texture = rune >= 0 && rune < _runeTextures.Length ? _runeTextures[rune] : null;

                _hollowRunes[at].enabled = texture != null;

                if (texture != null)
                {
                    _hollowRunes[at].texture = texture;
                    UWUiKit.SetRect(_hollowRunes[at].rectTransform,
                        _hollowRect.x + ((3 + (at * HollowRunePitch) + (texture.width * (1f - UWModernHudArt.PixelAspectX) * 0.5f)) * scale),
                        _hollowRect.yMax - ((3 + texture.height) * scale), texture.width * scale * UWModernHudArt.PixelAspectX, texture.height * scale);
                }
            }

            // The frame: gold under the pointer when it holds a spell - take it by it.
            Color frame = isSpell && (hover || _dragging) ? UWModernPalette.Gold : UWModernPalette.Rule;

            SetFrame(_hollowFrame, _hollowRect, frame);

            // The spell's name, circle and mana, and what to do with it.
            float infoTop = _hollowRect.yMin - (3 * scale);
            float width = PanelWidth * scale;
            int circle = CharacterCircle;

            _spellName.fontSize = font;
            _spellCircle.fontSize = small;
            _hint.fontSize = small;

            // A spell the manual does not name and the character has not learned (GitHub issue 19):
            // the hollow does not give it away - no name, no circle, as the classic scheme says
            // nothing either; it can still be cast and so found.
            if (isSpell && !KnowsSpell(spell))
            {
                _spellName.text = "?";
                _spellName.color = UWModernPalette.Grey;
                _spellCircle.text = string.Empty;
                _hint.text = UWText.T("hud.runes.try_cast");
            }
            else if (isSpell)
            {
                bool castable = IsCastableOnPanel(sequence);

                _spellName.text = SpellName(sequence);
                _spellName.color = castable ? UWModernPalette.Text : UWModernPalette.Grey;
                _spellCircle.text = UWText.F("hud.runes.circle", Scene.Session.RunicMagic.CircleOf(spell), Scene.Session.RunicMagic.ManaCostOf(spell));
                _hint.text = Scene.Session.RunicMagic.CircleOf(spell) > circle ? UWText.T("hud.runes.above_circle") : UWText.T("hud.runes.drag_or_cast");
            }
            else
            {
                _spellName.text = shelf != null && shelf.Count > 0 ? UWText.T("hud.runes.not_a_spell") : UWText.T("hud.runes.none_chosen");
                _spellName.color = UWModernPalette.Grey;
                _spellCircle.text = string.Empty;
                _hint.text = UWText.T("hud.runes.click_runes");
            }

            UWUiKit.SetRect(_spellName.rectTransform, left, infoTop - (9 * scale), width, 9 * scale);
            UWUiKit.SetRect(_spellCircle.rectTransform, left, infoTop - (16 * scale), width, 7 * scale);
            UWUiKit.SetRect(_hint.rectTransform, left, infoTop - (24 * scale), width, 7 * scale);
        }

        private void LayoutSpells(float left, float top, float bottom, int font, int small)
        {
            float scale = _scale;
            int circle = CharacterCircle;

            _title.text = UWText.T("hud.spells.title");
            _titleRight.text = circle > 0 ? UWText.F("hud.spells.up_to_circle", circle) : string.Empty;

            // The list follows what the character knows (GitHub issue 19): built anew when the hidden spells it
            // shows changed - learned, a rune for Curse taken, the Gameplay option switched.
            int shown = ShownHiddenSpells();

            if (_entries.Count > 0 && shown != _entriesShown)
                ClearEntries();

            if (_entries.Count == 0)
            {
                _entriesShown = shown;
                BuildEntries();
            }

            RelabelEntries();

            _listRect = new Rect(left + (UWModernHudArt.LeatherLeft * scale), bottom + (UWModernHudArt.LeatherBottom * scale),
                (PanelWidth - UWModernHudArt.LeatherLeft - UWModernHudArt.LeatherRight) * scale,
                top - (ListTop * scale) - (bottom + (UWModernHudArt.LeatherBottom * scale)));
            UWUiKit.SetRect(_listViewport, _listRect.x, _listRect.y, _listRect.width, Mathf.Max(0f, _listRect.height));

            float viewRows = _listRect.height / scale;

            _scroll = Mathf.Clamp(_scroll, 0f, Mathf.Max(0f, _listRows - viewRows));

            float contentTop = _listRect.height;
            float inner = _listRect.width;
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            ListEntry hovered = Modern.Pointer.IsFree ? EntryAt(pointer) : null;

            _rowHighlight.enabled = false;

            foreach (ListEntry entry in _entries)
            {
                float entryTop = contentTop - ((entry.Top - _scroll) * scale);
                bool visible = entryTop > -entry.Rows * scale && entryTop - (entry.Rows * scale) < _listRect.height;

                entry.Name.enabled = visible;

                if (entry.Runes != null)
                    entry.Runes.enabled = visible;

                if (entry.Rule != null)
                    entry.Rule.enabled = visible;

                if (!visible)
                {
                    if (entry.Icon != null)
                        entry.Icon.enabled = false;

                    continue;
                }

                float x = 2 * scale;

                if (entry.Sequence < 0)
                {
                    entry.Name.fontSize = small;
                    entry.Name.color = entry.Circle <= circle ? UWModernPalette.Dim : UWModernPalette.Grey;
                    UWUiKit.SetRect(entry.Name.rectTransform, x, entryTop - (8 * scale), inner, 7 * scale);
                    UWUiKit.SetRect(entry.Rule.rectTransform, x, entryTop - (9 * scale), inner - (4 * scale), Mathf.Max(2f, scale * 0.5f));
                    continue;
                }

                bool castable = IsCastableOnPanel(entry.Sequence);
                float textX = 13 * scale;

                entry.Name.fontSize = small + 1;
                entry.Name.color = castable ? UWModernPalette.Text : UWModernPalette.Grey;
                UWUiKit.SetRect(entry.Name.rectTransform, textX, entryTop - (6.5f * scale), inner - textX, 6 * scale);

                entry.Runes.fontSize = Mathf.Max(8, small - 1);
                entry.Runes.color = castable ? UWModernPalette.RunesText : UWModernPalette.Grey;
                UWUiKit.SetRect(entry.Runes.rectTransform, textX, entryTop - (11.5f * scale), inner - textX, 5 * scale);

                if (entry.Icon != null)
                {
                    entry.Icon.enabled = true;
                    entry.Icon.color = castable ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f);
                    UWUiKit.SetRect(entry.Icon.rectTransform, x + (9 * (1f - UWModernHudArt.PixelAspectX) * 0.5f * scale), entryTop - (10.5f * scale), 9 * scale * UWModernHudArt.PixelAspectX,
                        9 * scale);
                }

                if (entry == hovered || (_dragging && !_pressHollow && entry.Sequence == _pressSequence))
                {
                    _rowHighlight.enabled = true;
                    UWUiKit.SetRect(_rowHighlight.rectTransform, scale, entryTop - (RowRows * scale), inner - (2 * scale), RowRows * scale);
                }
            }
        }

        /// <summary>The language the list's headings and spell names were written in (UWText.LanguageVersion).</summary>
        private int _entriesLanguage = -1;

        /// <summary>The circles' headings and the spells' names (block 6) written anew when the language
        /// changed - at the first layout after the list was built, and after a language switched while
        /// the game runs.</summary>
        private void RelabelEntries()
        {
            DataImport data = Data();

            if (_entriesLanguage == UWText.LanguageVersion || data == null)
                return;

            _entriesLanguage = UWText.LanguageVersion;

            foreach (ListEntry entry in _entries)
            {
                if (entry.Name == null)
                    continue;

                entry.Name.text = entry.Sequence < 0 ? UWText.F("hud.runes.circle", entry.Circle, entry.ManaCost)
                    : UWRunicMagic.GetName(entry.Spell, data.GameData.Strings);
            }
        }

        /// <summary>The hidden spells (UWKnowledgeSources.HiddenSpells) the list built last shows, as bits.</summary>
        private int _entriesShown = -1;

        /// <summary>Which of the spells the manual does not name the list shows now, as bits: all of them with
        /// the Gameplay window's "Show every mantra and spell" or in the second game, else those the character
        /// knows (UWKnowledge, GitHub issue 19).</summary>
        private int ShownHiddenSpells()
        {
            IUWModernMagic magic = Magic();

            return magic != null ? magic.ShownHiddenSpells : (1 << UWKnowledgeSources.HiddenSpells.Length) - 1;
        }

        /// <summary>Whether the character knows this spell now (ShownHiddenSpells asked afresh, not the list's
        /// last build): every spell the manual names, the others once learned or with "Show every".</summary>
        private bool KnowsSpell(UWRunicMagic.Spell spell)
        {
            return UWSpellList.Shows(spell, ShownHiddenSpells());
        }

        /// <summary>The list's entries away, to be built anew.</summary>
        private void ClearEntries()
        {
            foreach (ListEntry entry in _entries)
            {
                if (entry.Name != null) Destroy(entry.Name.gameObject);
                if (entry.Runes != null) Destroy(entry.Runes.gameObject);
                if (entry.Icon != null) Destroy(entry.Icon.gameObject);
                if (entry.Rule != null) Destroy(entry.Rule.gameObject);
            }

            _entries.Clear();
        }

        /// <summary>The list's entries from the core's (UWSpellList): a text and a rule for a
        /// circle's heading, a name, the runes and an icon for a spell, in the list's order.</summary>
        private void BuildEntries()
        {
            // The texts follow at once (RelabelEntries).
            _entriesLanguage = -1;

            List<UWSpellList.Entry> models = UWSpellList.Build(Scene.Session.RunicMagic, _entriesShown, out int listRows);

            foreach (UWSpellList.Entry model in models)
            {
                if (model.IsHeading)
                {
                    ListEntry header = new ListEntry { Circle = model.Circle, ManaCost = model.ManaCost, Top = model.Top, Rows = model.Rows };

                    header.Name = UWUiKit.CreateText(_listContent, "Circle", TextAnchor.LowerLeft, UWModernPalette.Dim);
                    header.Rule = UWUiKit.CreateImage(_listContent, "Rule", UWModernPalette.Rule);
                    _entries.Add(header);
                    continue;
                }

                UWRunicMagic.Spell spell = model.Spell;
                ListEntry entry = new ListEntry
                {
                    Circle = model.Circle,
                    Sequence = model.Sequence,
                    Spell = spell,
                    Top = model.Top,
                    Rows = model.Rows
                };

                entry.Name = UWUiKit.CreateText(_listContent, "Spell", TextAnchor.MiddleLeft, UWModernPalette.Text);
                entry.Runes = UWUiKit.CreateText(_listContent, "Runes", TextAnchor.MiddleLeft, UWModernPalette.RunesText);
                entry.Runes.text = UWRunicMagic.DescribeRunes(spell.RuneSequence);

                UWTexture icon = Modern.SpellPicture(spell.RuneSequence);

                if (icon != null)
                {
                    entry.Icon = UWUiKit.CreateRawImage(_listContent, "Icon");
                    entry.Icon.texture = GetIcon(icon);
                    UWIconPalette.ApplySmooth(entry.Icon);
                }

                _entries.Add(entry);
            }

            _listRows = listRows;
            _rowHighlight.transform.SetAsFirstSibling();
        }

        /// <summary>The spell being dragged follows the pointer: its picture, else its runes.</summary>
        private void LayoutGhost()
        {
            bool show = _dragging && _pressSequence >= 0 && Input.Pointer.HasMouse;

            _ghostCanvas.enabled = show;

            if (!show)
                return;

            float scale = _scale;
            float slot = UWModernHudArt.SlotSize * scale;
            Vector2 pointer = Input.Pointer.Position;
            UWTexture icon = Modern.SpellPicture(_pressSequence);

            UWUiKit.SetRect(_ghostBack.rectTransform, pointer.x - (slot * 0.5f), pointer.y - (slot * 0.5f), slot, slot);

            _ghostIcon.enabled = icon != null;
            _ghostText.enabled = icon == null;

            if (icon != null)
            {
                Texture2D texture = GetIcon(icon);

                _ghostIcon.texture = texture;
                UWUiKit.SetRect(_ghostIcon.rectTransform, pointer.x - (texture.width * scale * UWModernHudArt.PixelAspectX * 0.5f),
                    pointer.y - (texture.height * scale * 0.5f), texture.width * scale * UWModernHudArt.PixelAspectX, texture.height * scale);
            }
            else
            {
                _ghostText.text = RuneLabel(_pressSequence);
                _ghostText.fontSize = Mathf.Max(9, Mathf.RoundToInt(3.6f * scale));
                UWUiKit.SetRect(_ghostText.rectTransform, pointer.x - (slot * 0.5f), pointer.y - (slot * 0.5f), slot, slot);
            }
        }

        private void SetFrame(Image[] lines, Rect rect, Color colour)
        {
            float thickness = Mathf.Max(2f, _scale * 0.6f);

            UWUiKit.SetRect(lines[0].rectTransform, rect.xMin - thickness, rect.yMax, rect.width + (2 * thickness), thickness);
            UWUiKit.SetRect(lines[1].rectTransform, rect.xMin - thickness, rect.yMin - thickness, rect.width + (2 * thickness), thickness);
            UWUiKit.SetRect(lines[2].rectTransform, rect.xMin - thickness, rect.yMin, thickness, rect.height);
            UWUiKit.SetRect(lines[3].rectTransform, rect.xMax, rect.yMin, thickness, rect.height);

            foreach (Image line in lines)
                line.color = colour;
        }

        private Texture2D GetIcon(UWTexture source)
        {
            return UWIconCache.Texture(source, Modern.Filter);
        }

        private void EnsureArt()
        {
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (_handleArt.IsCurrent(stamp) && _tabletTexture != null)
                return;

            DestroyTextures();

            // The list's icons were built with the old colours.
            foreach (ListEntry entry in _entries)
            {
                if (entry.Icon != null)
                    entry.Icon.texture = GetIcon(Modern.SpellPicture(entry.Sequence));
            }

            DataImport data = Data();
            UWTextures textures = data.GameData.Textures;
            FilterMode filter = Modern.Filter;

            _handleArt.Set(stamp, UWModernHudArt.BuildPartLeatherTab(Modern.BackOf(UWModernLayout.ElementEnum.RunePanel), textures,
                HandleWidth + UWModernHudArt.LeatherLeft, HandleHeight, filter));

            // The tab headers, the pin and its icon (UWModernDockedPanel).
            BuildChromeArt(textures, filter);
            _ghostTexture = UWModernHudArt.BuildPartSlot(Modern.BackOf(UWModernLayout.ElementEnum.RunePanel), textures, filter);

            // The original's rune tablet (PANELS.GR 1), its transparent pixels keeping their colours;
            // it follows the colour help in place (UWGrTextures). The second game's every pixel opaque, as its classic
            // page draws it: else the clear button's dark frame would show through.
            _tabletTexture = UWGrTextures.Get(textures, UWTexture.TextureTypes.PANELS, 1, filter,
                Tablet().TabletOpaque ? UWGrTextures.ModeEnum.Opaque : UWGrTextures.ModeEnum.Colours);

            _runeTextures = new Texture2D[_runes.Length];

            for (int rune = 0; rune < _runeTextures.Length; rune++)
            {
                UWTexture source = textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, Magic().RuneObject(rune));

                _runeTextures[rune] = UWIconCache.Texture(source, filter);
                _runes[rune].texture = _runeTextures[rune];
            }

            _handle.texture = _handleArt.Texture;
            _tablet.texture = _tabletTexture;
            _tablet.enabled = _tabletTexture != null;
            _ghostBack.texture = _ghostTexture;
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern rune panel", UWUiSorting.ModernRunePanel);

            // Everything in a content group, which the classic frame's panel turn squeezes
            // (UWModernClassicArea.ApplySquash).
            _root = UWUiKit.CreateGroup(_canvas.transform, "Content");
            _root.sizeDelta = Vector2.zero;

            // The tab headers, the pin, the leather and the handle, mirrored (UWModernDockedPanel).
            BuildChrome(_root, new[] { "hud.runes.tab.runes", "hud.runes.tab.spells" }, "hud.runes.handle");

            _title = UWUiKit.CreateText(_root, "Title", TextAnchor.MiddleLeft, UWModernPalette.Text);
            _titleRight = UWUiKit.CreateText(_root, "Title right", TextAnchor.MiddleRight, UWModernPalette.Dim);

            // The Runes tab.
            _runesContent = UWUiKit.CreateGroup(_root, "Runes");
            _tablet = UWUiKit.CreateRawImage(_runesContent, "Rune shelf");
            UWPixelArtUI.Apply(_tablet);

            _runes = new RawImage[Magic().RuneCount];

            for (int rune = 0; rune < _runes.Length; rune++)
            {
                _runes[rune] = UWUiKit.CreateRawImage(_runesContent, UWRunicMagic.RuneNames[rune]);
                UWIconPalette.ApplySmooth(_runes[rune]);
            }

            _hollow = UWUiKit.CreateImage(_runesContent, "Hollow", s_hollowFill);
            _hollowFrame = new Image[4];

            for (int line = 0; line < _hollowFrame.Length; line++)
                _hollowFrame[line] = UWUiKit.CreateImage(_runesContent, "Frame", UWModernPalette.Rule);

            _hollowRunes = new RawImage[UWRuneShelfModel.Capacity];

            for (int at = 0; at < _hollowRunes.Length; at++)
            {
                _hollowRunes[at] = UWUiKit.CreateRawImage(_runesContent, "Chosen rune");
                UWIconPalette.ApplySmooth(_hollowRunes[at]);
            }

            _spellName = UWUiKit.CreateText(_runesContent, "Spell", TextAnchor.MiddleCenter, UWModernPalette.Text);
            _spellCircle = UWUiKit.CreateText(_runesContent, "Circle", TextAnchor.MiddleCenter, UWModernPalette.Dim);
            _hint = UWUiKit.CreateText(_runesContent, "Hint", TextAnchor.MiddleCenter, UWModernPalette.Dim);

            // The Spells tab: a clipped viewport with the rows inside.
            _listViewport = UWUiKit.CreateClipArea(_root, "Spell list");

            _listContent = UWUiKit.CreateGroup(_listViewport, "Rows");
            _rowHighlight = UWUiKit.CreateImage(_listContent, "Hover", UWModernPalette.WithAlpha(UWModernPalette.Gold, 0.18f));

            // The dragged spell over everything, the action bar included.
            _ghostCanvas = UWUiKit.CreateLayerCanvas(_root, "Dragged spell", UWUiSorting.ModernRuneGhost);

            RectTransform ghostRect = (RectTransform)_ghostCanvas.transform;
            ghostRect.anchorMin = Vector2.zero;
            ghostRect.anchorMax = Vector2.zero;
            ghostRect.pivot = Vector2.zero;

            _ghostBack = UWUiKit.CreateRawImage(ghostRect, "Slot", true);
            _ghostBack.color = new Color(1f, 1f, 1f, 0.85f);
            UWPixelArtUI.Apply(_ghostBack);
            _ghostIcon = UWUiKit.CreateRawImage(ghostRect, "Icon");
            UWIconPalette.ApplySmooth(_ghostIcon);
            _ghostText = UWUiKit.CreateText(ghostRect, "Runes", TextAnchor.MiddleCenter, UWModernPalette.RunesText);
            _ghostCanvas.enabled = false;
        }
    }
}
