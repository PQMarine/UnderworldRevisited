using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The language switched while the game runs, its engine-free
    /// part. The game's strings switched between two made-up packs (a German one and one of another
    /// code), back to none and to the German again (UWGameData.UseGameText) are each time exactly the
    /// strings of a fresh load with that pack - every block, every string - with its grammar; the
    /// block lists stay the same objects (refilled in place); a pack that cannot be read leaves
    /// English. The port's own texts switched from one language file to another and back are those of
    /// the file alone. Made-up strings only.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckGameTextSwitch(DataImport data)
        {
            Check.Group("Language switched while the game runs (UWGameData.UseGameText, UWText)");

            if (data == null || data.GameData.DataPath == null)
            {
                Check.Fail("switch: data", "not loaded");

                return;
            }

            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-switch-" + Environment.ProcessId);

            try
            {
                Directory.CreateDirectory(folder);

                string german = Path.Combine(folder, "de.strings.tsv");
                string other = Path.Combine(folder, "xx.strings.tsv");

                // Made-up rows: a few the two packs share, a few only one of them has.
                File.WriteAllText(german, "# made-up\n4\t1\tm:Wumpel&Wumpels\n4\t3\tf:Zirbe&Zirben\n1\t2\tEin erfundener Satz.\n"
                    + "1\t149\tDu hast Stufe \n5\t97\tgrummelig\n", new UTF8Encoding(false));
                File.WriteAllText(other, "# made-up\n4\t1\ta_wumpel&wumpels\n4\t2\ta_gloop&gloops\n1\t3\tA made-up line.\n",
                    new UTF8Encoding(false));

                UWGameData english = new UWGameData(data.GameData.DataPath, null, UWGameProfiles.Uw1);
                UWGameData freshGerman = new UWGameData(data.GameData.DataPath, german, UWGameProfiles.Uw1);
                UWGameData freshOther = new UWGameData(data.GameData.DataPath, other, UWGameProfiles.Uw1);
                UWGameData switched = new UWGameData(data.GameData.DataPath, null, UWGameProfiles.Uw1);
                List<string> names = switched.Strings.Blocks[4].Strings;

                Check.Bool("switch: the made-up packs change something", SameStrings(english.Strings, freshGerman.Strings) == null
                    || SameStrings(english.Strings, freshOther.Strings) == null, false);

                SwitchTo(switched, german, freshGerman, "de", "to de");
                SwitchTo(switched, other, freshOther, "xx", "de to xx");
                SwitchTo(switched, null, english, "en", "xx to none");
                SwitchTo(switched, german, freshGerman, "de", "none to de again");
                SwitchTo(switched, german + ".missing", english, "en", "de to a pack that cannot be read");

                Check.Bool("switch: the block lists are the same objects, refilled", ReferenceEquals(names, switched.Strings.Blocks[4].Strings), true);

                // Through a DataImport: its grammar and a message line follow the switch.
                DataImport import = new DataImport(data.GameData.DataPath, null, null, UWGameProfiles.Uw1);
                string before = import.GameData.Texts.Items.IsLocked(0);

                import.GameData.UseGameText(german, out _);

                string germanLine = import.GameData.Texts.Items.IsLocked(0) + "|" + import.GameData.Texts.Grammar.Code;

                import.GameData.UseGameText(null, out _);

                Check.Str("switch: a message line follows the names and the grammar", germanLine + "|" + (import.GameData.Texts.Items.IsLocked(0) == before),
                    "The der Wumpel is locked.|de|True");
            }
            catch (Exception error)
            {
                Check.Fail("switch: the game's strings", error.GetType().Name + ": " + error.Message);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                }
            }

            CheckTextSwitch();
        }

        /// <summary>One switch, compared with the fresh load.</summary>
        private static void SwitchTo(UWGameData switched, string pack, UWGameData fresh, string grammar, string label)
        {
            bool read = switched.UseGameText(pack, out UWGameTextPack loaded);

            Check.Str("switch " + label + ": the strings are a fresh load's", SameStrings(switched.Strings, fresh.Strings) ?? "same", "same");
            Check.Str("switch " + label + ": the grammar and the pack", read + "|" + switched.Texts.Grammar.Code + "|" + (loaded != null) + "|"
                + (switched.GameText != null), "True|" + grammar + "|" + (fresh.GameText != null) + "|" + (fresh.GameText != null));
        }

        /// <summary>Null when both hold the same blocks with the same strings, else the first difference.</summary>
        private static string SameStrings(UWStrings a, UWStrings b)
        {
            if (a.Blocks.Count != b.Blocks.Count)
                return "block count " + a.Blocks.Count + " and " + b.Blocks.Count;

            foreach (KeyValuePair<int, UWStringBlock> pair in a.Blocks)
            {
                if (!b.Blocks.TryGetValue(pair.Key, out UWStringBlock other))
                    return "block " + pair.Key + " missing";

                List<string> stringsA = pair.Value.Strings;
                List<string> stringsB = other.Strings;

                if (stringsA.Count != stringsB.Count)
                    return "block " + pair.Key + ": " + stringsA.Count + " and " + stringsB.Count + " strings";

                for (int at = 0; at < stringsA.Count; at++)
                {
                    if (!string.Equals(stringsA[at], stringsB[at], StringComparison.Ordinal))
                        return pair.Key + ":" + at + " differs";
                }
            }

            return null;
        }

        /// <summary>The port's own texts: a file, another, the first again, English - each time what the
        /// file alone gives.</summary>
        private static void CheckTextSwitch()
        {
            UWTextLanguageFile first = UWTextLanguageFile.Parse("setup.done\tErledigt\nmsg.item.locked\t{0} ist zu.\n");
            UWTextLanguageFile second = UWTextLanguageFile.Parse("setup.done\tKlaar\nhud.menu.use\tBruuk\n");

            try
            {
                UWText.UseLanguage("de", first);
                UWText.UseLanguage("nds", second);
                UWText.UseLanguage("de", first);

                Check.Str("switch: our texts back to the first file", UWText.T("setup.done") + "|" + UWText.F("msg.item.locked", "x") + "|"
                    + UWText.T("hud.menu.use"), "Erledigt|x ist zu.|" + UWText.English("hud.menu.use"));

                int version = UWText.LanguageVersion;

                UWText.MarkGameTextChanged();

                Check.Int("switch: a change of the game's strings counts as a change of language", UWText.LanguageVersion - version, 1);
            }
            finally
            {
                UWText.UseEnglish();
            }

            Check.Str("switch: English again", UWText.T("setup.done") + "|" + UWText.T("hud.menu.use"),
                UWText.English("setup.done") + "|" + UWText.English("hud.menu.use"));
        }
    }
}
