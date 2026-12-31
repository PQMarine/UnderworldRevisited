#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE RECORDINGS SAY WHERE THE TEXT DIFFERS: the cutscenes' strings were written before or beside the
    /// recordings, and some recordings say it otherwise. A subtitle shown WITH its recording (UWCutsceneRunner,
    /// Timing.SubtitlesWithSpeech) gives what is said; without speech the original's written text stays, as
    /// the original shows it.
    ///
    /// NO LINE OF THE GAME IS HELD HERE (the repository holds no text of
    /// the original): each line is known by a check value of its English string and changed by the few words
    /// the recording says otherwise. A line is changed only where the game's string is still exactly that
    /// English one (its check value matches and every word to change is found) - a translation keeps its own
    /// text.
    ///
    /// Keys: the cutscene and the string's index in the script (the game's numbering, as UWCutsceneScript
    /// reads it). The check value is FNV-1a over the string without its quotation marks (` ' ") and with its
    /// spaces collapsed, so the raw string (`` '') and the runner's cleaned one (") count alike.
    /// </summary>
    public static class UWCutsceneSpoken
    {
        /// <summary>One line the recording says otherwise.</summary>
        public sealed class Change
        {
            /// <summary>The game whose cutscene it is (the second game's since UW2 plan phase 5 part D).</summary>
            public UWGame Game = UWGame.Uw1;

            public int Cutscene;

            public int Index;

            /// <summary>The check value of the written English string (see the class).</summary>
            public uint WrittenCheck;

            /// <summary>Pairs: the written words, then what is said instead, each changed once, in order.</summary>
            public string[] Edits = System.Array.Empty<string>();
        }

        private static Change MakeChange(int cutscene, int index, uint check, params string[] edits)
        {
            return new Change { Cutscene = cutscene, Index = index, WrittenCheck = check, Edits = edits };
        }

        private static Change ChangeUw2(int cutscene, int index, uint check, params string[] edits)
        {
            return new Change { Game = UWGame.Uw2, Cutscene = cutscene, Index = index, WrittenCheck = check, Edits = edits };
        }

        private static readonly Change[] s_changes =
        {
            // The bedroom (CS000, voice 27): "rest", not "sleep".
            MakeChange(0, 1, 0xDD38333C, "to sleep", "to rest"),

            // The ghost in the dream (CS000, voice 24): the recording ends earlier.
            MakeChange(0, 5, 0xF27AD806, " upon us", ""),

            // Garamon in the bedroom (voices 37 and 38).
            MakeChange(0, 9, 0x1A7E7B34, "visitor from", "visitor, and from"),
            MakeChange(0, 10, 0x59C59D52, "I'd suspect", "Were he not dead, I'd suspect", ", were he alive", ""),
            MakeChange(0, 11, 0x715B74D7, "Still,", "No matter,", "shalt draw", "shalt serve to draw"),

            // Before Baron Almric (voices 35 and 11) and Corwin at the gate (voice 20).
            MakeChange(0, 25, 0xF4455148, "piercing blue", "hard gray"),
            MakeChange(0, 33, 0x3BF9A8B0, "the comings of", "the coming of"),
            MakeChange(0, 38, 0x6A4241B7, "thy lies", "then thy lies"),
            MakeChange(0, 40, 0xCF2AEDF8, "until Arial's voice do I hear", "till I hear Arial's voice"),

            // THE SECOND GAME. The first castle dream (CS030, BSP00): one recording for the four lines.
            ChangeUw2(24, 1, 0xACD24175, "friends", "associates"),
            ChangeUw2(24, 2, 0xBC56BD8E, "near Cove", "on Cove"),
            ChangeUw2(24, 3, 0xD89B1117, "Wish thou", "As it is said on your world, wish thou"),

            // The fourth castle dream (CS033, BSP04): the recording begins otherwise and does not say the second line.
            ChangeUw2(27, 0, 0x906E30B3, "I shall", "Patience, Avatar, I shall", ", Avatar.", "."),
            ChangeUw2(27, 1, 0x5FE44E02, WholeLine, string.Empty)
        };

        /// <summary>When a recording reaches a later line it speaks (the dreams' 998 lines), in seconds from its start:
        /// the port's subtitles with speech show the line then, not at the script's frame, which paces the text for
        /// reading without speech.</summary>
        public sealed class Timing
        {
            public UWGame Game;

            public int Cutscene;

            public int Index;

            public float Seconds;
        }

        private static readonly Timing[] s_timings =
        {
            new Timing { Game = UWGame.Uw2, Cutscene = 24, Index = 1, Seconds = 1.7f },
            new Timing { Game = UWGame.Uw2, Cutscene = 24, Index = 2, Seconds = 5.25f },
            new Timing { Game = UWGame.Uw2, Cutscene = 24, Index = 3, Seconds = 8.7f },
            new Timing { Game = UWGame.Uw2, Cutscene = 25, Index = 1, Seconds = 3.6f }
        };

        /// <summary>The lines a recording speaks after its first, with their times (see Timing).</summary>
        public static IEnumerable<Timing> TimingsOf(UWGame game, int cutscene)
        {
            foreach (Timing timing in s_timings)
            {
                if (timing.Game == game && timing.Cutscene == cutscene)
                    yield return timing;
            }
        }

        /// <summary>An edit whose written words are the whole line: the line becomes what is said instead (nothing
        /// where the recording does not say it).</summary>
        public const string WholeLine = "";

        /// <summary>The subtitle for a line spoken by its recording, in either game's cutscenes: what is said, where it
        /// differs from the English text and the text is still that English one; else the text as it is.</summary>
        public static string? Subtitle(UWGame game, int cutscene, int index, string? text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            foreach (Change change in s_changes)
            {
                if (change.Game != game || change.Cutscene != cutscene || change.Index != index)
                    continue;

                if (Check(text) != change.WrittenCheck)
                    return text;

                string edited = text.Trim();

                if (change.Edits.Length == 2 && change.Edits[0] == WholeLine)
                    return change.Edits[1];

                for (int i = 0; i + 1 < change.Edits.Length; i += 2)
                {
                    int at = edited.IndexOf(change.Edits[i], System.StringComparison.Ordinal);

                    if (at < 0)
                        return text;

                    edited = edited.Substring(0, at) + change.Edits[i + 1] + edited.Substring(at + change.Edits[i].Length);
                }

                return edited;
            }

            return text;
        }

        /// <summary>The check value of a line: FNV-1a over its characters (low byte, then high byte) without
        /// quotation marks and with the spaces collapsed.</summary>
        public static uint Check(string text)
        {
            uint hash = 2166136261;
            bool space = false;
            bool any = false;

            void Mix(int bits)
            {
                hash ^= (uint)(bits & 0xFF);
                hash *= 16777619;
            }

            foreach (char letter in text)
            {
                if (letter == '`' || letter == '\'' || letter == '"')
                    continue;

                if (char.IsWhiteSpace(letter))
                {
                    space = any;
                    continue;
                }

                if (space)
                {
                    Mix(' ');
                    Mix(0);
                    space = false;
                }

                Mix(letter);
                Mix(letter >> 8);
                any = true;
            }

            return hash;
        }

        /// <summary>Every changed line, for the check against the game's strings.</summary>
        public static IEnumerable<Change> Changes => s_changes;
    }
}
