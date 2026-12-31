using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE ORIGINAL'S MESSAGE SCROLL IN THE MODERN INTERFACE: an element freed from the original's pieces; it takes the messages' place and layout element when
    /// switched on in the layout editor, UWModernLayout.IsScrollShown.
    ///
    /// The frame picture (MAIN.BYT) only draws the scroll's OUTLINE - the wooden rollers at both ends
    /// with their knobs, the rims above and below; the paper between them the game fills with one
    /// colour, #8C6854 (UWHudMessageLog). So the picture (built engine-free by UWScrollPaperBuilder)
    /// is the frame's rows 167-199 over its whole width, the frame's dark ground
    /// around the ends left transparent, the paper filled - and TALLER on request
    /// (UWUserSettings.ModernScrollLines, Shift+wheel in the layout editor): a row of the rollers' plain middle (183) is repeated, a line's
    /// height per line more, and the rolling edges (SCRLEDGE.GR, 4x29 at x 11 and 306) get the same
    /// rows in their middle. The rest as the classic box: the original font (FONT5X6P) in the log's
    /// colours, the newest lines kept, the blinking input box, [MORE] in white at the last line's
    /// start, and the edges turning one frame per scroll (UWScrollEdgeRules) - by the same rules,
    /// UWMessageLogModel. A long text pages by this scroll's lines
    /// while it is shown (UWGameUI.ShownLogLines).
    ///
    /// THE FONT KEY IN THE CLASSIC PRESET: there the text and [MORE] follow F
    /// as the classic screen's box does - its fields (UWTextLabel) at the scroll's scale. In the
    /// other presets they keep the original font.
    ///
    /// PER GAME: the second game's scroll is cut from its own
    /// frame (UWScrollPaperBuilder.BuildUw2: 224 columns from knob to knob, its paper 208 wide from
    /// column 8, in its colour), the text in its log's colours (UWMessageLogModel.ColourIndicesOf).
    /// </summary>
    public class UWModernScroll
    {
        public const int MinLines = 2;

        public const int MaxLines = 8;

        private RawImage _paper;

        private RawImage _text;

        private RawImage _more;

        /// <summary>The papers by width, extra rows and edge frame, each built for the colours
        /// (UWArtCache).</summary>
        private readonly UWArtCache<int> _papers = new UWArtCache<int>();

        /// <summary>What the scroll shows: the lines, [MORE], the input
        /// box and the edges' frame, by the rules the classic box follows too.</summary>
        private readonly UWMessageLogModel _model = new UWMessageLogModel();

        /// <summary>The text and [MORE] as the classic box's fields (UWTextLabel: the
        /// font key in the Classic preset); their pictures are held from UWTextTextures by the fields.</summary>
        private UWTextLabel _textLabel;

        private UWTextLabel _moreLabel;

        private Color32[] _colourTable;

        public UWModernScroll(UWModernUi modern)
        {
            Modern = modern;
        }

        private UWModernUi Modern { get; }

        private UWModernScrollSize Size => Modern.ScrollSize;

        /// <summary>The most the modern scroll can be widened: the original's width once more.</summary>
        public const int MaxExtraWidth = 320;

        /// <summary>The most the modern scroll can be narrowed (GitHub issue 29): the plain paper
        /// UWScrollPaperBuilder.Narrow can take out, in whole WidthSteps - a negative ExtraWidth.</summary>
        public const int MinExtraWidth = -(UWDataImport.Presentation.UWScrollPaperBuilder.MaxNarrow / WidthStep) * WidthStep;

        /// <summary>The step of the layout editor's width row.</summary>
        public const int WidthStep = 16;

        public void Build(Transform root)
        {
            _paper = Create(root, "Scroll");
            _text = Create(root, "Scroll text");
            _more = Create(root, "Scroll more");
            _textLabel = UWTextLabel.Get(_text);
            _moreLabel = UWTextLabel.Get(_more);
        }

        /// <summary>A field at the scroll's scale, following the font key only in the Classic preset.</summary>
        private void Scale(UWTextLabel label, float scale)
        {
            label.UnitScale = scale;
            label.UnitAspect = UWModernHudArt.PixelAspectX;
            label.OriginalOnly = !Modern.Layout.IsClassic;
        }

        private static RawImage Create(Transform root, string name)
        {
            RawImage image = UWUiKit.CreateRawImage(root, name);
            UWPixelArtUI.Apply(image);

            return image;
        }

        /// <summary>
        /// Once a frame while shown: the messages (IUWModernMessages), the input box's blink and
        /// [MORE]; placed as the messages element (defaultBottomLeft its default corner).
        /// </summary>
        public void Update(IUWModernMessages said, float pixelScale, Vector2 defaultBottomLeft)
        {
            if (_paper == null || Modern.Session == null || Modern.Data == null || said == null)
                return;

            UWFont font = Modern.Data.GameData.Fonts.Get(UWFonts.FontType.Normal);

            if (font == null)
                return;

            int lines = Size.Lines;
            int lineHeight = font.Height + UWFontRenderer.LineSpacing;
            int extra = (lines - 4) * lineHeight;

            // The messages wrapped to the paper, the newest that fit, [MORE]'s row kept free while it
            // waits, the input box blinking at the one rate of both schemes (decision 17); the edges turn
            // one frame per line that left the top, as in the classic box (UWMessageLogModel).
            bool cursor = said.ShowsPromptCursor && UWMessageLogModel.IsCursorOn(said.Now);

            _model.Update(font, said.Lines, Size.TextWidth, Size.Rows, said.IsWaitingForPage, cursor, said.LinesSaid, said.LinesCleared);

            int edgeFrame = _model.EdgeFrame;
            // The game in the key too: the second game's paper is another picture.
            int key = (((((Size.Wide() * 1000) + extra) * 100) + edgeFrame) * 2) + (Size.IsUw2 ? 1 : 0);

            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (!_papers.TryGet(key, stamp, out Texture2D paper))
                paper = _papers.Set(key, stamp, BuildPaper(extra, edgeFrame));

            if (paper == null)
                return;

            float scale = pixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.Messages);
            // Across at the original's pixel proportion (UWModernHudArt.PixelAspectX), paper and text alike.
            float scaleX = scale * UWModernHudArt.PixelAspectX;
            Size.ColumnPixels = scaleX;
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Messages,
                new Rect(defaultBottomLeft.x, defaultBottomLeft.y, paper.width * scaleX, paper.height * scale));

            Modern.Layout.Report(UWModernLayout.ElementEnum.Messages, placed);

            _paper.texture = paper;
            _paper.enabled = true;
            ((RectTransform)_paper.transform).anchoredPosition = placed.position;
            ((RectTransform)_paper.transform).sizeDelta = placed.size;

            // The text: newest lines from the paper's top, the input box blinking; drawn as wide as it
            // was wrapped. The field sizes itself (UWTextLabel: the picture's size at the scale).
            Scale(_textLabel, scale);
            _textLabel.SetText(font, _model.ShownLines, _model.Width, ColourTable(),
                UWTextRaster.ColoursEnum.Codes, false, Modern.Filter, _model.CursorOn);

            Texture2D textTexture = _textLabel.IsShown ? _textLabel.Picture : null;

            // The paper's top-left in the picture: x 15, row 2 of it (169 - 167).
            float paperLeft = placed.x + (Size.PaperLeft * scaleX);
            float paperTop = placed.yMax - ((UWScrollPaperBuilder.PaperTop - UWScrollPaperBuilder.SourceTop) * scale);

            if (textTexture != null)
                ((RectTransform)_text.transform).anchoredPosition = new Vector2(paperLeft, paperTop - (textTexture.height * scale));

            // [MORE] in white at the last line's start, as the classic box shows it (its row,
            // UWMessageLogModel.MoreRow; the picture's bottom edge one line below that row's top).
            if (!_model.MoreShown)
            {
                _moreLabel.Hide();
                return;
            }

            string more = UWMessageLogModel.MoreMarkerText;

            Scale(_moreLabel, scale);
            _moreLabel.SetLine(font, more, UWTextRaster.TightWidth(font, more), Color.white, false, Modern.Filter,
                FontStyle.Normal, UWTextLabel.MoreMarkerRaise);

            Texture2D moreTexture = _moreLabel.IsShown ? _moreLabel.Picture : null;

            if (moreTexture != null)
                ((RectTransform)_more.transform).anchoredPosition = new Vector2(paperLeft,
                    paperTop - (((_model.MoreRowShown + 1) * lineHeight) * scale));
        }

        /// <summary>The game the colour table was made for.</summary>
        private UWGame _colourGame;

        /// <summary>The log's colours by code for the running game (UWMessageLogModel.ColourTable), kept once the palette is
        /// there, made anew when another game runs.</summary>
        private Color32[] ColourTable()
        {
            UWGame game = Size.IsUw2 ? UWGame.Uw2 : UWGame.Uw1;

            if (_colourTable != null && _colourGame == game)
                return _colourTable;

            UWColor32[] table = UWMessageLogModel.ColourTable(Modern.Data != null ? Modern.Data.GameData.Palettes : null, game, out bool fromPalette);
            Color32[] colours = new Color32[table.Length];

            for (int at = 0; at < colours.Length; at++)
                colours[at] = new Color32(table[at].R, table[at].G, table[at].B, table[at].A);

            if (fromPalette)
            {
                _colourTable = colours;
                _colourGame = game;
            }

            return colours;
        }

        /// <summary>Destroys the papers (the HUD goes); the fields give their texts back themselves.</summary>
        public void Release()
        {
            _papers.ReleaseAll();
        }

        public void Hide()
        {
            if (_paper != null)
                _paper.enabled = false;

            UWTextLabel.Hide(_text);
            UWTextLabel.Hide(_more);
        }

        /// <summary>
        /// The scroll's picture, extra rows taller than the frame's, its edges at edgeFrame: built
        /// engine-free (UWScrollPaperBuilder) - in Classic Wide from the widened frame's own
        /// bottom rows -, uploaded here with the colour help.
        /// </summary>
        private Texture2D BuildPaper(int extra, int edgeFrame)
        {
            // The second game's scroll is its own picture widened by the frame's columns (Wide), not the frame's rows: its
            // ground stays clear over the frame's (UW2 plan stage U7 step 2).
            UWPicture frame = Modern.Layout.IsClassic && Modern.ClassicFrame != null && !Size.IsUw2
                ? Modern.ClassicFrame.Picture : null;
            UWPicture paper = UWScrollPaperBuilder.Build(Modern.Data.GameData.Textures, frame, extra, edgeFrame, frame == null ? Size.Wide() : 0);

            return paper != null ? UWTextureFactory.FromPicture(paper, Modern.Filter, "UWModernScroll " + extra) : null;
        }
    }
}
