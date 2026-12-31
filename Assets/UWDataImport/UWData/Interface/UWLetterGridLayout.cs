#nullable enable

using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAMEPAD LETTER GRID'S KEYS AND ITS MOVES (engine-free, so the
    /// self-check proves the layout per letter set - UWLetterGrid draws and drives it). Rows of ten:
    ///
    ///   the language's ALPHABET (UWTextLine.Alphabet, A to Z in English) followed by the signs ' - . ,
    ///   - English: ABCDEFGHIJ / KLMNOPQRST / UVWXYZ'-.,; a 33-letter alphabet four rows;
    ///   the language's OTHER LETTERS (UWTextLine.LanguageLetters less the alphabet's, one key per letter
    ///   whatever its case - German: ä ö ü ß), in rows of ten from the left, the cells after the last one
    ///   empty and skipped; none in English;
    ///   the DIGITS 1 to 0;
    ///   the BOTTOM ROW: case, space, delete, cancel, done, each key two columns wide.
    ///
    /// A key shows and types its upper case while the grid is in upper case, its lower case otherwise; a
    /// letter without a distinct capital (the sharp s) stays itself, as does a case form the language
    /// does not take. THE MOVES: sideways wraps within the row's keys (two columns at a time on the
    /// bottom row); up and down wrap over the rows and keep the column, a short row taking its last key -
    /// the column is remembered through a short row, so passing it goes on in the column it came from.
    /// With full rows only (English) that is a plain grid movement.
    /// </summary>
    public sealed class UWLetterGridLayout
    {
        public const int Columns = 10;

        /// <summary>The signs after the alphabet.</summary>
        public const string Signs = "'-.,";

        public const string Digits = "1234567890";

        /// <summary>The bottom row's keys (case, space, delete, cancel, done), each BottomSpan columns wide.</summary>
        public const int BottomKeys = 5;

        public const int BottomSpan = 2;

        /// <summary>One key: what it shows and types in upper and in lower case (the same for a sign).</summary>
        public struct Key
        {
            public char Upper;

            public char Lower;

            public char Shown(bool upper)
            {
                return upper ? Upper : Lower;
            }
        }

        private readonly List<Key[]> _keyRows = new List<Key[]>();

        private readonly string _alphabet;

        private readonly string _alphabetLower;

        private readonly string _letters;

        /// <summary>The rows above the bottom row: the alphabet's with the signs, the other letters', the digits.</summary>
        public int KeyRows => _keyRows.Count;

        /// <summary>The bottom row's index - the last row.</summary>
        public int BottomRow => _keyRows.Count;

        /// <summary>Every row, the bottom row with it.</summary>
        public int Rows => _keyRows.Count + 1;

        /// <summary>How many rows the language's other letters take (0 in English).</summary>
        public int LetterRows { get; private set; }

        private UWLetterGridLayout(string alphabet, string alphabetLower, string letters)
        {
            _alphabet = alphabet;
            _alphabetLower = alphabetLower ?? string.Empty;
            _letters = letters;

            List<Key> keys = new List<Key>();

            for (int at = 0; at < _alphabet.Length; at++)
            {
                char upper = _alphabet[at];

                keys.Add(new Key { Upper = upper, Lower = at < _alphabetLower.Length ? _alphabetLower[at] : char.ToLowerInvariant(upper) });
            }

            foreach (char sign in Signs)
                keys.Add(new Key { Upper = sign, Lower = sign });

            AddRows(keys);

            // The other letters: one key per letter in both its cases, those of the alphabet left out.
            List<Key> letterKeys = new List<Key>();
            StringBuilder seenLetters = new StringBuilder(_alphabet + _alphabetLower);

            foreach (char letter in _letters)
            {
                char lower = char.ToLowerInvariant(letter);
                char upper = char.ToUpperInvariant(letter);

                if (lower != letter && _letters.IndexOf(lower) < 0)
                    lower = letter;

                if (upper != letter && _letters.IndexOf(upper) < 0)
                    upper = letter;

                string seen = seenLetters.ToString();

                if (seen.IndexOf(lower) >= 0 || seen.IndexOf(upper) >= 0)
                    continue;

                letterKeys.Add(new Key { Upper = upper, Lower = lower });
                seenLetters.Append(upper).Append(lower);
            }

            int before = _keyRows.Count;

            AddRows(letterKeys);
            LetterRows = _keyRows.Count - before;

            List<Key> digits = new List<Key>();

            foreach (char digit in Digits)
                digits.Add(new Key { Upper = digit, Lower = digit });

            AddRows(digits);
        }

        private void AddRows(List<Key> keys)
        {
            for (int at = 0; at < keys.Count; at += Columns)
                _keyRows.Add(keys.GetRange(at, System.Math.Min(Columns, keys.Count - at)).ToArray());
        }

        /// <summary>The layout of an alphabet (upper case, and its lower case letter for letter) and the
        /// language's letters beyond ASCII (UWTextLine.LanguageLetters).</summary>
        public static UWLetterGridLayout Build(string alphabet, string alphabetLower, string letters)
        {
            return new UWLetterGridLayout(alphabet, alphabetLower, letters);
        }

        /// <summary>The layout of the language in force (UWTextLine.Alphabet, AlphabetLower, LanguageLetters): the last one asked
        /// for while it still is, else built anew - so a switch of language reaches an open grid at once.</summary>
        public static UWLetterGridLayout InForce(UWLetterGridLayout? last)
        {
            return last != null && last._alphabet == UWTextLine.Alphabet && last._alphabetLower == UWTextLine.AlphabetLower
                && last._letters == UWTextLine.LanguageLetters
                ? last
                : Build(UWTextLine.Alphabet, UWTextLine.AlphabetLower, UWTextLine.LanguageLetters);
        }

        /// <summary>The keys of a row (BottomKeys on the bottom row).</summary>
        public int KeysIn(int row)
        {
            return row == BottomRow ? BottomKeys : row >= 0 && row < _keyRows.Count ? _keyRows[row].Length : 0;
        }

        /// <summary>How many columns a key of the row is wide.</summary>
        public int SpanOf(int row)
        {
            return row == BottomRow ? BottomSpan : 1;
        }

        /// <summary>A key of a row above the bottom row.</summary>
        public Key KeyAt(int row, int key)
        {
            return _keyRows[row][key];
        }

        /// <summary>The key a column of a row falls on.</summary>
        public int KeyOfColumn(int row, int column)
        {
            return column / SpanOf(row);
        }

        /// <summary>The column the cursor takes in a row when it wants column: the key under it, or the
        /// row's last key in a short row.</summary>
        public int ClampColumn(int row, int column)
        {
            int span = SpanOf(row);
            int key = System.Math.Max(0, System.Math.Min(column / span, KeysIn(row) - 1));

            return key * span;
        }

        /// <summary>
        /// One step of the cursor (row, column on the ten-column grid, and the column it wants - kept through a
        /// short row): dx sideways within the row's keys, dy over the rows, both wrapping.
        /// </summary>
        public void Move(ref int row, ref int column, ref int wanted, int dx, int dy)
        {
            if (dx != 0)
            {
                int keys = KeysIn(row);
                int span = SpanOf(row);
                int key = ((KeyOfColumn(row, column) + dx) % keys + keys) % keys;

                column = key * span;
                wanted = column;
            }

            if (dy != 0)
            {
                row = ((row + dy) % Rows + Rows) % Rows;
                column = ClampColumn(row, wanted);

                // A full row takes the column as its own (the bottom row its even one, as always); a short
                // row keeps the wanted column for the next row.
                if (KeysIn(row) * SpanOf(row) >= Columns)
                    wanted = column;
            }
        }

        /// <summary>The rows as text for the checks: each row's keys in the case asked, "/" between rows,
        /// the bottom row as "[5x2]".</summary>
        public string Describe(bool upper)
        {
            StringBuilder text = new StringBuilder();

            foreach (Key[] row in _keyRows)
            {
                foreach (Key key in row)
                    text.Append(key.Shown(upper));

                text.Append('/');
            }

            return text.Append('[').Append(BottomKeys).Append('x').Append(BottomSpan).Append(']').ToString();
        }
    }
}
