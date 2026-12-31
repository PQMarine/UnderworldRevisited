using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE TEXT OF A CLASSIC CONVERSATION SCREEN, drawn alike for both games: the history on the parchment and the answers'
    /// scroll, their lines in the palette's colours through the colour help, and where on the screen the answers lie. What
    /// stands there is the view's (UWConversationView, its Scroll), widths and inks are the game's (UWConversationMeasures).
    /// The game's picture (IUWConversationPicture) makes the two images in their places and hands them in.
    ///
    /// Every text field is a UWTextLabel and shows the original font or the modern one, depending on the choice made with F.
    /// </summary>
    public sealed class UWClassicConversationText : IUWConversationChoiceRows
    {
        private readonly UWConversationView _view;

        private readonly UWPalettes _palettes;

        /// <summary>The 320 x 200 screen, its origin in the middle.</summary>
        private readonly RectTransform _frame;

        private readonly RawImage _history;

        private readonly RawImage _scroll;

        private readonly List<string> _lines = new List<string>();

        private readonly List<UWConversationLayout.RoleEnum> _roles = new List<UWConversationLayout.RoleEnum>();

        private readonly List<UWRectInt> _areas = new List<UWRectInt>();

        public UWClassicConversationText(UWConversationView view, UWPalettes palettes, RectTransform frame, RawImage history,
            RawImage scroll)
        {
            _view = view;
            _palettes = palettes;
            _frame = frame;
            _history = history;
            _scroll = scroll;
        }

        /// <summary>The parchment as the view has it, [MORE] under it while the text waits. True when it scrolled and the vine
        /// edges turned.</summary>
        public bool DrawHistory(UWFont font, UWConversationView.Policy policy)
        {
            _view.VisibleHistory(policy, _lines, _roles);

            bool rolled = _view.RollEdges(_lines);

            Draw(_history, font, _lines, _roles, _view.Measures.HistoryWidth);

            return rolled;
        }

        /// <summary>The answers' scroll as it was composed last (UWConversationScroll.Compose); cursor: the input box blinks
        /// behind its last line.</summary>
        public void DrawScroll(UWFont font, bool cursor)
        {
            Draw(_scroll, font, _view.Scroll.Lines, _view.Scroll.Roles, _view.Measures.AnswersWidth, cursor);
        }

        private void Draw(RawImage image, UWFont font, IReadOnlyList<string> lines, IReadOnlyList<UWConversationLayout.RoleEnum> roles,
            int width, bool cursor = false)
        {
            if (lines.Count == 0)
            {
                UWTextLabel.Hide(image);

                return;
            }

            Color32[] colours = new Color32[lines.Count];

            for (int at = 0; at < colours.Length; at++)
            {
                UWColor32 colour = _view.Measures.Colour(_palettes, roles[at]);

                colours[at] = UWColourVision.Apply(new Color32(colour.R, colour.G, colour.B, colour.A));
            }

            // The lines' colours are the roles': the texts' own colour codes are skipped.
            UWTextLabel.Get(image).SetText(font, new List<string>(lines), width, colours, UWTextRaster.ColoursEnum.PerLine, false,
                FilterMode.Point, cursor);
        }

        // ------------------------------------------------- Where the answers lie

        public void GetChoiceRects(List<Rect> rects)
        {
            rects.Clear();
            _view.Scroll.AnswerAreas(_areas);

            foreach (UWRectInt area in _areas)
            {
                Vector2 topLeft = ScreenPoint(area.X, area.Y);
                Vector2 bottomRight = ScreenPoint(area.X + area.Width, area.Y + area.Height);

                rects.Add(Rect.MinMaxRect(topLeft.x, bottomRight.y, bottomRight.x, topLeft.y));
            }
        }

        public int ChoiceAt(Vector2 pointer)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame, pointer, null, out Vector2 local))
                return 0;

            return _view.Scroll.AnswerAt(Mathf.FloorToInt(local.x + (UWClassicLayout.Screen.Width / 2f)),
                Mathf.FloorToInt((UWClassicLayout.Screen.Height / 2f) - local.y));
        }

        /// <summary>A corner on the 320 x 200 screen, its row from the top, in screen pixels.</summary>
        private Vector2 ScreenPoint(int column, int row)
        {
            return RectTransformUtility.WorldToScreenPoint(null, _frame.TransformPoint(new Vector3(
                column - (UWClassicLayout.Screen.Width / 2f), (UWClassicLayout.Screen.Height / 2f) - row, 0f)));
        }
    }
}
