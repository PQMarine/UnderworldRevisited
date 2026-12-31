using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE FRAMES' FORMAT (UWMessageFormat) - slots in game
    /// fragments, select by a name's gender and case, plural by CLDR category with # and =N, one level
    /// of nesting, quoting, the safety of names and typed text (put in as they stand, braces and all),
    /// a fragment that names itself; the reader against string.Format on every text of the English
    /// table and of the repository's language files (the same result: the English stays byte-exact);
    /// Check's findings; the placeholders of a text with select; a language file's frame that leaves
    /// an argument to its fragments (only frames of UWTextFragments may); the name format generalised
    /// (UWNameFormat: named case and per-category plural forms, the
    /// fallbacks) and German asking it for a named case. Every word made up. With the data: a
    /// made-up de pack whose anvil fragment holds the name, gendered frames through the game's entry
    /// points, and that the player's English STRINGS.PAK holds no brace at all.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckMessageFormat()
        {
            Check.Group("Frames with slots, select and plural (UWMessageFormat - translation wave 4)");

            CheckFormatAgainstStringFormat();

            UWNamePhrase wumpel = new UWNamePhrase("den Wumpel", "m", "acc");
            UWNamePhrase zirbe = new UWNamePhrase("die Zirbe", "f", "acc");
            UWNamePhrase english = new UWNamePhrase("wumpel", null, "acc");

            Check.Str("slots: a fragment names the frame's argument", UWMessageFormat.Format("{0}.", new object[] { new UWTextFragment("Halb geflickt hast du {1}"), wumpel }, "de"),
                "Halb geflickt hast du den Wumpel.");
            Check.Str("slots: a fragment without a slot is its text, the frame as string.Format", UWMessageFormat.Format("{0}{1}.",
                new object[] { new UWTextFragment("You mended the "), "wumpel" }, "en"), "You mended the wumpel.");
            Check.Str("select: gender.case, then gender, then other", UWMessageFormat.Format("{0,select,m.acc{A}m{B}other{C}}|{1,select,m.acc{A}f{B}other{C}}|{2,select,m{B}other{C}}",
                new object[] { wumpel, zirbe, english }, "de"), "A|B|C");
            Check.Str("select: a plain argument by its text", UWMessageFormat.Format("{0,select,ja{yes}other{no}}/{1,select,ja{yes}other{no}}", new object[] { "ja", "nein" }, "de"),
                "yes/no");
            Check.Str("plural: Russian-style categories with #", Plurals("ru", "{0,plural,one{# glump}few{# glumpa}many{# glumpov}other{# glumpa}}", 1, 2, 5, 11, 21, 22, 25, 111),
                "1 glump|2 glumpa|5 glumpov|11 glumpov|21 glump|22 glumpa|25 glumpov|111 glumpov");
            Check.Str("plural: French 0 and 1 are one; =N first; ja only other", Plurals("fr", "{0,plural,=1{un seul}one{# glop}other{# glops}}", 0, 1, 2) + "|"
                + Plurals("ja", "{0,plural,one{x}other{#z}}", 1, 3), "0 glop|un seul|2 glops|1z|3z");
            Check.Str("plural: a name's count, a number in a text, no number takes other", UWMessageFormat.Format("{0,plural,one{one}other{other}}/{1,plural,one{one}other{#}}/{2,plural,one{one}other{x}}",
                new object[] { new UWNamePhrase("glumps", "p", null, 1), " 1", new UWNamePhrase("glumps", "m", null, -1) }, "en"), "one/one/x");
            Check.Str("nesting: a select inside a plural, # of the plural inside it", UWMessageFormat.Format("{1,plural,one{{0,select,f{eine #}other{ein #}}}other{{0,select,f{# Stueck f}other{# Stueck}}}}",
                new object[] { zirbe, 1 }, "de") + "|" + UWMessageFormat.Format("{1,plural,one{{0,select,f{eine #}other{ein #}}}other{{0,select,f{# Stueck f}other{# Stueck}}}}",
                new object[] { wumpel, 4 }, "de"), "eine 1|4 Stueck");
            Check.Str("quoting: '{' '}' '#' are characters; {{ }} at the top as string.Format", UWMessageFormat.Format("'{'{0}'}' {{x}} {1,plural,other{'#'#}}",
                new object[] { "a", 3 }, "en"), "{a} {x} #3");

            string typed = "{0}{1,select,m{boom}other{x}}#'{'";

            Check.Str("safety: a typed text or a name is put in as it stands, braces and all", UWMessageFormat.Format("{0,select,other{<{0}>}} {1}",
                new object[] { new UWNamePhrase(typed, "m"), typed }, "de"), "<" + typed + "> " + typed);
            Check.Str("safety: a fragment naming itself stops after two levels", UWMessageFormat.Format("{0}", new object[] { new UWTextFragment("a{0}") }, "en"),
                "aaa{0}");

            Check.Str("check: a good text has nothing", string.Join("; ", UWMessageFormat.Check("{0,select,m{a {1}}other{b}} {2,plural,one{#}other{#}}", 3, "de")), string.Empty);
            Check.Str("check: no other, an argument too far, a bad key, nesting too deep, a category the language lacks",
                string.Join("; ", UWMessageFormat.Check("{0,select,m{a}}", 2)) + " | " + string.Join("; ", UWMessageFormat.Check("{3}", 2)) + " | "
                + string.Join("; ", UWMessageFormat.Check("{0,plural,lots{a}other{b}}")) + " | "
                + string.Join("; ", UWMessageFormat.Check("{0,select,a{{1,select,b{{2,select,c{x}other{y}}}other{z}}}other{w}}")) + " | "
                + string.Join("; ", UWMessageFormat.Check("{0,plural,few{a}other{b}}", -1, "de")),
                "error: a select without its other{...} at 0 | error: {3} names an argument the frame does not have (it has 2) | "
                + "error: plural key lots is no CLDR category (zero, one, two, few, many, other) at 10 | "
                + "error: select or plural nested more than one level deep at 24 | warning: plural key few: the language de never takes it (it has one, other)");
            Check.Str("check: braces that do not pair", string.Join("; ", UWMessageFormat.Check("{0,select,m{a}other{b}")) + " | "
                + string.Join("; ", UWMessageFormat.Check("a } b")) + " | " + string.Join("; ", UWMessageFormat.Check("{x}")),
                "error: a select not closed at 0 | error: a } that closes nothing at 2 | error: a { not followed by an argument number at 0");
            Check.Str("placeholders: a text with select counts its branches", UWText.PlaceholderSet("{1,select,m{a {0}}other{{0}}}") + "|"
                + UWText.PlaceholderCount("{2,plural,one{#}other{{0}}}"), "0,1|3");

            UWTextLanguageFile file = UWTextLanguageFile.Parse("msg.repair.result\t{0}.\nmsg.item.locked\tzu.\nmsg.item.empty\t{0,select,m{a}}\n"
                + "msg.level_up\t{0}{1,plural,one{# Stufe}other{# Stufen}}\n");

            Check.Str("language file: a frame with fragments may leave an argument out, another may not; select must read",
                string.Join(",", file.Texts.Keys.OrderBy(key => key, StringComparer.Ordinal)) + " | " + string.Join(" / ", file.Problems),
                "msg.level_up,msg.repair.result | line 2: msg.item.locked has other placeholders than the English / "
                + "line 3: msg.item.empty a select without its other{...} at 0");
            Check.Str("language file: what a frame leaves to its fragments", UWTextLanguageFile.LeftOut("msg.repair.result", "{0}.") + "|"
                + UWTextLanguageFile.LeftOut("msg.repair.result", "{1}{0}.") + "|" + UWTextLanguageFile.LeftOut("msg.repair.estimate", "{0}{1}{2}{4}"), "1||3");

            StringBuilder uses = new StringBuilder();

            foreach (UWTextFragments.Use use in UWTextFragments.Uses)
            {
                string englishFrame = UWText.English(use.Frame);

                if (englishFrame == null || use.Argument >= UWText.PlaceholderCount(englishFrame) || use.First > use.Last)
                    uses.Append(use.Frame).Append(' ').Append(use.Block).Append(':').Append(use.First).Append("; ");
            }

            Check.Str("fragments: every use names a frame of the table and an argument it has (" + UWTextFragments.Uses.Length + " uses)", uses.ToString(), string.Empty);

            // The uses themselves, pinned (built from the games' text variants).
            StringBuilder all = new StringBuilder();

            foreach (UWTextFragments.Use use in UWTextFragments.Uses)
                all.Append(use.Game).Append(' ').Append(use.Block).Append(':').Append(use.First).Append('-').Append(use.Last).Append(' ')
                    .Append(use.Frame).Append(" #").Append(use.Argument).Append(" [").Append(use.Arguments).Append("]; ");

            Check.Str("fragments: the uses of both games", all.ToString(),
                "Uw1 1:29-29 msg.shrine.advanced_greatly #0 [{0} this piece, {1} the skill]; "
                + "Uw1 1:30-30 msg.shrine.advanced #0 [{0} this piece, {1} the skills]; "
                + "Uw1 1:141-142 msg.repair.result #0 [{0} this piece, {1} the thing (accusative)]; "
                + "Uw1 1:144-146 msg.repair.result #0 [{0} this piece, {1} the thing (accusative)]; "
                + "Uw1 1:148-148 msg.level_up #0 [{0} this piece, {1} the level (a blank before one digit)]; "
                + "Uw1 1:173-177 msg.item.taste #1 [{0} the food (nominative), {1} this piece]; "
                + "Uw1 1:217-217 msg.repair.estimate #0 [{0} 1:217, {1} the difficulty word 1:220-224, {2} 1:218, {3} the thing (accusative), {4} 1:219]; "
                + "Uw1 1:218-218 msg.repair.estimate #2 [{0} 1:217, {1} the difficulty word 1:220-224, {2} 1:218, {3} the thing (accusative), {4} 1:219]; "
                + "Uw1 1:219-219 msg.repair.estimate #4 [{0} 1:217, {1} the difficulty word 1:220-224, {2} 1:218, {3} the thing (accusative), {4} 1:219]; "
                + "Uw1 1:220-224 msg.repair.estimate #1 [{0} 1:217, {1} the difficulty word 1:220-224, {2} 1:218, {3} the thing (accusative), {4} 1:219]; "
                + "Uw1 1:226-228 msg.item.angered #1 [{0} the creature with its indefinite article (nominative), {1} this piece]; "
                + "Uw2 1:155-156 msg.repair.result #0 [{0} this piece, {1} the thing (accusative)]; "
                + "Uw2 1:158-160 msg.repair.result #0 [{0} this piece, {1} the thing (accusative)]; "
                + "Uw2 1:162-162 msg.level_up #0 [{0} this piece, {1} the level (a blank before one digit)]; "
                + "Uw2 1:188-192 msg.item.taste #1 [{0} the food (nominative), {1} this piece]; "
                + "Uw2 1:232-232 msg.repair.estimate #0 [{0} 1:232, {1} the difficulty word 1:235-239, {2} 1:233, {3} the thing (accusative), {4} 1:234]; "
                + "Uw2 1:233-233 msg.repair.estimate #2 [{0} 1:232, {1} the difficulty word 1:235-239, {2} 1:233, {3} the thing (accusative), {4} 1:234]; "
                + "Uw2 1:234-234 msg.repair.estimate #4 [{0} 1:232, {1} the difficulty word 1:235-239, {2} 1:233, {3} the thing (accusative), {4} 1:234]; "
                + "Uw2 1:235-239 msg.repair.estimate #1 [{0} 1:232, {1} the difficulty word 1:235-239, {2} 1:233, {3} the thing (accusative), {4} 1:234]; "
                + "Uw2 1:241-243 msg.item.angered #1 [{0} the creature with its indefinite article (nominative), {1} this piece]; ");

            CheckNameFormat();
        }

        /// <summary>The reader and string.Format give the same text for every text of the English table
        /// and of the repository's language files, with every argument filled.</summary>
        private static void CheckFormatAgainstStringFormat()
        {
            List<string> texts = new List<string>();

            foreach (string id in UWText.TextIds)
                texts.Add(UWText.English(id));

            string root = CheckContext.ProjectRoot;
            string folder = root != null ? Path.Combine(root, "Languages") : null;

            if (folder != null && Directory.Exists(folder))
            {
                foreach (string path in Directory.GetFiles(folder, "*.tsv").Where(file => !file.EndsWith(UWGameTextPack.FileSuffix, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(file => file, StringComparer.Ordinal))
                {
                    UWTextLanguageFile languageFile = UWTextLanguageFile.Parse(File.ReadAllText(path, Encoding.UTF8));

                    foreach (string id in UWText.TextIds)
                    {
                        if (languageFile.Texts.TryGetValue(id, out string text) && !UWMessageFormat.IsExtended(text))
                            texts.Add(text);
                    }
                }
            }

            int differing = 0;
            string first = string.Empty;

            foreach (string text in texts)
            {
                int count = UWText.PlaceholderCount(text);
                object[] args = new object[count];

                for (int at = 0; at < count; at++)
                    args[at] = "a" + at + (at % 2 == 0 ? "{" : "}");

                string wanted;
                string got;

                try
                {
                    wanted = string.Format(text, args);
                }
                catch (FormatException)
                {
                    wanted = "(FormatException)";
                }

                try
                {
                    got = UWMessageFormat.Render(text, args, "en");
                }
                catch (FormatException)
                {
                    got = "(FormatException)";
                }

                if (got != wanted)
                {
                    if (differing == 0)
                        first = text + " -> " + got + " not " + wanted;

                    differing++;
                }
            }

            Check.Str("the reader as string.Format on every text of the table and the language files (" + texts.Count + " texts)",
                differing == 0 ? string.Empty : differing + " differ, first: " + first, string.Empty);
        }

        private static string Plurals(string code, string pattern, params int[] counts)
        {
            return string.Join("|", counts.Select(count => UWMessageFormat.Format(pattern, new object[] { count }, code)));
        }

        // ------------------------------------------------- The name format generalised

        private static void CheckNameFormat()
        {
            UWNameFormat weak = UWNameFormat.Parse("m:Murkel|Murkeln&Murkeln");
            UWNameFormat rich = UWNameFormat.Parse("m:Wumpel|gen=Wumpla|ins=Wumplem|Wumpl&Wumple&few=Wumple&many=Wumpli&dat=Wumplen");

            Check.Str("name format: wave 2's forms read as before", weak.Gender + "|" + weak.Article + "|" + weak.Singular + "|" + weak.Oblique + "|" + weak.Plural
                + "|" + UWNameFormat.Parse("md:Oberwumpel der_Tiefe").Singular + "|" + UWNameFormat.Parse("fo:Schmiere").Article + "|" + UWNameFormat.Parse("p:Klunker").IsPluralOnly
                + "|" + (UWNameFormat.Parse("a_wumpel&wumpels") == null) + "|" + (UWNameFormat.Parse("x:Wumpel") == null) + "|" + (UWNameFormat.Parse("c:Wump", "mfnp") == null),
                "m|i|Murkel|Murkeln|Murkeln|Oberwumpel der Tiefe|o|True|True|True|True");
            Check.Str("name format: named cases, the oblique for the rest, the singular in the nominative", rich.SingularIn("gen") + "|" + rich.SingularIn("ins") + "|"
                + rich.SingularIn("dat") + "|" + rich.SingularIn("nom") + "|" + rich.SingularIn(null), "Wumpla|Wumplem|Wumpl|Wumpel|Wumpel");
            Check.Str("name format: a count's category, one the singular, the plain plural for the rest", rich.PluralFor("one") + "|" + rich.PluralFor("few") + "|"
                + rich.PluralFor("many") + "|" + rich.PluralFor("other") + "|" + UWNameFormat.Parse("p:Klunker&one=Klunkerl").PluralFor("one") + "|"
                + UWNameFormat.Parse("p:Klunker").PluralFor("one") + "|" + UWNameFormat.Parse("n:Ding").PluralFor("many"), "Wumpel|Wumple|Wumpli|Wumple|Klunkerl|Klunker|Ding");
            Check.Str("name format: an uncounted plural in a case", rich.PluralIn("dat") + "|" + rich.PluralIn("acc"), "Wumplen|Wumple");
            Check.Str("name format: x=y with no known key is text; odd segments are reported", UWNameFormat.Parse("n:Ding|a=b").Oblique + "|"
                + string.Join(", ", UWNameFormat.Parse("n:Ding|Dinge|Dingen&&gen=").Problems),
                "a=b|a second form without a case key after |: Dingen, an empty plural after &, an empty form for gen after &");
            Check.Str("name format: checked for a language", rich.Check("mf", new[] { "nom", "gen", "ins", "dat" }, "ru") + "|"
                + UWNameFormat.Parse("c:Wump&many=Wumpe").Check("mfn", new[] { "nom", "acc" }, "de"),
                "|the gender c is none of the language's (mfn); the plural category many is none of de's (one other)");
            Check.Str("German: a named case form first, the oblique for the rest", UWGrammar.German.TheName("m:Wumpel|dat=Wumpele", UWGrammarCase.Dative) + "|"
                + UWGrammar.German.TheName("m:Wumpel|dat=Wumpele", UWGrammarCase.Accusative) + "|" + UWGrammar.German.TheName("m:Murkel|Murkeln|dat=Murkle", UWGrammarCase.Accusative)
                + "|" + UWGrammar.German.TheName("p:Klunker&dat=Klunkern", UWGrammarCase.Dative) + "|" + UWGrammar.German.GenderOf("fd:Zirbe") + "|"
                + (UWGrammar.German.GenderOf("a_wumpel") ?? "null") + "|" + (UWGrammar.English.GenderOf("m:Wumpel") ?? "null"),
                "dem Wumpele|den Wumpel|den Murkeln|den Klunkern|f|null|null");
            Check.Str("German: the name check knows the named forms", (UWGrammar.German.CheckName("m:Wumpel|dat=Wumpele&Wumpels") ?? "fine") + "|"
                + UWGrammar.German.CheckName("m:Wumpel|ins=Wumplem&few=Wumple"),
                "fine|the case ins is none the language asks for (nom acc dat); the plural category few is none of de's (one other)");
        }

        // ------------------------------------------------- With the data

        private static void CheckMessageFormatData(DataImport data)
        {
            Check.Group("Frames with slots and select on the data (a made-up de pack - translation wave 4)");

            if (data == null || data.GameData.Strings == null)
            {
                Check.Fail("format data: data", "not loaded");

                return;
            }

            int braces = 0;

            foreach (KeyValuePair<int, UWStringBlock> pair in data.GameData.Strings.Blocks)
            {
                foreach (string text in pair.Value.Strings)
                {
                    if (text != null && (text.IndexOf('{') >= 0 || text.IndexOf('}') >= 0))
                        braces++;
                }
            }

            Check.Int("format data: the player's English STRINGS.PAK holds no brace (its fragments take string.Format's way)", braces, 0);

            // validate-tsv's view of slots (UWGameTextPack.Validate): a piece of a frame read as the frame,
            // a word of block 5 with {0} the name, a brace elsewhere shown as written, a frame that leaves
            // an argument its pieces do not name.
            UWGameTextPack bad = UWGameTextPack.Parse("1\t145\tHalb {2} da\n1\t146\tGanz {1,plural,few{x}other{y}}\n5\t97\t{0,select,f{a}}\n1\t2\tmit {Klammer}\n"
                + "1\t141\tKaputt {1}\n1\t142\tVerbeult\n");
            Func<string, string> frame = id => id == "msg.repair.result" ? "{0}." : null;

            Check.Str("format data: validate-tsv reads the slots", string.Join(" / ", bad.Validate(data.GameData.Strings, UWGame.Uw1, UWGrammar.German, frame, "de")
                .Select(finding => finding.ToString())),
                "error line 0 (1:144): the frame msg.repair.result leaves {1} to its pieces ({0} this piece, {1} the thing (accusative)), this one does not name it (the pack leaves it English) / "
                + "error line 1 (1:145): the frame msg.repair.result leaves {1} to its pieces ({0} this piece, {1} the thing (accusative)), this one does not name it / "
                + "error line 1 (1:145): slots of a piece of the frame msg.repair.result ({0} this piece, {1} the thing (accusative)): {2} names an argument the frame does not have (it has 2) / "
                + "warning line 2 (1:146): slots of a piece of the frame msg.repair.result ({0} this piece, {1} the thing (accusative)): plural key few: the language de never takes it (it has one, other) / "
                + "error line 3 (5:97): slots of a word beside a name ({0} the name): a select without its other{...} at 0 / "
                + "warning line 4 (1:2): a brace in a string that is no piece of a frame: the game shows it as written / "
                + "error line 6 (1:142): the frame msg.repair.result leaves {1} to its pieces ({0} this piece, {1} the thing (accusative)), this one does not name it / "
                + "warning line 6 (1:142): the English ends with a blank, the text does not");

            const int Wumpel = 0x00;
            const int Zirbe = 0x01;
            const int Kind = 0x41;
            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-format-" + Environment.ProcessId);
            StringBuilder pack = new StringBuilder("# made-up names and lines, nothing of the game\n");

            pack.Append("4\t").Append(Wumpel + 1).Append("\tm:Wumpel&Wumpels\n");
            pack.Append("4\t").Append(Zirbe + 1).Append("\tf:Zirbe&Zirben\n");
            pack.Append("4\t").Append(Kind + 1).Append("\tm:Grummler&Grummler\n");
            pack.Append("1\t145\tHalb geflickt hast du {1}\n");
            pack.Append("1\t146\tGanz {1,select,f{geflickt ist sie}other{geflickt ist er}}: {1}\n");
            pack.Append("1\t").Append(UWItemMessages.FirstTasteMessage + 4).Append("\t{0} {0,select,f{war}other{war}} lecker\n");
            pack.Append("1\t").Append(UWCritterRules.TheftMessageBase).Append("\t{0,select,m{Er}other{Es}} grollt.\n");
            pack.Append("1\t148\tStufe {1} da\n");

            const string FramesText = "msg.repair.result\t{0}.\nmsg.item.taste\t{1}!\nmsg.item.angered\t{1}\nmsg.level_up\t{0}, {1,plural,one{# Ding}other{# Dinge}}\n"
                + "msg.wear.damaged\t{0} {0,select,f{ist verbeult (sie)}other{ist verbeult}}.\n";

            try
            {
                Directory.CreateDirectory(folder);

                string germanPath = Path.Combine(folder, "de.strings.tsv");

                File.WriteAllText(germanPath, pack.ToString(), new UTF8Encoding(false));

                DataImport german = new DataImport(data.GameData.DataPath, null, germanPath, UWGameProfiles.Uw1);
                UWTextLanguageFile frames = UWTextLanguageFile.Parse(FramesText);

                Check.Str("format data: the made-up frames read", frames.Texts.Count + "|" + string.Join("; ", frames.Problems), "5|");

                UWText.UseLanguage("de", frames);

                Check.Str("format data: the anvil's name inside the fragment, select on its gender", german.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Partially, Wumpel) + "|"
                    + german.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Fully, Zirbe) + "|" + german.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Fully, Wumpel),
                    "Halb geflickt hast du den Wumpel.|Ganz geflickt ist sie: die Zirbe.|Ganz geflickt ist er: den Wumpel.");
                Check.Str("format data: the taste and the theft with the name in the fragment", german.GameData.Texts.Items.Taste(Zirbe, 4) + "|"
                    + german.GameData.Texts.Items.Angered(Kind, 0), "Die Zirbe war lecker!|Er grollt.");
                Check.Str("format data: the level-up's number through plural, a gendered frame", german.GameData.Texts.LevelUp(1) + "|"
                    + german.GameData.Texts.LevelUp(12) + "|" + german.Session.EquipmentWear.Message(Zirbe, false) + "|" + german.Session.EquipmentWear.Message(Wumpel, false),
                    "Stufe 1 da, 1 Ding|Stufe 12 da, 12 Dinge|Deine Zirbe ist verbeult (sie).|Dein Wumpel ist verbeult.");

                UWText.UseEnglish();

                // The English frame "{0}{1}." writes the name after the fragment as well: a fragment with
                // slots wants its own language's frame (validate-tsv says which frame leaves what out).
                Check.Str("format data: English frames over the made-up fragments fill the slots too", german.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Partially, Wumpel),
                    "Halb geflickt hast du den Wumpelden Wumpel.");
            }
            catch (Exception error)
            {
                Check.Fail("format data: a made-up pack", error.GetType().Name + ": " + error.Message);
            }
            finally
            {
                UWText.UseEnglish();

                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
