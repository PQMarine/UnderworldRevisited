#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The notes on the automap as ManageDungeonMap takes them (ui/AUTOMAP.C:408-547 of
    /// UnderworldExhumed). UWHudMap keeps the screen, the pointer and the keyboard; what a note may
    /// hold and which one the eraser takes is decided here.
    ///
    /// Coordinates are the ones the save game keeps (UWLevel.MapNote): x a screen pixel, y counted
    /// from the bottom, the note's top row; the text reaches down five rows from it.
    ///
    /// NOT BUILT: the original wastes the slot of an erased note that is not the last one until
    /// the map page is saved (SaveTheWords compacts the list on closing or paging), and those
    /// holes count towards the hundred; ours removes the note at once. And it beeps when a
    /// character is refused, ours stays silent.
    /// </summary>
    public static class UWMapNoteRules
    {
        /// <summary>A level page holds at most a hundred notes (num_words != 100 before a new
        /// one starts; a click on the parchment then does nothing).</summary>
        public const int MaxNotesPerLevel = 100;

        /// <summary>46 characters: the original refuses a character once the index passes 0x2D.</summary>
        public const int MaxLength = 46;

        /// <summary>Only codes 0x20 to 0x7A are taken (upper-cased): the four characters above
        /// "z" ({, |, } and ~) are ignored.</summary>
        public const char FirstTypeable = (char)0x20;

        public const char LastTypeable = (char)0x7A;

        /// <summary>A character that would put the note's right end past x 0x13B is refused -
        /// the right edge of the parchment.</summary>
        public const int RightEdge = 0x13B;

        /// <summary>The rows a note covers below its top (the eraser's box, note y - 5 to y).</summary>
        public const int BoxHeight = 5;

        /// <summary>DetermineBetterHit measures from the note's middle row, two below the top.</summary>
        private const int MiddleBelowTop = 2;

        /// <summary>Whether a new note may be started on a page holding count.</summary>
        public static bool CanAddNote(int count)
        {
            return count < MaxNotesPerLevel;
        }

        /// <summary>
        /// One typed character onto the note: false (nothing changes) for a code outside 0x20 to
        /// 0x7A, for a character whose width would carry the note past the right edge, and past
        /// 46 characters - checked in that order, as ManageDungeonMap does. width is
        /// string_width of the small font (the sum of the glyph widths).
        /// </summary>
        public static bool TryAppend(string text, char typed, int x, Func<string, int> width, out string newText)
        {
            newText = text ?? string.Empty;

            // A letter the save cannot keep (beyond Latin-1: UWTextLine.IsStorable) is refused.
            bool language = UWTextLine.IsLanguageLetter(typed)
                && (typed == UWFontGlyphBuilder.SharpS || UWTextLine.IsStorable(char.ToUpperInvariant(typed)));

            if (!language && (typed < FirstTypeable || typed > LastTypeable))
                return false;

            // THE LANGUAGE'S LETTERS (UWTextLine.LanguageLetters) are upper-cased as the rest: a-umlaut
            // becomes its capital. The sharp s has none in the notes' small font (FONT4X5P has no
            // lowercase, so no sharp s is drawn for it), so it is written SS, as German writes it in capitals.
            string typedText = typed == UWFontGlyphBuilder.SharpS ? "SS" : char.ToUpperInvariant(typed).ToString();
            string candidate = newText + typedText;

            if (x + width(candidate) > RightEdge)
                return false;

            if (candidate.Length > MaxLength)
                return false;

            newText = candidate;

            return true;
        }

        /// <summary>
        /// The note the eraser takes at (x, y), or -1: of all notes whose box (x to x + width,
        /// y - 5 to y) holds the point, DetermineBetterHit (AUTOMAP.C:376-402) keeps the earlier
        /// one unless the later one's middle is nearer vertically, or - on its own - nearer
        /// horizontally.
        /// </summary>
        public static int FindNoteToErase(IList<UWLevel.MapNote> notes, int x, int y, Func<string, int> width)
        {
            int best = -1;
            int bestWidth = 0;

            for (int at = 0; at < notes.Count; at++)
            {
                UWLevel.MapNote note = notes[at];

                if (string.IsNullOrEmpty(note.Text))
                    continue;

                int noteWidth = width(note.Text);

                if (x < note.X || x > note.X + noteWidth || y < note.Y - BoxHeight || y > note.Y)
                    continue;

                if (best < 0 || IsNearer(note, noteWidth, notes[best], bestWidth, x, y))
                {
                    best = at;
                    bestWidth = noteWidth;
                }
            }

            return best;
        }

        /// <summary>DetermineBetterHit's two tests, b against the kept a.</summary>
        private static bool IsNearer(UWLevel.MapNote b, int bWidth, UWLevel.MapNote a, int aWidth, int x, int y)
        {
            int ax = Math.Abs(a.X + (aWidth / 2) - x);
            int ay = Math.Abs(a.Y - MiddleBelowTop - y);
            int bx = Math.Abs(b.X + (bWidth / 2) - x);
            int by = Math.Abs(b.Y - MiddleBelowTop - y);

            return by < ay || bx < ax;
        }
    }
}
