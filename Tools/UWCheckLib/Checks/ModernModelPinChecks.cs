using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MODERN WINDOWS' MODELS, PINNED (cleanup plan 2 step F-i, 2026-12-15): the three view models that left the
    /// modern windows for the core - UWCharacterRows (the Character tab's rows), UWSpellList (the Spells tab's entries,
    /// both games, nothing hidden shown and everything shown) and UWConversationHistory (the history's parts and the
    /// heads' marks for a few fixed conversations: a short one, one past a part's letters, heads with and without a
    /// picture, the player's indented lines, rich text escaped). Kept in Pins/modern-models.txt, recorded from the new
    /// classes after a transcription of the windows' old code gave the same over every mask of the hidden spells and
    /// 20000 random conversations.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckModernModelPin(CheckContext pOContext)
        {
            Check.Group("The modern windows' models (character rows, spell list, conversation history)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (int liPage in new[] { 0, 75, 80, 128 })
                lONow["rows.page " + liPage.ToString("D3")] = "head " + UWCharacterRows.Rows(true, liPage) + " without " + UWCharacterRows.Rows(false, liPage);

            StringBuilder lOCells = new StringBuilder();

            for (int liValue = 0; liValue < UWCharacterSheet.ValueCount; liValue++)
                lOCells.Append(UWCharacterRows.ValueColumn(liValue)).Append(',').Append(UWCharacterRows.ValueLine(liValue)).Append(' ');

            lONow["rows.values"] = lOCells.ToString().TrimEnd();
            lOCells.Clear();

            for (int liEntry = 0; liEntry < UWCharacterSheet.SkillEntries; liEntry++)
                lOCells.Append(UWCharacterRows.SkillColumn(liEntry)).Append(',').Append(UWCharacterRows.SkillRow(liEntry)).Append(' ');

            lONow["rows.skills"] = lOCells.ToString().TrimEnd();
            lONow["rows.class lines"] = string.Join(" | ", UWCharacterRows.ClassLines("Fighter, level 3", "Fighter", "3"));

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lIProfile in UWGameProfiles.All)
                {
                    UWGameSession.MakeCurrent(new UWGameSession(lIProfile));

                    string lsGame = lIProfile == UWGameProfiles.Uw1 ? "uw1" : "uw2";

                    foreach (int liShown in new[] { 0, (1 << UWKnowledgeSources.HiddenSpells.Length) - 1 })
                    {
                        StringBuilder lOText = new StringBuilder();
                        List<UWSpellList.Entry> lOEntries = UWSpellList.Build(liShown, out int liRows);

                        foreach (UWSpellList.Entry lOEntry in lOEntries)
                        {
                            lOText.Append(lOEntry.IsHeading ? "c" + lOEntry.Circle + "/" + lOEntry.ManaCost
                                : lOEntry.Spell.Index.ToString()).Append('@').Append(lOEntry.Top).Append(' ');
                        }

                        lONow["spells." + lsGame + " shown " + liShown] = lOText.Append("rows ").Append(liRows).ToString();
                    }
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }

            object lOHeadA = "A";
            object lOHeadB = "B";
            Func<int, object> lOHeadOf = piPicture => piPicture == 1 ? lOHeadA : piPicture == 2 ? lOHeadB : null;
            Func<UWConversationSession.Line, string> lOHexOf = pOLine => pOLine.IsNpc ? "#N" : pOLine.IsPlayer ? "#P" : "#T";

            foreach ((string Name, UWConversationSession.Line[] Lines, int Shown, int Size) lOCase in fHistoryCases())
            {
                List<UWConversationHistory.Mark<object>> lOMarks = new List<UWConversationHistory.Mark<object>>();
                List<string> lOParts = UWConversationHistory.Parts(lOCase.Lines, lOCase.Shown, lOCase.Size, lOHeadOf, "[ROOM]", lOHexOf, lOMarks);
                StringBuilder lOText = new StringBuilder();

                lOText.Append(lOParts.Count).Append(" parts");

                foreach (string lsPart in lOParts)
                    lOText.Append(" | ").Append(lsPart.Length).Append(':').Append(UWConversationHistory.Letters(lsPart)).Append(':')
                        .Append(fShortHash(lsPart));

                foreach (UWConversationHistory.Mark<object> lOMark in lOMarks)
                    lOText.Append(" | head ").Append(lOMark.Head).Append(" part ").Append(lOMark.Part).Append(" after ")
                        .Append(fShortHash(lOMark.TextBefore));

                lONow["history." + lOCase.Name] = lOText.ToString();
            }

            fComparePins(pOContext, "modern-models.txt", "modern models", lONow, psKey => psKey.Substring(0, psKey.IndexOf('.')));
        }

        private static IEnumerable<(string, UWConversationSession.Line[], int, int)> fHistoryCases()
        {
            UWConversationSession.Line fLine(string psText, int piWho) => new UWConversationSession.Line
            {
                Text = psText, IsNpc = piWho == 0, IsPlayer = piWho == 1
            };

            UWConversationSession.Line fHead(int piPicture) => new UWConversationSession.Line { Picture = piPicture };

            yield return ("empty", new UWConversationSession.Line[0], 0, 20);
            yield return ("short", new[] { fLine("Hello, stranger.", 0), fLine("Who are you?\nAnd where am I?", 1), fLine("A <b>quiet</b> place.", 2) }, 3, 20);
            yield return ("shown less", new[] { fLine("One.", 0), fLine("Two.", 1), fLine("Three.", 0) }, 2, 9);
            yield return ("empty and null", new[] { fLine(null, 0), fLine(string.Empty, 1), fLine("Only this.", 0) }, 3, 30);
            yield return ("heads", new[] { fLine("Before.", 0), fHead(1), fLine("Under the first head.", 0), fHead(3), fLine("No head here.", 1),
                fHead(2), fHead(1), fLine("Two heads before me.", 0) }, 8, 24);

            List<UWConversationSession.Line> lOLong = new List<UWConversationSession.Line>();

            for (int liLine = 0; liLine < 12; liLine++)
                lOLong.Add(fLine(new string('w', 150 + (liLine * 20)) + " end " + liLine, liLine % 2));

            lOLong.Insert(7, fHead(2));

            yield return ("long", lOLong.ToArray(), lOLong.Count, 18);
        }

        /// <summary>A short, stable hash of a text (FNV-1a over its chars), so a pin line stays readable.</summary>
        private static string fShortHash(string psText)
        {
            uint luHash = 2166136261u;

            foreach (char lcChar in psText)
            {
                luHash ^= lcChar;
                luHash *= 16777619u;
            }

            return luHash.ToString("X8");
        }
    }
}
