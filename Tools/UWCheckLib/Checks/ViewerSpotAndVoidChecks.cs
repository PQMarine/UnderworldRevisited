using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE VIEWER'S SPOT AND THE VOID IN THE CORE (cleanup plan 2, phase G step G-b7, 2026-12-18): the spot 0x0B eighths ahead
    /// of the player (UWViewerSpotRules) with go_fish's water and plant_seed's soil on every open tile's centre of every level
    /// of both games, eight headings, pinned in Pins/viewer-spot.txt; the first game's cast from a shore and away from it,
    /// a silver seed planted from the motion core's player, planted again from there, on the Void's level; punt_void's order
    /// and record on a second game's file; the sleep trap's how.
    /// Re-record with --only ViewerSpotAndVoid --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private const int ViewerSpotSeed = 0xF15;

        /// <summary>The fisher's carrying limit in tenths of a stone, so a bite can be a catch.</summary>
        private const int FisherMaxWeight = 300;

        /// <summary>What punt_void asks of the engine, logged.</summary>
        private sealed class LoggingVoidHost : IUWVoidHost, IUWMusicDirector
        {
            public readonly List<string> Log;

            public LoggingVoidHost(List<string> pOLog)
            {
                Log = pOLog;
            }

            public void DropCursorThing() { Log.Add("drop"); }

            public void Say(string psLine) { Log.Add("say " + psLine); }

            public IUWMusicDirector Music => this;

            public int CurrentTheme => 0;

            public int NewTheme => 0;

            public void Reset() { }

            public void Request(int piTheme) { Log.Add("music " + piTheme); }

            public void MarkCombat() { }

            public void WeaponDrawn(bool pbDrawn) { }

            public void PlayerDamaged(int piCurrentHealth, int piMaxHealth, bool pbByPlayer) { }

            public void SceneStarted(bool pbMenuComes) { }

            public void LevelChanged(bool pbFightDrawn) { }

            public void MainMenuShown() { }

            public void MainMenuHidden() { }

            public void Tick() { }
        }

        private static void fCheckViewerSpotAndVoid(CheckContext pOContext)
        {
            Check.Group("ViewerSpotAndVoid (phase G step G-b7: the spot ahead, fishing, planting, punt_void, the sleep trap)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                // move_along's directions: 0 is +y, 0x40 is +x, 0x80 is -y, 0xC0 is -x (the circle in 256ths).
                UWTilePos lOFrom = new UWTilePos(100, 100);
                string lsAhead = string.Join(" ", new[] { 0, 0x40, 0x80, 0xC0 }.Select(liHeading =>
                {
                    UWTilePos lOAt = UWViewerSpotRules.Ahead(lOFrom, liHeading);

                    return lOAt.X + "," + lOAt.Y;
                }));

                Check.Str("viewer spot: 0x0B eighths ahead of 100,100 at north, east, south, west", lsAhead, "100,111 111,100 100,89 89,100");

                // go_fish's height: water as high as the feet's step is fished, a step above is not, water of height 0 never.
                Check.Str("viewer spot: the water's height against the feet (steps 3/3, 3/4, 2/0, 0/0)",
                    UWFishingRules.WaterLowEnough(3, 3) + " " + UWFishingRules.WaterLowEnough(3, 4) + " " + UWFishingRules.WaterLowEnough(2, 0)
                    + " " + UWFishingRules.WaterLowEnough(0, 0), "True False False False");

                // The sleep trap's how (player_sleep(owner)).
                StringBuilder lOHow = new StringBuilder();

                for (int liHow = 0; liHow < 4; liHow++)
                {
                    UWSleepRules.TrapSleep(liHow, out bool lbBedroll, out bool lbBed);
                    lOHow.Append(lbBed ? "bed" : lbBedroll ? "bedroll" : "ground").Append(liHow < 3 ? " " : "");
                }

                Check.Str("viewer spot: the sleep trap's how 0 to 3", lOHow.ToString(), "ground bedroll bed ground");

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fViewerSpotSweep("uw1", pOContext.Data, lONow);

                    DataImport lOData = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);

                    fViewerSpotFishing(lOData, lONow);
                    fViewerSpotPlanting(lOData, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    fViewerSpotSweep("uw2", lOUw2, lONow);
                    fViewerSpotPuntVoid(lOUw2);
                }
                else
                    Check.Pass("viewer spot: uw2", "no second game here: skipped");

                fComparePins(pOContext, "viewer-spot.txt", "viewer spot", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>From the centre of every tile that is not solid, eight headings, the feet on its floor: the spot's tile
        /// is water to fish (W), soil to plant (R), both (B) or neither (-).</summary>
        private static void fViewerSpotSweep(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liSpots = 0;
            int liWater = 0;
            int liSoil = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                StringBuilder lOText = new StringBuilder();
                int liLevelSpots = 0;
                int liLevelWater = 0;
                int liLevelSoil = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int liFeet = UWSilverTreeRules.PlantZ(lOTile);

                        for (int liHeading = 0; liHeading < 0x100; liHeading += 0x20)
                        {
                            UWTilePos lOAt = UWViewerSpotRules.Ahead(new UWTilePos((liX << 3) + 4, (liY << 3) + 4), liHeading);
                            bool lbWater = UWFishingRules.WaterAt(pOData, lOLevel, lOAt, liFeet);
                            bool lbSoil = lOAt.X >= 0 && lOAt.Y >= 0 && UWSilverTreeRules.CanTakeRoot(lOLevel, new UWTilePos(lOAt.X >> 3, lOAt.Y >> 3));

                            liLevelSpots++;
                            liLevelWater += lbWater ? 1 : 0;
                            liLevelSoil += lbSoil ? 1 : 0;
                            lOText.Append(lbWater && lbSoil ? 'B' : lbWater ? 'W' : lbSoil ? 'R' : '-');
                        }
                    }
                }

                liSpots += liLevelSpots;
                liWater += liLevelWater;
                liSoil += liLevelSoil;
                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} spots, {1} water, {2} soil, {3}",
                    liLevelSpots, liLevelWater, liLevelSoil, fGoldenHash(lOText.ToString()));
            }

            Check.Pass("viewer spot: " + psGame + " sweep", liSpots + " spots, " + liWater + " fish, " + liSoil + " plant");
        }

        /// <summary>The first game's cast on level 1 (then the next levels until a shore is found): from a flat open tile's
        /// centre facing water of a fishable height, ten casts by a fixed seed; facing the other way, not there.</summary>
        private static void fViewerSpotFishing(DataImport pOData, SortedDictionary<string, string> pONow)
        {
            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                for (int liAt = 0; lOLevel != null && liAt < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis; liAt++)
                {
                    int liX = liAt % UWWorldScale.TilesPerAxis;
                    int liY = liAt / UWWorldScale.TilesPerAxis;
                    UWTile lOTile = lOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.TileType != UWTile.TileTypeEnum.open || pOData.Terrain.IsWaterFloor(lOTile.TextureFloor))
                        continue;

                    for (int liHeading = 0; liHeading < 0x100; liHeading += 0x40)
                    {
                        UWTilePos lOFrom = new UWTilePos((liX << 3) + 4, (liY << 3) + 4);
                        UWTilePos lOBack = UWViewerSpotRules.Ahead(lOFrom, liHeading + 0x80);
                        UWTile lOBackTile = lOBack.X >= 0 && lOBack.Y >= 0 ? lOLevel.GetTile(lOBack.X >> 3, lOBack.Y >> 3) : null;

                        if (!UWFishingRules.WaterAt(pOData, lOLevel, UWViewerSpotRules.Ahead(lOFrom, liHeading), UWSilverTreeRules.PlantZ(lOTile))
                            || (lOBackTile != null && lOBackTile.TileType != UWTile.TileTypeEnum.solid && pOData.Terrain.IsWaterFloor(lOBackTile.TextureFloor)))
                            continue;

                        StrikeRig lORig = fStrikeRig(pOData, lOLevel, UWGame.Uw1);
                        FakeWorld lOWorld = lORig.Fixture.Fake;

                        lOWorld.LevelIndex = liLevel;

                        UWPlayerFile lOFisher = pOData.Session.PlayerState.Record.File;

                        if (lOFisher != null && lOFisher.Game == UWGame.Uw1)
                            UWBinary.Write16(lOFisher.Record, UWPlayerRecord.MaxWeightOffset, FisherMaxWeight);

                        fStandAt(lORig, lOFrom.X, lOFrom.Y, liHeading);
                        UWGameSession.MakeCurrent(lORig.Fixture.Session);
                        UWRandom.UseSeed(ViewerSpotSeed);

                        StringBuilder lOCasts = new StringBuilder();
                        int liCaught = 0;

                        for (int liCast = 0; liCast < 10; liCast++)
                        {
                            UWFishingRules.CastOutcome leOutcome = UWFishingRules.Cast(lOWorld, lORig.Inventory, 0, out UWObject lOFish);

                            lOCasts.Append(leOutcome).Append(liCast < 9 ? " " : "");

                            if (leOutcome == UWFishingRules.CastOutcome.Caught)
                            {
                                liCaught++;
                                Check.Bool("viewer spot: uw1 the caught fish is 0xB6 of quality 0x3F, spawned",
                                    lOFish != null && lOFish.ID == UWFishingRules.FishObjectId && lOFish.Quality == UWFishingRules.CaughtFishQuality
                                    && lOFish.WasSpawned, true);
                            }
                        }

                        string lsWhere = "level " + (liLevel + 1) + ", " + liX + "/" + liY + " heading 0x" + liHeading.ToString("X");

                        Check.Bool("viewer spot: uw1 casts at the water from " + lsWhere + " are never 'not there' (" + lOCasts + ")",
                            !lOCasts.ToString().Contains("NotThere"), true);

                        fStandAt(lORig, lOFrom.X, lOFrom.Y, liHeading + 0x80);

                        UWFishingRules.CastOutcome leAway = UWFishingRules.Cast(lOWorld, lORig.Inventory, 0, out _);

                        Check.Str("viewer spot: uw1 a cast turned away from the water is not there", leAway.ToString(), "NotThere");

                        pONow["uw1 case fishing"] = lsWhere + ": " + lOCasts + " | away " + leAway + " | caught " + liCaught;

                        return;
                    }
                }
            }

            Check.Fail("viewer spot: uw1 a shore to fish from", "none found");
        }

        /// <summary>The first game's seed on level 1: from 11 eighths south of a soil tile's centre facing north, the tree at
        /// that centre eighth, on the floor, tenacious, the level stored; again from there (can_place's answer pinned); on
        /// the Void's level it vanishes.</summary>
        private static void fViewerSpotPlanting(DataImport pOData, SortedDictionary<string, string> pONow)
        {
            UWLevel lOLevel = pOData.Levels[0];

            for (int liY = 2; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);
                    UWTile lOStand = lOLevel.GetTile(liX, liY - 1);

                    if (!UWSilverTreeRules.CanTakeRoot(lOLevel, new UWTilePos(liX, liY)) || fHasLevelObjects(lOTile) || lOStand == null
                        || lOStand.TileType != UWTile.TileTypeEnum.open || fHasLevelObjects(lOStand))
                        continue;

                    StrikeRig lORig = fStrikeRig(pOData, lOLevel, UWGame.Uw1);
                    FakeWorld lOWorld = lORig.Fixture.Fake;
                    UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(lOLevel, pOData)) { Bodies = lORig.Fixture.Session.World.Bodies };
                    UWWorldPlacement lOPlacement = new UWWorldPlacement(lOEdit) { MotionWorld = () => lORig.Fixture };
                    int liFromY8 = (liY << 3) + 4 - UWViewerSpotRules.AheadEighths;

                    lOWorld.LevelIndex = 0;
                    fStandAt(lORig, (liX << 3) + 4, liFromY8, 0);
                    UWGameSession.MakeCurrent(lORig.Fixture.Session);
                    UWSilverTreeRules.TreeLevel = 0;

                    UWSilverTreeRules.PlantOutcome lePlanted = UWSilverTreeRules.Plant(lOWorld, lOPlacement);
                    UWObject lOTree = lOTile.ObjectsInTile != null ? lOTile.ObjectsInTile.Find(o => o != null && o.ID == UWSilverTreeRules.TreeObjectId) : null;
                    string lsTree = lOTree != null
                        ? lOTree.XPos + "/" + lOTree.YPos + " z" + lOTree.ZPos + (lOTree.DoorDirection ? " tenacious" : "") + " level " + UWSilverTreeRules.TreeLevel
                        : "no tree";

                    Check.Str("viewer spot: uw1 the seed planted from 11 eighths south of " + liX + "/" + liY + " facing north",
                        lePlanted + " " + lsTree, "Planted 4/4 z" + UWSilverTreeRules.PlantZ(lOTile) + " tenacious level 1");

                    // Again from the same spot: can_place answers for the tree standing there (pinned, not asserted).
                    UWSilverTreeRules.PlantOutcome leAgain = UWSilverTreeRules.Plant(lOWorld, lOPlacement);

                    lOWorld.LevelIndex = UWRules.Current.Levels.Void;

                    UWSilverTreeRules.PlantOutcome leVoid = UWSilverTreeRules.Plant(lOWorld, lOPlacement);

                    Check.Str("viewer spot: uw1 a seed on the Void's level vanishes", leVoid + " " + UWSilverTreeRules.UsesUp(leVoid), "Vanishes True");

                    pONow["uw1 case planting"] = liX + "/" + liY + ": " + lePlanted + " " + lsTree + " | again " + leAgain + " | void " + leVoid;

                    return;
                }
            }

            Check.Fail("viewer spot: uw1 a soil tile on level 1 with room south of it", "none found");
        }

        /// <summary>punt_void on a second game's file after go_void: the record, then drop, the request, the line, in that
        /// order; the request faded, without room test, with the stored heading; do_dreamret's theme inside the move.</summary>
        private static void fViewerSpotPuntVoid(DataImport pOData)
        {
            UWPlayerFile lOFile = UWPlayerRecordUw2.NewWithoutSave();
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = new FakeWorld(lOLog) { Data = pOData };
            LoggingVoidHost lOHost = new LoggingVoidHost(lOLog);

            UWVoidRulesUw2.GoVoid(lOFile, 17, 40, 41, 0x80, 1, 5, 1, 1, out _, out _);

            bool lbDone = UWVoidRulesUw2.PuntVoid(lOFile, lOWorld, lOHost, out UWTravelTarget lOTarget);
            string lsRecord = UWPlayerRecordUw2.IsInVoid(lOFile) + " " + UWVoidRulesUw2.SleepBits(lOFile);
            string lsTarget = "0x" + lOTarget.Heading.ToString("X") + (lOTarget.Fade ? " fade" : "") + (lOTarget.NoRoomTest ? " noroom" : "")
                + (lOTarget.AtOnce ? " atonce" : "");
            string lsLine = UWText.Block(pOData, 1, UWVoidRulesUw2.AwakenString + 1, string.Empty);

            lOTarget.AfterLevel?.Invoke();

            Check.Str("viewer spot: uw2 punt_void leaves the Void with sleepbits 0, moves back faded without room test at the stored heading",
                lbDone + " " + lsRecord + " " + lsTarget, "True False 0 0x8000 fade noroom");
            Check.Str("viewer spot: uw2 punt_void's order: drop, request, line; do_dreamret's theme 10 inside the move",
                string.Join("; ", lOLog), "drop; request 17 40/41; say " + lsLine + "; music 10");

            // The bridge's fix (UWVoidRulesUw2.WakesAtSleepHeightApplied): the sleeper's feet go with the request and are
            // used up; as the original none.
            UWRulesDeviations lODeviations = UWRules.Current != null ? UWRules.Current.Deviations : null;

            if (lODeviations == null)
            {
                Check.Fail("viewer spot: uw2 the bridge's fix", "no rules");

                return;
            }

            bool lbBefore = lODeviations.VoidWakesAtSleepHeight;
            int liFeetBefore = lOWorld.Session.SleeperFeetZPos;
            StringBuilder lOBridge = new StringBuilder();

            try
            {
                foreach (bool lbFix in new[] { true, false })
                {
                    lODeviations.VoidWakesAtSleepHeight = lbFix;
                    UWVoidRulesUw2.GoVoid(lOFile, 17, 40, 41, 0x80, 1, 5, 1, 1, out _, out _);
                    lOWorld.Session.SleeperFeetZPos = 44;
                    UWVoidRulesUw2.PuntVoid(lOFile, lOWorld, lOHost, out UWTravelTarget lOBack);
                    lOBridge.Append(lbFix ? "fixed: " : " | original: ").Append(lOBack.HasArrivalZPos ? "at " + lOBack.ArrivalZPos : "the floor")
                        .Append(", kept ").Append(lOWorld.Session.SleeperFeetZPos);
                }
            }
            finally
            {
                lODeviations.VoidWakesAtSleepHeight = lbBefore;
                lOWorld.Session.SleeperFeetZPos = liFeetBefore;
            }

            Check.Str("viewer spot: uw2 waking from the Void at the sleeper's feet (the bridge's fix) | as the original on the floor",
                lOBridge.ToString(), "fixed: at 44, kept -1 | original: the floor, kept -1");
        }
    }
}
