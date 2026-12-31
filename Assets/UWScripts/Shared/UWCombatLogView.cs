using System.Text;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE COMBAT LOG'S VIEW: what the modern window (UWModernCombatLog) and the help's Combat tab
    /// (UWHelpCombatTab) both draw into their room on the kit - the four filters as switches along the top, then the lines,
    /// scrolled, the newest at the bottom. No export: the saves keep the log's files anyway.
    ///
    ///   - RECORDED ONCE, FILTERED HERE: the filters are one setting for both views (UWUserSettings.CombatLogFilter), and a
    ///     filter switched on shows its earlier lines too (UWCombatLogList).
    ///   - ONLY THE LINES IN SIGHT ARE DRAWN, however long the log: each shown line's top is known (UWCombatLogList.Layout),
    ///     the first in sight found by halving, the drawing stops below the view.
    ///   - A LINE WIDER THAN THE VIEW WRAPS. Its rows are counted from its words'
    ///     widths, each word measured once (Rows), so a resize does not measure every line anew; the count wraps a little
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

        private static readonly string[] s_filterIds =
        {
            "combat.filter.player", "combat.filter.creatures", "combat.filter.other", "combat.filter.details"
        };

        private static readonly UWCombatFilter[] s_filters =
        {
            UWCombatFilter.PlayerBlows, UWCombatFilter.CreatureBlows, UWCombatFilter.Other, UWCombatFilter.Details
        };

        private readonly System.Func<UWSceneObjects> _scene;

        private UWModernUi Modern => _scene().Modern;

        /// <param name="scene">The scene's objects, for the settings and the modern interface, whose message box's text size the
        /// lines take; asked while drawing.</param>
        public UWCombatLogView(System.Func<UWSceneObjects> scene)
        {
            _scene = scene;
        }

        private readonly UWCombatLogList _list = new UWCombatLogList();

        private Vector2 _scroll;

        /// <summary>The view stood at its bottom last frame: new lines keep it there.</summary>
        private bool _atBottom = true;

        /// <summary>A piece of a word's width by its text, its boldness and its size, in layout units (Rows).</summary>
        private readonly System.Collections.Generic.Dictionary<(string, bool, int), float> _widths =
            new System.Collections.Generic.Dictionary<(string, bool, int), float>();

        private float _widthsScale = -1f;

        private UWKitRows _kit;

        private UWKitRows.HelpLook _mainLook;

        private UWKitRows.HelpLook _detailLook;

        /// <summary>The width a line's rows are counted for (the detail line's is DetailIndent less).</summary>
        private float _textWidth;

        private readonly StringBuilder _piece = new StringBuilder();

        /// <summary>
        /// The lines' text size in layout units: the modern message box's (UWModernMessageBox: the UI's font size times the
        /// box's own size, at least 9 pixels) brought from screen pixels to the kit's units (hand test 352: as big as the
        /// message log's text).
        /// </summary>
        private int MainSize =>
            Mathf.Max(SmallestSize, Mathf.RoundToInt(Mathf.Max(9, Mathf.RoundToInt(Modern.FontSize
                * (Modern.Layout.Percent(UWModernLayout.ElementEnum.Messages) / 100f))) / Mathf.Max(0.01f, UWGuiTheme.Scale)));

        /// <summary>The view is shown again (the window opened, the tab chosen): at the newest line.</summary>
        public void OnShown()
        {
            _atBottom = true;
        }

        /// <summary>The lines' text size in layout units (the modern window's own settings row takes it too).</summary>
        public int TextSize => MainSize;

        /// <summary>A settings row's height at TextSize: the filters' rows, the window's Background row.</summary>
        public float RowHeight => Mathf.Max(FilterRow, Mathf.Ceil(MainSize * 1.6f));

        /// <summary>Draws the view into room on kit: the filters, the lines.</summary>
        public void Draw(UWKitRows kit, Rect room, UWSceneObjects scene)
        {
            float filters = DrawFilters(kit, room) + FilterGap;

            DrawLines(kit, new Rect(room.x, room.y + filters, room.width, Mathf.Max(0f, room.height - filters)), scene);
        }

        /// <summary>The four filters at the top of room, flowing onto further rows; returns their rows' height.</summary>
        public float DrawFilters(UWKitRows kit, Rect room)
        {
            Filters(kit, new Rect(room.x, room.y, room.width, RowHeight), (UWCombatFilter)_scene().Settings.CombatLogFilter, MainSize,
                out float filters);

            return filters;
        }

        /// <summary>The lines in room, scrolled, kept at the newest while the view stands at its bottom. bar false hides
        /// the scroll bar (the window without the pointer on it); the lines keep its room, so they do not wrap
        /// anew when it comes.</summary>
        public void DrawLines(UWKitRows kit, Rect room, UWSceneObjects scene, bool bar = true)
        {
            UWCombatFilter filter = (UWCombatFilter)_scene().Settings.CombatLogFilter;
            float y = room.y;
            int mainSize = MainSize;

            UWKitRows.HelpLook main = UWHelpKitFlow.Look(UWHelpLookEnum.Text);
            UWKitRows.HelpLook detail = UWHelpKitFlow.Look(UWHelpLookEnum.Dim);

            main.Size = mainSize;
            main.Rich = true;
            main.Wraps = true;
            detail.Size = Mathf.Max(SmallestSize, mainSize - DetailSmaller);
            detail.Rich = true;
            detail.Wraps = true;

            Rect view = new Rect(room.x, y, room.width, Mathf.Max(0f, room.yMax - y));
            DataImport data = scene.Data;

            _list.Refresh(scene.Session.CombatLog, filter, scene.Session.Texts, UWText.LanguageVersion);

            float mainRow = kit.HelpTextHeight("Ay", main, 1000f);
            float detailRow = kit.HelpTextHeight("Ay", detail, 1000f);
            float mainPitch = mainRow + 2f;
            float detailPitch = detailRow + 1f;
            float width = view.width - UWKitRows.ScrollBarRoom - Inset;

            _kit = kit;
            _mainLook = main;
            _detailLook = detail;
            _textWidth = width;

            if (_widthsScale != UWGuiTheme.Scale || _widths.Count > WidthsKept)
            {
                _widths.Clear();
                _widthsScale = UWGuiTheme.Scale;
            }

            _list.Layout(mainPitch, kit.HelpTextHeight("Ay\nAy", main, 1000f) - mainRow, detailPitch,
                kit.HelpTextHeight("Ay\nAy", detail, 1000f) - detailRow,
                (Mathf.RoundToInt(width) * 1000) + (Mathf.RoundToInt(UWGuiTheme.Scale * 100f) % 1000), Rows);

            if (_list.Shown.Count == 0)
            {
                kit.HelpText(new Rect(view.x + Inset, view.y, view.width - Inset, mainPitch), UWText.T("combat.window.empty"), detail);
                _atBottom = true;

                return;
            }

            float scrollRoom = Mathf.Max(0f, _list.Height - view.height);

            if (_atBottom)
                _scroll.y = scrollRoom;

            _scroll = kit.BeginScroll(view, _scroll, new Rect(0f, 0f, view.width, _list.Height), bar);
            _atBottom = _scroll.y >= scrollRoom - 0.5f;

            float bottom = _scroll.y + view.height;

            for (int shown = _list.FirstBelow(_scroll.y); shown < _list.Shown.Count; shown++)
            {
                float top = _list.TopOf(shown);

                if (top >= bottom)
                    break;

                float mainHeight = _list.MainHeightOf(shown);

                kit.HelpText(new Rect(Inset, top, width, mainHeight), _list.MainOf(shown), main);

                if (_list.HasDetail(shown))
                    kit.HelpText(new Rect(Inset + DetailIndent, top + mainHeight, width - DetailIndent, _list.DetailHeightOf(shown)),
                        _list.DetailOf(shown), detail);
            }

            kit.EndScroll();
        }

        /// <summary>The four switches along the row, flowing onto further rows when the view is narrow; a change is
        /// kept in the settings at once. height: the rows' height.</summary>
        private UWCombatFilter Filters(UWKitRows kit, Rect row, UWCombatFilter filter, int size, out float height)
        {
            float x = row.x;
            float y = row.y;
            UWCombatFilter newFilter = filter;

            for (int at = 0; at < s_filters.Length; at++)
            {
                string text = UWText.T(s_filterIds[at]);
                float width = kit.ToggleWidth(text, size);
                bool on = (newFilter & s_filters[at]) != 0;

                if (x > row.x && x + width > row.xMax)
                {
                    x = row.x;
                    y += row.height + FilterRowGap;
                }

                if (kit.Toggle(new Rect(x, y, width, row.height), on, text, size) != on)
                    newFilter ^= s_filters[at];

                x += width + FilterSpacing;
            }

            if (newFilter != filter)
            {
                _scene().Settings.CombatLogFilter = (int)newFilter;
                _scene().Settings.Save();
            }

            height = y + row.height - row.y;

            return newFilter;
        }

        /// <summary>
        /// A rich line's rows at the view's width (UWCombatLogList.Layout): its words placed one after another as the text's
        /// wrap places them, a word wider than the row on rows of its own. A word is measured by its pieces (a bold piece in
        /// bold, the colour tags take no room), each piece once; the row is WrapSlack narrower than the text's.
        /// </summary>
        private int Rows(string rich, bool detail)
        {
            UWKitRows.HelpLook look = detail ? _detailLook : _mainLook;
            float room = Mathf.Max(1f, (detail ? _textWidth - DetailIndent : _textWidth) - WrapSlack);
            float space = SpaceWidth(look);
            int rows = 1;
            float row = 0f;
            float word = 0f;
            bool bold = false;

            _piece.Clear();

            for (int at = 0; at <= rich.Length; at++)
            {
                char letter = at < rich.Length ? rich[at] : ' ';

                if (letter == '<')
                {
                    int end = rich.IndexOf('>', at);

                    if (end > at)
                    {
                        word += PieceWidth(look, bold);

                        string tag = rich.Substring(at + 1, end - at - 1);

                        if (tag == "b")
                            bold = true;
                        else if (tag == "/b")
                            bold = false;

                        at = end;

                        continue;
                    }
                }

                if (letter != ' ')
                {
                    _piece.Append(letter);

                    continue;
                }

                word += PieceWidth(look, bold);

                if (word <= 0f)
                    continue;

                if (row <= 0f)
                    row = word;
                else if (row + space + word > room)
                {
                    rows++;
                    row = word;
                }
                else
                    row += space + word;

                // A word wider than a row breaks over rows of its own.
                while (row > room)
                {
                    rows++;
                    row -= room;
                }

                word = 0f;
            }

            return rows;
        }

        /// <summary>The piece gathered so far, measured (once per text) and emptied.</summary>
        private float PieceWidth(in UWKitRows.HelpLook look, bool bold)
        {
            if (_piece.Length == 0)
                return 0f;

            string piece = _piece.ToString();

            _piece.Clear();

            return Width(piece, look, bold);
        }

        private float Width(string text, in UWKitRows.HelpLook look, bool bold)
        {
            var key = (text, bold, look.Size);

            if (_widths.TryGetValue(key, out float width))
                return width;

            UWKitRows.HelpLook plain = look;

            plain.Bold = bold;
            plain.Rich = false;
            plain.Wraps = false;
            width = _kit.HelpTextWidth(text, plain);
            _widths[key] = width;

            return width;
        }

        /// <summary>A space's width: "x x" less "xx".</summary>
        private float SpaceWidth(in UWKitRows.HelpLook look)
        {
            return Mathf.Max(0f, Width("x x", look, false) - Width("xx", look, false));
        }
    }
}
