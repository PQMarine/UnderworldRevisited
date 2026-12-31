#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SPELLING OF THE CHARACTER'S WORDS as the character pages print them: the level as an ordinal and title case.
    /// The words themselves are the game's (UWGameTexts.ClassName, SkillName). They serve the classic panel (UWHudPanel),
    /// the modern original stats page (UWModernStatsPage), the help window (also for the modern panel), character creation
    /// and the shrine. Static: pure helpers on a number or a word.
    /// </summary>
    public static class UWCharacterText
    {
        /// <summary>The entries of the skill list: Attack and Defense, then the eighteen skills -
        /// the twenty the classic stats page and the modern ones page through.</summary>
        public const int SkillEntryCount = 2 + UWPlayerFile.SkillCount;

        /// <summary>The level as an ordinal number, as on the original's stats page: 1ST, 2ND,
        /// 3RD, 4TH ... - 11TH to 13TH (and 111TH ...) take TH.</summary>
        public static string Ordinal(int number)
        {
            int lastTwo = number % 100;
            int last = number % 10;

            string suffix = "TH";

            if (lastTwo < 11 || lastTwo > 13)
            {
                if (last == 1)
                    suffix = "ST";
                else if (last == 2)
                    suffix = "ND";
                else if (last == 3)
                    suffix = "RD";
            }

            return number + suffix;
        }

        /// <summary>A word in title case, "Fighter", "Picklock" - the spelling of the help window
        /// and the modern panel; null gives an empty string.</summary>
        public static string TitleCase(string text)
        {
            return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                (text ?? string.Empty).Trim().ToLowerInvariant());
        }
    }
}
