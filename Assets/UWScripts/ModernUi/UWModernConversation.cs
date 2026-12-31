using System.Collections.Generic;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S CONVERSATION: UWConversationScreen keeps
    /// driving the conversation, the classic canvas hidden; this draws the same UWConversationView over
    /// the dimmed world, left of the character panel and the bags:
    ///
    ///   - at the top a leather block: the partner's portrait and name at the left, the player's at
    ///     the right, between them the two trade areas, "...'s goods" and "Your offer", ALWAYS shown
    ///     (also outside a trade), 2 by 2 slots each; a thing marked for the deal wears a
    ///     gold ring instead of the original's cross;
    ///   - in the middle the history on leather in light, readable text - the partner's words light,
    ///     the player's answers gold and indented, the narrator dimmer; it scrolls with the wheel and
    ///     waits with [MORE] only at the script's page marks;
    ///   - below the answers, numbered, gold under the pointer; a left click or the keys 1 to 9
    ///     choose (UWConversationInput.ReadChoice); a typed answer shows as a field with a caret, a
    ///     look at a thing replaces the answers for its two seconds, as on the classic scroll;
    ///   - the bags open and the character panel shows its Character tab for the trade, the pointer
    ///     is free meanwhile; all of it goes back as it was when the conversation ends. The trading
    ///     itself is the bags' (UWModernBagTrade): drag into "Your offer", click to mark,
    ///     right button to look.
    ///
    /// The block keeps left of the panel and the bag windows (room for the
    /// paperdoll and the containers) and is centred in what is left.
    ///
    /// THE LAYOUT EDITOR moves and sizes it as a part of its own (UWModernLayout),
    /// with a PREVIEW of sample text while its Dialog button is on (UWModernLayoutEditor.IsPreviewingTalk) - nothing of a real
    /// conversation, no dimming, the bags and panels left as they are.
    ///
    /// THE TEXT SIZE of the history and the answers has its own setting (at
    /// small UI sizes there is much room), 70 to 200 percent, kept in the settings
    /// (UWUserSettings.ConversationTextPercent) - set in the layout editor's inspector only.
    ///
    /// A CHANGE OF SPEAKER IN THE HISTORY (the second game's switch_pic): a small head of the one
    /// who speaks now, their text on the line under it. The head lies over an empty line of its height.
    ///
    /// BOTH GAMES: what the class stands on is UWModernConversationHost's, the game's pictures behind it
    /// IUWModernConversationArt's; on the second game six places a side, two across and three down as on its classic screen, a
    /// taller top for them and its larger heads.
    ///
    /// RICH TEXT ESCAPED: every text
    /// shown here - the history, the answers, a typed answer, a look text, the names and the trade
    /// area's title - goes through UWRichText.Escape, so a typed answer or a name with "&lt;" cannot
    /// open a tag and break the layout.
    /// </summary>
    public class UWModernConversation : UWSceneBehaviour, IUWConversationChoiceRows
    {
        /// <summary>The layout in original pixels.</summary>
        private const int MaxWidth = 236;

        private const int MinWidth = 200;

        private const int Margin = 4;

        private const int BlockGap = 3;

        private const int TopHeight = 58;

        private const int Pad = 8;

        private const int FramePad = 4;

        private const int TradeWidth = 48;

        private const int TradeHeight = 50;

        private const int TradeGap = 6;

        private const int SlotPitch = 19;

        private const int MinHistoryHeight = 40;

        private const int RowGap = 2;

        private const int MaxRows = 9;

        /// <summary>The history's and the answers' text, in original pixels (larger than the bags' 4.6 at
        /// 100 %), times the player's own size (TextPercent).</summary>
        private const float BaseTextSize = 5.4f;

        private float TextSize => BaseTextSize * TextPercent / 100f;

        /// <summary>The text size chosen in the layout editor's inspector, in percent.</summary>
        public int TextPercent
        {
            get
            {
                int percent = Settings.ConversationTextPercent;

                return percent <= 0 ? 100 : Mathf.Clamp(percent, MinTextPercent, MaxTextPercent);
            }
        }

        public const int MinTextPercent = 70;

        public const int MaxTextPercent = 200;

        public const int TextPercentStep = 10;

        /// <summary>The room above the history's text, original pixels.</summary>
        private const int HistoryTopPad = 6;

        private static readonly Color s_npc = new Color32(240, 222, 180, 255);

        private static readonly Color s_title = new Color32(150, 138, 116, 255);

        private const string NpcHex = "#F0DEB4";

        private const string PlayerHex = "#ECBA6E";

        private const string NarratorHex = "#BEB096";

        private const string NumberHex = "#ECC470";

        // --- THE ORIGINAL'S LOOK (UWModernLayout.IsConversationOriginal; the conversation UI freed from the frame:
        //     the vines beside the parchment hang on the view's bars and stay
        //     with the dragons; the player's lines get a parchment of their own, always the same size;
        //     the history scrolls, no [MORE]). Original pixels from the block's top left; everything at the original's
        //     proportion. THE PLACES ARE THE GAME'S (UWConversationLook): the first game's
        //     CONV.BYT pieces from its 43/0, the second game's screen 2 pieces from its 0/0.

        /// <summary>The running game's original look - in Classic Wide on the second game its block for the wide frame (a lower
        /// parchment, so it fits the frame's 200 rows; stage U7 step 3c).</summary>
        private UWConversationLook Look => IsWideLook ? UWConversationLook.Uw2Wide
            : UWConversationLook.Of(_host != null && _host.Data != null ? _host.Data.GameData.Textures : null);

        private bool IsWideLook => Modern.Layout.IsClassic && _host != null && _host.Data != null && _host.Data.GameData.Textures != null
            && _host.Data.GameData.Textures.Game == UWGame.Uw2;

        private UWPalettes Palettes => _host != null && _host.Data != null ? _host.Data.GameData.Palettes : null;

        /// <summary>The smallest the answers' text is made.</summary>
        private const int MinAnswerFont = 6;


        /// <summary>The original's colours: the names' (UWConversationLook: the first game's CONV.BYT sample's, #8C8CA8, the
        /// second game's ink) and the text's inks from the palette (UWConversationMeasures). The player's colour is the
        /// answer's under the pointer.</summary>
        private Color OrigNameColour => Colour(Look.NameColour(Palettes));

        private string OrigNpcHex => Hex(TextColour(UWConversationLayout.RoleEnum.Npc));

        private string OrigPlayerHex => Hex(TextColour(UWConversationLayout.RoleEnum.Player));

        private string OrigNarratorHex => Hex(TextColour(UWConversationLayout.RoleEnum.Narrator));

        private Color OrigTextColour => Colour(TextColour(UWConversationLayout.RoleEnum.Npc));

        private Color OrigHoverColour => Colour(TextColour(UWConversationLayout.RoleEnum.Player));

        private UWColor32 TextColour(UWConversationLayout.RoleEnum role) => Look.Measures.Colour(Palettes, role);

        private static Color32 Colour(UWColor32 colour)
        {
            return new Color32(colour.R, colour.G, colour.B, colour.A);
        }

        /// <summary>"#RRGGBB" for rich text.</summary>
        private static string Hex(UWColor32 colour)
        {
            return "#" + colour.R.ToString("X2") + colour.G.ToString("X2") + colour.B.ToString("X2");
        }

        private Texture2D _origHeader;

        private Texture2D _origParchment;

        private Texture2D _origAnswers;

        /// <summary>Whether the pieces were built with their outline; they are a pixel larger each way
        /// (UWHudArt.PadAndOutline), so they lie a pixel up and left.</summary>
        private bool _origOutline;

        private int _origAnswersRows = -1;

        private int _origAnswersWidth = -1;

        /// <summary>The answers' one text size in the original look, measured on the worst case, and
        /// what it was measured for (text size, width, room, scale, face).</summary>
        private int _origAnswerSize;

        private string _origWorstKey;

        /// <summary>Whether the history text was last built in the original's colours.</summary>
        private bool _historyOriginal;

        /// <summary>The face the history was filled in (UWModernUi.FontFace): a head's room is made differently in each.</summary>
        private UWUiFonts.FaceEnum _historyFace;

        /// <summary>What it stands on, made at Start.</summary>
        private UWModernConversationHost _host;

        /// <summary>The trade's places on a side, set by Build, two to a row.</summary>
        private int _slots = UWConversationTrade.SlotCount;

        private const int SlotColumns = 2;

        /// <summary>The rows more than the first game's two: the trade area and the top grow by them.</summary>
        private int ExtraRows => (_slots / SlotColumns) - (UWConversationTrade.SlotCount / SlotColumns);

        private int ExtendedTopHeight => TopHeight + (ExtraRows * SlotPitch);

        private int ExtendedTradeHeight => TradeHeight + (ExtraRows * SlotPitch);

        private UWControlScheme _scheme;

        private Canvas _canvas;

        private Image _dim;

        // --- The top block
        private RawImage _top;

        private readonly RawImage[] _frames = new RawImage[2];

        private readonly RawImage[] _portraits = new RawImage[2];

        private readonly Text[] _names = new Text[2];

        private readonly RawImage[] _tradeBacks = new RawImage[2];

        private readonly Text[] _tradeTitles = new Text[2];

        /// <summary>The partner's slots, then the player's (Build, by the game's count).</summary>
        private RawImage[] _circles = new RawImage[0];

        private RawImage[] _icons = new RawImage[0];

        private Text[] _counts = new Text[0];

        private RawImage[] _rings = new RawImage[0];

        private Rect[] _slotRects = new Rect[0];

        // --- The history
        private RawImage _historyBack;

        private RectTransform _viewport;

        /// <summary>What scrolls: the history's parts one under the other, the heads over them.</summary>
        private RectTransform _historyBody;

        /// <summary>The parts' texts; those from _historyParts on are off.</summary>
        private readonly List<Text> _historyTexts = new List<Text>();

        /// <summary>How far each part's top stands under the body's (MeasureHistory).</summary>
        private readonly List<float> _historyTops = new List<float>();

        private int _historyParts;

        /// <summary>The modern look's outline on the parts (ShowModernParts), also for a part made later.</summary>
        private bool _historyOutline = true;

        /// <summary>The room between two parts, in the height of the size the gap between two entries has.</summary>
        private const float HistoryPartGap = 1.2f;

        private Image _scrollTrack;

        private Image _scrollThumb;

        private Rect _historyRect;

        /// <summary>The walk stick's up-and-down glyph at the history's bottom right while the pad's
        /// pointer is on it (PlaceScrollHint).</summary>
        private RawImage _scrollHint;

        /// <summary>Where the history's text stands on the screen (the glyph sits on its bottom line).</summary>
        private Rect _historyTextRect;

        /// <summary>The glyph's right edge on the screen: left of the modern scroll bar, centred in the
        /// original parchment's margin (PlaceScrollHint).</summary>
        private float _scrollHintRight;

        /// <summary>How far left of the middle of the original parchment's right margin the glyph
        /// stands, in original pixels (centred there it would sit on the parchment's edge).</summary>
        private const int ScrollHintShift = 8;

        /// <summary>Where the history lies on the screen (the wheel scrolls it there), empty while the
        /// conversation is not shown.</summary>
        public Rect HistoryScreenRect => _active ? _historyRect : default;

        private float _scroll;

        /// <summary>A head in the history: its part, the text before it there, which gives its height, and what its
        /// top measured.</summary>
        private sealed class SpeakerMark
        {
            public int Part;

            public string TextBefore;

            public Texture2D Head;

            public float Top;

            /// <summary>The head's height, measured with its top (PlaceSpeakerHeads).</summary>
            public float Height;
        }

        private readonly List<SpeakerMark> _speakerMarks = new List<SpeakerMark>();

        private readonly List<RawImage> _speakerHeads = new List<RawImage>();

        /// <summary>The text width and the font size the heads' tops were measured at.</summary>
        private float _speakersWidth = -1f;

        private int _speakersFontSize = -1;

        /// <summary>The face the heads were measured in: a switch (F, the Interface window) measures them anew.</summary>
        private UWUiFonts.FaceEnum _speakersFace;

        /// <summary>A head's height in font sizes.</summary>
        private const int SpeakerHeadFontSizes = 3;

        private int _linesShown = -1;

        private int _historyFontSize = -1;

        /// <summary>The conversation (its session) or the preview last drawn - a new one starts at the
        /// newest line with its portraits.</summary>
        private object _sessionShown;

        private static readonly object s_previewKey = new object();

        /// <summary>What is drawn (UWConversationView, the controller's or the editor's preview) keyed
        /// by its conversation: the running session, or one key for the preview.</summary>
        private static object KeyOf(UWConversationView view)
        {
            return view.Session != null ? view.Session : s_previewKey;
        }

        private static readonly UWConversationSession.Line[] s_previewLines =
        {
            new UWConversationSession.Line { IsNpc = true, Text = "Ah, the bold one returns. What brings thee to my forge this time?" },
            new UWConversationSession.Line { IsPlayer = true, Text = "This is in need of repair. Can thou repair it?" },
            new UWConversationSession.Line { IsNpc = true, Text = "Let me have a look at it... Aye, that I can do, but my work is not free." },
            new UWConversationSession.Line { Text = "Shak turns the blade over in his hands." }
        };

        /// <summary>
        /// The preview's answers: placeholder text as long as the original's longest ones, so the
        /// block can be sized for the worst case (Lorem ipsum, not the real
        /// lines, to spoil nothing). From the menu lists built before every babl_menu / babl_fmenu
        /// call: the longest answer has 155 characters (conv 4), the longest of four in one menu 58,
        /// 52, 52 and 26 (conv 3). Here the longest answer with the three next of that four-answer
        /// menu - a bit more than any real menu, so whatever fits here fits in the game.
        /// </summary>
        private static readonly string[] s_previewChoices =
        {
            "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. Ut enim ad minima veniam, quis.",
            "Duis aute irure dolor in reprehenderit in voluptate velit.",
            "Sed ut perspiciatis unde omnis iste natus error sit.",
            "Excepteur sint occaecat cupidatat non proident, sed."
        };

        /// <summary>The preview: the game's partner for it (IUWModernConversationArt), the player's own portrait and name.</summary>
        private UWConversationView PreviewView()
        {
            string player = _host.Art.PreviewPlayerName;
            int playerPortrait = _host.Art.PreviewPlayerPortrait;
            string partner = _host.Art.PreviewPartnerName;
            int partnerPortrait = _host.Art.PreviewPartnerPortrait;

            // Made anew only when the player changed (a loaded game) - not every frame.
            if (_preview == null || _preview.PlayerName != player || _preview.PlayerPortraitIndex != playerPortrait
                || _preview.PartnerName != partner || _preview.PartnerPortraitIndex != partnerPortrait)
            {
                _preview = UWConversationView.Preview(Look.Measures, s_previewLines, s_previewChoices, partner, player,
                    UWTexture.TextureTypes.CHARHEAD, partnerPortrait, playerPortrait);
            }

            return _preview;
        }

        private UWConversationView _preview;

        /// <summary>The worst case the original look's answers are measured on: the preview's answers
        /// alone.</summary>
        private UWConversationView WorstView => _worstView ?? (_worstView = UWConversationView.Preview(Look.Measures, null, s_previewChoices,
            null, null, UWTexture.TextureTypes.CHARHEAD, 1, 0));

        private UWConversationView _worstView;

        private bool IsPreviewing()
        {
            // The second game's conversation hangs on its screen, under no control scheme (no preview on
            // UW2): the scene's then.
            return Modern.LayoutEditor != null && Modern.LayoutEditor.IsPreviewingTalk && Modern.Layout.IsEditing && !Modern.IsConversationOpen
                && (_scheme != null || Scene.ControlScheme != null) && Modern.IsActive;
        }

        // --- The answers
        private RawImage _answersBack;

        private readonly Image[] _highlights = new Image[MaxRows];

        private readonly Text[] _rows = new Text[MaxRows];

        private readonly Rect[] _rowRects = new Rect[MaxRows];

        private int _rowsShown;

        private Image _inputBack;

        // --- Art
        /// <summary>The panels' leathers by width, height and variant, each built for the backs' and
        /// colours' version (UWArtCache).</summary>
        private readonly UWArtCache<(int, int, int)> _leather = new UWArtCache<(int, int, int)>();

        private readonly Texture2D[] _portraitTextures = new Texture2D[2];

        private Texture2D _slotTexture;

        private Texture2D _ringTexture;

        private int _artVersion = -1;

        // --- What the conversation opened and freed, to give back
        private bool _active;

        /// <summary>The art's portrait version last drawn.</summary>
        private int _portraitVersion;

        private void OnDestroy()
        {
            ForgetArt();
        }

        private void Start()
        {
            _host = new UWModernConversationHost(Scene);
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        /// <summary>The answers' screen rectangles in their order, for the gamepad's stepping
        /// (UWConversationInput); empty while none stand there.</summary>
        public void GetChoiceRects(List<Rect> rects)
        {
            rects.Clear();

            if (!_active)
                return;

            for (int row = 0; row < _rowsShown; row++)
                rects.Add(_rowRects[row]);
        }

        /// <summary>The answer under a screen point, 1 for the first; 0 for none (or while a look text
        /// or a typed answer stands there).</summary>
        public int ChoiceAt(Vector2 pointer)
        {
            if (!_active || !Reaches(pointer))
                return 0;

            for (int row = 0; row < _rowsShown; row++)
            {
                if (_rowRects[row].Contains(pointer))
                    return row + 1;
            }

            return 0;
        }

        /// <summary>The trade slot under a screen point - the partner's (npc) or the player's.</summary>
        public bool TryGetTradeSlotAt(Vector2 pointer, out bool npc, out int slot)
        {
            npc = false;
            slot = -1;

            if (!_active || !Reaches(pointer))
                return false;

            for (int at = 0; at < _slotRects.Length; at++)
            {
                if (!_slotRects[at].Contains(pointer))
                    continue;

                npc = at < _slots;
                slot = at % _slots;
                return true;
            }

            return false;
        }

        /// <summary>No window lies over the conversation at a screen point: a bag there has the click.</summary>
        private bool Reaches(Vector2 pointer)
        {
            return Scene.PointerLayers.Reaches(UWPointerLayer.Conversation, pointer.x, pointer.y);
        }

        // ------------------------------------------------- Opening and closing

        private void Update()
        {
            bool talking = _host != null && _host.IsTalking;

            if (talking && !_active)
                Begin();
            else if (!talking && _active)
                End();

            if (!_active || !Input.Pointer.HasMouse || !Scene.PointerLayers.Reaches(UWPointerLayer.Conversation))
                return;

            // The wheel over the history scrolls it (older lines upwards).
            Vector2 pointer = Input.Pointer.Position;

            float wheel = Input.Pointer.Scroll.y;

            if (Mathf.Abs(wheel) > 0.01f && _historyRect.Contains(pointer) && _historyFontSize > 0)
                _scroll += Mathf.Sign(wheel) * 3f * _historyFontSize * 1.2f;
        }

        /// <summary>What stands beside it opens, the host keeps what to give back at the end.</summary>
        private void Begin()
        {
            _active = true;
            _sessionShown = null;
            _host.Begin();
        }

        private void End()
        {
            _active = false;
            _sessionShown = null;
            _rowsShown = 0;

            for (int at = 0; at < _slotRects.Length; at++)
                _slotRects[at] = Rect.zero;

            _host.End();
        }

        private void OnDisable()
        {
            if (_active)
                End();
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            UWConversationView open = _active && _host != null ? _host.OpenView : null;
            bool real = open != null;
            UWConversationView view = _host == null || _host.Data == null ? null
                : real ? open : IsPreviewing() ? PreviewView() : null;

            if (view == null)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            // The editor's preview over every other part, the real
            // conversation under the panel and the bags.
            int sorting = !real ? UWUiSorting.ModernConversationPreview : UWUiSorting.ModernConversation;

            if (_canvas.sortingOrder != sorting)
                _canvas.sortingOrder = sorting;

            if (_artVersion != UWModernBacks.ArtVersion)
            {
                ForgetArt();
                _artVersion = UWModernBacks.ArtVersion;
            }

            if (KeyOf(view) != _sessionShown)
            {
                _sessionShown = KeyOf(view);
                _linesShown = -1;
                _scroll = 0f;
                ShowPortraits(view);
            }
            else if (_host.Art.PortraitVersion != _portraitVersion)
                ShowPortraits(view);

            // The world dims only for a real conversation, not under the editor's preview.
            _dim.enabled = real;

            // Its own size (UWModernLayout) on top of the UI size; the margins stay the UI size's.
            float scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.Conversation);
            // The gamepad's letter grid at the bottom: the answers stand above it (UWLetterGrid).
            float screenRows = (Screen.height - Input.Letters.ReservedPixels) / scale;

            // The room left of the character panel and the bag windows.
            float right = _host.RightEdge;

            float left = Margin * Modern.PixelScale;

            if (Modern.Layout.IsConversationOriginal)
            {
                LayoutOriginal(view, left, right - (Margin * Modern.PixelScale), scale);
                PlaceScrollHint(real, scale);
                return;
            }

            ShowModernParts(true);

            float available = right - (Margin * Modern.PixelScale) - left;
            int width = Mathf.Clamp(Mathf.FloorToInt(available / scale), MinWidth, MaxWidth);
            float x = Mathf.Round(left + Mathf.Max(0f, (available - (width * scale)) * 0.5f));

            // Its own place (UWModernLayout): the block from the top margin to the bottom one.
            Rect block = Modern.Layout.Place(UWModernLayout.ElementEnum.Conversation,
                new Rect(x, Margin * scale, width * scale, Screen.height - (2 * Margin * scale)));

            x = block.x;
            Modern.Layout.Report(UWModernLayout.ElementEnum.Conversation, block);

            UWUiKit.SetRect(_dim.rectTransform, 0f, 0f, Screen.width, Screen.height);

            // The answers first: their height decides the history's.
            float answersHeight = LayoutAnswerTexts(view, width, scale);
            int answersRows = Mathf.CeilToInt(answersHeight / scale) + 10;
            int historyRows = Mathf.Max(MinHistoryHeight,
                Mathf.FloorToInt(screenRows) - (2 * Margin) - ExtendedTopHeight - (2 * BlockGap) - answersRows);

            // Screen pixels from the top.
            float top = Margin * scale;

            LayoutTop(view, x, top, width, scale);
            top += (ExtendedTopHeight + BlockGap) * scale;

            LayoutHistory(view, x, top, width, historyRows, scale);
            top += (historyRows + BlockGap) * scale;

            LayoutAnswers(x, top, width, answersRows, scale);
            PlaceScrollHint(real, scale);
        }

        /// <summary>
        /// THE STICK'S HINT ON THE HISTORY (like a mouse-over): while the pad is
        /// in use and its pointer stands on the history, the walk stick scrolls it instead of stepping
        /// the answers (UWPadEntryStepper) - its up-and-down glyph at the history's bottom right says
        /// so. Not under the editor's preview, not with the mouse.
        /// </summary>
        private void PlaceScrollHint(bool real, float scale)
        {
            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : Vector2.negativeInfinity;
            bool shown = real && Input.Pad.IsActive && _historyRect.Contains(pointer);

            _scrollHint.enabled = shown;

            if (!shown)
                return;

            // The swapped sticks swap the walk stick (UWPadEntryStepper reads it the same way).
            _scrollHint.texture = UWGlyphs.Tiles(Settings.GamepadSwapSticks ? UWGlyphs.RightStickVerticalTile : UWGlyphs.LeftStickVerticalTile);

            // INSIDE AT THE BOTTOM RIGHT: the pad hint strip's size, on the text's bottom line, its right edge just left
            // of the modern scroll bar (in the original look ScrollHintShift left of its margin's middle) - off the
            // frame, and it covers at most the very end of a last line that runs full width.
            float glyph = Mathf.Round(Modern.FontSize * 1.5f);

            UWUiKit.SetRect(_scrollHint.rectTransform, Mathf.Round(_scrollHintRight - glyph), _historyTextRect.yMin, glyph, glyph);
        }

        // --- The top: portraits, names, trade areas

        private void LayoutTop(UWConversationView view, float x, float top, int width, float scale)
        {
            SetLeather(_top, width, ExtendedTopHeight, 1);
            Place(_top.rectTransform, x, top, width, ExtendedTopHeight, scale);

            string[] names = { _host.Art.PartnerName(view) ?? string.Empty, _host.Art.PlayerName(view) ?? string.Empty };

            for (int side = 0; side < 2; side++)
            {
                Texture2D portrait = _portraitTextures[side];
                // The portrait at the original's pixel proportion (UWModernHudArt.PixelAspectX), its
                // frame as narrow around it.
                int inner = portrait != null ? portrait.width : 34;
                int innerHigh = portrait != null ? portrait.height : 34;

                // The second game's heads are larger: they fit the room between the edge and the trade area.
                float fit = ExtraRows > 0 ? Mathf.Min(1f, (TradeLeft(width) - 8f - (2 * FramePad)) / (inner * UWModernHudArt.PixelAspectX),
                    (ExtendedTopHeight - 14f - (2 * FramePad)) / innerHigh) : 1f;
                int frame = Mathf.RoundToInt(inner * fit * UWModernHudArt.PixelAspectX) + (2 * FramePad);
                int frameHigh = Mathf.RoundToInt(innerHigh * fit) + (2 * FramePad);
                int frameX = side == 0 ? 6 : width - 6 - frame;

                SetLeather(_frames[side], frame, frameHigh);
                Place(_frames[side].rectTransform, x + (frameX * scale), top + (12 * scale), frame, frameHigh, scale);

                _portraits[side].texture = portrait;
                _portraits[side].enabled = portrait != null;

                if (portrait != null)
                    Place(_portraits[side].rectTransform, x + ((frameX + FramePad) * scale), top + ((12 + FramePad) * scale),
                        portrait.width * fit * UWModernHudArt.PixelAspectX, portrait.height * fit, scale);

                LayoutName(_names[side], names[side], side, x, top, width, frameX + (frame * 0.5f), scale);
            }

            // The two trade areas between the portraits.
            UWConversationTrade trade = view.Trade;
            int tradeX = TradeLeft(width);
            string partner = _host.Art.PartnerName(view) ?? string.Empty;
            string[] titles =
            {
                partner.Length > 0 && partner.Length <= 9 ? UWText.F("hud.trade.partner_goods", UWRichText.Escape(partner)) : UWText.T("hud.trade.goods"),
                UWText.T("hud.trade.your_offer")
            };

            for (int side = 0; side < 2; side++)
            {
                float boxX = x + ((tradeX + (side * (TradeWidth + TradeGap))) * scale);
                float boxTop = top + (4 * scale);

                SetLeather(_tradeBacks[side], TradeWidth, ExtendedTradeHeight);
                Place(_tradeBacks[side].rectTransform, boxX, boxTop, TradeWidth, ExtendedTradeHeight, scale);

                _tradeTitles[side].text = titles[side];
                _tradeTitles[side].fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                Place(_tradeTitles[side].rectTransform, boxX - (6 * scale), boxTop + (1.5f * scale), TradeWidth + 12, 8, scale);

                for (int slot = 0; slot < _slots; slot++)
                {
                    int at = (side * _slots) + slot;
                    float slotX = boxX + ((6 + ((slot % SlotColumns) * SlotPitch)) * scale);
                    float slotTop = boxTop + ((11 + ((slot / SlotColumns) * SlotPitch)) * scale);
                    UWObject item = trade == null ? null : side == 0 ? trade.NpcItems[slot] : trade.PlayerItems[slot];
                    bool marked = trade != null && (side == 0 ? trade.NpcSelected[slot] : trade.PlayerSelected[slot]);

                    _circles[at].texture = SlotTexture();
                    Place(_circles[at].rectTransform, slotX, slotTop, UWModernHudArt.SlotSize, UWModernHudArt.SlotSize, scale);
                    _slotRects[at] = ScreenRect(slotX, slotTop, UWModernHudArt.SlotSize * scale, UWModernHudArt.SlotSize * scale);

                    ShowItem(at, item, scale);

                    // The mark lies on the slot's own circle.
                    _rings[at].enabled = marked && item != null;
                    _rings[at].texture = RingTexture();
                    UWUiKit.SetRect(_rings[at].rectTransform, 0f, 0f, UWModernHudArt.SlotSize * scale, UWModernHudArt.SlotSize * scale);
                }
            }
        }

        /// <summary>Where the partner's trade area begins, original pixels from the block's left.</summary>
        private static int TradeLeft(int width)
        {
            return (width - ((2 * TradeWidth) + TradeGap)) / 2;
        }

        /// <summary>
        /// A name over its portrait, centred there while it fits; a longer one takes the whole room
        /// between the block's edge and the trade area, and one longer still is drawn smaller.
        /// </summary>
        private void LayoutName(Text text, string name, int side, float x, float top, int width, float centre, float scale)
        {
            int fontSize = Mathf.Max(10, Mathf.RoundToInt(5.4f * scale));

            text.text = UWRichText.Escape(name);
            text.color = side == 0 ? s_npc : (Color)new Color32(236, 186, 110, 255);
            text.fontSize = fontSize;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The room on the name's side: from the block's edge (its frame) to the trade area.
            float edge = 3f;
            float inner = TradeLeft(width) - 2f;
            float left = side == 0 ? edge : width - inner;
            float right = side == 0 ? inner : width - edge;
            float centreRoom = Mathf.Min(centre - left, right - centre);
            float nameWidth = text.preferredWidth / scale;

            if (nameWidth <= 2f * centreRoom)
            {
                Place(text.rectTransform, x + ((centre - 40f) * scale), top + scale, 80, 10, scale);
                return;
            }

            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(8, fontSize / 2);
            text.resizeTextMaxSize = fontSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(text.rectTransform, x + (left * scale), top + scale, right - left, 10, scale);
        }

        /// <summary>The thing's picture centred in its circle (it is a child of the circle, as in
        /// the bags), with the count of a stack.</summary>
        private void ShowItem(int at, UWObject item, float scale)
        {
            Texture2D icon = _host.Art.ItemPicture(item);

            if (icon == null)
            {
                _icons[at].enabled = false;
                _counts[at].enabled = false;
                return;
            }

            _icons[at].texture = icon;
            _icons[at].enabled = true;
            UWUiKit.SetRect(_icons[at].rectTransform, (UWModernHudArt.SlotSize - (icon.width * UWModernHudArt.PixelAspectX)) * 0.5f * scale,
                (UWModernHudArt.SlotSize - icon.height) * 0.5f * scale, icon.width * UWModernHudArt.PixelAspectX * scale, icon.height * scale);

            int count = item.PieceCount;

            _counts[at].enabled = count > 1;

            if (count > 1)
            {
                _counts[at].text = count.ToString();
                _counts[at].fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                UWUiKit.SetRect(_counts[at].rectTransform, 0f, -scale, (UWModernHudArt.SlotSize + 1) * scale,
                    UWModernHudArt.SlotSize * 0.6f * scale);
            }
        }

        // --- The history

        private void LayoutHistory(UWConversationView view, float x, float top, int width, int height, float scale)
        {
            SetLeather(_historyBack, width, height, 2);
            Place(_historyBack.rectTransform, x, top, width, height, scale);

            float viewWidth = (width - (2 * Pad) - 4) * scale;
            float viewHeight = (height - HistoryTopPad - 6) * scale;
            float viewX = x + (Pad * scale);
            float viewTop = top + (HistoryTopPad * scale);

            UWUiKit.SetRect(_viewport, viewX, Screen.height - viewTop - viewHeight, viewWidth, viewHeight);
            _historyRect = ScreenRect(x, top, width * scale, height * scale);
            _historyTextRect = new Rect(viewX, Screen.height - viewTop - viewHeight, viewWidth, viewHeight);
            _scrollHintRight = x + ((width - Pad + 1) * scale);

            int fontSize = Mathf.Max(10, Mathf.RoundToInt(TextSize * scale));

            FillHistory(view, fontSize, false);

            float content = MeasureHistory(viewWidth);
            float maxScroll = Mathf.Max(0f, content - viewHeight);

            _scroll = Mathf.Clamp(_scroll, 0f, maxScroll);

            float y = content <= viewHeight ? viewHeight - content : -_scroll;

            _historyBody.anchoredPosition = new Vector2(0f, y);
            _historyBody.sizeDelta = new Vector2(viewWidth, content);
            PlaceSpeakerHeads(viewWidth, content, fontSize);

            // The scroll bar, only when there is more than fits.
            bool bar = maxScroll > 0f;

            _scrollTrack.enabled = bar;
            _scrollThumb.enabled = bar;

            if (bar)
            {
                float barX = x + ((width - Pad + 2) * scale);
                float barWidth = Mathf.Max(2f, scale);
                float thumb = Mathf.Max(6f * scale, viewHeight * (viewHeight / content));
                float viewBottom = Screen.height - viewTop - viewHeight;
                float thumbY = viewBottom + ((viewHeight - thumb) * (_scroll / maxScroll));

                UWUiKit.SetRect(_scrollTrack.rectTransform, barX, viewBottom, barWidth, viewHeight);
                UWUiKit.SetRect(_scrollThumb.rectTransform, barX, thumbY, barWidth, thumb);
            }
        }

        /// <summary>Gives each part its height at this width and stacks them; returns the height of all.</summary>
        private float MeasureHistory(float width)
        {
            // BETWEEN TWO PARTS THE ROOM BETWEEN TWO ENTRIES, so the next line does not stand right under the earlier one:
            // what the gap line inside a part takes, measured at this width - "X", the
            // gap, "X" less two lines of "X". A fixed share of the size is far too little.
            float gap = _historyParts > 1 ? EntryGap(_historyTexts[0], width) : 0f;
            float top = 0f;

            _historyTops.Clear();

            for (int partIndex = 0; partIndex < _historyParts; partIndex++)
            {
                Text part = _historyTexts[partIndex];

                part.rectTransform.sizeDelta = new Vector2(width, 10f);

                float height = part.preferredHeight;

                part.rectTransform.sizeDelta = new Vector2(width, height);
                _historyTops.Add(top);
                top += height + gap;
            }

            float content = top - gap;

            for (int part = 0; part < _historyParts; part++)
            {
                RectTransform rect = _historyTexts[part].rectTransform;

                rect.anchoredPosition = new Vector2(0f, content - _historyTops[part] - rect.sizeDelta.y);
            }

            return content;
        }

        /// <summary>
        /// THE ROOM A HEAD TAKES IN THE HISTORY: one unseen line as tall as the head (a size tag) in the modern face. The
        /// original's face is a pixel font whose sizes are steps (UWUiFonts) and which ignores the size tag, so there that line
        /// stays one text line tall and the head would lie over the lines below (GitHub issue 39: the group
        /// conversation of the second game's opening in the original look) - there the head takes text lines of its own.
        /// </summary>
        private string HeadRoom(int fontSize)
        {
            if (Modern.FontFace == UWUiFonts.FaceEnum.Original)
            {
                StringBuilder room = new StringBuilder("<color=#00000000>.");

                for (int line = 1; line < SpeakerHeadFontSizes; line++)
                    room.Append("\n.");

                return room.Append("</color>").ToString();
            }

            return "<size=" + (fontSize * SpeakerHeadFontSizes) + "><color=#00000000>.</color></size>";
        }

        /// <summary>The heads over their empty lines; measured anew when the text, its width or its size changed.</summary>
        private void PlaceSpeakerHeads(float width, float content, int fontSize)
        {
            // Measured anew when the width, the size or THE FACE changed (else the head stays where the other face put it,
            // over the earlier text) - each part first given the font it shows now
            // (UWUiFonts.ApplyNow), else it measures with last frame's.
            if (_speakerMarks.Count > 0 && (!Mathf.Approximately(width, _speakersWidth) || fontSize != _speakersFontSize
                || Modern.FontFace != _speakersFace))
            {
                _speakersWidth = width;
                _speakersFontSize = fontSize;
                _speakersFace = Modern.FontFace;

                foreach (SpeakerMark mark in _speakerMarks)
                {
                    Text part = _historyTexts[mark.Part];
                    float unit = part.pixelsPerUnit > 0f ? part.pixelsPerUnit : 1f;
                    Modern.ApplyFont(part);

                    TextGenerationSettings settings = part.GetGenerationSettings(new Vector2(width, 0f));

                    mark.Top = string.IsNullOrEmpty(mark.TextBefore) ? 0f
                        : part.cachedTextGeneratorForLayout.GetPreferredHeight(mark.TextBefore, settings) / unit;

                    // In the original's face the head fills the text lines made for it (HeadRoom), in the modern one the line
                    // as tall as the head.
                    mark.Height = _historyFace == UWUiFonts.FaceEnum.Original
                        ? part.cachedTextGeneratorForLayout.GetPreferredHeight(HeadRoom(fontSize), settings) / unit
                        : fontSize * SpeakerHeadFontSizes;
                }
            }

            while (_speakerHeads.Count < _speakerMarks.Count)
            {
                RawImage image = UWUiKit.CreateRawImage(_historyBody, "Speaker " + _speakerHeads.Count);

                UWPixelArtUI.Apply(image);
                _speakerHeads.Add(image);
            }

            for (int at = 0; at < _speakerHeads.Count; at++)
            {
                bool shown = at < _speakerMarks.Count;

                _speakerHeads[at].enabled = shown;

                if (!shown)
                    continue;

                SpeakerMark mark = _speakerMarks[at];
                float height = mark.Height > 0f ? mark.Height : fontSize * SpeakerHeadFontSizes;
                float headWidth = height * mark.Head.width * UWModernHudArt.PixelAspectX / mark.Head.height;

                _speakerHeads[at].texture = mark.Head;
                UWUiKit.SetRect(_speakerHeads[at].rectTransform, 0f, content - _historyTops[mark.Part] - mark.Top - height, headWidth, height);
            }
        }

        /// <summary>The height the gap between two history entries takes inside a part (HistoryParts' gap line).</summary>
        private float EntryGap(Text text, float width)
        {
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(width, 0f));
            TextGenerator generator = text.cachedTextGeneratorForLayout;
            float unit = text.pixelsPerUnit > 0f ? text.pixelsPerUnit : 1f;
            string gap = UWConversationHistory.Gap(_historyFontSize);
            float one = generator.GetPreferredHeight("X", settings) / unit;
            float two = generator.GetPreferredHeight("X" + gap + "X", settings) / unit;

            return Mathf.Max(Mathf.Max(2, _historyFontSize / 3) * HistoryPartGap, two - (2f * one));
        }

        /// <summary>The history's text anew when lines came, the size or the look changed.</summary>
        private void FillHistory(UWConversationView view, int fontSize, bool original)
        {
            int lines = _host.HistoryLines(view);

            if (lines == _linesShown && fontSize == _historyFontSize && original == _historyOriginal
                && Modern.FontFace == _historyFace)
                return;

            // New lines: back to the newest.
            if (lines != _linesShown)
                _scroll = 0f;

            _linesShown = lines;
            _historyFontSize = fontSize;
            _historyOriginal = original;
            _historyFace = Modern.FontFace;

            List<string> parts = HistoryParts(view.Lines, lines, fontSize, original);

            _historyParts = parts.Count;

            while (_historyTexts.Count < parts.Count)
                _historyTexts.Add(NewHistoryText());

            for (int partIndex = 0; partIndex < _historyTexts.Count; partIndex++)
            {
                Text part = _historyTexts[partIndex];
                bool used = partIndex < parts.Count;

                part.enabled = used;
                part.fontSize = fontSize;
                part.text = used ? parts[partIndex] : string.Empty;
            }
        }

        private Text NewHistoryText()
        {
            Text text = UWUiKit.CreateText(_historyBody, "History text", TextAnchor.UpperLeft, s_npc);

            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.supportRichText = true;
            text.GetComponent<Outline>().enabled = _historyOutline;

            return text;
        }

        /// <summary>The history as rich text in parts (UWConversationHistory, in the core):
        /// the colours by the look, a head's room by the face, the heads from the host; the marks kept for the heads.</summary>
        private List<string> HistoryParts(IReadOnlyList<UWConversationSession.Line> lines, int lineCount, int fontSize, bool original = false)
        {
            _speakersWidth = -1f;

            List<UWConversationHistory.Mark<Texture2D>> marks = new List<UWConversationHistory.Mark<Texture2D>>();
            List<string> parts = UWConversationHistory.Parts(lines, lineCount, fontSize, _host.Art.SpeakerPortrait, HeadRoom(fontSize),
                line => original
                    ? (line.IsNpc ? OrigNpcHex : line.IsPlayer ? OrigPlayerHex : OrigNarratorHex)
                    : (line.IsNpc ? NpcHex : line.IsPlayer ? PlayerHex : NarratorHex),
                marks);

            _speakerMarks.Clear();

            foreach (UWConversationHistory.Mark<Texture2D> mark in marks)
                _speakerMarks.Add(new SpeakerMark { Part = mark.Part, TextBefore = mark.TextBefore, Head = mark.Head });

            return parts;
        }

        // --- The answers

        /// <summary>Fills the rows - the answers, a typed answer or a look text - and returns their
        /// height in screen pixels.</summary>
        private float LayoutAnswerTexts(UWConversationView view, int width, float scale, bool original = false, float rowWidth = -1f,
            int fontSize = -1)
        {
            float effectiveRowWidth = rowWidth > 0f ? rowWidth : (width - (2 * Pad) - 4) * scale;
            string number = original ? OrigNpcHex : NumberHex;
            string lookHex = original ? OrigNpcHex : NpcHex;
            int effectiveFontSize = fontSize > 0 ? fontSize : Mathf.Max(10, Mathf.RoundToInt(TextSize * scale));

            // THE MODERN [MORE] AT A PAGE MARK (UWConversationView.Policy.PauseAtPageMarks, GitHub issue 39) stands in the
            // answers' place too.
            string look = view.Scroll.StandingText ?? (view.MorePending ? UWMessageLogModel.MoreMarkerText : null);
            IReadOnlyList<string> choices = _host.ShownChoices(view);
            List<string> texts = new List<string>();

            _inputBack.enabled = false;
            _rowsShown = 0;

            if (look != null)
            {
                texts.Add("<color=" + lookHex + ">" + UWRichText.Escape(look) + "</color>");
            }
            else if (view.Scroll.IsTyping)
            {
                // At the one rate of both schemes.
                bool caret = UWMessageLogModel.IsCursorOn(Time.unscaledTime);

                texts.Add("<color=" + number + ">></color>  " + UWRichText.Escape(view.Scroll.TypedAnswer) + (caret ? "_" : " "));
                _inputBack.enabled = true;
            }
            else
            {
                for (int choice = 0; choice < choices.Count && choice < MaxRows; choice++)
                    texts.Add("<color=" + number + ">" + (choice + 1) + ".</color>  " + UWRichText.Escape(choices[choice]));

                _rowsShown = texts.Count;
            }

            float height = 0f;

            for (int row = 0; row < MaxRows; row++)
            {
                bool used = row < texts.Count;

                _rows[row].enabled = used;
                _highlights[row].enabled = false;

                if (!used)
                {
                    _rowRects[row] = Rect.zero;
                    continue;
                }

                _rows[row].text = texts[row];
                _rows[row].fontSize = effectiveFontSize;
                Modern.ApplyFont(_rows[row]);
                _rows[row].rectTransform.sizeDelta = new Vector2(effectiveRowWidth, 10f);

                float rowHeight = Mathf.Ceil(_rows[row].preferredHeight);

                _rows[row].rectTransform.sizeDelta = new Vector2(effectiveRowWidth, rowHeight);
                height += rowHeight + (row > 0 ? RowGap * scale : 0f);
            }

            // At least one row's room, so the block keeps its place while the partner speaks.
            return Mathf.Max(height, effectiveFontSize * 1.3f);
        }

        private void LayoutAnswers(float x, float top, int width, int height, float scale)
        {
            SetLeather(_answersBack, width, height, 3);
            Place(_answersBack.rectTransform, x, top, width, height, scale);

            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            float rowX = x + (Pad * scale);
            float y = Screen.height - top - (5 * scale);

            for (int row = 0; row < MaxRows; row++)
            {
                if (!_rows[row].enabled)
                    continue;

                RectTransform rect = _rows[row].rectTransform;
                float rowHeight = rect.sizeDelta.y;

                y -= rowHeight;
                rect.anchoredPosition = new Vector2(rowX, y);

                Rect hit = new Rect(x + (4 * scale), y - scale, (width - 9) * scale, rowHeight + (2 * scale));
                bool choice = row < _rowsShown;
                bool hover = choice && hit.Contains(pointer) && Reaches(pointer);

                _rowRects[row] = choice ? hit : Rect.zero;
                _highlights[row].enabled = hover;
                _rows[row].color = hover ? UWModernPalette.LightText : s_npc;

                if (hover)
                    UWUiKit.SetRect(_highlights[row].rectTransform, hit.x, hit.y, hit.width, hit.height);

                if (_inputBack.enabled && row == 0)
                    UWUiKit.SetRect(_inputBack.rectTransform, hit.x, hit.y, hit.width, hit.height);

                y -= RowGap * scale;
            }
        }

        // ------------------------------------------------- Art

        private void ShowPortraits(UWConversationView view)
        {
            _portraitVersion = _host.Art.PortraitVersion;

            for (int side = 0; side < 2; side++)
                _portraitTextures[side] = _host.Art.Portrait(view, side == 1);
        }

        /// <summary>A panel's leather; variant keeps the three large panels' clouds apart.</summary>
        private void SetLeather(RawImage image, int width, int height, int variant = 0)
        {
            (int, int, int) key = (width, height, variant);
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (!_leather.TryGet(key, stamp, out Texture2D texture))
            {
                texture = _leather.Set(key, stamp, _host.Art.Leather(width, height, variant));
            }

            image.texture = texture;
        }

        private Texture2D SlotTexture()
        {
            if (_slotTexture == null)
                _slotTexture = _host.Art.SlotPicture();

            return _slotTexture;
        }

        private Texture2D RingTexture()
        {
            if (_ringTexture == null)
                _ringTexture = UWModernActionBar.BuildRing(128, 63f, 8f);

            return _ringTexture;
        }

        /// <summary>Drops the textures built from the palette - a new colour vision builds them anew.
        /// The portraits stay: they go through the palette shader.</summary>
        private void ForgetArt()
        {
            _leather.ReleaseAll();

            if (_slotTexture != null)
                Destroy(_slotTexture);

            _slotTexture = null;

            foreach (Texture2D texture in new[] { _origHeader, _origParchment, _origAnswers })
            {
                if (texture != null)
                    Destroy(texture);
            }

            _origHeader = null;
            _origParchment = null;
            _origAnswers = null;
            _origAnswersRows = -1;
        }

        // ------------------------------------------------- The original's look

        /// <summary>The modern look's own parts on or off (the original's look leaves them out).</summary>
        private void ShowModernParts(bool shown)
        {
            for (int side = 0; side < 2; side++)
            {
                _frames[side].enabled = shown;
                _tradeBacks[side].enabled = shown;
                _tradeTitles[side].enabled = shown;
                _names[side].alignment = shown ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            }

            foreach (RawImage circle in _circles)
                circle.color = shown ? Color.white : Color.clear;

            // The texts on the parchment flat, as in the original: the modern dark outline smears the
            // dark letters on it.
            _historyOutline = shown;

            foreach (Text text in _historyTexts)
                text.GetComponent<Outline>().enabled = shown;

            foreach (Text text in _rows)
                text.GetComponent<Outline>().enabled = shown;

            if (shown)
                _inputBack.color = UWModernPalette.InputFill;

            if (!shown)
            {
                _scrollTrack.enabled = false;
                _scrollThumb.enabled = false;
            }
        }

        /// <summary>A part of the original's look at its place in the block (original pixels from the
        /// block's top left; x and widths at the original's proportion).</summary>
        private void PlaceOrig(RectTransform rect, Rect block, float x, float top, float width, float height, float scale)
        {
            float aspect = scale * UWModernHudArt.PixelAspectX;

            UWUiKit.SetRect(rect, block.x + (x * aspect), block.yMax - ((top + height) * scale), width * aspect, height * scale);
        }

        private Rect OrigRect(Rect block, float x, float top, float width, float height, float scale)
        {
            float aspect = scale * UWModernHudArt.PixelAspectX;

            return new Rect(block.x + (x * aspect), block.yMax - ((top + height) * scale), width * aspect, height * scale);
        }

        private static string NameOr(string name, string fallback)
        {
            return !string.IsNullOrEmpty(name) ? name : fallback ?? string.Empty;
        }

        /// <summary>
        /// THE CONVERSATION IN THE ORIGINAL'S LOOK: CONV.BYT's top (UWHudArt.BuildConversationHeader)
        /// with the names on the plates, the portraits in their frames and the traded things in the
        /// two areas' circles at the original's places; the parchment under it with the history (the
        /// original's colours, scrolling with the wheel, no [MORE]); a lower parchment of a fixed size
        /// under that with the answers. The block where the layout editor puts it - by default
        /// centred in the room left of the panels, at the top.
        /// </summary>
        private void LayoutOriginal(UWConversationView view, float left, float right, float scale)
        {
            ShowModernParts(false);

            UWDataImport.DataImport data = _host.Data;
            UWConversationLook look = Look;
            bool outline = Modern.ClassicPlus.ConversationOutline;

            if (outline != _origOutline)
            {
                foreach (Texture2D old in new[] { _origHeader, _origParchment, _origAnswers })
                {
                    if (old != null)
                        Destroy(old);
                }

                _origHeader = null;
                _origParchment = null;
                _origAnswers = null;
                _origAnswersRows = -1;
                _origOutline = outline;
            }

            if (_origHeader == null)
                _origHeader = UWModernHudArt.BuildConversationHeader(data.GameData.Textures, UWTextureFilter.ToUnity(_host.Filter), outline);

            if (_origParchment == null)
                _origParchment = UWModernHudArt.BuildConversationParchment(data.GameData.Textures, look.ParchmentRows, UWTextureFilter.ToUnity(_host.Filter), false, outline);

            float aspect = scale * UWModernHudArt.PixelAspectX;
            float rowWidth = look.AnswerTextWidth * aspect;

            // THE BLOCK KEEPS ITS SIZE: in this look one sets the size and it
            // stays. The answers' parchment is always OrigAnswersRows high, and the answers' text
            // is made smaller, a step at a time, until they all fit in it - never larger than the
            // conversation's text size. ONE SIZE FOR EVERY MENU (this look only, the modern one keeps
            // growing with its answers): measured on the worst case, the preview's answers
            // (s_previewChoices, a bit more than any real menu), so every real menu fits at it. Only
            // what is longer still (a look text) is made smaller again.
            int fontSize = Mathf.Max(10, Mathf.RoundToInt(TextSize * scale));
            int answersRows = look.AnswersRows;
            float room = (answersRows - (look.AnswerTextTop - look.AnswersTop) - look.AnswerBottom) * scale;
            string worstKey = fontSize + "/" + rowWidth + "/" + room + "/" + scale + "/" + Modern.FontFace;

            if (worstKey != _origWorstKey)
            {
                UWConversationView worst = WorstView;

                _origAnswerSize = fontSize;

                while (LayoutAnswerTexts(worst, look.Width, scale, true, rowWidth, _origAnswerSize) > room && _origAnswerSize > MinAnswerFont)
                    _origAnswerSize--;

                _origWorstKey = worstKey;
            }

            int answerSize = _origAnswerSize;

            while (LayoutAnswerTexts(view, look.Width, scale, true, rowWidth, answerSize) > room && answerSize > MinAnswerFont)
                answerSize--;

            if (_origAnswers == null || _origAnswersRows != answersRows || _origAnswersWidth != look.AnswersWidth)
            {
                if (_origAnswers != null)
                    Destroy(_origAnswers);

                // The message scroll's knob rollers below, where the original's answers stand; the second game's
                // scroll at the look's width.
                _origAnswers = UWModernHudArt.BuildConversationParchment(data.GameData.Textures, answersRows, UWTextureFilter.ToUnity(_host.Filter), true, outline,
                    look.AnswersWidth);
                _origAnswersRows = answersRows;
                _origAnswersWidth = look.AnswersWidth;
            }

            float width = look.Width * aspect;
            float height = (look.AnswersTop + answersRows) * scale;
            Rect defaultRect = new Rect(left + Mathf.Max(0f, ((right - left) - width) * 0.5f), Screen.height - (Margin * scale) - height,
                width, height);
            Rect block = Modern.Layout.Place(UWModernLayout.ElementEnum.Conversation, defaultRect);

            Modern.Layout.Report(UWModernLayout.ElementEnum.Conversation, block);
            UWUiKit.SetRect(_dim.rectTransform, 0f, 0f, Screen.width, Screen.height);

            // The top: plates, portraits, trade areas.
            _top.texture = _origHeader;
            // The pieces are a pixel larger each way (their outline's room): a pixel up and left.
            PlaceOrig(_top.rectTransform, block, -1f, -1f, _origHeader.width, _origHeader.height, scale);

            // The names as the host gives them, as the modern look's (the second game's player's name is the screen's, not the
            // view's; the first game's host gives the view's);
            // the view's own where the host has none (the layout editor's preview, no conversation running).
            string[] names = { NameOr(_host.Art.PartnerName(view), view.PartnerName), NameOr(_host.Art.PlayerName(view), view.PlayerName) };
            int nameSize = Mathf.Max(8, Mathf.RoundToInt(6.8f * scale));

            for (int side = 0; side < 2; side++)
            {
                Texture2D portrait = _portraitTextures[side];

                _portraits[side].texture = portrait;
                _portraits[side].enabled = portrait != null;

                if (portrait != null)
                    PlaceOrig(_portraits[side].rectTransform, block, look.PortraitX[side], look.PortraitTop, portrait.width, portrait.height, scale);

                Text name = _names[side];

                name.text = UWRichText.Escape(names[side]);
                name.color = OrigNameColour;
                // The second game's player's name stands right-aligned in its bar (strt_converse: 0xA4 less its width).
                name.alignment = look.NameRight[side] ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                name.fontSize = nameSize;
                name.resizeTextForBestFit = false;
                name.horizontalOverflow = HorizontalWrapMode.Overflow;

                // Names hold up to 29 characters: smaller until it fits its plate.
                while (name.fontSize > 8 && name.preferredWidth > look.NameWidth * scale * UWModernHudArt.PixelAspectX)
                    name.fontSize--;

                PlaceOrig(name.rectTransform, block, look.NameX[side], look.NameTop[side], look.NameWidth, 7f, scale);
            }

            UWConversationTrade trade = view.Trade;

            for (int at = 0; at < look.Slots.Length && at < _circles.Length; at++)
            {
                int side = at / _slots;
                int slot = at % _slots;
                UWObject item = trade == null ? null : side == 0 ? trade.NpcItems[slot] : trade.PlayerItems[slot];
                bool marked = trade != null && (side == 0 ? trade.NpcSelected[slot] : trade.PlayerSelected[slot]);

                PlaceOrig(_circles[at].rectTransform, block, look.Slots[at].X, look.Slots[at].Y, look.SlotSize, look.SlotSize, scale);
                _slotRects[at] = OrigRect(block, look.Slots[at].X, look.Slots[at].Y, look.SlotSize + 1, look.SlotSize + 1, scale);

                ShowItem(at, item, scale);

                _rings[at].enabled = marked && item != null;
                _rings[at].texture = RingTexture();
                UWUiKit.SetRect(_rings[at].rectTransform, 0f, 0f, look.SlotSize * aspect, look.SlotSize * scale);
            }

            // The parchment with the history.
            _historyBack.texture = _origParchment;
            PlaceOrig(_historyBack.rectTransform, block, look.ParchmentX - 1, look.ParchmentTop - 1, _origParchment.width, _origParchment.height, scale);
            _historyRect = OrigRect(block, look.ParchmentX - 1, look.ParchmentTop - 1, _origParchment.width, _origParchment.height, scale);

            Rect viewRect = OrigRect(block, look.TextX, look.TextTop, look.TextWidth, look.TextRows, scale);

            UWUiKit.SetRect(_viewport, viewRect.x, viewRect.y, viewRect.width, viewRect.height);
            _historyTextRect = viewRect;
            _scrollHintRight = Mathf.Round(viewRect.xMax + ((_historyRect.xMax - viewRect.xMax) * 0.5f) + (Mathf.Round(Modern.FontSize * 1.5f) * 0.5f)
                - (ScrollHintShift * aspect));
            FillHistory(view, fontSize, true);

            float content = MeasureHistory(viewRect.width);
            float maxScroll = Mathf.Max(0f, content - viewRect.height);

            _scroll = Mathf.Clamp(_scroll, 0f, maxScroll);
            _historyBody.anchoredPosition = new Vector2(0f, content <= viewRect.height ? viewRect.height - content : -_scroll);
            _historyBody.sizeDelta = new Vector2(viewRect.width, content);

            // The speakers' heads in the original look too (Classic Wide, 4:3 and the modern scheme
            // with the classic dialog look): the room would stand empty otherwise.
            PlaceSpeakerHeads(viewRect.width, content, fontSize);

            // The answers on their own parchment, from its top down.
            _answersBack.texture = _origAnswers;
            PlaceOrig(_answersBack.rectTransform, block, look.AnswersX - 1, look.AnswersTop - 1, _origAnswers.width, _origAnswers.height, scale);

            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            float rowX = block.x + (look.AnswerTextX * aspect);
            float y = block.yMax - (look.AnswerTextTop * scale);

            for (int row = 0; row < MaxRows; row++)
            {
                if (!_rows[row].enabled)
                    continue;

                RectTransform rect = _rows[row].rectTransform;
                float rowHeight = rect.sizeDelta.y;

                y -= rowHeight;
                rect.anchoredPosition = new Vector2(rowX, y);

                Rect hit = new Rect(rowX - (2 * aspect), y - scale, rowWidth + (4 * aspect), rowHeight + (2 * scale));
                bool choice = row < _rowsShown;
                bool hover = choice && hit.Contains(pointer) && Reaches(pointer);

                _rowRects[row] = choice ? hit : Rect.zero;
                _highlights[row].enabled = false;
                _rows[row].color = hover ? OrigHoverColour : OrigTextColour;

                // The typed answer's field: a shade of the parchment, not the modern dark box.
                if (_inputBack.enabled && row == 0)
                {
                    _inputBack.color = new Color(0.24f, 0.14f, 0.08f, 0.22f);
                    UWUiKit.SetRect(_inputBack.rectTransform, hit.x, hit.y, hit.width, hit.height);
                }

                y -= RowGap * scale;
            }
        }

        // ------------------------------------------------- Placing

        /// <summary>A rect from its top left in screen pixels (y from the top), sized in original
        /// pixels.</summary>
        private static void Place(RectTransform rect, float x, float top, float width, float height, float scale)
        {
            float scaledWidth = width * scale;
            float scaledHeight = height * scale;

            UWUiKit.SetRect(rect, x, Screen.height - top - scaledHeight, scaledWidth, scaledHeight);
        }

        /// <summary>The same rect in the mouse's coordinates (y from the bottom).</summary>
        private static Rect ScreenRect(float x, float top, float width, float height)
        {
            return new Rect(x, Screen.height - top - height, width, height);
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            // Under the character panel, the bags and the thing on the pointer; the editor's
            // preview over all parts (LateUpdate).
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern conversation", UWUiSorting.ModernConversation);

            _slots = _host.Art.TradeSlots;
            _circles = new RawImage[2 * _slots];
            _icons = new RawImage[2 * _slots];
            _counts = new Text[2 * _slots];
            _rings = new RawImage[2 * _slots];
            _slotRects = new Rect[2 * _slots];

            RectTransform rootRect = (RectTransform)_canvas.transform;

            _dim = UWUiKit.CreateImage(rootRect, "Dim", new Color(0f, 0f, 0f, 0.55f));

            _top = CreateLeather(rootRect, "Top");

            for (int side = 0; side < 2; side++)
            {
                string sideName = side == 0 ? "partner" : "player";

                _frames[side] = CreateLeather(rootRect, "Frame " + sideName);
                _portraits[side] = UWUiKit.CreateRawImage(rootRect, "Portrait " + sideName);

                if (_host.Art.UsesIconPalette)
                    UWIconPalette.ApplySmooth(_portraits[side]);

                _names[side] = UWUiKit.CreateText(rootRect, "Name " + sideName, TextAnchor.MiddleCenter, s_npc);

                _tradeBacks[side] = CreateLeather(rootRect, "Trade " + sideName);
                _tradeTitles[side] = UWUiKit.CreateText(rootRect, "Trade title " + sideName, TextAnchor.MiddleCenter, s_title);
            }

            for (int at = 0; at < _circles.Length; at++)
            {
                _circles[at] = UWUiKit.CreateRawImage(rootRect, "Slot " + at, true);
                UWPixelArtUI.Apply(_circles[at]);

                RectTransform circle = _circles[at].rectTransform;

                _icons[at] = UWUiKit.CreateRawImage(circle, "Item " + at);

                if (_host.Art.UsesIconPalette)
                    UWIconPalette.ApplySmooth(_icons[at]);
                else
                    UWPixelArtUI.Apply(_icons[at]);


                _counts[at] = UWUiKit.CreateText(circle, "Count " + at, TextAnchor.LowerRight, Color.white);
                _rings[at] = UWUiKit.CreateRawImage(circle, "Mark " + at);
            }

            _historyBack = CreateLeather(rootRect, "History");

            _viewport = UWUiKit.CreateClipArea(rootRect, "History view");

            GameObject body = new GameObject("History body", typeof(RectTransform));

            body.transform.SetParent(_viewport, false);
            _historyBody = (RectTransform)body.transform;
            _historyBody.anchorMin = UWUiKit.BottomLeft;
            _historyBody.anchorMax = UWUiKit.BottomLeft;
            _historyBody.pivot = UWUiKit.BottomLeft;

            _scrollTrack = UWUiKit.CreateImage(rootRect, "Scroll track", new Color(0.24f, 0.20f, 0.16f, 0.7f));
            _scrollThumb = UWUiKit.CreateImage(rootRect, "Scroll thumb", UWModernPalette.WithAlpha(UWModernPalette.Accent, 0.9f));

            // Over the history, so created after it.
            _scrollHint = UWUiKit.CreateRawImage(rootRect, "Stick scroll hint");

            _answersBack = CreateLeather(rootRect, "Answers");

            _inputBack = UWUiKit.CreateImage(rootRect, "Typed answer", UWModernPalette.InputFill);
            _inputBack.enabled = false;

            for (int row = 0; row < MaxRows; row++)
            {
                _highlights[row] = UWUiKit.CreateImage(rootRect, "Hover " + row, UWModernPalette.WithAlpha(UWModernPalette.Gold, 0.2f));
                _highlights[row].enabled = false;
            }

            for (int row = 0; row < MaxRows; row++)
            {
                _rows[row] = UWUiKit.CreateText(rootRect, "Answer " + (row + 1), TextAnchor.UpperLeft, s_npc);
                _rows[row].horizontalOverflow = HorizontalWrapMode.Wrap;
                _rows[row].supportRichText = true;
            }
        }

        private RawImage CreateLeather(Transform parent, string name)
        {
            RawImage image = UWUiKit.CreateRawImage(parent, name, true);

            UWPixelArtUI.Apply(image);

            return image;
        }
    }
}
