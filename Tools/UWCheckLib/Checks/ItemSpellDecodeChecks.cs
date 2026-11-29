using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ITEM SPELL DECODE, PINNED (cleanup plan 2 phase B step 11, its first cluster, 2026-11-29): every object of the
    /// shipped levels of both games, put through each way a thing's spell is read - the spell object found, the rune spell
    /// and the item class spell an item casts, the enchantment's classes, and decode_obj_spell with its roll on one seed -
    /// and the answers kept per object in Pins/item-spell-decode.txt. Recorded before the copies were merged into one
    /// decoder, so the merge keeps every answer. Objects with no spell anywhere are counted, not listed.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckItemSpellDecode(CheckContext pOContext)
        {
            Check.Group("Item spell decode (every shipped object of both games through each reading of its spell)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int liPlain = 0;

            if (pOContext.Data == null)
            {
                Check.Fail("item spell decode: data", "not loaded");

                return;
            }

            liPlain += fDecodeLevels("uw1", pOContext.Data.Levels, lONow);

            if (pOContext.Uw2DataPath != null)
                liPlain += fDecodeLevels("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2).Levels, lONow);

            lONow["~ objects with no spell"] = liPlain.ToString();
            fExpectBool("item spell decode: both games read", pOContext.Uw2DataPath == null || lONow.Count > 2, true);
            fComparePins(pOContext, "item-spell-decode.txt", "item spell decode", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>The answers of every object of the levels with a spell anywhere; the count of those without.</summary>
        private static int fDecodeLevels(string psGame, IList<UWLevel> pOLevels, SortedDictionary<string, string> pONow)
        {
            int liPlain = 0;
            IUWRandom lIBefore = UWRandom.Source;

            try
            {
                for (int liLevel = 0; liLevel < pOLevels.Count; liLevel++)
                {
                    UWLevel lOLevel = pOLevels[liLevel];

                    if (lOLevel == null || lOLevel.Masterlist == null)
                        continue;

                    List<UWObject> lOList = lOLevel.Masterlist;

                    for (int liAt = 0; liAt < lOList.Count; liAt++)
                    {
                        UWObject lOThing = lOList[liAt];

                        if (lOThing == null)
                            continue;

                        string lsAnswers = fDecodeAnswers(lOThing, lOList, (liLevel * 1024) + liAt);

                        if (lsAnswers == null)
                            liPlain++;
                        else
                            pONow[psGame + " L" + (liLevel + 1).ToString("D2") + " #" + liAt.ToString("D4") + " 0x" + lOThing.ID.ToString("X3")] = lsAnswers;
                    }
                }
            }
            finally
            {
                UWRandom.Use(lIBefore);
            }

            return liPlain;
        }

        /// <summary>One object's answers, null when none of the readings finds a spell.</summary>
        private static string fDecodeAnswers(UWObject pOThing, List<UWObject> pOList, int piSeed)
        {
            UWObject lOFound = UWObjectMechanics.FindSpellObject(pOThing, pOList);
            int liRune = UWObjectMechanics.GetObjectSpellIndex(pOThing, pOList, out int liCharges);
            bool lbClass = UWObjectMechanics.TryGetItemClassSpell(pOThing, pOList, out int liClassMajor, out int liClassMinor);

            UWRandom.UseSeed(piSeed);
            bool lbEnchant = UWObjectMechanics.TryGetEnchantmentClass(pOThing, pOList, out int liEnchantMajor, out int liEnchantMinor);
            int liAfterEnchant = UWRandom.Next(1000);

            UWRandom.UseSeed(piSeed);
            bool lbDecode = UWObjectMechanics.TryDecodeSpell(pOThing, pOList, false, out UWObject lODecoded, out int liMajor, out int liEffect, out bool lbOnUse);
            int liAfterDecode = UWRandom.Next(1000);

            UWObject lOChained = UWObjectMechanics.FindChainedSpellObject(pOThing, pOList);

            if (lOFound == null && liRune < 0 && !lbClass && !lbEnchant && !lbDecode && lOChained == null)
                return null;

            StringBuilder lOText = new StringBuilder();

            lOText.Append("find ").Append(fSpellPlace(lOFound, pOThing, pOList));
            lOText.Append(" | rune ").Append(liRune).Append('/').Append(liCharges);
            lOText.Append(" | class ").Append(lbClass ? liClassMajor + "/" + liClassMinor : "-");
            lOText.Append(" | enchant ").Append(lbEnchant ? liEnchantMajor + "/" + liEnchantMinor : "-").Append(" r").Append(liAfterEnchant);
            lOText.Append(" | decode ").Append(lbDecode ? fSpellPlace(lODecoded, pOThing, pOList) + " " + liMajor + "/" + liEffect + (lbOnUse ? " use" : " worn") : "-")
                .Append(" r").Append(liAfterDecode);
            lOText.Append(" | chain ").Append(fSpellPlace(lOChained, pOThing, pOList));

            return lOText.ToString();
        }

        private static string fSpellPlace(UWObject pOSpell, UWObject pOThing, List<UWObject> pOList)
        {
            if (pOSpell == null)
                return "-";

            return pOSpell == pOThing ? "self" : "#" + pOList.IndexOf(pOSpell);
        }
    }
}
