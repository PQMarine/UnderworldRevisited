using System;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE ONE DRAWER OF THE SETUP PAGES: walks a page's rows top down
    /// and turns each into its row call, reading the value from the row's setting (or the row's
    /// own Get) and writing a change back. It draws through IUWRows (the kit, UWKitRows).
    ///
    /// THE RULES IT KEEPS:
    ///   - A row whose setting or own rule greys it is drawn greyed, and the rows after it are drawn
    ///     as before (the drawer switches input back on after such a row).
    ///   - A plain setting is written through the table and the file saved at once; a row with its
    ///     own writing (UWSoundOptions, UWColourVision, UWWorldResolution) saves as that writing does,
    ///     never a second time.
    ///   - A slider counts as changed when the value shown moves by its format's step (a whole per
    ///     cent, a whole millisecond, a whole degree or multiple), or at all for the two-decimal and
    ///     shade-step rows - so the file is written once a shown step changes, not every frame.
    ///   - Then the setting's effect (UWUserSettings.Changed) and the row's OnChange.
    ///
    /// The page's LABEL COLUMN IS SIZED BY ITS TEXT (MeasureLabelShift): where a label does not fit the
    /// width it was laid out with, the column grows and everything right of it moves along.
    /// </summary>
    public sealed class UWSetupPageDrawer
    {
        private readonly IUWRows _rows;

        private readonly UWUserSettings _settings;

        public UWSetupPageDrawer(IUWRows rows, UWUserSettings settings)
        {
            _rows = rows;
            _settings = settings;
        }

        /// <summary>Draws the page's rows from (left, top) over inner; returns where the next row
        /// would stand.</summary>
        public float Draw(UWSetupPage page, float left, float top, float inner)
        {
            UWUserData data = _settings.Data;
            float nextTop = top;
            float shift = MeasureLabelShift(page, data);

            foreach (UWSetupRow row in page.Rows)
            {
                if (!IsVisible(row, data))
                    continue;

                bool greys = row.EnabledWhen != null || (row.Def != null && row.Def.EnabledWhen != null);

                if (greys)
                    _rows.Enabled = row.EnabledWhen != null ? row.EnabledWhen() : row.Def.IsEnabled(data);

                nextTop = DrawRow(row, data, left, nextTop, inner, shift);

                if (greys)
                    _rows.Enabled = true;
            }

            return nextTop;
        }

        // ------------------------------------------------- The label column sized by its text

        /// <summary>
        /// THE LABEL COLUMN SIZED BY ITS TEXT (so labels do not run into their choices and sliders in a
        /// pseudo-language): how far the
        /// page's label column grows so its widest label fits with a margin (UWRowSizing.LabelShift) - 0
        /// wherever every label fits, so English stays as it was laid out. The column's members: a choice row's
        /// and a slider row's label, and a
        /// switch or a line of a fixed width with a row beside it on the same line (no Advance of its own:
        /// the Sound page's switches beside their volumes, its device heading beside the choices).
        /// </summary>
        private float MeasureLabelShift(UWSetupPage page, UWUserData data)
        {
            if (!_rows.SizesByText)
                return 0f;

            float shift = 0f;

            foreach (UWSetupRow row in page.Rows)
            {
                if (!IsVisible(row, data))
                    continue;

                float text;
                float room;

                switch (row.Kind)
                {
                    case UWSetupRow.KindEnum.ChoiceRow:
                        text = _rows.LabelWidth(Label(row));
                        room = row.ChoiceColumns.LabelWidth;
                        break;

                    case UWSetupRow.KindEnum.Slider when row.SliderColumns.LabelWidth > 0f:
                        text = _rows.LabelWidth(Label(row));
                        room = row.SliderColumns.LabelWidth;
                        break;

                    case UWSetupRow.KindEnum.Toggle when BesideNext(row):
                        text = _rows.ToggleWidth(ToggleText(row));
                        room = row.Width;
                        break;

                    case UWSetupRow.KindEnum.Info when BesideNext(row):
                        text = _rows.TextWidth(Label(row), Look(row.Look));
                        room = row.Width;
                        break;

                    // A button or a list row with one beside it (the Controls window's first tab, cleanup
                    // 8b.2): as wide as its text and padding need, the rows right of it move along.
                    case UWSetupRow.KindEnum.Action when BesideNext(row):
                    case UWSetupRow.KindEnum.Item when BesideNext(row):
                        shift = Math.Max(shift, _rows.FitWidth(Label(row), row.Width) - row.Width);
                        continue;

                    default:
                        continue;
                }

                shift = Math.Max(shift, UWRowSizing.LabelShift(text, room));
            }

            // The labels the window draws itself in the column.
            foreach (System.Collections.Generic.KeyValuePair<string, float> label in page.ColumnLabels)
                shift = Math.Max(shift, UWRowSizing.LabelShift(_rows.LabelWidth(label.Key), label.Value));

            return shift;
        }

        /// <summary>A row of a fixed width at the page's left edge with the next row beside it on the
        /// same line.</summary>
        private static bool BesideNext(UWSetupRow row)
        {
            return row.Width > 0f && row.X <= 0f && row.Advance == 0f;
        }

        /// <summary>Where a row stands with the label column grown by shift: a member of the column
        /// grows with it, a row right of it (X above 0) moves along and keeps its right edge.</summary>
        private static void Shifted(UWSetupRow row, float shift, ref float x, ref float width, ref float widthLess)
        {
            if (row.X > 0f)
            {
                x += shift;

                if (width <= 0f)
                    widthLess += shift;
            }
            else if ((row.Kind == UWSetupRow.KindEnum.Toggle || row.Kind == UWSetupRow.KindEnum.Info
                         || row.Kind == UWSetupRow.KindEnum.Action || row.Kind == UWSetupRow.KindEnum.Item) && BesideNext(row))
            {
                width += shift;
            }
        }

        /// <summary>A choice row's columns with the label column grown by shift (the choices keep the
        /// row's right edge).</summary>
        private static UWChoiceColumns Shifted(in UWChoiceColumns columns, float shift)
        {
            return new UWChoiceColumns(columns.LabelLeft, columns.LabelWidth + shift, columns.ChoicesLeft + shift,
                columns.ChoicesLess + shift);
        }

        /// <summary>A slider row's columns with the label column grown by shift (the slider keeps its
        /// right end, the arrows and the value their places from the right edge).</summary>
        private static UWSliderColumns Shifted(in UWSliderColumns columns, float shift)
        {
            if (columns.LabelWidth <= 0f)
                return columns;

            return new UWSliderColumns(columns.LabelLeft, columns.LabelWidth + shift, columns.SliderLeft + shift,
                columns.SliderLess + shift, columns.ArrowsAt, columns.ValueAt, columns.ValueWidth);
        }

        private static bool IsVisible(UWSetupRow row, UWUserData data)
        {
            if (row.VisibleWhen != null)
                return row.VisibleWhen();

            return row.Def == null || row.Def.IsVisible(data);
        }

        /// <summary>One row; returns where the next one stands. Each row moves down by its own sum, in
        /// the order the dialogs added them, so every place comes out as before to the last bit.</summary>
        private float DrawRow(UWSetupRow row, UWUserData data, float left, float top, float inner, float shift)
        {
            float rowX = row.X;
            float rowWidth = row.Width;
            float rowLess = row.WidthLess;

            // Only where the label column grew (the kit, a label too long for its width); otherwise every
            // place comes out of the same expressions as before.
            if (shift > 0f)
                Shifted(row, shift, ref rowX, ref rowWidth, ref rowLess);

            float x = left + rowX;
            float width = rowWidth > 0f ? rowWidth : inner - rowLess;
            Rect rect = new Rect(x, top, width, row.Height);

            switch (row.Kind)
            {
                case UWSetupRow.KindEnum.Title:
                    _rows.Title(rect, Label(row));
                    break;

                case UWSetupRow.KindEnum.Hint:
                {
                    string hint = row.TextOf != null ? row.TextOf() : (row.Text ?? row.Def.Hint);

                    return top + (Mathf.Max(row.MinHeight, _rows.Hint(x, top, width, hint)) + row.Advance);
                }

                case UWSetupRow.KindEnum.Separator:
                    _rows.Separator(rect);
                    break;

                case UWSetupRow.KindEnum.Space:
                    break;

                // Rows that no longer fit take more lines and push what follows down.
                case UWSetupRow.KindEnum.Toggle:
                {
                    float height = _rows.ToggleHeight(rect.width, ToggleText(row), rect.height);

                    rect.height = height;
                    Toggle(row, data, rect);

                    return top + row.Advance + (height - row.Height);
                }

                case UWSetupRow.KindEnum.Choices:
                case UWSetupRow.KindEnum.ChoiceRow:
                {
                    UWChoiceColumns columns = shift > 0f ? Shifted(row.ChoiceColumns, shift) : row.ChoiceColumns;
                    bool isChoiceRow = row.Kind == UWSetupRow.KindEnum.ChoiceRow;
                    int lines = _rows.ChoiceLines(isChoiceRow ? rect.width - columns.ChoicesLess : rect.width,
                        row.Choices ?? row.Def.ChoiceLabels, isChoiceRow ? 0f : row.Gap);

                    Choices(row, data, rect, columns);

                    return top + row.Advance + ((lines - 1) * row.Height);
                }

                case UWSetupRow.KindEnum.Slider:
                    Slider(row, data, rect, shift > 0f ? Shifted(row.SliderColumns, shift) : row.SliderColumns);
                    break;

                // A button or list row of a fixed width is as wide as its text needs on the kit (cleanup
                // 8b.2: FitWidth, the width laid out in the IMGUI form).
                case UWSetupRow.KindEnum.Action:
                    if (_rows.Action(Fitted(row, rect), Label(row)))
                        row.Press();
                    break;

                case UWSetupRow.KindEnum.Item:
                    if (_rows.Item(Fitted(row, rect), Label(row), row.IsCurrent != null && row.IsCurrent()))
                        row.Press();
                    break;

                case UWSetupRow.KindEnum.Info:
                    _rows.Info(rect, Label(row), Look(row.Look));
                    break;

                case UWSetupRow.KindEnum.Custom:
                    return row.Draw(left, top, inner);
            }

            return top + row.Advance;
        }

        private Rect Fitted(UWSetupRow row, Rect rect)
        {
            return row.Width > 0f ? new Rect(rect.x, rect.y, _rows.FitWidth(Label(row), rect.width), rect.height) : rect;
        }

        private static string Label(UWSetupRow row)
        {
            string text = row.TextOf != null ? row.TextOf() : (row.Text ?? (row.Def != null ? row.Def.Label : null));

            return row.Indent ? "  " + text : text;
        }

        /// <summary>The switch's box and its text two spaces apart, as every toggle of the dialogs.</summary>
        private static string ToggleText(UWSetupRow row)
        {
            return "  " + Label(row);
        }

        private void Toggle(UWSetupRow row, UWUserData data, Rect rect)
        {
            bool before = row.GetOn != null ? row.GetOn() : UWUserSettingsTable.ReadSwitch(row.Def, data);

            bool after = _rows.Toggle(rect, before, ToggleText(row));

            if (after == before)
                return;

            if (row.SetOn != null)
                row.SetOn(after);
            else
            {
                UWUserSettingsTable.WriteSwitch(row.Def, data, after);
                _settings.Save();
            }

            Changed(row);
        }

        private void Choices(UWSetupRow row, UWUserData data, Rect rect, in UWChoiceColumns columns)
        {
            string[] choices = row.Choices ?? row.Def.ChoiceLabels;
            int current = row.GetIndex != null ? row.GetIndex() : IndexOf(row.Def, data);
            int pressed = row.Kind == UWSetupRow.KindEnum.ChoiceRow
                ? _rows.ChoiceRow(rect, columns, Label(row), choices, current, row.TextOnlyChoices)
                : _rows.Choices(rect, choices, current, row.Gap, row.Faced, row.EnabledChoices != null ? row.EnabledChoices() : -1,
                    row.TextOnlyChoices);

            if (pressed < 0 || (pressed == current && !row.PressCurrent))
                return;

            if (row.Choose != null)
                row.Choose(pressed);
            else
            {
                if (row.Def is UWIntSettingDef intDef && intDef.Kind != UWSettingKind.Bool)
                    intDef.Write(data, intDef.ValueAt(pressed));
                else
                    UWUserSettingsTable.WriteSwitch(row.Def, data, (pressed == 1) != row.Def.Invert);

                _settings.Save();
            }

            Changed(row);
        }

        /// <summary>The choice a setting's row shows: a switch's place, else the value's among the
        /// setting's choices.</summary>
        private static int IndexOf(UWSettingDef def, UWUserData data)
        {
            if (def.Kind == UWSettingKind.Bool)
                return UWUserSettingsTable.SwitchIndex(def, data);

            return ((UWIntSettingDef)def).IndexOf(data);
        }

        private void Slider(UWSetupRow row, UWUserData data, Rect rect, in UWSliderColumns columns)
        {
            UWFloatSettingDef def = row.Def as UWFloatSettingDef;
            float before = row.Get != null ? row.Get() : def.Read(data);
            float min = !float.IsNaN(row.Min) ? row.Min : def.Min;
            float max = row.MaxOf != null ? row.MaxOf() : (!float.IsNaN(row.Max) ? row.Max : def.Max);
            float step = !float.IsNaN(row.Step) ? row.Step : def.Step;
            UWSettingFormat format = row.Format != UWSettingFormat.None ? row.Format : (row.Def != null ? row.Def.Format : UWSettingFormat.None);
            // No label where the columns leave it none (a volume beside its switch, the factor under its).
            string label = columns.LabelWidth > 0f ? Label(row) : null;
            Func<float, string> formatter = row.FormatWith ?? FormatOf(format);

            float after = _rows.Slider(rect, _rows.SizesByText ? ValueSized(row, columns, formatter, min, max, before) : columns,
                label, before, min, max, step, row.Clamp, formatter);

            if (!IsChanged(format, before, after))
                return;

            // Written once the drag ends (UWUserSettings.SaveWhenSettled), the row's own setter's saves with it.
            _settings.SaveWhenSettled(() =>
            {
                if (row.Set != null)
                    row.Set(after);
                else
                {
                    def.Write(data, after);
                    _settings.Save();
                }

                Changed(row);
            });
        }

        private void Changed(UWSetupRow row)
        {
            if (row.Def != null)
                _settings.Changed(row.Def);

            if (row.OnChange != null)
                row.OnChange();
        }

        private static UWRowInfoEnum Look(UWSetupRow.LookEnum look)
        {
            switch (look)
            {
                case UWSetupRow.LookEnum.Heading: return UWRowInfoEnum.Heading;
                case UWSetupRow.LookEnum.Dim: return UWRowInfoEnum.Dim;
                case UWSetupRow.LookEnum.Accent: return UWRowInfoEnum.Accent;
                case UWSetupRow.LookEnum.Error: return UWRowInfoEnum.Error;
                default: return UWRowInfoEnum.Row;
            }
        }

        // ------------------------------------------------- Formats

        private static readonly Func<float, string> s_percent = value => Mathf.RoundToInt(value * 100f) + " %";

        private static readonly Func<float, string> s_twoDecimals =
            value => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        private static readonly Func<float, string> s_milliseconds = value => Mathf.RoundToInt(value * 1000f) + " ms";

        private static readonly Func<float, string> s_degrees = value => Mathf.RoundToInt(value) + "°";

        private static readonly Func<float, string> s_factor = value => Mathf.RoundToInt(value) + "x";

        private static readonly Func<float, string> s_shadeSteps = value => value <= 0f ? UWText.T("setup.format.steps_off") : UWText.F("setup.format.steps", value.ToString("0.#"));


        private static readonly Func<float, string> s_wholePercent = value => Mathf.RoundToInt(value) + " %";

        private static readonly Func<float, string> s_number = value => Mathf.RoundToInt(value).ToString();

        /// <summary>How a format writes a value (the dialogs' own texts).</summary>
        public static Func<float, string> FormatOf(UWSettingFormat format)
        {
            switch (format)
            {
                case UWSettingFormat.Percent: return s_percent;
                case UWSettingFormat.TwoDecimals: return s_twoDecimals;
                case UWSettingFormat.Milliseconds: return s_milliseconds;
                case UWSettingFormat.Degrees: return s_degrees;
                case UWSettingFormat.Factor: return s_factor;
                case UWSettingFormat.ShadeSteps: return s_shadeSteps;
                case UWSettingFormat.WholePercent: return s_wholePercent;
                case UWSettingFormat.Number: return s_number;
                default: return value => string.Empty;
            }
        }

        /// <summary>Whether a slider moved by a step its format shows.</summary>
        public static bool IsChanged(UWSettingFormat format, float before, float after)
        {
            switch (format)
            {
                case UWSettingFormat.Percent:
                    return Mathf.RoundToInt(after * 100f) != Mathf.RoundToInt(before * 100f);

                case UWSettingFormat.Milliseconds:
                    return Mathf.RoundToInt(after * 1000f) != Mathf.RoundToInt(before * 1000f);

                case UWSettingFormat.Degrees:
                case UWSettingFormat.Factor:
                case UWSettingFormat.WholePercent:
                case UWSettingFormat.Number:
                    return Mathf.RoundToInt(after) != Mathf.RoundToInt(before);

                default:
                    return !Mathf.Approximately(after, before);
            }
        }

        // ------------------------------------------------- The windows sized by their text

        /// <summary>The widest value each slider row has shown in this language - it only grows, so the
        /// row does not jump while a value with fewer digits is dragged past.</summary>
        private readonly System.Collections.Generic.Dictionary<UWSetupRow, float> _valueWidths =
            new System.Collections.Generic.Dictionary<UWSetupRow, float>();

        private int _valueLanguage = -1;

        /// <summary>
        /// A SLIDER'S VALUE COLUMN SIZED BY ITS TEXT (a pseudo-language's
        /// "[0,5 steeps]" would run out of the palette rows' 90): the value column is as wide as the
        /// widest of the row's least, greatest and present value (and any it showed before), growing to
        /// the left - the arrows and the slider's right end move along.
        /// </summary>
        private UWSliderColumns ValueSized(UWSetupRow row, in UWSliderColumns columns, Func<float, string> format, float min, float max,
            float value)
        {
            if (_valueLanguage != UWText.LanguageVersion)
            {
                _valueLanguage = UWText.LanguageVersion;
                _valueWidths.Clear();
            }

            _valueWidths.TryGetValue(row, out float widest);

            widest = Math.Max(widest, Math.Max(_rows.LabelWidth(format(min)), Math.Max(_rows.LabelWidth(format(max)), _rows.LabelWidth(format(value)))));
            _valueWidths[row] = widest;

            return WithValueWidth(columns, widest);
        }

        /// <summary>How far the page's label column grows on the kit (0 in the IMGUI form) - for the labels
        /// the window draws itself in it (UWSetupPage.ColumnLabels) and what stands right of them.</summary>
        public float LabelShift(UWSetupPage page)
        {
            return MeasureLabelShift(page, _settings.Data);
        }

        /// <summary>A slider row's columns with the value column at least width wide: what it lacks is
        /// taken from the left, the arrows and the slider's right end move along (the value keeps its
        /// right edge).</summary>
        public static UWSliderColumns WithValueWidth(in UWSliderColumns columns, float width)
        {
            float extra = width - columns.ValueWidth;

            if (extra <= 0f)
                return columns;

            return new UWSliderColumns(columns.LabelLeft, columns.LabelWidth, columns.SliderLeft, columns.SliderLess + extra,
                columns.ArrowsAt > 0f ? columns.ArrowsAt + extra : 0f, columns.ValueAt + extra, columns.ValueWidth + extra);
        }

        /// <summary>A slider row's columns with its label column grown to the label's text where the
        /// drawer sizes by text (a row the window draws itself, the view angle's) - unchanged in the
        /// IMGUI form.</summary>
        public static UWSliderColumns WithLabel(IUWRows rows, in UWSliderColumns columns, string label)
        {
            if (!rows.SizesByText || columns.LabelWidth <= 0f)
                return columns;

            float shift = UWRowSizing.LabelShift(rows.LabelWidth(label), columns.LabelWidth);

            return shift > 0f ? Shifted(columns, shift) : columns;
        }

        /// <summary>
        /// THE INNER WIDTH A PAGE NEEDS: the inner width at which
        /// every row of the page shows its text whole - a full-width switch or line, a row of choices with
        /// their texts and padding beside its label column (grown as Draw grows it). A window narrower than
        /// this grows by the rest where the screen allows (UWSetupMenu.MaxWidth): a pseudo-language would run the
        /// Colours modes and the Controls switches out of their windows. In English every window's own width is
        /// more than its page needs.
        /// </summary>
        public float InnerNeeded(UWSetupPage page)
        {
            if (!_rows.SizesByText)
                return 0f;

            UWUserData data = _settings.Data;
            float shift = MeasureLabelShift(page, data);
            float needed = 0f;

            foreach (UWSetupRow row in page.Rows)
            {
                if (!IsVisible(row, data) || BesideNext(row))
                    continue;

                // Where the row starts and what it leaves free at the page's right edge (Shifted).
                float left = row.X > 0f ? row.X + shift : row.X;
                float less = row.WidthLess + (row.X > 0f ? shift : 0f);
                float content;

                switch (row.Kind)
                {
                    case UWSetupRow.KindEnum.Toggle:
                        content = _rows.ToggleWidth(ToggleText(row));
                        break;

                    case UWSetupRow.KindEnum.Info when row.Look == UWSetupRow.LookEnum.Row || row.Look == UWSetupRow.LookEnum.Heading:
                        content = _rows.TextWidth(Label(row), Look(row.Look));
                        break;

                    case UWSetupRow.KindEnum.Choices:
                        content = ChoicesWidth(row.Choices ?? row.Def.ChoiceLabels, row.Gap);
                        break;

                    case UWSetupRow.KindEnum.ChoiceRow:
                        // The choices over the row less the (grown) columns before them.
                        content = ChoicesWidth(row.Choices ?? row.Def.ChoiceLabels, 0f) + row.ChoiceColumns.ChoicesLess + shift;
                        break;

                    default:
                        continue;
                }

                // A row of a fixed width keeps it; its content runs from its left edge.
                needed = Math.Max(needed, row.Width > 0f ? left + Math.Max(row.Width, content) : content + less);
            }

            return needed;
        }

        /// <summary>A row of choices as the kit lays it out where the texts do not fit their shares: each
        /// its text, the gap and the padding on both sides (UWRowSizing.SegmentWidths).</summary>
        private float ChoicesWidth(string[] choices, float gap)
        {
            float width = 0f;

            foreach (string choice in choices)
                width += _rows.LabelWidth(choice) + gap + (2f * UWRowSizing.Padding);

            return width;
        }
    }
}
