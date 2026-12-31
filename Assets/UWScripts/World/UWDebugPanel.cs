using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE DEBUG PANEL ON THE KIT: the F1 overlay's report and the debug tools' tab, drawn by UWKitRows on a canvas of
    /// its own (UWUiSorting.DebugPanel) in LateUpdate.
    ///
    ///   - TWO TABS, Report and Tools: the report is the F1 overlay (Shift+F1), the tools the spell list
    ///     and the jump field of Shift+F10 and Shift+F7 (UWDebugTools draws its tab here).
    ///   - THE REPORT'S SECTIONS (UWDebugReport, engine-free) under a heading each, a label column and a
    ///     value column aligned, the game variables and the creature record's numbers as a grid; two
    ///     columns of sections side by side when the window is wide, one when narrow (UWDebugColumns), the
    ///     panel never wider than two thirds of the window nor taller than most of it - a scroll bar when
    ///     the sections are taller.
    ///   - A HEADING FOLDS its section and unfolds it again (a click, the pad pointer's A as well); the
    ///     folded sections are kept in the settings (UWUserSettings.DebugFolded, UWDebugFolds' text),
    ///     saved only when a heading is clicked.
    ///   - A VALUE THAT CHANGED LIGHTS UP for about a second (UWDebugFlash, by the clock): a trap that
    ///     fires, a creature's goal or last event.
    ///
    /// THE LOOK is the kit windows' (UWGuiTheme's palette, the interface font) on a dark ground the world
    /// shows through; the layout is on UWGuiTheme's 720 lines and scales with the window as the other kit
    /// windows do. The texts are English literals - a developer tool, not translated. It keeps the Plain
    /// palette whatever window theme is chosen: its own colours read UWGuiTheme.Plain, its drawer has it fixed.
    /// </summary>
    public sealed class UWDebugPanel
    {
        /// <summary>What a click on the tab row asks of the panel's owner.</summary>
        public enum ActionEnum
        {
            None,

            /// <summary>The Report tab: the report shown, the tools closed.</summary>
            ShowReport,

            /// <summary>The Tools tab: the tools opened.</summary>
            ShowTools
        }

        // ------------------------------------------------- Measures, in UWGuiTheme's layout units

        private const float Margin = 8f;

        private const float Pad = 8f;

        private const float TabHeight = 24f;

        private const float TabPadding = 14f;

        private const float TabGap = 6f;

        private const float HeadingHeight = 22f;

        private const float SectionGap = 6f;

        /// <summary>One column of sections; two side by side when the window is wide.</summary>
        private const float ColumnWidth = 380f;

        private const float MinColumnWidth = 240f;

        private const float ColumnGap = 12f;

        /// <summary>Inside a section, left and right of its rows.</summary>
        private const float Inset = 6f;

        /// <summary>Between the label column and the values.</summary>
        private const float LabelGap = 10f;

        /// <summary>The label column takes at most this share of the column.</summary>
        private const float MaxLabelShare = 0.45f;

        /// <summary>Between a grid cell's label and its value, and between two cells.</summary>
        private const float CellInnerGap = 5f;

        private const float CellGap = 12f;

        /// <summary>The panel takes at most these shares of the window, so the view stays in sight.</summary>
        private const float MaxWidthShare = 0.66f;

        private const float MaxHeightShare = 0.85f;

        /// <summary>The tools' tab: the old spell box's size, a little wider for the columns.</summary>
        private const float ToolsWidth = 600f;

        private const float ToolsHeight = 440f;

        public const int TextSize = 13;

        private const int HeadingSize = 14;

        private const int SubSize = 12;

        private const int TabSize = 14;

        // ------------------------------------------------- Colours

        /// <summary>The panel's ground: dark and see-through, so the world shows.</summary>
        private static readonly Color s_ground = new Color(0.04f, 0.04f, 0.05f, 0.72f);

        private static readonly Color s_headingGround = new Color(0.14f, 0.14f, 0.16f, 0.85f);

        private static readonly Color s_headingHover = new Color(0.22f, 0.22f, 0.26f, 0.92f);

        private static readonly Color s_tabGround = new Color(0.09f, 0.09f, 0.11f, 0.85f);

        private static readonly Color s_labelColour = new Color(0.70f, 0.70f, 0.72f, 1f);

        /// <summary>The light of a changed value at full strength (the accent, half see-through).</summary>
        private const float FlashAlpha = 0.45f;

        // ------------------------------------------------- State

        private readonly UWKitRows _kit;

        private readonly UWDebugFlash _flash = new UWDebugFlash();

        /// <summary>The folded sections' text as last read or written, and its ids.</summary>
        private string _foldedText;

        private HashSet<string> _folded;

        private Vector2 _scroll;

        private bool _reportShown;

        private readonly UWUserSettings _settings;

        /// <summary>The panel stands on the screen this frame.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Where the panel stands, in screen pixels with y up (as the mouse reports it), for
        /// the block of the game's buttons over it.</summary>
        public Rect ScreenRect { get; private set; }

        public UWDebugPanel(UWSceneObjects scene, Transform owner)
        {
            _settings = scene.Settings;
            _kit = new UWKitRows(scene, owner, UWUiSorting.DebugPanel, UWDataImport.UWData.UWPointerLayer.DebugPanel) { FixedPalette = UWGuiTheme.Plain };
        }

        /// <summary>The text field's typing ends with the panel (the owner's OnDestroy).</summary>
        public void Dispose()
        {
            _kit.Dispose();
        }

        private static UWKitRows.HelpLook Look(int size, Color colour, TextAnchor anchor = TextAnchor.UpperLeft, bool wraps = false, bool bold = false)
        {
            return new UWKitRows.HelpLook { Size = size, Colour = colour, Anchor = anchor, Wraps = wraps, Bold = bold };
        }

        private static Color EmphasisColour(UWDebugEmphasis emphasis)
        {
            switch (emphasis)
            {
                case UWDebugEmphasis.Dim: return UWGuiTheme.Plain.DimText;
                case UWDebugEmphasis.Warning: return UWGuiTheme.Plain.Error;
                case UWDebugEmphasis.Accent: return UWGuiTheme.Plain.Accent;
                default: return UWGuiTheme.Plain.Text;
            }
        }

        // ------------------------------------------------- The frame

        /// <summary>
        /// Draws the panel for this frame: not shown, the canvas goes dark; with tools the tools' tab
        /// (UWDebugTools.DrawTab), else report's sections. Returns what a click on the tab row asks for.
        /// </summary>
        public ActionEnum Draw(bool shown, UWDebugReport report, UWDebugTools tools)
        {
            _kit.Begin(shown, false, false, false);
            IsShown = shown;

            if (!shown)
            {
                _flash.Reset();
                _reportShown = false;
                ScreenRect = default;

                return ActionEnum.None;
            }

            if (_folded == null || _foldedText != _settings.DebugFolded)
            {
                _foldedText = _settings.DebugFolded;
                _folded = UWDebugFolds.Parse(_foldedText);
            }

            bool showsTools = tools != null || report == null;
            float availableWidth = Mathf.Max(MinColumnWidth + (2f * Pad), (_kit.Width * MaxWidthShare) - Margin);
            float availableHeight = (UWGuiTheme.ReferenceHeight * MaxHeightShare) - Margin;
            float top = Margin + Pad + TabHeight + TabGap;
            Rect panel;
            ActionEnum action;

            if (showsTools)
            {
                float width = Mathf.Min(ToolsWidth, _kit.Width - (2f * Margin) - (2f * Pad));
                float height = Mathf.Min(ToolsHeight, availableHeight - (top - Margin) - Pad);

                panel = new Rect(Margin, Margin, width + (2f * Pad), (top - Margin) + height + Pad);
                _kit.Fill(panel, s_ground);
                action = Tabs(panel, true, "Shift+F7 jump   Shift+F10 spells   Esc closes");

                if (tools != null)
                    tools.DrawTab(_kit, new Rect(Margin + Pad, top, width, height));

                _flash.Reset();
                _reportShown = false;
            }
            else
            {
                if (!_reportShown)
                    _flash.Reset();

                _reportShown = true;
                _flash.Note(report, Time.unscaledTime);
                panel = Report(report, availableWidth, availableHeight, top, out action);
            }

            _kit.End();

            float scale = UWGuiTheme.Scale;

            ScreenRect = new Rect(panel.x * scale, Screen.height - (panel.yMax * scale), panel.width * scale, panel.height * scale);

            return action;
        }

        /// <summary>The tab row along the panel's top, and the hint on its right.</summary>
        private ActionEnum Tabs(Rect panel, bool tools, string hint)
        {
            UWKitRows.HelpLook look = Look(TabSize, UWGuiTheme.Plain.Text, TextAnchor.MiddleCenter);
            float x = panel.x + Pad;
            float y = panel.y + Pad;
            ActionEnum action = ActionEnum.None;

            if (Tab(ref x, y, "Report", !tools, look) && tools)
                action = ActionEnum.ShowReport;

            x += 2f;

            if (Tab(ref x, y, "Tools", tools, look) && !tools)
                action = ActionEnum.ShowTools;

            UWKitRows.HelpLook hintLook = Look(SubSize, UWGuiTheme.Plain.DimText, TextAnchor.MiddleRight);
            float right = panel.xMax - Pad;

            _kit.HelpText(new Rect(x + 8f, y, Mathf.Max(0f, right - x - 8f), TabHeight), hint, hintLook);

            return action;
        }

        private bool Tab(ref float x, float y, string text, bool active, UWKitRows.HelpLook look)
        {
            float width = _kit.HelpTextWidth(text, look) + (2f * TabPadding);
            UWKitRows.HelpLook tabLook = look;

            tabLook.Colour = active ? UWGuiTheme.Plain.Accent : UWGuiTheme.Plain.DimText;

            bool clicked = _kit.HelpButton(new Rect(x, y, width, TabHeight), text, tabLook,
                active ? s_headingGround : s_tabGround, s_headingHover, UWGuiTheme.Plain.Text);

            x += width;

            return clicked;
        }

        // ------------------------------------------------- The report

        /// <summary>The measures of one section in a column: its height, its label column, its grid.</summary>
        private struct SectionLayout
        {
            public float Height;

            public float LabelWidth;

            public float CellWidth;

            public int CellsPerRow;
        }

        private float LineHeight => _kit.HelpTextHeight("Ay", Look(TextSize, UWGuiTheme.Plain.Text), 1000f) + 2f;

        private Rect Report(UWDebugReport report, float availableWidth, float availableHeight, float top, out ActionEnum action)
        {
            int count = report.Sections.Count;
            float columnSize = Mathf.Max(MinColumnWidth, Mathf.Min(ColumnWidth, availableWidth - (2f * Pad) - UWKitRows.ScrollBarRoom));
            int columns = report.IsCritterTrace ? 1 : UWDebugColumns.Count(availableWidth - (2f * Pad) - UWKitRows.ScrollBarRoom, columnSize, ColumnGap);
            SectionLayout[] layouts = new SectionLayout[count];
            float[] heights = new float[count];
            int[] columnOf = new int[count];

            for (int at = 0; at < count; at++)
            {
                layouts[at] = Measure(report.Sections[at], columnSize);
                heights[at] = layouts[at].Height;
            }

            float content = Mathf.Max(LineHeight, UWDebugColumns.Split(heights, columns, columnOf) - SectionGap);
            float viewHeight = Mathf.Min(content, availableHeight - (top - Margin) - Pad);
            bool scrolls = content > viewHeight + 0.5f;
            float contentWidth = (columns * columnSize) + ((columns - 1) * ColumnGap);
            float viewWidth = contentWidth + (scrolls ? UWKitRows.ScrollBarRoom + 4f : 0f);
            Rect panel = new Rect(Margin, Margin, viewWidth + (2f * Pad), (top - Margin) + viewHeight + Pad);

            _kit.Fill(panel, s_ground);
            action = Tabs(panel, false, report.Footer);

            Rect view = new Rect(Margin + Pad, top, viewWidth, viewHeight);

            _scroll = _kit.BeginScroll(view, _scroll, new Rect(0f, 0f, viewWidth, content));

            float[] y = new float[2];

            for (int at = 0; at < count; at++)
            {
                int column = columnOf[at];
                float x = column * (columnSize + ColumnGap);

                DrawSection(report.Sections[at], layouts[at], x, y[column], columnSize);
                y[column] += layouts[at].Height;
            }

            _kit.EndScroll();

            return panel;
        }

        private bool IsFolded(UWDebugSection section)
        {
            return _folded.Contains(section.Id);
        }

        /// <summary>A section's measures in a column of width: the heading, and unfolded its rows - the
        /// label column as wide as its longest label (at most MaxLabelShare), a value wrapped below its
        /// first line when it is longer than the value column, the cells in as many per line as fit.</summary>
        private SectionLayout Measure(UWDebugSection section, float width)
        {
            SectionLayout layout = new SectionLayout { Height = HeadingHeight + SectionGap, CellsPerRow = 1 };

            if (IsFolded(section))
                return layout;

            UWKitRows.HelpLook text = Look(TextSize, UWGuiTheme.Plain.Text);
            float inner = width - (2f * Inset);
            float label = 0f;
            float cell = 0f;

            foreach (UWDebugRow row in section.Rows)
            {
                if (row.Is(UWDebugRowFlags.Cell))
                    cell = Mathf.Max(cell, _kit.HelpTextWidth(row.Label, text) + CellInnerGap + _kit.HelpTextWidth(row.Value, text) + CellGap);
                else if (!row.Is(UWDebugRowFlags.Sub))
                    label = Mathf.Max(label, _kit.HelpTextWidth(row.Label, text));
            }

            layout.LabelWidth = label > 0f ? Mathf.Min(label + LabelGap, inner * MaxLabelShare) : 0f;
            layout.CellsPerRow = cell > 0f ? Mathf.Max(1, Mathf.FloorToInt(inner / cell)) : 1;
            layout.CellWidth = inner / layout.CellsPerRow;

            float line = LineHeight;
            float height = 2f;
            int cellsInLine = 0;

            foreach (UWDebugRow row in section.Rows)
            {
                if (row.Is(UWDebugRowFlags.Cell))
                {
                    if (cellsInLine == 0)
                        height += line;

                    cellsInLine = (cellsInLine + 1) % layout.CellsPerRow;

                    continue;
                }

                cellsInLine = 0;
                height += RowHeight(row, layout, inner);
            }

            layout.Height += height + 2f;

            return layout;
        }

        private float ValueWidth(UWDebugRow row, SectionLayout layout, float inner)
        {
            return string.IsNullOrEmpty(row.Label) ? inner : inner - layout.LabelWidth;
        }

        private float RowHeight(UWDebugRow row, SectionLayout layout, float inner)
        {
            if (row.Is(UWDebugRowFlags.Sub))
                return LineHeight + 2f;

            float value = _kit.HelpTextHeight(row.Value, Look(TextSize, UWGuiTheme.Plain.Text, TextAnchor.UpperLeft, true), ValueWidth(row, layout, inner));

            return Mathf.Max(LineHeight, value + 2f);
        }

        /// <summary>A section at (x, y) of the content: its heading, which folds it, and unfolded its
        /// rows, sub headings and grid.</summary>
        private void DrawSection(UWDebugSection section, SectionLayout layout, float x, float y, float width)
        {
            bool folded = IsFolded(section);
            UWKitRows.HelpLook heading = Look(HeadingSize, UWGuiTheme.Plain.Accent, TextAnchor.MiddleLeft, false, true);

            // "+" and "-" rather than arrows: the interface font has them for certain.
            if (_kit.HelpButton(new Rect(x, y, width, HeadingHeight), (folded ? "  +  " : "  -  ") + section.Title, heading,
                s_headingGround, s_headingHover, UWGuiTheme.Plain.Text))
                ToggleFold(section.Id);

            if (folded)
                return;

            UWKitRows.HelpLook label = Look(TextSize, s_labelColour);
            UWKitRows.HelpLook value = Look(TextSize, UWGuiTheme.Plain.Text, TextAnchor.UpperLeft, true);
            UWKitRows.HelpLook sub = Look(SubSize, UWGuiTheme.Plain.DimText, TextAnchor.LowerLeft, false, true);
            float inner = width - (2f * Inset);
            float left = x + Inset;
            float rowY = y + HeadingHeight + 2f;
            float line = LineHeight;
            float now = Time.unscaledTime;
            int cell = 0;

            foreach (UWDebugRow row in section.Rows)
            {
                float flash = _flash.Strength(section, row, now);

                value.Colour = EmphasisColour(row.Emphasis);

                if (row.Is(UWDebugRowFlags.Cell))
                {
                    // A grid cell: its label, its value right after it.
                    float cellX = left + (cell * layout.CellWidth);
                    float labelWidth = _kit.HelpTextWidth(row.Label, label);
                    Rect valueRect = new Rect(cellX + labelWidth + CellInnerGap, rowY, Mathf.Max(1f, layout.CellWidth - labelWidth - CellInnerGap), line);

                    _kit.HelpText(new Rect(cellX, rowY, labelWidth + 1f, line), row.Label, label);
                    Flash(valueRect, _kit.HelpTextWidth(row.Value, value), flash);
                    value.Wraps = false;
                    _kit.HelpText(valueRect, row.Value, value);
                    value.Wraps = true;

                    cell++;

                    if (cell >= layout.CellsPerRow)
                    {
                        cell = 0;
                        rowY += line;
                    }

                    continue;
                }

                if (cell > 0)
                {
                    cell = 0;
                    rowY += line;
                }

                float height = RowHeight(row, layout, inner);

                if (row.Is(UWDebugRowFlags.Sub))
                {
                    _kit.HelpText(new Rect(left, rowY, inner, height), row.Label, sub);
                    rowY += height;

                    continue;
                }

                float valueWidth = ValueWidth(row, layout, inner);
                Rect rect = new Rect(left + inner - valueWidth, rowY, valueWidth, height);

                if (!string.IsNullOrEmpty(row.Label))
                    _kit.HelpText(new Rect(left, rowY, layout.LabelWidth - 2f, line), row.Label, label);

                Flash(rect, Mathf.Min(valueWidth, _kit.HelpTextWidth(row.Value, value)), flash);
                _kit.HelpText(rect, row.Value, value);
                rowY += height;
            }
        }

        /// <summary>The light behind a changed value, as wide as the value's text.</summary>
        private void Flash(Rect rect, float textWidth, float strength)
        {
            if (strength <= 0.01f)
                return;

            Color accent = UWGuiTheme.Plain.Accent;

            _kit.Fill(new Rect(rect.x - 2f, rect.y, Mathf.Max(6f, textWidth + 4f), rect.height),
                new Color(accent.r, accent.g, accent.b, FlashAlpha * strength));
        }

        /// <summary>Folds or unfolds a section and keeps it in the settings - saved now, on the change only.</summary>
        private void ToggleFold(string id)
        {
            _foldedText = UWDebugFolds.Toggle(_foldedText, id);
            _folded = UWDebugFolds.Parse(_foldedText);
            _settings.DebugFolded = _foldedText;
            _settings.Save();
        }
    }
}
