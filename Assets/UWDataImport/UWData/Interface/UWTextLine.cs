#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LINE OF A TEXT FIELD ON THE KIT: the text, the cursor in it and
    /// the most characters it takes, for the setup bar's folder path and the
    /// modern game menu's save name (UWKitRows.TextField). The
    /// characters come from UWTextEntry (the text events, and the keys themselves where none arrive, as
    /// on Linux - UWTypedKeys); Backspace, Delete, the arrows, Home and End move and edit here. Enter and
    /// Escape are the field's owner's to read. Engine-free, so the rules have self-checks.
    /// </summary>
    public sealed class UWTextLine
    {
        /// <summary>The text typed so far.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Where the next character goes: 0 before the first, Text.Length after the last.</summary>
        public int Caret { get; private set; }

        /// <summary>The most characters the line takes; 0 for no limit.</summary>
        public int MaxLength { get; private set; }

        /// <summary>THE ONE FILTER of typed text: printable ASCII, 0x20 to 0x7E, no control codes
        /// (UWTextEntry's; here since 8b.1, so the engine-free line keeps it too).</summary>
        public static bool IsTypeable(char character)
        {
            return character >= 0x20 && character <= 0x7E;
        }

        /// <summary>
        /// THE LANGUAGE'S LETTERS BEYOND ASCII: the ones the text
        /// entries take besides printable ASCII - the grammar's TypeableLetters of the language in force
        /// (UWLanguage sets it at startup; German: a-, o-, u-umlaut, their capitals, the sharp s, which
        /// the classic fonts draw, UWFontGlyphBuilder). Empty in English, so English types as before.
        /// </summary>
        public static string LanguageLetters { get; set; } = string.Empty;

        /// <summary>One of the language's letters beyond ASCII (LanguageLetters).</summary>
        public static bool IsLanguageLetter(char character)
        {
            return character > 0x7E && !string.IsNullOrEmpty(LanguageLetters) && LanguageLetters.IndexOf(character) >= 0;
        }

        /// <summary>The filter of the texts that may hold the language's letters - the conversation's
        /// answer, the mantra, the map note, the save name: printable ASCII and LanguageLetters, and with
        /// the input method (ImeOn) every character it commits.</summary>
        public static bool IsTypeableInLanguage(char character)
        {
            return IsTypeable(character) || IsLanguageLetter(character) || (ImeOn && IsImeCharacter(character));
        }

        /// <summary>
        /// THE SYSTEM'S INPUT METHOD (grammar.rule.ime, UWLanguageFont):
        /// set with the language. While it is on, the text entries turn the input method on (UWTextEntry)
        /// and take every character it commits beyond ASCII (IsImeCharacter). Off in English and German.
        /// </summary>
        public static bool ImeOn { get; set; }

        /// <summary>A character an input method commits that a line takes: beyond ASCII, no control code,
        /// not half of a pair of UTF-16 surrogates (a character beyond the first 65536 - no font of the port
        /// would draw it).</summary>
        public static bool IsImeCharacter(char character)
        {
            return character > 0x7E && !char.IsControl(character) && !char.IsSurrogate(character);
        }

        /// <summary>
        /// THE LANGUAGE'S ALPHABET (IUWGrammar.Alphabet): the gamepad letter
        /// grid's letter keys in order, upper case, and their lower case letter for letter (UWLetterGridLayout).
        /// A to Z in English and wherever the language's file names none. Set with UseLanguage.
        /// </summary>
        public static string Alphabet { get; private set; } = UWGrammarEnglish.LatinAlphabet;

        public static string AlphabetLower { get; private set; } = UWGrammarEnglish.LatinAlphabet.ToLowerInvariant();

        /// <summary>The language in force for the text entries (UWLanguage): its alphabet, and as
        /// LanguageLetters its TypeableLetters together with every letter of its alphabet beyond ASCII in
        /// both cases - so the fields take whatever the letter grid offers - and its input method (ImeOn).
        /// English: A to Z, no letters, no input method.</summary>
        public static void UseLanguage(IUWGrammar grammar)
        {
            string upper = grammar.Alphabet;
            string lower = grammar.AlphabetLower;
            System.Text.StringBuilder letters = new System.Text.StringBuilder(grammar.TypeableLetters);

            foreach (char character in upper + lower)
            {
                if (character > 0x7E && letters.ToString().IndexOf(character) < 0)
                    letters.Append(character);
            }

            Alphabet = upper;
            AlphabetLower = lower;
            LanguageLetters = letters.ToString();

            // The input method of the language whose texts are in force (UWText - grammar.rule.ime).
            ImeOn = UWLanguageFont.ImeWanted;
        }

        /// <summary>English for the text entries: A to Z, no letters beyond ASCII, no input method.</summary>
        public static void UseEnglish()
        {
            Alphabet = UWGrammarEnglish.LatinAlphabet;
            AlphabetLower = UWGrammarEnglish.LatinAlphabet.ToLowerInvariant();
            LanguageLetters = string.Empty;
            ImeOn = false;
        }

        /// <summary>
        /// WHAT A SAVE KEEPS: printable ASCII and the Latin-1 letters (UWLevel.IsLatin1Letter),
        /// as their byte - the character's name in PLAYER.DAT, a map note, a save game's name. A letter of an
        /// alphabet beyond Latin-1 (Greek, Cyrillic) is typed into a conversation's answer or a mantra but
        /// cannot be kept there: the name's entry and the map note refuse it, the save name leaves it out.
        /// </summary>
        public static bool IsStorable(char character)
        {
            return IsTypeable(character) || UWLevel.IsLatin1Letter(character);
        }

        /// <summary>The filter of a text the save keeps (the character's name): the language's (IsTypeableInLanguage)
        /// as far as the save can keep it (IsStorable).</summary>
        public static bool IsTypeableAndStorable(char character)
        {
            return IsTypeableInLanguage(character) && IsStorable(character);
        }

        /// <summary>Starts the line on a text, the cursor after its last character; a text longer than
        /// the limit is cut to it, as IMGUI's TextField with a length did.</summary>
        public void Set(string text, int maxLength)
        {
            MaxLength = maxLength < 0 ? 0 : maxLength;

            string limited = text ?? string.Empty;

            if (MaxLength > 0 && limited.Length > MaxLength)
                limited = limited.Substring(0, MaxLength);

            Text = limited;
            Caret = limited.Length;
        }

        /// <summary>A typed character at the cursor; false when the filter or the limit refuses it.</summary>
        public bool Insert(char character)
        {
            if (!Takes(character) || (MaxLength > 0 && Text.Length >= MaxLength))
                return false;

            Text = Text.Insert(Caret, character.ToString());
            Caret++;

            return true;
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

        public void Home()
        {
            Caret = 0;
        }

        public void End()
        {
            Caret = Text.Length;
        }

        // ------------------------------------------------- Any text, pasted text

        /// <summary>
        /// ANY TEXT BUT CONTROL CODES: the folder path takes what a path may
        /// hold - "C:\Users\Jürgen"; the other lines keep the one filter (the
        /// original's font knows ASCII only). Set by the field's owner before typing starts.
        /// </summary>
        public bool AnyText { get; set; }

        /// <summary>Whether the line takes a character: the one filter with the language's letters
        /// (IsTypeableInLanguage - the modern save name), or with AnyText every
        /// character that is no control code.</summary>
        public bool Takes(char character)
        {
            return AnyText ? !char.IsControl(character) : IsTypeableInLanguage(character);
        }

        /// <summary>A pasted text at the cursor, character by character through the line's filter and
        /// limit (a line break and whatever else it refuses drop out, as IMGUI's field took a paste);
        /// returns how many characters went in.</summary>
        public int InsertText(string text)
        {
            int count = 0;

            if (text == null)
                return 0;

            foreach (char character in text)
            {
                if (Insert(character))
                    count++;
            }

            return count;
        }
    }
}
