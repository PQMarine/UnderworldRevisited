#nullable enable

using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TEXT OF A MULTI-LINE FIELD ON THE KIT: the help's notes (UWKitRows.TextArea). The text, the
    /// cursor in it, line breaks ('\n'), typing, pasting, Backspace and Delete, the cursor left and right
    /// and to any place (MoveTo). Where the lines wrap on the screen is the kit's to measure with the font
    /// in use, so the moves up and down and to a line's start or end, and a click into the text, hand the
    /// target place in through MoveTo. Engine-free, so the rules have self-checks.
    /// </summary>
    public sealed class UWTextArea
    {
        /// <summary>The text typed so far.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Where the next character goes: 0 before the first, Text.Length after the last.</summary>
        public int Caret { get; private set; }

        /// <summary>
        /// THE NOTES' FILTER: every character but a control code and half of a surrogate pair. IMGUI's
        /// TextArea took accents and umlauts too, and the notes are written to the save's UWR.json as
        /// UTF-8 (UWHelpNotes), so they keep them; the one-line fields keep their ASCII filter
        /// (UWTextLine.IsTypeable). Line breaks come from Enter (NewLine), never from a typed character.
        /// </summary>
        public static bool IsTypeable(char character)
        {
            return !char.IsControl(character) && !char.IsSurrogate(character);
        }

        /// <summary>Starts the area on a text, the cursor after its last character. The text is taken as
        /// it is - notes loaded from a save stay byte for byte what they were until the player types.</summary>
        public void Set(string text)
        {
            Text = text ?? string.Empty;
            Caret = Text.Length;
        }

        /// <summary>A typed character at the cursor; false when the filter refuses it.</summary>
        public bool Insert(char character)
        {
            if (!IsTypeable(character))
                return false;

            InsertText(character.ToString());

            return true;
        }

        /// <summary>A line break at the cursor (Enter).</summary>
        public void NewLine()
        {
            InsertText("\n");
        }

        /// <summary>A pasted text at the cursor: line breaks kept (a carriage return and line feed as
        /// one), every other character through the filter. Returns how many characters went in.</summary>
        public int Paste(string text)
        {
            string normalised = Normalise(text);
            StringBuilder kept = new StringBuilder(normalised.Length);

            foreach (char character in normalised)
            {
                if (character == '\n' || IsTypeable(character))
                    kept.Append(character);
            }

            if (kept.Length > 0)
                InsertText(kept.ToString());

            return kept.Length;
        }

        /// <summary>The character before the cursor goes; false at the start.</summary>
        public bool Backspace()
        {
            if (Caret <= 0)
                return false;

            Text = Text.Remove(Caret - 1, 1);
            Caret--;

            return true;
        }

        /// <summary>The character after the cursor goes; false at the end.</summary>
        public bool Delete()
        {
            if (Caret >= Text.Length)
                return false;

            Text = Text.Remove(Caret, 1);

            return true;
        }

        public void Left()
        {
            if (Caret > 0)
                Caret--;
        }

        public void Right()
        {
            if (Caret < Text.Length)
                Caret++;
        }

        /// <summary>The cursor to a place, kept inside the text.</summary>
        public void MoveTo(int at)
        {
            Caret = at < 0 ? 0 : (at > Text.Length ? Text.Length : at);
        }

        private void InsertText(string text)
        {
            Text = Text.Insert(Caret, text);
            Caret += text.Length;
        }

        private static string Normalise(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
