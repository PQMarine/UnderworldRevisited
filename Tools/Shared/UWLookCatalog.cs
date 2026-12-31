using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERY LOOK SENTENCE THE GAME CAN BUILD from the player's data: the names of block 4 in their four forms, the item
    /// look over every quality,
    /// count, owner and detail, the enchantments (the item as carrier and a chained spell with and
    /// without charges), identify_inv's name, the creature look over every kind, whoami and
    /// attitude, the scenery and door look with every condition word and owner, the walls and
    /// floors of block 10, SpecialLook's key and bones lines, and every object the nine levels
    /// hold looked at as it lies. Built from the engine-free entry points the game calls
    /// (UWItemDescriptions, UWGameTexts.ObjectName), so a change in the sentence building shows here.
    ///
    /// ALSO the other sentences the code builds around a
    /// game name or from pieces of the strings: the item messages (cannot be used, too full, locked,
    /// empty, use on what, read, taste, worn equipment, no ammunition, the theft that angers), the
    /// trap disarming, the anvil's estimate and outcome, the level-up line, the shrine's lines
    /// (advance, INSAHN's direction, the prompt) and the fixed lines of UW.EXE the engine-free code
    /// prints.
    ///
    /// The self-check pins a hash per family (Pins/look-strings.txt), so English stays byte-exact
    /// while the grammar moves (IUWGrammar); `uwdump looks` prints the lines - with --strings and a
    /// game-text pack the same sentences in that language. The lines hold the original's text:
    /// printed for the one who runs it, never written into the project.
    /// </summary>
    internal static class UWLookCatalog
    {
        /// <summary>One sentence: its family, what was looked at, the text.</summary>
        public struct Line
        {
            public string Family;

            public string Key;

            public string Text;
        }

        /// <summary>The families in the order they are built.</summary>
        public static readonly string[] Families =
        {
            "name", "quality", "count", "owner", "detail", "enchant", "charges", "identify",
            "creature", "scenery", "chunk", "special", "world",
            "message", "trap", "repair", "levelup", "shrine", "fixed", "label"
        };

        private const int ObjectCount = 512;

        private const int CreatureFirst = 0x40;

        private const int CreatureLast = 0x7F;

        /// <summary>Every line of every family, in a fixed order.</summary>
        public static List<Line> Build(DataImport data)
        {
            List<Line> lines = new List<Line>();

            if (data == null)
                return lines;

            Names(data, lines);
            Qualities(data, lines);
            Counts(data, lines);
            Owners(data, lines);
            Details(data, lines);
            Enchantments(data, lines);
            Charges(data, lines);
            Identify(data, lines);
            Creatures(data, lines);
            Scenery(data, lines);
            Chunks(data, lines);
            Special(data, lines);
            World(data, lines);
            Messages(data, lines);
            TrapMessages(data, lines);
            Repair(data, lines);
            LevelUp(data, lines);
            Shrine(data, lines);
            Fixed(data, lines);
            Labels(data, lines);

            return lines;
        }

        /// <summary>Per family: "count sha256" over its lines (key TAB text, LF each), the first 16
        /// hex digits of the hash.</summary>
        public static SortedDictionary<string, string> Hashes(List<Line> lines)
        {
            Dictionary<string, StringBuilder> texts = new Dictionary<string, StringBuilder>();
            Dictionary<string, int> counts = new Dictionary<string, int>();

            foreach (Line line in lines)
            {
                if (!texts.TryGetValue(line.Family, out StringBuilder text))
                {
                    text = new StringBuilder();
                    texts[line.Family] = text;
                    counts[line.Family] = 0;
                }

                text.Append(line.Key).Append('\t').Append(line.Text ?? "(null)").Append('\n');
                counts[line.Family]++;
            }

            SortedDictionary<string, string> hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);

            using (SHA256 sha = SHA256.Create())
            {
                foreach (KeyValuePair<string, StringBuilder> pair in texts)
                {
                    byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(pair.Value.ToString()));
                    StringBuilder hex = new StringBuilder();

                    for (int at = 0; at < 8; at++)
                        hex.Append(hash[at].ToString("x2", CultureInfo.InvariantCulture));

                    hashes[pair.Key] = counts[pair.Key].ToString(CultureInfo.InvariantCulture) + " " + hex;
                }
            }

            return hashes;
        }

        private static void Add(List<Line> lines, string family, string key, string text)
        {
            lines.Add(new Line { Family = family, Key = key, Text = text });
        }

        private static string Id(int id)
        {
            return "0x" + id.ToString("X3", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------- Names

        /// <summary>UWGameTexts.ObjectName in its four forms, for every block 4 entry.</summary>
        private static void Names(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                Add(lines, "name", Id(id) + " bare", data.GameData.Texts.ObjectName(id));
                Add(lines, "name", Id(id) + " plural", data.GameData.Texts.ObjectName(id, true));
                Add(lines, "name", Id(id) + " article", data.GameData.Texts.ObjectName(id, false, true));
                Add(lines, "name", Id(id) + " article plural", data.GameData.Texts.ObjectName(id, true, true));
            }
        }

        // ------------------------------------------------- The item look

        /// <summary>Every object at every quality, one piece, as it lies (detail 1).</summary>
        private static void Qualities(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                for (int quality = 0; quality < 64; quality++)
                {
                    UWObject item = new UWObject((ushort)id) { Quality = (ushort)quality };

                    Add(lines, "quality", Id(id) + " q" + quality,
                        data.Session.ItemDescriptions.DescribeItem(item, 0, UWLoreCheck.ResultUnknown));
                }
            }
        }

        private static readonly int[] s_counts = { 0, 1, 2, 5, 13, 511 };

        private static readonly int[] s_someQualities = { 0, 12, 25, 40, 63 };

        /// <summary>Every object as a pile of 0 to 511 at a few qualities.</summary>
        private static void Counts(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                foreach (int count in s_counts)
                {
                    foreach (int quality in s_someQualities)
                    {
                        UWObject item = new UWObject((ushort)id) { HasQuantity = true, Quantity = (ushort)count, Quality = (ushort)quality };

                        Add(lines, "count", Id(id) + " n" + count + " q" + quality,
                            data.Session.ItemDescriptions.DescribeItem(item, 0, UWLoreCheck.ResultUnknown));
                    }
                }
            }
        }

        /// <summary>Every object with every owner field, one piece and a pile.</summary>
        private static void Owners(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                for (int owner = 0; owner < 64; owner++)
                {
                    UWObject item = new UWObject((ushort)id) { Quality = 40, Owner = (ushort)owner };
                    UWObject pile = new UWObject((ushort)id) { Quality = 40, Owner = (ushort)owner, HasQuantity = true, Quantity = 3 };

                    Add(lines, "owner", Id(id) + " o" + owner,
                        data.Session.ItemDescriptions.DescribeItem(item, 0, UWLoreCheck.ResultUnknown));
                    Add(lines, "owner", Id(id) + " o" + owner + " n3",
                        data.Session.ItemDescriptions.DescribeItem(pile, 0, UWLoreCheck.ResultUnknown));
                }
            }
        }

        /// <summary>Every object at the detail levels 0 to 3 (the talismans name themselves at 3).</summary>
        private static void Details(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                for (int detail = 0; detail <= UWLoreCheck.ResultNamed; detail++)
                {
                    UWObject item = new UWObject((ushort)id) { Quality = 40 };

                    Add(lines, "detail", Id(id) + " d" + detail,
                        data.Session.ItemDescriptions.DescribeItem(item, 0, detail));
                }
            }
        }

        /// <summary>The objects an enchantment is shown on: weapons, armour, rings, wands, a few more.</summary>
        private static IEnumerable<int> Enchantable()
        {
            for (int id = 0x00; id <= 0x0F; id++)
                yield return id;

            for (int id = 0x20; id <= 0x3F; id++)
                yield return id;

            foreach (int id in new[] { 0x98, 0x99, 0x9A, 0x9B, 0xAA, 0x12, 0x17, 0x80, 0xB4, 0x138 })
                yield return id;
        }

        /// <summary>An item that carries its own enchantment (the quantity field, every value) in
        /// both forms (Flags bit 2), at the detail levels 1 to 3, one piece and a pile.</summary>
        private static void Enchantments(DataImport data, List<Line> lines)
        {
            foreach (int id in Enchantable())
            {
                for (int value = 0; value < 0x200; value++)
                {
                    foreach (int flags in new[] { 0x8, 0xC })
                    {
                        for (int detail = UWLoreCheck.ResultUnknown; detail <= UWLoreCheck.ResultNamed; detail++)
                        {
                            UWObject item = new UWObject((ushort)id)
                            {
                                HasQuantity = true, Quantity = (ushort)value, Flags = (ushort)flags, Quality = 30
                            };

                            Add(lines, "enchant", Id(id) + " v" + value + " f" + flags + " d" + detail,
                                data.Session.ItemDescriptions.DescribeItem(item, 0, detail));
                        }
                    }
                }
            }
        }

        /// <summary>A chained spell object (the wands): its value, both forms, charges 0, 1 and 7.</summary>
        private static void Charges(DataImport data, List<Line> lines)
        {
            foreach (int id in new[] { 0x98, 0x99, 0x04, 0x37 })
            {
                for (int value = 0; value < 0x200; value += 3)
                {
                    foreach (int flags in new[] { 0x0, 0x4 })
                    {
                        foreach (int charges in new[] { 0, 1, 7 })
                        {
                            List<UWObject> list = SpellChain(flags, value, charges);
                            UWObject item = new UWObject((ushort)id) { Quantity = 1, Quality = 40 };

                            item.ResolveContents(list);

                            Add(lines, "charges", Id(id) + " v" + value + " f" + flags + " c" + charges,
                                data.Session.ItemDescriptions.DescribeItem(item, 0, UWLoreCheck.ResultNamed));
                        }
                    }
                }
            }
        }

        private static List<UWObject> SpellChain(int flags, int value, int charges)
        {
            UWObject spell = new UWObject((ushort)UWEnchantment.SpellObjectId)
            {
                Flags = (ushort)flags,
                Quantity = (ushort)value,
                Quality = (ushort)charges
            };

            return new List<UWObject> { new UWObject(0), spell };
        }

        /// <summary>identify_inv's name: every object, counts, article or not, detail 0 to 3; and the
        /// enchanted objects magical, cursed and named.</summary>
        private static void Identify(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                foreach (int count in new[] { 0, 1, 2, 7 })
                {
                    foreach (bool article in new[] { false, true })
                    {
                        UWObject item = new UWObject((ushort)id) { HasQuantity = count > 0, Quantity = (ushort)count, Quality = 40 };

                        Add(lines, "identify", Id(id) + " n" + count + (article ? " a" : " -"),
                            data.Session.ItemDescriptions.IdentifyName(item, article, 0));
                    }
                }
            }

            foreach (int id in Enchantable())
            {
                foreach (int value in new[] { 0x05, 0x25, 0x90, 0x91, 0x123, 0x1F0 })
                {
                    foreach (int count in new[] { 1, 3 })
                    {
                        foreach (bool article in new[] { false, true })
                        {
                            for (int detail = 0; detail <= UWLoreCheck.ResultNamed; detail++)
                            {
                                UWObject item = new UWObject((ushort)id) { Quantity = (ushort)count, Quality = 40 };

                                item.ResolveContents(SpellChain(0x4, value, 3));

                                Add(lines, "identify", Id(id) + " v" + value + " n" + count + (article ? " a" : " -") + " d" + detail,
                                    data.Session.ItemDescriptions.IdentifyName(item, article, detail));
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------- Creatures, scenery, walls

        /// <summary>CritterLook: every creature kind (and none) with every whoami and attitude.</summary>
        private static void Creatures(DataImport data, List<Line> lines)
        {
            for (int id = CreatureFirst - 1; id <= CreatureLast; id++)
            {
                string raw = id < CreatureFirst ? string.Empty : data.GameData.Texts.RawObjectName(id);

                for (int who = 0; who < 0x100; who++)
                {
                    for (int attitude = 0; attitude <= UWNpc.MaxAttitude; attitude++)
                    {
                        UWNpc npc = new UWNpc((ushort)Math.Max(id, CreatureFirst)) { WhoAmI = (byte)who, Attitude = (byte)attitude };

                        Add(lines, "creature", Id(id) + " w" + who + " a" + attitude,
                            data.Session.ItemDescriptions.DescribeCreature(npc, raw));
                    }
                }
            }
        }

        private static readonly int[] s_someOwners = { 0, 0x20, 1, 6, 0x1B, 0x1C, 0x3F };

        /// <summary>The scenery and door look: every object name with every condition word the game
        /// has (none included) and a few owners.</summary>
        private static void Scenery(DataImport data, List<Line> lines)
        {
            List<string> words = ConditionWords(data);

            for (int id = 0; id < ObjectCount; id++)
            {
                string raw = data.GameData.Texts.RawObjectName(id, null);

                if (raw == null)
                    continue;

                for (int word = -1; word < words.Count; word++)
                {
                    foreach (int owner in s_someOwners)
                    {
                        UWObject item = new UWObject((ushort)id) { Owner = (ushort)owner };

                        Add(lines, "scenery", Id(id) + " c" + word + " o" + owner,
                            data.Session.ItemDescriptions.DescribeScenery(raw, word < 0 ? null : words[word], item));
                    }
                }

                Add(lines, "scenery", Id(id) + " no item", data.Session.ItemDescriptions.DescribeScenery(raw, null, null));
            }
        }

        /// <summary>The condition words the game shows, each once, in the order first met: every
        /// object's quality from 0 to 63.</summary>
        private static List<string> ConditionWords(DataImport data)
        {
            List<string> words = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int id = 0; id < ObjectCount; id++)
            {
                for (int quality = 0; quality < 64; quality++)
                {
                    string word = data.Session.ItemDescriptions.GetItemConditionWord(new UWObject((ushort)id) { Quality = (ushort)quality });

                    if (!string.IsNullOrEmpty(word) && seen.Add(word))
                        words.Add(word);
                }
            }

            return words;
        }

        /// <summary>The walls and floors: every line of block 10.</summary>
        private static void Chunks(DataImport data, List<Line> lines)
        {
            if (data.GameData.Strings == null || !data.GameData.Strings.Blocks.TryGetValue(10, out UWStringBlock block) || block == null)
                return;

            for (int index = 0; index < block.Strings.Count; index++)
            {
                string text = data.GameData.Texts.Block(10, index, null);

                if (text != null)
                    Add(lines, "chunk", "10:" + index, data.Session.ItemDescriptions.DescribeChunk(text));
            }
        }

        /// <summary>SpecialLook: the keys and the bones with every owner field, one and more.</summary>
        private static void Special(DataImport data, List<Line> lines)
        {
            for (int id = 0xC0; id <= 0x10F; id++)
            {
                for (int owner = 0; owner < 64; owner++)
                {
                    foreach (int count in new[] { 1, 2 })
                    {
                        UWObject item = new UWObject((ushort)id) { Owner = (ushort)owner, Quantity = (ushort)count };

                        Add(lines, "special", Id(id) + " o" + owner + " n" + count,
                            data.Session.ItemDescriptions.SpecialLookLine(item));
                    }
                }
            }
        }

        // ------------------------------------------------- The levels as they lie

        /// <summary>Every object of the nine levels: the item look at detail 1 and 3, identify_inv's
        /// name, the scenery look with its owner, SpecialLook; a creature's look.</summary>
        private static void World(DataImport data, List<Line> lines)
        {
            if (data.Session.World.Levels == null)
                return;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.Masterlist == null)
                    continue;

                for (int at = 0; at < level.Masterlist.Count; at++)
                {
                    UWObject obj = level.Masterlist[at];

                    // Nobody looks at a trap or trigger; its link names what it works on.
                    if (obj == null || (obj.ID == 0 && at == 0) || UWObjectIds.Major(obj.ID) == UWObjectMechanics.TrapMajorClass)
                        continue;

                    string key = (levelIndex + 1) + ":" + at + " " + Id(obj.ID);

                    // The mobile slots hold items as well; a creature is one of the creature ids.
                    if (obj is UWNpc npc && obj.ID >= CreatureFirst && obj.ID <= CreatureLast)
                    {
                        Add(lines, "world", key + " creature",
                            data.Session.ItemDescriptions.DescribeCreature(npc, data.GameData.Texts.RawObjectName(obj.ID)));

                        continue;
                    }

                    Add(lines, "world", key + " d1",
                        data.Session.ItemDescriptions.DescribeItem(obj, 0, UWLoreCheck.ResultUnknown));
                    Add(lines, "world", key + " d3",
                        data.Session.ItemDescriptions.DescribeItem(obj, 0, UWLoreCheck.ResultNamed));
                    Add(lines, "world", key + " identify",
                        data.Session.ItemDescriptions.IdentifyName(obj, true, UWLoreCheck.ResultNamed));
                    Add(lines, "world", key + " scenery",
                        data.Session.ItemDescriptions.DescribeScenery(data.GameData.Texts.RawObjectName(obj.ID), null, obj));
                    Add(lines, "world", key + " special", data.Session.ItemDescriptions.SpecialLookLine(obj));
                }
            }
        }

        // ------------------------------------------------- The sentences around a name (step 3A)

        /// <summary>Every object in the item messages: cannot be used on that, too full, locked,
        /// empty, use on what, the read header, the five tastes, worn equipment damaged and
        /// destroyed, no ammunition; a creature's theft line at every attitude.</summary>
        private static void Messages(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                string idText = Id(id);

                Add(lines, "message", idText + " cannot use", data.GameData.Texts.Items.CannotBeUsedOnThat(id));
                Add(lines, "message", idText + " too full", data.GameData.Texts.Items.IsTooFull(id));
                Add(lines, "message", idText + " locked", data.GameData.Texts.Items.IsLocked(id));
                Add(lines, "message", idText + " empty", data.GameData.Texts.Items.IsEmpty(id));
                Add(lines, "message", idText + " use on", data.GameData.Texts.Items.UseOnWhat(id));
                Add(lines, "message", idText + " read", data.GameData.Texts.Items.ReadHeader(id));

                for (int step = 0; step <= UWEating.LastTasteStep; step++)
                    Add(lines, "message", idText + " taste " + step, data.GameData.Texts.Items.Taste(id, step));

                Add(lines, "message", idText + " damaged", data.Session.EquipmentWear.Message(id, false));
                Add(lines, "message", idText + " destroyed", data.Session.EquipmentWear.Message(id, true));
                Add(lines, "message", idText + " no ammunition", data.GameData.Texts.Items.NoAmmunition(id));
            }

            for (int id = CreatureFirst; id <= CreatureLast; id++)
            {
                for (int attitude = 0; attitude <= UWNpc.MaxAttitude; attitude++)
                    Add(lines, "message", Id(id) + " angered a" + attitude, data.GameData.Texts.Items.Angered(id, attitude));
            }
        }

        /// <summary>Every trap object disarmed on every object, and set off.</summary>
        private static void TrapMessages(DataImport data, List<Line> lines)
        {
            for (int trap = 0x180; trap <= 0x1BF; trap++)
            {
                Add(lines, "trap", Id(trap) + " set off", data.Session.TrapDisarming.SetOffMessage(trap));

                for (int target = 0; target < ObjectCount; target++)
                    Add(lines, "trap", Id(trap) + " on " + Id(target), data.Session.TrapDisarming.DisarmedMessage(trap, target));
            }

            Add(lines, "trap", "failed", UWTrapDisarming.FailedMessage);
        }

        /// <summary>The anvil: every object's estimate with each difficulty word, every outcome.</summary>
        private static void Repair(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                for (int word = 0; word < UWRepairRules.DifficultyWordCount; word++)
                    Add(lines, "repair", Id(id) + " estimate " + word, data.Session.RepairRules.EstimateQuestion(id, word));

                foreach (UWRepairRules.OutcomeEnum outcome in Enum.GetValues(typeof(UWRepairRules.OutcomeEnum)))
                    Add(lines, "repair", Id(id) + " " + outcome, data.Session.RepairRules.ResultMessage(outcome, id));
            }
        }

        /// <summary>The level-up line for the levels 0 to 20.</summary>
        private static void LevelUp(DataImport data, List<Line> lines)
        {
            for (int level = 0; level <= 20; level++)
                Add(lines, "levelup", "level " + level, data.GameData.Texts.LevelUp(level));
        }

        /// <summary>The shrine: the advance of every skill alone and in lists of two to four,
        /// INSAHN's line in every form, the prompt.</summary>
        private static void Shrine(DataImport data, List<Line> lines)
        {
            for (int skill = 0; skill < UWPlayerSkills.SkillNumberCount; skill++)
            {
                Add(lines, "shrine", "greatly " + skill, data.Session.ShrineRules.GetAdvancedGreatlyLine(skill));

                for (int count = 1; count <= 4; count++)
                {
                    List<string> names = new List<string>();

                    for (int at = 0; at < count; at++)
                        names.Add(data.GameData.Texts.SkillName((skill + at) % UWPlayerSkills.SkillNumberCount));

                    Add(lines, "shrine", "advanced " + skill + " x" + count, data.Session.ShrineRules.GetAdvancedLine(names));
                }
            }

            for (int cardinal = -1; cardinal < 8; cardinal++)
            {
                for (int difference = -8; difference <= 8; difference++)
                {
                    foreach (bool other in new[] { false, true })
                    {
                        foreach (bool near in new[] { false, true })
                        {
                            Add(lines, "shrine", "cup " + cardinal + " " + difference + (other ? " other" : " same") + (near ? " near" : string.Empty),
                                data.Session.ShrineRules.GetCupLine(cardinal, other, difference, near));
                        }
                    }
                }
            }

            Add(lines, "shrine", "prompt", UWShrineRules.Prompt);
        }

        /// <summary>The modern bags' tooltip name: every object one, two and five, cursed or not; the
        /// talismans' names.</summary>
        private static void Labels(DataImport data, List<Line> lines)
        {
            for (int id = 0; id < ObjectCount; id++)
            {
                foreach (int count in new[] { 1, 2, 5 })
                {
                    foreach (bool cursed in new[] { false, true })
                    {
                        Add(lines, "label", Id(id) + " n" + count + (cursed ? " cursed" : string.Empty),
                            data.GameData.Texts.ObjectLabel(id, count, cursed));
                    }
                }

                string talisman = data.Session.Talismans.GetName(id, data.GameData.Strings);

                if (!string.IsNullOrEmpty(talisman))
                    Add(lines, "label", Id(id) + " talisman", data.GameData.Texts.Grammar.LiteralLabel(talisman));
            }
        }

        /// <summary>The fixed lines of UW.EXE (and a few of the port's) the engine-free code shows.</summary>
        private static void Fixed(DataImport data, List<Line> lines)
        {
            Add(lines, "fixed", "exploding book", UWExplodingBook.Message);
            Add(lines, "fixed", "not a spell", UWSpellCasting.NotASpellText);
            Add(lines, "fixed", "rune missing", UWSpellCasting.RuneMissingText);
            Add(lines, "fixed", "yes", UWYesNoQuestion.YesWord);
            Add(lines, "fixed", "no", UWYesNoQuestion.NoWord);
            Add(lines, "fixed", "unnamed item", UWItemMessages.UnnamedItem);
        }
    }
}
