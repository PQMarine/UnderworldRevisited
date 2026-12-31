#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE GAME'S MEASURES AND INKS OF THE CONVERSATION'S TEXT: the parchment and the answers' scroll as their text needs
    /// them, the rows a click chooses, the digit keys and the palette's colours. The places are the classic screen's
    /// (UWClassicLayout.Conversation, UWClassicLayoutUw2.Conversation); one per game, handed out by its table
    /// (IUWClassicLayout.ConversationMeasures).
    ///
    /// The rows count from the screen's top.
    /// </summary>
    public sealed class UWConversationMeasures
    {
        private UWConversationMeasures(int historyWidth, int historyHeight, int answersWidth, int answersTop, int answersHeight,
            int answerClickLeft, int answerClickRight, int typedAnswerWidth, int choiceKeys, int npcInk, int playerInk, int narratorInk,
            int moreInk)
        {
            HistoryWidth = historyWidth;
            HistoryHeight = historyHeight;
            AnswersWidth = answersWidth;
            AnswersTop = answersTop;
            AnswersHeight = answersHeight;
            AnswerClickLeft = answerClickLeft;
            AnswerClickRight = answerClickRight;
            TypedAnswerWidth = typedAnswerWidth;
            ChoiceKeys = choiceKeys;
            _npcInk = npcInk;
            _playerInk = playerInk;
            _narratorInk = narratorInk;
            _moreInk = moreInk;
        }

        /// <summary>The first game's: CONV.BYT's parchment, the answers in the message scroll.</summary>
        public static readonly UWConversationMeasures Uw1 = new UWConversationMeasures(
            historyWidth: UWClassicLayout.Conversation.HistoryWidth,
            historyHeight: UWClassicLayout.Conversation.HistoryHeight,
            answersWidth: UWClassicLayout.Conversation.ChoicesWidth,
            answersTop: UWClassicLayout.Conversation.ChoicesTop,
            answersHeight: UWClassicLayout.Conversation.ChoicesHeight,
            answerClickLeft: UWClassicLayout.Conversation.AnswerClickLeft,
            answerClickRight: UWClassicLayout.Conversation.AnswerClickRight,
            typedAnswerWidth: UWClassicLayout.Conversation.TypedAnswerWidth,
            choiceKeys: UWClassicLayout.Conversation.ChoiceKeys,
            npcInk: UWClassicLayout.Conversation.NpcInk,
            playerInk: UWClassicLayout.Conversation.PlayerInk,
            narratorInk: UWClassicLayout.Conversation.NarratorInk,
            moreInk: UWClassicLayout.Conversation.MoreInk);

        /// <summary>The second game's: BYT.ARK's screen 2.</summary>
        public static readonly UWConversationMeasures Uw2 = new UWConversationMeasures(
            historyWidth: UWClassicLayoutUw2.Conversation.HistoryWidth,
            historyHeight: UWClassicLayoutUw2.Conversation.HistoryLines * UWClassicLayoutUw2.Conversation.LineHeight,
            answersWidth: UWClassicLayoutUw2.Conversation.AnswersWidth,
            answersTop: UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Conversation.AnswersTopRow,
            answersHeight: UWClassicLayoutUw2.Conversation.AnswersTopRow,
            answerClickLeft: UWClassicLayoutUw2.Conversation.AnswerClickLeft,
            answerClickRight: UWClassicLayoutUw2.Conversation.AnswerClickRight,
            typedAnswerWidth: UWClassicLayoutUw2.Conversation.TypedAnswerWidth,
            choiceKeys: UWClassicLayoutUw2.Conversation.ChoiceKeys,
            npcInk: UWClassicLayoutUw2.Conversation.NpcInk,
            playerInk: UWClassicLayoutUw2.Conversation.PlayerInk,
            narratorInk: UWClassicLayoutUw2.Conversation.NarratorInk,
            moreInk: UWClassicLayoutUw2.Conversation.MoreInk);

        // ------------------------------------------------- The parchment

        /// <summary>The width a line of the history wraps to.</summary>
        public int HistoryWidth { get; }

        public int HistoryHeight { get; }

        /// <summary>How many lines the parchment holds in this font: thirteen in font5x6p, never fewer than two.</summary>
        public int HistoryCapacity(UWFont font)
        {
            return Math.Max(2, HistoryHeight / LineHeight(font));
        }

        // ------------------------------------------------- The answers' scroll

        /// <summary>The width an answer and a look's text wrap to.</summary>
        public int AnswersWidth { get; }

        /// <summary>The scroll's first row and how many it has.</summary>
        public int AnswersTop { get; }

        public int AnswersHeight { get; }

        /// <summary>The first and the last column a click chooses an answer in (conv_play_menu's region).</summary>
        public int AnswerClickLeft { get; }

        public int AnswerClickRight { get; }

        /// <summary>The scroll's width as wdialog reckons it for the typed answer: from its left edge to where a line
        /// ends.</summary>
        public int TypedAnswerWidth { get; }

        /// <summary>The digit keys that choose an answer in the classic scheme: PLAYER.C binds '1' to '4' to conv_play_menu in
        /// the first game, '1' to '5' in the second; further answers need a click.</summary>
        public int ChoiceKeys { get; }

        /// <summary>How many lines the scroll holds: five in font5x6p.</summary>
        public int AnswersCapacity(UWFont font)
        {
            return UWMessageLogModel.CapacityOf(font, AnswersHeight);
        }

        public static int LineHeight(UWFont font)
        {
            return font.Height + UWTextLayout.LineSpacing;
        }

        // ------------------------------------------------- The inks

        private readonly int _npcInk;

        private readonly int _playerInk;

        private readonly int _narratorInk;

        private readonly int _moreInk;

        /// <summary>The palette's index of a line's colour: the scroll's own ink for the partner, the colour codes 1 and 2 the
        /// scripts print the player and the narrator in, scroll_more's for [MORE].</summary>
        public int Ink(UWConversationLayout.RoleEnum role)
        {
            switch (role)
            {
                case UWConversationLayout.RoleEnum.Player:
                    return _playerInk;
                case UWConversationLayout.RoleEnum.Narrator:
                    return _narratorInk;
                case UWConversationLayout.RoleEnum.Ui:
                    return _moreInk;
                default:
                    return _npcInk;
            }
        }

        /// <summary>A line's colour from palette 0, the conversation's in both games; white without a palette.</summary>
        public UWColor32 Colour(UWPalettes? palettes, UWConversationLayout.RoleEnum role)
        {
            if (palettes == null)
                return new UWColor32(255, 255, 255, 255);

            UWColor32 colour = palettes.GetPalette(0).GetUWColor(Ink(role));

            return new UWColor32(colour.R, colour.G, colour.B, 255);
        }
    }
}
