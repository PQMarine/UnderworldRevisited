using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// CLASS 11'S TREMOR AND GATE TRAVEL, PINNED (cleanup plan 2 phase B step 11, its second cluster, 2026-11-29): both
    /// games' casts on the fake world - Tremor on five seeds each, the second game's in a world of its own and in the Void,
    /// and Gate Travel with the moonstone on each shipped level of its game, on none and (the second game's levels hold none) one laid on its level 5 - and what reaches the world and
    /// the screen kept per case in Pins/class11-spells.txt. Recorded before the two games' line copies were merged.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckClass11Pin(CheckContext pOContext)
        {
            Check.Group("Class 11 (Tremor and Gate Travel of both games, on the fake world)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom lIBefore = UWRandom.Source;
            UWGameSession lOSessionBefore = UWGameSession.Current;

            try
            {
                for (int liSeed = 1; liSeed <= 5; liSeed++)
                {
                    lONow["tremor uw1 seed " + liSeed] = fTremorCase(liSeed, false, -1);
                    lONow["tremor uw2 seed " + liSeed] = fTremorCase(liSeed, true, 1);
                    lONow["tremor uw2 void seed " + liSeed] = fTremorCase(liSeed, true, 65);
                }

                if (pOContext.Data != null)
                {
                    UWGameSession.MakeCurrent(pOContext.Data.Session);

                    for (int liLevel = 0; liLevel <= pOContext.Data.Levels.Count + 1; liLevel++)
                        lONow["gate uw1 moonstone level " + liLevel.ToString("D2")] = fGateCaseUw1(pOContext.Data, liLevel);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    UWGameSession.MakeCurrent(lOUw2.Session);

                    for (int liLevel = 0; liLevel <= lOUw2.Levels.Count; liLevel++)
                        lONow["gate uw2 moonstone level " + liLevel.ToString("D2")] = fGateCaseUw2(lOUw2, liLevel);

                    // The shipped levels hold no moonstone (the player carries it): one laid on level 5 at 20/30.
                    UWTile lOTile = lOUw2.Levels[4].GetTile(20, 30);
                    UWObject lOStone = new UWObject(UWObjectSpellRulesUw2.MoonstoneId) { TileX = 20, TileY = 30 };

                    lOTile.ObjectsInTile.Add(lOStone);
                    lONow["gate uw2 moonstone laid on level 05"] = fGateCaseUw2(lOUw2, 5);
                    lOTile.ObjectsInTile.Remove(lOStone);
                }
            }
            finally
            {
                UWRandom.Use(lIBefore);
                UWGameSession.MakeCurrent(lOSessionBefore);
            }

            fComparePins(pOContext, "class11-spells.txt", "class 11", lONow, psKey => psKey.Substring(0, psKey.IndexOf(' ', 7)));
        }

        /// <summary>One Tremor: the first game's cast, or the second game's on a level of that number (65 the Void).</summary>
        private static string fTremorCase(int piSeed, bool pbUw2, int piLevelNumber)
        {
            FakeWorld lOWorld = fCastWorld();

            if (piLevelNumber >= 0)
                lOWorld.Level.LevelNumber = piLevelNumber;

            UWRandom.UseSeed(piSeed);

            bool lbCast = pbUw2
                ? UWExtraSpellRulesUw2.Cast(UWExtraSpellRulesUw2.TremorSpell, 0,
                    new FakeSpellHostUw2(lOWorld, UWCastContext.ThePlayer, UWPlayerRecordUw2.NewWithoutSave()))
                : UWMiscSpellRules.Cast(UWMiscSpellRules.TremorSpell, 0, new FakeSpellHost(lOWorld, UWCastContext.ThePlayer));

            return lbCast + " | " + string.Join("; ", lOWorld.Log) + " | " + string.Join("; ", lOWorld.Shown.Log) + " | r" + UWRandom.Next(1000);
        }

        private static string fGateCaseUw1(DataImport pOData, int piLevel)
        {
            FakeWorld lOWorld = fCastWorld();
            int liBefore = UWGameFlags.MoonstoneLevel;

            try
            {
                UWGameFlags.MoonstoneLevel = piLevel;

                bool lbCast = UWMiscSpellRules.Cast(UWMiscSpellRules.GateTravelSpell, 0, new FakeSpellHost(lOWorld, UWCastContext.ThePlayer) { Data = pOData });

                return lbCast + " | " + string.Join("; ", lOWorld.Log) + " | " + string.Join("; ", lOWorld.Shown.Log);
            }
            finally
            {
                UWGameFlags.MoonstoneLevel = liBefore;
            }
        }

        private static string fGateCaseUw2(DataImport pOData, int piLevel)
        {
            FakeWorld lOWorld = fCastWorld();
            UWPlayerFile lORecord = UWPlayerRecordUw2.NewWithoutSave();

            UWPlayerRecordUw2.SetMoonstone(lORecord, 0, piLevel);

            bool lbCast = UWExtraSpellRulesUw2.Cast(UWExtraSpellRulesUw2.GateTravelSpell, 0,
                new FakeSpellHostUw2(lOWorld, UWCastContext.ThePlayer, lORecord) { Data = pOData });

            return lbCast + " | " + string.Join("; ", lOWorld.Log) + " | " + string.Join("; ", lOWorld.Shown.Log);
        }
    }
}
