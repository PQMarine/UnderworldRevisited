using System;
using System.Collections.Generic;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERY ENGLISH LOOK SENTENCE, PINNED: the look catalog
    /// (Tools/Shared/UWLookCatalog - names, items over quality, count, owner and detail, the
    /// enchantments and charges, identify_inv, creatures, scenery and doors, walls, keys and bones,
    /// the nine levels' objects) hashed per family against Pins/look-strings.txt. English stays
    /// byte-exact: a changed sentence shows as a changed family. Only hashes and counts
    /// are kept, no text of the game.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLookCatalog(CheckContext context)
        {
            Check.Group("Look catalog (every English look sentence, hashed per family)");

            if (context.Data == null)
            {
                Check.Fail("look catalog: data", "not loaded");

                return;
            }

            List<UWLookCatalog.Line> lines = UWLookCatalog.Build(context.Data);
            SortedDictionary<string, string> now = UWLookCatalog.Hashes(lines);

            ExpectBool("look catalog: every family has lines", now.Count == UWLookCatalog.Families.Length, true);
            ComparePins(context, "look-strings.txt", "look sentences", now, family => "families (" + lines.Count + " sentences)");
        }
    }
}
