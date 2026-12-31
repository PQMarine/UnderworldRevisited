using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE TYPED WORDS in a language beyond ASCII. The text entries' filter takes the language's letters
    /// (UWTextLine.LanguageLetters, German: the umlauts and the sharp s) and only then; a map note upper-cases them and
    /// writes the sharp s as SS; a note and a save name keep them as their Latin-1 byte and read them back; the
    /// conversation's compare and contains fold the umlauts' case and take the German quotation marks for punctuation.
    /// English (no letters) types, stores and compares as before. Data-free; made-up words only.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const char AUmlaut = 'ä';

        private const char CapitalAUmlaut = 'Ä';

        private const char SharpS = 'ß';

        private void CheckTypedWords()
        {
            Check.Group("Typed words beyond ASCII (UWTextLine.LanguageLetters, compare and contains - translation wave 2)");

            string before = UWTextLine.LanguageLetters;

            try
            {
                CheckTypedFilter();
                CheckTypedMapNotes();
                CheckTypedStorage();
                CheckTypedCompare();
            }
            finally
            {
                UWTextLine.LanguageLetters = before;
            }
        }

        private static void CheckTypedFilter()
        {
            UWTextLine line = new UWTextLine();

            UWTextLine.LanguageLetters = UWGrammar.English.TypeableLetters;

            Check.Bool("filter: English takes no umlaut", UWTextLine.IsTypeableInLanguage(AUmlaut) || line.Takes(AUmlaut), false);
            Check.Bool("filter: ... and every printable ASCII character", UWTextLine.IsTypeableInLanguage(' ') && UWTextLine.IsTypeableInLanguage('~')
                && !UWTextLine.IsTypeableInLanguage('\u007f'), true);

            UWTextLine.LanguageLetters = UWGrammar.German.TypeableLetters;

            Check.Bool("filter: German takes the umlauts and the sharp s", UWTextLine.IsTypeableInLanguage(AUmlaut)
                && UWTextLine.IsTypeableInLanguage(CapitalAUmlaut) && UWTextLine.IsTypeableInLanguage(SharpS), true);
            Check.Bool("filter: ... not other accents", UWTextLine.IsTypeableInLanguage('é'), false);
            Check.Bool("filter: the ASCII filter stays ASCII", UWTextLine.IsTypeable(AUmlaut), false);

            line.Set(string.Empty, 10);
            line.InsertText("Gr" + AUmlaut + SharpS + "eé");

            Check.Str("filter: the kit's line (the modern save name) takes them", Codes(line.Text), "47 72 E4 DF 65");
        }

        private static void CheckTypedMapNotes()
        {
            System.Func<string, int> width = text => text.Length * 4;
            string appended;

            UWTextLine.LanguageLetters = UWGrammar.English.TypeableLetters;

            Check.Bool("map notes: English refuses an umlaut", UWMapNoteRules.TryAppend("A", AUmlaut, 10, width, out appended), false);

            UWTextLine.LanguageLetters = UWGrammar.German.TypeableLetters;

            Check.Bool("map notes: German takes it, upper-cased", UWMapNoteRules.TryAppend("A", AUmlaut, 10, width, out appended)
                && appended == "A" + CapitalAUmlaut, true);
            Check.Bool("map notes: the sharp s becomes SS", UWMapNoteRules.TryAppend("A", SharpS, 10, width, out appended) && appended == "ASS", true);
            Check.Bool("map notes: ... refused whole at the length limit",
                UWMapNoteRules.TryAppend(new string('A', 45), SharpS, 0, text => 0, out appended), false);
        }

        private void CheckTypedStorage()
        {
            Check.Str("save name: an umlaut and the sharp s as their Latin-1 byte", ByteCodes(UWSavegameStore.EncodeDescription("Gr" + AUmlaut + SharpS + "e €1")),
                "47 72 E4 DF 65 20 31");
            Check.Str("save name: English as before", ByteCodes(UWSavegameStore.EncodeDescription("Save 1~")), "53 61 76 65 20 31 7E");

            // The character's name: its entry takes the language's Latin-1 letters, PLAYER.DAT
            // keeps them as their byte and reads them back; what a save cannot keep stays the old underscore.
            UWPlayerRecordUw1 named = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "J" + AUmlaut + "rж~" });
            byte[] name = named.Record;

            Check.Str("character name: the umlaut as its Latin-1 byte, read back", ByteCodes(new[] { name[0], name[1], name[2], name[3], name[4], name[5] })
                + " " + named.Name, "4A E4 72 5F 7E 00 J" + AUmlaut + "r_~");

            byte[] file = new byte[2 + 54];

            file[2] = 0xC4;
            file[3] = (byte)'P';
            file[2 + 0x32] = 40;

            List<UWLevel.MapNote> read = UWLevel.ParseMapNotes(file, 2, file.Length);

            Check.Str("map note block: a note starting with A-umlaut reads", read.Count == 1 ? Codes(read[0].Text) : "none", "C4 50");
            Check.Bool("map note block: ... and goes back byte for byte", read.Count == 1 && UWSaveCodec.BuildMapNoteBlock(read)[0] == 0xC4, true);

            file[2] = 0xD7;

            Check.Int("map note block: a sign above 0x7E still ends the notes", UWLevel.ParseMapNotes(file, 2, file.Length).Count, 0);
        }

        private static void CheckTypedCompare()
        {
            string gruen = "grün";
            string gruenCapital = "GRÜN";

            Check.Bool("compare: the umlaut's case folds", UWConversationTextRules.SameText(gruenCapital, gruen), true);
            Check.Bool("compare: English as before", UWConversationTextRules.SameText("Rawstag", "RAWSTAG")
                && !UWConversationTextRules.SameText("Rawstag", "Rawstag!"), true);
            Check.Bool("compare: the sharp s is no SS", UWConversationTextRules.SameText("Stra" + SharpS + "e", "STRASSE"), false);
            Check.Bool("contains: an umlaut word in capitals", UWConversationTextRules.ContainsWord("Ich suche " + gruenCapital + "ES Gras", gruen + "es"), true);
            Check.Bool("contains: German quotation marks are punctuation",
                UWConversationTextRules.ContainsWord("„" + gruen + "“", gruen), true);
            Check.Bool("contains: an umlaut is a letter, no boundary", UWConversationTextRules.ContainsWord(gruen + "ä", gruen), false);
        }

        private static string ByteCodes(byte[] bytes)
        {
            List<string> codes = new List<string>();

            foreach (byte value in bytes)
                codes.Add(value.ToString("X2"));

            return string.Join(" ", codes);
        }
    }
}
