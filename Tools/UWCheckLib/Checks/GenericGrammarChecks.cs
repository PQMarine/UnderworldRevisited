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
    /// The grammar of a language without a class of its own
    /// (UWGrammarGeneric) on the two made-up test languages of Tools/Fixtures/i18n - "xg", gendered
    /// with articles by select, the words after the noun agreeing with it, French plural categories;
    /// "xs", Slavic-like without articles, named cases and Russian categories one/few/many. Which
    /// grammar a code takes; names, the look's phrases, counts, words, the definite and possessive
    /// forms, the capital, the letters, the name check. With the data: the fixture packs laid over the
    /// player's strings and their port texts in force - looks, a stack, a creature, the anvil, a lock,
    /// worn equipment and a trap through the game's own entry points. Every word made up.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string FixtureFolder = "Tools/Fixtures/i18n";

        /// <summary>A fixture file of the made-up languages, or null without a source tree.</summary>
        private static string Fixture(string name)
        {
            string root = CheckContext.ProjectRoot;

            return root == null ? null : Path.Combine(root, FixtureFolder, name);
        }

        private const string Wumpo = "m:wumpo&wumpos";

        private const string Zirba = "f:zirba&zirbas";

        private const string Wumpel = "m:wumpel|acc=wumpel|loc=wumple&wumpli&few=wumpla&many=wumplov";

        private const string Zirbu = "f:zirba|acc=zirbu|loc=zirbe&zirby&few=zirby&many=zirb";

        private static void CheckGenericGrammar()
        {
            Check.Group("The generic grammar of a language without a class (UWGrammarGeneric, made-up xg and xs - translation wave 4)");

            Check.Str("generic: which grammar a code takes", UWGrammar.For("en").GetType().Name + "|" + UWGrammar.For("en-GB").GetType().Name + "|"
                + UWGrammar.For("de_AT").GetType().Name + "|" + UWGrammar.For("fr").GetType().Name + "|" + UWGrammar.For("zh-TW").Code + "|"
                + ReferenceEquals(UWGrammar.For("xg"), UWGrammar.For("XG")) + "|" + UWGrammar.For(" ").Code,
                "UWGrammarEnglish|UWGrammarEnglish|UWGrammarGerman|UWGrammarGeneric|zh-TW|True|en");

            string xgPath = Fixture("xg.tsv");
            string xsPath = Fixture("xs.tsv");

            if (xgPath == null || !File.Exists(xgPath) || !File.Exists(xsPath))
            {
                Check.Pass("generic: the fixtures", "skipped - no source tree");

                return;
            }

            UWTextLanguageFile xgFile = UWTextLanguageFile.Parse(File.ReadAllText(xgPath, Encoding.UTF8));
            UWTextLanguageFile xsFile = UWTextLanguageFile.Parse(File.ReadAllText(xsPath, Encoding.UTF8));

            Check.Str("generic: the fixtures' port texts read whole", xgFile.Texts.Count + " " + string.Join("; ", xgFile.Problems) + "|"
                + xsFile.Texts.Count + " " + string.Join("; ", xsFile.Problems), "20 |11 ");

            IUWGrammar xg = UWGrammar.For("xg");
            IUWGrammar xs = UWGrammar.For("xs");

            try
            {
                UWText.UseLanguage("xg", xgFile);

                Check.Str("xg: names with the article by gender, a plural, a definite name", xg.Name(Wumpo, false, true, UWGrammarCase.Nominative) + "|"
                    + xg.Name(Zirba, false, true, UWGrammarCase.Nominative) + "|" + xg.Name(Zirba, true, true, UWGrammarCase.Nominative) + "|"
                    + xg.Name("fd:Kopa da_Lumo", false, true, UWGrammarCase.Nominative) + "|" + xg.Name(Zirba, false, false, UWGrammarCase.Dative),
                    "ko wumpo|ka zirba|zirbas|la Kopa da Lumo|zirba");
                Check.Str("xg: the words after the noun, agreeing; a count's plural and category", xg.ItemPhrase(Zirba, 1, "{0,select,f{frotta}other{frotto}}", true, true)
                    + "|" + xg.ItemPhrase(Wumpo, 3, null, true, false) + "|" + xg.ItemPhrase(Wumpo, 1, null, true, false),
                    "ka zirba glima brakka frotta|3 wumpos brakkos|ko wumpo brakko");
                Check.Str("xg: the definite, the possessive, the capital, the label", xg.TheName(Zirba, UWGrammarCase.Accusative) + "|"
                    + xg.YourName(Wumpo, UWGrammarCase.Nominative) + "|" + xg.Sentence("la zirba es  klausa.") + "|" + xg.ItemLabel(Zirba, 1, true)
                    + "|" + xg.ItemLabel(Wumpo, 2, false) + "|" + xg.LiteralLabel("fd:Kopa da Lumo"),
                    "la zirba|tuo wumpo|La zirba es klausa.|Zirba brakka|2 wumpos|La Kopa da Lumo");
                Check.Str("xg: the creature with its attitude word agreeing, named; identify_inv", xg.CreatureLook("{0,select,f{grumma}other{grummo}}", "m:grumblo&grumblos", null)
                    + "|" + xg.CreatureLook("{0,select,f{grumma}other{grummo}}", "m:grumblo", "Bodo") + "|" + xg.IdentifyName(Wumpo, 1, true, false, true)
                    + "|" + xg.IdentifyName(Zirba, 4, false, false, true),
                    "Vu zei ko grumblo grummo.|Vu zei ko grumblo grummo nomo Bodo.|ko wumpo glimo|4 zirbas");
                Check.Str("xg: genders, cases, letters (the classic fonts' only), the name check",
                    xg.NamesHaveGender + "|" + xg.GenderOf(Zirba) + "|" + xg.CaseKey(UWGrammarCase.Dative) + "|" + xg.TypeableLetters + "|"
                    + xg.CheckName("wumpo") + "|" + xg.CheckName("n:glimo") + "|" + xg.CheckName("m:wumpo&few=wumpi") + "|" + (xg.CheckName(Wumpo) ?? "fine"),
                    "True|f|nom|äöü|no gender prefix (m:, f: as in m:name&names) - the name reads by the English rules|the gender n is none of the language's (mf)|"
                    + "the plural category few is none of fr's (one many other)|fine");
                Check.Str("xg: a name left English reads by the English rules", xg.Name("a_wumpel&wumpels", false, true, UWGrammarCase.Nominative) + "|"
                    + xg.ItemPhrase("a_wumpel&wumpels", 2, null, false, false), "a wumpel|2 wumpels");

                // THE SOUND TAGS (a French translator's elision): the rule's beginnings (a e i o
                // u h give v), a name's -v (the h aspiré) and +y (a tag only names give), the tag before
                // the gender in the select; the words after the noun leave the noun's start in front.
                Check.Str("xg: the sound tags elide the definite article, a name takes one away or adds one", xg.TheName("m:ulmo&ulmos", UWGrammarCase.Nominative)
                    + "|" + xg.TheName("f:Hirka", UWGrammarCase.Nominative) + "|" + xg.TheName("m-v:hakko", UWGrammarCase.Nominative) + "|"
                    + xg.ItemPhrase("fd:Ombra", 1, null, true, false) + "|" + xg.Name("pd:ulmi", true, true, UWGrammarCase.Nominative) + "|"
                    + xg.Name("m:ulmo", false, true, UWGrammarCase.Nominative) + "|" + string.Join(",", UWGrammarGeneric.TagsOf("ulmo glimo", UWNameFormat.Parse("m+y:ulmo"), "ulmo")),
                    "l'ulmo|l'Hirka|lo hakko|l'Ombra brakka|l'ulmi|ko ulmo|v,y");
                Check.Str("xg: the select tries the tags, then the gender", string.Join(",", new UWNamePhrase("ulmo", "m", "acc", 1, new[] { "v", "y" }).SelectKeys())
                    + "|" + string.Join(",", new UWNamePhrase("zirba", "f", null).SelectKeys()),
                    "m.v.acc,m.v,m.y.acc,m.y,v.acc,v,y.acc,y,m.acc,m|f");
                Check.Str("xg: \"named\" agrees with the kind", xg.CreatureLook("{0,select,f{grumma}other{grummo}}", "f:grumbla", "Bodo"),
                    "Vu zei ka grumbla grumma noma Bodo.");
                Check.Str("xg: the name check knows the tags", xg.CheckName("m+q-v:ulmo") + "|" + string.Join("; ", UWNameFormat.Parse("m+v-v:ulmo").Problems),
                    "the tag q is none of grammar.rule.tags (v y)|the tag v given twice in the prefix");
                Check.Str("generic: the header check reads the tags", string.Join("; ", UWGrammarGeneric.CheckHeader(id => id == UWGrammarGeneric.TagsRuleId
                    ? "v=a e; m=x; acc=y; few=z; v=b; 2=c; w" : null)),
                    "grammar.rule.tags: the tag m is a gender letter, case key or plural category - a select could not tell them apart; "
                    + "grammar.rule.tags: the tag acc is a gender letter, case key or plural category - a select could not tell them apart; "
                    + "grammar.rule.tags: the tag few is a gender letter, case key or plural category - a select could not tell them apart; "
                    + "grammar.rule.tags: the tag v given twice; grammar.rule.tags: the tag 2 is not letters a-z only; grammar.rule.tags: w is no tag=beginnings");

                UWText.UseLanguage("xs", xsFile);

                Check.Str("xs: counts by one, few, many (21 one, 11 many)", string.Join("|", new[] { 1, 2, 5, 11, 21, 22, 111 }
                    .Select(count => xs.ItemPhrase(Wumpel, count, null, false, false))), "wumpel|2 wumpla|5 wumplov|11 wumplov|21 wumpel|22 wumpla|111 wumplov");
                Check.Str("xs: no articles; the cases of the roles", xs.TheName(Zirbu, UWGrammarCase.Nominative) + "|" + xs.TheName(Zirbu, UWGrammarCase.Accusative)
                    + "|" + xs.TheName(Zirbu, UWGrammarCase.Dative) + "|" + xs.ItemPhrase(Zirbu, 1, null, false, false) + "|" + xs.CaseKey(UWGrammarCase.Dative)
                    + "|" + xs.TheName("n:glimo", UWGrammarCase.Accusative), "zirba|zirbu|zirbe|zirbu|loc|glimo");
                Check.Str("xs: the charges' frame by plural", xs.EnchantmentPart(null, 2) + "|" + xs.EnchantmentPart(null, 5) + "|" + xs.EnchantmentPart(null, 21),
                    " s 2 blikami| s 5 blikov| s 21 blikom");
                Check.Str("xs: the name check knows the cases and categories", (xs.CheckName(Wumpel) ?? "fine") + "|" + xs.CheckName("m:wumpel|abl=wumpla&two=wumpe"),
                    "fine|the case abl is none the language asks for (nom gen dat acc ins loc); the plural category two is none of ru's (one few many other)");
            }
            finally
            {
                UWText.UseEnglish();
            }

            Check.Str("generic: English and German stay as they are", UWGrammar.English.Name("a_wumpel&wumpels", false, true, UWGrammarCase.Nominative) + "|"
                + UWGrammar.German.Name("m:Wumpel&Wumpels", false, true, UWGrammarCase.Accusative) + "|" + xg.Name(Zirba, false, true, UWGrammarCase.Nominative),
                "a wumpel|einen Wumpel|zirba");
        }

        // ------------------------------------------------- With the data

        private void CheckGenericGrammarData(DataImport data)
        {
            Check.Group("The generic grammar on the data (the made-up xg and xs packs - translation wave 4)");

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Check.Fail("generic data: data", "not loaded");

                return;
            }

            string xgPath = Fixture("xg.strings.tsv");

            if (xgPath == null || !File.Exists(xgPath))
            {
                Check.Pass("generic data: the fixtures", "skipped - no source tree");

                return;
            }

            // The condition word of the three named things at quality 30 (block 5), made up per language.
            StringBuilder words = new StringBuilder();

            for (int id = 0; id < 3; id++)
            {
                if (!data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry))
                    continue;

                words.Append("5\t").Append(UWCombat.GetConditionStringIndex(entry.QualityType, 30, entry.QualityClass) + 1).Append("\t{WORD}\n");
            }

            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-generic-" + Environment.ProcessId);

            try
            {
                Directory.CreateDirectory(folder);

                string xgPack = Path.Combine(folder, "xg.strings.tsv");
                string xsPack = Path.Combine(folder, "xs.strings.tsv");

                File.WriteAllText(xgPack, File.ReadAllText(xgPath, Encoding.UTF8) + words.ToString().Replace("{WORD}", "{0,select,f{frotta}other{frotto}}"),
                    new UTF8Encoding(false));
                File.WriteAllText(xsPack, File.ReadAllText(Fixture("xs.strings.tsv"), Encoding.UTF8)
                    + words.ToString().Replace("{WORD}", "{0,select,f{rzava}n{rzavo}other{rzav}}"), new UTF8Encoding(false));

                // The fixtures as validate-tsv reads them: no error (their names, slots and frames fit).
                StringBuilder valid = new StringBuilder();

                foreach (string code in new[] { "xg", "xs" })
                {
                    UWTextLanguageFile texts = UWTextLanguageFile.Parse(File.ReadAllText(Fixture(code + ".tsv"), Encoding.UTF8));
                    UWGameTextPack fixture = UWGameTextPack.Parse(File.ReadAllText(Fixture(code + UWGameTextPack.FileSuffix), Encoding.UTF8));

                    UWText.UseLanguage(code, texts);

                    List<UWGameTextPack.Finding> findings = fixture.Validate(data.GameData.Strings, UWGame.Uw1, UWGrammar.For(code),
                        id => texts.Texts.TryGetValue(id, out string text) ? text : null, UWText.PluralCode);

                    valid.Append(code).Append(' ').Append(findings.Count(finding => finding.IsError)).Append(" errors ")
                        .Append(findings.Count).Append(" findings|");
                }

                UWText.UseEnglish();

                Check.Str("generic data: the fixtures validate (validate-tsv's reading)", valid.ToString(), "xg 0 errors 0 findings|xs 0 errors 0 findings|");

                DataImport xg = new DataImport(data.GameData.DataPath, null, xgPack, UWGameProfiles.Uw1);
                DataImport xs = new DataImport(data.GameData.DataPath, null, xsPack, UWGameProfiles.Uw1);

                Check.Str("generic data: the packs' codes choose the generic grammar", xg.GameData.Texts.Grammar.Code + "|" + xs.GameData.Texts.Grammar.Code + "|"
                    + xg.GameData.Texts.Grammar.GetType().Name, "xg|xs|UWGrammarGeneric");

                UWText.LoadLanguage("xg", Fixture("xg.tsv"));

                Check.Str("generic data xg: the look of one and of a stack, the condition word agreeing",
                    xg.Session.ItemDescriptions.DescribeItem(new UWObject(1) { Quality = 30 }, 0, UWLoreCheck.ResultUnknown) + "|"
                    + xg.Session.ItemDescriptions.DescribeItem(new UWObject(0) { Quality = 30, HasQuantity = true, Quantity = 3 }, 0, UWLoreCheck.ResultUnknown),
                    "Vu zei ka zirba frotta.|Vu zei 3 wumpos frotto.");
                Check.Str("generic data xg: the creature, the lock, the anvil's fragment, worn equipment",
                    xg.Session.ItemDescriptions.DescribeCreature(new UWNpc(0x41) { WhoAmI = 0, Attitude = 0 }, xg.GameData.Texts.RawObjectName(0x41)) + "|"
                    + xg.GameData.Texts.Items.IsLocked(1) + "|" + xg.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Partially, 0) + "|"
                    + xg.Session.EquipmentWear.Message(1, false),
                    "Vu zei ko grumblo grummo.|La zirba es klausa.|Tu fikkasti lo wumpo a medi.|Tua zirba es rumpa.");

                UWText.LoadLanguage("xs", Fixture("xs.tsv"));

                Check.Str("generic data xs: the look in the accusative, stacks by category, the word agreeing",
                    xs.Session.ItemDescriptions.DescribeItem(new UWObject(1) { Quality = 30 }, 0, UWLoreCheck.ResultUnknown) + "|"
                    + xs.Session.ItemDescriptions.DescribeItem(new UWObject(0) { Quality = 30, HasQuantity = true, Quantity = 5 }, 0, UWLoreCheck.ResultUnknown) + "|"
                    + xs.Session.ItemDescriptions.DescribeItem(new UWObject(2) { Quality = 30, HasQuantity = true, Quantity = 3 }, 0, UWLoreCheck.ResultUnknown),
                    "Vizish rzava zirbu.|Vizish 5 rzav wumplov.|Vizish 3 rzavo glima.");
                Check.Str("generic data xs: the trap on a thing (the place's case), worn equipment by gender",
                    xs.Session.TrapDisarming.DisarmedMessage(0x180, 0) + "|" + xs.Session.EquipmentWear.Message(2, false) + "|" + xs.Session.EquipmentWear.Message(1, false),
                    "Snapka na wumple zatknuta.|Glimo pognuto.|Zirba pognuta.");
            }
            catch (Exception error)
            {
                Check.Fail("generic data: the made-up packs", error.GetType().Name + ": " + error.Message);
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

            Check.Str("generic data: English data stays English", data.GameData.Texts.Items.IsLocked(1), "The " + data.GameData.Texts.ObjectName(1) + " is locked.");
        }
    }
}
