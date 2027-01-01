using System;
using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE WINDOWS' ROWS ON THE KIT: the row vocabulary of IUWRows drawn with the uGUI kit (UWUiKit) on a canvas of its own
    /// (UWUiSorting.KitWindows), so the setup bar and its windows take their clicks from the pointer of our own
    /// (UWPointer), not from the system pointer's events.
    ///
    /// DRAWN IMMEDIATE-MODE, KEPT LIKE uGUI: the host calls the rows once a frame between Begin and End, in
    /// drawing order, fed by plain values; each call takes the next of a pool
    /// of uGUI pieces (a fill, a picture, a text) and sets it only where something changed, and End hides
    /// what this frame left unused. So the page tables, the page drawer (UWSetupPageDrawer) and the
    /// dialogs' frames stay as they are, and the hierarchy's order is the drawing order.
    ///
    /// THE LOOK is UWGuiTheme's: the palette, the interface font (UWInterfaceFont) and the setup family's
    /// sizes; the rectangles are in layout units (720 lines high, the
    /// canvas scaled by UWGuiTheme.Scale). Label columns, choices, buttons and bar items are SIZED BY THEIR TEXT
    /// (UWRowSizing; SizesByText), and a line too long for its width wraps below its first line instead of
    /// running on under its neighbour.
    ///
    /// CLICKS: release-based - the first piece drawn under the pointer when the left
    /// button goes down takes the press, and it counts when the button comes up over that piece again -
    /// through the modern root's gate (UWModernUi.WindowTakesPointer), from the Input System, without an
    /// EventSystem, as the modern parts take theirs. The gamepad's pointer presses its own mouse's button
    /// (UWPointer.PadButton), and the left button here is UWPointer's, so its clicks arrive the same way. KEYS: UWKitKeyNav (F10 and the
    /// arrows; Left and Right move a slider with the focus, and a scrolled
    /// area scrolls to show the entry the keys put the focus on);
    /// TYPING: TextField on UWTextEntry and UWTypedKeys, locking the game's keys meanwhile (IsTyping,
    /// UWInputLayers).
    /// </summary>
    public sealed class UWKitRows : IUWRows
    {
        private UWInput Input => _scene.Input;

        // ------------------------------------------------- The IMGUI form's numbers

        private const float ArrowPitch = 30f;

        private const float ArrowSize = 26f;

        private const float SliderDrop = 8f;

        private const float SliderHeight = 20f;

        private const float DoneWidth = 110f;

        private const float DoneHeight = 30f;

        /// <summary>The Done button's right edge stands this far from the dialog's (130 - 110).</summary>
        private const float DoneRightGap = 20f;

        private const float DoneFromBottom = 46f;

        // ------------------------------------------------- The kit's own pieces

        /// <summary>The slider's groove and thumb, centred where IMGUI's skin drew them (6 below the
        /// slider's top, 14 below the row's).</summary>
        private const float GrooveCentre = 6f;

        private const float GrooveHeight = 4f;

        private const float ThumbWidth = 10f;

        private const float ThumbHeight = 16f;

        /// <summary>The switch's box, and where its text starts (the skin toggle's left padding).</summary>
        private const float ToggleBox = 14f;

        private const float ToggleTextLeft = 15f;

        /// <summary>A scrolled area's bar, inside the view on the right as IMGUI's.</summary>
        private const float ScrollBarWidth = 15f;

        /// <summary>A wheel notch moves a scrolled area as far as IMGUI's.</summary>
        private const float WheelStep = 20f;

        /// <summary>A greyed row's colours lose half their strength, as IMGUI draws a disabled control.</summary>
        private const float DisabledAlpha = 0.5f;

        /// <summary>How a text is drawn.</summary>
        private struct Look
        {
            public int Size;

            public Color Colour;

            public TextAnchor Anchor;

            /// <summary>Left and right inside the piece.</summary>
            public float Padding;

            public bool Wraps;

            /// <summary>Unity's rich text tags count (Paragraph).</summary>
            public bool Rich;

            public bool Bold;
        }

        private static Look MakeLook(int size, Color colour, TextAnchor anchor, float padding = 0f, bool wraps = false)
        {
            return new Look { Size = size, Colour = colour, Anchor = anchor, Padding = padding, Wraps = wraps };
        }

        // The setup family's looks (UWGuiTheme.Setup* sizes), or the layout editor's (UWGuiTheme.LayoutEditor* sizes:
        // 15 points, the heading 16 in the accent colour, the hints 13 from the top).

        /// <summary>The window the rows are drawn for (the constructor's).</summary>
        private readonly UWRowLookEnum _look;

        private bool IsEditor => _look == UWRowLookEnum.LayoutEditor;

        /// <summary>The font every piece of this drawer is set in and measured with: the interface font,
        /// in the game menu's look the modern font, in the letter grid's the
        /// IMGUI skin's own (GUI.skin.label's: LegacyRuntime).</summary>
        private Font PieceFont
        {
            get
            {
                switch (_look)
                {
                    case UWRowLookEnum.GameMenu:
                        return UWInterfaceFont.ModernOrInterface;

                    case UWRowLookEnum.LetterGrid:
                        if (s_skinFont == null)
                        {
                            s_skinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                            // The language's installed fonts behind it.
                            UWFallbackFont.Follow(s_skinFont);
                        }

                        return s_skinFont;

                    default:
                        return UWInterfaceFont.Font;
                }
            }
        }

        private static Font s_skinFont;

        /// <summary>The rows' type size: labels, values, buttons, choices, switches, list rows, text fields.</summary>
        private int TextSize => IsEditor ? UWGuiTheme.LayoutEditorTextSize : UWGuiTheme.SetupTextSize;

        private Look HeadingLook => IsEditor
            ? MakeLook(UWGuiTheme.LayoutEditorTitleSize, _palette.Accent, TextAnchor.MiddleLeft)
            : MakeLook(UWGuiTheme.SetupHeadingSize, _palette.Text, TextAnchor.MiddleLeft);

        private Look RowLook => MakeLook(TextSize, _palette.Text, TextAnchor.MiddleLeft);

        private Look ValueLook => MakeLook(TextSize, _palette.Text, TextAnchor.MiddleCenter);

        private Look DimLook(Color colour) => IsEditor
            ? MakeLook(UWGuiTheme.LayoutEditorHintSize, colour, TextAnchor.UpperLeft, 0f, true)
            : MakeLook(UWGuiTheme.SetupHintSize, colour, TextAnchor.MiddleLeft, 0f, true);

        /// <summary>The setup family's dim look whatever the window (the accent and error lines, which
        /// are set in the setup sizes in either look).</summary>
        private static Look SetupDimLook(Color colour) => MakeLook(UWGuiTheme.SetupHintSize, colour, TextAnchor.MiddleLeft, 0f, true);

        // ------------------------------------------------- The theme

        /// <summary>The palette this pass draws in: the theme in force, taken at each Begin (so a switch in
        /// the Colours window shows at once), or FixedPalette.</summary>
        private UWGuiTheme.Palette _palette = UWGuiTheme.Plain;

        /// <summary>A palette this drawer keeps whatever theme is chosen (the debug panel's: Plain), null
        /// for the theme in force.</summary>
        public UWGuiTheme.Palette FixedPalette { get; set; }

        // ------------------------------------------------- The pieces

        /// <summary>One piece of the pool: a group at a rectangle with a fill, a picture and a text in it,
        /// each made on its first use; a clip (a scrolled area, a text field) holds the pieces drawn inside
        /// it in Inside.</summary>
        private sealed class Slot
        {
            public RectTransform Rect;

            public Image Fill;

            public RawImage Picture;

            public Text Label;

            public RectTransform Inside;

            public Transform Parent;

            public Rect At = new Rect(float.NaN, 0f, 0f, 0f);

            public bool Shown;

            public float LabelPadding = float.NaN;
        }

        /// <summary>Where the pieces drawn now go: the root or a clip's inside, the offset from the
        /// callers' coordinates to the parent's, and to the root's, and the clip in root coordinates.</summary>
        private sealed class Layer
        {
            public Transform Parent;

            public Vector2 ToParent;

            public Vector2 ToRoot;

            public Rect Clip;

            public int NextSibling;

            /// <summary>The scrolled area the pieces drawn now lie in: its layer's index
            /// and its count in drawing order (BeginScroll), -1 for none.</summary>
            public int ScrollLayer = -1;

            public int ScrollOrdinal = -1;
        }

        private readonly Transform _owner;

        private readonly int _sortingOrder;

        private Canvas _canvas;

        private CanvasScaler _scaler;

        private RectTransform _root;

        private readonly List<Slot> _slots = new List<Slot>();

        private int _slot;

        private readonly List<Layer> _layers = new List<Layer>();

        private int _layer;

        private bool _drawing;

        private bool _enabled = true;

        private float _scale = 1f;

        /// <summary>The kit's arrow-key navigation.</summary>
        public readonly UWKitKeyNav KeyNav = new UWKitKeyNav();

        private readonly UWSceneObjects _scene;

        /// <summary>The window's place among what lies under the pointer; null for one that takes no click.</summary>
        private readonly UWDataImport.UWData.UWPointerLayer? _pointerLayer;

        /// <summary>look: the window's own type (the layout editor's).</summary>
        public UWKitRows(UWSceneObjects scene, Transform owner, int sortingOrder, UWDataImport.UWData.UWPointerLayer? pointerLayer,
            UWRowLookEnum look = UWRowLookEnum.Setup)
        {
            _pointerLayer = pointerLayer;
            _scene = scene;
            _owner = owner;
            _sortingOrder = sortingOrder;
            _look = look;
            // The field's line decides what it takes: the one filter, or any text (TypesAnyText, 8b.2).
            _entry = new UWTextEntry(_scene.Input, OnCharacter, character => _line.Takes(character));
        }

        /// <summary>The screen's width in layout units (the IMGUI windows' Screen.width / Scale).</summary>
        public float Width => Screen.width / _scale;

        // ------------------------------------------------- The frame

        /// <summary>
        /// Starts a frame of drawing. Not shown: the canvas goes off, a text field lets go, and the host
        /// draws nothing until the next Begin. takesKeys: the arrow keys may step (UWKitKeyNav);
        /// arrowActivates: the first arrow switches the navigation on; keysElsewhere: a text input
        /// elsewhere has the keyboard (the IMGUI navigation's own rule; the debug
        /// tools' input lines, on the debug panel's own kit drawer).
        /// </summary>
        public void Begin(bool shown, bool takesKeys, bool arrowActivates, bool keysElsewhere)
        {
            _drawing = shown;

            if (!shown)
            {
                if (_canvas != null && _canvas.enabled)
                    _canvas.enabled = false;

                LetGoOfField();
                _active = 0;

                return;
            }

            EnsureCanvas();

            if (!_canvas.enabled)
                _canvas.enabled = true;

            _palette = FixedPalette ?? UWGuiTheme.Current;

            float scale = UWGuiTheme.Scale;

            if (scale != _scale)
            {
                _scale = scale;
                _widths.Clear();
                _heights.Clear();
            }

            if (_scaler.scaleFactor != _scale)
                _scaler.scaleFactor = _scale;

            Vector2 size = new Vector2(Width, UWGuiTheme.ReferenceHeight);

            if (_root.sizeDelta != size)
                _root.sizeDelta = size;

            if (_language != UWText.LanguageVersion)
            {
                _language = UWText.LanguageVersion;
                _widths.Clear();
                _heights.Clear();
            }

            ReadPointer();
            ReadTyping();

            KeyNav.Begin(takesKeys && !IsTyping && !keysElsewhere, arrowActivates);
            BeginReveal();

            _slot = 0;
            _layer = 0;
            _nextId = 0;
            _activeSeen = 0;
            _enabled = true;
            PointerWithheld = false;
            _fieldDrawn = false;
            _fieldHit = false;
            _areaDrawn = false;

            Layer root = LayerAt(0);

            root.Parent = _root;
            root.ToParent = Vector2.zero;
            root.ToRoot = Vector2.zero;
            root.Clip = new Rect(float.MinValue / 4f, float.MinValue / 4f, float.MaxValue / 2f, float.MaxValue / 2f);
            root.NextSibling = 0;
            root.ScrollLayer = -1;
            root.ScrollOrdinal = -1;
        }

        /// <summary>Ends the frame: what it left unused hides, a press ends with the button's release,
        /// a text field no longer drawn or clicked beside lets go, and a text area no longer drawn.</summary>
        public void End()
        {
            if (!_drawing)
                return;

            for (int at = _slot; at < _slots.Count; at++)
            {
                Slot slot = _slots[at];

                if (slot.Shown)
                {
                    slot.Rect.gameObject.SetActive(false);
                    slot.Shown = false;
                }
            }

            if (_active != 0 && (_activeSeen != _active || !_held))
                _active = 0;

            if (_focusField != null && (!_fieldDrawn || (_down && !_fieldHit)))
                LetGoOfField();

            if (!_areaDrawn)
                LetGoOfArea();

            _enter = false;
            _escape = false;
            _escapedField = null;

            KeyNav.End();
            _drawing = false;
        }

        /// <summary>The text field's typing ends with the window (the host's OnDestroy).</summary>
        public void Dispose()
        {
            LetGoOfField();
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
                return;

            _canvas = UWUiKit.CreateOverlayCanvas(_owner, "Kit Windows Canvas", _sortingOrder);
            _scaler = _canvas.GetComponent<CanvasScaler>();
            _root = UWUiKit.CreateGroup(_canvas.transform, "Rows", UWUiKit.TopLeft);
            _root.anchoredPosition = Vector2.zero;
        }

        private Layer LayerAt(int at)
        {
            while (_layers.Count <= at)
                _layers.Add(new Layer());

            return _layers[at];
        }

        // ------------------------------------------------- The pointer

        private bool _hasPointer;

        /// <summary>The pointer in layout units from the top-left corner.</summary>
        private Vector2 _pointer;

        private bool _down;

        private bool _up;

        private bool _held;

        /// <summary>The right button went down this frame (the Controls window's key left empty, Rebind).</summary>
        private bool _rightDown;

        private float _wheel;

        /// <summary>The pieces that take the pointer count themselves in drawing order.</summary>
        private int _nextId;

        /// <summary>The piece that took the press (0: none), and whether it was drawn this frame.</summary>
        private int _active;

        private int _activeSeen;

        /// <summary>Where the pointer holds a dragged piece or a scroll bar's thumb.</summary>
        private Vector2 _dragOffset;

        private void ReadPointer()
        {
            _down = false;
            _up = false;
            _held = false;
            _rightDown = false;
            _wheel = 0f;
            // Nothing lights, takes a press or turns with the wheel under another window (UWPointerLayers).
            _hasPointer = _scene.Modern.WindowTakesPointer(out Vector2 screen) && _pointerLayer.HasValue
                && _scene.PointerLayers.Reaches(_pointerLayer.Value);

            if (!_hasPointer)
                return;

            _pointer = new Vector2(screen.x / _scale, (Screen.height - screen.y) / _scale);

            // The press that became a binding in the Controls window presses nothing there.
            bool isPressBound = Input.Bindings.WaitJustEnded;

            _down = Input.Pointer.LeftPressed && !isPressBound;
            _up = Input.Pointer.LeftReleased;
            _held = Input.Pointer.LeftHeld;
            _rightDown = Input.Pointer.RightPressed && !isPressBound;
            _wheel = Input.Pointer.Scroll.y;
        }

        /// <summary>
        /// THE POINTER WITHHELD from the pieces drawn while this is on: nothing
        /// lights, takes a press or turns with the wheel, and switched off again the pieces drawn after
        /// take it - a window under a modal question (the layout editor's save question) is drawn first with it on, the
        /// question after with it off. Off at Begin.
        /// </summary>
        public bool PointerWithheld { get; set; }

        /// <summary>The pointer is there for the piece being drawn.</summary>
        private bool PointerOn => _hasPointer && !PointerWithheld;

        /// <summary>A piece that takes the pointer: whether the pointer is over it (over), it was
        /// clicked - pressed and released over it - (clicked), and the button holds it (holding, the
        /// pointer anywhere). Greyed pieces take nothing.</summary>
        private int Control(Rect rect, out bool over, out bool clicked, out bool holding)
        {
            int id = ++_nextId;
            Layer layer = _layers[_layer];

            over = PointerOn && layer.Clip.Contains(_pointer)
                && new Rect(rect.position + layer.ToRoot, rect.size).Contains(_pointer);

            if (_enabled && _down && _active == 0 && over)
                _active = id;

            if (_active == id)
                _activeSeen = id;

            clicked = _enabled && _active == id && _up && over;
            holding = _active == id && (_held || _up);

            return id;
        }

        /// <summary>A right press on a piece this frame, with nothing holding the left button (the
        /// Controls window's key left empty). Greyed pieces take nothing.</summary>
        private bool RightPressedOn(Rect rect)
        {
            Layer layer = _layers[_layer];

            return _enabled && _rightDown && _active == 0 && PointerOn && layer.Clip.Contains(_pointer)
                && new Rect(rect.position + layer.ToRoot, rect.size).Contains(_pointer);
        }

        /// <summary>The pointer is over the piece and nothing else holds the button.</summary>
        private bool Hover(int id, bool over)
        {
            return _enabled && over && (_active == 0 || _active == id);
        }

        /// <summary>The pointer in the callers' coordinates of the current layer.</summary>
        private Vector2 PointerHere => _pointer - _layers[_layer].ToRoot;

        /// <summary>A rectangle of the current layer in the screen's pixels from the bottom left, as the pointer's place is
        /// given.</summary>
        public Rect OnScreen(Rect rect)
        {
            Vector2 root = rect.position + _layers[_layer].ToRoot;

            return new Rect(root.x * _scale, Screen.height - ((root.y + rect.height) * _scale), rect.width * _scale, rect.height * _scale);
        }

        // ------------------------------------------------- Drawing the pieces

        private Slot TakeSlot(Rect rect)
        {
            Slot slot;

            if (_slot < _slots.Count)
                slot = _slots[_slot];
            else
            {
                slot = new Slot { Rect = UWUiKit.CreateGroup(_root, "Piece", UWUiKit.TopLeft), Parent = _root, Shown = true };
                _slots.Add(slot);
            }

            _slot++;

            Layer layer = _layers[_layer];

            if (slot.Parent != layer.Parent)
            {
                slot.Rect.SetParent(layer.Parent, false);
                slot.Parent = layer.Parent;
            }

            int index = layer.NextSibling++;

            if (slot.Rect.GetSiblingIndex() != index)
                slot.Rect.SetSiblingIndex(index);

            if (!slot.Shown)
            {
                slot.Rect.gameObject.SetActive(true);
                slot.Shown = true;
            }

            Rect at = new Rect(rect.position + layer.ToParent, rect.size);

            if (at != slot.At)
            {
                slot.At = at;
                slot.Rect.anchoredPosition = new Vector2(at.x, -at.y);
                slot.Rect.sizeDelta = at.size;
            }

            return slot;
        }

        private Color Tint(Color colour)
        {
            return _enabled ? colour : new Color(colour.r, colour.g, colour.b, colour.a * DisabledAlpha);
        }

        private static void SetFill(Slot slot, bool on, Color colour)
        {
            if (slot.Fill == null)
            {
                if (!on)
                    return;

                slot.Fill = UWUiKit.CreateImage(slot.Rect, "Fill", UWUiKit.TopLeft, UWUiKit.TopLeft, colour);
                UWUiKit.Stretch(slot.Fill.rectTransform);
                slot.Fill.rectTransform.SetAsFirstSibling();
            }

            if (slot.Fill.enabled != on)
                slot.Fill.enabled = on;

            if (on && slot.Fill.color != colour)
                slot.Fill.color = colour;
        }

        /// <summary>The whole picture, stretched (a RawImage's own uvRect).</summary>
        private static readonly Rect s_fullPicture = new Rect(0f, 0f, 1f, 1f);

        private static void SetPicture(Slot slot, Texture texture, Color colour)
        {
            SetPicture(slot, texture, colour, s_fullPicture);
        }

        /// <summary>A picture over the piece; uv the part of it shown, beyond 0 to 1 repeated where the
        /// texture wraps (the carved grounds' clouds and grain) - set back to the whole
        /// picture for any other, since the pool hands a piece to whatever is drawn next.</summary>
        private static void SetPicture(Slot slot, Texture texture, Color colour, Rect uv)
        {
            bool on = texture != null;

            if (slot.Picture == null)
            {
                if (!on)
                    return;

                slot.Picture = UWUiKit.CreateRawImage(slot.Rect, "Picture", UWUiKit.TopLeft, UWUiKit.TopLeft, true);
                UWUiKit.Stretch(slot.Picture.rectTransform);
            }

            if (slot.Picture.enabled != on)
                slot.Picture.enabled = on;

            if (!on)
                return;

            if (slot.Picture.texture != texture)
                slot.Picture.texture = texture;

            if (slot.Picture.color != colour)
                slot.Picture.color = colour;

            if (slot.Picture.uvRect != uv)
                slot.Picture.uvRect = uv;
        }

        private void SetLabel(Slot slot, string text, in Look look)
        {
            bool on = !string.IsNullOrEmpty(text);

            if (slot.Label == null)
            {
                if (!on)
                    return;

                slot.Label = UWUiKit.CreateText(slot.Rect, "Text", UWUiKit.TopLeft, UWUiKit.TopLeft, look.Anchor, look.Colour,
                    new UWUiKit.TextStyle { Font = UWUiKit.TextFontEnum.Interface, Effect = UWUiKit.TextEffectEnum.None, KeepsItsFont = true });
                slot.Label.supportRichText = false;
                UWUiKit.Stretch(slot.Label.rectTransform);

                if (slot.Label.font != PieceFont)
                    slot.Label.font = PieceFont;
            }

            Text label = slot.Label;

            if (label.enabled != on)
                label.enabled = on;

            if (!on)
                return;

            if (label.supportRichText != look.Rich)
                label.supportRichText = look.Rich;

            if (label.text != text)
                label.text = text;

            if (label.fontSize != look.Size)
                label.fontSize = look.Size;

            Color colour = Tint(look.Colour);

            if (label.color != colour)
                label.color = colour;

            if (label.alignment != look.Anchor)
                label.alignment = look.Anchor;

            FontStyle style = look.Bold ? FontStyle.Bold : FontStyle.Normal;

            if (label.fontStyle != style)
                label.fontStyle = style;

            HorizontalWrapMode wrap = look.Wraps ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;

            if (label.horizontalOverflow != wrap)
                label.horizontalOverflow = wrap;

            if (slot.LabelPadding != look.Padding)
            {
                slot.LabelPadding = look.Padding;
                label.rectTransform.offsetMin = new Vector2(look.Padding, 0f);
                label.rectTransform.offsetMax = new Vector2(-look.Padding, 0f);
            }
        }

        /// <summary>A plain colour over the rectangle.</summary>
        private void DrawFill(Rect rect, Color colour)
        {
            Slot slot = TakeSlot(rect);

            SetFill(slot, true, Tint(colour));
            SetPicture(slot, null, Color.white);
            SetLabel(slot, null, default);
        }

        /// <summary>A text over the rectangle, on a ground when withGround.</summary>
        private void DrawText(Rect rect, string text, in Look look, bool withGround = false, Color ground = default)
        {
            Slot slot = TakeSlot(rect);

            SetFill(slot, withGround, Tint(ground));
            SetPicture(slot, null, Color.white);
            SetLabel(slot, text, look);
        }

        /// <summary>The navigation's gold frame round a piece with the focus; in a theme with a glow (Stone:
        /// the runes' ember) a soft frame of it outside the gold one first.</summary>
        private void FocusFrame(Rect rect)
        {
            const float Frame = UWKitKeyNav.FocusFrame;
            Color colour = _palette.Focus;
            Color glow = _palette.FocusGlow;
            bool enabled = _enabled;

            _enabled = true;

            if (glow.a > 0f)
            {
                Rect outer = new Rect(rect.x - Frame, rect.y - Frame, rect.width + (2f * Frame), rect.height + (2f * Frame));

                DrawFill(new Rect(outer.x, outer.y, outer.width, Frame), glow);
                DrawFill(new Rect(outer.x, outer.yMax - Frame, outer.width, Frame), glow);
                DrawFill(new Rect(outer.x, rect.y, Frame, rect.height), glow);
                DrawFill(new Rect(outer.xMax - Frame, rect.y, Frame, rect.height), glow);
            }

            DrawFill(new Rect(rect.x, rect.y, rect.width, Frame), colour);
            DrawFill(new Rect(rect.x, rect.yMax - Frame, rect.width, Frame), colour);
            DrawFill(new Rect(rect.x, rect.y, Frame, rect.height), colour);
            DrawFill(new Rect(rect.xMax - Frame, rect.y, Frame, rect.height), colour);
            _enabled = enabled;
        }

        /// <summary>A navigation entry at rect: true when a key pressed it (a greyed piece is counted, as
        /// in IMGUI, but not pressed); its frame is drawn by FocusFrame after the piece.</summary>
        private bool Entry(Rect rect, out bool focused)
        {
            bool pressed = KeyNav.Entry(out focused);

            if (focused)
                FocusDrawn(rect);

            return pressed && _enabled;
        }

        // ------------------------------------------------- The view follows the focus

        // THE VIEW FOLLOWS THE FOCUS: when the arrow keys put the focus
        // on an entry (or move the slider with it) that a scrolled area holds out of view, the area scrolls
        // by the least that shows it whole (UWKeyNavRules.RevealScroll) - the Remastered effects, the
        // Controls lists, Motion, the resolutions and the folder list. The entry's place is known only once
        // it is drawn, after its area's BeginScroll, so the area scrolls in the next frame's BeginScroll -
        // the same area by its count in drawing order. An entry outside any scrolled area is offered to the
        // host instead (FocusToReveal: the palette effects' window moves itself on the screen). The wheel and
        // the bar scroll as usual; the view follows only a change the keys made.

        /// <summary>The focus the last frame was drawn with.</summary>
        private int _seenFocus = -1;

        /// <summary>The entry with the focus is to be shown whole when it is drawn this frame.</summary>
        private bool _revealFocus;

        /// <summary>The scrolled areas of this frame so far, counted in drawing order.</summary>
        private int _scrollCount;

        /// <summary>The scrolled area (its count) that scrolls in the next frame to show _revealTop to
        /// _revealBottom of its inside; -1 for none. Taken over by _applyScroll at Begin.</summary>
        private int _revealScroll = -1;

        private int _applyScroll = -1;

        private float _revealTop;

        private float _revealBottom;

        /// <summary>The focused entry drawn outside any scrolled area this frame, in the root's coordinates,
        /// for FocusToReveal.</summary>
        private bool _revealOutside;

        private Rect _revealOutsideRect;

        /// <summary>At Begin, after the keys: the request of the last frame is this frame's to apply; a
        /// focus moved by the keys (or a slider moved) is to be shown.</summary>
        private void BeginReveal()
        {
            int focus = KeyNav.Focus;

            _applyScroll = _revealScroll;
            _revealScroll = -1;
            _scrollCount = 0;
            _revealOutside = false;
            _revealFocus = focus >= 0 && (focus != _seenFocus || KeyNav.Slides);
            _seenFocus = focus;
        }

        /// <summary>The entry with the focus is drawn at rect (the callers' coordinates of the current
        /// layer): where it is to be shown, its place inside its scrolled area is kept for that area's next
        /// BeginScroll, the focus frame's glow included - or, outside any, for FocusToReveal.</summary>
        private void FocusDrawn(Rect rect)
        {
            if (!_revealFocus)
                return;

            _revealFocus = false;
            Reveal(rect);
        }

        /// <summary>Asks for rect (the callers' coordinates of the current layer) to be shown in the next frame.</summary>
        private void Reveal(Rect rect)
        {
            Layer layer = _layers[_layer];
            Rect root = new Rect(rect.position + layer.ToRoot, rect.size);

            if (layer.ScrollLayer < 0)
            {
                _revealOutside = true;
                _revealOutsideRect = root;

                return;
            }

            // The inside's coordinates of the area: the root's less where the inside's corner lies.
            float inside = _layers[layer.ScrollLayer].ToRoot.y;

            _revealScroll = layer.ScrollOrdinal;
            _revealTop = root.yMin - inside - UWKitKeyNav.FocusFrame;
            _revealBottom = root.yMax - inside + UWKitKeyNav.FocusFrame;
        }

        /// <summary>The entry the keys put the focus on this frame was drawn outside any scrolled area, at
        /// rect (layout units from the screen's top-left corner): true once, then taken. A host whose
        /// window can stand partly off the screen moves it so the entry shows (the palette effects').</summary>
        public bool FocusToReveal(out Rect rect)
        {
            rect = _revealOutsideRect;

            bool reveal = _revealOutside;

            _revealOutside = false;

            return reveal;
        }

        /// <summary>Starts a clip: what is drawn until EndClip lies inside view and is cut at its
        /// edges. origin: the point of the callers' coordinates that lands on the view's top-left corner
        /// (0,0 for a scroll view's content, the view's own corner for a field drawn in the outer ones);
        /// scroll moves the inside up and left.</summary>
        private void BeginClip(Rect view, Vector2 origin, Vector2 scroll)
        {
            Layer outer = _layers[_layer];
            Slot slot = TakeSlot(view);

            SetFill(slot, false, Color.clear);
            SetPicture(slot, null, Color.white);
            SetLabel(slot, null, default);

            if (slot.Inside == null)
            {
                slot.Inside = UWUiKit.CreateClipArea(slot.Rect, "Inside", UWUiKit.TopLeft);
                UWUiKit.Stretch(slot.Inside);
            }

            Rect viewRoot = new Rect(view.position + outer.ToRoot, view.size);
            Layer inner = LayerAt(++_layer);

            inner.Parent = slot.Inside;
            inner.ToParent = -origin - scroll;
            inner.ToRoot = viewRoot.position - origin - scroll;
            inner.Clip = Intersect(outer.Clip, viewRoot);
            inner.NextSibling = 0;
            // Inside a scrolled area still (a clip of its own does not scroll); BeginScroll sets its own.
            inner.ScrollLayer = outer.ScrollLayer;
            inner.ScrollOrdinal = outer.ScrollOrdinal;
        }

        private void EndClip()
        {
            if (_layer > 0)
                _layer--;
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            float x = Mathf.Max(a.xMin, b.xMin);
            float y = Mathf.Max(a.yMin, b.yMin);

            return Rect.MinMaxRect(x, y, Mathf.Max(x, Mathf.Min(a.xMax, b.xMax)), Mathf.Max(y, Mathf.Min(a.yMax, b.yMax)));
        }

        // ------------------------------------------------- Measuring

        private readonly TextGenerator _generator = new TextGenerator();

        private readonly Dictionary<(string, int), float> _widths = new Dictionary<(string, int), float>();

        private readonly Dictionary<(string, int, int), float> _heights = new Dictionary<(string, int, int), float>();

        private int _language = -1;

        /// <summary>The settings a Text of the canvas generates with (as Text.GetGenerationSettings makes
        /// them: the size in layout units, the canvas' scale as the scale factor, the extents in layout
        /// units), so a measure is what the canvas draws.</summary>
        private TextGenerationSettings Settings(int size, float wrapWidth, bool rich = false)
        {
            bool wraps = wrapWidth > 0f;

            return new TextGenerationSettings
            {
                font = PieceFont,
                fontSize = size,
                fontStyle = FontStyle.Normal,
                lineSpacing = 1f,
                richText = rich,
                scaleFactor = _scale,
                color = Color.white,
                textAnchor = TextAnchor.UpperLeft,
                alignByGeometry = false,
                resizeTextForBestFit = false,
                updateBounds = false,
                verticalOverflow = VerticalWrapMode.Overflow,
                horizontalOverflow = wraps ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow,
                generationExtents = new Vector2(wraps ? wrapWidth : 0f, 0f),
                pivot = Vector2.zero,
                generateOutOfBounds = true
            };
        }

        /// <summary>A text's width in layout units at a size, measured as the canvas draws it (the font
        /// at the size times the scale, back in layout units).</summary>
        private float TextWidthAtSize(string text, int size)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;

            if (_widths.TryGetValue((text, size), out float width))
                return width;

            width = _generator.GetPreferredWidth(text, Settings(size, 0f)) / _scale;
            _widths[(text, size)] = width;

            return width;
        }

        /// <summary>A text's height wrapped at a width, in layout units.</summary>
        private float TextHeightAtSize(string text, int size, float width, bool rich = false)
        {
            string measuredText = string.IsNullOrEmpty(text) ? " " : text;
            int roundedWidth = Mathf.RoundToInt(width);
            // Rich text measures otherwise (its tags take no room): kept apart by a mark the plain text never starts with.
            string key = rich ? "\u0001" + measuredText : measuredText;

            if (_heights.TryGetValue((key, size, roundedWidth), out float height))
                return height;

            height = _generator.GetPreferredHeight(measuredText, Settings(size, Mathf.Max(1f, width), rich)) / _scale;
            _heights[(key, size, roundedWidth)] = height;

            return height;
        }

        public float Paragraph(float left, float top, float width, string text, bool rich)
        {
            Look look = MakeLook(TextSize, _palette.Text, TextAnchor.UpperLeft, 0f, true);

            look.Rich = rich;

            float height = TextHeightAtSize(text, look.Size, width, rich);

            DrawText(new Rect(left, top, width, height), text, look);

            return height;
        }

        public float ParagraphHeight(string text, float width, bool rich)
        {
            return TextHeightAtSize(text, TextSize, width, rich);
        }

        // ------------------------------------------------- IUWRows: sizes

        public bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; }
        }

        /// <summary>The kit sizes by text (UWRowSizing).</summary>
        public bool SizesByText => true;

        public float TextWidth(string text, UWRowInfoEnum look)
        {
            return TextWidthAtSize(text, InfoLook(look).Size);
        }

        public float TextHeight(string text, UWRowInfoEnum look, float width)
        {
            Look infoLook = InfoLook(look);

            return infoLook.Wraps ? TextHeightAtSize(text, infoLook.Size, width) : TextHeightAtSize(text, infoLook.Size, 10000f);
        }

        public float ToggleWidth(string text)
        {
            return ToggleTextLeft + TextWidthAtSize(text, TextSize);
        }

        /// <summary>A small switch's width (Toggle with size): its box, the gap and its text at size.</summary>
        public float ToggleWidth(string text, int size)
        {
            return SmallToggleBox(size) + SmallToggleGap + TextWidthAtSize(text, size);
        }

        /// <summary>A small switch's box at text size size: as tall as the text's capitals, never under 8.</summary>
        public static float SmallToggleBox(int size)
        {
            return Mathf.Max(8f, Mathf.Round(size * 0.85f));
        }

        private const float SmallToggleGap = 4f;

        public float FitWidth(string text, float nominal)
        {
            return UWRowSizing.Fit(TextWidthAtSize(text, TextSize), nominal);
        }

        public float LabelWidth(string text)
        {
            return TextWidthAtSize(text, TextSize);
        }

        // ------------------------------------------------- IUWRows: frames

        public Rect Dialog(float screenWidth, float maxWidth, float top, float height)
        {
            float width = Mathf.Min(maxWidth, screenWidth - 40f);
            Rect dialog = new Rect((screenWidth - width) / 2f, top, width, height);

            Frame(dialog);

            return dialog;
        }

        /// <summary>A dialog's ground (Ground: in Plain the panel's colour, as always).</summary>
        public void Frame(Rect rect)
        {
            Ground(rect, UWWindowGroundEnum.Dialog);
        }

        // ------------------------------------------------- The grounds

        /// <summary>
        /// A WINDOW'S GROUND in the theme of this pass. A flat theme fills
        /// it in the ground's colour - in Plain the one fill each window always draws, nothing more. A
        /// carved theme (Stone) lays the stone there: the gradient stretched over the window, or the
        /// clouds repeated at one texel per layout unit (anchored at its top-left corner, so they move with
        /// the window and stand still while it grows downward) with their light stretched over them; the
        /// grain over either at one texel per screen pixel; all at the ground colour's opacity (the help
        /// and the game menu stay a little see-through); then the edges, lit on the top and left and in
        /// shadow on the bottom and right - not round the first-run screen, which is the whole screen.
        /// </summary>
        public void Ground(Rect rect, UWWindowGroundEnum ground)
        {
            Ground(rect, ground, 1f);
        }

        /// <summary>The ground at alpha of its own opacity, the carved edges too (the combat log's Background, hand
        /// test 353); nothing at 0.</summary>
        public void Ground(Rect rect, UWWindowGroundEnum ground, float alpha)
        {
            Color colour = _palette.GroundColour(ground);

            if (alpha <= 0f)
                return;

            colour.a *= Mathf.Clamp01(alpha);

            if (!_palette.IsCarved)
            {
                DrawFill(rect, colour);
                return;
            }

            UWGuiTheme.GroundPictures pictures = UWGuiTheme.PicturesOf(_palette);
            Color tint = new Color(1f, 1f, 1f, colour.a);

            if (UWGuiTheme.Ground == UWWindowBackgroundEnum.Clouds)
            {
                float tile = UWThemeGround.CloudTileUnits;
                float across = rect.width / tile;
                float down = rect.height / tile;

                PicturePart(rect, pictures.Clouds, tint, new Rect(0f, -down, across, down));
                PicturePart(rect, pictures.Light, tint, s_fullPicture);
            }
            else
                PicturePart(rect, pictures.Gradient, tint, s_fullPicture);

            float grain = UWThemeGround.GrainSize / _scale;

            PicturePart(rect, pictures.Grain, tint, new Rect(0f, 0f, rect.width / grain, rect.height / grain));

            if (ground != UWWindowGroundEnum.Screen)
                Edges(rect, _palette.Theme.EdgeWidth, false, Mathf.Clamp01(alpha));
        }

        /// <summary>A picture over the rectangle, the part uv of it (greyed with the row).</summary>
        private void PicturePart(Rect rect, Texture texture, Color colour, Rect uv)
        {
            Slot slot = TakeSlot(rect);

            SetFill(slot, false, Color.clear);
            SetPicture(slot, texture, Tint(colour), uv);
            SetLabel(slot, null, default);
        }

        /// <summary>A carved theme's edges round the rectangle, width wide: the light edge on the top and
        /// left, the shadow on the bottom and right - the other way round when sunk (a held button).</summary>
        private void Edges(Rect rect, float width, bool sunk, float alpha = 1f)
        {
            Color light = sunk ? _palette.EdgeShadow : _palette.EdgeLight;
            Color shadow = sunk ? _palette.EdgeLight : _palette.EdgeShadow;

            light.a *= alpha;
            shadow.a *= alpha;
            float edge = Mathf.Min(width, Mathf.Min(rect.width, rect.height) / 2f);

            DrawFill(new Rect(rect.x, rect.y, rect.width, edge), light);
            DrawFill(new Rect(rect.x, rect.y + edge, edge, rect.height - edge), light);
            DrawFill(new Rect(rect.x + edge, rect.yMax - edge, rect.width - edge, edge), shadow);
            DrawFill(new Rect(rect.xMax - edge, rect.y + edge, edge, rect.height - (2f * edge)), shadow);
        }

        /// <summary>The first-run screen's ground: the whole screen in the theme's ground (Plain: the
        /// darkest ground's colour, as the backdrop always was).</summary>
        public void ScreenGround(Rect rect)
        {
            Ground(rect, UWWindowGroundEnum.Screen);
        }

        /// <summary>A dialog's title; in the layout editor's look its title row: the accent colour on the
        /// bar's ground, set in by the window's margin (UWGuiTheme.LayoutEditorTitleSize).</summary>
        public void Title(Rect rect, string text)
        {
            if (IsEditor)
            {
                DrawText(rect, text, MakeLook(UWGuiTheme.LayoutEditorTitleSize, _palette.Accent, TextAnchor.MiddleLeft, UWModernLayoutEditor.WindowPad),
                    true, _palette.Bar);
                return;
            }

            DrawText(rect, text, HeadingLook);
        }

        /// <summary>Done in the dialog's bottom right corner, its right edge where the IMGUI form's
        /// stands, as wide as its text needs.</summary>
        public bool Done(Rect dialog)
        {
            string done = UWText.T("setup.done");
            float width = FitWidth(done, DoneWidth);

            return Action(new Rect(dialog.xMax - DoneRightGap - width, dialog.yMax - DoneFromBottom, width, DoneHeight), done);
        }

        public float Hint(float left, float top, float width, string text)
        {
            Look look = DimLook(_palette.DimText);
            float height = TextHeightAtSize(text, look.Size, width);

            DrawText(new Rect(left, top, width, height), text, look);

            return height;
        }

        /// <summary>A thin line between groups; in a carved theme a groove: the shadow in
        /// the line, the separator's light edge just below it.</summary>
        public void Separator(Rect rect)
        {
            if (!_palette.IsCarved)
            {
                DrawFill(rect, _palette.Separator);
                return;
            }

            DrawFill(rect, _palette.EdgeShadow);
            DrawFill(new Rect(rect.x, rect.yMax, rect.width, rect.height), _palette.Separator);
        }

        public void Picture(Rect rect, Texture texture)
        {
            Slot slot = TakeSlot(rect);

            SetFill(slot, false, Color.clear);
            SetPicture(slot, texture, Tint(Color.white));
            SetLabel(slot, null, default);
        }

        /// <summary>
        /// A scrolled area as IMGUI's scroll view: the wheel over it and the bar on its right (there while
        /// the inside is taller) move it; what is drawn until EndScroll is in content's coordinates and
        /// cut at the view's edges. Returns the new scroll position. It also scrolls to
        /// show the entry the arrow keys put the focus on in it in the last frame (FocusDrawn).
        /// </summary>
        public Vector2 BeginScroll(Rect view, Vector2 scroll, Rect content)
        {
            return BeginScroll(view, scroll, content, true);
        }

        /// <summary>The same; bar false draws no bar (the combat log's window without the pointer on it), its room stays
        /// the caller's.</summary>
        public Vector2 BeginScroll(Rect view, Vector2 scroll, Rect content, bool bar)
        {
            float room = Mathf.Max(0f, content.height - view.height);
            Vector2 clampedScroll = new Vector2(0f, Mathf.Clamp(scroll.y, 0f, room));
            Layer layer = _layers[_layer];
            int ordinal = _scrollCount++;

            if (ordinal == _applyScroll)
            {
                _applyScroll = -1;
                clampedScroll.y = UWKeyNavRules.RevealScroll(clampedScroll.y, view.height, _revealTop, _revealBottom, room);
            }

            bool overView = PointerOn && layer.Clip.Contains(_pointer)
                && new Rect(view.position + layer.ToRoot, view.size).Contains(_pointer);

            if (overView && Mathf.Abs(_wheel) > 0.01f && room > 0f)
            {
                float steps = Mathf.Max(1f, Mathf.Abs(_wheel) / 120f);

                clampedScroll.y = Mathf.Clamp(clampedScroll.y - (Mathf.Sign(_wheel) * steps * WheelStep), 0f, room);
            }

            if (room > 0f && bar)
            {
                Rect track = new Rect(view.xMax - ScrollBarWidth, view.y, ScrollBarWidth, view.height);
                float thumbHeight = Mathf.Max(20f, view.height * view.height / content.height);
                float travel = Mathf.Max(1f, track.height - thumbHeight);
                Rect thumb = new Rect(track.x + 2f, track.y + (clampedScroll.y / room * travel), ScrollBarWidth - 4f, thumbHeight);
                int id = Control(track, out bool over, out bool clicked, out bool holding);

                if (_active == id && _down)
                    _dragOffset = new Vector2(0f, thumb.Contains(PointerHere) ? PointerHere.y - thumb.y : thumbHeight / 2f);

                if (holding)
                {
                    clampedScroll.y = Mathf.Clamp((PointerHere.y - _dragOffset.y - track.y) / travel * room, 0f, room);
                    thumb.y = track.y + (clampedScroll.y / room * travel);
                }

                DrawFill(track, _palette.Background);
                DrawFill(thumb, holding || Hover(id, over) ? _palette.ButtonHover : _palette.Separator);
            }

            BeginClip(view, Vector2.zero, clampedScroll);

            Layer inside = _layers[_layer];

            inside.ScrollLayer = _layer;
            inside.ScrollOrdinal = ordinal;

            return clampedScroll;
        }

        public void EndScroll()
        {
            EndClip();
        }

        /// <summary>A frame moved by the left button held on handle: returns where
        /// its corner now stands, kept within min to max.</summary>
        public Vector2 Drag(Rect handle, Vector2 at, Vector2 min, Vector2 max)
        {
            int id = Control(handle, out bool _, out bool _, out bool holding);

            if (_active == id && _down)
                _dragOffset = PointerHere - at;

            if (!holding || _down)
                return at;

            Vector2 wanted = PointerHere - _dragOffset;

            return new Vector2(Mathf.Clamp(wanted.x, min.x, max.x), Mathf.Clamp(wanted.y, min.y, max.y));
        }

        // ------------------------------------------------- IUWRows: lines

        public void Label(Rect rect, string text)
        {
            DrawText(rect, text, RowLook);
        }

        /// <summary>
        /// A line in one of the looks. The dim looks wrap inside their rectangle; a row's or a
        /// heading's line that is wider than its rectangle WRAPS BELOW ITS FIRST LINE (for example the MT-32 line in
        /// the pseudo-language would otherwise run on under its Open folder button) - the first line stands
        /// where a single one would.
        /// </summary>
        public void Info(Rect rect, string text, UWRowInfoEnum look)
        {
            Look infoLook = InfoLook(look);

            if (infoLook.Wraps || rect.width <= 0f || TextWidthAtSize(text, infoLook.Size) <= rect.width)
            {
                DrawText(rect, text, infoLook);
                return;
            }

            float line = TextHeightAtSize("Ay", infoLook.Size, 10000f);
            float height = TextHeightAtSize(text, infoLook.Size, rect.width);

            infoLook.Anchor = TextAnchor.UpperLeft;
            infoLook.Wraps = true;

            DrawText(new Rect(rect.x, rect.y + ((rect.height - line) / 2f), rect.width, height), text, infoLook);
        }

        private Look InfoLook(UWRowInfoEnum look)
        {
            switch (look)
            {
                case UWRowInfoEnum.Heading: return HeadingLook;
                case UWRowInfoEnum.Dim: return DimLook(_palette.DimText);
                case UWRowInfoEnum.Accent: return SetupDimLook(_palette.Accent);
                case UWRowInfoEnum.Error: return SetupDimLook(_palette.Error);
                default: return RowLook;
            }
        }

        // ------------------------------------------------- IUWRows: buttons and rows

        /// <summary>A button with a face: Hover, ButtonHover under the pointer, the accent with dark text
        /// while held (UWGuiTheme's faced button).</summary>
        public bool Action(Rect rect, string text)
        {
            return Faced(rect, text, _palette.Text);
        }

        private bool Faced(Rect rect, string text, Color textColour)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool holding);
            bool key = Entry(rect, out bool focused);
            bool pressing = holding && over;
            Color ground = pressing ? _palette.Accent : (Hover(id, over) ? _palette.ButtonHover : _palette.Hover);
            Look look = MakeLook(TextSize, pressing ? _palette.Background : textColour, TextAnchor.MiddleCenter);

            DrawText(rect, text, look, true, ground);

            // A carved theme's face is cut from the stone: lit on the top and left, sunk while held.
            if (_palette.IsCarved)
                Edges(rect, 1f, pressing);

            if (focused)
                FocusFrame(rect);

            return clicked || key;
        }

        /// <summary>A list row: lit under the pointer, its text in the accent colour when current.</summary>
        public bool Item(Rect rect, string text, bool current = false)
        {
            return ListRow(rect, text, current ? _palette.Accent : _palette.Text, TextAnchor.MiddleLeft, UWGuiTheme.SetupListPadding);
        }

        public void RowHighlight(Rect rect)
        {
            Color colour = _palette.Accent;

            colour.a *= 0.18f;
            DrawFill(rect, colour);
        }

        public bool ItemTinted(Rect rect, string text, bool current, UWRowInfoEnum look)
        {
            // Dim at half its strength: in the plain dim colour the Mods window's switched-off and other-game mods are hard
            // to tell from the loaded ones at a glance.
            Color dim = _palette.DimText;

            dim.a *= 0.5f;

            Color colour = current ? _palette.Accent
                : look == UWRowInfoEnum.Dim ? dim
                : look == UWRowInfoEnum.Error ? _palette.Error
                : look == UWRowInfoEnum.Accent ? _palette.Accent
                : _palette.Text;

            return ListRow(rect, text, colour, TextAnchor.MiddleLeft, UWGuiTheme.SetupListPadding);
        }

        private bool ListRow(Rect rect, string text, Color textColour, TextAnchor anchor, float padding)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool _);
            bool key = Entry(rect, out bool focused);
            bool hover = Hover(id, over);

            DrawText(rect, text, MakeLook(TextSize, textColour, anchor, padding), hover, _palette.Hover);

            if (focused)
                FocusFrame(rect);

            return clicked || key;
        }

        /// <summary>A switch: its box at the left, its text beside it; the whole rectangle takes the click,
        /// as IMGUI's. Returns the state it now stands at.</summary>
        public bool Toggle(Rect rect, bool value, string text)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool _);
            bool key = Entry(rect, out bool focused);
            bool hover = Hover(id, over);
            float boxTop = rect.y + ((rect.height - ToggleBox) / 2f);
            Rect box = new Rect(rect.x, boxTop, ToggleBox, ToggleBox);

            DrawFill(box, hover ? _palette.ButtonHover : _palette.Separator);
            DrawFill(new Rect(box.x + 1f, box.y + 1f, ToggleBox - 2f, ToggleBox - 2f), _palette.Background);

            if (value)
            {
                Slot check = TakeSlot(new Rect(box.x + 1f, box.y + 1f, ToggleBox - 2f, ToggleBox - 2f));

                SetFill(check, false, Color.clear);
                SetPicture(check, CheckTexture, Tint(_palette.Text));
                SetLabel(check, null, default);
            }

            DrawText(new Rect(rect.x + ToggleTextLeft, rect.y, Mathf.Max(0f, rect.width - ToggleTextLeft), rect.height), text,
                LabelLook(text, rect.width - ToggleTextLeft, rect.height));

            if (focused)
                FocusFrame(rect);

            return clicked || key ? !value : value;
        }

        /// <summary>A switch with its text at size and its box sized to it (SmallToggleBox): the combat log's
        /// filters, smaller than the settings' rows (hand test 352). One line, no wrap.</summary>
        public bool Toggle(Rect rect, bool value, string text, int size)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool _);
            bool key = Entry(rect, out bool focused);
            bool hover = Hover(id, over);
            float boxSize = SmallToggleBox(size);
            Rect box = new Rect(rect.x, Mathf.Round(rect.y + ((rect.height - boxSize) / 2f)), boxSize, boxSize);

            DrawFill(box, hover ? _palette.ButtonHover : _palette.Separator);
            DrawFill(new Rect(box.x + 1f, box.y + 1f, boxSize - 2f, boxSize - 2f), _palette.Background);

            if (value)
            {
                Slot check = TakeSlot(new Rect(box.x + 1f, box.y + 1f, boxSize - 2f, boxSize - 2f));

                SetFill(check, false, Color.clear);
                SetPicture(check, CheckTexture, Tint(_palette.Text));
                SetLabel(check, null, default);
            }

            float textLeft = boxSize + SmallToggleGap;

            DrawText(new Rect(rect.x + textLeft, rect.y, Mathf.Max(0f, rect.width - textLeft), rect.height), text,
                MakeLook(size, _palette.Text, TextAnchor.MiddleLeft));

            if (focused)
                FocusFrame(rect);

            return clicked || key ? !value : value;
        }

        /// <summary>The row's look, or wrapping where a text wider than width was given the height of its lines.</summary>
        private Look LabelLook(string text, float width, float height)
        {
            bool wraps = TextWidthAtSize(text, TextSize) > width && TextHeightAtSize(text, TextSize, width) <= height + 0.5f;

            return wraps ? MakeLook(TextSize, _palette.Text, TextAnchor.MiddleLeft, 0f, true) : RowLook;
        }

        /// <summary>row, or a text's lines over width where it does not fit one.</summary>
        private float LabelHeight(string text, float width, float row)
        {
            return TextWidthAtSize(text, TextSize) > width ? Mathf.Max(row, Mathf.Ceil(TextHeightAtSize(text, TextSize, width))) : row;
        }

        public float ToggleHeight(float width, string text, float row)
        {
            return LabelHeight(text, width - ToggleTextLeft, row);
        }

        public int ChoiceLines(float width, string[] choices, float gap)
        {
            int count = choices.Length;
            float[] texts = new float[count];

            for (int at = 0; at < count; at++)
                texts[at] = TextWidthAtSize(choices[at], TextSize) + gap;

            return UWRowSizing.SegmentLines(width, texts, new float[count], new int[count]);
        }

        /// <summary>
        /// Choices side by side over area - the current one in the accent colour,
        /// the others as list rows or buttons with a face, bit n of enabled off greys choice n - but
        /// SIZED BY THEIR TEXT (UWRowSizing.SegmentWidths): the even shares while every text fits its
        /// share, else each choice its text and padding and the spare shared out. Bit n of textOnly draws
        /// choice n as a plain text in its share (the Graphics window's Custom):
        /// the accent colour while current, the dim text's otherwise; it takes no press and is
        /// no entry of the arrow keys.
        /// </summary>
        public int Choices(Rect area, string[] choices, int current, float gap = 0f, bool faced = false, int enabled = -1,
            int textOnly = 0)
        {
            int count = choices.Length;
            float[] texts = new float[count];
            float[] widths = new float[count];

            for (int at = 0; at < count; at++)
                texts[at] = TextWidthAtSize(choices[at], TextSize) + gap;

            int[] lines = new int[count];

            UWRowSizing.SegmentLines(area.width, texts, widths, lines);

            bool wasEnabled = _enabled;
            float x = area.x;
            int pressed = -1;

            for (int at = 0; at < count; at++)
            {
                if (enabled != -1)
                    _enabled = wasEnabled && (enabled & (1 << at)) != 0;

                if (at > 0 && lines[at] != lines[at - 1])
                    x = area.x;

                Rect rect = new Rect(x, area.y + (lines[at] * area.height), widths[at] - gap, area.height);

                if ((textOnly & (1 << at)) != 0)
                {
                    DrawText(rect, choices[at], MakeLook(TextSize, at == current ? _palette.Accent : _palette.DimText, TextAnchor.MiddleLeft,
                        UWGuiTheme.SetupListPadding));
                    _enabled = wasEnabled;
                    x += widths[at];
                    continue;
                }

                bool rowPressed = at == current
                    ? ListRow(rect, choices[at], _palette.Accent, TextAnchor.MiddleLeft, UWGuiTheme.SetupListPadding)
                    : faced
                        ? Faced(rect, choices[at], _palette.Text)
                        : ListRow(rect, choices[at], _palette.Text, TextAnchor.MiddleLeft, UWGuiTheme.SetupListPadding);

                if (rowPressed)
                    pressed = at;

                _enabled = wasEnabled;
                x += widths[at];
            }

            return pressed;
        }

        public int ChoiceRow(Rect row, in UWChoiceColumns columns, string label, string[] choices, int current, int textOnly = 0)
        {
            DrawText(new Rect(row.x + columns.LabelLeft, row.y, columns.LabelWidth, row.height), label, RowLook);

            return Choices(new Rect(row.x + columns.ChoicesLeft, row.y, row.width - columns.ChoicesLess, row.height),
                choices, current, 0f, false, -1, textOnly);
        }

        /// <summary>A slider row as IMGUI's, the same columns, snapping, arrows, clamp and value.
        /// The slider is an entry of the arrow keys: with the focus on it Left and Right move
        /// the value by the row's step (UWKeyNavRules.SliderKeyValue), returned as a drag or the arrows
        /// return theirs, so the caller writes it, saves it and lets its effect follow the same way.</summary>
        public float Slider(Rect row, in UWSliderColumns columns, string label, float value, float min, float max,
            float step, bool clamp, Func<float, string> format)
        {
            if (label != null)
                DrawText(new Rect(row.x + columns.LabelLeft, row.y, columns.LabelWidth, row.height), label, RowLook);

            float result = SliderBar(new Rect(row.x + columns.SliderLeft, row.y + SliderDrop, row.width - columns.SliderLess, SliderHeight),
                value, min, max, row, out int slide);

            if (step > 0f)
                result = Mathf.Round(result / step) * step;

            if (columns.ArrowsAt > 0f)
            {
                int arrowStep = 0;

                if (Action(new Rect(row.x + row.width - columns.ArrowsAt, row.y, ArrowSize, ArrowSize), "<"))
                    arrowStep = -1;

                if (Action(new Rect(row.x + row.width - (columns.ArrowsAt - ArrowPitch), row.y, ArrowSize, ArrowSize), ">"))
                    arrowStep = 1;

                if (arrowStep != 0)
                    result = arrowStep < 0 ? value - step : value + step;
            }

            // Left or Right on the focused slider: one step from the value it had, on the step's grid,
            // within its ends (a greyed slider takes no key).
            if (slide != 0 && _enabled)
                result = UWKeyNavRules.SliderKeyValue(value, slide, step, min, max);

            if (clamp)
                result = Mathf.Clamp(result, min, max);

            DrawText(new Rect(row.x + row.width - columns.ValueAt, row.y, columns.ValueWidth, row.height), format(result), RowLook);

            return result;
        }

        /// <summary>The slider itself: the groove and the thumb; held, the thumb follows the pointer
        /// (a press on the groove takes the thumb there, as IMGUI's). Returns the value it stands at;
        /// slide: -1 or 1 when Left or Right moves it this frame (an entry of the arrow keys,
        /// framed while it has the focus; row is what a scrolled area shows of it).</summary>
        private float SliderBar(Rect rect, float value, float min, float max, Rect row, out int slide)
        {
            int id = Control(rect, out bool over, out bool _, out bool holding);

            slide = KeyNav.SliderEntry(out bool focused);

            if (focused)
                FocusDrawn(row);

            float range = max - min;
            float travel = Mathf.Max(1f, rect.width - ThumbWidth);
            float newValue = value;

            if (holding && _enabled && Mathf.Abs(range) > 0f)
            {
                float at = Mathf.Clamp01((PointerHere.x - rect.x - (ThumbWidth / 2f)) / travel);

                newValue = min + (at * range);
            }

            float shown = Mathf.Abs(range) > 0f ? Mathf.Clamp01((newValue - min) / range) : 0f;
            float centre = rect.y + GrooveCentre;

            DrawFill(new Rect(rect.x, centre - (GrooveHeight / 2f), rect.width, GrooveHeight), _palette.Separator);
            DrawFill(new Rect(rect.x + (shown * travel), centre - (ThumbHeight / 2f), ThumbWidth, ThumbHeight),
                holding || Hover(id, over) ? _palette.Text : _palette.Thumb);

            if (focused)
                FocusFrame(rect);

            return newValue;
        }

        public int Stepper(Rect row, float labelWidth, float buttonWidth, string label, string value, bool canDown, bool canUp)
        {
            float control = row.width - labelWidth;
            float left = row.x + labelWidth;
            int step = 0;

            DrawText(new Rect(row.x, row.y, labelWidth, row.height), label, RowLook);

            _enabled = canDown;

            if (Action(new Rect(left, row.y, buttonWidth, row.height), "-"))
                step = -1;

            _enabled = canUp;

            if (Action(new Rect(left + control - buttonWidth, row.y, buttonWidth, row.height), "+"))
                step = 1;

            _enabled = true;

            DrawText(new Rect(left + buttonWidth, row.y, control - (2f * buttonWidth), row.height), value, ValueLook);

            return step;
        }

        /// <summary>The label's room in a Rebind row.</summary>
        private float RebindLabelWidth(float width, string key, bool pad)
        {
            return width - (pad ? 220f : 180f) - (FitWidth(key, 160f) - 160f);
        }

        public float RebindHeight(float width, string label, string key, bool pad, float row)
        {
            float gaps = row - 26f;

            return LabelHeight(label, RebindLabelWidth(width, key, pad), 26f) + gaps;
        }

        /// <summary>A rebinding row; the key's button as wide as its text needs
        /// ("Press a key or button..." in the pseudo-language), growing to the
        /// left with its right edge kept, the glyph and the label's room moving along. A right press on
        /// the button sets clear (a binding can be left empty).</summary>
        public bool Rebind(Rect row, string label, string key, Texture2D glyph, bool pad, out bool clear)
        {
            float extra = FitWidth(key, 160f) - 160f;
            float labelWidth = RebindLabelWidth(row.width, key, pad);

            if (!pad)
            {
                float lines = row.height - 2f;

                DrawText(new Rect(row.x + 6f, row.y, labelWidth, lines), label, LabelLook(label, labelWidth, lines));

                Rect keyRect = new Rect(row.x + row.width - 170f - extra, row.y, 160f + extra, 26f);

                clear = RightPressedOn(keyRect);

                return Action(keyRect, key);
            }

            float padLines = row.height - 6f;

            DrawText(new Rect(row.x + 6f, row.y + 4f, labelWidth, padLines), label, LabelLook(label, labelWidth, padLines));

            if (glyph != null)
                Picture(new Rect(row.x + row.width - 206f - extra, row.y, 32f, 32f), glyph);

            Rect button = new Rect(row.x + row.width - 170f - extra, row.y + 3f, 160f + extra, 26f);

            clear = RightPressedOn(button);

            return Action(button, key);
        }

        // ------------------------------------------------- IUWRows: the layout editor's rows

        /// <summary>A segment of the editor's choice rows: the one in force on the accent with dark text
        /// (the layout editor's "on" faces), the others faced buttons. True when
        /// pressed, the one in force too.</summary>
        private bool Segment(Rect rect, string text, bool on)
        {
            if (!on)
                return Faced(rect, text, _palette.Text);

            Control(rect, out bool _, out bool clicked, out bool _);
            DrawText(rect, text, MakeLook(TextSize, _palette.Background, TextAnchor.MiddleCenter), true, _palette.Accent);

            return clicked;
        }

        /// <summary>
        /// Named segments in a row (the editor's Preset row), the chosen one lit: each
        /// as wide as its name and the rest shared out evenly (UWRowSizing.SpreadWidths) - the IMGUI form's
        /// widths while they fit; where they do not, the row runs over instead of squeezing the names (the
        /// window widens beforehand, UWRowSizing.SpreadNeeded). Returns the chosen one, a newly pressed one
        /// if any.
        /// </summary>
        public int Segments(Rect rect, int chosen, string[] names)
        {
            float[] texts = new float[names.Length];
            float[] widths = new float[names.Length];

            for (int at = 0; at < names.Length; at++)
                texts[at] = TextWidthAtSize(names[at], TextSize);

            UWRowSizing.SpreadWidths(rect.width, texts, widths);

            float x = rect.x;
            int newChosen = chosen;

            for (int at = 0; at < names.Length; at++)
            {
                if (Segment(new Rect(x, rect.y, widths[at], rect.height), names[at], at == chosen) && at != chosen)
                    newChosen = at;

                x += widths[at];
            }

            return newChosen;
        }

        /// <summary>Segments sharing the rectangle (as IMGUI's GUI.Toolbar: the editor's
        /// choice rows), the current one lit - SIZED BY THEIR TEXT as the setup windows' choices
        /// (UWRowSizing.SegmentWidths: the even shares while every name fits its share). Returns the one
        /// chosen now, the current one when none was pressed.</summary>
        public int Toolbar(Rect rect, int current, string[] choices)
        {
            int count = choices.Length;
            float[] texts = new float[count];
            float[] widths = new float[count];

            for (int at = 0; at < count; at++)
                texts[at] = TextWidthAtSize(choices[at], TextSize);

            UWRowSizing.SegmentWidths(rect.width, texts, widths);

            float x = rect.x;
            int chosen = current;

            for (int at = 0; at < count; at++)
            {
                if (Segment(new Rect(x, rect.y, widths[at], rect.height), choices[at], at == current))
                    chosen = at;

                x += widths[at];
            }

            return chosen;
        }

        /// <summary>
        /// Choices shown as samples (each choice a sample of
        /// itself): each picture in a frame, the chosen one framed 2 wide in the accent colour, the others
        /// 1 wide in the separator's; all at a third of their strength while enabled is off. A click on another one than the chosen one, enabled, returns it; else -1.
        /// </summary>
        public int Samples(float x, float y, float each, float height, Texture2D[] pictures, int chosen, bool enabled)
        {
            const float Gap = 3f;
            Color shade = enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            int pressed = -1;

            for (int at = 0; at < pictures.Length; at++)
            {
                Rect cell = new Rect(x + (at * each) + Gap, y + 2f, each - (2f * Gap), height - 4f);
                bool isChosen = at == chosen;
                float frameWidth = isChosen ? 2f : 1f;
                Slot frame = TakeSlot(cell);

                SetFill(frame, true, (isChosen && enabled ? _palette.Accent : _palette.Separator) * shade);
                SetPicture(frame, null, Color.white);
                SetLabel(frame, null, default);

                if (pictures[at] != null)
                {
                    Slot picture = TakeSlot(new Rect(cell.x + frameWidth, cell.y + frameWidth, cell.width - (2f * frameWidth), cell.height - (2f * frameWidth)));

                    SetFill(picture, false, Color.clear);
                    SetPicture(picture, pictures[at], shade);
                    SetLabel(picture, null, default);
                }

                Control(cell, out bool _, out bool clicked, out bool _);

                if (clicked && enabled && !isChosen)
                    pressed = at;
            }

            return pressed;
        }

        /// <summary>Starts a window's inside (the layout editor's window and its save question; IMGUI's
        /// GUI.Window): what is drawn until EndWindow is in the window's own coordinates,
        /// its top-left corner at 0,0, and cut at its edges. The window's ground is the caller's (Frame).</summary>
        public void BeginWindow(Rect window)
        {
            BeginClip(window, Vector2.zero, Vector2.zero);
        }

        public void EndWindow()
        {
            EndClip();
        }

        // ------------------------------------------------- IUWRows: the bar and the first-run screen

        /// <summary>The setup bar's ground (Ground: in Plain the bar's colour, as always).</summary>
        public void Bar(Rect rect)
        {
            Ground(rect, UWWindowGroundEnum.Bar);
        }

        /// <summary>An item of the bar, lit while its window is open and under the pointer.</summary>
        public bool BarItem(Rect rect, string text, bool open)
        {
            if (open)
                DrawFill(rect, _palette.Hover);

            return ListRow(rect, text, _palette.Text, TextAnchor.MiddleCenter, 0f);
        }

        private const float BarPictureWidth = 18f;

        private const float BarPictureHeight = 13f;

        private const float BarPictureGap = 6f;

        private const float BarChoicePadding = 10f;

        /// <summary>
        /// THE SCHEME SWITCH'S HALVES: a small picture drawn of plain
        /// rectangles and the scheme's name, the chosen one lit as an open window's item and in the accent colour. The
        /// whole half takes the click and is an entry of the keyboard's and the pad's navigation.
        /// </summary>
        public bool BarChoice(Rect rect, string text, bool chosen, UWBarPictureEnum picture)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool _);
            bool key = Entry(rect, out bool focused);
            bool hover = Hover(id, over);

            if (chosen || hover)
                DrawFill(rect, _palette.Hover);

            Color ink = chosen ? _palette.Accent : _palette.Text;
            Rect pictureRect = new Rect(Mathf.Round(rect.x + BarChoicePadding), Mathf.Round(rect.y + ((rect.height - BarPictureHeight) / 2f)),
                BarPictureWidth, BarPictureHeight);

            BarPicture(pictureRect, picture, ink);

            float textLeft = pictureRect.xMax + BarPictureGap;

            DrawText(new Rect(textLeft, rect.y, Mathf.Max(0f, rect.xMax - BarChoicePadding - textLeft), rect.height), text,
                MakeLook(TextSize, ink, TextAnchor.MiddleLeft));

            if (focused)
                FocusFrame(rect);

            return clicked || key;
        }

        public float BarChoiceWidth(string text)
        {
            return (2f * BarChoicePadding) + BarPictureWidth + BarPictureGap + Mathf.Ceil(TextWidthAtSize(text, TextSize)) + 2f;
        }

        /// <summary>The pictures: the classic screen a thick frame in the ink with the small view upper left (as the
        /// original's 3D window sits), the modern one the whole picture in the ground with an L in the ink at each corner
        /// and a small crosshair.</summary>
        private void BarPicture(Rect rect, UWBarPictureEnum picture, Color ink)
        {
            float x = rect.x;
            float y = rect.y;
            float w = rect.width;
            float h = rect.height;

            if (picture == UWBarPictureEnum.ClassicScreen)
            {
                DrawFill(rect, ink);
                DrawFill(new Rect(x + 3f, y + 2f, w - 8f, h - 6f), _palette.Background);

                return;
            }

            DrawFill(rect, _palette.Background);

            const float Arm = 4f;

            DrawFill(new Rect(x, y, Arm, 1f), ink);
            DrawFill(new Rect(x, y, 1f, Arm), ink);
            DrawFill(new Rect(x + w - Arm, y, Arm, 1f), ink);
            DrawFill(new Rect(x + w - 1f, y, 1f, Arm), ink);
            DrawFill(new Rect(x, y + h - 1f, Arm, 1f), ink);
            DrawFill(new Rect(x, y + h - Arm, 1f, Arm), ink);
            DrawFill(new Rect(x + w - Arm, y + h - 1f, Arm, 1f), ink);
            DrawFill(new Rect(x + w - 1f, y + h - Arm, 1f, Arm), ink);
            DrawFill(new Rect(x + Mathf.Floor(w / 2f), y + Mathf.Floor(h / 2f) - 1f, 1f, 3f), ink);
            DrawFill(new Rect(x + Mathf.Floor(w / 2f) - 1f, y + Mathf.Floor(h / 2f), 3f, 1f), ink);
        }

        public void Backdrop(Rect rect)
        {
            DrawFill(rect, _palette.Background);
        }

        public void BigTitle(Rect rect, string text)
        {
            DrawText(rect, text, MakeLook(UWGuiTheme.SetupBigTitleSize, _palette.Accent, TextAnchor.MiddleCenter));
        }

        // ------------------------------------------------- IUWRows: typing

        /// <summary>The text field that has the keyboard (its name), null for none.</summary>
        private string _focusField;

        private readonly UWTextLine _line = new UWTextLine();

        private readonly UWTextEntry _entry;

        /// <summary>The text the focused field gave back last; another one from its owner starts the
        /// line anew (as IMGUI's field takes a changed text).</summary>
        private string _lastGiven;

        private float _focusedAt;

        private bool _enter;

        private bool _escape;

        private bool _fieldDrawn;

        private bool _fieldHit;

        /// <summary>The kit drawer whose text field has the keyboard.</summary>
        private static UWKitRows s_typing;

        /// <summary>Text is typed into a field of the kit: the game's keys stay silent
        /// (UWInputLayers.HoldsLetters), the arrows move the cursor, not the focus.</summary>
        public static bool IsTyping => s_typing != null;

        private void OnCharacter(char character)
        {
            if (_focusField != null)
                _line.Insert(character);
        }

        /// <summary>The keys of the field with the keyboard, once a frame before drawing (the text events
        /// arrive by themselves, OnCharacter).</summary>
        private void ReadTyping()
        {
            _enter = false;
            _escape = false;
            _escapedField = null;

            if (_focusField == null)
                return;

            Keyboard keyboard = Input.Keyboard;

            if (UWTextEntry.BackspacePressed)
                _line.Backspace();

            if (keyboard != null)
            {
                if (keyboard.deleteKey.wasPressedThisFrame)
                    _line.Delete();

                if (keyboard.leftArrowKey.wasPressedThisFrame)
                    _line.Left();

                if (keyboard.rightArrowKey.wasPressedThisFrame)
                    _line.Right();

                if (keyboard.homeKey.wasPressedThisFrame)
                    _line.Home();

                if (keyboard.endKey.wasPressedThisFrame)
                    _line.End();

                Paste(keyboard);
            }

            // Where no text events come (Linux), the keys themselves - after Backspace (UWTextEntry).
            _entry.ReadKeys();

            _enter = UWTextEntry.EnterPressed;
            _escape = _scene.InputLayers.Takes(UWInputLayer.KitText);

            // Escape lets go of the field (its owner reads it this frame through EscapeIn).
            if (_escape)
            {
                _escapedField = _focusField;
                LetGoOfField();
            }
        }

        private void TakeField(string name, string text, int maxLength)
        {
            _focusField = name;
            _line.AnyText = TypesAnyText;
            _line.Set(text, maxLength);
            _lastGiven = _line.Text;
            _focusedAt = Time.unscaledTime;
            _entry.Begin();
            s_typing = this;
        }

        private void LetGoOfField()
        {
            _focusField = null;
            _entry.End();

            if (s_typing == this)
                s_typing = null;
        }

        /// <summary>The field Escape let go of this frame, for EscapeIn.</summary>
        private string _escapedField;

        /// <summary>
        /// A line to type in: a press on it gives it the keyboard, a press
        /// beside it or Escape takes it away; while it has it the characters typed go in at the cursor (one
        /// filter, at most maxLength when above 0), Backspace and Delete take one away, the arrows, Home
        /// and End move the cursor, which blinks at the message log's rate. Returns its text.
        /// </summary>
        public string TextField(Rect rect, string name, string text, int maxLength = 0)
        {
            int id = Control(rect, out bool over, out bool _, out bool _);

            if (_enabled && _down && over && _active == id)
            {
                _fieldHit = true;

                if (_focusField != name)
                    TakeField(name, text, maxLength);
            }

            bool focused = _focusField == name;

            if (focused)
            {
                _fieldDrawn = true;

                if (text != _lastGiven)
                    _line.Set(text, maxLength);
            }

            string shownText = focused ? _line.Text : (text ?? string.Empty);
            float padding = UWGuiTheme.SetupFieldPadding;
            float inner = Mathf.Max(0f, rect.width - (2f * padding));
            float caretX = focused ? TextWidthAtSize(shownText.Substring(0, _line.Caret), TextSize) : 0f;
            float textWidth = TextWidthAtSize(shownText, TextSize);
            float scroll = focused ? Mathf.Max(0f, caretX + 2f - inner) : 0f;

            DrawFill(rect, _palette.Background);
            Rect view = new Rect(rect.x + padding, rect.y, inner, rect.height);

            BeginClip(view, view.position, new Vector2(scroll, 0f));
            DrawText(new Rect(rect.x + padding, rect.y, Mathf.Max(inner, textWidth + 4f), rect.height), shownText, RowLook);

            bool blinkOn = ((Time.unscaledTime - _focusedAt) % (2f * UWMessageLogModel.CursorBlinkSeconds)) < UWMessageLogModel.CursorBlinkSeconds;

            if (focused && blinkOn)
                DrawFill(new Rect(rect.x + padding + caretX, rect.y + 4f, 1.5f, rect.height - 8f), _palette.Text);

            EndClip();

            if (focused)
                _lastGiven = shownText;

            return shownText;
        }

        /// <summary>Gives the text field named name the keyboard before it is drawn, its text text and
        /// the cursor at its end (IMGUI's GUI.FocusControl: the save name, typed at once).</summary>
        public void FocusField(string name, string text, int maxLength = 0)
        {
            if (_drawing && _focusField != name)
                TakeField(name, text ?? string.Empty, maxLength);
        }

        /// <summary>The text field named name has the keyboard.</summary>
        public bool FieldHasKeys(string name)
        {
            return _focusField == name;
        }

        public bool EnterIn(string name)
        {
            if (!_enter || _focusField != name)
                return false;

            _enter = false;

            return true;
        }

        public bool EscapeIn(string name)
        {
            if (!_escape || _escapedField != name)
                return false;

            _escape = false;
            _escapedField = null;

            return true;
        }

        // ------------------------------------------------- The switch's check

        private static Texture2D s_check;

        /// <summary>A check mark for the switch's box, white on clear, tinted when drawn (made once).</summary>
        private static Texture2D CheckTexture
        {
            get
            {
                if (s_check != null)
                    return s_check;

                const int Size = 24;

                s_check = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "UWKitRows check", filterMode = FilterMode.Bilinear };

                Vector2 a = new Vector2(5f, 12f);
                Vector2 b = new Vector2(10f, 6.5f);
                Vector2 c = new Vector2(19f, 18f);

                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        Vector2 at = new Vector2(x + 0.5f, y + 0.5f);
                        float distance = Mathf.Min(Distance(at, a, b), Distance(at, b, c));
                        float alpha = Mathf.Clamp01(2.4f - distance);

                        s_check.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }

                s_check.Apply();

                return s_check;
            }
        }

        private static float Distance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 line = b - a;
            float at = Mathf.Clamp01(Vector2.Dot(point - a, line) / line.sqrMagnitude);

            return Vector2.Distance(point, a + (line * at));
        }

        // ------------------------------------------------- The folder path's typing

        /// <summary>
        /// THE TEXT FIELDS OF THIS DRAWER TAKE ANY TEXT: every character that is
        /// no control code, not only ASCII (UWTextLine.AnyText) - the setup bar's one field is the folder
        /// path, and a path may hold "C:\Users\Jürgen". A drawer whose fields
        /// feed the original's font (a save name) keeps the one filter (off, the default).
        /// </summary>
        public bool TypesAnyText { get; set; }

        /// <summary>
        /// PASTING into the field with the keyboard: Ctrl+V or Shift+Insert puts
        /// the clipboard's text in at the cursor, through the line's filter and limit - the folder path is
        /// "typed or pasted". Ctrl combinations are no text (UWTypedKeys), so the
        /// V itself does not go in.
        /// </summary>
        private void Paste(Keyboard keyboard)
        {
            bool paste = (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame)
                || (keyboard.shiftKey.isPressed && keyboard.insertKey.wasPressedThisFrame);

            if (paste)
                _line.InsertText(GUIUtility.systemCopyBuffer);
        }

        // ================================================= The help's pieces
        //
        // THE HELP WINDOW ON THE KIT (UWHelpWindow and its seven tabs, laid out by UWHelpKitFlow): what the
        // setup rows do not need - texts of the help's own family (UWGuiTheme.Help: rich text, bold, sizes
        // 13 to 28), buttons with the help's faces (the tabs, the fold-outs, the manual's arrows), a PRESS
        // for the spell rows and the manual's pages (the press, not the release, there), the wheel
        // over a piece, a clip that keeps the callers' coordinates (the help behind the sliding classic
        // frame), the canvas fading with the help's slide, the pointer taken away under the setup bar, and
        // the notes' MULTI-LINE TEXT AREA on UWTextEntry and UWTypedKeys. A region of its own, so the
        // rows above stay as they are.

        /// <summary>How a help text is drawn: UWGuiTheme.Help's sizes and colours as values.</summary>
        public struct HelpLook
        {
            public int Size;

            public Color Colour;

            public TextAnchor Anchor;

            /// <summary>Breaks lines at the piece's width (IMGUI's wordWrap).</summary>
            public bool Wraps;

            public bool Bold;

            /// <summary>The tags of the help's texts (bold, italics, the accent colour) are read, as IMGUI's
            /// richText styles did; the notes' text is shown as typed.</summary>
            public bool Rich;
        }

        private readonly Dictionary<(string, int, bool, bool), float> _helpWidths = new Dictionary<(string, int, bool, bool), float>();

        private readonly Dictionary<(string, int, bool, bool, int), float> _helpHeights = new Dictionary<(string, int, bool, bool, int), float>();

        /// <summary>The scale and the language the help's measures were taken at.</summary>
        private float _helpScale = -1f;

        private int _helpLanguage = -1;

        /// <summary>The live values (experience, the vitals) make new texts all the time: the measures
        /// start afresh beyond this many.</summary>
        private const int HelpMeasuresKept = 4096;

        private CanvasGroup _group;

        /// <summary>The whole canvas at this opacity (the help fades with its slide, as IMGUI's GUI.color
        /// did); call after Begin.</summary>
        public void SetAlpha(float alpha)
        {
            if (_canvas == null)
                return;

            if (_group == null)
            {
                _group = _canvas.gameObject.AddComponent<CanvasGroup>();
                _group.interactable = false;
                _group.blocksRaycasts = false;
            }

            if (_group.alpha != alpha)
                _group.alpha = alpha;
        }

        /// <summary>Starts a clip at view: what is drawn until EndClipArea is cut at its edges, in the
        /// same coordinates as outside it.</summary>
        public void BeginClipArea(Rect view)
        {
            BeginClip(view, view.position, Vector2.zero);
        }

        public void EndClipArea()
        {
            EndClip();
        }

        /// <summary>A plain colour over the rectangle.</summary>
        public void Fill(Rect rect, Color colour)
        {
            DrawFill(rect, colour);
        }

        /// <summary>The room a scrolled area's bar takes on its right (BeginScroll).</summary>
        public const float ScrollBarRoom = ScrollBarWidth;

        /// <summary>A key this frame, its press and then its repeat while it stays held (the reading
        /// mode's page keys; the text area's keys go the same way).</summary>
        public bool KeyWithRepeat(Key key)
        {
            Keyboard keyboard = Input.Keyboard;

            return keyboard != null && AreaKey(keyboard, key);
        }

        private void CheckHelpMeasures()
        {
            if (_helpScale != _scale || _helpLanguage != UWText.LanguageVersion
                || _helpWidths.Count > HelpMeasuresKept || _helpHeights.Count > HelpMeasuresKept)
            {
                _helpScale = _scale;
                _helpLanguage = UWText.LanguageVersion;
                _helpWidths.Clear();
                _helpHeights.Clear();
            }
        }

        private TextGenerationSettings HelpSettings(in HelpLook look, float wrapWidth)
        {
            TextGenerationSettings settings = Settings(look.Size, wrapWidth);

            settings.fontStyle = look.Bold ? FontStyle.Bold : FontStyle.Normal;
            settings.richText = look.Rich;

            return settings;
        }

        /// <summary>A help text's width on one line, in layout units.</summary>
        public float HelpTextWidth(string text, in HelpLook look)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;

            CheckHelpMeasures();

            var key = (text, look.Size, look.Bold, look.Rich);

            if (_helpWidths.TryGetValue(key, out float width))
                return width;

            width = _generator.GetPreferredWidth(text, HelpSettings(look, 0f)) / _scale;
            _helpWidths[key] = width;

            return width;
        }

        /// <summary>A help text's height, wrapped at width when its look wraps, in layout units - what
        /// IMGUI's CalcHeight gave GUILayout.</summary>
        public float HelpTextHeight(string text, in HelpLook look, float width)
        {
            string measuredText = string.IsNullOrEmpty(text) ? " " : text;

            CheckHelpMeasures();

            int wrapWidth = look.Wraps ? Mathf.RoundToInt(width) : 0;
            var key = (measuredText, look.Size, look.Bold, look.Rich, wrapWidth);

            if (_helpHeights.TryGetValue(key, out float height))
                return height;

            height = _generator.GetPreferredHeight(measuredText, HelpSettings(look, look.Wraps ? Mathf.Max(1f, width) : 0f)) / _scale;
            _helpHeights[key] = height;

            return height;
        }

        /// <summary>A help text over the rectangle.</summary>
        public void HelpText(Rect rect, string text, in HelpLook look)
        {
            Slot slot = TakeSlot(rect);

            SetFill(slot, false, Color.clear);
            SetPicture(slot, null, Color.white);
            SetHelpLabel(slot, text, look);
        }

        /// <summary>The help's text settings on top of SetLabel's: the tags and the bold face, set on
        /// every help piece, since the pool hands a piece to whatever is drawn next.</summary>
        private void SetHelpLabel(Slot slot, string text, in HelpLook look)
        {
            Look labelLook = MakeLook(look.Size, look.Colour, look.Anchor, 0f, look.Wraps);

            labelLook.Rich = look.Rich;
            labelLook.Bold = look.Bold;
            SetLabel(slot, text, labelLook);
        }

        /// <summary>A button of the help on a face of its own, lighter under the pointer with its text in
        /// hoverText (the tabs, the fold-outs, the manual's arrows - IMGUI's Tab style and its copies);
        /// it counts on the release over it, as IMGUI's button does.</summary>
        public bool HelpButton(Rect rect, string text, in HelpLook look, Color ground, Color hoverGround, Color hoverText)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool holding);
            bool lit = Hover(id, over) || (holding && over);
            Slot slot = TakeSlot(rect);
            HelpLook shownLook = look;

            if (lit)
                shownLook.Colour = hoverText;

            SetFill(slot, true, Tint(lit ? hoverGround : ground));
            SetPicture(slot, null, Color.white);
            SetHelpLabel(slot, text, shownLook);

            return clicked;
        }

        /// <summary>
        /// A BUTTON OF THE MODERN GAME MENU: a
        /// help button (its ground, lighter under the pointer and while held, its text in hoverText then)
        /// that is also an entry of the arrow keys' navigation (the gold frame, Enter or Space presses it),
        /// with an optional picture before its text, the two centred together
        /// (the right mouse button's glyph). True on the release over it or a key.
        /// </summary>
        public bool MenuButton(Rect rect, string text, Texture2D picture, in HelpLook look, Color ground, Color hoverGround,
            Color hoverText)
        {
            int id = Control(rect, out bool over, out bool clicked, out bool holding);
            bool key = Entry(rect, out bool focused);
            bool lit = Hover(id, over) || (holding && over);
            HelpLook shownLook = look;
            Slot slot = TakeSlot(rect);

            if (lit)
                shownLook.Colour = hoverText;

            SetFill(slot, true, Tint(lit ? hoverGround : ground));
            SetPicture(slot, null, Color.white);

            if (picture == null)
                SetHelpLabel(slot, text, shownLook);
            else
            {
                SetHelpLabel(slot, null, shownLook);

                // The picture at its own size (shrunk to the button's height), the text right after it.
                float pictureHeight = Mathf.Min(picture.height, rect.height);
                float pictureWidth = picture.width * pictureHeight / Mathf.Max(1, picture.height);
                float textWidth = HelpTextWidth(text, shownLook);
                float left = rect.center.x - ((pictureWidth + textWidth) / 2f);

                Picture(new Rect(left, rect.center.y - (pictureHeight / 2f), pictureWidth, pictureHeight), picture);

                shownLook.Anchor = TextAnchor.MiddleLeft;
                HelpText(new Rect(left + pictureWidth, rect.y, textWidth + 2f, rect.height), text, shownLook);
            }

            // A carved theme's button is cut from the stone, as the setup windows' (Faced).
            if (_palette.IsCarved)
                Edges(rect, 1f, holding && over);

            if (focused)
                FocusFrame(rect);

            return clicked || key;
        }

        /// <summary>A press of the left button on the piece this frame (the spell rows, the manual's
        /// page, the reading mode's pages): IMGUI's MouseDown there, not the
        /// release; the first piece under the pointer takes it.</summary>
        public bool PressedIn(Rect rect)
        {
            int id = Control(rect, out bool over, out bool _, out bool _);

            return _enabled && _down && over && _active == id;
        }

        /// <summary>The wheel over the piece this frame (positive up, as the Input System gives it), 0
        /// elsewhere or greyed; taken, so nothing drawn after it turns with it.</summary>
        public float WheelIn(Rect rect)
        {
            Layer layer = _layers[_layer];
            bool over = PointerOn && layer.Clip.Contains(_pointer)
                && new Rect(rect.position + layer.ToRoot, rect.size).Contains(_pointer);

            if (!_enabled || !over || Mathf.Abs(_wheel) < 0.01f)
                return 0f;

            float wheel = _wheel;

            _wheel = 0f;

            return wheel;
        }

        // ------------------------------------------------- The help: the notes' text area

        /// <summary>A held key of the text area steps again after this (seconds), then every
        /// AreaRepeatEvery - the system's key repeat that IMGUI's TextArea had.</summary>
        private const float AreaRepeatDelay = 0.4f;

        private const float AreaRepeatEvery = 0.05f;

        private readonly UWTextArea _area = new UWTextArea();

        private UWTextEntry _areaEntry;

        /// <summary>The text area that has the keyboard (its name), null for none.</summary>
        private string _areaFocus;

        /// <summary>The text the focused area gave back last; another one from its owner (a save loaded)
        /// starts the area anew.</summary>
        private string _areaLastGiven;

        private float _areaFocusedAt;

        private bool _areaTab;

        /// <summary>The area with the keyboard was drawn this frame; one that was not lets go (End).</summary>
        private bool _areaDrawn;

        /// <summary>The cursor moved or the text changed: the area scrolls to keep the cursor in view.</summary>
        private bool _areaCaretMoved;

        /// <summary>The held key of the area and the reading mode (a Key, None for none) and when it
        /// repeats (UWRepeat): the next repeat AreaRepeatEvery after
        /// the last one's due time, now where that is already past - so one more follows at once.</summary>
        private readonly UWRepeat _areaRepeat = new UWRepeat(AreaRepeatDelay, AreaRepeatEvery, UWRepeat.RuleEnum.AccumulateOrCatchUp);

        private readonly TextGenerator _areaGenerator = new TextGenerator();

        /// <summary>What the area's generator was last filled with.</summary>
        private string _areaGenerated;

        private float _areaGeneratedWidth = -1f;

        private float _areaGeneratedScale = -1f;

        /// <summary>A text area has the keyboard.</summary>
        public bool AreaHasKeys => _areaFocus != null;

        private void OnAreaCharacter(char character)
        {
            if (_areaFocus != null && _area.Insert(character))
                _areaCaretMoved = true;
        }

        private void TakeArea(string name, string text)
        {
            if (_areaEntry == null)
                _areaEntry = new UWTextEntry(_scene.Input, OnAreaCharacter, UWTextArea.IsTypeable);

            _areaFocus = name;
            _area.Set(text);
            _areaLastGiven = _area.Text;
            _areaFocusedAt = Time.unscaledTime;
            _areaRepeat.Reset();
            _areaEntry.Begin();
            s_typing = this;
        }

        /// <summary>The text area lets go of the keyboard (the help closes, another tab, the reading mode).</summary>
        public void LetGoOfArea()
        {
            if (_areaFocus == null)
                return;

            _areaFocus = null;

            if (_areaEntry != null)
                _areaEntry.End();

            if (s_typing == this && _focusField == null)
                s_typing = null;
        }

        /// <summary>Tab went down in the text area named name this frame (without Alt or Shift): the area
        /// typed no tab and let go; true once (the help's notes close the help with it).</summary>
        public bool TabIn(string name)
        {
            if (!_areaTab || name == null)
                return false;

            _areaTab = false;

            return true;
        }

        /// <summary>A key of the area this frame: its press, then its repeat while it stays held.</summary>
        private bool AreaKey(Keyboard keyboard, Key key)
        {
            UnityEngine.InputSystem.Controls.KeyControl keyControl = keyboard[key];

            return _areaRepeat.Tick((int)key, keyControl.wasPressedThisFrame, keyControl.isPressed, Time.unscaledTime);
        }

        /// <summary>The keys that edit, once a frame before the text is laid out: the characters arrive by
        /// themselves (OnAreaCharacter) or from the keys where no text events come (UWTypedKeys); returns
        /// the vertical step asked for (-1 up, 1 down) and whether Home or End went down.</summary>
        private void ReadAreaKeys(out int vertical, out bool home, out bool end)
        {
            vertical = 0;
            home = false;
            end = false;

            Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return;

            // Tab closes the help while typing too - the game's keys are silent then; with Alt it is the
            // switch to another program and is left alone, with Shift as well (UWHelpNotesTab).
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                if (!keyboard.altKey.isPressed && !keyboard.shiftKey.isPressed)
                {
                    _areaTab = true;
                    LetGoOfArea();
                }

                return;
            }

            // Escape lets go of the area, as of the kit's line (TextField).
            if (_scene.InputLayers.Takes(UWInputLayer.KitText))
            {
                LetGoOfArea();
                return;
            }

            bool changed = false;

            if (AreaKey(keyboard, Key.Backspace))
                changed |= _area.Backspace();

            if (AreaKey(keyboard, Key.Delete))
                changed |= _area.Delete();

            if (AreaKey(keyboard, Key.Enter) || AreaKey(keyboard, Key.NumpadEnter))
            {
                _area.NewLine();
                changed = true;
            }

            if (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame)
                changed |= _area.Paste(GUIUtility.systemCopyBuffer) > 0;

            if (AreaKey(keyboard, Key.LeftArrow))
            {
                _area.Left();
                changed = true;
            }

            if (AreaKey(keyboard, Key.RightArrow))
            {
                _area.Right();
                changed = true;
            }

            if (AreaKey(keyboard, Key.UpArrow))
                vertical = -1;

            if (AreaKey(keyboard, Key.DownArrow))
                vertical = 1;

            home = keyboard.homeKey.wasPressedThisFrame;
            end = keyboard.endKey.wasPressedThisFrame;

            // Where no text events come (Linux), the keys themselves - after Backspace (UWTextEntry).
            _areaEntry.ReadKeys();

            if (changed || vertical != 0 || home || end)
                _areaCaretMoved = true;
        }

        /// <summary>The area's text laid out at width (layout units) in the generator, again only when
        /// the text, the width or the scale changed.</summary>
        private void GenerateArea(string text, in HelpLook look, float width)
        {
            if (text == _areaGenerated && width == _areaGeneratedWidth && _scale == _areaGeneratedScale)
                return;

            TextGenerationSettings settings = HelpSettings(look, Mathf.Max(1f, width));

            settings.textAnchor = TextAnchor.UpperLeft;
            settings.pivot = new Vector2(0f, 1f);
            _areaGenerator.Populate(string.IsNullOrEmpty(text) ? " " : text, settings);
            _areaGenerated = text;
            _areaGeneratedWidth = width;
            _areaGeneratedScale = _scale;
        }

        /// <summary>The generated line the place at stands on.</summary>
        private int AreaLineOf(int at)
        {
            IList<UILineInfo> lines = _areaGenerator.lines;
            int line = 0;

            for (int lineIndex = 1; lineIndex < lines.Count; lineIndex++)
            {
                if (lines[lineIndex].startCharIdx > at)
                    break;

                line = lineIndex;
            }

            return line;
        }

        /// <summary>The first and the last place of a generated line: the last before the next line's
        /// first character (its line break or the space it wrapped at), the text's end on the last line.</summary>
        private void AreaLineSpan(int line, int length, out int first, out int last)
        {
            IList<UILineInfo> lines = _areaGenerator.lines;

            first = Mathf.Clamp(lines[line].startCharIdx, 0, length);
            last = line + 1 < lines.Count ? Mathf.Clamp(lines[line + 1].startCharIdx - 1, first, length) : length;
        }

        /// <summary>The cursor's x on its line, in layout units from the text's left edge.</summary>
        private float AreaX(int at)
        {
            IList<UICharInfo> chars = _areaGenerator.characters;

            if (chars.Count == 0)
                return 0f;

            return chars[Mathf.Clamp(at, 0, chars.Count - 1)].cursorPos.x / _scale;
        }

        /// <summary>The generated text's height: down to its last line's foot, in layout units.</summary>
        private float AreaTextHeight()
        {
            int lines = _areaGenerator.lines.Count;

            if (lines == 0)
                return 0f;

            AreaLineBox(lines - 1, out float top, out float height);

            return top + height;
        }

        /// <summary>A line's top below the first line's and its height, in layout units.</summary>
        private void AreaLineBox(int line, out float top, out float height)
        {
            IList<UILineInfo> lines = _areaGenerator.lines;

            if (lines.Count == 0)
            {
                top = 0f;
                height = 0f;
                return;
            }

            top = (lines[0].topY - lines[line].topY) / _scale;
            height = lines[line].height / _scale;
        }

        /// <summary>The place on a line nearest to x (layout units).</summary>
        private int AreaNearest(int line, float x, int length)
        {
            AreaLineSpan(line, length, out int first, out int last);

            int best = first;
            float bestDistance = float.MaxValue;

            for (int at = first; at <= last; at++)
            {
                float distance = Mathf.Abs(AreaX(at) - x);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = at;
                }
            }

            return best;
        }

        /// <summary>
        /// A TEXT AREA OF SEVERAL LINES (the help's notes; IMGUI's TextArea in a scroll view until 8b.3):
        /// on a dark ground over view, the text wrapped at its width with padding round it, scrolled by
        /// the wheel and the bar on its right as BeginScroll. A press on it gives it the keyboard and puts
        /// the cursor where it pressed; a press beside it, Escape or Tab takes it away (TabIn tells the
        /// owner). While it has the keyboard the characters typed go in at the cursor (UWTextArea's filter,
        /// accents and umlauts too), Enter breaks the line, Backspace and Delete take one away, the arrows
        /// move the cursor - up and down by the wrapped lines -, Home and End to its line's start and end,
        /// Ctrl+V pastes; the held keys repeat; the cursor blinks at the message log's rate and stays in
        /// view. Returns its text; scroll is the scroll position, kept by the owner.
        /// </summary>
        public string TextArea(Rect view, string name, string text, in HelpLook look, float padding, ref Vector2 scroll)
        {
            return DrawArea(ref view, name, text, look, padding, ref scroll, false);
        }

        /// <summary>A text area as tall as its text, at least as view, for one that stands in a scrolled list: it has no bar of
        /// its own, the wheel stays the list's, and the list scrolls to keep the cursor in view. Returns its text; height is the
        /// height it took.</summary>
        public string GrowingTextArea(Rect view, string name, string text, in HelpLook look, float padding, out float height)
        {
            Vector2 scroll = Vector2.zero;
            string typed = DrawArea(ref view, name, text, look, padding, ref scroll, true);

            height = view.height;

            return typed;
        }

        private string DrawArea(ref Rect view, string name, string text, in HelpLook look, float padding, ref Vector2 scroll, bool grows)
        {
            bool focused = _areaFocus == name;
            int vertical = 0;

            _areaTab = false;
            bool home = false;
            bool end = false;

            if (focused)
            {
                if (text != _areaLastGiven)
                    _area.Set(text);

                ReadAreaKeys(out vertical, out home, out end);
                focused = _areaFocus == name;
            }

            string shownText = focused ? _area.Text : (text ?? string.Empty);

            // The text's width: the view's, less the bar where the text runs below it.
            float width = view.width - (2f * padding);

            GenerateArea(shownText, look, width);

            float textHeight = AreaTextHeight();

            if (grows)
                view.height = Mathf.Max(view.height, Mathf.Ceil(textHeight + (2f * padding)));

            if (textHeight + (2f * padding) > view.height)
            {
                width = view.width - ScrollBarWidth - (2f * padding);
                GenerateArea(shownText, look, width);
                textHeight = AreaTextHeight();
            }

            float contentHeight = Mathf.Max(view.height, textHeight + (2f * padding));
            float contentWidth = width + (2f * padding);

            if (focused)
            {
                int length = shownText.Length;
                int line = AreaLineOf(_area.Caret);

                if (vertical != 0)
                {
                    int target = line + vertical;

                    if (target < 0)
                        _area.MoveTo(0);
                    else if (target >= _areaGenerator.lines.Count)
                        _area.MoveTo(length);
                    else
                        _area.MoveTo(AreaNearest(target, AreaX(_area.Caret), length));
                }

                AreaLineSpan(AreaLineOf(_area.Caret), length, out int first, out int last);

                if (home)
                    _area.MoveTo(first);
                else if (end)
                    _area.MoveTo(last);
            }

            DrawFill(view, _palette.Background);

            // The cursor's line in the content, to keep it in view after it moved.
            if (focused && _areaCaretMoved)
            {
                AreaLineBox(AreaLineOf(_area.Caret), out float top, out float height);

                float caretTop = padding + top;

                if (grows)
                    Reveal(new Rect(view.x, view.y + caretTop, view.width, height));
                else if (caretTop < scroll.y)
                    scroll.y = caretTop;
                else if (caretTop + height > scroll.y + view.height)
                    scroll.y = caretTop + height - view.height;

                _areaCaretMoved = false;
            }

            // Whether the pointer is over the view, its bar included (before the scroll's layer starts).
            Layer outer = _layers[_layer];
            bool overView = PointerOn && outer.Clip.Contains(_pointer)
                && new Rect(view.position + outer.ToRoot, view.size).Contains(_pointer);

            scroll = BeginScroll(view, scroll, new Rect(0f, 0f, contentWidth, contentHeight));

            Rect content = new Rect(0f, 0f, contentWidth, contentHeight);
            int id = Control(content, out bool over, out bool _, out bool _);

            if (_enabled && _down && over && _active == id)
            {
                if (!focused)
                {
                    TakeArea(name, shownText);
                    focused = true;
                }

                // The cursor where the press was: its line by the height, then the nearest place on it.
                Vector2 at = PointerHere - new Vector2(padding, padding);
                int lines = _areaGenerator.lines.Count;
                int pressed = Mathf.Max(0, lines - 1);

                for (int line = 0; line < lines; line++)
                {
                    AreaLineBox(line, out float top, out float height);

                    if (at.y < top + height)
                    {
                        pressed = line;
                        break;
                    }
                }

                if (lines > 0)
                    _area.MoveTo(AreaNearest(pressed, at.x, shownText.Length));

                _areaFocusedAt = Time.unscaledTime;
            }
            else if (focused && _down && !overView)
            {
                // A press beside it takes the keyboard away (the tabs, the panel, the game); one on its
                // bar keeps it.
                LetGoOfArea();
                focused = false;
            }

            HelpLook shownLook = look;

            shownLook.Wraps = true;
            shownLook.Anchor = TextAnchor.UpperLeft;
            HelpText(new Rect(padding, padding, width, Mathf.Max(textHeight, contentHeight - (2f * padding))), shownText, shownLook);

            bool blinkOn = ((Time.unscaledTime - _areaFocusedAt) % (2f * UWMessageLogModel.CursorBlinkSeconds)) < UWMessageLogModel.CursorBlinkSeconds;

            if (focused && blinkOn)
            {
                AreaLineBox(AreaLineOf(_area.Caret), out float top, out float height);
                DrawFill(new Rect(padding + AreaX(_area.Caret), padding + top, 1.5f, height), _palette.Text);
            }

            EndScroll();

            if (focused)
            {
                _areaLastGiven = shownText;
                _areaDrawn = true;
            }

            return shownText;
        }
    }
}
