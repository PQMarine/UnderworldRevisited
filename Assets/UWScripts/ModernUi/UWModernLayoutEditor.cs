using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE LAYOUT EDITOR: "Edit layout"
    /// in the game menu opens it -
    /// the game menu's Layout page, so the world stands still and the other windows take no clicks
    /// (UWModernHud.IsOpen). Over the HUD:
    ///
    ///   - every part of UWModernLayout that shows gets a gold frame, its name on a tag, its size in
    ///     percent and a handle at its bottom right corner;
    ///   - the LEFT BUTTON drags a part (snapping to the screen's edges and centre and to the other
    ///     parts' edges and centres, a blue guide showing where), on its handle it sizes the part;
    ///   - the WHEEL over a part sizes it in steps of 10 %, the RIGHT BUTTON puts it back as it was;
    ///   - THE STONE SHELF has a grip on its left and right edge: dragged like a window's edge, it
    ///     widens or narrows the shelf in its own pixels, up to the whole screen, the other edge
    ///     staying where it is;
    ///   - THE POINTER shows what a press does (Kenney's arrows): left-right
    ///     over the shelf's grips, four ways over a part to move;
    ///   - THE PANELS move like the rest and are free windows then (UWModernLayout); the right
    ///     button docks them again. A closed panel grabbed by its handle opens for the drag, so it
    ///     does not vanish when it becomes free, and closes again with the
    ///     editor. The minimap does not dock into the character panel's head: placed freely it can sit
    ///     wherever one wants it.
    ///   - THE EDITOR'S WINDOW (ordinary controls in the menu bar's look, see
    ///     the section "The editor's window"): a short
    ///     help, the UI SIZE with its - and + (it is the base all the parts' sizes multiply, and sizes
    ///     the boxes and menus that are no parts), Panels out or in, Dialog on or off (the conversation's
    ///     preview with sample text), Snap on or off, Reset all, Done, and below them the inspector of
    ///     the selected part; Escape goes back to the game menu.
    ///
    /// A PRESET AS A STARTING POINT, SAVED ONLY ON LEAVING: "Preset" in the window
    /// chooses what is edited - Custom (the own layout as saved), Modern or Classic Modular (their
    /// places and switches copied into the own layout, to change from there). Nothing is written while
    /// the editor is open (UWUserSettings.SaveSuspended); leaving it with changes asks to save them or to
    /// throw them away, which puts the own layout back as it was (a snapshot taken on opening). Classic
    /// Wide cannot be a starting point: its frame is no part of the own layout.
    ///
    /// WHAT IS EDITED SHOWS: the bags open while the editor is open (they would shut with the Escape that
    /// leads to the menu), and "Panels: out" slides the character panel (Character tab) and the rune panel
    /// out - by default they stay in, as the minimap hides behind the open character panel. Both go back as
    /// they were.
    /// </summary>
    public partial class UWModernLayoutEditor : UWSceneBehaviour
    {
        private static readonly Color s_goldDim = UWModernPalette.WithAlpha(UWModernPalette.Gold, 0.6f);

        private static readonly Color s_guide = new Color(0.47f, 0.78f, 1f, 0.9f);

        private Canvas _canvas;

        private readonly Image[][] _lines = new Image[UWModernLayout.ElementCount][];

        private readonly Image[] _tags = new Image[UWModernLayout.ElementCount];

        private readonly Text[] _tagTexts = new Text[UWModernLayout.ElementCount];

        private readonly Image[] _handles = new Image[UWModernLayout.ElementCount];

        private readonly Text[] _percents = new Text[UWModernLayout.ElementCount];

        private readonly Rect[] _handleRects = new Rect[UWModernLayout.ElementCount];

        private Image _guideLineX;

        private Image _guideLineY;

        // --- What the editor opened, to give back
        private bool _wasEditing;

        private bool _openedBags;

        private bool _panelsOut;

        private bool _characterWasOpen;

        private UWModernPanel.TabEnum _characterTab;

        private bool _runesWereOpen;

        private bool _snap = true;

        // --- The drag
        private int _dragged = -1;

        private bool _sizing;

        /// <summary>A collapsed docked panel's handle dragged along its edge: only up
        /// and down, the panel stays docked (UWModernLayout.MoveDock).</summary>
        private bool _docking;

        /// <summary>While a handle is dragged: the whole panel where it would open.</summary>
        private readonly Image[] _dockOutline = new Image[4];

        private Vector2 _dragFrom;

        private Rect _dragRect;

        private int _dragPercent;

        /// <summary>The stone shelf's edge being dragged (-1 left, 1 right, 0 none), and its width in
        /// screen pixels per pixel of its own when the drag began.</summary>
        private int _widening;

        private float _shelfPixel;

        /// <summary>The stone shelf's grips at its left and right edge: it can be sized with the
        /// mouse as a window is.</summary>
        private readonly Image[] _grips = new Image[2];

        private readonly Rect[] _gripRects = new Rect[2];

        /// <summary>The scroll's right edge being dragged for its width (GitHub issue 29; as
        /// the stone shelf's grips), its ExtraWidth when the drag began, and its grip.</summary>
        private bool _scrollWidening;

        private int _scrollExtraFrom;

        private Image _scrollGrip;

        private Rect _scrollGripRect;

        /// <summary>The message box's top edge being dragged for its lines (as
        /// Shift and the wheel), the lines when the drag began and the screen pixels of one line.</summary>
        private bool _lining;

        private int _linesFrom;

        private float _linePixels;

        /// <summary>The mouse pointer the editor shows (Kenney's arrows): the
        /// left-right arrow over and on the stone shelf's grips, the up-down arrow on the message
        /// box's top edge, the four-way arrow over a part that moves and while moving it, else the
        /// system's own.</summary>
        private enum PointerEnum
        {
            System,
            LeftRight,
            UpDown,
            FourWays
        }

        private PointerEnum _pointer = PointerEnum.System;

        /// <summary>The Kenney tile UWGameUI shows as the pointer while the editor is open, -1 for the
        /// game's own cross: the game sets its pointer every frame, so the editor cannot set it itself.</summary>
        public int PointerTile { get; private set; } = -1;

        /// <summary>A panel the editor opened for a drag, to close with it.</summary>
        private bool _openedCharacter;

        private bool _openedRunes;

        private float _guideX = -1f;

        private float _guideY = -1f;

        /// <summary>What "Preset" shows as chosen: the own layout, or the preset copied into it (the
        /// starting points and their values are UWLayoutPresets').</summary>
        private UWDataImport.UWData.UWLayoutStart _start;

        /// <summary>The own layout as saved, taken when the editor opens.</summary>
        private UWUserSettings.LayoutSnapshot _saved;

        /// <summary>Leaving waits for the save question; what to do once it is answered.</summary>
        private System.Action _leave;

        private void OnDestroy()
        {
            ShowPointer(PointerEnum.System);

            _previews.ReleaseAll();

            if (_kitRows != null)
                _kitRows.Dispose();
        }

        // ------------------------------------------------- Input

        private void Update()
        {
            bool editing = Modern.Layout.IsEditing;

            if (editing && !_wasEditing)
                Begin();
            else if (!editing && _wasEditing)
                End();

            _wasEditing = editing;

            if (!editing || !Input.Pointer.HasMouse || _leave != null)
            {
                _dragged = -1;
                return;
            }

            Vector2 pointer = Input.Pointer.Position;

            if (_dragged >= 0)
            {
                if (Input.Pointer.LeftHeld)
                    Drag(pointer);
                else
                {
                    _dragged = -1;
                    _docking = false;
                    Modern.Layout.Save();

                    if (_widening != 0 || _lining || _scrollWidening)
                    {
                        _widening = 0;
                        _lining = false;
                        _scrollWidening = false;
                        SaveSettings();
                    }
                }

                return;
            }

            // Presses, the right button and the wheel on the editor's window are its own, and those of a window over it.
            if (WindowContains(pointer) || !Scene.PointerLayers.Reaches(UWPointerLayer.ModernMenu))
                return;

            _guideX = -1f;
            _guideY = -1f;

            if (Input.Pointer.LeftPressed)
            {
                int grip = GripAt(pointer);

                if (grip != 0 && Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.StoneShelf, out _dragRect))
                {
                    _selected = (int)UWModernLayout.ElementEnum.StoneShelf;
                    _dragged = _selected;
                    _sizing = false;
                    _widening = grip;
                    _dragFrom = pointer;
                    _shelfPixel = _dragRect.width / Mathf.Min(Modern.Layout.StoneShelfWidth, Modern.Layout.StoneShelfMaxWidth);
                    return;
                }

                if (ScrollGripAt(pointer) && Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out _dragRect))
                {
                    _selected = (int)UWModernLayout.ElementEnum.Messages;
                    _dragged = _selected;
                    _sizing = false;
                    _scrollWidening = true;
                    _dragFrom = pointer;
                    _scrollExtraFrom = Modern.ScrollSize.ExtraWidth;
                    return;
                }

                if (LinesEdgeAt(pointer) && Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out _dragRect))
                {
                    _selected = (int)UWModernLayout.ElementEnum.Messages;
                    _dragged = _selected;
                    _sizing = false;
                    _lining = true;
                    _dragFrom = pointer;
                    _linesFrom = MessageLines();
                    _linePixels = _dragRect.height / Mathf.Max(1, MessageRows());
                    return;
                }

                int elementIndex = ElementAt(pointer, out bool handle);

                // THE INSPECTOR'S SELECTION: the part pressed, none for a
                // press beside every part.
                _selected = elementIndex;

                if (elementIndex < 0)
                    return;

                UWModernLayout.ElementEnum element = (UWModernLayout.ElementEnum)elementIndex;

                Modern.Layout.TryGetRect(element, out _dragRect);

                // A COLLAPSED DOCKED PANEL: its handle goes up and down along the edge, the panel stays
                // docked and collapsed; open, it is dragged out as a free window.
                if (!handle && CollapsedHandle(element, out Rect handleRect))
                {
                    _dragged = elementIndex;
                    _sizing = false;
                    _docking = true;
                    _dragRect = handleRect;
                    _dragFrom = pointer;
                    return;
                }

                // A closed panel (its handle grabbed) opens, else it would vanish once it is free.
                if (!handle)
                    OpenForDrag(element);

                _dragged = elementIndex;
                _sizing = handle;
                _dragFrom = pointer;
                _dragPercent = Modern.Layout.Percent((UWModernLayout.ElementEnum)elementIndex);
                return;
            }

            if (Input.Pointer.RightPressed)
            {
                int element = ElementAt(pointer, out bool _);

                if (element >= 0)
                    Modern.Layout.Reset((UWModernLayout.ElementEnum)element);

                return;
            }

            float wheel = Input.Pointer.Scroll.y;

            if (Mathf.Abs(wheel) > 0.01f)
            {
                int elementIndex = ElementAt(pointer, out bool _);
                UWModernLayout.ElementEnum element = (UWModernLayout.ElementEnum)elementIndex;

                // Shift and the wheel on the original's scroll: its lines, the paper extended in its
                // middle (UWModernScroll); on the dark box its lines likewise.
                if (elementIndex >= 0 && element == UWModernLayout.ElementEnum.Messages
                    && Input.IsShiftHeld)
                {
                    SetMessageLines(MessageLines() + (wheel > 0f ? 1 : -1));
                    Settings.Save();
                }
                else if (elementIndex >= 0 && Modern.Layout.TryGetRect(element, out Rect rect))
                    Modern.Layout.SetPercent(element, Modern.Layout.Percent(element)
                        + (wheel > 0f ? UWModernLayout.PercentStep : -UWModernLayout.PercentStep), rect);
            }
        }

        /// <summary>The modern message box one line taller or shorter (UWModernLayout.MessageLines).</summary>
        private void StepModernMessageLines(int step)
        {
            Settings.ModernMessageLines = Mathf.Clamp(Modern.Layout.MessageLines + step,
                UWModernScroll.MinLines, UWMessageLog.HistoryCount);
        }

        /// <summary>The messages' line setting of the style shown: the scroll's or the dark box's.</summary>
        private int MessageLines()
        {
            return Modern.Layout.IsScrollShown ? Modern.ScrollSize.Lines : Modern.Layout.MessageLines;
        }

        /// <summary>The rows the style shows for it - the scroll's paper has one more (UWModernScrollSize.Rows).</summary>
        private int MessageRows()
        {
            return Modern.Layout.IsScrollShown ? Modern.ScrollSize.Rows : Modern.Layout.MessageLines;
        }

        private void SetMessageLines(int lines)
        {
            if (Modern.Layout.IsScrollShown)
                Settings.ModernScrollLines = Mathf.Clamp(lines, UWModernScroll.MinLines, UWModernScroll.MaxLines);
            else
                Settings.ModernMessageLines = Mathf.Clamp(lines, UWModernScroll.MinLines, UWMessageLog.HistoryCount);
        }

        /// <summary>The pointer on the message box's top edge, a little beyond it either way.</summary>
        private bool LinesEdgeAt(Vector2 pointer)
        {
            if (!Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out Rect rect))
                return false;

            float reach = 3f * Modern.PixelScale;

            return new Rect(rect.x, rect.yMax - reach, rect.width, 2f * reach).Contains(pointer);
        }

        /// <summary>The top edge dragged: a line per line height the pointer moved, up taller.</summary>
        private void DragLines(float deltaY)
        {
            int lines = _linesFrom + Mathf.RoundToInt(deltaY / Mathf.Max(1f, _linePixels));

            if (lines != MessageLines())
                SetMessageLines(lines);
        }

        /// <summary>A docked panel that is collapsed, and its handle's rect.</summary>
        private bool CollapsedHandle(UWModernLayout.ElementEnum element, out Rect handle)
        {
            handle = Rect.zero;

            if (!Modern.Layout.IsDocked(element))
                return false;

            UWModernDockedPanel panel = element == UWModernLayout.ElementEnum.CharacterPanel ? Modern.Panel
                : element == UWModernLayout.ElementEnum.RunePanel ? (UWModernDockedPanel)Modern.Runes : null;

            if (panel == null || panel.IsOpen || panel.HandleRect.width <= 0f)
                return false;

            handle = panel.HandleRect;

            return true;
        }

        private void OpenForDrag(UWModernLayout.ElementEnum element)
        {
            if (element == UWModernLayout.ElementEnum.CharacterPanel && Modern.Panel != null && !Modern.Panel.IsOpen)
            {
                Modern.Panel.Open(UWModernPanel.TabEnum.Character);
                _openedCharacter = true;
            }
            else if (element == UWModernLayout.ElementEnum.RunePanel && Modern.Runes != null && !Modern.Runes.IsOpen)
            {
                Modern.Runes.Open(UWModernRunePanel.TabEnum.Runes);
                _openedRunes = true;
            }
        }

        private void ShowPointer(PointerEnum pointer)
        {
            if (pointer == _pointer)
                return;

            PointerTile = pointer == PointerEnum.System ? -1
                : pointer == PointerEnum.LeftRight ? UWGlyphs.ArrowLeftRightTile
                : pointer == PointerEnum.UpDown ? UWGlyphs.ArrowUpDownTile : UWGlyphs.ArrowFourWaysTile;
            _pointer = pointer;
        }

        /// <summary>The stone shelf's grip under the pointer: -1 its left edge, 1 its right, 0 none.</summary>
        private int GripAt(Vector2 pointer)
        {
            if (!Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.StoneShelf, out Rect _))
                return 0;

            if (_gripRects[0].Contains(pointer))
                return -1;

            return _gripRects[1].Contains(pointer) ? 1 : 0;
        }

        /// <summary>The scroll's grip at its right edge under the pointer (only where its width is free).</summary>
        private bool ScrollGripAt(Vector2 pointer)
        {
            return Modern.ScrollSize.IsWidthFree && Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out Rect _)
                && _scrollGripRect.Contains(pointer);
        }

        /// <summary>
        /// THE SCROLL'S WIDTH (GitHub issue 29): ExtraWidth set, WidthStep at a time, and the scroll moved so its left
        /// edge stays where rect has it - it grows and shrinks to the right only, from the
        /// grip and the inspector's row alike. rect is the scroll's rect at extraFrom.
        /// </summary>
        private void SetScrollWidth(Rect rect, int extraFrom, int extra, bool save)
        {
            int snappedExtra = Mathf.Clamp(Mathf.RoundToInt(extra / (float)UWModernScroll.WidthStep) * UWModernScroll.WidthStep,
                UWModernScroll.MinExtraWidth, UWModernScroll.MaxExtraWidth);

            if (snappedExtra == Modern.ScrollSize.ExtraWidth)
                return;

            Settings.ModernScrollWidth = snappedExtra;
            Modern.Layout.Move(UWModernLayout.ElementEnum.Messages,
                new Rect(rect.x, rect.y, rect.width + ((snappedExtra - extraFrom) * Modern.ScrollSize.ColumnPixels), rect.height), save);

            if (save)
                SaveSettings();
        }

        /// <summary>The scroll's right edge dragged: a WidthStep for every step's worth of screen pixels.</summary>
        private void WidenScroll(float deltaX)
        {
            _guideX = -1f;
            _guideY = -1f;
            SetScrollWidth(_dragRect, _scrollExtraFrom,
                _scrollExtraFrom + Mathf.RoundToInt(deltaX / Mathf.Max(0.01f, Modern.ScrollSize.ColumnPixels)), false);
        }

        /// <summary>The part under the pointer, its handle first; -1 for none.</summary>
        private int ElementAt(Vector2 pointer, out bool handle)
        {
            handle = false;

            for (int at = 0; at < UWModernLayout.ElementCount; at++)
            {
                if (Modern.Layout.TryGetRect((UWModernLayout.ElementEnum)at, out Rect _) && _handleRects[at].Contains(pointer))
                {
                    handle = true;
                    return at;
                }
            }

            // The smallest part under the pointer - the heading lies over nothing, the spells may
            // lie near the minimap.
            int best = -1;
            float bestArea = float.MaxValue;

            for (int at = 0; at < UWModernLayout.ElementCount; at++)
            {
                if (!Modern.Layout.TryGetRect((UWModernLayout.ElementEnum)at, out Rect rect) || !rect.Contains(pointer))
                    continue;

                float area = rect.width * rect.height;

                if (area < bestArea)
                {
                    bestArea = area;
                    best = at;
                }
            }

            return best;
        }

        private void Drag(Vector2 pointer)
        {
            UWModernLayout.ElementEnum element = (UWModernLayout.ElementEnum)_dragged;
            Vector2 delta = pointer - _dragFrom;

            if (_widening != 0)
            {
                Widen(delta.x);
                return;
            }

            if (_scrollWidening)
            {
                WidenScroll(delta.x);
                return;
            }

            if (_lining)
            {
                DragLines(delta.y);
                return;
            }

            if (_docking)
            {
                Modern.Layout.MoveDock(element, new Rect(_dragRect.x, _dragRect.y + delta.y, _dragRect.width, _dragRect.height), false);
                return;
            }

            if (_sizing)
            {
                // The handle at the bottom right: wider to the right, in steps of 5 %.
                int percent = UWLayoutEditRules.SizePercent(_dragPercent, _dragRect.width, delta.x);

                if (percent != Modern.Layout.Percent(element))
                    Modern.Layout.SetPercent(element, percent, Modern.Layout.TryGetRect(element, out Rect now) ? now : _dragRect, false);

                return;
            }

            Rect moved = new Rect(_dragRect.position + delta, _dragRect.size);

            if (_snap)
                moved = Snap(moved);

            Modern.Layout.Move(element, moved, false);
        }

        /// <summary>
        /// The stone shelf's edge dragged like a window's: the other edge stays, the width follows the
        /// pointer in the shelf's own pixels (from StoneShelfMinWidth to the whole screen), and with
        /// Snap the edge snaps to the screen's sides, margins and centre and to the other parts'
        /// edges and centres (UWLayoutEditRules.Widen).
        /// </summary>
        private void Widen(float deltaX)
        {
            _guideY = -1f;

            UWRect shelf = UWLayoutEditRules.Widen(_dragRect.ToUW(), _widening, deltaX, _snap, Screen.width,
                Modern.PixelScale, Others(), _shelfPixel, UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth,
                Modern.Layout.StoneShelfMaxWidth, out int width, out _guideX);

            Settings.ModernStoneShelfWidth = width;
            Modern.Layout.Move(UWModernLayout.ElementEnum.StoneShelf, shelf.ToUnity(), false);
        }

        /// <summary>The nearest of the part's edges and centre to the screen's margins and centre and
        /// to the other parts' edges and centres, within the snap distance - per axis
        /// (UWLayoutEditRules.Snap).</summary>
        private Rect Snap(Rect rect)
        {
            return UWLayoutEditRules.Snap(rect.ToUW(), Screen.width, Screen.height, Modern.PixelScale, Others(),
                out _guideX, out _guideY).ToUnity();
        }

        /// <summary>The other parts shown, in their order, the dragged one left out - the lines to snap to.</summary>
        private System.Collections.Generic.List<UWRect> Others()
        {
            System.Collections.Generic.List<UWRect> others = new System.Collections.Generic.List<UWRect>();

            for (int at = 0; at < UWModernLayout.ElementCount; at++)
            {
                if (at == _dragged || !Modern.Layout.TryGetRect((UWModernLayout.ElementEnum)at, out Rect other))
                    continue;

                others.Add(other.ToUW());
            }

            return others;
        }

        /// <summary>The bags open for the editor; the panels' state is remembered.</summary>
        private void Begin()
        {
            UWModernBags bags = Modern.Bags;

            _openedBags = bags != null && !bags.IsOpen;

            if (_openedBags)
                bags.Open();

            UWModernPanel panel = Modern.Panel;
            UWModernRunePanel runes = Modern.Runes;

            _characterWasOpen = panel != null && panel.IsOpen;
            _characterTab = panel != null ? panel.Tab : UWModernPanel.TabEnum.Character;
            _runesWereOpen = runes != null && runes.IsOpen;
            _panelsOut = false;
            _selected = -1;
            IsPreviewingTalk = false;

            // The session: the own layout as saved, nothing written until it is left.
            _saved = Settings.TakeLayoutSnapshot();
            Settings.SaveSuspended = true;
            _start = UWDataImport.UWData.UWLayoutStart.Custom;
            _leave = null;
        }

        private void End()
        {
            IsPreviewingTalk = false;

            // Left without the question (the menu closed from outside): the changes go.
            if (Settings.SaveSuspended)
                Finish(false);

            if (_panelsOut)
                SetPanelsOut(false);

            // What a drag opened closes again, unless it was open before.
            if (_openedCharacter && !_characterWasOpen && Modern.Panel != null && Modern.Panel.IsOpen)
                Modern.Panel.Close();

            if (_openedRunes && !_runesWereOpen && Modern.Runes != null && Modern.Runes.IsOpen)
                Modern.Runes.Close();

            _openedCharacter = false;
            _openedRunes = false;

            UWModernBags bags = Modern.Bags;

            if (_openedBags && bags != null && bags.IsOpen)
                bags.Close();

            _openedBags = false;
            _dragged = -1;
        }

        /// <summary>Out: both panels slide out; in: back as they were before.</summary>
        private void SetPanelsOut(bool panelsOut)
        {
            UWModernPanel panel = Modern.Panel;
            UWModernRunePanel runes = Modern.Runes;

            _panelsOut = panelsOut;

            if (panel != null)
            {
                if (panelsOut)
                    panel.Open(UWModernPanel.TabEnum.Character);
                else if (!_characterWasOpen)
                    panel.Close();
                else if (_characterTab != UWModernPanel.TabEnum.Character)
                    panel.Open(_characterTab);
            }

            if (runes != null)
            {
                if (panelsOut)
                    runes.Open(UWModernRunePanel.TabEnum.Runes);
                else if (!_runesWereOpen)
                    runes.Close();
            }
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            if (!Modern.Layout.IsEditing || Modern.Data == null)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                ShowPointer(PointerEnum.System);

                // The window goes with the frames.
                _kitRows.Begin(false, false, false, false);
                _windowScreenRect = Rect.zero;

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            float scale = Modern.PixelScale;
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            int hovered = _dragged >= 0 ? _dragged : ElementAt(pointer, out bool _);

            for (int at = 0; at < UWModernLayout.ElementCount; at++)
            {
                UWModernLayout.ElementEnum element = (UWModernLayout.ElementEnum)at;
                bool shown = Modern.Layout.TryGetRect(element, out Rect rect);

                foreach (Image lineImage in _lines[at])
                    lineImage.enabled = shown;

                _tags[at].enabled = shown;
                _tagTexts[at].enabled = shown;
                _handles[at].enabled = shown;
                _percents[at].enabled = shown;

                if (!shown)
                {
                    _handleRects[at] = Rect.zero;
                    continue;
                }

                bool active = at == hovered || at == _selected;
                Color colour = active ? UWModernPalette.LightText : s_goldDim;
                float lineThickness = Mathf.Max(2f, scale * (active ? 0.75f : 0.5f));

                UWUiKit.SetRect(_lines[at][0].rectTransform, rect.x, rect.yMax, rect.width, lineThickness);
                UWUiKit.SetRect(_lines[at][1].rectTransform, rect.x, rect.y - lineThickness, rect.width, lineThickness);
                UWUiKit.SetRect(_lines[at][2].rectTransform, rect.x - lineThickness, rect.y - lineThickness, lineThickness, rect.height + (2f * lineThickness));
                UWUiKit.SetRect(_lines[at][3].rectTransform, rect.xMax, rect.y - lineThickness, lineThickness, rect.height + (2f * lineThickness));

                foreach (Image lineImage in _lines[at])
                    lineImage.color = colour;

                // The name on a tag above the part - inside it at the screen's top.
                Text tag = _tagTexts[at];

                tag.text = Modern.Layout.IsDocked(element) ? UWText.F("editor.part.docked", UWModernLayout.Name(at)) : UWModernLayout.Name(at);
                tag.fontSize = Mathf.Max(10, Mathf.RoundToInt(3.8f * scale));
                tag.color = active ? UWModernPalette.LightText : UWModernPalette.Text;

                float tagWidth = tag.preferredWidth + (4f * scale);
                float tagHeight = tag.fontSize * 1.5f;
                float tagY = rect.yMax + lineThickness + tagHeight <= Screen.height ? rect.yMax + lineThickness : rect.yMax - tagHeight;

                UWUiKit.SetRect(_tags[at].rectTransform, rect.x, tagY, tagWidth, tagHeight);
                UWUiKit.SetRect(tag.rectTransform, rect.x, tagY, tagWidth, tagHeight);
                _tags[at].color = new Color(0.12f, 0.08f, 0.05f, 0.85f);

                // The handle and the size.
                float handleSize = 5f * scale;
                Rect handleRect = new Rect(rect.xMax - (handleSize * 0.6f), rect.y - (handleSize * 0.4f), handleSize, handleSize);

                _handleRects[at] = handleRect;
                UWUiKit.SetRect(_handles[at].rectTransform, handleRect.x, handleRect.y, handleRect.width, handleRect.height);
                _handles[at].color = active ? UWModernPalette.LightText : UWModernPalette.Gold;

                _percents[at].text = Modern.Layout.Percent(element) + " %";
                _percents[at].fontSize = Mathf.Max(9, Mathf.RoundToInt(3.6f * scale));
                UWUiKit.SetRect(_percents[at].rectTransform, rect.x, rect.y + scale, rect.width - handleSize, _percents[at].fontSize * 1.4f);
            }

            // The stone shelf's grips: a bar in the middle of each side edge, grabbed a little beyond it.
            bool hasShelf = Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.StoneShelf, out Rect shelf);
            int gripHovered = _widening != 0 ? _widening : (_dragged < 0 ? GripAt(pointer) : 0);

            for (int side = 0; side < 2; side++)
            {
                _grips[side].enabled = hasShelf;

                if (!hasShelf)
                {
                    _gripRects[side] = Rect.zero;
                    continue;
                }

                float edge = side == 0 ? shelf.xMin : shelf.xMax;
                float reach = 3f * scale;
                float bar = Mathf.Max(3f, scale);
                float bottom = shelf.y + (5f * scale * 0.6f);

                _gripRects[side] = new Rect(edge - reach, bottom, 2f * reach, Mathf.Max(reach, shelf.yMax - bottom));
                UWUiKit.SetRect(_grips[side].rectTransform, edge - (bar * 0.5f), shelf.y + (shelf.height * 0.2f), bar, shelf.height * 0.6f);
                _grips[side].color = gripHovered == (side == 0 ? -1 : 1) ? UWModernPalette.LightText : UWModernPalette.Gold;
            }

            // The scroll's grip at its right edge, as the shelf's: above the size handle, below the top edge (its lines).
            Rect scroll = Rect.zero;
            bool scrollGrip = Modern.ScrollSize.IsWidthFree && Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out scroll);

            _scrollGrip.enabled = scrollGrip;
            _scrollGripRect = Rect.zero;

            if (scrollGrip)
            {
                float reach = 3f * scale;
                float bar = Mathf.Max(3f, scale);
                float bottom = scroll.y + (5f * scale * 0.6f);
                float top = scroll.yMax - reach;

                _scrollGripRect = new Rect(scroll.xMax - reach, bottom, 2f * reach, Mathf.Max(reach, top - bottom));
                UWUiKit.SetRect(_scrollGrip.rectTransform, scroll.xMax - (bar * 0.5f), scroll.y + (scroll.height * 0.2f), bar, scroll.height * 0.6f);
                _scrollGrip.color = _scrollWidening || (_dragged < 0 && ScrollGripAt(pointer)) ? UWModernPalette.LightText : UWModernPalette.Gold;
            }

            // The docked panel's outline while its handle is dragged.
            Rect outline = Rect.zero;

            if (_docking && _dragged >= 0 && CollapsedHandle((UWModernLayout.ElementEnum)_dragged, out Rect draggedHandle))
                outline = (UWModernLayout.ElementEnum)_dragged == UWModernLayout.ElementEnum.CharacterPanel
                    ? Modern.Panel.OpenRectAtHandle(draggedHandle.y)
                    : Modern.Runes.OpenRectAtHandle(draggedHandle.y);

            float outlineThickness = Mathf.Max(2f, scale * 0.5f);

            for (int line = 0; line < 4; line++)
                _dockOutline[line].enabled = outline.width > 0f;

            if (outline.width > 0f)
            {
                UWUiKit.SetRect(_dockOutline[0].rectTransform, outline.x, outline.yMax, outline.width, outlineThickness);
                UWUiKit.SetRect(_dockOutline[1].rectTransform, outline.x, outline.y - outlineThickness, outline.width, outlineThickness);
                UWUiKit.SetRect(_dockOutline[2].rectTransform, outline.x - outlineThickness, outline.y - outlineThickness, outlineThickness, outline.height + (2f * outlineThickness));
                UWUiKit.SetRect(_dockOutline[3].rectTransform, outline.xMax, outline.y - outlineThickness, outlineThickness, outline.height + (2f * outlineThickness));
            }

            // The pointer: what a press here would do.
            PointerEnum pointerShape = PointerEnum.System;

            if (_dragged >= 0)
                pointerShape = _widening != 0 || _scrollWidening ? PointerEnum.LeftRight : _lining || _docking ? PointerEnum.UpDown : (_sizing ? PointerEnum.System : PointerEnum.FourWays);
            else if (!WindowContains(pointer))
            {
                if (GripAt(pointer) != 0 || ScrollGripAt(pointer))
                    pointerShape = PointerEnum.LeftRight;
                else if (LinesEdgeAt(pointer))
                    pointerShape = PointerEnum.UpDown;
                else
                {
                    int under = ElementAt(pointer, out bool handle);

                    if (under >= 0 && !handle)
                        pointerShape = CollapsedHandle((UWModernLayout.ElementEnum)under, out Rect _) ? PointerEnum.UpDown : PointerEnum.FourWays;
                }
            }

            ShowPointer(pointerShape);

            // The snapping guides while dragging.
            _guideLineX.enabled = _dragged >= 0 && !_sizing && _guideX >= 0f;
            _guideLineY.enabled = _dragged >= 0 && !_sizing && _guideY >= 0f;

            if (_guideLineX.enabled)
                UWUiKit.SetRect(_guideLineX.rectTransform, _guideX - 1f, 0f, 2f, Screen.height);

            if (_guideLineY.enabled)
                UWUiKit.SetRect(_guideLineY.rectTransform, 0f, _guideY - 1f, Screen.width, 2f);

            // The editor's window over the frames, on the kit.
            DrawKitWindow();
        }

        // ------------------------------------------------- The editor's window

        /// <summary>
        /// THE EDITOR'S WINDOW: one window
        /// in the plain look of the menu bar (UWSetupMenu's colours and the interface font), over everything.
        /// At the top the editor's own controls - the UI size, Panels out, the
        /// conversation's preview, Snap, Reset all, Done -, below them THE INSPECTOR as a property grid
        /// (a context window shown all the time, its content fitting the part
        /// clicked): the selected part's name, then one
        /// row per setting, its name on the left and a control on the right - choices as a segmented
        /// row, numbers with - and + -, last Reset for the part. With nothing selected it lists the
        /// parts that are switched off, each with Show, so none is out of reach. The window is dragged
        /// by its title and stays where it was put while the game runs.
        ///
        /// ON THE KIT: the window and its save question
        /// are drawn by UWKitRows in the editor's look (UWRowLookEnum.LayoutEditor) on a canvas of their
        /// own over the editor's frames, in LateUpdate after them. Sized by text on the
        /// kit: the label column, the window's width and the hints' heights grow where the language needs
        /// it; in English they stand as laid out.
        /// </summary>
        private enum InspectorKindEnum
        {
            Choice,

            /// <summary>Choices without names: a row of radio buttons (for the
            /// backs' patterns and colours: no need to name them, side by side saves room).</summary>
            Radio,
            Stepper,
            Action,
            Info
        }

        private struct InspectorItem
        {
            public InspectorKindEnum Kind;

            public string Label;

            /// <summary>Choice: the choices; Action: the button's text in [0].</summary>
            public string[] Choices;

            /// <summary>Choice: the choice in force.</summary>
            public int Current;

            /// <summary>Stepper: the value between - and +.</summary>
            public string Value;

            /// <summary>Stepper: - and + still possible.</summary>
            public bool CanDown;

            public bool CanUp;

            public bool Enabled;

            /// <summary>Choice: the index chosen; Stepper: 0 for -, 1 for +; Action: 0.</summary>
            public System.Action<int> Choose;

            /// <summary>Radio: a picture per choice, drawn instead of the radio buttons (the backs'
            /// colours and patterns).</summary>
            public Texture2D[] Previews;
        }

        /// <summary>The window's size in the menu bar's reference units (720 rows high).</summary>
        private const float WindowWidth = 320f;

        /// <summary>Also the title row's text inset (UWKitRows.Title in the editor's look).</summary>
        internal const float WindowPad = 10f;

        private const float TitleHeight = 26f;

        private const float HintHeight = 38f;

        private const float RowHeight = 26f;

        private const float RowGap = 4f;

        private const float LabelWidth = 110f;

        private const float StepButtonWidth = 26f;

        /// <summary>The window; its place outlives the scene (UWOpenScreens.LayoutWindowAt).</summary>
        private Rect _windowRect = new Rect(-1f, 70f, WindowWidth, 200f);

        protected override void Entered()
        {
            _windowRect.position = Scene.Screens.LayoutWindowAt;
            _kitRows = new UWKitRows(Scene, transform, UWUiSorting.LayoutEditorWindow, UWPointerLayer.ModernMenu, UWRowLookEnum.LayoutEditor);
            JoinInput(UWInputLayer.LayoutAsk, () => IsAskingLeave);
        }

        private int _selected = -1;

        private readonly System.Collections.Generic.List<InspectorItem> _items = new System.Collections.Generic.List<InspectorItem>();

        /// <summary>The window's rows on the kit, in the editor's look; no arrow-key
        /// navigation here.</summary>
        private UWKitRows _kitRows;

        /// <summary>The window's width, its label column and its hint's height in this pass (LayOut):
        /// WindowWidth, LabelWidth and HintHeight as laid out, wider or taller on the kit where the text
        /// needs it (the pseudo-language must not clip).</summary>
        private float _windowWidth = WindowWidth;

        private float _labelWidth = LabelWidth;

        private float _hintHeight = HintHeight;

        /// <summary>The save question's width and its text's height in this pass, likewise.</summary>
        private float _askWidth = AskWidth;

        private float _askTextHeight = AskTextHeight;

        /// <summary>The window on the screen, in screen pixels with y up as the pointer has it, for
        /// Update to leave presses on it alone.</summary>
        private Rect _windowScreenRect;

        private static InspectorItem Choice(string label, string[] choices, int current, System.Action<int> choose, bool enabled = true)
        {
            return new InspectorItem { Kind = InspectorKindEnum.Choice, Label = label, Choices = choices, Current = current, Choose = choose, Enabled = enabled };
        }

        private static InspectorItem Radio(string label, int count, int current, System.Action<int> choose, bool enabled = true)
        {
            return new InspectorItem { Kind = InspectorKindEnum.Radio, Label = label, Choices = new string[count], Current = current, Choose = choose, Enabled = enabled };
        }

        private static InspectorItem Stepper(string label, string value, bool canDown, bool canUp, System.Action<int> choose)
        {
            return new InspectorItem { Kind = InspectorKindEnum.Stepper, Label = label, Value = value, CanDown = canDown, CanUp = canUp, Choose = choose, Enabled = true };
        }

        private static InspectorItem ActionItem(string label, string button, System.Action<int> choose, bool enabled = true)
        {
            return new InspectorItem { Kind = InspectorKindEnum.Action, Label = label, Choices = new[] { button }, Choose = choose, Enabled = enabled };
        }

        private static InspectorItem Info(string text)
        {
            return new InspectorItem { Kind = InspectorKindEnum.Info, Label = text, Enabled = true };
        }

        private void SaveSettings()
        {
            Settings.Save();
        }

        /// <summary>Whether a part draws a back at all - the Background items are left out where they
        /// would change nothing: the stone shelf is a deco panel itself, the
        /// rune tablet, the stats panel and the character page are the original's own pages, and the
        /// conversation in the original's look is its parchment, not leather.</summary>
        private bool OffersBack(UWModernLayout.ElementEnum element)
        {
            switch (element)
            {
                case UWModernLayout.ElementEnum.StoneShelf:
                case UWModernLayout.ElementEnum.RuneTablet:
                case UWModernLayout.ElementEnum.StatsPanel:
                case UWModernLayout.ElementEnum.CharacterPage:
                    return false;

                case UWModernLayout.ElementEnum.Conversation:
                    return !Modern.Layout.IsConversationOriginal;

                default:
                    return true;
            }
        }

        /// <summary>The samples of the backs' colours and patterns, built once per colour help (the
        /// stamp, UWArtCache: a change of the colour help builds them anew).</summary>
        private readonly UWArtCache<int> _previews = new UWArtCache<int>();

        /// <summary>The size of a sample in the back's own pixels.</summary>
        private const int PreviewWidth = 30;

        private const int PreviewHeight = 12;

        /// <summary>A sample of a back in this colour and pattern: a rectangle without a border.</summary>
        private Texture2D BackPreview(int colour, int pattern)
        {
            int key = (colour * 10) + pattern;
            UWDataImport.Presentation.UWArtStamp stamp = UWVersionedTexture.Colours();

            if (_previews.TryGet(key, stamp, out Texture2D texture))
                return texture;

            if (Modern.Data == null)
                return null;

            UWModernBacks.Back back = new UWModernBacks.Back
            {
                Shape = UWDataImport.Presentation.UWBackdropArt.ShapeEnum.Rect,
                Colour = (UWDataImport.Presentation.UWBackdropArt.ColourEnum)colour,
                Pattern = (UWDataImport.Presentation.UWBackdropArt.PatternEnum)pattern,
                Border = false
            };

            return _previews.Set(key, stamp,
                UWModernHudArt.BuildBackdrop(Modern.Data.GameData.Textures, PreviewWidth, PreviewHeight, back, FilterMode.Point, colour + 1));
        }

        /// <summary>The height a row of the inspector takes: an Info line half a row more - on the kit as
        /// tall as its wrapped text where that is more.</summary>
        private static float ItemHeight(IUWRows rows, InspectorItem item, float inner)
        {
            if (item.Kind != InspectorKindEnum.Info)
                return RowHeight;

            float height = RowHeight * 1.5f;

            return rows.SizesByText ? Mathf.Max(height, rows.TextHeight(item.Label, UWRowInfoEnum.Dim, inner)) : height;
        }

        /// <summary>The UI size's row: the base every part's size multiplies.</summary>
        private InspectorItem UiSizeItem()
        {
            int uiPercent = Modern.UiPercent;

            return Stepper(UWDataImport.UWData.UWUserSettingsTable.ModernUiPercent, uiPercent,
                uiPercent > UWModernUi.MinUiPercent, uiPercent < UWModernUi.MaxUiPercent,
                at => Modern.SetUiPercent(uiPercent + (at == 0 ? -UWModernUi.UiPercentStep : UWModernUi.UiPercentStep)));
        }

        /// <summary>
        /// The window's size for this pass (both forms): its height follows the content - title, help,
        /// the editor's four rows, the line, the part's name and its rows; its width, its label column
        /// and the hint as laid out in the IMGUI form, on the kit wider or taller where the language
        /// needs it (a label wider than the column widens it, the rows' choices, buttons,
        /// steppers, the Preset segments, the three switches and the heading widen the window). First
        /// shown, it stands in the middle of the screen.
        /// </summary>
        private void LayOut(IUWRows rows, float screenWidth)
        {
            _windowWidth = WindowWidth;
            _labelWidth = LabelWidth;
            _hintHeight = HintHeight;

            if (rows.SizesByText)
            {
                float shift = UWRowSizing.LabelShift(rows.LabelWidth(UiSizeItem().Label), LabelWidth);

                foreach (InspectorItem item in _items)
                {
                    if (item.Kind != InspectorKindEnum.Info && !string.IsNullOrEmpty(item.Label))
                        shift = Mathf.Max(shift, UWRowSizing.LabelShift(rows.LabelWidth(item.Label), LabelWidth));
                }

                _labelWidth = LabelWidth + shift;
                _windowWidth = Mathf.Max(WindowWidth, InnerNeeded(rows) + (2f * WindowPad));
                _hintHeight = Mathf.Max(HintHeight, rows.TextHeight(UWText.T("editor.hint"), UWRowInfoEnum.Dim, _windowWidth - (2f * WindowPad)));
            }

            float inner = _windowWidth - (2f * WindowPad);
            float height = TitleHeight + WindowPad + _hintHeight + (4f * (RowHeight + RowGap)) + 9f + RowHeight + RowGap;

            foreach (InspectorItem item in _items)
                height += ItemHeight(rows, item, inner) + RowGap;

            height += WindowPad - RowGap;

            if (_windowRect.x < 0f)
                _windowRect.x = Mathf.Round((screenWidth - _windowWidth) * 0.5f);

            _windowRect.width = _windowWidth;
            _windowRect.height = height;
        }

        /// <summary>The width the window's rows need inside its margins on the kit (LayOut), at least
        /// the inner width it was laid out with.</summary>
        private float InnerNeeded(IUWRows rows)
        {
            float need = Mathf.Max(WindowWidth - (2f * WindowPad), RowNeeded(rows, UiSizeItem()));

            foreach (InspectorItem item in _items)
                need = Mathf.Max(need, RowNeeded(rows, item));

            // Preset: its label and the segments, their names and a margin each (UWRowSizing.SpreadNeeded).
            string[] names = UWDataImport.UWData.UWLayoutPresets.StartNames;
            float[] nameWidths = new float[names.Length];

            for (int at = 0; at < names.Length; at++)
                nameWidths[at] = rows.LabelWidth(names[at]);

            float preset = rows.LabelWidth(UWText.T("editor.preset")) + RowGap + UWRowSizing.SpreadNeeded(nameWidths);

            // The three switches in thirds, Reset all, Save and Done too.
            float toggleWidth = Mathf.Max(rows.ToggleWidth(" " + UWText.T("editor.panels_out")),
                Mathf.Max(rows.ToggleWidth(" " + UWText.T("editor.dialog")), rows.ToggleWidth(" " + UWText.T("editor.snap")))) + UWRowSizing.Margin;
            float button = Mathf.Max(rows.FitWidth(UWText.T("editor.reset_all"), 0f),
                Mathf.Max(rows.FitWidth(UWText.T("editor.ask.save"), 0f), rows.FitWidth(UWText.T("editor.done"), 0f)));

            need = Mathf.Max(need, Mathf.Max(preset, Mathf.Max(3f * toggleWidth, (3f * button) + (2f * RowGap))));

            return Mathf.Max(need, rows.TextWidth(Heading(), UWRowInfoEnum.Heading));
        }

        /// <summary>What a row with a label needs: the label column and the control right of it - the
        /// choices each their name and padding, a button its text and padding, a stepper its two buttons
        /// and its value.</summary>
        private float RowNeeded(IUWRows rows, InspectorItem item)
        {
            float padding = 2f * UWRowSizing.Padding;

            switch (item.Kind)
            {
                case InspectorKindEnum.Choice:
                {
                    float choices = 0f;

                    foreach (string choice in item.Choices)
                        choices += rows.LabelWidth(choice) + padding;

                    return _labelWidth + choices;
                }

                case InspectorKindEnum.Stepper:
                    return _labelWidth + (2f * StepButtonWidth) + rows.LabelWidth(item.Value) + padding;

                case InspectorKindEnum.Action:
                    return _labelWidth + rows.FitWidth(item.Choices[0], 0f);

                default:
                    return 0f;
            }
        }

        /// <summary>The inspector's heading: the selected part's name, or that nothing is selected.</summary>
        private string Heading()
        {
            return _selected >= 0
                ? (Modern.Layout.IsDocked((UWModernLayout.ElementEnum)_selected) ? UWText.F("editor.part.docked", UWModernLayout.Name(_selected))
                    : UWModernLayout.Name(_selected))
                : UWText.T("editor.no_selection");
        }

        /// <summary>Never off the screen.</summary>
        private void KeepOnScreen(float screenWidth)
        {
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, screenWidth - _windowRect.width));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, UWGuiTheme.ReferenceHeight - _windowRect.height));
            Scene.Screens.LayoutWindowAt = _windowRect.position;
        }

        /// <summary>The window in screen pixels with y up, for Update to leave presses on it alone.</summary>
        private void SetWindowScreenRect(float scale)
        {
            _windowScreenRect = new Rect(_windowRect.x * scale, Screen.height - (_windowRect.yMax * scale),
                _windowRect.width * scale, _windowRect.height * scale);
        }

        /// <summary>
        /// THE WINDOW ON THE KIT, after the frames in LateUpdate: laid out by LayOut,
        /// dragged by its title row and kept on the screen, its rows (DrawWindowRows) in the window's own
        /// coordinates; the save question over it in the middle of the screen, MODAL: while it is up the
        /// window takes no pointer (UWKitRows.PointerWithheld) and is drawn greyed.
        /// </summary>
        private void DrawKitWindow()
        {
            _kitRows.Begin(true, false, false, false);

            GatherItems();

            float screenWidth = _kitRows.Width;

            LayOut(_kitRows, screenWidth);

            _kitRows.PointerWithheld = _leave != null;

            _windowRect.position = _kitRows.Drag(new Rect(_windowRect.x, _windowRect.y, _windowRect.width, TitleHeight), _windowRect.position,
                Vector2.zero, new Vector2(Mathf.Max(0f, screenWidth - _windowRect.width), Mathf.Max(0f, UWGuiTheme.ReferenceHeight - _windowRect.height)));
            KeepOnScreen(screenWidth);
            SetWindowScreenRect(UWGuiTheme.Scale);

            _kitRows.Frame(_windowRect);
            _kitRows.BeginWindow(_windowRect);
            DrawWindowRows(_kitRows);
            _kitRows.EndWindow();

            _kitRows.Enabled = true;
            _kitRows.PointerWithheld = false;

            // The save question over everything. THE KEYS of a dialog: Enter saves, Escape goes back to
            // editing. Read from the Input System (IMGUI's own events did not reliably reach the
            // game's windows on Linux), once a frame; the Escape that opened the question was taken in an
            // earlier frame (UWModernGameMenu.ToggleMenu, RequestLeave).
            if (_leave != null)
            {
                Keyboard keys = Input.Keyboard;
                bool enter = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
                bool escape = keys != null && Time.frameCount != _leaveAskedFrame && Scene.InputLayers.Takes(UWInputLayer.LayoutAsk);
                Rect ask = AskRect(_kitRows, screenWidth);

                _kitRows.Frame(ask);
                _kitRows.BeginWindow(ask);
                DrawAskRows(_kitRows, enter, escape);
                _kitRows.EndWindow();
            }

            _kitRows.End();
        }

        private const float AskWidth = 300f;

        /// <summary>The question's text, between its title and its buttons.</summary>
        private const float AskTextHeight = 44f;

        /// <summary>The save question in the middle of the screen: 300 wide as laid out, on the kit wider
        /// where its buttons' texts need it and taller where its text does.</summary>
        private Rect AskRect(IUWRows rows, float screenWidth)
        {
            _askWidth = AskWidth;
            _askTextHeight = AskTextHeight;

            if (rows.SizesByText)
            {
                float button = Mathf.Max(rows.FitWidth(UWText.T("editor.ask.save"), 0f),
                    Mathf.Max(rows.FitWidth(UWText.T("editor.ask.discard"), 0f), rows.FitWidth(UWText.T("editor.ask.back"), 0f)));

                _askWidth = Mathf.Max(AskWidth, (3f * button) + (2f * RowGap) + (2f * WindowPad));
                _askTextHeight = Mathf.Max(AskTextHeight,
                    rows.TextHeight(UWText.T("editor.ask.text"), UWRowInfoEnum.Dim, _askWidth - (2f * WindowPad)));
            }

            float height = TitleHeight + WindowPad + _askTextHeight + RowHeight + WindowPad;

            return new Rect((screenWidth - _askWidth) * 0.5f, (UWGuiTheme.ReferenceHeight - height) * 0.5f, _askWidth, height);
        }

        /// <summary>The save question: Save, Discard (the own layout as it was), or back to editing;
        /// enter saves, escape goes back to editing.</summary>
        private void DrawAskRows(IUWRows rows, bool enter, bool escape)
        {
            float inner = _askWidth - (2f * WindowPad);

            rows.Title(new Rect(0f, 0f, _askWidth, TitleHeight), UWText.T("editor.ask.title"));
            rows.Info(new Rect(WindowPad, TitleHeight + WindowPad, inner, _askTextHeight),
                UWText.T("editor.ask.text"), UWRowInfoEnum.Dim);

            float y = TitleHeight + WindowPad + _askTextHeight;
            float third = (inner - (2f * RowGap)) / 3f;
            System.Action leave = _leave;

            if (escape)
            {
                _leave = null;
            }
            else if (enter || rows.Action(new Rect(WindowPad, y, third, RowHeight), UWText.T("editor.ask.save")))
            {
                _leave = null;
                Finish(true);
                leave();
            }
            else if (rows.Action(new Rect(WindowPad + third + RowGap, y, third, RowHeight), UWText.T("editor.ask.discard")))
            {
                _leave = null;
                Finish(false);
                leave();
            }
            else if (rows.Action(new Rect(WindowPad + (2f * (third + RowGap)), y, third, RowHeight), UWText.T("editor.ask.back")))
            {
                _leave = null;
            }
        }

        /// <summary>
        /// Leaving the editor (Done, Escape): at once when nothing changed, else after the save
        /// question; leave is what the leaving does (close the menu, back to its main page).
        /// </summary>
        public void RequestLeave(System.Action leave)
        {
            if (_leave != null || leave == null)
                return;

            if (Settings.LayoutEquals(_saved))
            {
                Finish(true);

                leave();
                return;
            }

            _leave = leave;
            _leaveAskedFrame = Time.frameCount;
        }

        /// <summary>The frame the save question came up in: the Escape that asked it is not its answer.</summary>
        private int _leaveAskedFrame = -1;

        /// <summary>The Dialog button is on: the conversation shows its preview with sample text (UWModernConversation).</summary>
        public bool IsPreviewingTalk { get; private set; }

        /// <summary>The save question is up: its Escape is the question's alone, not the game menu's as well.</summary>
        public bool IsAskingLeave => _leave != null;

        /// <summary>Ends the session: writes the settings, or first puts the own layout back.</summary>
        private void Finish(bool save)
        {
            if (!save)
                Restore(_saved);

            Settings.SaveSuspended = false;
            Settings.Save();
        }

        /// <summary>Writes the layout as it stands and goes on: the new state is what leaving compares with and
        /// what Discard goes back to, and it is the own layout now, so the preset row says so.</summary>
        private void SaveNow()
        {
            Settings.SaveSuspended = false;
            Settings.Save();
            Settings.SaveSuspended = true;
            _saved = Settings.TakeLayoutSnapshot();
            _start = UWDataImport.UWData.UWLayoutStart.Custom;
        }

        private void Restore(UWUserSettings.LayoutSnapshot snapshot)
        {
            Settings.RestoreLayout(snapshot);
            Modern.Layout.Reload();
            UWModernBacks.Reloaded();
        }

        /// <summary>
        /// "Preset": the own layout as saved, or a preset copied into it - Modern its default places and
        /// no original pieces, Classic Modular its places, pieces and looks (UWModernClassicPlus), the
        /// backs cleared as it has none. The UI size and the font stay as they are. The values are the
        /// preset table's (UWLayoutPresets).
        /// </summary>
        private void ChooseStart(UWDataImport.UWData.UWLayoutStart start)
        {
            _start = start;
            Restore(_saved);

            if (start == UWDataImport.UWData.UWLayoutStart.Custom)
                return;

            UWDataImport.UWData.UWLayoutPresets.Apply(start, Settings.Data, Modern.ClassicPlus.Game);

            Modern.Layout.Reload();
            UWModernBacks.Reloaded();

            // Modern stands the character panel on the bottom (UWModernPanel): the own layout starting from
            // it keeps the handle there, else the panel would jump to the top.
            if (start == UWDataImport.UWData.UWLayoutStart.Modern && Modern.Panel != null)
                Modern.Layout.MoveDock(UWModernLayout.ElementEnum.CharacterPanel, Modern.Panel.ModernHandleRect());

            // The shelf as wide as the screen leaves beside the stats panel (its size read from the
            // layout just set).
            if (start == UWDataImport.UWData.UWLayoutStart.ClassicModular)
                Settings.ModernStoneShelfWidth = Mathf.Max(UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth,
                    Modern.Layout.StoneShelfMaxWidth - Modern.ClassicPlus.PageWidth);

            _selected = -1;
        }

        /// <summary>The window's rows in its own coordinates, through the drawer (the kit's,
        /// until the end of phase 8b also the IMGUI form's - one code for both).</summary>
        private void DrawWindowRows(IUWRows rows)
        {
            float inner = _windowWidth - (2f * WindowPad);
            float x = WindowPad;

            rows.Enabled = _leave == null;

            rows.Title(new Rect(0f, 0f, _windowWidth, TitleHeight), UWText.T("editor.title"));

            float y = TitleHeight + WindowPad;

            rows.Info(new Rect(x, y, inner, _hintHeight),
                UWText.T("editor.hint"),
                UWRowInfoEnum.Dim);
            y += _hintHeight;

            // The UI size: the base every part's size multiplies.
            DrawStepper(rows, x, y, inner, UiSizeItem());
            y += RowHeight + RowGap;

            // The starting point: the own layout, or a preset copied into it. The segments as wide as
            // their names need ("Classic Modular" does not fit a third).
            float label = rows.LabelWidth(UWText.T("editor.preset")) + RowGap;

            rows.Label(new Rect(x, y, label, RowHeight), UWText.T("editor.preset"));

            int start = rows.Segments(new Rect(x + label, y, inner - label, RowHeight), (int)_start, UWDataImport.UWData.UWLayoutPresets.StartNames);

            if (start != (int)_start)
                ChooseStart((UWDataImport.UWData.UWLayoutStart)start);

            y += RowHeight + RowGap;

            float third = inner / 3f;
            bool panels = rows.Toggle(new Rect(x, y, third, RowHeight), _panelsOut, " " + UWText.T("editor.panels_out"));
            bool dialog = rows.Toggle(new Rect(x + third, y, third, RowHeight), IsPreviewingTalk, " " + UWText.T("editor.dialog"));
            bool snap = rows.Toggle(new Rect(x + (2f * third), y, third, RowHeight), _snap, " " + UWText.T("editor.snap"));

            if (panels != _panelsOut)
                SetPanelsOut(panels);

            IsPreviewingTalk = dialog;
            _snap = snap;
            y += RowHeight + RowGap;

            float buttonThird = (inner - (2f * RowGap)) / 3f;

            if (rows.Action(new Rect(x, y, buttonThird, RowHeight), UWText.T("editor.reset_all")))
                Modern.Layout.ResetAll();

            // SAVE (people look for a button that says so, though leaving asks): what
            // stands is kept and the editor stays open. Grey while nothing has changed since the last save.
            bool enabled = rows.Enabled;

            rows.Enabled = enabled && !Settings.LayoutEquals(_saved);

            if (rows.Action(new Rect(x + buttonThird + RowGap, y, buttonThird, RowHeight), UWText.T("editor.ask.save")))
                SaveNow();

            rows.Enabled = enabled;

            // Done fires on the release (IMGUI buttons do, the kit's as well), so the press reaches
            // nothing behind it once the menu is gone (Done over the minimap would open the big map).
            if (rows.Action(new Rect(x + (2f * (buttonThird + RowGap)), y, buttonThird, RowHeight), UWText.T("editor.done")) && Modern.Hud != null)
                RequestLeave(Modern.Hud.Menu.CloseMenu);

            y += RowHeight + RowGap;

            // The inspector.
            rows.Separator(new Rect(0f, y + 4f, _windowWidth, 1f));
            y += 9f;

            rows.Info(new Rect(x, y, inner, RowHeight), Heading(), UWRowInfoEnum.Heading);
            y += RowHeight + RowGap;

            foreach (InspectorItem item in _items)
            {
                float itemHeight = ItemHeight(rows, item, inner);

                switch (item.Kind)
                {
                    case InspectorKindEnum.Info:
                        rows.Info(new Rect(x, y, inner, itemHeight), item.Label, UWRowInfoEnum.Dim);
                        break;

                    case InspectorKindEnum.Stepper:
                        DrawStepper(rows, x, y, inner, item);
                        break;

                    case InspectorKindEnum.Choice:
                        rows.Label(new Rect(x, y, _labelWidth, RowHeight), item.Label);
                        rows.Enabled = item.Enabled;

                        int chosen = rows.Toolbar(new Rect(x + _labelWidth, y, inner - _labelWidth, RowHeight),
                            Mathf.Clamp(item.Current, 0, item.Choices.Length - 1), item.Choices);

                        rows.Enabled = true;

                        if (chosen != item.Current && item.Enabled && item.Choose != null)
                            item.Choose(chosen);
                        break;

                    case InspectorKindEnum.Radio:
                    {
                        rows.Label(new Rect(x, y, _labelWidth, RowHeight), item.Label);
                        rows.Enabled = item.Enabled;

                        float each = (inner - _labelWidth) / Mathf.Max(1, item.Choices.Length);

                        if (item.Previews != null)
                        {
                            DrawPreviews(rows, x + _labelWidth, y, each, item);
                            rows.Enabled = true;
                            break;
                        }

                        for (int at = 0; at < item.Choices.Length; at++)
                        {
                            bool on = rows.Toggle(new Rect(x + _labelWidth + (at * each), y, each, RowHeight), at == item.Current, string.Empty);

                            if (on && at != item.Current && item.Enabled && item.Choose != null)
                                item.Choose(at);
                        }

                        rows.Enabled = true;
                        break;
                    }

                    case InspectorKindEnum.Action:
                        rows.Label(new Rect(x, y, _labelWidth, RowHeight), item.Label);
                        rows.Enabled = item.Enabled;

                        if (rows.Action(new Rect(x + _labelWidth, y, inner - _labelWidth, RowHeight), item.Choices[0])
                            && item.Choose != null)
                            item.Choose(0);

                        rows.Enabled = true;
                        break;
                }

                y += itemHeight + RowGap;
            }
        }

        /// <summary>A radio row's choices as samples (InspectorItem.Previews), through the drawer
        /// (Samples); a click on another one chooses it.</summary>
        private void DrawPreviews(IUWRows rows, float x, float y, float each, InspectorItem item)
        {
            int pressed = rows.Samples(x, y, each, RowHeight, item.Previews, item.Current, item.Enabled);

            if (pressed >= 0 && item.Choose != null)
                item.Choose(pressed);
        }

        /// <summary>A row with its name, - , the value and + (the drawer's Stepper).</summary>
        private void DrawStepper(IUWRows rows, float x, float y, float width, InspectorItem item)
        {
            int step = rows.Stepper(new Rect(x, y, width, RowHeight), _labelWidth, StepButtonWidth, item.Label, item.Value,
                item.CanDown, item.CanUp);

            if (step != 0 && item.Choose != null)
                item.Choose(step < 0 ? 0 : 1);
        }

        /// <summary>The pointer (screen pixels, y up) is on the editor's window.</summary>
        private bool WindowContains(Vector2 pointer)
        {
            return _windowScreenRect.width > 0f && _windowScreenRect.Contains(pointer);
        }


        // ------------------------------------------------- Building

        private void Build()
        {
            // Over the HUD, the bags, the pointer's thing, the boxes and the conversation's preview (46).
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern layout editor", UWUiSorting.LayoutEditor);

            RectTransform rootRect = (RectTransform)_canvas.transform;

            for (int at = 0; at < UWModernLayout.ElementCount; at++)
            {
                _lines[at] = new Image[4];

                for (int line = 0; line < 4; line++)
                    _lines[at][line] = UWUiKit.CreateImage(rootRect, "Frame", s_goldDim);

                _tags[at] = UWUiKit.CreateImage(rootRect, "Tag", Color.black);
                _tagTexts[at] = UWUiKit.CreateText(rootRect, "Name", TextAnchor.MiddleCenter, UWModernPalette.Text, UWUiKit.EditorText);
                _handles[at] = UWUiKit.CreateImage(rootRect, "Handle", UWModernPalette.Gold);
                _percents[at] = UWUiKit.CreateText(rootRect, "Size", TextAnchor.LowerRight, UWModernPalette.Text, UWUiKit.EditorText);
            }

            _grips[0] = UWUiKit.CreateImage(rootRect, "Grip left", UWModernPalette.Gold);
            _grips[1] = UWUiKit.CreateImage(rootRect, "Grip right", UWModernPalette.Gold);
            _scrollGrip = UWUiKit.CreateImage(rootRect, "Scroll grip", UWModernPalette.Gold);
            for (int line = 0; line < 4; line++)
                _dockOutline[line] = UWUiKit.CreateImage(rootRect, "Docked panel outline", s_guide);

            _guideLineX = UWUiKit.CreateImage(rootRect, "Guide x", s_guide);
            _guideLineY = UWUiKit.CreateImage(rootRect, "Guide y", s_guide);
        }
    }
}
