using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// CLASS 11'S TREMOR AND GATE TRAVEL, PINNED: both
    /// games' casts on the fake world - Tremor on five seeds each, the second game's in a world of its own and in the Void,
    /// and Gate Travel with the moonstone on each shipped level of its game, on none and (the second game's levels hold none) one laid on its level 5 - and what reaches the world and
    /// the screen kept per case in Pins/class11-spells.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckClass11Pin(CheckContext context)
        {
            Check.Group("Class 11 (Tremor and Gate Travel of both games, on the fake world)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom before = Session.Random.Active;
            UWGameSession sessionBefore = Session;

            try
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    now["tremor uw1 seed " + seed] = TremorCase(seed, false, -1);
                    now["tremor uw2 seed " + seed] = TremorCase(seed, true, 1);
                    now["tremor uw2 void seed " + seed] = TremorCase(seed, true, 65);
                }

                if (context.Data != null)
                {
                    Session = context.Data.Session;

                    for (int level = 0; level <= context.Data.Session.World.Levels.Count + 1; level++)
                        now["gate uw1 moonstone level " + level.ToString("D2")] = GateCaseUw1(context.Data, level);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    Session = uw2.Session;

                    for (int level = 0; level <= uw2.Session.World.Levels.Count; level++)
                        now["gate uw2 moonstone level " + level.ToString("D2")] = GateCaseUw2(uw2, level);

                    // One shipped moonstone, inside a thing on level 3 at 34/16 (Obj_FindInMap looks into everything); one
                    // more laid on level 5 at 20/30.
                    UWTile tile = uw2.Session.World.Levels[4].GetTile(20, 30);
                    UWObject stone = new UWObject(UWObjectSpellRulesUw2.MoonstoneId) { TileX = 20, TileY = 30 };

                    tile.ObjectsInTile.Add(stone);
                    now["gate uw2 moonstone laid on level 05"] = GateCaseUw2(uw2, 5);
                    tile.ObjectsInTile.Remove(stone);
                }
            }
            finally
            {
                Session.Random.Use(before);
                Session = sessionBefore;
            }

            ComparePins(context, "class11-spells.txt", "class 11", now, key => key.Substring(0, key.IndexOf(' ', 7)));
        }

        /// <summary>One Tremor: the first game's cast, or the second game's on a level of that number (65 the Void).</summary>
        private string TremorCase(int seed, bool isUw2, int levelNumber)
        {
            FakeWorld world = CastWorld();

            if (levelNumber >= 0)
                world.Level.LevelNumber = levelNumber;

            Session.Random.Reseed(seed);

            bool cast = isUw2
                ? Session.ExtraSpellRulesUw2.Cast(UWExtraSpellRulesUw2.TremorSpell, 0,
                    new FakeSpellHostUw2(world, UWCastContext.ThePlayer, UWPlayerRecordUw2.NewWithoutSave()))
                : Session.MiscSpellRules.Cast(UWMiscSpellRules.TremorSpell, 0, new FakeSpellHost(world, UWCastContext.ThePlayer));

            return cast + " | " + string.Join("; ", world.Log) + " | " + string.Join("; ", world.Shown.Log) + " | r" + Session.Random.Next(1000);
        }

        private string GateCaseUw1(DataImport data, int level)
        {
            FakeWorld world = CastWorld();
            int before = Session.Story.MoonstoneLevel;

            try
            {
                Session.Story.MoonstoneLevel = level;

                bool cast = Session.MiscSpellRules.Cast(UWMiscSpellRules.GateTravelSpell, 0, new FakeSpellHost(world, UWCastContext.ThePlayer) { Data = data });

                return cast + " | " + string.Join("; ", world.Log) + " | " + string.Join("; ", world.Shown.Log);
            }
            finally
            {
                Session.Story.MoonstoneLevel = before;
            }
        }

        private string GateCaseUw2(DataImport data, int level)
        {
            FakeWorld world = CastWorld();
            UWPlayerRecordUw2 record = UWPlayerRecordUw2.NewWithoutSave();

            record.SetMoonstone(0, level);

            bool cast = Session.ExtraSpellRulesUw2.Cast(UWExtraSpellRulesUw2.GateTravelSpell, 0,
                new FakeSpellHostUw2(world, UWCastContext.ThePlayer, record) { Data = data });

            return cast + " | " + string.Join("; ", world.Log) + " | " + string.Join("; ", world.Shown.Log);
        }
    }
}
