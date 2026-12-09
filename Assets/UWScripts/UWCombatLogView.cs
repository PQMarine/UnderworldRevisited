using System.Text;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE COMBAT LOG'S VIEW (Todo 11.11, WHERE; step L2): what the modern window (UWModernCombatLog) and the help's Combat tab
/// (UWHelpCombatTab) both draw into their room on the kit - the four filters as switches along the top, then the lines,
/// scrolled, the newest at the bottom. No export (hand test 351, per user: the saves keep the log's files anyway).
///
///   - RECORDED ONCE, FILTERED HERE: the filters are one setting for both views (UWUserSettings.CombatLogFilter), and a
///     filter switched on shows its earlier lines too (UWCombatLogList).
///   - ONLY THE LINES IN SIGHT ARE DRAWN, however long the log: each shown line's top is known (UWCombatLogList.Layout),
///     the first in sight found by halving, the drawing stops below the view.
///   - A LINE WIDER THAN THE VIEW WRAPS (hand test 351: it ran out at the right). Its rows are counted from its words'
///     widths, each word measured once (fRows), so a resize does not measure every line anew; the count wraps a little
///     earlier than the text does, so a line never takes more rows than it was given.
///   - THE FILTERS FLOW onto a second row when the view is narrow.
///   - THE VIEW FOLLOWS THE NEWEST LINE while it stands at the bottom; scrolled up, it stays where it is.
///   - THE WORDS in the game's language from the ids (UWCombatLogText): built anew when the language changes.
/// </summary>
public sealed class UWCombatLogView
{
    /// <summary>The filter row's least height (1.6 times the text's at larger sizes) and the room below it.</summary>
    private const float FilterRow = 18f;

    private const float FilterGap = 6f;

    /// <summary>Between two filters.</summary>
    private const float FilterSpacing = 14f;

    /// <summary>Between two rows of filters.</summary>
    private const float FilterRowGap = 2f;

    /// <summary>The text's inset from the list's left edge.</summary>
    private const float Inset = 4f;

    /// <summary>The detail line's inset under its line.</summary>
    private const float DetailIndent = 16f;

    /// <summary>The detail line's text is this much smaller than its line's.</summary>
    private const int DetailSmaller = 2;

    /// <summary>The smallest text size, in layout units.</summary>
    private const int SmallestSize = 8;

    /// <summary>The row count wraps this much before the view's edge: a measure a little off adds a row, never takes one.</summary>
    private const float WrapSlack = 6f;

    /// <summary>The words' widths kept before they start afresh.</summary>
    private const int WidthsKept = 8192;

    private static readonly string[] msFilterIds =
    {
        "combat.filter.player", "combat.filter.creatures", "combat.filter.other", "combat.filter.details"
    };

    private static readonly UWCombatFilter[] msFilters =
    {
        UWCombatFilter.PlayerBlows, UWCombatFilter.CreatureBlows, UWCombatFilter.Other, UWCombatFilter.Details
    };

    private readonly UWCombatLogList mOList = new UWCombatLogList();

    private Vector2 mOScroll;

    /// <summary>The view stood at its bottom last frame: new lines keep it there.</summary>
    private bool mbAtBottom = true;

    /// <summary>A piece of a word's width by its text, its boldness and its size, in layout units (fRows).</summary>
    private readonly System.Collections.Generic.Dictionary<(string, bool, int), float> mOWidths =
        new System.Collections.Generic.Dictionary<(string, bool, int), float>();

    private float mfWidthsScale = -1f;

    private UWKitRows mOKit;

    private UWKitRows.HelpLook mOMainLook;

    private UWKitRows.HelpLook mODetailLook;

    /// <summary>The width a line's rows are counted for (the detail line's is DetailIndent less).</summary>
    private float mfTextWidth;

    private readonly StringBuilder mOPiece = new StringBuilder();

    /// <summary>
    /// The lines' text size in layout units: the modern message box's (UWModernMessageBox: the UI's font size times the
    /// box's own size, at least 9 pixels) brought from screen pixels to the kit's units (hand test 352: as big as the
    /// message log's text).
    /// </summary>
    private static int MainSize =>
        Mathf.Max(SmallestSize, Mathf.RoundToInt(Mathf.Max(9, Mathf.RoundToInt(UWModernUi.FontSize
            * (UWModernLayout.Percent(UWModernLayout.ElementEnum.Messages) / 100f))) / Mathf.Max(0.01f, UWGuiTheme.Scale)));

    /// <summary>The view is shown again (the window opened, the tab chosen): at the newest line.</summary>
    public void OnShown()
    {
        mbAtBottom = true;
    }

    /// <summary>The lines' text size in layout units (the modern window's own settings row takes it too).</summary>
    public static int TextSize => MainSize;

    /// <summary>A settings row's height at TextSize: the filters' rows, the window's Background row.</summary>
    public static float RowHeight => Mathf.Max(FilterRow, Mathf.Ceil(MainSize * 1.6f));

