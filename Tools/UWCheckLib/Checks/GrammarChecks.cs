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
    /// The German grammar (UWGrammarGerman) on made-up names - every
    /// string here is invented, nothing of the game: the three genders, a plural-only name, the
    /// definite and the missing article, a weak masculine's oblique form, the nominative, accusative
    /// and dative, counts and plurals, condition words, "magisch" and "verflucht" inflected, a word
    /// ending in e, the creature with its attitude and a name that follows or replaces its Kind, the
    /// owner, the enchantment and its charges, identify_inv's name, and a name left in the English
    /// format read by the English rules; the name format's check (validate-tsv's warning) and the
    /// grammar a language code takes. The frames come from a made-up de.tsv put in force for the
    /// group. With the data: a made-up de.strings.tsv over the player's strings - the grammar chosen by
    /// the file's code, and the look, the stack, the owner, the creature, the Bones, the wall,
    /// identify_inv and the partner's name through the game's own entry points.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The frames of the made-up German port texts (Languages/de.tsv's grammar ids).</summary>
        private const string GermanFrames =
            "grammar.look.you_see\tDu siehst {0}.\n"
            + "grammar.look.named\t{0} namens {1}\n"
            + "grammar.look.owner\t, Eigentum{0}\n"
            + "grammar.look.of\t (Zauber: {0})\n"
            + "grammar.look.charges.none\t ohne volle Ladungen\n"
            + "grammar.look.charges.one\t mit 1 voller Ladung\n"
            + "grammar.look.charges.many\t mit {0} vollen Ladungen\n"
            + "grammar.word.magical\tmagisch\n"
            + "grammar.word.cursed\tverflucht\n"
            + "grammar.bones.adventurer\teinem Abenteurer\n";

        private const string Ae = "ä";

        private const string Ue = "ü";

        private static void CheckGrammar()
        {
            Check.Group("German grammar (UWGrammarGerman, made-up names - translation wave 2)");

            UWTextLanguageFile frames = UWTextLanguageFile.Parse(GermanFrames);

            Check.Int("frames: the made-up de.tsv reads whole", frames.Texts.Count + frames.Problems.Count * 100, 10);

            try
            {
                UWText.UseLanguage("de", frames);

                CheckGrammarChoice();
                CheckGrammarNames();
                CheckGrammarLook();
                CheckGrammarCreatures();
                CheckGrammarIdentify();
            }
            finally
            {
                UWText.UseEnglish();
            }
        }

        private static void CheckGrammarChoice()
        {
            Check.Str("choice: de is German", UWGrammar.For("de").Code, "de");
            Check.Str("choice: a region of it too", UWGrammar.For("DE-at").Code + UWGrammar.For("de_CH").Code, "dede");
            // A code without a class of its own takes the generic grammar under
            // its own code (UWGrammarGeneric); en and nothing stay English.
            Check.Str("choice: deu and xx are generic, en and nothing English", UWGrammar.For("deu").Code + "|" + UWGrammar.For("en").Code + "|"
                + UWGrammar.For("xx").Code + "|" + UWGrammar.For(null).Code, "deu|en|xx|en");
            Check.Str("choice: the code of a pack's file", UWGrammar.CodeOfPackFile("Languages/de.strings.tsv") + "|"
                + UWGrammar.CodeOfPackFile("de.tsv"), "de|");
            Check.Str("letters: German types the umlauts and the sharp s", Codes(UWGrammar.German.TypeableLetters), "E4 F6 FC C4 D6 DC DF");
            Check.Str("letters: English none", UWGrammar.English.TypeableLetters, string.Empty);

            IUWGrammar german = UWGrammar.German;

            Check.Str("format: a name with gender and plural is fine", german.CheckName("m:Wumpel&Wumpels") ?? "fine", "fine");
            Check.Bool("format: without a prefix it warns", german.CheckName("Wumpel") != null && german.CheckName("x:Wumpel") != null, true);
            Check.Bool("format: an empty name or plural warns", german.CheckName("m:") != null && german.CheckName("m:Wumpel&") != null, true);
            Check.Bool("format: English has no format to check", UWGrammar.English.CheckName("Wumpel") == null, true);

            // THE CAPITALS (GitHub issue 44): the language's pairs after the upper case - Greek drops the tonos
            // and keeps the dialytika; the invariant upper case, never the system's culture.
            Dictionary<char, char> greek = UWText.ParseAllCaps("ΆΑ ΈΕ ΉΗ ΊΙ ΌΟ ΎΥ ΏΩ ΐΪ ΰΫ");
            Check.Str("all caps: Greek drops the tonos (the translator's examples)", string.Join("|",
                new[] { "Μαχητής", "Άοπλη μάχη", "Σπαθί" }
                    .Select(text => UWText.ApplyAllCaps(text.ToUpperInvariant(), greek))),
                "ΜΑΧΗΤΗΣ|ΑΟΠΛΗ ΜΑΧΗ|ΣΠΑΘΙ");
            Check.Str("all caps: iota with dialytika and tonos keeps the dialytika", UWText.ApplyAllCaps("Μαΐου".ToUpperInvariant(), greek),
                "ΜΑΪΟΥ");
            Check.Int("all caps: none, a lone character and a longer word are no pairs", UWText.ParseAllCaps("none Ά ΆΑΑ").Count, 0);
            Check.Str("all caps: without a rule the upper case alone", UWText.ApplyAllCaps("Äpfel".ToUpperInvariant(), UWText.ParseAllCaps("none")), "ÄPFEL");
            Check.Str("all caps: English as before", UWText.AllCaps("Fighter"), "FIGHTER");
        }

        private static void CheckGrammarNames()
        {
            IUWGrammar german = UWGrammar.German;

            Check.Str("name: bare, plural, with article", german.Name("m:Wumpel&Wumpels", false, false, UWGrammarCase.Nominative) + "|"
                + german.Name("m:Wumpel&Wumpels", true, false, UWGrammarCase.Nominative) + "|"
                + german.Name("m:Wumpel&Wumpels", false, true, UWGrammarCase.Nominative), "Wumpel|Wumpels|ein Wumpel");
            Check.Str("name: the articles by gender, accusative", german.Name("m:Wumpel", false, true, UWGrammarCase.Accusative) + "|"
                + german.Name("f:Zirbe", false, true, UWGrammarCase.Accusative) + "|"
                + german.Name("n:Glimmding", false, true, UWGrammarCase.Accusative), "einen Wumpel|eine Zirbe|ein Glimmding");
            Check.Str("name: dative", german.Name("m:Wumpel", false, true, UWGrammarCase.Dative) + "|"
                + german.Name("f:Zirbe", false, true, UWGrammarCase.Dative), "einem Wumpel|einer Zirbe");
            Check.Str("name: a weak masculine's oblique form", german.Name("m:Murkel|Murkeln&Murkeln", false, true, UWGrammarCase.Nominative) + "|"
                + german.Name("m:Murkel|Murkeln&Murkeln", false, true, UWGrammarCase.Accusative), "ein Murkel|einen Murkeln");
            Check.Str("name: definite and none", german.Name("md:Oberwumpel der Tiefe", false, true, UWGrammarCase.Accusative) + "|"
                + german.Name("fo:Schmiere", false, true, UWGrammarCase.Accusative) + "|"
                + german.Name("md:Oberwumpel&Oberwumpel", true, true, UWGrammarCase.Dative), "den Oberwumpel der Tiefe|Schmiere|den Oberwumpel");
            Check.Str("name: a plural-only name, capital letters, a blank as _", german.Name("P:Klunker_bunt", false, true, UWGrammarCase.Accusative),
                "Klunker bunt");
            Check.Str("name: the added plural", german.AddedPlural("m:Wumpel&Wumpels") + "|" + german.AddedPlural("f:Zirbe") + "|"
                + german.AddedPlural("an_axe") + "|" + german.AddedPlural(null), "Wumpels|Zirbe|axes|s");
            Check.Str("name: a person's name loses its prefix", german.PersonName("m:Obergrummler") + "|" + german.PersonName("Knurz"),
                "Obergrummler|Knurz");
            Check.Str("name: one left English reads as English", german.Name("a_wumpel&wumpels", false, true, UWGrammarCase.Accusative) + "|"
                + german.Name("an_ogle&ogles", true, false, UWGrammarCase.Dative), "a wumpel|ogles");
            Check.Str("inflect: the last word, an e not doubled, no letter no ending", UWGrammarGerman.Inflect("etwas zerknautscht", "en") + "|"
                + UWGrammarGerman.Inflect("m" + Ue + "de", "en") + "|" + UWGrammarGerman.Inflect("m" + Ue + "de", "e") + "|"
                + UWGrammarGerman.Inflect("Stufe 3", "en"), "etwas zerknautschten|m" + Ue + "den|m" + Ue + "de|Stufe 3");
        }

        private static void CheckGrammarLook()
        {
            IUWGrammar german = UWGrammar.German;

            Check.Str("look: masculine with a condition, accusative", german.LookSentence(
                german.ItemPhrase("m:Wumpel&Wumpels", 1, "etwas zerknautscht", false, false)), "Du siehst einen etwas zerknautschten Wumpel.");
            Check.Str("look: feminine", german.ItemPhrase("f:Zirbe&Zirben", 1, "stark verbeult", false, false), "eine stark verbeulte Zirbe");
            Check.Str("look: neuter, magical", german.ItemPhrase("n:Glimmding&Glimmdinge", 1, "angeknackst", false, true),
                "ein angeknackstes magisches Glimmding");
            Check.Str("look: cursed after the condition word", german.ItemPhrase("f:Zirbe&Zirben", 1, "z" + Ae + "h", true, false),
                "eine z" + Ae + "he verfluchte Zirbe");
            Check.Str("look: a stack, the count and the plural", german.ItemPhrase("m:Wumpel&Wumpels", 3, "etwas zerknautscht", false, false),
                "3 etwas zerknautschte Wumpels");
            Check.Str("look: a stack without a plural form", german.ItemPhrase("f:Zirbe", 12, null, false, false), "12 Zirbe");
            Check.Str("look: plural only, no article", german.ItemPhrase("p:Klunker", 1, "angeknackst", false, false), "angeknackste Klunker");
            Check.Str("look: no article, the strong ending", german.ItemPhrase("fo:Schmiere", 1, "z" + Ae + "h", false, false), "z" + Ae + "he Schmiere");
            Check.Str("look: definite, the weak ending", german.ItemPhrase("nd:Ur-Glimmding", 1, "angeknackst", false, false),
                "das angeknackste Ur-Glimmding");
            Check.Str("look: a weak masculine in the accusative", german.ItemPhrase("m:Murkel|Murkeln&Murkeln", 1, "grob", false, false),
                "einen groben Murkeln");
            Check.Str("look: a door with its condition word", german.ScenePhrase("f:Klapptuer&Klapptueren", "stark verbeult"),
                "eine stark verbeulte Klapptuer");
            Check.Str("look: a wall with and without the format", german.ChunkPhrase("f:Glitzerwand") + "|" + german.ChunkPhrase("eine Glitzerwand"),
                "eine Glitzerwand|eine Glitzerwand");
            Check.Str("look: a talisman's name, definite", german.LiteralPhrase("md:Ring der Probe") + "|" + german.LiteralPhrase("die Probe"),
                "den Ring der Probe|die Probe");
            Check.Str("look: the owner and the enchantment with its charges", german.EnchantmentPart("Funkelei", 3)
                + german.OwnerPart(" eines Grummlers"), " (Zauber: Funkelei) mit 3 vollen Ladungen, Eigentum eines Grummlers");
            Check.Str("look: one and no charge", german.EnchantmentPart(null, 1) + "|" + german.EnchantmentPart(null, 0),
                " mit 1 voller Ladung| ohne volle Ladungen");
            Check.Str("look: a name left English follows the English rules", german.ItemPhrase("a_wumpel&wumpels", 1, "etwas zerknautscht", false, false),
                UWGrammar.English.ItemPhrase("a_wumpel&wumpels", 1, "etwas zerknautscht", false, false));
            Check.Str("look: ... its plural too", german.ItemPhrase("a_wumpel&wumpels", 2, null, false, true), "2 magisch wumpels");
        }

        private static void CheckGrammarCreatures()
        {
            IUWGrammar german = UWGrammar.German;

            Check.Str("creature: attitude and kind", german.CreatureLook("grummelig", "m:Grummler&Grummler", null),
                "Du siehst einen grummeligen Grummler.");
            Check.Str("creature: feminine kind", german.CreatureLook("freundlich", "f:Zirpe&Zirpen", null), "Du siehst eine freundliche Zirpe.");
            Check.Str("creature: a name without prefix follows the kind", german.CreatureLook("grummelig", "m:Grummler", "Knurz"),
                "Du siehst einen grummeligen Grummler namens Knurz.");
            Check.Str("creature: a name with prefix replaces the kind", german.CreatureLook("grummelig", "m:Grummler", "m:Obergrummler"),
                "Du siehst einen grummeligen Obergrummler.");
            Check.Str("creature: no kind, the name alone with its article", german.CreatureLook(null, null, "md:Schlunz der Leere") + "|"
                + german.CreatureLook("grummelig", null, "Knurz"), "Du siehst den Schlunz der Leere.|Du siehst Knurz.");
            Check.Str("creature: no attitude word", german.CreatureLook(null, "n:Glimmwesen", null), "Du siehst ein Glimmwesen.");
            Check.Bool("creature: neither kind nor name", german.CreatureLook("grummelig", null, null) == null, true);
            Check.Str("creature: a kind left English follows the English rules",
                german.CreatureLook("grummelig", "an_ogle&ogles", "Knurz"), "Du siehst a grummelig ogle namens Knurz.");
            Check.Str("creature: an English name in lower case too", german.CreatureLook("grummelig", "m:Grummler", "head ogle"),
                "Du siehst a grummelig head ogle.");
        }

        private static void CheckGrammarIdentify()
        {
            IUWGrammar german = UWGrammar.German;

            Check.Str("identify: magical with and without article, nominative", german.IdentifyName("n:Glimmding&Glimmdinge", 1, true, false, true) + "|"
                + german.IdentifyName("n:Glimmding&Glimmdinge", 1, true, false, false), "ein magisches Glimmding|magisches Glimmding");
            Check.Str("identify: cursed masculine", german.IdentifyName("m:Wumpel", 1, false, true, true), "ein verfluchter Wumpel");
            Check.Str("identify: a pile", german.IdentifyName("n:Glimmding&Glimmdinge", 3, true, false, true), "3 magische Glimmdinge");
            Check.Str("identify: plain", german.IdentifyName("f:Zirbe", 1, false, false, true) + "|" + german.IdentifyName("f:Zirbe", 0, false, false, false),
                "eine Zirbe|Zirbe");
            Check.Str("identify: English left as it is", german.IdentifyName("an_ogle", 2, false, false, true),
                UWGrammar.English.IdentifyName("an_ogle", 2, false, false, true));
        }

        // ------------------------------------------------- With the data: a made-up German pack

        private void CheckGrammarData(DataImport data)
        {
            Check.Group("German grammar on the data (a made-up de.strings.tsv - translation wave 2)");

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Check.Fail("grammar data: data", "not loaded");

                return;
            }

            // Three ownable things with a condition word at quality 30, and their words' lines in block 5.
            List<int> ids = new List<int>();
            HashSet<int> words = new HashSet<int>();

            for (int id = 0; id < 0x40 && ids.Count < 3; id++)
            {
                if (!data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry) || !entry.CanHaveOwner
                    || Session.ItemDescriptions.GetItemConditionWord(new UWObject((ushort)id) { Quality = 30 }) == null)
                    continue;

                ids.Add(id);
                words.Add(UWCombat.GetConditionStringIndex(entry.QualityType, 30, entry.QualityClass) + 1);
            }

            Check.Int("grammar data: three ownable things with a condition word", ids.Count, 3);

            if (ids.Count < 3)
                return;

            const int Kind = 0x41;
            const int OwnerRace = 6;
            const int Bones = 0xC2;
            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-grammar-" + Environment.ProcessId);
            StringBuilder pack = new StringBuilder("# made-up names, nothing of the game\n");

            pack.Append("4\t").Append(ids[0] + 1).Append("\tm:Wumpel&Wumpels\n");
            pack.Append("4\t").Append(ids[1] + 1).Append("\tf:Zirbe&Zirben\n");
            pack.Append("4\t").Append(ids[2] + 1).Append("\tn:Glimmding&Glimmdinge\n");
            pack.Append("4\t").Append(Kind + 1).Append("\tm:Grummler&Grummler\n");
            pack.Append("1\t").Append(UWItemDescriptions.FirstOwnerNameMessage + OwnerRace).Append("\t eines Grummlers\n");
            pack.Append("1\t").Append(0x16 + 1).Append("\tDas stammt wohl von \n");
            pack.Append("5\t97\tgrummelig\n");
            pack.Append("10\t1\tf:Glitzerwand\n");
            pack.Append("7\t").Append(UWConversations.GetPartnerNameIndex(1)).Append("\tm:Obergrummler\n");

            foreach (int word in words)
                pack.Append("5\t").Append(word).Append("\tetwas zerknautscht\n");

            try
            {
                Directory.CreateDirectory(folder);

                string germanPath = Path.Combine(folder, "de.strings.tsv");
                string other = Path.Combine(folder, "xx.strings.tsv");

                File.WriteAllText(germanPath, pack.ToString(), new UTF8Encoding(false));
                File.WriteAllText(other, pack.ToString(), new UTF8Encoding(false));

                Check.Str("grammar data: the pack's code chooses it", new UWGameData(data.GameData.DataPath, germanPath, UWGameProfiles.Uw1).Texts.Grammar.Code + "|"
                    + new UWGameData(data.GameData.DataPath, other, UWGameProfiles.Uw1).Texts.Grammar.Code + "|" + new UWGameData(data.GameData.DataPath, null, UWGameProfiles.Uw1).Texts.Grammar.Code + "|"
                    + new UWGameData(data.GameData.DataPath, germanPath + ".missing", UWGameProfiles.Uw1).Texts.Grammar.Code, "de|xx|en|en");

                DataImport german = new DataImport(data.GameData.DataPath, null, germanPath, UWGameProfiles.Uw1);

                UWText.UseLanguage("de", UWTextLanguageFile.Parse(GermanFrames));

                UWObject wumpel = new UWObject((ushort)ids[0]) { Quality = 30, Owner = OwnerRace };
                UWObject zirben = new UWObject((ushort)ids[1]) { Quality = 30, HasQuantity = true, Quantity = 3 };
                UWObject glimm = new UWObject((ushort)ids[2]) { Quality = 30 };

                Check.Str("grammar data: the look, owned", german.Session.ItemDescriptions.DescribeItem(wumpel, 0, UWLoreCheck.ResultUnknown),
                    "Du siehst einen etwas zerknautschten Wumpel, Eigentum eines Grummlers.");
                Check.Str("grammar data: a stack", german.Session.ItemDescriptions.DescribeItem(zirben, 0, UWLoreCheck.ResultUnknown),
                    "Du siehst 3 etwas zerknautschte Zirben.");
                Check.Str("grammar data: neuter", german.Session.ItemDescriptions.DescribeItem(glimm, 0, UWLoreCheck.ResultUnknown),
                    "Du siehst ein etwas zerknautschtes Glimmding.");
                Check.Str("grammar data: the scenery look", german.Session.ItemDescriptions.DescribeScenery(german.GameData.Texts.RawObjectName(ids[1]),
                    "etwas zerknautscht", null), "Du siehst eine etwas zerknautschte Zirbe.");
                Check.Str("grammar data: the creature", german.Session.ItemDescriptions.DescribeCreature(
                    new UWNpc(Kind) { WhoAmI = 0, Attitude = 0 }, german.GameData.Texts.RawObjectName(Kind)),
                    "Du siehst einen grummeligen Grummler.");
                Check.Str("grammar data: the bones, dative", german.Session.ItemDescriptions.SpecialLookLine(
                    new UWObject(Bones) { Owner = Kind - 0x40, Quantity = 1 }), "Das stammt wohl von einem Grummler.");
                Check.Str("grammar data: the wall", german.Session.ItemDescriptions.DescribeChunk(german.GameData.Texts.Block(10, 1)),
                    "Du siehst eine Glitzerwand.");
                Check.Str("grammar data: identify_inv", german.Session.ItemDescriptions.IdentifyName(glimm, true, 0) + "|"
                    + german.Session.ItemDescriptions.IdentifyName(zirben, true, 0), "ein Glimmding|3 Zirben");
                Check.Str("grammar data: the names", german.GameData.Texts.ObjectName(ids[0]) + "|" + german.GameData.Texts.ObjectName(ids[1], true)
                    + "|" + german.GameData.Texts.ObjectName(ids[2], false, true) + "|" + german.GameData.Texts.ObjectNameAddedPlural(ids[0]),
                    "Wumpel|Zirben|ein Glimmding|Wumpels");
                Check.Str("grammar data: the partner's name", german.GameData.Texts.PartnerName(UWConversations.GetPartnerNameIndex(1)), "Obergrummler");

                // validate-tsv: the German format warned about, the English left alone.
                UWGameTextPack mixed = UWGameTextPack.Parse("4\t" + (ids[0] + 1) + "\tWumpel\n4\t" + (ids[1] + 1) + "\tf:Zirbe&\n4\t"
                    + (ids[2] + 1) + "\tn:Glimmding&Glimmdinge\n");
                UWStrings english = new UWStrings(File.ReadAllBytes(Path.Combine(data.GameData.DataPath, "STRINGS.PAK")));
                List<string> found = new List<string>();

                foreach (UWGameTextPack.Finding finding in mixed.Validate(english, UWGame.Uw1, UWGrammar.German))
                    found.Add((finding.IsError ? "E" : "W") + finding.Line);

                Check.Str("validate: German warns about a name without prefix and an empty plural", string.Join(",", found), "W1,W2");
                Check.Int("validate: English does not", mixed.Validate(english, UWGame.Uw1, UWGrammar.English).Count + mixed.Validate(english, UWGame.Uw1).Count, 0);
            }
            catch (Exception error)
            {
                Check.Fail("grammar data: a German pack", error.GetType().Name + ": " + error.Message);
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
