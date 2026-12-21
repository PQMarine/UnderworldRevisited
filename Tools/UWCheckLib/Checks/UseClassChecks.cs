using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT A USE DOES, PINNED (cleanup plan 2 phase E2, E7-0, 2026-12-10; the safety net before the use paths of both
    /// games become one): for every item id, a plain thing of that id put through the first game's world-use classifier
    /// (UWUseDispatch, G-f3e-2; UWWorldUseRules.Classify until then), its use-mode target kind (UWItemTargetRules.Classify) with the action on each sort of
    /// target (OnTarget), the carried use's branch (UWUseDispatch.ClassifyCarried, G-f3e-3a) and its body's row
    /// (UWItemUse.UseTable); and every object of every shipped level the same way, counted per id and answer. Kept in
    /// Pins/use-classes.txt, so the steps that move the use (E7a-f) keep every answer. The second game's classifiers
    /// (UWWorldUseRulesUw2, UWCarriedUseRulesUw2) joined with E7a; since G-f3e-2 both games' world use and since G-f3e-3a
    /// their carried use are UseObj's one dispatch (UWUseDispatch with the game's IUWUseVariant).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckUseClasses(CheckContext pOContext)
        {
            Check.Group("Use classes (every item id and every shipped object through the use classifiers)");

            if (pOContext.Data == null)
            {
                Check.Fail("use classes: data", "not loaded");

                return;
            }

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            DataImport lOData = pOContext.Data;

            fUseClassesOfGame("uw1", lOData.Levels, (pOThing, pOMaster) => fUseClassesOf(lOData, pOThing), lONow);

            if (pOContext.Uw2DataPath != null)
                fUseClassesOfGame("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2).Levels,
                    fUseClassesOfUw2, lONow);

            fExpectBool("use classes: the levels hold classed objects", lONow.Keys.Any(psKey => psKey.StartsWith("uw1 levels", StringComparison.Ordinal))
                && (pOContext.Uw2DataPath == null || lONow.Keys.Any(psKey => psKey.StartsWith("uw2 levels", StringComparison.Ordinal))), true);
            fComparePins(pOContext, "use-classes.txt", "use classes", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>One game's answers: every item id as a plain thing, then every object of every level counted per id and
        /// answer (null answers counted as plain).</summary>
        private static void fUseClassesOfGame(string psGame, IList<UWLevel> pOLevels, Func<UWObject, List<UWObject>, string> pOAnswers,
            SortedDictionary<string, string> pONow)
        {
            for (int liId = 0; liId < UseClassIdCount; liId++)
            {
                string lsAnswers = pOAnswers(new UWObject((ushort)liId), null);

                if (lsAnswers != null)
                    pONow[psGame + " id 0x" + liId.ToString("X3")] = lsAnswers;
            }

            Dictionary<string, int> lOCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int liPlain = 0;

            foreach (UWLevel lOLevel in pOLevels)
            {
                if (lOLevel == null || lOLevel.Masterlist == null)
                    continue;

                foreach (UWObject lOThing in lOLevel.Masterlist)
                {
                    if (lOThing == null)
                        continue;

                    string lsAnswers = pOAnswers(lOThing, lOLevel.Masterlist);

                    if (lsAnswers == null)
                    {
                        liPlain++;

                        continue;
                    }

                    string lsKey = psGame + " levels 0x" + lOThing.ID.ToString("X3") + " " + lsAnswers;

                    lOCounts.TryGetValue(lsKey, out int liCount);
                    lOCounts[lsKey] = liCount + 1;
                }
            }

            foreach (KeyValuePair<string, int> lOEntry in lOCounts)
                pONow[lOEntry.Key] = lOEntry.Value.ToString();

            pONow["~ " + psGame + " shipped objects without a use class"] = liPlain.ToString();
        }

        /// <summary>The second game's answers (UWUseDispatch, the world's since G-f3e-2, the carried since G-f3e-3a), null when
        /// both are Nothing with their tail.</summary>
        private static string fUseClassesOfUw2(UWObject pOThing, List<UWObject> pOMasterlist)
        {
            string lsWorld = fWorldUseOf(pOThing, UWGameProfiles.Uw2.Use);
            string lsCarried = fCarriedUseOf(pOThing, UWGameProfiles.Uw2.Use);

            if (lsWorld == null && lsCarried == null)
                return null;

            return "world " + (lsWorld ?? "Nothing") + " | carried " + (lsCarried ?? "Nothing");
        }

        /// <summary>UseObj's dispatch from the pack (UWUseDispatch.ClassifyCarried, G-f3e-3a): the branch, and "no tail"
        /// where the use trigger and the spell do not follow; null for a plain thing (Nothing with its tail).</summary>
        private static string fCarriedUseOf(UWObject pOThing, IUWUseVariant pIUse)
        {
            UWCarriedBranch leBranch = UWUseDispatch.ClassifyCarried(pOThing, pIUse, out bool lbTail);

            if (leBranch == UWCarriedBranch.Nothing && lbTail)
                return null;

            return leBranch + (lbTail ? "" : " no tail");
        }

        /// <summary>UseObj's dispatch from the world (UWUseDispatch, G-f3e-2): the branch, and "no tail" where the use
        /// trigger and the spell do not follow; null for a plain thing (Nothing with its tail).</summary>
        private static string fWorldUseOf(UWObject pOThing, IUWUseVariant pIUse)
        {
            UWUseBranch leBranch = UWUseDispatch.Classify(pOThing, pIUse, out bool lbTail);

            if (leBranch == UWUseBranch.Nothing && lbTail)
                return null;

            return leBranch + (lbTail ? "" : " no tail");
        }

        /// <summary>The item ids a thing can have (9 bits).</summary>
        private const int UseClassIdCount = 0x200;

        /// <summary>One thing's answers, null when every classifier answers none.</summary>
        private static string fUseClassesOf(DataImport pOData, UWObject pOThing)
        {
            string lsWorld = fWorldUseOf(pOThing, UWGameProfiles.Uw1.Use);
            string lsCarried = fCarriedUseOf(pOThing, UWGameProfiles.Uw1.Use);
            UWItemTargetRules.TargetKind leKind = UWItemTargetRules.Classify(pOThing, pOData);
            string lsRow = fUseRowOf(pOData, pOThing);

            if (lsWorld == null && lsCarried == null && leKind == UWItemTargetRules.TargetKind.None && lsRow == "none")
                return null;

            string lsText = "world " + (lsWorld ?? "Nothing") + " | carried " + (lsCarried ?? "Nothing") + " row " + lsRow
                + " | target " + leKind;

            if (leKind != UWItemTargetRules.TargetKind.None)
            {
                foreach (UWItemTargetRules.TargetSort leSort in Enum.GetValues(typeof(UWItemTargetRules.TargetSort)))
                    lsText += " " + leSort + ":" + UWItemTargetRules.OnTarget(pOThing, leSort);
            }

            return lsText;
        }
    }
}
