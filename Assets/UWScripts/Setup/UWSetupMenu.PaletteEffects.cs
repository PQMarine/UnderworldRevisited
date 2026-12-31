using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE PALETTE EFFECTS DIALOG: the palette renderer's own effects, each with
    /// its strength and a line on what it does (UWPaletteEffects). Opened from the Graphics menu;
    /// they take effect in the Low detail level, the palette path. Kept compact - one slider and one
    /// short line each, Done beside the title - so all of them fit on the 720 lines the menus are
    /// laid out for. MOVABLE by its title row, to find a spot where the effect
    /// shows while the sliders move; the place is kept while the program runs.
    /// </summary>
    public partial class UWSetupMenu
    {
        /// <summary>The dialog's top left corner in the menu's units; NaN until first drawn (then
        /// centred under the bar). Dragged by its title row (IUWRows.Drag).</summary>
        private Vector2 _paletteDialogAt = new Vector2(float.NaN, float.NaN);

        private static readonly string[] s_presetIds = { "setup.palette.preset.off", "setup.palette.preset.subtle", "setup.palette.preset.full", "setup.palette.preset.own" };

        /// <summary>An effect's row: the label 220 wide, the slider from 230 over the row less 330, the
        /// value in the last 90; no arrows.</summary>
        private static readonly UWSliderColumns s_effectColumns = new UWSliderColumns(0f, 220f, 230f, 330f, 0f, 90f, 90f);

        /// <summary>The effects' strengths move in half shade steps. The settings table keeps no limits
        /// for them; UWPaletteEffects keeps their maxima.</summary>
        private const float EffectStep = 0.5f;

        private void OpenPaletteEffectsDialog()
        {
            OpenDialog(DialogEnum.PaletteEffects);
        }

        /// <summary>
        /// Dragged by its title row. Sized by its
        /// text: as wide and as tall as its rows need, the title's column with its text (the drag
        /// line moves along), Done as wide as its text with its right edge kept.
        /// </summary>
        private void DrawPaletteEffectsDialog(float width)
        {
            float dialogWidth = Mathf.Min(MaxWidth(720f, _passPages.InnerNeeded(_paletteEffectsPage)), width - 40f);
            float dialogHeight = Height(660f, 10f);

            if (float.IsNaN(_paletteDialogAt.x))
                _paletteDialogAt = new Vector2((width - dialogWidth) / 2f, BarHeight + 8f);

            Vector2 min = new Vector2(100f - dialogWidth, BarHeight);
            Vector2 max = new Vector2(width - 100f, UWGuiTheme.ReferenceHeight - 44f);

            // Moved while the left button holds its title row, kept on the screen with its title row
            // reachable.
            _paletteDialogAt = _passRows.Drag(new Rect(_paletteDialogAt.x, _paletteDialogAt.y, dialogWidth - 140f, 44f), _paletteDialogAt,
                min, max);

            // What the bar's items offered to show is not this window's to follow.
            _kitRows.FocusToReveal(out Rect _);

            Rect dialog = new Rect(_paletteDialogAt.x, _paletteDialogAt.y, dialogWidth, dialogHeight);

            _passRows.Frame(dialog);

            float left = dialog.x + 20f;
            float inner = dialog.width - 40f;
            float top = dialog.y + 14f;
            string title = UWText.T("setup.palette.title");
            string done = UWText.T("setup.done");
            float titleShift = _passRows.SizesByText ? UWRowSizing.LabelShift(_passRows.TextWidth(title, UWRowInfoEnum.Heading), 230f) : 0f;
            float doneExtra = _passRows.FitWidth(done, 110f) - 110f;

            _passRows.Title(new Rect(left, top, 220f + titleShift, 26f), title);
            _passRows.Info(new Rect(left + 230f + titleShift, top + 4f, inner - 370f - titleShift - doneExtra, 22f), UWText.T("setup.palette.drag"),
                UWRowInfoEnum.Dim);

            if (_passRows.Action(new Rect(dialog.xMax - 130f - doneExtra, top - 2f, 110f + doneExtra, 30f), done))
                _openDialog = DialogEnum.None;

            top += 32f;

            // The hint, the presets, the effects, the grime's tones, Glow and Light sources
            // (BuildPaletteEffectsPage).
            ContentEnds(dialog, _passPages.Draw(_paletteEffectsPage, left, top, inner));

            // THE VIEW FOLLOWS THE FOCUS: the window does not scroll,
            // but it can be dragged partly off the screen - an entry the arrow keys put the focus on there
            // moves the window by the least that shows it (below the bar, on the screen), within the drag's
            // limits; the place is kept as a drag's.
            if (_kitRows.FocusToReveal(out Rect focus))
            {
                Vector2 shift = new Vector2(UWKeyNavRules.RevealShift(focus.xMin, focus.xMax, 0f, width),
                    UWKeyNavRules.RevealShift(focus.yMin, focus.yMax, BarHeight, UWGuiTheme.ReferenceHeight));

                _paletteDialogAt = new Vector2(Mathf.Clamp(_paletteDialogAt.x + shift.x, min.x, max.x),
                    Mathf.Clamp(_paletteDialogAt.y + shift.y, min.y, max.y));
            }
        }
    }
}
