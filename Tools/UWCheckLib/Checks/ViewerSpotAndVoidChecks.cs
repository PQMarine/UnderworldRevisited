using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE VIEWER'S SPOT AND THE VOID IN THE CORE: the spot 0x0B eighths ahead of the player (UWViewerSpotRules) with
    /// go_fish's water and plant_seed's soil on every open tile's centre of every level of both games, eight headings,
    /// pinned in Pins/viewer-spot.txt; the first game's cast from a shore and away from it, a silver seed planted from the
    /// motion core's player, planted again from there, on the Void's level; punt_void's order and record on a second game's
    /// file; the sleep trap's how.
    /// Re-record with --only ViewerSpotAndVoid --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int ViewerSpotSeed = 0xF15;

        /// <summary>The fisher's carrying limit in tenths of a stone, so a bite can be a catch.</summary>
        private const int FisherMaxWeight = 300;

        private void CheckViewerSpotAndVoid(CheckContext context)
        {
            Check.Group("ViewerSpotAndVoid (phase G step G-b7: the spot ahead, fishing, planting, punt_void, the sleep trap)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                // move_along's directions: 0 is +y, 0x40 is +x, 0x80 is -y, 0xC0 is -x (the circle in 256ths).
                UWTilePos from = new UWTilePos(100, 100);
                string ahead = string.Join(" ", new[] { 0, 0x40, 0x80, 0xC0 }.Select(heading =>
                {
                    UWTilePos at = UWViewerSpotRules.Ahead(from, heading);

                    return at.X + "," + at.Y;
                }));

                Check.Str("viewer spot: 0x0B eighths ahead of 100,100 at north, east, south, west", ahead, "100,111 111,100 100,89 89,100");

                // go_fish's height: water as high as the feet's step is fished, a step above is not, water of height 0 never.
                Check.Str("viewer spot: the water's height against the feet (steps 3/3, 3/4, 2/0, 0/0)",
                    UWFishingRules.WaterLowEnough(3, 3) + " " + UWFishingRules.WaterLowEnough(3, 4) + " " + UWFishingRules.WaterLowEnough(2, 0)
                    + " " + UWFishingRules.WaterLowEnough(0, 0), "True False False False");

                // The sleep trap's how (player_sleep(owner)).
                StringBuilder howText = new StringBuilder();

                for (int how = 0; how < 4; how++)
                {
                    UWSleepRules.TrapSleep(how, out bool bedroll, out bool bed);
                    howText.Append(bed ? "bed" : bedroll ? "bedroll" : "ground").Append(how < 3 ? " " : "");
                }

                Check.Str("viewer spot: the sleep trap's how 0 to 3", howText.ToString(), "ground bedroll bed ground");

                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    ViewerSpotSweep("uw1", context.Data, now);

                    DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

                    ViewerSpotFishing(data, now);
                    ViewerSpotPlanting(data, now);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    ViewerSpotSweep("uw2", uw2, now);
                    ViewerSpotPuntVoid(uw2);
                }
                else
                    Check.Pass("viewer spot: uw2", "no second game here: skipped");

                ComparePins(context, "viewer-spot.txt", "viewer spot", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>From the centre of every tile that is not solid, eight headings, the feet on its floor: the spot's tile
        /// is water to fish (W), soil to plant (R), both (B) or neither (-).</summary>
        private static void ViewerSpotSweep(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int spots = 0;
            int waterCount = 0;
            int soilCount = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                StringBuilder text = new StringBuilder();
                int levelSpots = 0;
                int levelWater = 0;
                int levelSoil = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int feet = UWSilverTreeRules.PlantZ(tile);

                        for (int heading = 0; heading < 0x100; heading += 0x20)
                        {
                            UWTilePos at = UWViewerSpotRules.Ahead(new UWTilePos((x << 3) + 4, (y << 3) + 4), heading);
                            bool water = data.Session.FishingRules.WaterAt(level, at, feet);
                            bool soil = at.X >= 0 && at.Y >= 0 && UWSilverTreeRules.CanTakeRoot(level, new UWTilePos(at.X >> 3, at.Y >> 3));

                            levelSpots++;
                            levelWater += water ? 1 : 0;
                            levelSoil += soil ? 1 : 0;
                            text.Append(water && soil ? 'B' : water ? 'W' : soil ? 'R' : '-');
                        }
                    }
                }

                spots += levelSpots;
                waterCount += levelWater;
                soilCount += levelSoil;
                now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = string.Format("{0} spots, {1} water, {2} soil, {3}",
                    levelSpots, levelWater, levelSoil, GoldenHash(text.ToString()));
            }

            Check.Pass("viewer spot: " + game + " sweep", spots + " spots, " + waterCount + " fish, " + soilCount + " plant");
        }

        /// <summary>The first game's cast on level 1 (then the next levels until a shore is found): from a flat open tile's
        /// centre facing water of a fishable height, ten casts by a fixed seed; facing the other way, not there.</summary>
        private void ViewerSpotFishing(DataImport data, SortedDictionary<string, string> now)
        {
            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                for (int at = 0; level != null && at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis; at++)
                {
                    int x = at % UWWorldScale.TilesPerAxis;
                    int y = at / UWWorldScale.TilesPerAxis;
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType != UWTile.TileTypeEnum.open || data.GameData.Terrain.IsWaterFloor(tile.TextureFloor))
                        continue;

                    for (int heading = 0; heading < 0x100; heading += 0x40)
                    {
                        UWTilePos from = new UWTilePos((x << 3) + 4, (y << 3) + 4);
                        UWTilePos back = UWViewerSpotRules.Ahead(from, heading + 0x80);
                        UWTile backTile = back.X >= 0 && back.Y >= 0 ? level.GetTile(back.X >> 3, back.Y >> 3) : null;

                        if (!data.Session.FishingRules.WaterAt(level, UWViewerSpotRules.Ahead(from, heading), UWSilverTreeRules.PlantZ(tile))
                            || (backTile != null && backTile.TileType != UWTile.TileTypeEnum.solid && data.GameData.Terrain.IsWaterFloor(backTile.TextureFloor)))
                            continue;

                        StrikeRig rig = MakeStrikeRig(data, level, UWGame.Uw1);
                        FakeWorld world = rig.Fixture.Fake;

                        world.LevelIndex = levelIndex;

                        UWPlayerFile fisher = data.Session.PlayerState.Record.File;

                        if (fisher != null && fisher.Game == UWGame.Uw1)
                            UWBinary.Write16(fisher.Record, UWPlayerFile.MaxWeightOffset, FisherMaxWeight);

                        StandAt(rig, from.X, from.Y, heading);
                        Session = rig.Fixture.Session;
                        Session.Random.Reseed(ViewerSpotSeed);

                        StringBuilder casts = new StringBuilder();
                        int caught = 0;

                        for (int cast = 0; cast < 10; cast++)
                        {
                            UWFishingRules.CastOutcome outcome = Session.FishingRules.Cast(world.Level, rig.Inventory, 0, out UWObject fish);

                            casts.Append(outcome).Append(cast < 9 ? " " : "");

                            if (outcome == UWFishingRules.CastOutcome.Caught)
                            {
                                caught++;
                                Check.Bool("viewer spot: uw1 the caught fish is 0xB6 of quality 0x3F, spawned",
                                    fish != null && fish.ID == UWFishingRules.FishObjectId && fish.Quality == UWFishingRules.CaughtFishQuality
                                    && fish.WasSpawned, true);
                            }
                        }

                        string where = "level " + (levelIndex + 1) + ", " + x + "/" + y + " heading 0x" + heading.ToString("X");

                        Check.Bool("viewer spot: uw1 casts at the water from " + where + " are never 'not there' (" + casts + ")",
                            !casts.ToString().Contains("NotThere"), true);

                        StandAt(rig, from.X, from.Y, heading + 0x80);

                        UWFishingRules.CastOutcome away = Session.FishingRules.Cast(world.Level, rig.Inventory, 0, out _);

                        Check.Str("viewer spot: uw1 a cast turned away from the water is not there", away.ToString(), "NotThere");

                        now["uw1 case fishing"] = where + ": " + casts + " | away " + away + " | caught " + caught;

                        return;
                    }
                }
            }

            Check.Fail("viewer spot: uw1 a shore to fish from", "none found");
        }

        /// <summary>The first game's seed on level 1: from 11 eighths south of a soil tile's centre facing north, the tree at
        /// that centre eighth, on the floor, tenacious, the level stored; again from there (can_place's answer pinned); on
        /// the Void's level it vanishes.</summary>
        private void ViewerSpotPlanting(DataImport data, SortedDictionary<string, string> now)
        {
            UWLevel level = data.Session.World.Levels[0];

            for (int y = 2; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile stand = level.GetTile(x, y - 1);

                    if (!UWSilverTreeRules.CanTakeRoot(level, new UWTilePos(x, y)) || HasLevelObjects(tile) || stand == null
                        || stand.TileType != UWTile.TileTypeEnum.open || HasLevelObjects(stand))
                        continue;

                    StrikeRig rig = MakeStrikeRig(data, level, UWGame.Uw1);
                    FakeWorld world = rig.Fixture.Fake;
                    UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session)) { Bodies = rig.Fixture.Session.World.Bodies };
                    UWWorldPlacement placement = new UWWorldPlacement(edit) { MotionWorld = () => rig.Fixture };
                    int fromY8 = (y << 3) + 4 - UWViewerSpotRules.AheadEighths;

                    world.LevelIndex = 0;
                    StandAt(rig, (x << 3) + 4, fromY8, 0);
                    Session = rig.Fixture.Session;
                    Session.Story.SilverTreeLevel = 0;

                    UWSilverTreeRules.PlantOutcome planted = Session.SilverTreeRules.Plant(world, placement);
                    UWObject tree = tile.ObjectsInTile != null ? tile.ObjectsInTile.Find(o => o != null && o.ID == UWSilverTreeRules.TreeObjectId) : null;
                    string treeReport = tree != null
                        ? tree.XPos + "/" + tree.YPos + " z" + tree.ZPos + (tree.DoorDirection ? " tenacious" : "") + " level " + Session.Story.SilverTreeLevel
                        : "no tree";

                    Check.Str("viewer spot: uw1 the seed planted from 11 eighths south of " + x + "/" + y + " facing north",
                        planted + " " + treeReport, "Planted 4/4 z" + UWSilverTreeRules.PlantZ(tile) + " tenacious level 1");

                    // Again from the same spot: can_place answers for the tree standing there (pinned, not asserted).
                    UWSilverTreeRules.PlantOutcome again = Session.SilverTreeRules.Plant(world, placement);

                    world.LevelIndex = Session.Rules.Levels.Void;

                    UWSilverTreeRules.PlantOutcome voidOutcome = Session.SilverTreeRules.Plant(world, placement);

                    Check.Str("viewer spot: uw1 a seed on the Void's level vanishes", voidOutcome + " " + UWSilverTreeRules.UsesUp(voidOutcome), "Vanishes True");

                    now["uw1 case planting"] = x + "/" + y + ": " + planted + " " + treeReport + " | again " + again + " | void " + voidOutcome;

                    return;
                }
            }

            Check.Fail("viewer spot: uw1 a soil tile on level 1 with room south of it", "none found");
        }

        /// <summary>punt_void on a second game's file after go_void: the record, then the request, the line, in that
        /// order (the pointer's thing before them: the group Session hand); the request faded, without room test, with the stored heading; do_dreamret's theme inside the move.</summary>
        private void ViewerSpotPuntVoid(DataImport data)
        {
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            List<string> log = new List<string>();
            FakeWorld world = new FakeWorld(_context, log) { Data = data, SessionOf = data.Session };

            file.Void.GoVoid(17, 40, 41, 0x80, 1, 5, 1, 1, out _, out _);

            bool done = file.Void.PuntVoid(world, out UWTravelTarget target);
            string record = file.IsInVoid + " " + file.Void.SleepBits;
            string targetReport = "0x" + target.Heading.ToString("X") + (target.Fade ? " fade" : "") + (target.NoRoomTest ? " noroom" : "")
                + (target.AtOnce ? " atonce" : "");
            string line = data.GameData.Texts.Block(1, UWVoidRulesUw2.AwakenString + 1, string.Empty);

            target.AfterLevel?.Invoke();

            Check.Str("viewer spot: uw2 punt_void leaves the Void with sleepbits 0, moves back faded without room test at the stored heading",
                done + " " + record + " " + targetReport, "True False 0 0x8000 fade noroom");
            Check.Str("viewer spot: uw2 punt_void's order: request, line; do_dreamret's theme 10 inside the move",
                string.Join("; ", log), "request 17 40/41; message " + line + "; music 10");

            // The bridge's fix (UWVoidRulesUw2.WakesAtSleepHeightApplied): the sleeper's feet go with the request and are
            // used up; as the original none.
            UWRulesDeviations deviations = world.Session.Rules != null ? world.Session.Rules.Deviations : null;

            if (deviations == null)
            {
                Check.Fail("viewer spot: uw2 the bridge's fix", "no rules");

                return;
            }

            bool before = deviations.VoidWakesAtSleepHeight;
            int feetBefore = world.Session.SleeperFeetZPos;
            StringBuilder bridge = new StringBuilder();

            try
            {
                foreach (bool fix in new[] { true, false })
                {
                    deviations.VoidWakesAtSleepHeight = fix;
                    file.Void.GoVoid(17, 40, 41, 0x80, 1, 5, 1, 1, out _, out _);
                    world.Session.SleeperFeetZPos = 44;
                    file.Void.PuntVoid(world, out UWTravelTarget back);
                    bridge.Append(fix ? "fixed: " : " | original: ").Append(back.HasArrivalZPos ? "at " + back.ArrivalZPos : "the floor")
                        .Append(", kept ").Append(world.Session.SleeperFeetZPos);
                }
            }
            finally
            {
                deviations.VoidWakesAtSleepHeight = before;
                world.Session.SleeperFeetZPos = feetBefore;
            }

            Check.Str("viewer spot: uw2 waking from the Void at the sleeper's feet (the bridge's fix) | as the original on the floor",
                bridge.ToString(), "fixed: at 44, kept -1 | original: the floor, kept -1");
        }
    }
}
