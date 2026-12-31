#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>The setting LizardWords: the lizardmen's words with their meanings in brackets.</summary>
    public enum UWLizardWordsEnum
    {
        /// <summary>As the original: the words as they are.</summary>
        Off = 0,

        /// <summary>The words Murgo has mimed (UWKnowledge, kept with the save).</summary>
        Learned = 1,

        /// <summary>Every word of the list, Murgo or not (kri'kla is no word of his).</summary>
        All = 2
    }

    /// <summary>
    /// THE LIZARDMEN'S WORDS (GitHub issue 20): people find the lizard
    /// language tiresome, so an option shows a word's meaning in brackets behind it - "Bica [hello],
    /// sor'click [stranger]." - in the lizardmen's conversations only, on display only: the strings, the
    /// conversation's run and its typed answers stay as they are.
    ///
    ///   - THE WORDS AND MEANINGS are those of Murgo's lessons (conversation 3608, slot 24: a word's string at
    ///     51, 53 ... 91 in our numbering, each followed by his mime), the meanings after
    ///     sircabirus.com/uw1walk_lizardmanlanguage.php; kri'kla (lurker) is none of Murgo's and so
    ///     shows only with All. "isila" (Iss'leek's slip, 3698:18) reads as isili. The meanings are the port's
    ///     texts (lizard.*), so a translator gives them in the language.
    ///   - LEARNED: a word counts once Murgo's mime for it was shown (UWKnowledgeSources: the mime string
    ///     carries the flag "lizard:&lt;word&gt;", kept in UWR.json with the mantras and spells).
    ///   - THE CONVERSATIONS: Sseetharee (slot 15), Ishtass (16, who speaks the player's tongue but names the
    ///     Thepa and the kri'kla), Iss'leek (114) and the lizardmen's own (277, 280, 281) - the partner's lines
    ///     and the player's answers. Murgo's own lessons keep their words bare.
    ///   - MATCHING: whole words, case ignored, the apostrophe and the hyphen part of a word - "'click" inside
    ///     "sor'click", "thes'click" or "'click-iriass" is not the word 'click.
    /// The first game only.
    /// </summary>
    public static class UWLizardWords
    {
        public sealed class Word
        {
            /// <summary>The word as the strings write it, lower case.</summary>
            public string Text = string.Empty;

            /// <summary>The meaning's text id (lizard.*).</summary>
            public string TextId = string.Empty;

            /// <summary>Murgo's mime for it in conversation 3608, our numbering; 0 for none.</summary>
            public int MimeIndex;

            /// <summary>The knowledge flag of a learned word (UWKnowledge).</summary>
            public string Flag => FlagPrefix + Text;
        }

        /// <summary>Murgo's conversation: his lessons' strings.</summary>
        public const int MurgoBlock = 3608;

        public const string FlagPrefix = "lizard:";

        /// <summary>
        /// HIS NAME GUESSED teaches urgo too: the player who types "Murgo" in the
        /// name-guessing (compared with string 23, our numbering) sees string 28, "He nods his head excitedly",
        /// printed there only - so the word for Murgo is known without the lesson.
        /// </summary>
        public const int NameIndex = 23;

        public const int NameGuessedIndex = 28;

        public const string NameWord = "urgo";

        private static Word MakeWord(string text, string id, int mime) => new Word { Text = text, TextId = id, MimeIndex = mime };

        /// <summary>The words in Murgo's order, kri'kla last.</summary>
        public static readonly Word[] Words =
        {
            MakeWord("sseth", "lizard.sseth", 52), MakeWord("'click", "lizard.click", 54), MakeWord("sor'click", "lizard.sor_click", 56),
            MakeWord("sstresh", "lizard.sstresh", 58), MakeWord("sorr", "lizard.sorr", 60), MakeWord("yeshor'click", "lizard.yeshor_click", 62),
            MakeWord("zekka", "lizard.zekka", 64), MakeWord("thesh", "lizard.thesh", 66), MakeWord("'click-iriass", "lizard.click_iriass", 68),
            MakeWord("thes'click", "lizard.thes_click", 70), MakeWord("sorra", "lizard.sorra", 72), MakeWord("yethe", "lizard.yethe", 74),
            MakeWord("isili", "lizard.isili", 76), MakeWord("tosa", "lizard.tosa", 78), MakeWord("urgo", "lizard.urgo", 80),
            MakeWord("thepa", "lizard.thepa", 82), MakeWord("bica", "lizard.bica", 84), MakeWord("thit", "lizard.thit", 86),
            MakeWord("ossli", "lizard.ossli", 88), MakeWord("eppa", "lizard.eppa", 90), MakeWord("sel'a", "lizard.sel_a", 92),
            MakeWord("kri'kla", "lizard.kri_kla", 0)
        };

        /// <summary>Other spellings in the strings, read as the word given.</summary>
        private static readonly Dictionary<string, string> s_variants = new Dictionary<string, string> { { "isila", "isili" } };

        /// <summary>The lizardmen's conversations, by slot (the first game).</summary>
        public static readonly int[] ConversationSlots = { 15, 16, 114, 277, 280, 281 };

        private static readonly Dictionary<string, Word> s_byText = ByText();

        private static Dictionary<string, Word> ByText()
        {
            Dictionary<string, Word> map = new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase);

            foreach (Word word in Words)
                map[word.Text] = word;

            return map;
        }

        /// <summary>Whether a conversation slot is one of the lizardmen's.</summary>
        public static bool IsLizardConversation(int slot)
        {
            return Array.IndexOf(ConversationSlots, slot) >= 0;
        }

        /// <summary>The word of a string, or null: case ignored, a known other spelling read as its word.</summary>
        public static Word? Find(string token)
        {
            if (string.IsNullOrEmpty(token))
                return null;

            if (s_variants.TryGetValue(token.ToLowerInvariant(), out string variant))
                token = variant;

            return s_byText.TryGetValue(token, out Word word) ? word : null;
        }

        /// <summary>The word Murgo's mime string stands for, or null.</summary>
        public static Word? OfMime(int index)
        {
            foreach (Word word in Words)
            {
                if (word.MimeIndex == index && index > 0)
                    return word;
            }

            return null;
        }

        /// <summary>
        /// A line with each word known accepts followed by its meaning in brackets ("Bica [hello]."); the line
        /// itself where none is known. A word is a run of letters, apostrophes and hyphens; an apostrophe at its
        /// end belongs to it only where the word is one (a closing quote does not).
        /// </summary>
        public static string Translate(string line, Func<Word, bool> known, Func<string, string> meaning)
        {
            if (string.IsNullOrEmpty(line))
                return line;

            StringBuilder? output = null;
            int at = 0;

            while (at < line.Length)
            {
                if (!IsWordChar(line[at]))
                {
                    output?.Append(line[at]);
                    at++;
                    continue;
                }

                int end = at;

                while (end < line.Length && IsWordChar(line[end]))
                    end++;

                string token = line.Substring(at, end - at);
                Word? word = Find(token) ?? Find(token.Trim('\'', '-'));

                if (word != null && known(word))
                {
                    output = output ?? new StringBuilder(line.Substring(0, at));
                    output.Append(token).Append(" [").Append(meaning(word.TextId)).Append(']');
                }
                else
                    output?.Append(token);

                at = end;
            }

            return output == null ? line : output.ToString();
        }

        private static bool IsWordChar(char letter)
        {
            return char.IsLetter(letter) || letter == '\'' || letter == '-';
        }

        /// <summary>The line as the setting (UWProgramRun.LizardWords) shows it in a lizardman's conversation: Off the line itself, Learned the
        /// words the knowledge holds, All every word.</summary>
        public static string Shown(UWLizardWordsEnum mode, string line, UWKnowledge known)
        {
            if (mode == UWLizardWordsEnum.Off)
                return line;

            return Translate(line, word => mode == UWLizardWordsEnum.All || known.HasFlag(word.Flag),
                id => UWText.T(id));
        }
    }
}
