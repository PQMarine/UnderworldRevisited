using System;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>How a line of text looks (IUWRows.Info).</summary>
    public enum UWRowInfoEnum
    {
        /// <summary>A row's own text, as its label.</summary>
        Row,

        /// <summary>The larger text of a dialog's title.</summary>
        Heading,

        /// <summary>A dim note: a hint, a notice.</summary>
        Dim,

        /// <summary>A good state in the accent colour.</summary>
        Accent,

        /// <summary>A failure.</summary>
        Error
    }

    /// <summary>The small pictures of the bar's scheme switch (UWSetupMenu.DrawSchemeSwitch).</summary>
    public enum UWBarPictureEnum
    {
        /// <summary>The original scheme: a thick frame round a small view.</summary>
        ClassicScreen,

        /// <summary>The modern scheme: the whole picture with the HUD's corner marks.</summary>
        ModernScreen
    }

    /// <summary>
    /// WHICH WINDOW A ROW DRAWER DRAWS: the same row
    /// kinds in each window's own type - the setup bar's 16 points, the layout editor's 15 with its
    /// smaller hints, the modern game menu in the modern font.
    /// </summary>
    public enum UWRowLookEnum
    {
        /// <summary>The setup bar, its dialogs, the first-run screen.</summary>
        Setup,

        /// <summary>The layout editor's window (UWModernLayoutEditor).</summary>
        LayoutEditor,

        /// <summary>The modern scheme's game menu (UWModernGameMenu): the modern font, the setup rows'
        /// 16 points for its name field; its titles and buttons in the help pieces' looks.</summary>
        GameMenu,

        /// <summary>The gamepad's letter grid (UWLetterGrid): the IMGUI skin's own font (LegacyRuntime),
        /// its keys and hints in the help pieces' looks.</summary>
        LetterGrid
    }

    /// <summary>
    /// THE ROWS OF THE PORT'S WINDOWS AS ONE VOCABULARY: what UWKitRows draws
    /// on the uGUI kit - a window's frame, its title, hints and lines of text,
    /// switches, choices, slider rows with their arrows and value, steppers, rebinding rows, buttons, list
    /// rows, a scrolled area, a drag handle, the setup bar and its items, a text field, a separator. The
    /// page drawer (UWSetupPageDrawer) and the dialogs' frames talk to this, so a window is drawn by the
    /// drawer it is handed, fed by the same page tables.
    ///
    /// FED WITH PLAIN VALUES: rectangles in the windows' layout units (720 lines high,
    /// UWGuiTheme.ReferenceHeight), texts, values; a press comes back as the result. The kit takes the
    /// Input System through the modern root's gate (UWModernUi.WindowTakesPointer, UWKitKeyNav).
    ///
    /// SIZED BY TEXT: the kit sizes label columns, choices and bar items by
    /// their text (UWRowSizing), and the measures below give the page drawer and the dialogs what they
    /// need for it. SizesByText is always on.
    /// </summary>
    public interface IUWRows
    {
        /// <summary>Whether the rows drawn from here on take input; off they are drawn greyed.</summary>
        bool Enabled { get; set; }

        /// <summary>Label columns, choices, buttons and bar items grow with their text (the kit), or keep
        /// the widths they were laid out with (the IMGUI form).</summary>
        bool SizesByText { get; }

        /// <summary>A text's width in one of the looks of a line, in layout units.</summary>
        float TextWidth(string text, UWRowInfoEnum look);

        /// <summary>A text's height in one of the looks of a line, wrapped at width where the look wraps
        /// (the layout editor's hints grow with their text on the kit).</summary>
        float TextHeight(string text, UWRowInfoEnum look, float width);

        /// <summary>A paragraph in a row's look from the top of its place, wrapped at width; rich: Unity's rich text
        /// tags (b, i, color) count (the Mods window's readme). Returns its height.</summary>
        float Paragraph(float left, float top, float width, string text, bool rich);

        /// <summary>The height Paragraph takes for the text at the width.</summary>
        float ParagraphHeight(string text, float width, bool rich);

        /// <summary>A switch's width with its text: the box and the text beside it.</summary>
        float ToggleWidth(string text);

        /// <summary>The width a button or a bar item with this text gets where nominal was laid out:
        /// nominal in the IMGUI form, at least the text and its padding on the kit (UWRowSizing.Fit).</summary>
        float FitWidth(string text, float nominal);

        // ------------------------------------------------- Frames

        Rect Dialog(float screenWidth, float maxWidth, float top, float height);

        void Frame(Rect rect);

        void Title(Rect rect, string text);

        bool Done(Rect dialog);

        float Hint(float left, float top, float width, string text);

        void Separator(Rect rect);

        void Picture(Rect rect, Texture texture);

        Vector2 BeginScroll(Rect view, Vector2 scroll, Rect content);

        void EndScroll();

        Vector2 Drag(Rect handle, Vector2 at, Vector2 min, Vector2 max);

        // ------------------------------------------------- Lines

        void Label(Rect rect, string text);

        float LabelWidth(string text);

        void Info(Rect rect, string text, UWRowInfoEnum look);

        // ------------------------------------------------- Buttons and rows

        bool Action(Rect rect, string text);

        bool Item(Rect rect, string text, bool current = false);

        /// <summary>A list row whose text tells a state by its colour (the Mods window: dim switched off, red not
        /// loaded); the current one in the accent colour as Item's.</summary>
        bool ItemTinted(Rect rect, string text, bool current, UWRowInfoEnum look);

        /// <summary>A faint ground in the accent colour behind a whole row (the Mods window's chosen mod, so its Up and
        /// Down are found at a glance); drawn before the row's pieces.</summary>
        void RowHighlight(Rect rect);

        bool Toggle(Rect rect, bool value, string text);

        /// <summary>The height a toggle of width needs: row, or its text's lines where it does not fit one.</summary>
        float ToggleHeight(float width, string text, float row);

        /// <summary>The lines a row of choices over width takes (UWRowSizing.SegmentLines).</summary>
        int ChoiceLines(float width, string[] choices, float gap);

        /// <summary>Choices side by side; bit n of enabled off greys choice n, bit n of textOnly on draws
        /// it as a plain text (the Graphics window's Custom) - lit in the accent colour while
        /// current, dim otherwise, no press and no step of the arrow keys.</summary>
        int Choices(Rect area, string[] choices, int current, float gap = 0f, bool faced = false, int enabled = -1, int textOnly = 0);

        int ChoiceRow(Rect row, in UWChoiceColumns columns, string label, string[] choices, int current, int textOnly = 0);

        float Slider(Rect row, in UWSliderColumns columns, string label, float value, float min, float max,
            float step, bool clamp, Func<float, string> format);

        int Stepper(Rect row, float labelWidth, float buttonWidth, string label, string value, bool canDown, bool canUp);

        /// <summary>A rebinding row: true when the key's button was clicked; clear when it was
        /// right-clicked (the binding left empty, UWKeyBindings.Clear).</summary>
        bool Rebind(Rect row, string label, string key, Texture2D glyph, bool pad, out bool clear);

        /// <summary>The height a Rebind row of width needs: row, or its label's lines where it does not fit one.</summary>
        float RebindHeight(float width, string label, string key, bool pad, float row);

        // ------------------------------------------------- The layout editor's rows

        /// <summary>Named segments, each as wide as its name needs and the rest shared out, the chosen one
        /// lit; returns the chosen one, a newly pressed one if any (the editor's Preset row).</summary>
        int Segments(Rect rect, int chosen, string[] names);

        /// <summary>Segments sharing the rectangle, the current one lit; returns the one chosen now (the
        /// current one when none was pressed) - the editor's choice rows.</summary>
        int Toolbar(Rect rect, int current, string[] choices);

        /// <summary>Choices shown as samples of themselves (the backs' colours and patterns); returns the
        /// sample pressed (not the chosen one), or -1.</summary>
        int Samples(float x, float y, float each, float height, Texture2D[] pictures, int chosen, bool enabled);

        // ------------------------------------------------- The bar and the first-run screen

        void Bar(Rect rect);

        bool BarItem(Rect rect, string text, bool open);

        /// <summary>One half of a switch in the bar: a small picture and its text, lit when chosen; true when pressed.</summary>
        bool BarChoice(Rect rect, string text, bool chosen, UWBarPictureEnum picture);

        /// <summary>The width BarChoice needs for its text and picture.</summary>
        float BarChoiceWidth(string text);

        /// <summary>The darkest ground (the folder list's), flat in every theme.</summary>
        void Backdrop(Rect rect);

        /// <summary>The first-run screen's ground over the whole screen: the darkest ground's colour, or
        /// a carved theme's stone.</summary>
        void ScreenGround(Rect rect);

        void BigTitle(Rect rect, string text);

        // ------------------------------------------------- Typing

        /// <summary>A line to type in, named name for EnterIn and EscapeIn; returns its text. maxLength
        /// above 0 limits it.</summary>
        string TextField(Rect rect, string name, string text, int maxLength = 0);

        /// <summary>Enter in the text field named name this pass: true (and taken).</summary>
        bool EnterIn(string name);

        /// <summary>Escape in the text field named name this pass: true (and taken).</summary>
        bool EscapeIn(string name);
    }
}
