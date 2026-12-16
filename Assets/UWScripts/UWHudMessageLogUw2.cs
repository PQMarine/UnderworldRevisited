using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S SCROLL on the classic screen (cleanup plan 2 phase F step F-e1: out of UWGameScreenUw2, the code as it
/// was; UW1's UWHudMessageLog): the paper, the lines the session's log (UWGameScreenUw2.Scroll) has shown, [MORE] in
/// colour 0x12 (scroll_more), the edges' turn and the colours by code from palette 0. The screen keeps the log itself,
/// its paging and the width it wraps at (ClassicLogWidth); this part draws.
/// </summary>
internal sealed class UWHudMessageLogUw2
{
    internal UWHudMessageLogUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    /// <summary>[MORE] in colour 0x12 (scroll_more).</summary>
    private const int MoreColourIndex = 0x12;

    private readonly UWMessageLogModel mOLog = new UWMessageLogModel();

    private RawImage mOLogText;

    private Image mOEdgeLeft;

    private Image mOEdgeRight;

    private Sprite[] mOEdges;

    private Color32[] myLogColours;

    /// <summary>The paper, the text over it and the two rolled edges (SCRLEDGE.GR's first left and
    /// right frames, cut to the 28 rows draw_edges shows).</summary>
    internal void Build()
    {
        UWPalette lOPalette = mOScreen.Data.Palettes != null ? mOScreen.Data.Palettes.GetPalette(0) : null;
        Color lOPaper = Color.black;

        if (lOPalette != null)
        {
            UWColor32 lOColour = lOPalette.GetUWColor(UWClassicLayoutUw2.MessageLog.PaperColour);

            lOPaper = new Color32(lOColour.R, lOColour.G, lOColour.B, 255);
        }

        // The paper over the rows the screen leaves in index 1; its last row is the screen's own, paper
        // already, with the corners in a darker brown.
        Image lOPaperImage = UWUiKit.CreateFrameImage(mOScreen.Frame, "ScrollPaper", UWClassicLayoutUw2.MessageLog.Left, -UWClassicLayoutUw2.MessageLog.Top,
            UWClassicLayoutUw2.MessageLog.Width, UWClassicLayoutUw2.MessageLog.Height - 1, lOPaper);

        // As wide as the widened scroll (UWClassicWide).
        UWClassicWide.Widened(lOPaperImage.rectTransform);

        GameObject lOText = new GameObject("ScrollText", typeof(RectTransform), typeof(RawImage));
        lOText.transform.SetParent(mOScreen.Frame, false);

        RectTransform lORect = (RectTransform)lOText.transform;
        lORect.anchorMin = new Vector2(0f, 1f);
        lORect.anchorMax = new Vector2(0f, 1f);
        lORect.pivot = new Vector2(0f, 1f);
        lORect.anchoredPosition = new Vector2(UWClassicLayoutUw2.MessageLog.Left, -UWClassicLayoutUw2.MessageLog.Top);

        mOLogText = lOText.GetComponent<RawImage>();
        mOLogText.raycastTarget = false;
        mOLogText.enabled = false;

        mOEdges = new Sprite[UWClassicLayoutUw2.MessageLog.EdgeRightFirst + UWClassicLayoutUw2.MessageLog.EdgeFrames];

        for (int liAt = 0; liAt < mOEdges.Length; liAt++)
        {
            Texture2D lOEdge = mOScreen.Picture(UWTexture.TextureTypes.SCRLEDGE, liAt, false);

            mOEdges[liAt] = lOEdge != null ? UWGameScreenUw2.PartSprite(lOEdge, 0, 0, lOEdge.width, Mathf.Min(lOEdge.height, UWClassicLayoutUw2.MessageLog.EdgeHeight)) : null;
        }

        mOEdgeLeft = mOScreen.FrameImage("ScrollEdgeLeft", UWClassicLayoutUw2.MessageLog.EdgeLeft, UWClassicLayoutUw2.MessageLog.EdgeTop,
            UWClassicLayoutUw2.MessageLog.EdgeWidth, UWClassicLayoutUw2.MessageLog.EdgeHeight, null);
        mOEdgeRight = mOScreen.FrameImage("ScrollEdgeRight", UWClassicLayoutUw2.MessageLog.EdgeRight, UWClassicLayoutUw2.MessageLog.EdgeTop,
            UWClassicLayoutUw2.MessageLog.EdgeWidth, UWClassicLayoutUw2.MessageLog.EdgeHeight, null);
        fApplyEdges();
    }

    /// <summary>The text, wrapped and scrolled by the first game's model; the edges turn a frame with
    /// every scroll (draw_edges).</summary>
    internal void Update()
    {
        UWFont lOFont = mOScreen.Data.Fonts != null ? mOScreen.Data.Fonts.Get(UWFonts.FontType.Normal) : null;

        if (lOFont == null || mOLogText == null)
            return;

        int liCapacity = UWMessageLogModel.CapacityOf(lOFont, UWClassicLayoutUw2.MessageLog.Height);

        // The description's box blinks after the typed line (wdialog's cursor block).
        bool lbCursor = mOScreen.IsTypingLine && UWMessageLogModel.IsCursorOn(Time.unscaledTime - mOScreen.TypingStart);

        if (!mOLog.Update(lOFont, UWGameScreenUw2.Scroll.Lines, UWGameScreenUw2.ClassicLogWidth, liCapacity, UWGameScreenUw2.Scroll.IsWaitingForPage, lbCursor, UWGameScreenUw2.Scroll.SaidCount, UWGameScreenUw2.Scroll.ClearedCount))
            return;

        if (mOLog.Scrolled > 0)
            fApplyEdges();

        UWTextLabel.Get(mOLogText).SetText(lOFont, mOLog.ShownLines, mOLog.Width, fLogColours(),
            UWTextRaster.ColoursEnum.Codes, false, FilterMode.Point, mOLog.CursorOn);

        fDrawMore(lOFont);
    }

    private RawImage mOMoreText;

    /// <summary>scroll_more's "[MORE]" at the start of the scroll's last row, in colour 0x12, while a text waits.</summary>
    private void fDrawMore(UWFont pOFont)
    {
        if (!mOLog.MoreShown)
        {
            if (mOMoreText != null)
                UWTextLabel.Hide(mOMoreText);

            return;
        }

        if (mOMoreText == null)
        {
            GameObject lOObject = new GameObject("ScrollMore", typeof(RectTransform), typeof(RawImage));
            lOObject.transform.SetParent(mOLogText.transform.parent, false);

            RectTransform lORect = (RectTransform)lOObject.transform;
            lORect.anchorMin = new Vector2(0f, 1f);
            lORect.anchorMax = new Vector2(0f, 1f);
            lORect.pivot = new Vector2(0f, 1f);

            mOMoreText = lOObject.GetComponent<RawImage>();
            mOMoreText.raycastTarget = false;
        }

        UWPalette lOPalette = mOScreen.Data.Palettes != null ? mOScreen.Data.Palettes.GetPalette(0) : null;
        UWColor32 lOColour = lOPalette != null ? lOPalette.GetUWColor(MoreColourIndex) : new UWColor32(255, 255, 255, 255);
        string lsMore = UWMessageLogModel.MoreMarkerText;

        UWTextLabel.Get(mOMoreText).SetLine(pOFont, lsMore, UWTextRaster.TightWidth(pOFont, lsMore),
            new Color32(lOColour.R, lOColour.G, lOColour.B, 255), false, FilterMode.Point, FontStyle.Normal, UWTextLabel.MoreMarkerRaise);

        if (UWTextLabel.Get(mOMoreText).Picture == null)
            return;

        ((RectTransform)mOMoreText.transform).anchoredPosition = new Vector2(UWClassicLayoutUw2.MessageLog.Left,
            -(UWClassicLayoutUw2.MessageLog.Top + (mOLog.MoreRowShown * (pOFont.Height + UWTextLayout.LineSpacing))));
        mOMoreText.transform.SetAsLastSibling();
        UWTextLabel.Get(mOMoreText).Show();
    }

    private void fApplyEdges()
    {
        if (mOEdges == null || mOEdgeLeft == null)
            return;

        int liFrame = ((mOLog.EdgeFrame % UWClassicLayoutUw2.MessageLog.EdgeFrames) + UWClassicLayoutUw2.MessageLog.EdgeFrames)
            % UWClassicLayoutUw2.MessageLog.EdgeFrames;

        mOEdgeLeft.sprite = mOEdges[UWClassicLayoutUw2.MessageLog.EdgeLeftFirst + liFrame];
        mOEdgeLeft.enabled = mOEdgeLeft.sprite != null;
        mOEdgeRight.sprite = mOEdges[UWClassicLayoutUw2.MessageLog.EdgeRightFirst + liFrame];
        mOEdgeRight.enabled = mOEdgeRight.sprite != null;
    }

    /// <summary>The scroll's colours by code from palette 0 (UWClassicLayoutUw2.MessageLog.ColourIndices).</summary>
    private Color32[] fLogColours()
    {
        if (myLogColours != null)
            return myLogColours;

        int[] liIndices = UWClassicLayoutUw2.MessageLog.ColourIndices;
        UWPalette lOPalette = mOScreen.Data.Palettes != null ? mOScreen.Data.Palettes.GetPalette(0) : null;
        Color32[] lyColours = new Color32[liIndices.Length];

        for (int liAt = 0; liAt < liIndices.Length; liAt++)
        {
            UWColor32 lOColour = lOPalette != null ? lOPalette.GetUWColor(liIndices[liAt]) : new UWColor32(255, 255, 255, 255);

            lyColours[liAt] = new Color32(lOColour.R, lOColour.G, lOColour.B, 255);
        }

        if (lOPalette != null)
            myLogColours = lyColours;

        return lyColours;
    }
}
