using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MODERN WINDOWS' MODELS, PINNED: the three view models of the modern windows, in the core - UWCharacterRows (the
    /// Character tab's rows), UWSpellList (the Spells tab's entries, both games, nothing hidden shown and everything
    /// shown) and UWConversationHistory (the history's parts and the heads' marks for a few fixed conversations: a short
    /// one, one past a part's letters, heads with and without a picture, the player's indented lines, rich text escaped).
    /// Kept in Pins/modern-models.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckModernModelPin(CheckContext context)
        {
            Check.Group("The modern windows' models (character rows, spell list, conversation history)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (int page in new[] { 0, 75, 80, 128 })
                now["rows.page " + page.ToString("D3")] = "head " + UWCharacterRows.Rows(true, page) + " without " + UWCharacterRows.Rows(false, page);

            StringBuilder cells = new StringBuilder();

            for (int value = 0; value < UWCharacterSheet.ValueCount; value++)
                cells.Append(UWCharacterRows.ValueColumn(value)).Append(',').Append(UWCharacterRows.ValueLine(value)).Append(' ');

            now["rows.values"] = cells.ToString().TrimEnd();
            cells.Clear();

            for (int entry = 0; entry < UWCharacterSheet.SkillEntries; entry++)
                cells.Append(UWCharacterRows.SkillColumn(entry)).Append(',').Append(UWCharacterRows.SkillRow(entry)).Append(' ');

            now["rows.skills"] = cells.ToString().TrimEnd();
            now["rows.class lines"] = string.Join(" | ", UWCharacterRows.ClassLines("Fighter, level 3", "Fighter", "3"));

            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile profile in UWGameProfiles.All)
                {
                    Session = new UWGameSession(profile);

                    string game = profile == UWGameProfiles.Uw1 ? "uw1" : "uw2";

                    foreach (int shown in new[] { 0, (1 << UWKnowledgeSources.HiddenSpells.Length) - 1 })
                    {
                        StringBuilder text = new StringBuilder();
                        List<UWSpellList.Entry> entries = UWSpellList.Build(Session.RunicMagic, shown, out int rows);

                        foreach (UWSpellList.Entry entry in entries)
                        {
                            text.Append(entry.IsHeading ? "c" + entry.Circle + "/" + entry.ManaCost
                                : entry.Spell.Index.ToString()).Append('@').Append(entry.Top).Append(' ');
                        }

                        now["spells." + game + " shown " + shown] = text.Append("rows ").Append(rows).ToString();
                    }
                }
            }
            finally
            {
                Session = before;
            }

            object headA = "A";
            object headB = "B";
            Func<int, object> headOf = picture => picture == 1 ? headA : picture == 2 ? headB : null;
            Func<UWConversationSession.Line, string> hexOf = line => line.IsNpc ? "#N" : line.IsPlayer ? "#P" : "#T";

            foreach ((string Name, UWConversationSession.Line[] Lines, int Shown, int Size) testCase in HistoryCases())
            {
                List<UWConversationHistory.Mark<object>> marks = new List<UWConversationHistory.Mark<object>>();
                List<string> parts = UWConversationHistory.Parts(testCase.Lines, testCase.Shown, testCase.Size, headOf, "[ROOM]", hexOf, marks);
                StringBuilder text = new StringBuilder();

                text.Append(parts.Count).Append(" parts");

                foreach (string part in parts)
                    text.Append(" | ").Append(part.Length).Append(':').Append(UWConversationHistory.Letters(part)).Append(':')
                        .Append(ShortHash(part));

                foreach (UWConversationHistory.Mark<object> mark in marks)
                    text.Append(" | head ").Append(mark.Head).Append(" part ").Append(mark.Part).Append(" after ")
                        .Append(ShortHash(mark.TextBefore));

                now["history." + testCase.Name] = text.ToString();
            }

            ComparePins(context, "modern-models.txt", "modern models", now, key => key.Substring(0, key.IndexOf('.')));
        }

        private static IEnumerable<(string, UWConversationSession.Line[], int, int)> HistoryCases()
        {
            UWConversationSession.Line Line(string text, int who) => new UWConversationSession.Line
            {
                Text = text, IsNpc = who == 0, IsPlayer = who == 1
            };

            UWConversationSession.Line Head(int picture) => new UWConversationSession.Line { Picture = picture };

            yield return ("empty", new UWConversationSession.Line[0], 0, 20);
            yield return ("short", new[] { Line("Hello, stranger.", 0), Line("Who are you?\nAnd where am I?", 1), Line("A <b>quiet</b> place.", 2) }, 3, 20);
            yield return ("shown less", new[] { Line("One.", 0), Line("Two.", 1), Line("Three.", 0) }, 2, 9);
            yield return ("empty and null", new[] { Line(null, 0), Line(string.Empty, 1), Line("Only this.", 0) }, 3, 30);
            yield return ("heads", new[] { Line("Before.", 0), Head(1), Line("Under the first head.", 0), Head(3), Line("No head here.", 1),
                Head(2), Head(1), Line("Two heads before me.", 0) }, 8, 24);

            List<UWConversationSession.Line> longLines = new List<UWConversationSession.Line>();

            for (int line = 0; line < 12; line++)
                longLines.Add(Line(new string('w', 150 + (line * 20)) + " end " + line, line % 2));

            longLines.Insert(7, Head(2));

            yield return ("long", longLines.ToArray(), longLines.Count, 18);
        }

        /// <summary>A short, stable hash of a text (FNV-1a over its chars), so a pin line stays readable.</summary>
        private static string ShortHash(string text)
        {
            uint hash = 2166136261u;

            foreach (char ch in text)
            {
                hash ^= ch;
                hash *= 16777619u;
            }

            return hash.ToString("X8");
        }
    }
}
