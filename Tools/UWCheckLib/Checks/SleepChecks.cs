using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE NIGHT (player_sleep, SKILLS.C): what an undisturbed
    /// night does in which order, what passing out does on water and lava, how long the night's
    /// black lasts. The night runs on the fake world (FakeWorld,
    /// WorldChecks.cs), and the refusals, the night's doors and
    /// the ambush are checked as well.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A world for one night: the player stands on 32/32 on an open level, with no
        /// creatures and no doors unless the check adds them.</summary>
        private FakeWorld NightWorld()
        {
            FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() } };

            world.Body.Floor = new UWSpot(new UWTilePos(32, 32), 4, 4, 16);
            world.Body.Feet = new UWSpot(new UWTilePos(32, 32), 4, 4, 16);

            return world;
        }

        /// <summary>A whole map of open tiles at floor 2.</summary>
        private static UWTile[] OpenMap()
        {
            UWTile[] map = new UWTile[64 * 64];

            for (int at = 0; at < map.Length; at++)
                map[at] = SightTile(at, UWTile.TileTypeEnum.open, 2);

            return map;
        }

        private static int CountBlows(FakeWorld world, string start)
        {
            return world.BlowLines.FindAll(line => line.StartsWith(start)).Count;
        }

        private void CheckNight()
        {
            Check.Group("The night (player_sleep)");

            bool buried = Session.Story.GaramonBuried;

            // No dream: Garamon is buried.
            Session.Story.GaramonBuried = true;

            try
            {
                FakeWorld world = NightWorld();

                Session.SleepRules.Sleep(NewSleeper(), 1, world, false, true);

                // SKILLS.C: update_all_critters_whilst_player_snoozes, then DoWanderingMonsters(0).
                int creatures = world.Log.IndexOf("time passes");

                ExpectBool("night: time passes for the creatures on an undisturbed night", creatures >= 0, true);
                ExpectBool("night: ... before the wandering monsters, with the distance test off",
                    creatures >= 0 && creatures < world.Log.IndexOf("respawn anywhere"), true);

                // DoClosingDoors(0) runs the moving doors eight steps at once (W9b, the door clock), the first game with
                // its sounds; Obj_GarbageCollect(1, 0x14) right after.
                ExpectInt("night: the moving doors run eight steps after the doors are walked",
                    world.Log.IndexOf("door frames " + UWSleepRules.NightDoorFrames), world.Log.IndexOf("doors") + 1);
                ExpectInt("night: far objects culled with range 1, twenty at most, after the doors",
                    world.Log.IndexOf("cull 1/20"), world.Log.IndexOf("doors") + 2);
                ExpectBool("night: quick_time off again", world.DoorsQuiet, false);

                // "Maps & Legends" once the night is sure (through the presentation).
                ExpectBool("night: the sleep theme plays", world.Shown.Log.Contains("music " + UWMusicSelector.MapsAndLegendsTheme), true);

                // dream: 0x180 ticks of the 1/256-second clock when no cutscene plays.
                ExpectBool("night: no dream holds 1.5 s of black", Math.Abs(world.Shown.LastBlackSeconds - 1.5f) < 0.001f, true);

                // drop_drunk_player: 255 when the motion state swims (water or shore) or is lava.
                world = NightWorld();
                world.Body.OnLava = true;
                Session.SleepRules.Sleep(NewSleeper(), 1, world, true, false);
                ExpectInt("passing out: on lava 255", CountBlows(world, "player takes 255"), 1);

                world = NightWorld();
                world.Body.Swimming = true;
                Session.SleepRules.Sleep(NewSleeper(), 1, world, true, false);
                ExpectInt("passing out: swimming (water or its edge) 255", CountBlows(world, "player takes 255"), 1);

                world = NightWorld();
                Session.SleepRules.Sleep(NewSleeper(), 1, world, true, false);
                ExpectInt("passing out: on dry ground nothing", CountBlows(world, "player takes"), 0);
                ExpectBool("passing out: no dream and no hold of black",
                    world.Shown.Log.Contains("black") || world.Shown.Log.Exists(line => line.StartsWith("cutscene")), false);

                // SKILLS.C player_sleep: damage_item(..., DMG_POISON) runs check_res, so Poison
                // Resistance wards the night's poison off.
                UWPlayerVitals warded = NewSleeper();

                world = NightWorld();
                world.Body.Proof = UWDamageTypes.Poison;
                warded.ApplyPoison(3);
                Session.SleepRules.Sleep(warded, 1, world, false, false);
                ExpectBool("night: Poison Resistance wards off the poison's 3 + 2 + 1, and it is cured",
                    warded.LastDamage == 0 && warded.Poison == 0, true);

                UWPlayerVitals poisoned = NewSleeper();

                poisoned.ApplyPoison(3);
                Session.SleepRules.Sleep(poisoned, 1, NightWorld(), false, false);
                ExpectBool("night: without it the poison takes 3 + 2 + 1 at once",
                    poisoned.LastDamage == 6 && poisoned.LastDamageType == UWDamageTypes.Poison, true);
            }
            finally
            {
                Session.Story.GaramonBuried = buried;
            }

            CheckSleepRefusals();
            CheckNightDoors();
            CheckGruesomeDoorHack();
            CheckAmbush();
        }

        /// <summary>
        /// THE REFUSALS of a chosen sleep (player_sleep): water, lava and the air give "You cannot
        /// sleep here" (0x15, our numbering), so does the Void; an attacker that knows where the
        /// player is, two tiles around, gives "There are hostile creatures near!" (0x0F). Whoever
        /// passes out is not asked.
        /// </summary>
        private void CheckSleepRefusals()
        {
            Check.Group("The night: who may lie down (cleanup step 3.6)");

            FakeWorld world = NightWorld();

            world.Body.Swimming = true;
            ExpectBool("refusal: swimming is refused", Session.SleepRules.Sleep(NewSleeper(), 1, world), false);
            ExpectBool("refusal: ... with \"You cannot sleep here\"", world.Shown.Log.Contains("general 21"), true);
            ExpectBool("refusal: ... and nothing else happens", world.Log.Contains("doors") || world.Shown.Log.Exists(
                line => line.StartsWith("music")), false);

            world = NightWorld();
            world.Body.OnLava = true;
            ExpectBool("refusal: lava is refused", Session.SleepRules.Sleep(NewSleeper(), 1, world), false);

            world = NightWorld();
            world.Body.OnGround = false;
            ExpectBool("refusal: off the ground is refused", Session.SleepRules.Sleep(NewSleeper(), 1, world), false);

            world = NightWorld();
            ExpectBool("refusal: the Void is refused",
                Session.SleepRules.Sleep(NewSleeper(), UWLevelIds.Number(UWLevelIds.Void), world), false);
            ExpectBool("refusal: ... with \"You cannot sleep here\"", world.Shown.Log.Contains("general 21"), true);

            // An attacker two tiles east (the area reaches -2..+3) that knows where the player is.
            world = NightWorld();

            UWCreatureRef attacker = FakeCreature(1, 34, 32, 34, 32);

            attacker.Npc.Goal = 5;
            attacker.Npc.TargetConfirmed = true;
            world.CreatureList.Add(attacker);

            ExpectBool("refusal: an attacker that knows the player keeps him awake",
                Session.SleepRules.Sleep(NewSleeper(), 1, world), false);
            ExpectBool("refusal: ... with \"There are hostile creatures near!\"", world.Shown.Log.Contains("general 15"), true);

            // The same attacker three tiles west lies outside -2..+3.
            world = NightWorld();
            attacker = FakeCreature(1, 29, 32, 29, 32);
            attacker.Npc.Goal = 5;
            attacker.Npc.TargetConfirmed = true;
            world.CreatureList.Add(attacker);

            ExpectBool("refusal: three tiles west is not near (the area is -2..+3)",
                Session.SleepRules.IsHostileNear(world), false);

            // Passing out on water is not refused - the ground has its say afterwards.
            world = NightWorld();
            world.Body.Swimming = true;
            ExpectBool("refusal: whoever passes out is not asked", Session.SleepRules.Sleep(NewSleeper(), 1, world, true), true);
        }

        /// <summary>
        /// THE NIGHT'S DOORS (DoClosingDoors(0), TRIGGER.C): an open door at rest on a tile without
        /// the tile's door bit closes with the chance given; a closed one, a moving one and one on a
        /// door-bit tile stay as they are. The rule is in UWSleepRules.
        /// </summary>
        private void CheckNightDoors()
        {
            Check.Group("The night: the closing doors (cleanup step 3.6)");

            FakeWorld world = NightWorld();

            world.Level.GetTile(14, 10).HasDoor = true;

            FakeDoor open = new FakeDoor(world.Log, DoorAt(10, 10), false);
            FakeDoor closed = new FakeDoor(world.Log, DoorAt(11, 10), true);
            FakeDoor moving = new FakeDoor(world.Log, DoorAt(12, 10), false, true);
            FakeDoor noData = new FakeDoor(world.Log, null, false);
            FakeDoor doorBit = new FakeDoor(world.Log, DoorAt(14, 10), false);

            world.DoorList.AddRange(new UWLevelDoor[] { open, closed, moving, noData, doorBit });

            Session.SleepRules.CloseDoorsAtNight(world, 10);

            ExpectBool("night doors: at ten in ten the open door at rest closes", open.Closed, true);
            ExpectBool("night doors: the closed one is left", world.Log.Contains("door 11/10 opens"), false);
            ExpectBool("night doors: the moving one is left", moving.Closed, false);
            ExpectBool("night doors: a door without data is left", noData.Closed, false);
            ExpectBool("night doors: a door on a tile with the door bit is left", doorBit.Closed, false);

            world = NightWorld();
            open = new FakeDoor(world.Log, DoorAt(10, 10), false);
            world.DoorList.Add(open);

            Session.SleepRules.CloseDoorsAtNight(world, 0);

            ExpectBool("night doors: at none in ten nothing closes", open.Closed, false);
        }

        /// <summary>
        /// gruesome_door_hack (GAMEWRAP.C:412): the door on the asked square opens, a door beside it is left. The second
        /// game's arrival on level 1 and D61, the jail's cell call it.
        /// </summary>
        private void CheckGruesomeDoorHack()
        {
            Check.Group("The door hack: the door on the square opens (E10f D61)");

            FakeWorld world = NightWorld();
            FakeDoor cell = new FakeDoor(world.Log, DoorAt(0x2A, 0x26), true);
            FakeDoor beside = new FakeDoor(world.Log, DoorAt(0x29, 0x26), true);

            world.DoorList.AddRange(new UWLevelDoor[] { beside, cell });

            ExpectBool("door hack: a door on 42/38 answers yes", Session.LevelHacksUw2.GruesomeDoorHack(world.Doors, 0x2A, 0x26), true);
            ExpectBool("door hack: the door on the square opens", cell.Closed, false);
            ExpectBool("door hack: the door beside it stays shut", beside.Closed, true);

            world = NightWorld();
            beside = new FakeDoor(world.Log, DoorAt(0x29, 0x26), true);
            world.DoorList.Add(beside);

            ExpectBool("door hack: no door on the square answers no", Session.LevelHacksUw2.GruesomeDoorHack(world.Doors, 0x2A, 0x26), false);
            ExpectBool("door hack: and opens nothing", beside.Closed, true);
            ExpectBool("door hack: without a world it answers no", Session.LevelHacksUw2.GruesomeDoorHack(null, 0x2A, 0x26), false);
        }

        private static UWObject DoorAt(int tileX, int tileY)
        {
            return new UWObject(0x140) { TileX = tileX, TileY = tileY };
        }

        /// <summary>
        /// THE AMBUSH (ovr104_71C): a hostile creature in reach whose path to the sleeper is two steps
        /// or more is set down on the tile two steps before him, on the tile type's spot, confirms its
        /// target and heads for him; the night is interrupted. Run with the highest rolls, so the coin
        /// comes up.
        /// </summary>
        private void CheckAmbush()
        {
            Check.Group("The night: the ambush (cleanup step 3.6)");

            Session.Random.Use(new FixedRandomSource(true));

            try
            {
                FakeWorld world = NightWorld();
                UWCreatureRef friend = FakeCreature(1, 36, 32, 36, 32);
                UWCreatureRef hostile = FakeCreature(2, 38, 32, 38, 32);

                friend.Npc.Attitude = 2;
                hostile.Npc.Attitude = 0;
                world.CreatureList.Add(hostile);
                world.CreatureList.Add(friend);
                world.TravelRanges[0x41] = 8;
                world.TravelRanges[0x42] = 8;
                world.Paths[0x41] = PathOf(36, 35, 34, 33, 32);
                world.Paths[0x42] = PathOf(38, 37, 36, 35, 34, 33, 32);

                ExpectBool("ambush: the hostile one comes", Session.SleepRules.TryAmbush(world), true);
                ExpectBool("ambush: the friend was not asked for a path", world.Log.Exists(line => line.StartsWith("path of 65")), false);
                ExpectBool("ambush: its path goes to the sleeper's tile and the feet's height",
                    world.Log.Contains("path of 66 to 32/32 at 2"), true);
                ExpectBool("ambush: set down two steps before him, on the open tile's 4/4, at the path's height there, range 8",
                    world.Log.Contains("place 66 on 34/32 at 4/4 z 16 range 8"), true);
                ExpectBool("ambush: its target is confirmed", hostile.Npc.TargetConfirmed, true);

                // OVER A BRIDGE: the square two steps
                // before the sleeper has the path search's height 12 - the bridge's, whatever floor lies under it.
                world = NightWorld();
                hostile = FakeCreature(2, 38, 32, 38, 32);
                hostile.Npc.Attitude = 0;
                world.CreatureList.Add(hostile);
                world.TravelRanges[0x42] = 8;
                world.Paths[0x42] = PathOf(38, 37, 36, 35, 34, 33, 32);
                world.PathHeights[0x42] = new Dictionary<int, int> { { 4, 12 } };

                ExpectBool("ambush: over a bridge it comes too", Session.SleepRules.TryAmbush(world), true);
                ExpectBool("ambush: ... set down at the search's height of that square, not at the tile's floor",
                    world.Log.Contains("place 66 on 34/32 at 4/4 z 96 range 8"), true);

                // No room there: it stays where it is and knows nothing, the night goes on.
                world = NightWorld();
                hostile = FakeCreature(2, 38, 32, 38, 32);
                hostile.Npc.Attitude = 0;
                world.CreatureList.Add(hostile);
                world.TravelRanges[0x42] = 8;
                world.Paths[0x42] = PathOf(38, 37, 36, 35, 34, 33, 32);
                world.CreaturePlaced = false;

                ExpectBool("ambush: where it does not fit nobody comes", Session.SleepRules.TryAmbush(world), false);
                ExpectBool("ambush: ... and its target stays unconfirmed", hostile.Npc.TargetConfirmed, false);
                Check.Str("ambush: ... the night's report says who and why", world.Session.Quirks.LastAmbushReport,
                    "sleeper on 32/32 height 2, 1 creatures around; #0 0x42 on 38/32 height 0: a path of 6 steps, no room on 34/32 at height 16; 0 not hostile");

                // Out of reach: 3 * range^2 below the squared distance.
                world = NightWorld();
                hostile = FakeCreature(2, 38, 32, 38, 32);
                hostile.Npc.Attitude = 0;
                world.CreatureList.Add(hostile);
                world.TravelRanges[0x42] = 3;
                world.Paths[0x42] = PathOf(38, 37, 36, 35, 34, 33, 32);

                ExpectBool("ambush: out of its reach nobody comes", Session.SleepRules.TryAmbush(world), false);

                // A path of one step: standing next to him already, not moved.
                world = NightWorld();
                hostile = FakeCreature(2, 33, 32, 33, 32);
                hostile.Npc.Attitude = 0;
                world.CreatureList.Add(hostile);
                world.TravelRanges[0x42] = 8;
                world.Paths[0x42] = PathOf(33, 32);

                ExpectBool("ambush: one step away is not moved", Session.SleepRules.TryAmbush(world), false);
                ExpectBool("ambush: ... and nobody is set down", world.Log.Exists(line => line.StartsWith("place")), false);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>
        /// THE AMBUSH OVER THE BRIDGE of the game's own level 1 (36..38/24..25, the chasm between the rows 23 and
        /// 26): a gray goblin in sight across it must wake the sleeper, as in the
        /// original. The real path search and the real can_place over the level's tiles and
        /// objects, as the actor asks them (UWCreatureMovement.TryGetPathTo, PlaceAtSpot): the goblin's way from
        /// 36/26 to a sleeper on 37/23, both at floor level 12, leads over the bridge; the square two steps before
        /// him is a bridge square whose floor lies ten levels below, the search's height there is the bridge's 12,
        /// and at 12 * 8 a goblin fits - at the tile's floor it would stand in
        /// the chasm. First game only.
        /// </summary>
        private void CheckAmbushOverBridge(UWDataImport.DataImport data)
        {
            Check.Group("The night: the ambush over the bridge of level 1");

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                ExpectBool("ambush over the bridge: level 1 loaded", false, true);
                return;
            }

            const int GrayGoblin = 0x4D;
            LevelMotionWorld world = new LevelMotionWorld(_context, level, data.GameData.Terrain, 1);
            UWTileRoute route = new UWTileRoute();
            UWTileTraverse traverse = new UWTileTraverse(world, data.GameData.CommonObjectProperties, route);
            UWCommonObjectProperties.Entry entry;

            data.GameData.CommonObjectProperties.TryGet(GrayGoblin, out entry);
            Session.Quirks.ResetHandlers();
            traverse.SetCreature(UWCreatureMotion.Kind.Land, entry.Height, false);

            bool found = route.FindPath(36, 26, 12, 37, 23, 12, 0, traverse.Triple);
            System.Text.StringBuilder way = new System.Text.StringBuilder();

            foreach (UWTilePos step in route.Tiles)
                way.Append(way.Length > 0 ? " " : "").Append(step.X).Append('/').Append(step.Y).Append('@').Append(route.HeightAt(step.X, step.Y));

            Check.Str("ambush over the bridge: the goblin's way with the search's heights", (found ? "" : "none ") + way,
                "36/26@12 37/26@12 37/25@12 37/24@12 37/23@12");

            if (!found || route.Tiles.Count < 3)
                return;

            UWTilePos landing = route.Tiles[route.Tiles.Count - 3];
            UWTile tile = level.GetTile(landing.X, landing.Y);
            int height = route.HeightAt(landing.X, landing.Y);

            Check.Str("ambush over the bridge: two steps before the sleeper, the tile's own floor level",
                landing.X + "/" + landing.Y + " floor " + (tile.FloorHeight >> 4), "37/25 floor 2");

            UWSleepRules.TryGetAmbushSpot(tile.TileType, out int subX, out int subY);

            // The goblin's own index where the level has one (it is not in its own way), else a free mobile one.
            int index = 250;

            for (int at = UWLevArkLayout.FirstFreeMobileSlot; at < UWLevArkLayout.MobileCount; at++)
            {
                if (level.Masterlist[at] is UWNpc && level.Masterlist[at].ID == GrayGoblin)
                {
                    index = at;
                    break;
                }
            }

            UWMotionCore core = new UWMotionCore(world, data.GameData.CommonObjectProperties);

            bool Fits(int z)
            {
                core.Mover = new UWMotionBody
                {
                    Index = index, ItemId = GrayGoblin, XPos = subX, YPos = subY, ZPos = z, IsMobile = true, IsCreature = true
                };

                return core.CheckIfItemFitsInTile(GrayGoblin, index, (landing.X << 3) + subX, (landing.Y << 3) + subY, z,
                    false, UWSleepRules.AmbushPlaceRange, out int _, out int _);
            }

            ExpectBool("ambush over the bridge: at the search's height the goblin fits (can_place, its own index, range 8)",
                Fits(height << 3), true);
            Check.Str("ambush over the bridge: ... standing on the bridge", core.StoodOnRecord >= 0 ? "an object" : "the floor", "an object");
        }

        /// <summary>A path along row 32, start first.</summary>
        private static List<UWTilePos> PathOf(params int[] xs)
        {
            List<UWTilePos> path = new List<UWTilePos>();

            foreach (int x in xs)
                path.Add(new UWTilePos(x, 32));

            return path;
        }

        /// <summary>Obj_GarbageCollect(1, 0x14) on level 1 with the lowest rolls: twenty objects go,
        /// none within nine tiles (taxicab) of the player.</summary>
        private void CheckNightCulling(UWDataImport.DataImport data)
        {
            Check.Group("The night's tidying (Obj_GarbageCollect)");

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                ExpectBool("night culling: level 1 loaded", false, true);
                return;
            }

            UWTilePos player = new UWTilePos(32, 2);
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session)) { PlayerTile = () => player };
            int nearBefore = CountObjectsNear(level, player, 9);

            // The group's seeded generator: the result is the same on every run.
            int culled = edit.CollectGarbage(UWSleepRules.NightCullRange, UWSleepRules.NightCullLimit);

            ExpectBool("night culling: some objects went, twenty at most (" + culled + ")", culled > 0 && culled <= 20, true);
            ExpectInt("night culling: nothing within nine tiles", CountObjectsNear(level, player, 9), nearBefore);
        }

        private static int CountObjectsNear(UWLevel level, UWTilePos player, int distance)
        {
            int count = 0;

            for (int x = 0; x < 64; x++)
            {
                for (int y = 0; y < 64; y++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile != null && tile.ObjectsInTile != null
                        && Math.Abs(x - player.X) + Math.Abs(y - player.Y) <= distance)
                        count += tile.ObjectsInTile.Count;
                }
            }

            return count;
        }

        private UWPlayerVitals NewSleeper()
        {
            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            return vitals;
        }

        private static void CheckSleepCreatures()
        {
            Check.Group("Sleep: who keeps the player awake");

            // check_for_hostile_creature (CRITTIME.C): goal 5, 4 or 9, each with the target confirmed.
            ExpectBool("sleep: goal 5 confirmed keeps awake", UWSleepRules.BlocksSleep(5, true), true);
            ExpectBool("sleep: goal 5 unconfirmed does not", UWSleepRules.BlocksSleep(5, false), false);
            ExpectBool("sleep: goal 4 confirmed keeps awake", UWSleepRules.BlocksSleep(4, true), true);
            ExpectBool("sleep: goal 4 that never saw him does not", UWSleepRules.BlocksSleep(4, false), false);
            ExpectBool("sleep: goal 9 unconfirmed does not", UWSleepRules.BlocksSleep(9, false), false);
            ExpectBool("sleep: goal 9 confirmed does", UWSleepRules.BlocksSleep(9, true), true);
            ExpectBool("sleep: a wanderer (goal 8) does not", UWSleepRules.BlocksSleep(8, true), false);

            // gronk_area (SPELLS.C): -r..+r+1 on both axes.
            ExpectBool("area: -2/-2 is in the radius-2 area", UWSleepRules.InArea(-2, -2, 2), true);
            ExpectBool("area: +3/+3 is in it too", UWSleepRules.InArea(3, 3, 2), true);
            ExpectBool("area: -3 is not", UWSleepRules.InArea(-3, 0, 2), false);
            ExpectBool("area: +4 is not", UWSleepRules.InArea(0, 4, 2), false);
            ExpectBool("area: the ambush reaches +9", UWSleepRules.InArea(9, -8, 8), true);
            ExpectInt("sleep: the square before sleeping is two tiles", UWSleepRules.HostileCheckTileRadius, 2);
            ExpectInt("sleep: the ambush square is eight tiles", UWSleepRules.AmbushTileRadius, 8);

            // ovr104_71C: squared distance at most three times the squared travel range.
            ExpectBool("ambush: range 2 reaches 3/1 (10 <= 12)", UWSleepRules.WithinAmbushReach(3, 1, 2), true);
            ExpectBool("ambush: range 2 does not reach 3/2 (13 > 12)", UWSleepRules.WithinAmbushReach(3, 2, 2), false);
            ExpectBool("ambush: range 0 reaches nothing but its own tile", UWSleepRules.WithinAmbushReach(1, 0, 0), false);

            // ovr104_BB: the spot by tile type, and the north-west quirk.
            int sx;
            int sy;
            ExpectBool("ambush spot: open tile 4/4",
                UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.open, out sx, out sy) && sx == 4 && sy == 4, true);
            ExpectBool("ambush spot: solid tile refused", UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.solid, out sx, out sy), false);
            UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.diagonal_ne, out sx, out sy);
            ExpectBool("ambush spot: north-east 6/6 lies in the open half",
                UWTileQueries.IsSubTileInOpenHalf(UWTile.TileTypeEnum.diagonal_ne, sx, sy), true);
            UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.diagonal_se, out sx, out sy);
            ExpectBool("ambush spot: south-east 6/1 lies in the open half",
                UWTileQueries.IsSubTileInOpenHalf(UWTile.TileTypeEnum.diagonal_se, sx, sy), true);
            UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.diagonal_sw, out sx, out sy);
            ExpectBool("ambush spot: south-west 1/1 lies in the open half",
                UWTileQueries.IsSubTileInOpenHalf(UWTile.TileTypeEnum.diagonal_sw, sx, sy), true);
            UWSleepRules.TryGetAmbushSpot(UWTile.TileTypeEnum.diagonal_nw, out sx, out sy);
            ExpectBool("ambush spot: north-west 6/1 lies in the CLOSED half (the original's table)",
                UWTileQueries.IsSubTileInOpenHalf(UWTile.TileTypeEnum.diagonal_nw, sx, sy), false);
        }
    }
}
