using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MESSAGE GRAMMAR: the message lines UW.EXE assembles around a name, in German
    /// on made-up names - every German string here is invented (frames and names alike), nothing of
    /// the game. The grammar's forms for them (IUWGrammar.TheName with the definite article in three
    /// cases, YourName with "dein", TakesPluralVerb, Sentence's capital, the bags' label with its
    /// inflected "verflucht", a talisman's label) and their English forms; with the data, a made-up
    /// de.strings.tsv over the player's strings and made-up German frames: every moved sentence
    /// through the game's own entry point (UWItemMessages, UWEquipmentWear, UWTrapDisarming,
    /// UWRepairRules, UWPlayerVitals, UWShrineRules, UWGameTexts.ObjectLabel).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The made-up German frames of the message lines (Languages/de.tsv's msg ids).</summary>
        private const string GermanMessageFrames =
            "msg.item.cannot_use_on\t{0} lässt sich dafür nicht nehmen.\n"
            + "msg.item.too_full\t{0} ist zu voll.\n"
            + "msg.item.locked\t{0} ist zu.\n"
            + "msg.item.empty\t{0} ist leer.\n"
            + "msg.item.unnamed\tDing\n"
            + "msg.item.read\tDu liest {0}...\n"
            + "msg.item.taste\t{0}{1}\n"
            + "msg.item.no_ammunition\tDu hast keine {0} mehr.\n"
            + "msg.item.angered\t{0}{1}\n"
            + "msg.wear.damaged\t{0} wurde verbeult.\n"
            + "msg.wear.damaged_plural\t{0} wurden verbeult.\n"
            + "msg.wear.destroyed\t{0} ging kaputt.\n"
            + "msg.wear.destroyed_plural\t{0} gingen kaputt.\n"
            + "msg.trap.disarmed\t{0} an {1} ist entschärft.\n"
            + "msg.trap.set_off\tDu hast {0} ausgelöst\n"
            + "msg.trap.failed\tDas klappt nicht.\n"
            + "msg.repair.result\t{0}{1}.\n"
            + "msg.level_up\t{0}{1} erreicht.\n"
            + "msg.shrine.prompt\tSprich: \n"
            + "msg.shrine.list_comma\t, \n"
            + "msg.shrine.list_and\t und \n"
            + "msg.shrine.cup_and\t und \n"
            + "msg.shrine.cup_very_near\tganz nah\n"
            + "prompt.use_on_what\tWorauf {0} anwenden?\n"
            + "grammar.word.cursed\tverflucht\n";

        private static void CheckMessageGrammar()
        {
            Check.Group("German message lines (made-up names)");

            UWTextLanguageFile frames = UWTextLanguageFile.Parse(GermanMessageFrames);

            Check.Int("frames: the made-up msg ids read whole", frames.Texts.Count + frames.Problems.Count * 100, 25);

            IUWGrammar german = UWGrammar.German;
            IUWGrammar english = UWGrammar.English;

            try
            {
                UWText.UseLanguage("de", frames);

                Check.Str("the name: definite by gender, nominative", german.TheName("m:Wumpel&Wumpels", UWGrammarCase.Nominative) + "|"
                    + german.TheName("f:Zirbe", UWGrammarCase.Nominative) + "|" + german.TheName("n:Glimmding", UWGrammarCase.Nominative) + "|"
                    + german.TheName("p:Klunker", UWGrammarCase.Nominative), "der Wumpel|die Zirbe|das Glimmding|die Klunker");
                Check.Str("the name: accusative and dative", german.TheName("m:Wumpel", UWGrammarCase.Accusative) + "|"
                    + german.TheName("m:Wumpel", UWGrammarCase.Dative) + "|" + german.TheName("f:Zirbe", UWGrammarCase.Dative) + "|"
                    + german.TheName("p:Klunker", UWGrammarCase.Dative), "den Wumpel|dem Wumpel|der Zirbe|den Klunker");
                Check.Str("the name: a weak masculine, the look's articles d and o", german.TheName("m:Murkel|Murkeln&Murkeln", UWGrammarCase.Accusative)
                    + "|" + german.TheName("md:Oberwumpel der Tiefe", UWGrammarCase.Dative) + "|" + german.TheName("fo:Schmiere", UWGrammarCase.Accusative),
                    "den Murkeln|dem Oberwumpel der Tiefe|die Schmiere");
                Check.Str("the name: adjectives inside it take the weak ending (step 3D)", german.TheName("m:roter Wumpel|roten Wumpel&rote Wumpels", UWGrammarCase.Nominative)
                    + "|" + german.TheName("m:roter Wumpel|roten Wumpel", UWGrammarCase.Dative) + "|" + german.TheName("n:glänzendes Glimmding", UWGrammarCase.Accusative)
                    + "|" + german.TheName("n:kleines rostiges Glimmding", UWGrammarCase.Dative) + "|" + german.TheName("f:zerbrochene Zirbe", UWGrammarCase.Dative)
                    + "|" + german.TheName("m:leuchtend blauer Wumpel", UWGrammarCase.Nominative),
                    "der rote Wumpel|dem roten Wumpel|das glänzende Glimmding|dem kleinen rostigen Glimmding|der zerbrochenen Zirbe|der leuchtend blaue Wumpel");
                Check.Str("the name: no adjective before the noun, or an article or preposition there, stays", german.TheName("n:Paar Klunker", UWGrammarCase.Dative)
                    + "|" + german.TheName("f:an eine Wand gekettete Zirbe", UWGrammarCase.Dative) + "|" + german.TheName("p:rote Klunker", UWGrammarCase.Dative)
                    + "|" + german.YourName("n:glänzendes Glimmding", UWGrammarCase.Nominative),
                    "dem Paar Klunker|der an eine Wand gekettete Zirbe|den roten Klunker|dein glänzendes Glimmding");
                Check.Str("the name: one left English is the English bare name", german.TheName("a_wumpel&wumpels", UWGrammarCase.Dative), "wumpel");
                Check.Str("yours: by gender and case", german.YourName("m:Wumpel", UWGrammarCase.Nominative) + "|"
                    + german.YourName("f:Zirbe", UWGrammarCase.Nominative) + "|" + german.YourName("n:Glimmding", UWGrammarCase.Nominative) + "|"
                    + german.YourName("p:Klunker", UWGrammarCase.Nominative) + "|" + german.YourName("m:Wumpel", UWGrammarCase.Accusative) + "|"
                    + german.YourName("f:Zirbe", UWGrammarCase.Dative), "dein Wumpel|deine Zirbe|dein Glimmding|deine Klunker|deinen Wumpel|deiner Zirbe");
                Check.Str("plural verb: a plural-only name, not the others; English by the s",
                    german.TakesPluralVerb("p:Klunker") + "|" + german.TakesPluralVerb("m:Wumpels") + "|" + german.TakesPluralVerb("some_wumpels")
                    + "|" + english.TakesPluralVerb("a_wumpel&wumpels") + "|" + english.TakesPluralVerb(null), "True|False|True|False|False");
                Check.Str("sentence: German starts with a capital, an umlaut too; English stays", german.Sentence("der Wumpel.") + "|"
                    + german.Sentence("äh.") + "|" + english.Sentence("a wumpel grumbles."), "Der Wumpel.|Äh.|a wumpel grumbles.");
                Check.Str("sentence: German folds blanks in a row, English keeps them (step 3D)", german.Sentence("du hast Stufe  5 erreicht.\nSo   weit.")
                    + "|" + english.Sentence("level  5"), "Du hast Stufe 5 erreicht.\nSo weit.|level  5");
                Check.Str("label: nominative, no article, inflected, a capital", german.ItemLabel("m:Wumpel&Wumpels", 1, false) + "|"
                    + german.ItemLabel("m:Wumpel&Wumpels", 1, true) + "|" + german.ItemLabel("f:Zirbe", 1, true) + "|"
                    + german.ItemLabel("n:Glimmding", 1, true) + "|" + german.ItemLabel("m:Wumpel&Wumpels", 3, true),
                    "Wumpel|Verfluchter Wumpel|Verfluchte Zirbe|Verfluchtes Glimmding|3 verfluchte Wumpels");
                Check.Str("label: English as the tooltip had it", english.ItemLabel("a_wumpel&wumpels", 1, false) + "|"
                    + english.ItemLabel("a_wumpel&wumpels", 3, false) + "|" + english.ItemLabel("a_wumpel&wumpels", 2, true) + "|"
                    + english.ItemLabel(null, 2, false), "Wumpel|3 Wumpels|2 Cursed wumpels|2 ");
                Check.Str("label: a talisman's name, the format and without", german.LiteralLabel("md:Ring der Probe") + "|"
                    + german.LiteralLabel("die Probe") + "|" + english.LiteralLabel("the probe"), "Der Ring der Probe|Die Probe|The probe");
                Check.Str("English: the bare name for the frames", english.TheName("a_wumpel&wumpels", UWGrammarCase.Dative) + "|"
                    + english.YourName("an_ogle&ogles", UWGrammarCase.Accusative), "wumpel|ogle");
            }
            finally
            {
                UWText.UseEnglish();
            }

            Check.Str("English: the frames as the code wrote them", UWText.F("msg.item.locked", "chest") + "|" + UWText.F("msg.wear.damaged_plural", "leggings")
                + "|" + UWText.F("msg.trap.disarmed", "damage trap", "chest") + "|" + UWText.F("msg.item.read", "scroll"),
                "The chest is locked.|Your leggings were damaged.|The damage trap on the chest was successfully dearmed.|You read the scroll...");
        }

        // ------------------------------------------------- With the data: a made-up German pack

        private static void CheckMessageGrammarData(DataImport data)
        {
            Check.Group("German message lines on the data (a made-up de.strings.tsv)");

            if (data == null || data.GameData.Strings == null)
            {
                Check.Fail("message data: data", "not loaded");

                return;
            }

            const int Wumpel = 0x00;
            const int Zirbe = 0x01;
            const int Glimm = 0x02;
            const int Klunker = 0x03;
            const int Murkel = 0x04;
            const int Trap = 0x180;
            const int Kind = 0x41;
            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-messages-" + Environment.ProcessId);
            StringBuilder pack = new StringBuilder("# made-up names and lines, nothing of the game\n");

            pack.Append("4\t").Append(Wumpel + 1).Append("\tm:Wumpel&Wumpels\n");
            pack.Append("4\t").Append(Zirbe + 1).Append("\tf:Zirbe&Zirben\n");
            pack.Append("4\t").Append(Glimm + 1).Append("\tn:Glimmding&Glimmdinge\n");
            pack.Append("4\t").Append(Klunker + 1).Append("\tp:Klunker\n");
            pack.Append("4\t").Append(Murkel + 1).Append("\tm:Murkel|Murkeln&Murkeln\n");
            pack.Append("4\t").Append(Trap + 1).Append("\tf:Schnappfalle&Schnappfallen\n");
            pack.Append("4\t").Append(Kind + 1).Append("\tm:Grummler&Grummler\n");
            pack.Append("1\t").Append(UWItemMessages.FirstTasteMessage + 4).Append("\t schmeckte süß.\n");
            pack.Append("1\t").Append(UWCritterRules.TheftMessageBase).Append("\t grollt dir.\n");
            pack.Append("1\t148\tDu hast Stufe\n");
            pack.Append("1\t217\tEs wird \n1\t220\tleicht\n1\t218\t sein, \n1\t219\t zu flicken. Versuchen?\n");
            pack.Append("1\t145\tHalb geflickt hast du \n");
            pack.Append("1\t30\tDu wirst besser in \n");
            pack.Append("1\t36\tder Kelch ist \n");

            try
            {
                Directory.CreateDirectory(folder);

                string germanPath = Path.Combine(folder, "de.strings.tsv");

                File.WriteAllText(germanPath, pack.ToString(), new UTF8Encoding(false));

                DataImport german = new DataImport(data.GameData.DataPath, null, germanPath, UWGameProfiles.Uw1);

                UWText.UseLanguage("de", UWTextLanguageFile.Parse(GermanMessageFrames));

                Check.Str("message data: locked, too full, empty, cannot be used", german.GameData.Texts.Items.IsLocked(Zirbe) + "|"
                    + german.GameData.Texts.Items.IsTooFull(Wumpel) + "|" + german.GameData.Texts.Items.IsEmpty(Glimm) + "|"
                    + german.GameData.Texts.Items.CannotBeUsedOnThat(Klunker),
                    "Die Zirbe ist zu.|Der Wumpel ist zu voll.|Das Glimmding ist leer.|Die Klunker lässt sich dafür nicht nehmen.");
                Check.Str("message data: read and use on, accusative", german.GameData.Texts.Items.ReadHeader(Murkel) + "|"
                    + german.GameData.Texts.Items.UseOnWhat(Wumpel), "Du liest den Murkeln...|Worauf den Wumpel anwenden?");
                Check.Str("message data: the taste", german.GameData.Texts.Items.Taste(Glimm, 4), "Das Glimmding schmeckte süß.");
                Check.Str("message data: no ammunition, the plural", german.GameData.Texts.Items.NoAmmunition(Wumpel), "Du hast keine Wumpels mehr.");
                Check.Str("message data: the theft, a capital", german.GameData.Texts.Items.Angered(Kind, 0), "Ein Grummler grollt dir.");
                Check.Str("message data: worn equipment, yours, the plural verb", german.Session.EquipmentWear.Message(Zirbe, false) + "|"
                    + german.Session.EquipmentWear.Message(Wumpel, true) + "|" + german.Session.EquipmentWear.Message(Klunker, false),
                    "Deine Zirbe wurde verbeult.|Dein Wumpel ging kaputt.|Deine Klunker wurden verbeult.");
                Check.Str("message data: disarmed (dative), set off (accusative), failed", german.Session.TrapDisarming.DisarmedMessage(Trap, Wumpel) + "|"
                    + german.Session.TrapDisarming.SetOffMessage(Trap) + "|" + UWTrapDisarming.FailedMessage,
                    "Die Schnappfalle an dem Wumpel ist entschärft.|Du hast die Schnappfalle ausgelöst|Das klappt nicht.");
                Check.Str("message data: the anvil", german.Session.RepairRules.EstimateQuestion(Zirbe, 0) + "|"
                    + german.Session.RepairRules.ResultMessage(UWRepairRules.OutcomeEnum.Partially, Wumpel),
                    "Es wird leicht sein, die Zirbe zu flicken. Versuchen?|Halb geflickt hast du den Wumpel.");
                Check.Str("message data: the level-up, words after the number", german.GameData.Texts.LevelUp(2) + "|"
                    + german.GameData.Texts.LevelUp(12), "Du hast Stufe 2 erreicht.|Du hast Stufe12 erreicht.");
                Check.Str("message data: the shrine", german.Session.ShrineRules.GetAdvancedLine(new List<string> { "Hieb", "Stich", "Wurf" }) + "|"
                    + german.Session.ShrineRules.GetCupLine(-1, false, 0, true) + "|" + UWShrineRules.Prompt,
                    "Du wirst besser in Hieb, Stich und Wurf.|Der Kelch ist ganz nah.|Sprich: ");
                Check.Str("message data: the bags' label", german.GameData.Texts.ObjectLabel(Wumpel, 3, true) + "|" + german.GameData.Texts.ObjectLabel(Zirbe, 1, true),
                    "3 verfluchte Wumpels|Verfluchte Zirbe");

                UWText.UseEnglish();

                Check.Str("message data: the English frames over the German names", german.GameData.Texts.Items.IsLocked(Zirbe), "The die Zirbe is locked.");
                Check.Str("message data: English data stays English", data.GameData.Texts.Items.IsLocked(Zirbe),
                    "The " + data.GameData.Texts.ObjectName(Zirbe) + " is locked.");
            }
            catch (Exception error)
            {
                Check.Fail("message data: a German pack", error.GetType().Name + ": " + error.Message);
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
