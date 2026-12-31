using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// HOW LARGE THE MODERN MESSAGE SCROLL IS (UWModernScroll): its rows, its width and its text's, from the preset, the
    /// settings and the running game (UWModernUi.ScrollSize). Asked for the paging and by the layout editor also while no
    /// scroll is drawn.
    /// </summary>
    public sealed class UWModernScrollSize
    {
        private readonly UWModernUi _modern;

        private readonly UWUserSettings _settings;

        public UWModernScrollSize(UWModernUi modern, UWUserSettings settings)
        {
            _modern = modern;
            _settings = settings;
        }

        /// <summary>Lines of text the scroll holds: the original's four unless made taller - both games' boxes are 30 rows,
        /// four lines and [MORE]'s row (Rows). Counting the second game's frame as five rows would make the
        /// paper a line taller and show its top rod twice.</summary>
        public int Lines => _modern.Layout.IsClassic ? 4
            : _modern.ClassicPlus.IsActive ? UWModernClassicPlus.ScrollLines
            : Mathf.Clamp(_settings.ModernScrollLines > 0 ? _settings.ModernScrollLines : 4, UWModernScroll.MinLines, UWModernScroll.MaxLines);

        /// <summary>
        /// THE ROWS THE PAPER HOLDS: Lines and one more - the paper is the original's box of 30 rows
        /// (five lines) at four Lines and grows or shrinks a line with each. Shown and paged by these
        /// rows, as the classic box: [MORE] stands in the last of these rows (the fifth at four Lines), as in the classic box.
        /// </summary>
        public int Rows => Lines + 1;

        /// <summary>The width chosen for the scroll beyond the original's, in its pixels.</summary>
        public int ExtraWidth => Mathf.Clamp(_settings.ModernScrollWidth, UWModernScroll.MinExtraWidth, UWModernScroll.MaxExtraWidth);

        /// <summary>
        /// The columns the scroll is wider than the original's: in Classic Wide the frame's widening; in Classic
        /// Modular the game's preset width (none on the first game, narrowed on the second); else the width chosen in the layout editor (GitHub issue 29: the
        /// paper between the rollers grows, the rollers stay as they are - nothing is stretched), WidthStep at a time
        /// up to MaxExtraWidth.
        /// </summary>
        public int Wide()
        {
            return _modern.Layout.IsClassic ? _modern.ClassicArea.Extra
                : _modern.ClassicPlus.IsActive ? _modern.ClassicPlus.ScrollWidth
                : ExtraWidth;
        }

        /// <summary>Whether the scroll shown takes its width from ExtraWidth (not the Classic presets' frames).</summary>
        public bool IsWidthFree => _modern.Layout.IsScrollShown && !_modern.Layout.IsClassic && !_modern.ClassicPlus.IsActive;

        /// <summary>Screen pixels across one column of the paper when it was last drawn (the layout editor's width).</summary>
        public float ColumnPixels { get; set; } = 1f;

        /// <summary>The scroll's own width in its pixels: the original's 320 (the second game's 224, knob to knob) and
        /// ExtraWidth (the inspector's number).</summary>
        public int OwnWidth => (IsUw2 ? UWScrollPaperBuilder.Uw2Width : UWDataImport.UWData.UWClassicLayout.Screen.Width) + ExtraWidth;

        /// <summary>The running game is the second (its own scroll, UW2 plan stage U6 step 2b).</summary>
        public bool IsUw2 => _modern.Data != null && _modern.Data.GameData.Textures != null && _modern.Data.GameData.Textures.Game == UWGame.Uw2;

        /// <summary>The paper's left column in the scroll's picture: the first game's 15, the second game's 8.</summary>
        public int PaperLeft => IsUw2 ? UWScrollPaperBuilder.Uw2PaperLeft : UWScrollPaperBuilder.PaperLeft;

        /// <summary>
        /// The paper's width for the text: the original's 291 columns, in Classic Wide as many more as
        /// the frame was widened by (BuildPaper fills the paper that wide, up to the right edge strip).
        /// The text is wrapped AND drawn at it, else a long line would lose its end in Classic Wide; a long text is wrapped to
        /// it for paging as well while the scroll shows (IUWUiScheme.ShownLogWidth).
        /// </summary>
        public int TextWidth => (IsUw2 ? UWClassicLayoutUw2.MessageLog.Width : UWScrollPaperBuilder.PaperWidth) + Wide();
    }
}
