using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S SCROLL on the classic screen (UW1's is UWHudMessageLog): the paper, the lines the session's log
    /// (UWSceneObjects.Scroll) has shown, [MORE] in colour 0x12 (scroll_more), the edges' turn and the colours by code
    /// from palette 0. The screen keeps the log itself, its paging and the width it wraps at (UWMessageLog.ClassicWidth); this part
    /// draws.
    /// </summary>
    internal sealed class UWHudMessageLogUw2
    {
        internal UWHudMessageLogUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWSceneUw2 Uw2 => _screen.Scene.Uw2;

        /// <summary>[MORE] in colour 0x12 (scroll_more).</summary>
        private const int MoreColourIndex = 0x12;

        private readonly UWMessageLogModel _log = new UWMessageLogModel();

        private RawImage _logText;

        private Image _edgeLeft;

        private Image _edgeRight;

        private Sprite[] _edges;

        private Color32[] _logColours;

        /// <summary>The paper, the text over it and the two rolled edges (SCRLEDGE.GR's first left and
        /// right frames, cut to the 28 rows draw_edges shows).</summary>
        internal void Build()
        {
            UWPalette palette = _screen.Data.GameData.Palettes != null ? _screen.Data.GameData.Palettes.GetPalette(0) : null;
            Color paper = Color.black;

            if (palette != null)
            {
                UWColor32 colour = palette.GetUWColor(UWClassicLayoutUw2.MessageLog.PaperColour);

                paper = new Color32(colour.R, colour.G, colour.B, 255);
            }

            // The paper over the rows the screen leaves in index 1; its last row is the screen's own, paper
            // already, with the corners in a darker brown.
            Image paperImage = UWUiKit.CreateFrameImage(_screen.ClassicScreen.Frame, "ScrollPaper", UWClassicLayoutUw2.MessageLog.Left, -UWClassicLayoutUw2.MessageLog.Top,
                UWClassicLayoutUw2.MessageLog.Width, UWClassicLayoutUw2.MessageLog.Height - 1, paper);

            // As wide as the widened scroll (UWClassicWide).
            UWClassicWide.Widened(paperImage.rectTransform);

            GameObject text = new GameObject("ScrollText", typeof(RectTransform), typeof(RawImage));
            text.transform.SetParent(_screen.ClassicScreen.Frame, false);

            RectTransform rect = (RectTransform)text.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(UWClassicLayoutUw2.MessageLog.Left, -UWClassicLayoutUw2.MessageLog.Top);

            _logText = text.GetComponent<RawImage>();
            _logText.raycastTarget = false;
            _logText.enabled = false;

            _edges = new Sprite[UWClassicLayoutUw2.MessageLog.EdgeRightFirst + UWClassicLayoutUw2.MessageLog.EdgeFrames];

            for (int at = 0; at < _edges.Length; at++)
            {
                Texture2D edge = _screen.Pictures.Picture(UWTexture.TextureTypes.SCRLEDGE, at, false);

                _edges[at] = edge != null ? UWHudKitUw2.PartSprite(edge, 0, 0, edge.width, Mathf.Min(edge.height, UWClassicLayoutUw2.MessageLog.EdgeHeight)) : null;
            }

            _edgeLeft = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "ScrollEdgeLeft", UWClassicLayoutUw2.MessageLog.EdgeLeft, UWClassicLayoutUw2.MessageLog.EdgeTop,
                UWClassicLayoutUw2.MessageLog.EdgeWidth, UWClassicLayoutUw2.MessageLog.EdgeHeight, null);
            _edgeRight = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "ScrollEdgeRight", UWClassicLayoutUw2.MessageLog.EdgeRight, UWClassicLayoutUw2.MessageLog.EdgeTop,
                UWClassicLayoutUw2.MessageLog.EdgeWidth, UWClassicLayoutUw2.MessageLog.EdgeHeight, null);
            ApplyEdges();
        }

        private float _cursorStart;

        /// <summary>A line's typing begins: its box blinks from here, lit first.</summary>
        internal void StartCursor()
        {
            _cursorStart = Time.unscaledTime;
        }

        /// <summary>The text, wrapped and scrolled by the first game's model; the edges turn a frame with
        /// every scroll (draw_edges).</summary>
        internal void Update()
        {
            UWFont font = _screen.Data.GameData.Fonts != null ? _screen.Data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;

            if (font == null || _logText == null)
                return;

            int capacity = _screen.Scene.Scroll.ClassicLineCount;

            // The description's box blinks after the typed line (wdialog's cursor block).
            bool cursor = _screen.Scene.Prompts.ShowsTextCursor && UWMessageLogModel.IsCursorOn(Time.unscaledTime - _cursorStart);

            if (!_log.Update(font, _screen.Scene.Scroll.Lines, _screen.Scene.Scroll.ClassicWidth, capacity, _screen.Scene.Scroll.IsWaitingForPage, cursor, _screen.Scene.Scroll.SaidCount, _screen.Scene.Scroll.ClearedCount))
                return;

            if (_log.Scrolled > 0)
                ApplyEdges();

            UWTextLabel.Get(_logText).SetText(font, _log.ShownLines, _log.Width, LogColours(),
                UWTextRaster.ColoursEnum.Codes, false, FilterMode.Point, _log.CursorOn);

            DrawMore(font);
        }

        private RawImage _moreText;

        /// <summary>scroll_more's "[MORE]" at the start of the scroll's last row, in colour 0x12, while a text waits.</summary>
        private void DrawMore(UWFont font)
        {
            if (!_log.MoreShown)
            {
                if (_moreText != null)
                    UWTextLabel.Hide(_moreText);

                return;
            }

            if (_moreText == null)
            {
                GameObject moreObject = new GameObject("ScrollMore", typeof(RectTransform), typeof(RawImage));
                moreObject.transform.SetParent(_logText.transform.parent, false);

                RectTransform rect = (RectTransform)moreObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);

                _moreText = moreObject.GetComponent<RawImage>();
                _moreText.raycastTarget = false;
            }

            UWPalette palette = _screen.Data.GameData.Palettes != null ? _screen.Data.GameData.Palettes.GetPalette(0) : null;
            UWColor32 colour = palette != null ? palette.GetUWColor(MoreColourIndex) : new UWColor32(255, 255, 255, 255);
            string more = UWMessageLogModel.MoreMarkerText;

            UWTextLabel.Get(_moreText).SetLine(font, more, UWTextRaster.TightWidth(font, more),
                new Color32(colour.R, colour.G, colour.B, 255), false, FilterMode.Point, FontStyle.Normal, UWTextLabel.MoreMarkerRaise);

            if (UWTextLabel.Get(_moreText).Picture == null)
                return;

            ((RectTransform)_moreText.transform).anchoredPosition = new Vector2(UWClassicLayoutUw2.MessageLog.Left,
                -(UWClassicLayoutUw2.MessageLog.Top + (_log.MoreRowShown * (font.Height + UWTextLayout.LineSpacing))));
            _moreText.transform.SetAsLastSibling();
            UWTextLabel.Get(_moreText).Show();
        }

        private void ApplyEdges()
        {
            if (_edges == null || _edgeLeft == null)
                return;

            int frame = ((_log.EdgeFrame % UWClassicLayoutUw2.MessageLog.EdgeFrames) + UWClassicLayoutUw2.MessageLog.EdgeFrames)
                % UWClassicLayoutUw2.MessageLog.EdgeFrames;

            _edgeLeft.sprite = _edges[UWClassicLayoutUw2.MessageLog.EdgeLeftFirst + frame];
            _edgeLeft.enabled = _edgeLeft.sprite != null;
            _edgeRight.sprite = _edges[UWClassicLayoutUw2.MessageLog.EdgeRightFirst + frame];
            _edgeRight.enabled = _edgeRight.sprite != null;
        }

        /// <summary>The scroll's colours by code from palette 0 (UWClassicLayoutUw2.MessageLog.ColourIndices).</summary>
        private Color32[] LogColours()
        {
            if (_logColours != null)
                return _logColours;

            int[] indices = UWClassicLayoutUw2.MessageLog.ColourIndices;
            UWPalette palette = _screen.Data.GameData.Palettes != null ? _screen.Data.GameData.Palettes.GetPalette(0) : null;
            Color32[] colours = new Color32[indices.Length];

            for (int at = 0; at < indices.Length; at++)
            {
                UWColor32 colour = palette != null ? palette.GetUWColor(indices[at]) : new UWColor32(255, 255, 255, 255);

                colours[at] = new Color32(colour.R, colour.G, colour.B, 255);
            }

            if (palette != null)
                _logColours = colours;

            return colours;
        }
    }
}
