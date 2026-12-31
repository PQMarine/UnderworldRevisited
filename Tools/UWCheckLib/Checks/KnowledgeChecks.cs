using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT THE CHARACTER LEARNS (UWKnowledge, UWKnowledgeSources; GitHub issue 19): every source
    /// string really names what it teaches in the player's data (a mantra its word, a spell its runes, the
    /// flags their word), and the rules - FANLO only after Gurstang's word, Curse half known until An and
    /// Sanct are in the bag, INSAHN's pieces in the order seen, NO never learned, the lines for UWR.json
    /// read back as they were written.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckKnowledge(DataImport data)
        {
            Check.Group("Knowledge of mantras and spells (UWKnowledge - GitHub issue 19)");

            if (data == null || data.GameData.Strings == null || data.Session.PlayerState.Record.FileUw1 == null)
            {
                Check.Fail("knowledge", "no strings or no player");

                return;
            }

            CheckKnowledgeSources(data);
            CheckKnowledgeRules(data);
        }

        private static string KnowledgeString(DataImport data, int block, int index)
        {
            return data.GameData.Strings.Blocks.TryGetValue(block, out UWStringBlock stringBlock) && index < stringBlock.Strings.Count
                ? stringBlock.Strings[index] : string.Empty;
        }

        /// <summary>Every source string names what it teaches.</summary>
        private void CheckKnowledgeSources(DataImport data)
        {
            List<string> wrong = new List<string>();
            int checkedCount = 0;
            int[] blocks = { 3, 8, 3586, 3608, 3609, 3730, 3731, 3732, 3733, 3801, 3898 };

            foreach (int block in blocks)
            {
                if (!data.GameData.Strings.Blocks.TryGetValue(block, out UWStringBlock stringBlock))
                    continue;

                for (int index = 0; index < stringBlock.Strings.Count; index++)
                {
                    foreach (UWKnowledgeSources.Source source in UWKnowledgeSources.Of(block, index))
                    {
                        string text = stringBlock.Strings[index];
                        string word;

                        switch (source.Kind)
                        {
                            case UWKnowledgeSources.KindEnum.Mantra:
                                word = data.Session.ShrineRules.GetMantra(source.Id).Trim();
                                break;

                            case UWKnowledgeSources.KindEnum.Spell:
                                word = UWRunicMagic.DescribeRunes(Session.RunicMagic.AllSpells[source.Id].RuneSequence);

                                // Runes may stand apart ("Vas, Ort and Grav", the door 3609:16): each one in order.
                                if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0 && RunesInOrder(text, word))
                                    word = string.Empty;
                                break;

                            case UWKnowledgeSources.KindEnum.HalfSpell:
                                word = source.Id == UWKnowledgeSources.SummonMonsterSpell ? "Kal"
                                    : source.Id == UWKnowledgeSources.ThickSkinSpell ? "Remove Bet from a Resist Blows" : "Sheet Lightning";
                                break;

                            default:
                                word = source.Flag == UWKnowledgeSources.FolanaeFlag ? "Folanae" : "Curse";

                                // Murgo's mime teaches the word his line before it names (UWLizardWords).
                                if (source.Flag.StartsWith(UWLizardWords.FlagPrefix))
                                {
                                    word = source.Flag.Substring(UWLizardWords.FlagPrefix.Length);
                                    text = index == UWLizardWords.NameGuessedIndex ? stringBlock.Strings[UWLizardWords.NameIndex]
                                        : index > 0 ? stringBlock.Strings[index - 1] : string.Empty;
                                }
                                break;
                        }

                        checkedCount++;

                        if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0)
                            wrong.Add(block + ":" + index + " lacks \"" + word + "\"");
                    }
                }
            }

            Check.Str("knowledge: every source string names what it teaches (" + checkedCount + " sources)", string.Join(", ", wrong), string.Empty);
            Check.Bool("knowledge: ... all 71 found in the data (49, Murgo's 21 lizard words and his name guessed)", checkedCount == 71, true);
        }

        /// <summary>Every rune of runes ("Vas Ort Grav") stands in text, in that order.</summary>
        private static bool RunesInOrder(string text, string runes)
        {
            int at = 0;

            foreach (string rune in runes.Split(' '))
            {
                at = text.IndexOf(rune, at, StringComparison.Ordinal);

                if (at < 0)
                    return false;

                at += rune.Length;
            }

            return true;
        }

        private static void CheckKnowledgeRules(DataImport data)
        {
            UWKnowledge known = new UWKnowledge();

            // FANLO: the book before Gurstang teaches nothing, after him it does.
            known.SawString(3, 172, null);
            bool before = known.KnowsMantra(UWShrineRules.KeyOfTruthMantra, out UWKnowledge.Entry _);

            known.SawString(3801, 8, "Gurstang");
            known.SawString(3, 172, null);
            known.KnowsMantra(UWShrineRules.KeyOfTruthMantra, out UWKnowledge.Entry fanlo);

            Check.Str("knowledge: FANLO's book before Gurstang, then after him", before + " " + fanlo.Source, "False Book");

            // His other way to the word: "I, too, seek the Key" (3801:9).
            UWKnowledge other = new UWKnowledge();

            other.SawString(3801, 9, "Gurstang");
            other.SawString(3, 172, null);
            Check.Bool("knowledge: FANLO's book after Gurstang's other line", other.KnowsMantra(UWShrineRules.KeyOfTruthMantra, out UWKnowledge.Entry _), true);

            // The help names what FANLO does only once it was chanted.
            bool beforeChant = other.ChantedFanlo;

            other.Chanted(UWShrineRules.KeyOfTruthMantra);
            Check.Str("knowledge: FANLO chanted, before and after", beforeChant + " " + other.ChantedFanlo + " " + UWKnowledge.Import(other.Export()).ChantedFanlo, "False True True");

            // A knight's line, by name.
            known.SawString(3731, 35, "Sir Dorna");
            known.KnowsMantra(4, out UWKnowledge.Entry gar);
            Check.Str("knowledge: GAR told by a knight", gar.Source + " " + gar.Who, "Talk Sir Dorna");

            // Curse: half known when read, known with An and Sanct in the bag.
            UWPlayerRecordUw1 bag = UWPlayerRecordUw1.FromPlain(data.Session.PlayerState.Record.FileUw1.ToPlain());

            bag.ClearRuneBag();
            known.SawString(3, 112, null);

            UWKnowledge.SpellStateEnum noRunes = known.SpellState(UWKnowledgeSources.CurseSpell, bag, out UWKnowledge.Entry _);

            bag.TryLearnRuneStone(UWPlayerFile.FirstRuneObjectId + (int)UWRune.An);
            bag.TryLearnRuneStone(UWPlayerFile.FirstRuneObjectId + (int)UWRune.Sanct);

            Check.Str("knowledge: Curse read without its runes, then with An and Sanct",
                noRunes + " " + known.SpellState(UWKnowledgeSources.CurseSpell, bag, out UWKnowledge.Entry _), "Half Known");

            // Summon Monster's riddle, then cast.
            known.SawString(3, 171, null);
            UWKnowledge.SpellStateEnum riddle = known.SpellState(UWKnowledgeSources.SummonMonsterSpell, null, out UWKnowledge.Entry _);

            known.Cast(UWKnowledgeSources.SummonMonsterSpell);
            Check.Str("knowledge: Summon Monster's riddle, then cast",
                riddle + " " + known.SpellState(UWKnowledgeSources.SummonMonsterSpell, null, out UWKnowledge.Entry _), "Half Known");

            // INSAHN's pieces in the order seen, each once; NO and an unknown word never learned.
            known.SawCutscene(0x0D);
            known.SawCutscene(0x0B);
            known.SawCutscene(0x0D);
            known.SawCutscene(0x10);
            known.Chanted(UWShrineRules.EmptyMantra);
            known.Chanted(-1);

            Check.Str("knowledge: INSAHN's pieces as seen (hn, in, hn again, another cutscene); NO and a wrong word chanted",
                string.Join(" ", known.Pieces()) + " " + known.KnowsMantra(UWShrineRules.EmptyMantra, out UWKnowledge.Entry _), "HN IN False");

            // THE LIZARD WORDS (GitHub issue 20): Murgo's mime teaches a word; the lines show its meaning as the
            // setting says - whole words only, the apostrophe part of a word, the slip "isila" read as isili.
            UWKnowledge lizard = new UWKnowledge();

            lizard.SawString(UWLizardWords.MurgoBlock, 52, "Murgo");
            lizard.SawString(UWLizardWords.MurgoBlock, 84, "Murgo");

            Func<string, string> meaningOf = id => UWTextEnglish.Table.TryGetValue(id, out string meaning) ? meaning : id;
            string learned = UWLizardWords.Translate("Bica, sor'click. Sseth.", word => lizard.HasFlag(word.Flag), meaningOf);
            string all = UWLizardWords.Translate("Tosa thes'click 'click-iriass? 'Click. Isili sel'a isila kri'kla.", word => true, meaningOf);

            Check.Str("lizard words: learned from Murgo's mimes (sseth, bica), the rest bare", learned, "Bica [hello, goodbye], sor'click. Sseth [yes].");
            Check.Str("lizard words: all - whole words, apostrophes inside, the slip isila",
                all, "Tosa [you] thes'click [hate] 'click-iriass [Sir Cabirus]? 'Click [no]. Isili [I] sel'a [give] isila [I] kri'kla [lurker].");
            Check.Str("lizard words: no word, the line itself", UWLizardWords.Translate("Sorry, this is Thesis.", word => true, meaningOf),
                "Sorry, this is Thesis.");

            // Every word has its meaning, and every lizard word of the six conversations is in the list.
            System.Collections.Generic.List<string> missing = new System.Collections.Generic.List<string>();

            foreach (UWLizardWords.Word word in UWLizardWords.Words)
            {
                if (!UWTextEnglish.Table.ContainsKey(word.TextId))
                    missing.Add(word.TextId);
            }

            Check.Str("lizard words: every meaning a text of the port", string.Join(", ", missing), string.Empty);

            int translated = 0;

            foreach (int slot in UWLizardWords.ConversationSlots)
            {
                if (!data.GameData.Strings.Blocks.TryGetValue(3584 + slot, out UWStringBlock conversation))
                    continue;

                foreach (string line in conversation.Strings)
                {
                    if (UWLizardWords.Translate(line, word => true, meaningOf) != line)
                        translated++;
                }
            }

            Check.Bool("lizard words: the six conversations have lines with words (" + translated + ")", translated > 100, true);

            // The lines for UWR.json read back as written.
            string[] lines = known.Export();
            string[] again = UWKnowledge.Import(lines).Export();

            Check.Str("knowledge: the save's lines read back as written (" + lines.Length + " lines)",
                string.Join("|", again), string.Join("|", lines));
        }
    }
}
