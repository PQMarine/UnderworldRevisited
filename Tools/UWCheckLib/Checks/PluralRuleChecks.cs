using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// TRANSLATION WAVE 4: the CLDR plural table (UWPluralRules) against CLDR's own
    /// integer samples of plurals.xml: every sample number of every category of
    /// every code of the table (en de nl sv fi no nb nn da hu tr fr pt pt-PT es it ca ru uk pl cs sk
    /// ja zh ko) gives that category; the categories a language takes; a region and an unknown code.
    /// Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>CLDR's integer samples per rule: "category: numbers; ...", ranges a~b.</summary>
        private static readonly string[][] s_pluralSamples =
        {
            new[] { "en de nl sv fi it ca pt-PT", "one: 1", "other: 0, 2~16, 100, 1000, 10000, 100000" },
            new[] { "no nb nn da hu tr", "one: 1", "other: 0, 2~16, 100, 1000, 10000, 100000, 1000000" },
            new[] { "fr pt", "one: 0, 1", "many: 1000000, 2000000", "other: 2~17, 100, 1000, 10000, 100000" },
            new[] { "es it ca pt-PT", "one: 1", "many: 1000000, 2000000, 6000000", "other: 0, 2~16, 100, 1000, 10000, 100000" },
            new[] { "ru uk", "one: 1, 21, 31, 41, 51, 61, 71, 81, 101, 1001", "few: 2~4, 22~24, 32~34, 42~44, 52~54, 62, 102, 1002",
                "many: 0, 5~19, 100, 1000, 10000, 100000, 1000000" },
            new[] { "pl", "one: 1", "few: 2~4, 22~24, 32~34, 42~44, 52~54, 62, 102, 1002", "many: 0, 5~19, 21, 100, 1000, 10000, 100000, 1000000" },
            new[] { "cs sk", "one: 1", "few: 2~4", "other: 0, 5~19, 100, 1000, 10000, 100000, 1000000" },
            new[] { "ja zh ko", "other: 0~15, 100, 1000, 10000, 100000, 1000000" }
        };

        private static void CheckPluralRules()
        {
            Check.Group("Plural categories (UWPluralRules, CLDR's integer samples - translation wave 4)");

            StringBuilder wrong = new StringBuilder();
            int samples = 0;

            foreach (string[] row in s_pluralSamples)
            {
                foreach (string code in row[0].Split(' '))
                {
                    for (int at = 1; at < row.Length; at++)
                    {
                        int colon = row[at].IndexOf(':');
                        string category = row[at].Substring(0, colon);

                        foreach (long number in PluralNumbers(row[at].Substring(colon + 1)))
                        {
                            samples++;

                            string got = UWPluralRules.Category(code, number);

                            if (got != category)
                                wrong.Append(code).Append(' ').Append(number).Append(": ").Append(got).Append(" not ").Append(category).Append("; ");
                        }
                    }
                }
            }

            Check.Str("plural: every CLDR integer sample in its category (" + samples + " samples over " + UWPluralRules.Codes.Length + " codes)",
                wrong.ToString(), string.Empty);
            Check.Str("plural: the categories a language takes", string.Join(" ", UWPluralRules.CategoriesOf("en")) + "|"
                + string.Join(" ", UWPluralRules.CategoriesOf("fr")) + "|" + string.Join(" ", UWPluralRules.CategoriesOf("ru")) + "|"
                + string.Join(" ", UWPluralRules.CategoriesOf("cs")) + "|" + string.Join(" ", UWPluralRules.CategoriesOf("ja")),
                "one other|one many other|one few many other|one few other|other");
            Check.Str("plural: a region takes its language, pt-PT its own row, an unknown code the English", UWPluralRules.Category("ru-RU", 3) + "|"
                + UWPluralRules.Category("de_AT", 0) + "|" + UWPluralRules.Category("pt-BR", 0) + "|" + UWPluralRules.Category("pt_PT", 0) + "|"
                + UWPluralRules.Category("xx", 1) + "|" + UWPluralRules.Category(null, 2) + "|" + UWPluralRules.Category("PL", 5),
                "few|other|one|other|one|other|many");
            Check.Str("plural: a negative count as its absolute value", UWPluralRules.Category("ru", -21) + "|" + UWPluralRules.Category("en", -1),
                "one|one");
        }

        /// <summary>The numbers of a sample list "2~4, 22, 100".</summary>
        private static List<long> PluralNumbers(string list)
        {
            List<long> numbers = new List<long>();

            foreach (string part in list.Split(','))
            {
                string item = part.Trim();
                int tilde = item.IndexOf('~');

                if (tilde < 0)
                {
                    numbers.Add(long.Parse(item, System.Globalization.CultureInfo.InvariantCulture));

                    continue;
                }

                long from = long.Parse(item.Substring(0, tilde), System.Globalization.CultureInfo.InvariantCulture);
                long to = long.Parse(item.Substring(tilde + 1), System.Globalization.CultureInfo.InvariantCulture);

                for (long number = from; number <= to; number++)
                    numbers.Add(number);
            }

            return numbers;
        }
    }
}
