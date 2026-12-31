#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CONVERSATION IN THE ORIGINAL'S LOOK PER GAME: where the modern conversation (UWModernConversation, the
    /// original look) lays its pieces and draws on them - every place in the block's pixels from its top-left corner,
    /// which is the top piece's.
    ///
    /// THE FIRST GAME: CONV.BYT's pieces (UWConversationArtBuilder.BuildHeader, BuildParchment; the top from x 43): the
    /// name plates, the portraits' frames and the two trade areas of 2 x 2, the history's parchment under them and an
    /// answers' parchment of its own with the message scroll's knob rollers; the names' colour the sample's.
    ///
    /// THE SECOND GAME: BYT.ARK screen 2's pieces (BuildHeaderUw2, BuildParchmentUw2, BuildAnswersUw2; the top from x 0):
    /// the two portrait boxes, the trade grids of 2 x 3 between them and the name bars - the partner's under the grids,
    /// the player's above them, right-aligned -, the history's parchment and the answers' scroll the block's width under
    /// it; the inks the screen's palette colours (spec_col).
    /// </summary>
    public sealed class UWConversationLook
    {
        /// <summary>The block's width and the top piece's rows.</summary>
        public int Width { get; private set; }

        public int HeaderRows { get; private set; }

        /// <summary>The history's parchment: its left, top and rows.</summary>
        public int ParchmentX { get; private set; }

        public int ParchmentTop { get; private set; }

        public int ParchmentRows { get; private set; }

        /// <summary>The answers' piece: its left, top and rows (always this high, the answers' text made to fit).</summary>
        public int AnswersX { get; private set; }

        public int AnswersTop { get; private set; }

        public int AnswersRows { get; private set; }

        /// <summary>The answers' piece's width where it is not the parchment's (the second game's scroll; -1 the first game's).</summary>
        public int AnswersWidth { get; private set; } = -1;

        /// <summary>The answers' text: its first row, the rows kept free under it, its left and width.</summary>
        public int AnswerTextTop { get; private set; }

        public int AnswerBottom { get; private set; }

        public int AnswerTextX { get; private set; }

        public int AnswerTextWidth { get; private set; }

        /// <summary>The history's text on the parchment.</summary>
        public int TextX { get; private set; }

        public int TextTop { get; private set; }

        public int TextWidth { get; private set; }

        public int TextRows { get; private set; }

        /// <summary>The names (the partner's first): left, top, width, and whether one stands right-aligned.</summary>
        public int[] NameX { get; private set; } = Array.Empty<int>();

        public int[] NameTop { get; private set; } = Array.Empty<int>();

        public int NameWidth { get; private set; }

        public bool[] NameRight { get; private set; } = Array.Empty<bool>();

        /// <summary>The portraits' top-left corners (the partner's first).</summary>
        public int[] PortraitX { get; private set; } = Array.Empty<int>();

        public int PortraitTop { get; private set; }

        /// <summary>The trade slots' top-left corners, the partner's first, and their size.</summary>
        public (int X, int Y)[] Slots { get; private set; } = Array.Empty<(int X, int Y)>();

        public int SlotSize { get; private set; }

        /// <summary>The text's colours are the game's (UWConversationMeasures.Colour).</summary>
        public UWConversationMeasures Measures { get; private set; } = UWConversationMeasures.Uw1;

        /// <summary>The names' colour: a fixed one (the first game's sample), or the palette's index (the second game's
        /// ink).</summary>
        private UWColor32 _nameColour;

        private int _nameInk = -1;

        public UWColor32 NameColour(UWPalettes palettes)
        {
            if (_nameInk < 0)
                return _nameColour;

            UWPalette? palette = palettes != null ? palettes.GetPalette(0) : null;
            UWColor32 colour = palette != null ? palette.GetUWColor(_nameInk) : _nameColour;

            return new UWColor32(colour.R, colour.G, colour.B, 255);
        }

        public static UWConversationLook Of(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).Conversation;
        }

        /// <summary>The first game's: the numbers UWModernConversation kept as constants until step 3b.</summary>
        public static readonly UWConversationLook Uw1 = BuildUw1();

        private static UWConversationLook BuildUw1()
        {
            int left = UWClassicLayout.Conversation.HeaderLeft;
            int parchmentX = UWClassicLayout.Conversation.ParchmentLeft - left;
            int answersTop = UWClassicLayout.Conversation.ParchmentTop + UWClassicLayout.Conversation.ParchmentHeight - 2;
            (int X, int Y)[] slots = new (int X, int Y)[UWClassicLayout.Conversation.NpcTradeSlots.Length + UWClassicLayout.Conversation.PlayerTradeSlots.Length];
            int at = 0;

            foreach ((int X, int Y) slot in UWClassicLayout.Conversation.NpcTradeSlots)
                slots[at++] = (slot.X - left, slot.Y);

            foreach ((int X, int Y) slot in UWClassicLayout.Conversation.PlayerTradeSlots)
                slots[at++] = (slot.X - left, slot.Y);

            return new UWConversationLook
            {
                Width = UWClassicLayout.Conversation.HeaderWidth,
                HeaderRows = UWClassicLayout.Conversation.HeaderHeight,
                ParchmentX = parchmentX,
                ParchmentTop = UWClassicLayout.Conversation.ParchmentTop,
                ParchmentRows = UWClassicLayout.Conversation.ParchmentHeight,
                AnswersX = parchmentX,
                AnswersTop = answersTop,
                AnswersRows = AnswersRowsFixed,
                AnswerTextTop = answersTop + 7,
                AnswerBottom = 8,
                AnswerTextX = UWClassicLayout.Conversation.HistoryLeft - left,
                AnswerTextWidth = UWClassicLayout.Conversation.HistoryWidth,
                TextX = UWClassicLayout.Conversation.HistoryLeft - left,
                TextTop = UWClassicLayout.Conversation.HistoryTop,
                TextWidth = UWClassicLayout.Conversation.HistoryWidth,
                TextRows = UWClassicLayout.Conversation.HistoryHeight,
                NameX = new[] { UWClassicLayout.Conversation.NpcNameLeft - left, UWClassicLayout.Conversation.PlayerNameLeft - left },
                NameTop = new[] { 1, 1 },
                NameWidth = UWClassicLayout.Conversation.NameWidth,
                NameRight = new[] { false, false },
                PortraitX = new[] { UWClassicLayout.Conversation.NpcPortraitLeft - left, UWClassicLayout.Conversation.PlayerPortraitLeft - left },
                PortraitTop = UWClassicLayout.Conversation.PortraitTop,
                Slots = slots,
                SlotSize = UWClassicLayout.Conversation.TradeSlotSize,
                _nameColour = UWClassicLayout.Conversation.NameColour
            };
        }

        /// <summary>The answers' piece's rows on both games: always the same size. The second game's scroll is made as high,
        /// its plain middle repeated, so the answers have the same room.</summary>
        public const int AnswersRowsFixed = 52;

        /// <summary>The second game's: BYT.ARK screen 2's places (UWClassicLayoutUw2.Conversation), the block from the top's
        /// x 0.</summary>
        public static readonly UWConversationLook Uw2 = BuildUw2();

        private static UWConversationLook BuildUw2()
        {
            UWRectInt parchment = UWClassicLayoutUw2.Conversation.Parchment;
            int width = UWClassicLayoutUw2.Conversation.Header.Width;
            int answersTop = parchment.Y + parchment.Height;
            int slotsASide = UWConversationTrade.SlotCountUw2;
            (int X, int Y)[] slots = new (int X, int Y)[2 * slotsASide];
            int slotTop = UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Conversation.SlotTopY;

            for (int slot = 0; slot < slotsASide; slot++)
            {
                int x = (slot % 2) * UWClassicLayoutUw2.Conversation.SlotColumnStep;
                int y = slotTop + ((slot / 2) * UWClassicLayoutUw2.Conversation.SlotRowStep);

                slots[slot] = (UWClassicLayoutUw2.Conversation.NpcSlotLeft + x, y);
                slots[slotsASide + slot] = (UWClassicLayoutUw2.Conversation.PlayerSlotLeft + x, y);
            }

            return new UWConversationLook
            {
                Width = width,
                HeaderRows = UWClassicLayoutUw2.Conversation.Header.Height,
                ParchmentX = parchment.X,
                ParchmentTop = parchment.Y,
                ParchmentRows = parchment.Height,
                AnswersX = 0,
                AnswersTop = answersTop,
                AnswersRows = AnswersRowsFixed,
                AnswersWidth = width,
                // menu_scroll's first row is the scroll's third (169 on the screen, the scroll from 167).
                AnswerTextTop = answersTop + 3,
                AnswerBottom = 4,
                AnswerTextX = UWClassicLayoutUw2.Conversation.AnswerClickLeft,
                AnswerTextWidth = width - (2 * UWClassicLayoutUw2.Conversation.AnswerClickLeft),
                TextX = UWClassicLayoutUw2.Conversation.HistoryLeft,
                TextTop = UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Conversation.HistoryTopY,
                TextWidth = UWClassicLayoutUw2.Conversation.HistoryWidth,
                TextRows = UWClassicLayoutUw2.Conversation.HistoryLines * UWClassicLayoutUw2.Conversation.LineHeight,
                // The partner's name in the bar under the grids from 0x47, the player's in the bar above them ending before
                // 0xA4 (strt_converse); a row under each bar's outline.
                NameX = new[] { UWClassicLayoutUw2.Conversation.NpcNameLeft, UWClassicLayoutUw2.Conversation.PlayerNameRight - NameWidthUw2 },
                NameTop = new[] { UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Conversation.NpcNameY - 1, 1 },
                NameWidth = NameWidthUw2,
                NameRight = new[] { false, true },
                PortraitX = new[] { UWClassicLayoutUw2.Conversation.NpcPortraitLeft, UWClassicLayoutUw2.Conversation.PlayerPortraitLeft },
                PortraitTop = UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Conversation.PortraitY,
                Slots = slots,
                SlotSize = UWClassicLayoutUw2.Conversation.SlotSize,
                Measures = UWConversationMeasures.Uw2,
                _nameInk = UWClassicLayoutUw2.Conversation.NameInk
            };
        }

        /// <summary>The second game's name bars' room: from 0x47 to the grids' right edge.</summary>
        public const int NameWidthUw2 = 92;

        /// <summary>
        /// THE SECOND GAME'S BLOCK IN CLASSIC WIDE (as the first game's block over the wide view): the full block is 214
        /// rows, the frame 200 - so the parchment is lower, WideParchmentRows, its history a few lines shorter, and the
        /// answers' scroll as high as in the block (52 rows) right under it; no scaling, the frame's pixels.
        /// </summary>
        public static readonly UWConversationLook Uw2Wide = BuildUw2Wide();

        /// <summary>The parchment's rows in the second game's Classic Wide block.</summary>
        public const int WideParchmentRows = 70;

        private static UWConversationLook BuildUw2Wide()
        {
            UWConversationLook look = BuildUw2();
            int shorter = look.ParchmentRows - WideParchmentRows;

            look.ParchmentRows = WideParchmentRows;
            look.TextRows -= shorter;
            look.AnswersTop -= shorter;
            look.AnswerTextTop -= shorter;

            return look;
        }
    }
}