    /// <summary>Draws the view into pORoom on pOKit: the filters, the lines.</summary>
    public void Draw(UWKitRows pOKit, Rect pORoom)
    {
        float lfFilters = DrawFilters(pOKit, pORoom) + FilterGap;

        DrawLines(pOKit, new Rect(pORoom.x, pORoom.y + lfFilters, pORoom.width, Mathf.Max(0f, pORoom.height - lfFilters)));
    }

    /// <summary>The four filters at the top of pORoom, flowing onto further rows; returns their rows' height.</summary>
    public float DrawFilters(UWKitRows pOKit, Rect pORoom)
    {
        fFilters(pOKit, new Rect(pORoom.x, pORoom.y, pORoom.width, RowHeight), (UWCombatFilter)UWUserSettings.CombatLogFilter, MainSize,
            out float lfFilters);

        return lfFilters;
    }

    /// <summary>The lines in pORoom, scrolled, kept at the newest while the view stands at its bottom. pbBar false hides
    /// the scroll bar (the window without the pointer on it); the lines keep its room, so they do not wrap
    /// anew when it comes.</summary>
    public void DrawLines(UWKitRows pOKit, Rect pORoom, bool pbBar = true)
    {
        UWCombatFilter leFilter = (UWCombatFilter)UWUserSettings.CombatLogFilter;
        float lfY = pORoom.y;
        int liMainSize = MainSize;

        UWKitRows.HelpLook lOMain = UWHelpKitFlow.Look(UWHelpLookEnum.Text);
        UWKitRows.HelpLook lODetail = UWHelpKitFlow.Look(UWHelpLookEnum.Dim);

        lOMain.Size = liMainSize;
        lOMain.Rich = true;
        lOMain.Wraps = true;
        lODetail.Size = Mathf.Max(SmallestSize, liMainSize - DetailSmaller);
        lODetail.Rich = true;
        lODetail.Wraps = true;

        Rect lOView = new Rect(pORoom.x, lfY, pORoom.width, Mathf.Max(0f, pORoom.yMax - lfY));
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        DataImport lOData = lOLoader != null ? lOLoader.UWDataImporter : null;

        mOList.Refresh(UWCombatLog.Current, leFilter, lOData, UWText.LanguageVersion);

        float lfMainRow = pOKit.HelpTextHeight("Ay", lOMain, 1000f);
        float lfDetailRow = pOKit.HelpTextHeight("Ay", lODetail, 1000f);
        float lfMain = lfMainRow + 2f;
        float lfDetail = lfDetailRow + 1f;
        float lfWidth = lOView.width - UWKitRows.ScrollBarRoom - Inset;

        mOKit = pOKit;
        mOMainLook = lOMain;
        mODetailLook = lODetail;
        mfTextWidth = lfWidth;

        if (mfWidthsScale != UWGuiTheme.Scale || mOWidths.Count > WidthsKept)
        {
            mOWidths.Clear();
            mfWidthsScale = UWGuiTheme.Scale;
        }

        mOList.Layout(lfMain, pOKit.HelpTextHeight("Ay\nAy", lOMain, 1000f) - lfMainRow, lfDetail,
            pOKit.HelpTextHeight("Ay\nAy", lODetail, 1000f) - lfDetailRow,
            (Mathf.RoundToInt(lfWidth) * 1000) + (Mathf.RoundToInt(UWGuiTheme.Scale * 100f) % 1000), fRows);

        if (mOList.Shown.Count == 0)
        {
            pOKit.HelpText(new Rect(lOView.x + Inset, lOView.y, lOView.width - Inset, lfMain), UWText.T("combat.window.empty"), lODetail);
            mbAtBottom = true;

            return;
        }

        float lfRoom = Mathf.Max(0f, mOList.Height - lOView.height);

        if (mbAtBottom)
            mOScroll.y = lfRoom;

        mOScroll = pOKit.BeginScroll(lOView, mOScroll, new Rect(0f, 0f, lOView.width, mOList.Height), pbBar);
        mbAtBottom = mOScroll.y >= lfRoom - 0.5f;

        float lfBottom = mOScroll.y + lOView.height;

        for (int liShown = mOList.FirstBelow(mOScroll.y); liShown < mOList.Shown.Count; liShown++)
        {
            float lfTop = mOList.TopOf(liShown);

            if (lfTop >= lfBottom)
                break;

            float lfMainHeight = mOList.MainHeightOf(liShown);

            pOKit.HelpText(new Rect(Inset, lfTop, lfWidth, lfMainHeight), mOList.MainOf(liShown), lOMain);

            if (mOList.HasDetail(liShown))
                pOKit.HelpText(new Rect(Inset + DetailIndent, lfTop + lfMainHeight, lfWidth - DetailIndent, mOList.DetailHeightOf(liShown)),
                    mOList.DetailOf(liShown), lODetail);
        }

        pOKit.EndScroll();
    }

