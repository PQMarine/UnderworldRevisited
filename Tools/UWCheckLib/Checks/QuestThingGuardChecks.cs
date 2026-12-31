using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE QUEST THINGS THE ORIGINAL FORGOT TO PROTECT (UWQuestThingGuard, under "Fix bugs of the original"): on the second
    /// game's own level 34 the delgnigzator lies without the bit, and is the only one of its kind in the game; protected it takes
    /// no blow and does not sink, without the fix it breaks. A carried one inside a bag is found; other kinds and the first
    /// game's things stay as they are.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckQuestThingGuard(CheckContext context)
        {
            Check.Group("Quest things the original forgot to protect (UWQuestThingGuard)");

            if (context.Uw2DataPath == null)
            {
                Check.Pass("quest things: uw2", "no second game here: skipped");
                return;
            }

            DataImport data = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);
            UWGameSession session = data.Session;
            UWCommonObjectProperties common = data.GameData.CommonObjectProperties;
            List<UWObject> found = new List<UWObject>();
            UWLevel home = null;

            foreach (UWLevel level in session.World.Levels)
                foreach (UWObject item in UWObjectLimitRules.LyingObjects(level))
                    if (item.ID == UWObjectVariantUw2.Delgnigzator)
                    {
                        found.Add(item);
                        home = level;
                    }

            Check.Int("quest things: one delgnigzator in the game", found.Count, 1);
            Check.Int("quest things: ... on level 34", home != null ? home.LevelNumber : 0, 34);

            if (found.Count != 1)
                return;

            UWObject only = found[0];

            session.Rules.Deviations.QuestThingsProtected = false;
            session.QuestThingGuard.ProtectIn(home);
            Check.Bool("quest things: the original leaves it unprotected", only.DoorDirection, false);
            Check.Bool("quest things: ... and breakable", Breaks(session, common, only), true);

            session.Rules.Deviations.QuestThingsProtected = true;
            session.QuestThingGuard.ProtectIn(home);
            Check.Bool("quest things: ours protects it", only.DoorDirection, true);
            Check.Bool("quest things: ... no blow breaks it", Breaks(session, common, only), false);
            Check.Bool("quest things: ... no water or lava takes it",
                UWObjectLimitRules.IsTenacious(only, UWLiquidCulling.RangeBase + UWLiquidCulling.RangeDice, common), true);

            // The two ways in play: the level's build, and a carried thing on arrival.
            only.DoorDirection = false;
            Check.Bool("quest things: level 34 built", session.LevelBuild.Build(data, home.LevelNumber - 1), true);
            Check.Bool("quest things: ... protects what lies there", only.DoorDirection, true);

            UWObject carried = new UWObject(UWObjectVariantUw2.AltarasRod);

            session.World.Edit.ArriveInLevel(new List<UWObject> { carried }, 1, 32, 32);
            Check.Bool("quest things: ... and what arrives there with the player", carried.DoorDirection, true);

            UWObject bag = new UWObject(0x80);
            UWObject rod = new UWObject(UWObjectVariantUw2.AltarasRod);
            UWObject amethyst = new UWObject(0x117);

            bag.Contents.Add(rod);
            bag.Contents.Add(amethyst);
            Check.Bool("quest things: Altara's rod breaks without the bit", Breaks(session, common, rod), true);
            session.QuestThingGuard.ProtectCarried(new[] { bag });
            Check.Bool("quest things: ... carried in a bag it is protected, the bag and the plain rod beside it are not",
                rod.DoorDirection && !bag.DoorDirection && !amethyst.DoorDirection, true);

            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWObject same = new UWObject(UWObjectVariantUw2.AltarasRod);

            first.QuestThingGuard.Protect(same);
            Check.Bool("quest things: the first game's thing of that number stays as it is", same.DoorDirection, false);
        }

        /// <summary>Whether a blow of 200 breaks the thing.</summary>
        private static bool Breaks(UWGameSession session, UWCommonObjectProperties common, UWObject item)
        {
            return common.TryGet(item.ID, out UWCommonObjectProperties.Entry entry)
                && session.ObjectDamageRules.Wear(40, 200, entry.QualityClass, session.ObjectDamageRules.IsProtected(item), out _);
        }
    }
}
