using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ITEM SPELL DECODE, PINNED: every object of the shipped levels of both games, put through
    /// each way a thing's spell is read - the spell object found, the rune spell and the item class
    /// spell an item casts, the enchantment's classes, and decode_obj_spell with its roll on one
    /// seed - and the answers kept per object in Pins/item-spell-decode.txt. Objects with no spell
    /// anywhere are counted, not listed.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckItemSpellDecode(CheckContext context)
        {
            Check.Group("Item spell decode (every shipped object of both games through each reading of its spell)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int plain = 0;

            if (context.Data == null)
            {
                Check.Fail("item spell decode: data", "not loaded");

                return;
            }

            plain += DecodeLevels("uw1", context.Data.Session.World.Levels, now);

            if (context.Uw2DataPath != null)
                plain += DecodeLevels("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2).Session.World.Levels, now);

            now["~ objects with no spell"] = plain.ToString();
            ExpectBool("item spell decode: both games read", context.Uw2DataPath == null || now.Count > 2, true);
            ComparePins(context, "item-spell-decode.txt", "item spell decode", now, key => key.Substring(0, 3));
        }

        /// <summary>The answers of every object of the levels with a spell anywhere; the count of those without.</summary>
        private int DecodeLevels(string game, IList<UWLevel> levels, SortedDictionary<string, string> now)
        {
            int plain = 0;
            IUWRandom before = Session.Random.Active;

            try
            {
                for (int levelIndex = 0; levelIndex < levels.Count; levelIndex++)
                {
                    UWLevel level = levels[levelIndex];

                    if (level == null || level.Masterlist == null)
                        continue;

                    List<UWObject> list = level.Masterlist;

                    for (int at = 0; at < list.Count; at++)
                    {
                        UWObject obj = list[at];

                        // A trap or trigger has no contents, its link names what it works on.
                        if (obj == null || UWObjectIds.Major(obj.ID) == UWObjectMechanics.TrapMajorClass)
                            continue;

                        string answers = DecodeAnswers(obj, list, (levelIndex * 1024) + at);

                        if (answers == null)
                            plain++;
                        else
                            now[game + " L" + (levelIndex + 1).ToString("D2") + " #" + at.ToString("D4") + " 0x" + obj.ID.ToString("X3")] = answers;
                    }
                }
            }
            finally
            {
                Session.Random.Use(before);
            }

            return plain;
        }

        /// <summary>One object's answers, null when none of the readings finds a spell.</summary>
        private string DecodeAnswers(UWObject obj, List<UWObject> list, int seed)
        {
            UWObject found = Session.ObjectMechanics.FindSpellObject(obj);
            int rune = Session.ObjectMechanics.GetObjectSpellIndex(obj, out int charges);
            bool hasClassSpell = Session.ObjectMechanics.TryGetItemClassSpell(obj, out int classMajor, out int classMinor);

            Session.Random.Reseed(seed);
            bool enchant = Session.ObjectMechanics.TryGetEnchantmentClass(obj, out int enchantMajor, out int enchantMinor);
            int afterEnchant = Session.Random.Next(1000);

            Session.Random.Reseed(seed);
            bool decode = Session.ObjectMechanics.TryDecodeSpell(obj, false, out UWObject decoded, out int major, out int effect, out bool onUse);
            int afterDecode = Session.Random.Next(1000);

            UWObject chained = UWObjectMechanics.FindChainedSpellObject(obj);

            if (found == null && rune < 0 && !hasClassSpell && !enchant && !decode && chained == null)
                return null;

            StringBuilder text = new StringBuilder();

            text.Append("find ").Append(SpellPlace(found, obj, list));
            text.Append(" | rune ").Append(rune).Append('/').Append(charges);
            text.Append(" | class ").Append(hasClassSpell ? classMajor + "/" + classMinor : "-");
            text.Append(" | enchant ").Append(enchant ? enchantMajor + "/" + enchantMinor : "-").Append(" r").Append(afterEnchant);
            text.Append(" | decode ").Append(decode ? SpellPlace(decoded, obj, list) + " " + major + "/" + effect + (onUse ? " use" : " worn") : "-")
                .Append(" r").Append(afterDecode);
            text.Append(" | chain ").Append(SpellPlace(chained, obj, list));

            return text.ToString();
        }

        private static string SpellPlace(UWObject spell, UWObject obj, List<UWObject> list)
        {
            if (spell == null)
                return "-";

            return spell == obj ? "self" : "#" + list.IndexOf(spell);
        }
    }
}
