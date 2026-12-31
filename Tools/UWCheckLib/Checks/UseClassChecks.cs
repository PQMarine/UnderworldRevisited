using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT A USE DOES, PINNED: for every item id, a plain thing of that id put through the first game's world-use
    /// classifier (UWUseDispatch), its use-mode target kind (UWItemTargetRules.Classify) with the action on each sort of
    /// target (OnTarget), the carried use's branch (UWUseDispatch.ClassifyCarried) and its body's row (UWItemUse.UseTable);
    /// and every object of every shipped level the same way, counted per id and answer. Kept in Pins/use-classes.txt. Both
    /// games' world use and carried use are UseObj's one dispatch (UWUseDispatch with the game's IUWUseVariant).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUseClasses(CheckContext context)
        {
            Check.Group("Use classes (every item id and every shipped object through the use classifiers)");

            if (context.Data == null)
            {
                Check.Fail("use classes: data", "not loaded");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            DataImport data = context.Data;

            UseClassesOfGame("uw1", data.Session.World.Levels, (obj, master) => UseClassesOf(data, obj), now);

            if (context.Uw2DataPath != null)
                UseClassesOfGame("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2).Session.World.Levels,
                    UseClassesOfUw2, now);

            ExpectBool("use classes: the levels hold classed objects", now.Keys.Any(key => key.StartsWith("uw1 levels", StringComparison.Ordinal))
                && (context.Uw2DataPath == null || now.Keys.Any(key => key.StartsWith("uw2 levels", StringComparison.Ordinal))), true);
            ComparePins(context, "use-classes.txt", "use classes", now, key => key.Substring(0, 3));
        }

        /// <summary>One game's answers: every item id as a plain thing, then every object of every level counted per id and
        /// answer (null answers counted as plain).</summary>
        private static void UseClassesOfGame(string game, IList<UWLevel> levels, Func<UWObject, List<UWObject>, string> answers,
            SortedDictionary<string, string> now)
        {
            for (int id = 0; id < UseClassIdCount; id++)
            {
                string answerText = answers(new UWObject((ushort)id), null);

                if (answerText != null)
                    now[game + " id 0x" + id.ToString("X3")] = answerText;
            }

            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            int plain = 0;

            foreach (UWLevel level in levels)
            {
                if (level == null || level.Masterlist == null)
                    continue;

                foreach (UWObject obj in level.Masterlist)
                {
                    if (obj == null)
                        continue;

                    string answerText = answers(obj, level.Masterlist);

                    if (answerText == null)
                    {
                        plain++;

                        continue;
                    }

                    string key = game + " levels 0x" + obj.ID.ToString("X3") + " " + answerText;

                    counts.TryGetValue(key, out int count);
                    counts[key] = count + 1;
                }
            }

            foreach (KeyValuePair<string, int> entry in counts)
                now[entry.Key] = entry.Value.ToString();

            now["~ " + game + " shipped objects without a use class"] = plain.ToString();
        }

        /// <summary>The second game's answers (UWUseDispatch, world and carried), null when both are Nothing with their
        /// tail.</summary>
        private static string UseClassesOfUw2(UWObject obj, List<UWObject> masterlist)
        {
            string world = WorldUseOf(obj, UWGameProfiles.Uw2);
            string carried = CarriedUseOf(obj, UWGameProfiles.Uw2);

            if (world == null && carried == null)
                return null;

            return "world " + (world ?? "Nothing") + " | carried " + (carried ?? "Nothing");
        }

        /// <summary>UseObj's dispatch from the pack (UWUseDispatch.ClassifyCarried): the branch, and "no tail"
        /// where the use trigger and the spell do not follow; null for a plain thing (Nothing with its tail).</summary>
        private static string CarriedUseOf(UWObject obj, IUWGameProfile game)
        {
            UWCarriedBranch branch = new UWUseDispatch(game).ClassifyCarried(obj, out bool tail);

            if (branch == UWCarriedBranch.Nothing && tail)
                return null;

            return branch + (tail ? "" : " no tail");
        }

        /// <summary>UseObj's dispatch from the world (UWUseDispatch): the branch, and "no tail" where the use
        /// trigger and the spell do not follow; null for a plain thing (Nothing with its tail).</summary>
        private static string WorldUseOf(UWObject obj, IUWGameProfile game)
        {
            UWUseBranch branch = new UWUseDispatch(game).Classify(obj, out bool tail);

            if (branch == UWUseBranch.Nothing && tail)
                return null;

            return branch + (tail ? "" : " no tail");
        }

        /// <summary>The item ids a thing can have (9 bits).</summary>
        private const int UseClassIdCount = 0x200;

        /// <summary>One thing's answers, null when every classifier answers none.</summary>
        private string UseClassesOf(DataImport data, UWObject obj)
        {
            string world = WorldUseOf(obj, UWGameProfiles.Uw1);
            string carried = CarriedUseOf(obj, UWGameProfiles.Uw1);
            UWItemTargetRules.TargetKind kind = Session.ItemTargetRules.Classify(obj, data);
            string row = UseRowOf(data, obj);

            if (world == null && carried == null && kind == UWItemTargetRules.TargetKind.None && row == "none")
                return null;

            string text = "world " + (world ?? "Nothing") + " | carried " + (carried ?? "Nothing") + " row " + row
                + " | target " + kind;

            if (kind != UWItemTargetRules.TargetKind.None)
            {
                foreach (UWItemTargetRules.TargetSort sort in Enum.GetValues(typeof(UWItemTargetRules.TargetSort)))
                    text += " " + sort + ":" + UWItemTargetRules.OnTarget(obj, sort);
            }

            return text;
        }
    }
}
