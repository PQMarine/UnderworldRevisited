#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MAP'S NOTES AND ITS CLICKS: which level page is shown, what a click on the parchment
    /// does (end the note being written, arm the eraser, erase, page, close, start a note), typing
    /// and Backspace, and where each note and the writing quill stand. UWHudMap keeps the pictures;
    /// both renderers, the map screen and the modern minimap, take the notes' places from Layout.
    /// What a note may hold and which note the eraser takes is UWMapNoteRules' (after
    /// ManageDungeonMap, ui/AUTOMAP.C).
    ///
    /// Coordinates: a note keeps the save game's (UWLevel.MapNote: x a screen pixel, y counted from
    /// the bottom, the note's top row). A click comes in screen pixels of the 320x200 map screen, y
    /// from the TOP, as the pointer lands on the parchment; Layout answers in the same.
    /// </summary>
    public sealed class UWMapNotesModel
    {
        /// <summary>What a click on the parchment did.</summary>
        public enum ClickEnum
        {
            /// <summary>Nothing changed (a page arrow at the first or last page, a full page).</summary>
            None,

            /// <summary>The note being written ended (kept unless empty) - any click does only that.</summary>
            NoteEnded,

            /// <summary>ERASE was hit: the next click erases.</summary>
            EraseArmed,

            /// <summary>The armed eraser was used - on a note or not, the eraser is put down again.</summary>
            Erased,

            /// <summary>Another level page is shown.</summary>
            Paged,

            /// <summary>CLOSE was hit.</summary>
            Close,

            /// <summary>A new note starts at the click.</summary>
            NoteStarted
        }

        /// <summary>A note as it is drawn: its index on the page, its text and its top-left corner
        /// on the map screen (y from the top), and the width of its label.</summary>
        public struct ShownNote
        {
            public int Index;

            public string Text;

            public int Left;

            public int Top;

            public int Width;
        }

        private readonly Func<int, List<UWLevel.MapNote>> _notes;

        private readonly Func<string, int> _width;

        private readonly List<ShownNote> _layout = new List<ShownNote>();

        /// <summary>notes: the notes of a level page (UWSessionWorld.GetMapNotes, null when there are
        /// none); width: string_width of the notes' small font (the sum of the glyph widths).</summary>
        public UWMapNotesModel(Func<int, List<UWLevel.MapNote>> notes, Func<string, int> width)
        {
            _notes = notes;
            _width = width;
        }

        /// <summary>
        /// The currently shown level. On opening it is the own one, with the two side corners
        /// on the right it can be changed.
        /// </summary>
        public int ShownLevel { get; private set; }

        /// <summary>The eraser is armed: the pointer is the eraser stone.</summary>
        public bool IsErasing { get; private set; }

        /// <summary>A note is being written: the keyboard belongs to it.</summary>
        public bool IsWriting { get; private set; }

        /// <summary>The index of the note being written on the shown page, or -1.</summary>
        public int WritingNote { get; private set; } = -1;

        /// <summary>The map opens on a level page.</summary>
        public void Show(int level)
        {
            ShownLevel = level;
        }

        /// <summary>The map closes: the note being written is kept (unless empty), the eraser is put
        /// down. True when a note was being written.</summary>
        public bool Close()
        {
            bool ended = End(true);

            IsErasing = false;

            return ended;
        }

        /// <summary>
        /// A click on the map screen at x/yTop, with either button - the original's map listens to
        /// both everywhere (AUTOMAP.C: any mouse command below 4). In this order:
        ///   1. While writing, any click only ends the note (the typing loop of ManageDungeonMap
        ///      breaks on a mouse command and returns) - also on ERASE, CLOSE or an arrow, which with
        ///      the arrows taking the right button too would otherwise page away from the note being
        ///      written.
        ///   2. ERASE (the stone including the label below it) arms the eraser - the pointer becomes
        ///      the eraser stone; once armed, the next click erases the note under it, if one lies
        ///      there, and brings the quill back (as in the original). If you miss,
        ///      erase mode ends anyway.
        ///   3. The corners at top and bottom right page: the top one goes one level up, the bottom
        ///      one down.
        ///   4. CLOSE closes.
        ///   5. Anywhere else a new note starts; a click while writing only finished the last one and
        ///      does NOT immediately start the next one (1.).
        /// </summary>
        public ClickEnum Click(float x, float yTop)
        {
            if (IsWriting)
            {
                End(true);

                return ClickEnum.NoteEnded;
            }

            if (!IsErasing)
            {
                if (IsIn(UWClassicLayout.Map.Erase, x, yTop))
                {
                    IsErasing = true;

                    return ClickEnum.EraseArmed;
                }
            }
            else
            {
                EraseAt(Round(x), Round(UWClassicLayout.Screen.Height - 1 - yTop));

                IsErasing = false;

                return ClickEnum.Erased;
            }

            int step = IsIn(UWClassicLayout.Map.PageUp, x, yTop) ? -1
                : IsIn(UWClassicLayout.Map.PageDown, x, yTop) ? 1
                : 0;

            if (step != 0)
                return PageBy(step) ? ClickEnum.Paged : ClickEnum.None;

            if (IsIn(UWClassicLayout.Map.Close, x, yTop))
                return ClickEnum.Close;

            // The text starts at the clicked column, its top four rows above the clicked row, as
            // the original places it from the pointer's hot spot (UWClassicLayout.Map.NoteColumnOffset,
            // NoteRowsAboveClick; AUTOMAP.C). Y counts from the bottom, so higher means larger.
            return Begin(Round(x) + UWClassicLayout.Map.NoteColumnOffset,
                Round(UWClassicLayout.Screen.Height - 1 - yTop) + UWClassicLayout.Map.NoteRowsAboveClick)
                ? ClickEnum.NoteStarted
                : ClickEnum.None;
        }

        /// <summary>One level page further, clamped to the pages the game keeps: up to level 99,
        /// that many note pages there are, even if only the first nine have a map. True when the
        /// page changed.</summary>
        public bool PageBy(int step)
        {
            int newLevel = Math.Max(0, Math.Min(ShownLevel + step, UWLevArkFile.Uw1MapNoteLevelCount - 1));

            if (newLevel == ShownLevel)
                return false;

            ShownLevel = newLevel;

            return true;
        }

        /// <summary>Starts an empty note with its text at x/y (save game coordinates). A hundred
        /// notes fill the page: then nothing happens (UWMapNoteRules.CanAddNote).</summary>
        public bool Begin(int x, int y)
        {
            List<UWLevel.MapNote>? notes = Notes();

            if (notes == null || !UWMapNoteRules.CanAddNote(notes.Count))
                return false;

            notes.Add(new UWLevel.MapNote { Text = string.Empty, X = x, Y = y });

            WritingNote = notes.Count - 1;
            IsWriting = true;

            return true;
        }

        /// <summary>Ends the note being written. An empty line is not kept - not even when
        /// confirming; keep false drops it in any case. True when a note was being written.</summary>
        public bool End(bool keep)
        {
            if (!IsWriting)
                return false;

            IsWriting = false;

            List<UWLevel.MapNote>? notes = Notes();

            if (notes != null && WritingNote >= 0 && WritingNote < notes.Count
                && (!keep || string.IsNullOrEmpty(notes[WritingNote].Text)))
            {
                notes.RemoveAt(WritingNote);
            }

            WritingNote = -1;

            return true;
        }

        /// <summary>
        /// One typed character onto the note being written. CAPITAL LETTERS: font4x5p knows no lower
        /// case ones, and in the original all notes are in capitals, so a character typed in lower case
        /// is written in capitals. Codes 0x20 to 0x7A only, and nothing past
        /// the parchment's right edge or 46 characters (UWMapNoteRules.TryAppend). True
        /// when the note changed.
        /// </summary>
        public bool Type(char typed)
        {
            if (!IsWriting || !HasWritingNote(out List<UWLevel.MapNote>? notes))
                return false;

            string text;

            if (!UWMapNoteRules.TryAppend(notes[WritingNote].Text, typed, notes[WritingNote].X, _width, out text))
                return false;

            SetText(notes, text);

            return true;
        }

        /// <summary>Takes the last character off the note being written. True when it changed.</summary>
        public bool Backspace()
        {
            if (!IsWriting || !HasWritingNote(out List<UWLevel.MapNote>? notes))
                return false;

            string text = notes[WritingNote].Text ?? string.Empty;

            if (text.Length == 0)
                return false;

            SetText(notes, text.Substring(0, text.Length - 1));

            return true;
        }

        /// <summary>Erases the note under x/y (save game coordinates) on the SHOWN level, not
        /// the one the character stands on - of several, the one whose middle is nearest
        /// (UWMapNoteRules.FindNoteToErase, DetermineBetterHit). True
        /// when a note went.</summary>
        public bool EraseAt(int x, int y)
        {
            List<UWLevel.MapNote>? notes = Notes();

            if (notes == null)
                return false;

            int note = UWMapNoteRules.FindNoteToErase(notes, x, y, _width);

            if (note < 0)
                return false;

            notes.RemoveAt(note);

            return true;
        }

        /// <summary>The notes of the shown page as they are drawn (see the static Layout).</summary>
        public List<ShownNote> Layout()
        {
            Layout(Notes(), _width, _layout);

            return _layout;
        }

        /// <summary>
        /// The labels on the map, into into (cleared first): every note with text - a still empty
        /// line shows only the quill. Their position is stored as a SCREEN pixel in the save game, not
        /// as a tile - and Y counts from the bottom. For example 104/162 on level 4 stands in the
        /// original at top centre. The label is as wide
        /// as the text's ink, at least one pixel (LabelWidth).
        /// </summary>
        public static void Layout(IList<UWLevel.MapNote>? notes, Func<string, int> width, List<ShownNote> into)
        {
            into.Clear();

            if (notes == null)
                return;

            for (int noteIndex = 0; noteIndex < notes.Count; noteIndex++)
            {
                UWLevel.MapNote note = notes[noteIndex];

                if (string.IsNullOrEmpty(note.Text))
                    continue;

                into.Add(new ShownNote
                {
                    Index = noteIndex,
                    Text = note.Text,
                    Left = note.X,
                    Top = UWClassicLayout.Screen.Height - 1 - note.Y,
                    Width = LabelWidth(width(note.Text))
                });
            }
        }

        /// <summary>A label's width from the text's string_width: the spacing after the last glyph
        /// is not ink; never below one pixel.</summary>
        public static int LabelWidth(int stringWidth)
        {
            return Math.Max(1, stringWidth - UWTextLayout.CharacterSpacing);
        }

        /// <summary>
        /// Where the upright quill stands while writing, top-left of the line it sits on (map screen,
        /// y from the top): right behind the text, or at the start of a still empty line. It moves on
        /// with every character, so it hangs on the text end and
        /// not on the mouse pointer. False when no note is being written.
        /// </summary>
        public bool TryGetQuill(out int left, out int top)
        {
            left = 0;
            top = 0;

            if (!IsWriting || !HasWritingNote(out List<UWLevel.MapNote>? notes))
                return false;

            UWLevel.MapNote note = notes[WritingNote];

            left = string.IsNullOrEmpty(note.Text) ? note.X : note.X + LabelWidth(_width(note.Text));
            top = UWClassicLayout.Screen.Height - 1 - note.Y;

            return true;
        }

        /// <summary>A key of a page's notes: level, place and text of each. The help window's map tab
        /// and the modern minimap render their note pictures again only when it changes - a note
        /// written, erased, or a save game loaded.</summary>
        public static string Key(int level, IList<UWLevel.MapNote> notes)
        {
            StringBuilder key = new StringBuilder().Append(level);

            if (notes != null)
            {
                foreach (UWLevel.MapNote note in notes)
                    key.Append('|').Append(note.X).Append(',').Append(note.Y).Append(',').Append(note.Text);
            }

            return key.ToString();
        }

        private List<UWLevel.MapNote>? Notes()
        {
            return _notes(ShownLevel);
        }

        private bool HasWritingNote([NotNullWhen(true)] out List<UWLevel.MapNote>? notes)
        {
            notes = Notes();

            return notes != null && WritingNote >= 0 && WritingNote < notes.Count;
        }

        /// <summary>The line holds 46 characters - measured on the original, although the field has
        /// 50 bytes.</summary>
        private void SetText(List<UWLevel.MapNote> notes, string text)
        {
            if (text.Length > UWMapNoteRules.MaxLength)
                text = text.Substring(0, UWMapNoteRules.MaxLength);

            UWLevel.MapNote note = notes[WritingNote];

            note.Text = text;

            notes[WritingNote] = note;
        }

        /// <summary>The click areas' edges count as inside (as the map always tested them).</summary>
        private static bool IsIn(UWRectInt rect, float x, float yTop)
        {
            return x >= rect.X && x <= rect.X + rect.Width
                && yTop >= rect.Y && yTop <= rect.Y + rect.Height;
        }

        /// <summary>Mathf.RoundToInt's rounding (half to even), which the map used.</summary>
        private static int Round(float value)
        {
            return UWRounding.HalfToEven(value);
        }
    }
}