    /// <summary>The four switches along the row, flowing onto further rows when the view is narrow; a change is
    /// kept in the settings at once. pfHeight: the rows' height.</summary>
    private UWCombatFilter fFilters(UWKitRows pOKit, Rect pORow, UWCombatFilter peFilter, int piSize, out float pfHeight)
    {
        float lfX = pORow.x;
        float lfY = pORow.y;
        UWCombatFilter leFilter = peFilter;

        for (int liAt = 0; liAt < msFilters.Length; liAt++)
        {
            string lsText = UWText.T(msFilterIds[liAt]);
            float lfWidth = pOKit.ToggleWidth(lsText, piSize);
            bool lbOn = (leFilter & msFilters[liAt]) != 0;

            if (lfX > pORow.x && lfX + lfWidth > pORow.xMax)
            {
                lfX = pORow.x;
                lfY += pORow.height + FilterRowGap;
            }

            if (pOKit.Toggle(new Rect(lfX, lfY, lfWidth, pORow.height), lbOn, lsText, piSize) != lbOn)
                leFilter ^= msFilters[liAt];

            lfX += lfWidth + FilterSpacing;
        }

        if (leFilter != peFilter)
        {
            UWUserSettings.CombatLogFilter = (int)leFilter;
            UWUserSettings.Save();
        }

        pfHeight = lfY + pORow.height - pORow.y;

        return leFilter;
    }

    /// <summary>
    /// A rich line's rows at the view's width (UWCombatLogList.Layout): its words placed one after another as the text's
    /// wrap places them, a word wider than the row on rows of its own. A word is measured by its pieces (a bold piece in
    /// bold, the colour tags take no room), each piece once; the row is WrapSlack narrower than the text's.
    /// </summary>
    private int fRows(string psRich, bool pbDetail)
    {
        UWKitRows.HelpLook lOLook = pbDetail ? mODetailLook : mOMainLook;
        float lfRoom = Mathf.Max(1f, (pbDetail ? mfTextWidth - DetailIndent : mfTextWidth) - WrapSlack);
        float lfSpace = fSpaceWidth(lOLook);
        int liRows = 1;
        float lfRow = 0f;
        float lfWord = 0f;
        bool lbBold = false;

        mOPiece.Clear();

        for (int liAt = 0; liAt <= psRich.Length; liAt++)
        {
            char lcChar = liAt < psRich.Length ? psRich[liAt] : ' ';

            if (lcChar == '<')
            {
                int liEnd = psRich.IndexOf('>', liAt);

                if (liEnd > liAt)
                {
                    lfWord += fPieceWidth(lOLook, lbBold);

                    string lsTag = psRich.Substring(liAt + 1, liEnd - liAt - 1);

                    if (lsTag == "b")
                        lbBold = true;
                    else if (lsTag == "/b")
                        lbBold = false;

                    liAt = liEnd;

                    continue;
                }
            }

            if (lcChar != ' ')
            {
                mOPiece.Append(lcChar);

                continue;
            }

            lfWord += fPieceWidth(lOLook, lbBold);

            if (lfWord <= 0f)
                continue;

            if (lfRow <= 0f)
                lfRow = lfWord;
            else if (lfRow + lfSpace + lfWord > lfRoom)
            {
                liRows++;
                lfRow = lfWord;
            }
            else
                lfRow += lfSpace + lfWord;

            // A word wider than a row breaks over rows of its own.
            while (lfRow > lfRoom)
            {
                liRows++;
                lfRow -= lfRoom;
            }

            lfWord = 0f;
        }

        return liRows;
    }

    /// <summary>The piece gathered so far, measured (once per text) and emptied.</summary>
    private float fPieceWidth(in UWKitRows.HelpLook pOLook, bool pbBold)
    {
        if (mOPiece.Length == 0)
            return 0f;

        string lsPiece = mOPiece.ToString();

        mOPiece.Clear();

        return fWidth(lsPiece, pOLook, pbBold);
    }

    private float fWidth(string psText, in UWKitRows.HelpLook pOLook, bool pbBold)
    {
        var lOKey = (psText, pbBold, pOLook.Size);

        if (mOWidths.TryGetValue(lOKey, out float lfWidth))
            return lfWidth;

        UWKitRows.HelpLook lOPlain = pOLook;

        lOPlain.Bold = pbBold;
        lOPlain.Rich = false;
        lOPlain.Wraps = false;
        lfWidth = mOKit.HelpTextWidth(psText, lOPlain);
        mOWidths[lOKey] = lfWidth;

        return lfWidth;
    }

    /// <summary>A space's width: "x x" less "xx".</summary>
    private float fSpaceWidth(in UWKitRows.HelpLook pOLook)
    {
        return Mathf.Max(0f, fWidth("x x", pOLook, false) - fWidth("xx", pOLook, false));
    }
}
