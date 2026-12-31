#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SAVE GAME'S NAME TYPED IN THE CLASSIC OPTIONS, BOTH GAMES': the line starts with the slot's name (for an empty slot "&lt;not used yet&gt;", as the
    /// originals hand it over), cut to the most characters; the first typed character replaces it as a whole, Backspace
    /// edits it instead; typing stops at the limit. What stays the callers' is the rest of the prompt:
    /// where the line is shown, the keys, the save and its outcome (the second game saves an empty name as " ").
    ///
    /// A BACKSLASH IS REFUSED, a deviation: the originals take it, in our scroll it would start a colour code. The characters
    /// arrive through UWTextEntry's filter, which stays the callers'.
    /// </summary>
    public sealed class UWSaveNameLine
    {
        public UWSaveNameLine(int maxLength)
        {
            MaxLength = maxLength;
        }

        /// <summary>The most characters the line takes (the originals cut off anything longer).</summary>
        public int MaxLength { get; }

        /// <summary>The name typed so far.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>The slot's name still stands whole: the next typed character replaces it.</summary>
        public bool IsFresh { get; private set; }

        /// <summary>The line starts with the slot's name, cut to the limit, as a whole to be replaced.</summary>
        public void Begin(string slotName)
        {
            Text = slotName.Length > MaxLength ? slotName.Substring(0, MaxLength) : slotName;
            IsFresh = true;
        }

        /// <summary>A typed character: the first replaces the slot's name; false when nothing changed (a refused
        /// backslash, the limit reached).</summary>
        public bool Type(char letter)
        {
            if (letter == '\\')
                return false;

            if (IsFresh)
            {
                Text = string.Empty;
                IsFresh = false;
            }

            if (Text.Length >= MaxLength)
                return false;

            Text += letter;

            return true;
        }

        /// <summary>Backspace: the last character goes, and the name no longer stands whole.</summary>
        public void Backspace()
        {
            IsFresh = false;

            if (Text.Length > 0)
                Text = Text.Substring(0, Text.Length - 1);
        }
    }
}
