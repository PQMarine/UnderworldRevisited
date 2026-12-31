using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC CONVERSATION PICTURE (IUWConversationPicture), as uw2 conv/CONVERSE.C draws it: BYT.ARK's
    /// screen 2 over the game screen, but for the right panel, which stays; the portraits and names, the parchment, the
    /// answers' scroll and the six trade slots a side over it. It hangs on the classic screen's frame and is hidden with it,
    /// so in the modern scheme it is drawn unseen and stands there when the scheme changes. The names, heads and things it
    /// has made are the modern window's too (UWConversationArtUw2).
    /// </summary>
    public sealed class UWClassicConversationRendererUw2 : IUWConversationPicture
    {
        private const int ScreenHeight = UWClassicLayout.Screen.Height;

        private readonly UWSceneObjects _scene;

        private DataImport _data;

        private RectTransform _frame;

        /// <summary>Changes with a portrait (switch_pic).</summary>
        public int PortraitVersion { get; private set; }

        /// <summary>The names on the screen: switch_pic changes the partner's.</summary>
        public string ShownPartnerName { get; private set; } = string.Empty;

        public string ShownPlayerName { get; private set; } = string.Empty;

        private readonly Dictionary<int, Texture2D> _speakerHeads = new Dictionary<int, Texture2D>();

        private readonly List<RawImage> _pieces = new List<RawImage>();

        private RawImage _npcPortrait;

        private RawImage _playerPortrait;

        private RawImage _npcName;

        private RawImage _playerName;

        private RawImage _history;

        private RawImage _answers;

        private readonly RawImage[] _leftEdges = new RawImage[UWScrollEdgeRules.ConversationRows];

        private readonly RawImage[] _rightEdges = new RawImage[UWScrollEdgeRules.ConversationRows];

        private readonly Dictionary<int, Texture2D> _edgePictures = new Dictionary<int, Texture2D>();

        /// <summary>The history and the answers, drawn as in the first game.</summary>
        public UWClassicConversationText Text { get; private set; }

        private readonly RawImage[] _slots = new RawImage[2 * UWConversationTrade.SlotCountUw2];

        private readonly RawImage[] _counts = new RawImage[2 * UWConversationTrade.SlotCountUw2];

        private readonly RawImage[] _marks = new RawImage[2 * UWConversationTrade.SlotCountUw2];

        private readonly Dictionary<int, Texture2D> _itemPictures = new Dictionary<int, Texture2D>();

        private Texture2D _markOn;

        private Texture2D _markOff;

        /// <summary>The trade's version the slots show, -1 for none.</summary>
        public int TradeVersionShown { get; private set; } = -1;

        public UWClassicConversationRendererUw2(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWFont Font => _data.GameData.Fonts != null ? _data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;

        /// <summary>A conversation opens: the screen's pieces (built once), the edges at the view's frame, the partner's head
        /// and both names.</summary>
        public void Open(DataImport data, UWConversationView view, UWNpc partner, int slot)
        {
            _data = data;

            if (_pieces.Count == 0)
            {
                _frame = _scene.Uw2.Screen.ClassicScreen.Frame;
                Build();
            }

            TradeVersionShown = -1;
            Text = new UWClassicConversationText(view, data.GameData.Palettes, _frame, _history, _answers);

            foreach (RawImage piece in _pieces)
                piece.gameObject.SetActive(true);

            ShowPartner(partner != null ? partner.WhoAmI : slot, partner != null ? partner.ID & UWClassicLayoutUw2.Conversation.ClassMask : 0);
            ShowNames(view);
            ApplyEdges(view);
        }

        /// <summary>The conversation is over: the pieces go.</summary>
        public void Close()
        {
            foreach (RawImage piece in _pieces)
                piece.gameObject.SetActive(false);
        }

        // ------------------------------------------------- Drawing

        /// <summary>A screen point as the 320x200 screen's column and row (y up from the bottom), for the trade slots; false off the
        /// frame.</summary>
        private bool Point(Vector2 screen, out int x, out int y)
        {
            x = 0;
            y = 0;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame, screen, null, out Vector2 local))
                return false;

            x = Mathf.FloorToInt(local.x + (UWClassicLayout.Screen.Width / 2f));
            y = Mathf.FloorToInt(local.y + (ScreenHeight / 2f));

            return true;
        }

        private Color32 Palette(int index)
        {
            return UWColourVision.Apply(UWScreenUi.GetColour(_data.GameData.Palettes, UWScreensUw2.PaletteOf(UWScreensUw2.ScreenEnum.Conversation), index));
        }

        /// <summary>draw_conv_edges: three tiles a side in the same frame.</summary>
        public void ApplyEdges(UWConversationView view)
        {
            for (int at = 0; at < UWScrollEdgeRules.ConversationRows; at++)
            {
                UWScreenUi.SetTexture(_leftEdges[at], Edge(UWScrollEdgeRules.GetConversationLeftImage(view.EdgeFrame)));
                UWScreenUi.SetTexture(_rightEdges[at], Edge(UWScrollEdgeRules.GetConversationRightImage(view.EdgeFrame)));
            }
        }

        private Texture2D Edge(int picture)
        {
            if (!_edgePictures.TryGetValue(picture, out Texture2D edgePicture))
            {
                edgePicture = Opaque(UWTexture.TextureTypes.SCRLEDGE, picture);
                _edgePictures[picture] = edgePicture;
            }

            return edgePicture;
        }

        // ------------------------------------------------- Names and portraits

        private void ShowNames(UWConversationView view)
        {
            UWFont font = Font;
            UWPlayerRecordUw2 file = _scene.Session.PlayerState.Record.FileUw2;
            string player = file != null ? file.Name : UWPlayerRecordUw2.NoSaveName;
            Color32 ink = Palette(UWClassicLayoutUw2.Conversation.NameInk);

            if (font == null)
                return;

            ShownPartnerName = view.PartnerName;
            ShownPlayerName = player;
            ShowName(_npcName, view.PartnerName, UWClassicLayoutUw2.Conversation.NpcNameLeft, ink, font);

            int width = font.MeasureText(player, 0, UWFontRenderer.CharacterSpacing);

            ShowName(_playerName, player, UWClassicLayoutUw2.Conversation.PlayerNameRight - width, ink, font);

            if (file != null)
                SetPicture(_playerPortrait, UWTexture.TextureTypes.HEADS, file.BodyPortrait);
        }

        private static void ShowName(RawImage image, string name, int left, Color32 ink, UWFont font)
        {
            if (string.IsNullOrEmpty(name))
            {
                UWTextLabel.Hide(image);

                return;
            }

            UWTextLabel.Get(image).SetLine(font, name, UWTextRaster.TightWidth(font, name), ink, false, FilterMode.Point);
            image.rectTransform.anchoredPosition = new Vector2(left, image.rectTransform.anchoredPosition.y);
        }

        /// <summary>strt_converse: the whoami's head of CHARHEAD.GR, else the class's of GHED.GR, else GHED.GR's
        /// first.</summary>
        private void ShowPartner(int whoami, int npcClass)
        {
            if (whoami > 0 && SetPicture(_npcPortrait, UWTexture.TextureTypes.CHARHEAD, whoami - 1))
                return;

            if (!SetPicture(_npcPortrait, UWTexture.TextureTypes.GHED, npcClass))
                SetPicture(_npcPortrait, UWTexture.TextureTypes.GHED, 0);
        }

        /// <summary>switch_pic: another portrait and name. A number below 0x100 is a whoami, else a generic
        /// head.</summary>
        public void SwitchPartner(int portrait)
        {
            if (portrait < UWTalkRules.GenericFirstSlot)
            {
                ShowPartner(portrait, 0);
                ShownPartnerName = _scene.Session.Texts.Block(UWConversations.PartnerNameStringBlock, UWConversations.GetPartnerNameIndex(portrait), string.Empty);

                if (Font != null)
                    ShowName(_npcName, ShownPartnerName, UWClassicLayoutUw2.Conversation.NpcNameLeft, Palette(UWClassicLayoutUw2.Conversation.NameInk), Font);
            }
            else
                ShowPartner(0, portrait - UWTalkRules.GenericFirstSlot);
        }

        public Texture2D PortraitPicture(bool player)
        {
            return (player ? _playerPortrait : _npcPortrait).texture as Texture2D;
        }

        /// <summary>The head switch_pic shows for this number, for the modern history.</summary>
        public Texture2D SpeakerPortrait(int picture)
        {
            if (_speakerHeads.TryGetValue(picture, out Texture2D head))
                return head;

            bool person = picture < UWTalkRules.GenericFirstSlot;

            head = person && picture > 0 ? Opaque(UWTexture.TextureTypes.CHARHEAD, picture - 1) : null;

            if (head == null)
                head = Opaque(UWTexture.TextureTypes.GHED, person ? 0 : picture - UWTalkRules.GenericFirstSlot)
                    ?? Opaque(UWTexture.TextureTypes.GHED, 0);

            _speakerHeads[picture] = head;

            return head;
        }

        /// <summary>A picture drawn opaque, as show and the screen's own are: colour 0 is black here, not a hole. Null
        /// when it is missing.</summary>
        private Texture2D Opaque(UWTexture.TextureTypes type, int index)
        {
            UWTexture picture = _data.GameData.Textures != null ? _data.GameData.Textures.Find(type, index) : null;

            // An empty entry has no portrait here (the second game's CHARHEAD fills its empty ones with a whole picture).
            if (!UWTexture.IsUsable(picture) || picture.IsEmptyEntry)
                return null;

            byte[] rgba = UWUploadPixels.FromTextureWhole(picture, UWColourVision.Filter, false);

            return UWTextureFactory.Upload(rgba, picture.Width, picture.Height, FilterMode.Point, TextureWrapMode.Clamp, "UW2 conversation " + type + " " + index);
        }

        private bool SetPicture(RawImage image, UWTexture.TextureTypes type, int index)
        {
            Texture2D old = image.texture as Texture2D;
            Texture2D picture = Opaque(type, index);

            if (picture == null)
                return false;

            if (old != null)
                Object.Destroy(old);

            UWScreenUi.SetTexture(image, picture);
            PortraitVersion++;

            return true;
        }

        // ------------------------------------------------- The trade

        private static int SlotLeft(bool player, int slot)
        {
            return (player ? UWClassicLayoutUw2.Conversation.PlayerSlotLeft : UWClassicLayoutUw2.Conversation.NpcSlotLeft)
                + ((slot & 1) * UWClassicLayoutUw2.Conversation.SlotColumnStep);
        }

        private static int SlotTopY(int slot)
        {
            return UWClassicLayoutUw2.Conversation.SlotTopY - ((slot / 2) * UWClassicLayoutUw2.Conversation.SlotRowStep);
        }

        /// <summary>The slot under a screen point: play_slot_hit_abs, npc_slot_hit_abs.</summary>
        public bool TryGetTradeSlotAt(Vector2 pointer, out bool npc, out int slot)
        {
            npc = false;
            slot = -1;

            if (_frame == null || !Point(pointer, out int x, out int y))
                return false;

            slot = SlotAt(true, x, y);

            if (slot >= 0)
                return true;

            slot = SlotAt(false, x, y);
            npc = slot >= 0;

            return npc;
        }

        private static int SlotAt(bool player, int x, int y)
        {
            for (int slot = 0; slot < UWConversationTrade.SlotCountUw2; slot++)
            {
                int left = SlotLeft(player, slot);
                int top = SlotTopY(slot);

                if (x >= left && x <= left + UWClassicLayoutUw2.Conversation.SlotSize
                    && y <= top && y >= top - UWClassicLayoutUw2.Conversation.SlotSize)
                    return slot;
            }

            return -1;
        }

        /// <summary>drawTradeSlot and showSelection: both sides' things, counts and marks.</summary>
        public void DrawTrade(UWConversationView view)
        {
            TradeVersionShown = view.TradeVersion;

            for (int slot = 0; slot < UWConversationTrade.SlotCountUw2; slot++)
            {
                DrawSlot(view, false, slot);
                DrawSlot(view, true, slot);
            }
        }

        private void DrawSlot(UWConversationView view, bool player, int slot)
        {
            UWConversationView.TradeSlot tradeSlot = view.TradeSlotOf(!player, slot);
            int at = (player ? UWConversationTrade.SlotCountUw2 : 0) + slot;
            Texture2D picture = tradeSlot.Item != null ? ItemPicture(tradeSlot.Item.ID) : null;

            if (picture != null)
                UWScreenUi.SetTexture(_slots[at], picture);
            else
                _slots[at].enabled = false;

            UWFont small = _data.GameData.Fonts != null ? _data.GameData.Fonts.Get(UWFonts.FontType.Small) : null;

            if (tradeSlot.Count > 1 && small != null)
            {
                string count = tradeSlot.Count.ToString();

                UWTextLabel.Get(_counts[at]).SetLine(small, count, UWTextRaster.TightWidth(small, count), Palette(UWClassicLayoutUw2.Conversation.CountInk), false, FilterMode.Point);
            }
            else
                UWTextLabel.Hide(_counts[at]);

            UWScreenUi.SetTexture(_marks[at], tradeSlot.Marked ? _markOn : _markOff);
        }

        /// <summary>A thing's picture on a slot, null for none.</summary>
        public Texture2D ItemPicture(int id)
        {
            if (!_itemPictures.TryGetValue(id, out Texture2D picture))
            {
                picture = UWScreenUi.BuildObjectPicture(_data.GameData.Textures, id);
                _itemPictures[id] = picture;
            }

            return picture;
        }

        /// <summary>showSelection's cross, three wide and four high: its top pixel, its upper bar, its lower bar and
        /// its foot; off everything in colour 1.</summary>
        private Texture2D Mark(bool on)
        {
            int bar = on ? UWClassicLayoutUw2.Conversation.MarkLit : UWClassicLayoutUw2.Conversation.MarkOff;
            int side = on ? UWClassicLayoutUw2.Conversation.MarkLitSide : UWClassicLayoutUw2.Conversation.MarkOff;
            int top = on ? UWClassicLayoutUw2.Conversation.MarkLitTop : UWClassicLayoutUw2.Conversation.MarkOff;
            Color32 clear = new Color32(0, 0, 0, 0);

            return UWTextureFactory.FromColours(new[]
            {
                clear, Palette(bar), clear,
                Palette(bar), Palette(bar), Palette(bar),
                Palette(side), Palette(bar), Palette(side),
                clear, Palette(top), clear
            }, 3, 4, FilterMode.Point, TextureWrapMode.Clamp, "UW2 trade mark");
        }

        // ------------------------------------------------- Setup

        private RawImage Piece(string name, int left, int top)
        {
            RawImage image = UWUiKit.CreateRawImageAt(_frame, name, left, top);

            image.raycastTarget = false;
            _pieces.Add(image);

            return image;
        }

        private void Build()
        {
            Texture2D screen = Opaque(UWTexture.TextureTypes.CONV, 0);

            BackPiece("Conversation left", screen, 0, 0, UWClassicLayoutUw2.Conversation.PanelLeft, ScreenHeight);
            BackPiece("Conversation bottom", screen, UWClassicLayoutUw2.Conversation.PanelLeft, UWClassicLayoutUw2.Conversation.PanelBottom,
                UWClassicLayout.Screen.Width - UWClassicLayoutUw2.Conversation.PanelLeft, ScreenHeight - UWClassicLayoutUw2.Conversation.PanelBottom);

            _npcPortrait = Piece("Portrait partner", UWClassicLayoutUw2.Conversation.NpcPortraitLeft, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.PortraitY);
            _playerPortrait = Piece("Portrait player", UWClassicLayoutUw2.Conversation.PlayerPortraitLeft, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.PortraitY);
            _npcName = Piece("Name partner", UWClassicLayoutUw2.Conversation.NpcNameLeft, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.NpcNameY);
            _playerName = Piece("Name player", 0, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.PlayerNameY);

            for (int at = 0; at < UWScrollEdgeRules.ConversationRows; at++)
            {
                int top = ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.EdgeFirstY + (at * UWClassicLayoutUw2.Conversation.EdgeHeight);

                _leftEdges[at] = Piece("Edge left " + at, UWClassicLayoutUw2.Conversation.EdgeLeft, top);
                _rightEdges[at] = Piece("Edge right " + at, UWClassicLayoutUw2.Conversation.EdgeRight, top);
            }

            _markOn = Mark(true);
            _markOff = Mark(false);

            for (int slot = 0; slot < UWConversationTrade.SlotCountUw2; slot++)
            {
                foreach (bool player in new[] { false, true })
                {
                    int at = (player ? UWConversationTrade.SlotCountUw2 : 0) + slot;
                    int left = SlotLeft(player, slot);
                    int top = ScreenHeight - 1 - SlotTopY(slot);
                    int mark = ((slot & 1) != 0 ? UWClassicLayoutUw2.Conversation.MarkRightColumn : UWClassicLayoutUw2.Conversation.MarkLeftColumn)
                        + (player ? UWClassicLayoutUw2.Conversation.MarkPlayerStep : 0);

                    _slots[at] = Piece("Slot " + at, left, top);
                    _counts[at] = Piece("Count " + at, left + UWClassicLayoutUw2.Conversation.CountRight, top + UWClassicLayoutUw2.Conversation.CountDown);

                    // The cross's middle bar lies on the mark's row, its top two rows over it.
                    _marks[at] = Piece("Mark " + at, mark - 1, ScreenHeight - 1 - (UWClassicLayoutUw2.Conversation.MarkTopY - ((slot / 2) * UWClassicLayoutUw2.Conversation.SlotRowStep)) - 2);
                }
            }

            _history = Piece("History", UWClassicLayoutUw2.Conversation.HistoryLeft, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.HistoryTopY);
            _answers = Piece("Answers", UWClassicLayoutUw2.Conversation.AnswersLeft, ScreenHeight - 1 - UWClassicLayoutUw2.Conversation.AnswersTopRow);
        }

        /// <summary>A rectangle of the screen's picture, top-left at (left, top).</summary>
        private void BackPiece(string name, Texture2D screen, int left, int top, int width, int height)
        {
            RawImage image = Piece(name, left, top);

            image.texture = screen;
            image.enabled = true;
            image.rectTransform.sizeDelta = new Vector2(width, height);
            image.uvRect = new Rect((float)left / screen.width, (float)(screen.height - top - height) / screen.height,
                (float)width / screen.width, (float)height / screen.height);
        }
    }
}
