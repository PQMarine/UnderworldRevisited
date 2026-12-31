using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The conversation screen of the original, drawn (what is shown is
    /// UWConversationView's, where it is shown UWClassicLayout's; UWConversationScreen runs
    /// it).
    ///
    /// The frame switches to CONV.BYT (see UWGameUI.SetConversationFrame). On top of it,
    /// on a canvas of its own with the same reference resolution 320x200: top left the name and
    /// portrait of the conversation partner, top right those of the player character, in the parchment the
    /// history, in the scroll at the bottom the answer options. The vine edges of the parchment
    /// (SCRLEDGE.GR 10 to 21) ROLL: one frame per scroll of the parchment, all three heights
    /// showing the same frame - see UWScrollEdgeRules.
    ///
    /// ALL MEASUREMENTS ARE TAKEN FROM CONV.BYT: the file carries a sample conversation,
    /// and its pixels tell where the original writes - text in the parchment from 59/53 in
    /// six-pixel lines, answers in the scroll from 15/169 (UWClassicConversationText draws both),
    /// names from 48/2 and 144/2 in palette colour 0x65, the edges at 52 and 220 at heights 51, 78 and 105.
    ///
    /// The portraits: characters with their own face (whoami 1 to 28) come from CHARHEAD.GR, all
    /// others from GENHEAD.GR by their object number, the player character from HEADS.GR by
    /// body type and gender (reference: conversationinitialisation.NPCPortrait and
    /// SetupConversationUI) - UWConversationLayout.PartnerPortrait and PlayerPortrait.
    ///
    /// FONT: every text field is a UWTextLabel and shows the original font or the
    /// modern one, depending on the choice made with key F.
    ///
    /// The modern scheme hides this canvas (UWModernConversation draws the conversation there); the
    /// conversation goes on drawing into it, so a switch of the scheme shows it as it stands.
    /// </summary>
    public sealed class UWClassicConversationRenderer : IUWConversationPicture
    {
        private const int ScreenWidth = UWClassicLayout.Screen.Width;

        private const int ScreenHeight = UWClassicLayout.Screen.Height;

        // --- Trade areas (CONVERSE.GR image 1, 55x38, at 82/9 and 139/9; the circles in them
        //     are 16 wide, the crosses at the edges 3 by 3). THE SLOTS ARE THE ORIGINAL'S:
        //     its tables in the data segment (0xD54 the player's, 0xD74 the partner's,
        //     read from UW.EXE) put both lower rows on row 29, and one
        //     slot answers a click on 17 by 17 pixels, both edges included (ovr095_52F, ovr095_4D3).
        //     The crosses are left as they are: the tables at 0xD64 and 0xD84 would put them one pixel right
        //     and down, but where the original uses them is not found.
        private static readonly (int X, int Y)[] s_npcTradeSlots = UWClassicLayout.Conversation.NpcTradeSlots;

        private static readonly (int X, int Y)[] s_playerTradeSlots = UWClassicLayout.Conversation.PlayerTradeSlots;

        private static readonly (int X, int Y)[] s_npcTradeCrosses = UWClassicLayout.Conversation.NpcTradeCrosses;

        private static readonly (int X, int Y)[] s_playerTradeCrosses = UWClassicLayout.Conversation.PlayerTradeCrosses;

        /// <summary>Three by three pixels, as in the original; the
        /// positions above are moved one pixel in so that the centre stays.</summary>
        private const int TradeCrossSize = UWClassicLayout.Conversation.TradeCrossSize;

        private readonly Transform _parent;

        private readonly UWGameUI _gameUi;

        private DataImport _data;

        private Canvas _canvas;

        private RectTransform _frame;

        private RawImage _npcNameImage;

        private RawImage _playerNameImage;

        private Image _npcPortrait;

        private Image _playerPortrait;

        private readonly Image[] _edges = new Image[2 * UWScrollEdgeRules.ConversationRows];

        private readonly Image[] _npcTradeImages = new Image[UWConversationTrade.SlotCount];

        private readonly Image[] _playerTradeImages = new Image[UWConversationTrade.SlotCount];

        private readonly Image[] _npcTradeCrossImages = new Image[UWConversationTrade.SlotCount];

        private readonly Image[] _playerTradeCrossImages = new Image[UWConversationTrade.SlotCount];

        /// <summary>The count on a stack, top left of the place as in the backpack (see
        /// UWGameUI.SetStackLabel).</summary>
        private readonly RawImage[] _npcTradeCounts = new RawImage[UWConversationTrade.SlotCount];

        private readonly RawImage[] _playerTradeCounts = new RawImage[UWConversationTrade.SlotCount];

        private Sprite _crossSprite;

        private RawImage _historyImage;

        private RawImage _choiceImage;

        /// <summary>The history and the answers, drawn as in the second game.</summary>
        public UWClassicConversationText Text { get; private set; }

        /// <summary>The trade's version the slots show, -1 for none.</summary>
        public int TradeVersionShown { get; private set; } = -1;

        public UWClassicConversationRenderer(Transform parent, UWGameUI gameUi)
        {
            _parent = parent;
            _gameUi = gameUi;
        }

        /// <summary>A conversation opens: the canvas (built once), the edges at the view's frame, the
        /// portraits, the names and the trade areas.</summary>
        public void Open(DataImport data, UWConversationView view, UWNpc partner, int slot)
        {
            _data = data;

            EnsureCanvas(view);
            ApplyEdges(view);
            Text = new UWClassicConversationText(view, data.GameData.Palettes, _frame, _historyImage, _choiceImage);

            _canvas.gameObject.SetActive(true);

            ShowPortraits(view);
            ShowNames(view);
            DrawTrade(view);
        }

        /// <summary>The conversation is over: the canvas goes.</summary>
        public void Close()
        {
            if (_canvas != null)
                _canvas.gameObject.SetActive(false);
        }

        /// <summary>
        /// Every frame: the canvas only in the classic scheme (the modern one draws the conversation
        /// itself, UWModernConversation), and THE HELP STAYS OPEN IN A CONVERSATION.
        /// Its frame then slides left with the game frame, every frame, like the gargoyle
        /// eyes (the 4:3 squeeze comes through UWPixelAspectFrame); clicks follow by themselves through
        /// ScreenPointToLocalPointInRectangle.
        /// </summary>
        public void Tick(bool canvasShown)
        {
            if (_frame != null)
                _frame.anchoredPosition = new Vector2(UWHelpLayout.FrameShift(UWUiFit.CanvasWidth), 0f);

            if (_canvas != null)
                _canvas.enabled = canvasShown;
        }

        // ------------------------------------------------------------------
        // Names, portraits, edges
        // ------------------------------------------------------------------

        private void ShowNames(UWConversationView view)
        {
            UWFont font = _data.GameData.Fonts.Get(UWFonts.FontType.Normal);

            if (font == null)
                return;

            // The names' palette colour (reference: uimanager.CharNameColour, 0x65).
            Color32 colour = GetPaletteColour(UWClassicLayout.Conversation.NameColourIndex);

            SetNameImage(_npcNameImage, font, view.PartnerName, colour,
                UWConversationLayout.NameRoom(UWClassicLayout.Conversation.NpcNameLeft));
            SetNameImage(_playerNameImage, font, view.PlayerName, colour,
                UWConversationLayout.NameRoom(UWClassicLayout.Conversation.PlayerNameLeft));
        }

        private static void SetNameImage(RawImage image, UWFont font, string name, Color32 colour, int width)
        {
            if (string.IsNullOrEmpty(name))
            {
                UWTextLabel.Hide(image);
                return;
            }

            UWTextLabel.Get(image).SetLine(font, name, width, colour, false, FilterMode.Point);
        }

        private Color32 GetPaletteColour(int index)
        {
            try
            {
                byte[] bgra = _data.GameData.Palettes.GetMainPaletteBGRA(0, index);

                return new Color32(bgra[2], bgra[1], bgra[0], 255);
            }
            catch
            {
                return new Color32(255, 255, 255, 255);
            }
        }

        private void ShowPortraits(UWConversationView view)
        {
            SetSprite(_npcPortrait, view.PartnerPortraitType, view.PartnerPortraitIndex);
            SetSprite(_playerPortrait, UWTexture.TextureTypes.HEADS, view.PlayerPortraitIndex);
        }

        /// <summary>The vine edges at the view's frame, all three heights alike (seg043_37F0_163).</summary>
        public void ApplyEdges(UWConversationView view)
        {
            for (int at = 0; at < UWScrollEdgeRules.ConversationRows; at++)
            {
                SetSprite(_edges[at], UWTexture.TextureTypes.SCRLEDGE,
                    UWScrollEdgeRules.GetConversationLeftImage(view.EdgeFrame));
                SetSprite(_edges[UWScrollEdgeRules.ConversationRows + at], UWTexture.TextureTypes.SCRLEDGE,
                    UWScrollEdgeRules.GetConversationRightImage(view.EdgeFrame));
            }
        }

        // ------------------------------------------------------------------
        // Trade areas
        // ------------------------------------------------------------------

        /// <summary>The traded things, their counts and the crosses of the marked ones.</summary>
        public void DrawTrade(UWConversationView view)
        {
            TradeVersionShown = view.TradeVersion;

            for (int slot = 0; slot < UWConversationTrade.SlotCount; slot++)
            {
                UWConversationView.TradeSlot npc = view.TradeSlotOf(true, slot);
                UWConversationView.TradeSlot player = view.TradeSlotOf(false, slot);

                SetTradeItem(_npcTradeImages[slot], s_npcTradeSlots[slot], npc.Item);
                SetTradeItem(_playerTradeImages[slot], s_playerTradeSlots[slot], player.Item);

                SetTradeCount(_npcTradeCounts[slot], npc.Count);
                SetTradeCount(_playerTradeCounts[slot], player.Count);

                _npcTradeCrossImages[slot].enabled = npc.Marked;
                _playerTradeCrossImages[slot].enabled = player.Marked;
            }
        }

        /// <summary>The image of a trade item, centred in its circle.</summary>
        private void SetTradeItem(Image image, (int X, int Y) slot, UWObject item)
        {
            UWTexture source = item != null ? (item.Icon ?? item.Texture) : null;

            if (source == null)
            {
                image.enabled = false;
                return;
            }

            SetSpriteFromTexture(image, source);

            (int X, int Y) place = UWConversationLayout.TradeItemPlace(slot, source.Width, source.Height);

            ((RectTransform)image.transform).anchoredPosition = new Vector2(place.X, -place.Y);
        }

        /// <summary>The count of a stack, like UWGameUI.SetStackLabel: small font,
        /// white, bold in the modern font. Nothing for a single piece.</summary>
        private void SetTradeCount(RawImage label, int count)
        {
            if (label == null)
                return;

            if (count <= 1)
            {
                UWTextLabel.Hide(label);
                return;
            }

            UWFont font = _data.GameData.Fonts.Get(UWFonts.FontType.Small);

            if (font == null)
                return;

            string text = count.ToString();

            UWTextLabel.Get(label).SetLine(font, text, text.Length * (font.Height + 2), Color.white, true, FilterMode.Point,
                FontStyle.Bold);
        }

        /// <summary>The slot under a screen point (UWConversationLayout.TradeSlotAt: only the slot square; the crosses beside
        /// the slots are only marks).</summary>
        public bool TryGetTradeSlotAt(Vector2 pointer, out bool npc, out int slot)
        {
            npc = false;
            slot = -1;

            // The 320 x 200 frame from its top left (UWUiFit.TryGetFramePoint).
            if (!UWUiFit.TryGetFramePoint(_frame, pointer, out float x, out float y))
                return false;

            slot = UWConversationLayout.TradeSlotAt(false, x, y);

            if (slot >= 0)
                return true;

            slot = UWConversationLayout.TradeSlotAt(true, x, y);
            npc = slot >= 0;

            return npc;
        }

        /// <summary>Never asked: the first game's scripts have no switch_pic, so no portrait waits (UWConversationView.
        /// PendingPicture).</summary>
        public void SwitchPartner(int portrait)
        {
            throw new System.NotSupportedException("The first game's conversations do not change the partner's portrait.");
        }

        /// <summary>The cross that shows a marked trade item - a plus in white, five pixels
        /// in size, like the marks in the template.</summary>
        private Sprite GetCrossSprite()
        {
            if (_crossSprite != null)
                return _crossSprite;

            Texture2D texture = new Texture2D(TradeCrossSize, TradeCrossSize, TextureFormat.RGBA32, false);
            texture.name = "UWClassicConversationRenderer trade cross";
            texture.filterMode = FilterMode.Point;

            Color32[] pixels = new Color32[TradeCrossSize * TradeCrossSize];
            int middle = TradeCrossSize / 2;

            for (int y = 0; y < TradeCrossSize; y++)
            {
                for (int x = 0; x < TradeCrossSize; x++)
                {
                    bool set = x == middle || y == middle;

                    pixels[(y * TradeCrossSize) + x] = set ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            _crossSprite = Sprite.Create(texture, new Rect(0f, 0f, TradeCrossSize, TradeCrossSize), new Vector2(0.5f, 0.5f), 1f);

            return _crossSprite;
        }

        /// <summary>Like UWGameUI.SetUiSprite: palette indices in the texture, colour in the shader.
        /// </summary>
        private void SetSprite(Image image, UWTexture.TextureTypes type, int index)
        {
            if (image == null || _data == null || _data.GameData.Textures == null)
                return;

            UWTexture source;

            try
            {
                source = _data.GameData.Textures.GetTextureByType(type, index);
            }
            catch
            {
                image.enabled = false;
                return;
            }

            SetSpriteFromTexture(image, source);
        }

        private void SetSpriteFromTexture(Image image, UWTexture source)
        {
            if (source == null)
            {
                image.enabled = false;
                return;
            }

            // Shared (UWIconCache): the sprite of every edge, portrait and trade item is not kept
            // behind with each change.
            Sprite sprite = UWIconCache.Sprite(source, _gameUi != null ? _gameUi.TextureFilterMode : FilterMode.Point);

            image.sprite = sprite;
            image.color = Color.white;
            UWIconPalette.Apply(image);
            ((RectTransform)image.transform).sizeDelta = new Vector2(sprite.texture.width, sprite.texture.height);
            image.enabled = true;
        }

        // ------------------------------------------------------------------
        // Setup
        // ------------------------------------------------------------------

        private void EnsureCanvas(UWConversationView view)
        {
            if (_canvas != null)
                return;

            // Fitted whole into the window, bars over and under it when narrow (UWUiFit).
            _canvas = UWUiKit.CreateClassicCanvas(_parent, "UW Conversation", UWUiSorting.ConversationScreen);

            // The same centred 320x200 frame as UWGameUI.BuildCanvas - so the
            // parts lie pixel-exactly on CONV.BYT.
            _frame = UWUiKit.CreateClassicFrame(_canvas.transform, "Frame");

            int[] edgeTops = UWClassicLayout.Conversation.EdgeTops;

            for (int at = 0; at < UWScrollEdgeRules.ConversationRows; at++)
            {
                _edges[at] = UWUiKit.CreateImageAt(_frame, "Edge left " + (at + 1), UWClassicLayout.Conversation.EdgeLeft, edgeTops[at]);
                _edges[UWScrollEdgeRules.ConversationRows + at] =
                    UWUiKit.CreateImageAt(_frame, "Edge right " + (at + 1), UWClassicLayout.Conversation.EdgeRight, edgeTops[at]);
            }

            // The strips start on the frame the counter stands at; it keeps running across
            // conversations, as dseg_5c99_A96 does.
            ApplyEdges(view);

            _npcPortrait = UWUiKit.CreateImageAt(_frame, "Portrait partner", UWClassicLayout.Conversation.NpcPortraitLeft,
                UWClassicLayout.Conversation.PortraitTop);
            _playerPortrait = UWUiKit.CreateImageAt(_frame, "Portrait player", UWClassicLayout.Conversation.PlayerPortraitLeft,
                UWClassicLayout.Conversation.PortraitTop);

            for (int slot = 0; slot < UWConversationTrade.SlotCount; slot++)
            {
                _npcTradeImages[slot] = UWUiKit.CreateImageAt(_frame, "Trade item partner " + (slot + 1), s_npcTradeSlots[slot].X, s_npcTradeSlots[slot].Y);
                _playerTradeImages[slot] = UWUiKit.CreateImageAt(_frame, "Trade item player " + (slot + 1), s_playerTradeSlots[slot].X, s_playerTradeSlots[slot].Y);

                _npcTradeCrossImages[slot] = UWUiKit.CreateImageAt(_frame, "Mark partner " + (slot + 1), s_npcTradeCrosses[slot].X, s_npcTradeCrosses[slot].Y);
                _playerTradeCrossImages[slot] = UWUiKit.CreateImageAt(_frame, "Mark player " + (slot + 1), s_playerTradeCrosses[slot].X, s_playerTradeCrosses[slot].Y);

                foreach (Image cross in new[] { _npcTradeCrossImages[slot], _playerTradeCrossImages[slot] })
                {
                    cross.sprite = GetCrossSprite();
                    cross.color = Color.white;
                    ((RectTransform)cross.transform).sizeDelta = new Vector2(TradeCrossSize, TradeCrossSize);
                }

                // The number one pixel right of the place corner, as in the backpack.
                _npcTradeCounts[slot] = UWUiKit.CreateRawImageAt(_frame, "Count partner " + (slot + 1), s_npcTradeSlots[slot].X + 1, s_npcTradeSlots[slot].Y);
                _playerTradeCounts[slot] = UWUiKit.CreateRawImageAt(_frame, "Count player " + (slot + 1), s_playerTradeSlots[slot].X + 1, s_playerTradeSlots[slot].Y);
            }

            _npcNameImage = UWUiKit.CreateRawImageAt(_frame, "Name partner", UWClassicLayout.Conversation.NpcNameLeft, UWClassicLayout.Conversation.NameTop);
            _playerNameImage = UWUiKit.CreateRawImageAt(_frame, "Name player", UWClassicLayout.Conversation.PlayerNameLeft, UWClassicLayout.Conversation.NameTop);

            // Parchment and scroll: one clipping area each, so that nothing reaches over the edge.
            RectTransform historyArea = CreateArea("History", UWClassicLayout.Conversation.HistoryLeft, UWClassicLayout.Conversation.HistoryTop,
                UWClassicLayout.Conversation.HistoryWidth, UWClassicLayout.Conversation.HistoryHeight);
            _historyImage = UWUiKit.CreateRawImageAt(historyArea, "Text", 0, 0);

            RectTransform choiceArea = CreateArea("Answers", UWClassicLayout.Conversation.ChoicesLeft, UWClassicLayout.Conversation.ChoicesTop,
                UWClassicLayout.Conversation.ChoicesWidth, UWClassicLayout.Conversation.ChoicesHeight);
            _choiceImage = UWUiKit.CreateRawImageAt(choiceArea, "Text", 0, 0);
        }

        /// <summary>An area with clipping - whatever reaches beyond it is not drawn.
        /// </summary>
        private RectTransform CreateArea(string name, int left, int top, int width, int height)
        {
            RectTransform rect = UWUiKit.CreateClipArea(_frame, name, UWUiKit.TopLeft);
            UWUiKit.SetRect(rect, left, -top, width, height);

            return rect;
        }
    }
}
