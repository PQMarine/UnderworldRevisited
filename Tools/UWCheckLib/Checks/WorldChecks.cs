using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The world, the presentation and the player's body: the spot's arithmetic, the silent scope
    /// (the lines dropped, everything else played), the four level conventions of the hosts and the
    /// split of travel and teleport. FakeWorld is the headless world the trap, spell and sleep
    /// checks build on.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckWorld()
        {
            Check.Group("World, presentation and avatar, phase A (cleanup step 3.1)");

            CheckSpot();
            CheckSilentScope();
            CheckTravelAndTeleport();

            Check.Group("World: the creature search (cleanup step 3.2)");

            CheckCreatureAreas();
            CheckCreatureFilters();
            CheckFindCreatures();
        }

        /// <summary>UWSpot: tile, eighths and height in the original's units.</summary>
        private static void CheckSpot()
        {
            UWSpot spot = UWSpot.FromEighths((10 << 3) + 3, (20 << 3) + 5, 43);

            ExpectInt("spot: tile x from the eighths", spot.Tile.X, 10);
            ExpectInt("spot: tile y from the eighths", spot.Tile.Y, 20);
            ExpectInt("spot: fine x", spot.FineX, 3);
            ExpectInt("spot: fine y", spot.FineY, 5);
            ExpectInt("spot: eighths x round trip", spot.EighthsX, (10 << 3) + 3);
            ExpectInt("spot: eighths y round trip", spot.EighthsY, (20 << 3) + 5);

            // The sleeper's height: zpos >> 3, as a creature record keeps it.
            ExpectInt("spot: floor level is zpos >> 3", spot.FloorLevel, 5);
            ExpectBool("spot: on the map", spot.IsOnMap, true);
            ExpectBool("spot: equal to the same spot made by hand",
                spot == new UWSpot(new UWTilePos(10, 20), 3, 5, 43), true);
            ExpectBool("spot: a different height is a different spot",
                spot == new UWSpot(new UWTilePos(10, 20), 3, 5, 44), false);

            // Nowhere is the trap host's old answer without a camera: tile -1/-1, off the map.
            ExpectBool("spot: Nowhere is off the map", UWSpot.Nowhere.IsOnMap, false);
            ExpectInt("spot: Nowhere's tile x", UWSpot.Nowhere.Tile.X, -1);
            ExpectInt("spot: Nowhere's tile y", UWSpot.Nowhere.Tile.Y, -1);
        }

        /// <summary>The silent scope: no line reaches the scroll, everything else plays.</summary>
        private static void CheckSilentScope()
        {
            LoggingPresentation inner = new LoggingPresentation();
            IUWPresentation silent = UWSilentPresentation.Of(inner);

            ExpectBool("silent scope: shows no messages", silent.ShowsMessages, false);
            ExpectBool("silent scope: the presentation inside does", inner.ShowsMessages, true);

            silent.AddMessage("dropped");
            silent.AddGeneralMessage(7);

            // A silent scope answers "" for a text lookup (IUWMessageSink.GetGeneralMessage).
            ExpectBool("silent scope: a text lookup answers empty", silent.GetGeneralMessage(7) == string.Empty, true);

            silent.PlaySoundAtPlayer(0x15);
            silent.ShowEffect(0x1C0, new UWSpot(new UWTilePos(3, 4), 3, 3, 16), 0.7f);
            silent.ShakeScreen(0x1E);
            silent.FlashWindow(0xA8, 0.1f);
            silent.ShowNightBlack(1.5f);

            bool played = silent.PlayCutscene(3);

            ExpectBool("silent scope: no line reached the presentation inside",
                inner.Log.Exists(line => line.StartsWith("message") || line.StartsWith("general")), false);
            ExpectInt("silent scope: sound, effect, shake, flash, black and cutscene still played, in order",
                IndexOfSequence(inner.Log, "sound 21", "effect 448 3/4 at 3/3 z 16", "shake 30", "flash 168", "black",
                    "cutscene 3"), 0);
            ExpectBool("silent scope: the cutscene's answer comes from inside", played, true);

            inner.CanPlayCutscenes = false;
            ExpectBool("silent scope: ... also when nothing can show it", silent.PlayCutscene(3), false);

            ExpectBool("silent scope: silencing it again gives the same scope",
                ReferenceEquals(UWSilentPresentation.Of(silent), silent), true);

            IUWPresentation nothing = UWSilentPresentation.Of(null);

            nothing.ShakeScreen(1);
            ExpectBool("silent scope without a presentation: plays no cutscene", nothing.PlayCutscene(3), false);
        }

        /// <summary>Where the lines appear in the log, in order: 0 when they all do, else -1.</summary>
        private static int IndexOfSequence(List<string> log, params string[] lines)
        {
            int from = 0;

            foreach (string line in lines)
            {
                int at = log.IndexOf(line, from);

                if (at < 0)
                    return -1;

                from = at + 1;
            }

            return 0;
        }

        /// <summary>One entry: the target says whether the move is recorded or made at once.</summary>
        private void CheckTravelAndTeleport()
        {
            FakeWorld world = new FakeWorld(_context);

            world.Travel(UWTravelTarget.Faded(2, 32, 2));
            world.Travel(UWTravelTarget.Now(3, 20, 30));

            ExpectInt("travel: the recorded move and the one made at once are told apart",
                IndexOfSequence(world.Log, "request 2 32/2", "travel 2 20/30"), 0);

            UWTileQueries tiles = world.Tiles;

            ExpectBool("tiles: a world without a level answers no tile", tiles.GetTile(1, 1) == null, true);
        }

        /// <summary>The boxes the old scans tested by hand, now UWTileArea: each must hold exactly
        /// the tiles the old delta test held.</summary>
        private static void CheckCreatureAreas()
        {
            UWTilePos centre = new UWTilePos(30, 40);

            // The theft and trespass witnesses: seven back, eight forward on both axes (the old
            // "delta < -back || delta > forward" skipped the rest).
            UWTileArea theft = UWTileArea.Around(centre, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward,
                UWCreatureTile.Body);
            bool same = true;

            for (int dx = -12; dx <= 12; dx++)
            {
                for (int dy = -12; dy <= 12; dy++)
                {
                    bool old = !(dx < -UWCritterRules.TheftAreaBack || dx > UWCritterRules.TheftAreaForward
                        || dy < -UWCritterRules.TheftAreaBack || dy > UWCritterRules.TheftAreaForward);

                    same &= theft.Contains(new UWTilePos(centre.X + dx, centre.Y + dy)) == old;
                }
            }

            ExpectBool("area: the theft box holds exactly the old delta test's tiles (-7..+8)", same, true);
            ExpectBool("area: theft, -7/-7 inside", theft.Contains(new UWTilePos(23, 33)), true);
            ExpectBool("area: theft, +8/+8 inside", theft.Contains(new UWTilePos(38, 48)), true);
            ExpectBool("area: theft, -8 outside", theft.Contains(new UWTilePos(22, 40)), false);
            ExpectBool("area: theft, +9 outside", theft.Contains(new UWTilePos(30, 49)), false);

            // The sleep: gronk_area, one tile more on the + side - the same as UWSleepRules.InArea,
            // which now asks the area itself.
            bool sleepSame = true;

            foreach (int radius in new[] { UWSleepRules.HostileCheckTileRadius, UWSleepRules.AmbushTileRadius })
            {
                UWTileArea sleep = UWSleepRules.AreaAround(centre, radius);

                for (int dx = -12; dx <= 12; dx++)
                {
                    for (int dy = -12; dy <= 12; dy++)
                    {
                        bool old = dx >= -radius && dx <= radius + 1 && dy >= -radius && dy <= radius + 1;

                        sleepSame &= sleep.Contains(new UWTilePos(centre.X + dx, centre.Y + dy)) == old
                            && UWSleepRules.InArea(dx, dy, radius) == old;
                    }
                }
            }

            ExpectBool("area: the sleep's gronk_area (radius 2 and 8) holds exactly -r..r+1", sleepSame, true);
            ExpectBool("area: the sleep measures by the record",
                UWSleepRules.AreaAround(centre, 2).Measure == UWCreatureTile.Record, true);

            // A creation trap with no area at all (0 back, 0 forward) holds its own tile only.
            UWTileArea tile = UWTileArea.Around(centre, 0, 0, UWCreatureTile.Body);

            ExpectBool("area: 0/0 holds the centre", tile.Contains(centre), true);
            ExpectBool("area: 0/0 holds nothing else", tile.Contains(new UWTilePos(31, 40)), false);

            ExpectBool("area: the whole level holds a tile off the map",
                UWTileArea.WholeLevel.Contains(UWSpot.Nowhere.Tile), true);
        }

        /// <summary>The filters: each is the test one of the old scans made.</summary>
        private void CheckCreatureFilters()
        {
            UWTileArea all = UWTileArea.WholeLevel;
            UWCreatureRef alive = FakeCreature(1, 5, 5, 5, 5);
            UWCreatureRef dead = FakeCreature(2, 5, 5, 5, 5, dead: true);
            UWCreatureRef noRecord = FakeCreature(3, 5, 5, 5, 5, withRecord: false);
            UWCreatureRef noObject = FakeCreature(4, 5, 5, 5, 5, withObject: false);
            UWCreatureRef spawned = FakeCreature(5, 5, 5, 5, 5, spawned: true);

            ExpectBool("filter: any takes the dead", UWCreatureSearch.Matches(dead, all, UWCreatureFilter.Any), true);
            ExpectBool("filter: any takes one without a record (the whole level)",
                UWCreatureSearch.Matches(noRecord, all, UWCreatureFilter.Any), true);
            ExpectBool("filter: living takes the living",
                UWCreatureSearch.Matches(alive, all, UWCreatureFilter.Living), true);
            ExpectBool("filter: living drops the dead (sleep, Detect Monsters)",
                UWCreatureSearch.Matches(dead, all, UWCreatureFilter.Living), false);
            ExpectBool("filter: living drops one without a record",
                UWCreatureSearch.Matches(noRecord, all, UWCreatureFilter.Living), false);
            ExpectBool("filter: with object drops one without (theft)",
                UWCreatureSearch.Matches(noObject, all, UWCreatureFilter.HasObject), false);
            ExpectBool("filter: with object keeps a dead one (theft asked no more)",
                UWCreatureSearch.Matches(dead, all, UWCreatureFilter.HasObject), true);
            ExpectBool("filter: spawned takes one made during play (crowding)",
                UWCreatureSearch.Matches(spawned, all, UWCreatureFilter.Spawned), true);
            ExpectBool("filter: spawned drops one from the level file",
                UWCreatureSearch.Matches(alive, all, UWCreatureFilter.Spawned), false);
            ExpectBool("filter: spawned drops one without an object",
                UWCreatureSearch.Matches(noObject, all, UWCreatureFilter.Spawned), false);
            ExpectBool("filter: living and spawned together need both",
                UWCreatureSearch.Matches(alive, all, UWCreatureFilter.Living | UWCreatureFilter.Spawned), false);

            // A creature without a record never lies in an area measured by the record.
            ExpectBool("filter: no record, no record tile",
                UWCreatureSearch.Matches(noRecord, UWTileArea.Around(UWSpot.Nowhere.Tile, 1, 1, UWCreatureTile.Record),
                    UWCreatureFilter.Any), false);
        }

        /// <summary>The creature search through the fake world: the measure decides between the record and
        /// the body, the order is the list's, the result list is cleared first.</summary>
        private void CheckFindCreatures()
        {
            FakeWorld world = new FakeWorld(_context);
            List<UWCreatureRef> found = new List<UWCreatureRef>();

            // The body trails the record by a step at a tile edge: record on 10/10, body still on 9/10.
            world.CreatureList.Add(FakeCreature(1, 10, 10, 9, 10));
            world.CreatureList.Add(FakeCreature(2, 20, 20, 20, 20, spawned: true));
            world.CreatureList.Add(FakeCreature(3, 11, 10, 11, 10, dead: true));
            world.CreatureList.Add(FakeCreature(4, 10, 11, 10, 11, spawned: true));

            UWTilePos edge = new UWTilePos(10, 10);

            ExpectInt("find: by the record, the creature whose record moved on is on 10/10",
                world.Creatures.Find(UWTileArea.Around(edge, 0, 0, UWCreatureTile.Record), UWCreatureFilter.Any, found), 1);
            ExpectInt("find: ... and it is that one", found[0].ObjectId, 0x41);
            ExpectInt("find: by the body, nobody stands on 10/10 yet",
                world.Creatures.Find(UWTileArea.Around(edge, 0, 0, UWCreatureTile.Body), UWCreatureFilter.Any, found), 0);
            ExpectInt("find: by the body, it is still on 9/10",
                world.Creatures.Find(UWTileArea.Around(new UWTilePos(9, 10), 0, 0, UWCreatureTile.Body),
                    UWCreatureFilter.Any, found), 1);

            // The whole level in the list's order (the Active order), dead ones included.
            world.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Any, found);

            ExpectInt("find: the whole level finds all four", found.Count, 4);
            ExpectBool("find: in the order of the level's list",
                found[0].ObjectId == 0x41 && found[1].ObjectId == 0x42 && found[2].ObjectId == 0x43
                && found[3].ObjectId == 0x44, true);

            // Detect Monsters' input: the living, by their record tile.
            world.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Living, found);

            ExpectInt("find: the living leave out the dead one", found.Count, 3);
            ExpectBool("find: the record tile is handed out", found[0].RecordTile == edge, true);

            // The creation trap's crowding: a spawned creature within one tile of 10/10, by the body.
            ExpectInt("find: crowding near 10/10 sees the spawned one on 10/11",
                world.Creatures.Find(UWTileArea.Around(edge, 1, 1, UWCreatureTile.Body), UWCreatureFilter.Spawned,
                    found), 1);
            ExpectInt("find: ... not the one from the level file beside it", found[0].ObjectId, 0x44);

            // The list is cleared first: a search that finds nothing leaves it empty.
            ExpectInt("find: nothing far away",
                world.Creatures.Find(UWTileArea.Around(new UWTilePos(50, 50), 2, 3, UWCreatureTile.Record),
                    UWCreatureFilter.Any, found), 0);
            ExpectInt("find: ... and the list was emptied", found.Count, 0);
        }
    }
}
