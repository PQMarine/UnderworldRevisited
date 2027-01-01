using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>The looks of a line of the help (UWGuiTheme.Help): the running text, the dim notes, a
    /// tab's title and a heading inside it.</summary>
    public enum UWHelpLookEnum
    {
        Text = 0,
        Dim = 1,
        Heading = 2,
        SubHeading = 3
    }

    /// <summary>
    /// THE HELP TABS' LISTS AS ONE VOCABULARY: the Stats, Spells,
    /// Mantras and Controls tabs lay their lists out top to bottom - lines in the help's looks, room, a
    /// label with its value, a fold-out, a spell's row of rune pictures, a row of keys or of pad glyphs -
    /// through this. UWHelpKitFlow lays them out on the kit (UWKitRows). So each tab says once what it shows
    /// and in which order, and the drawer is behind this interface, not in the tab.
    /// </summary>
    public interface IUWHelpFlow
    {
        /// <summary>A line in one of the help's looks, wrapped at the list's width.</summary>
        void Line(string text, UWHelpLookEnum look);

        /// <summary>Room between entries, in layout units.</summary>
        void Space(float units);

        /// <summary>A label on the left, its value in the accent colour on the right.</summary>
        void StatRow(string label, string value);

        /// <summary>A fold-out's button over the list's width; true when pressed.</summary>
        bool Fold(string text);

        /// <summary>An entry's title over the list's width that shows or hides what stands below it, with a sign for which;
        /// dimmed for one that is over; mark is a small word at its right end, null for none. True when pressed.</summary>
        bool TitleRow(string title, string mark, bool isOpen, bool isDimmed);

        /// <summary>A switch: its box, then its text. Returns the state it now stands at.</summary>
        bool Tick(string text, bool value);

        /// <summary>A text area of the player's own words that grows with them, named for the keyboard. Returns its text; closes
        /// tells that Tab was pressed in it, which closes the help.</summary>
        string TextArea(string name, string text, out bool closes);

        /// <summary>A warning that must not be overlooked: a framed red box over the list's width, its title large, its lines
        /// below.</summary>
        void Warning(string title, IReadOnlyList<string> lines);

        /// <summary>A spell's row: its rune pictures, then its text; true when pressed while clickable.</summary>
        bool RuneRow(IReadOnlyList<Texture2D> icons, string text, bool clickable);

        /// <summary>A Controls row: the keys in the keys' column (already in their accent markup), what they
        /// do beside them.</summary>
        void KeyRow(string keys, string text);

        /// <summary>A Controls row with gamepad glyphs in the keys' column, the text centred on them.</summary>
        void GlyphRow(IReadOnlyList<Texture2D> glyphs, string text);
    }

    /// <summary>The help's shared measures and markup, for both forms of its lists.</summary>
    public static class UWHelpFlowText
    {
        /// <summary>How large a rune picture stands in the spell list (help units, 720 lines).</summary>
        public const float RuneIconSize = 22f;

        /// <summary>Between the rune pictures and the spell's text.</summary>
        public const float RuneTextGap = 8f;

        /// <summary>The keys' column of the Controls tab.</summary>
        public const float ControlsKeyWidth = 130f;

        /// <summary>A gamepad glyph there: Kenney's 16 pixels twice over (UWGlyphs).</summary>
        public const float ControlsGlyphSize = 32f;

        /// <summary>A stat row's value in the accent colour.</summary>
        public static string Accent(string value)
        {
            return "<color=#" + UWGuiTheme.AccentHex + ">" + value + "</color>";
        }

        /// <summary>A Controls row's keys: bold, in the accent colour.</summary>
        public static string Keys(string keys)
        {
            return "<color=#" + UWGuiTheme.AccentHex + "><b>" + keys + "</b></color>";
        }
    }
}
