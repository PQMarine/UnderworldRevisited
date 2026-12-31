using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MOTION CORE ON A SMALL MAP: real motion
    /// steps of thrown objects on synthetic tiles with the real COMOBJ.DAT, a fake world that
    /// records what the host would do, and the original's own RNG so a run is repeatable.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A thrown item of the player from tile 8/8, eighth 4/4, on the floor, heading
        /// north (+y) with the pitch; false when the launch finds no room.</summary>
        private static bool Throw(FakeMotionWorld world, UWMobileObjectMotion motion, DataImport data,
            int itemId, int pitch, int heading8, out UWMobileRecord record, int launcherZPos = 16)
        {
            UWCommonObjectProperties.Entry player;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player);

            record = new UWMobileRecord { Object = new UWObject((ushort)itemId), Index = 1024 };

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = 1,
                IsCreature = true,
                IsPlayer = true,
                TileX = 8,
                TileY = 8,
                XPos = 4,
                YPos = 4,
                ZPos = launcherZPos,
                Octant = (heading8 >> 5) & 7,
                FineHeadingBits = heading8 & 0x1F,
                Height = player.Height,
                Radius = player.Radius
            };

            if (!motion.TryLaunch(record, launcher, true, 0, pitch, 0x0F))
                return false;

            record.Hp = 0x28;

            return true;
        }

        /// <summary>Steps until the object rests or is removed; the steps taken, or -1 when it
        /// never stopped.</summary>
        private static int Fly(FakeMotionWorld world, UWMobileObjectMotion motion, UWMobileRecord record, out int lowestZ)
        {
            lowestZ = int.MaxValue;

            for (int step = 0; step < 600; step++)
            {
                if (!motion.Step(record))
                    return step + 1;

                if (record.ZPos < lowestZ)
                    lowestZ = record.ZPos;
            }

            return -1;
        }

        /// <summary>The things thrown here: 0x20, a piece of armour (COMOBJ: height 0, radius 2,
        /// elasticity 1, never breaks, culling priority 7 - the water takes it), and 0xE1, a rune
        /// stone (radius 1, elasticity 9, priority 15 - nothing takes it). Every carried thing has
        /// height 0 in COMOBJ.DAT: a point in height, a box across.</summary>
        private const int CommonThing = 0x20;

        private const int ValuableThing = 0xE1;

        private void CheckObjectMotion(DataImport data)
        {
            Check.Group("Object motion (the engine-free core on a small map)");

            // The sine table: the binary's own words, not a rounded sine (entry 45 would be 29268).
            int sin;
            int cos;

            UWMotionTables.SinCos(0x100, out sin, out cos);
            ExpectInt("motion: sine of one step", sin, 804);
            UWMotionTables.SinCos(0x2D00, out sin, out cos);
            ExpectInt("motion: sine entry 45 is the table's 29269", sin, 29269);
            UWMotionTables.SinCos(0x4000, out sin, out cos);
            ExpectInt("motion: sine of a quarter turn", sin, 32767);
            ExpectInt("motion: cosine of a quarter turn", cos, 0);
            UWMotionTables.SinCos(0x0080, out sin, out cos);
            ExpectInt("motion: half a step interpolates to 402", sin, 402);

            // GetCoordinateInDirection: the table over 0x80, times the distance, over 0x100, then
            // pushed away from zero.
            int x = 100;
            int y = 100;

            UWMobileObjectMotion.StepInDirection(0, 7, ref x, ref y);
            ExpectInt("motion: a step north of 7 moves y by 7", y, 107);
            ExpectInt("motion: ... and x not at all", x, 100);
            UWMobileObjectMotion.StepInDirection(0x40, 7, ref x, ref y);
            ExpectInt("motion: a step east of 7 moves x by 7", x, 107);
            UWMobileObjectMotion.StepInDirection(0x20, 7, ref x, ref y);
            ExpectInt("motion: a step north-east of 7 moves x by 5", x, 112);
            ExpectInt("motion: ... and y by 5", y, 112);

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Fail("motion", "no COMOBJ.DAT");

                return;
            }

            UWCommonObjectProperties.Entry common;
            UWCommonObjectProperties.Entry valuable;

            data.GameData.CommonObjectProperties.TryGet(CommonThing, out common);
            data.GameData.CommonObjectProperties.TryGet(ValuableThing, out valuable);
            ExpectBool("motion: the common thing is what the water takes",
                common.ProjectileCulling == 0 && UWLiquidCulling.AlwaysSwallows(common.CullingPriority), true);
            ExpectBool("motion: the valuable thing is what it keeps",
                valuable.ProjectileCulling == 0 && UWLiquidCulling.NeverSwallows(valuable.CullingPriority), true);

            CheckThrowAhead(data, CommonThing);
            CheckWallMirror(data, CommonThing);
            CheckWater(data, CommonThing, ValuableThing);
            CheckDropOff(data, CommonThing);
            CheckStraightDrop(data, CommonThing);
            CheckLaunchRoom(data, CommonThing);
            CheckSchedule(data, CommonThing);
            CheckMissileAtCreature(data);
            CheckBlowTarget(data);
        }

        private void CheckThrowAhead(DataImport data, int itemId)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWMobileRecord record;

            ExpectBool("motion: a throw on open floor finds room", Throw(world, motion, data, itemId, 2, 0, out record), true);

            int startY = (record.TileY * 8) + record.YPos;
            int lowest;
            int steps = Fly(world, motion, record, out lowest);

            ExpectBool("motion: the thrown thing comes to rest", steps > 0, true);
            ExpectInt("motion: it is placed as a lying object", world.Rested, 1);
            ExpectInt("motion: nothing removed it", world.Removed, 0);
            ExpectBool("motion: it lies ahead of the thrower (north)", (world.RestTileY * 8) + world.RestYPos > startY + 8, true);
            ExpectInt("motion: it rests on the floor", world.RestZPos, 16);
            ExpectBool("motion: it never went below the floor", lowest >= 16, true);
            ExpectBool("motion: the floor sounded at least once", world.LandingSounds >= 1, true);
            ExpectInt("motion: it keeps its quality", world.RestQuality, 0x28);

            // The same seed, the same flight: repeatable.
            FakeMotionWorld again = new FakeMotionWorld(_context);
            UWMobileObjectMotion motionAgain = new UWMobileObjectMotion(again, again, data.GameData.CommonObjectProperties);
            UWMobileRecord recordAgain;

            Throw(again, motionAgain, data, itemId, 2, 0, out recordAgain);

            int stepsAgain = Fly(again, motionAgain, recordAgain, out lowest);

            ExpectBool("motion: the same seed gives the same flight",
                stepsAgain == steps && again.RestTileX == world.RestTileX && again.RestTileY == world.RestTileY
                && again.RestXPos == world.RestXPos && again.RestYPos == world.RestYPos, true);
        }

        private void CheckWallMirror(DataImport data, int itemId)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWMobileRecord record;

            // A wall across the way two tiles ahead.
            world.Paint(1, 11, FakeMotionWorld.Size - 2, 11, 0, 0, 0);

            Throw(world, motion, data, itemId, 1, 0, out record);

            bool mirrored = false;
            bool insideWall = false;

            for (int step = 0; step < 600 && !insideWall; step++)
            {
                if (!motion.Step(record))
                    break;

                if (record.HeadingByte == 0x80)
                    mirrored = true;

                insideWall = record.TileY >= 11;
            }

            ExpectBool("motion: never inside the wall", insideWall, false);
            ExpectBool("motion: a head-on wall hit mirrors the heading (north to south)", mirrored, true);
            ExpectInt("motion: it rests before the wall", world.Rested, 1);
            ExpectBool("motion: ... in front of it", world.RestTileY < 11, true);
        }

        private void CheckWater(DataImport data, int common, int valuable)
        {
            // Water from two tiles ahead on: the common thing splashes and is gone, the valuable
            // one splashes and lies on the water floor.
            for (int round = 0; round < 2; round++)
            {
                FakeMotionWorld world = new FakeMotionWorld(_context);
                UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
                UWMobileRecord record;

                world.Paint(1, 10, FakeMotionWorld.Size - 2, FakeMotionWorld.Size - 2, 1, 2, 1);

                int item = round == 0 ? common : valuable;

                Throw(world, motion, data, item, 2, 0, out record);

                int lowest;

                Fly(world, motion, record, out lowest);

                string what = round == 0 ? "a common thing" : "a valuable thing";

                ExpectInt("motion: " + what + " thrown into water splashes", world.Splashes, 1);
                ExpectInt("motion: " + what + " is " + (round == 0 ? "taken by the water" : "not taken"),
                    world.Removed, round == 0 ? 1 : 0);
                ExpectInt("motion: " + what + (round == 0 ? " does not lie there" : " lies on the water floor"),
                    world.Rested, round == 0 ? 0 : 1);
            }
        }

        private void CheckDropOff(DataImport data, int itemId)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWMobileRecord record;

            // The thrower stands on a plateau of height 6 that ends two tiles ahead; beyond it the
            // floor is 2 - the thing lands on the plateau or flies over its edge, and comes to rest
            // on the lower floor.
            world.Paint(1, 1, FakeMotionWorld.Size - 2, 10, 1, 6, 0);

            UWCommonObjectProperties.Entry player;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player);

            record = new UWMobileRecord { Object = new UWObject((ushort)itemId), Index = 1024 };

            UWMobileObjectMotion.Launcher launcher = new UWMobileObjectMotion.Launcher
            {
                Index = 1, IsCreature = true, IsPlayer = true, TileX = 8, TileY = 8, XPos = 4, YPos = 4, ZPos = 48,
                Octant = 0, FineHeadingBits = 0, Height = player.Height, Radius = player.Radius
            };

            ExpectBool("motion: a throw from the plateau finds room", motion.TryLaunch(record, launcher, true, 0, 1, 0x0F), true);

            int lowest;
            int steps = Fly(world, motion, record, out lowest);

            ExpectBool("motion: the thing comes to rest beyond the edge", steps > 0 && world.Rested == 1, true);
            ExpectBool("motion: ... on the lower floor", world.RestTileY > 10, true);
            ExpectInt("motion: ... at the lower floor's height", world.RestZPos, 16);

            // The owner byte at the launch (missile_fire, combat/MISSILE.C:290-300): the player's 1;
            // a source that is no creature - the trap's spot (UWMissileWorld.LaunchFromSpot) - 0.
            UWMobileRecord trapArrow = new UWMobileRecord { Object = new UWObject(0x12), Index = 1025 };
            UWMobileObjectMotion.Launcher spot = new UWMobileObjectMotion.Launcher
            {
                Index = 0, TileX = 8, TileY = 8, XPos = 4, YPos = 4, ZPos = 60, Octant = 0, FineHeadingBits = 0, Height = 0,
                Radius = 0
            };

            ExpectBool("motion: the player's throw is his (owner 1), a trap's arrow nobody's (owner 0)",
                record.Owner == UWMissileHitRules.PlayerOwner && motion.TryLaunch(trapArrow, spot, true, 0, 0, 0x14)
                && trapArrow.Owner == 0, true);
        }

        private void CheckStraightDrop(DataImport data, int itemId)
        {
            // The rounding of a descending step: with gravity the vertical speed becomes -256,
            // the rate 64, dz -0x1000 - an exact multiple of 0x800, which the original rounds to
            // THREE coarse z instead of two (motion-core.md 9, quirk 4).
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);

            world.Paint(1, 1, FakeMotionWorld.Size - 2, FakeMotionWorld.Size - 2, 1, 0, 0);

            UWMobileRecord record = new UWMobileRecord
            {
                Object = new UWObject((ushort)itemId), Index = 1024, TileX = 8, TileY = 8, XPos = 4, YPos = 4, ZPos = 40,
                FineX = (8 << 8) + (4 << 5) + 0xF, FineY = (8 << 8) + (4 << 5) + 0xF, FineZ = 40 << 3,
                HeadingByte = 0, SpeedByte = 0, GravityBit = true, VzField = 13, Period = 1, Phase = 1, Hp = 0x28
            };

            ExpectBool("motion: a straight drop steps", motion.Step(record), true);
            ExpectInt("motion: ... three coarse z in the first step, not two", record.ZPos, 37);
            ExpectInt("motion: ... keeps its place", record.XPos, 4);
            ExpectInt("motion: ... stores the vertical speed in steps of 64", record.VzField, 12);
        }

        private void CheckLaunchRoom(DataImport data, int itemId)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWMobileRecord record;
            UWCommonObjectProperties.Entry player;
            UWCommonObjectProperties.Entry item;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player);
            data.GameData.CommonObjectProperties.TryGet(itemId, out item);

            // The start lies both radii plus four eighths ahead.
            Throw(world, motion, data, itemId, 0, 0, out record);

            int expected = (8 * 8) + 4 + player.Radius + item.Radius + 4;

            ExpectInt("motion: the start lies radii + 4 eighths ahead", (record.TileY * 8) + record.YPos, expected);
            ExpectInt("motion: ... five sixths of the thrower's height up", record.ZPos, 16 + ((player.Height * 5) / 6));
            ExpectInt("motion: ... due one unit after the clock", record.Phase, 1);
            ExpectInt("motion: ... every unit", record.Period, 1);

            // A wall right ahead: no room.
            FakeMotionWorld blocked = new FakeMotionWorld(_context);
            UWMobileObjectMotion motionBlocked = new UWMobileObjectMotion(blocked, blocked, data.GameData.CommonObjectProperties);

            blocked.Paint(1, 9, FakeMotionWorld.Size - 2, 9, 0, 0, 0);
            ExpectBool("motion: a throw into a wall finds no room", Throw(blocked, motionBlocked, data, itemId, 0, 0, out record), false);

            // A man-sized creature standing at the start (height 23, up to the missile's z): no
            // room either. A short one is flown over - a level fireball passes a bloodworm.
            FakeMotionWorld crowded = new FakeMotionWorld(_context);
            UWMobileObjectMotion motionCrowded = new UWMobileObjectMotion(crowded, crowded, data.GameData.CommonObjectProperties);

            crowded.AddBody(8, 9, new UWMotionBody { Index = 7, ItemId = UWObjectMechanics.AdventurerObjectId, XPos = 4, YPos = 3, ZPos = 16, IsMobile = true, IsCreature = true });
            ExpectBool("motion: a throw into a man-sized creature finds no room", Throw(crowded, motionCrowded, data, itemId, 0, 0, out record), false);

            FakeMotionWorld low = new FakeMotionWorld(_context);
            UWMobileObjectMotion motionLow = new UWMobileObjectMotion(low, low, data.GameData.CommonObjectProperties);

            low.AddBody(8, 9, new UWMotionBody { Index = 7, ItemId = UWObjectMechanics.AdventurerObjectId, XPos = 4, YPos = 3, ZPos = 2, IsMobile = true, IsCreature = true });
            ExpectBool("motion: a throw over a creature's head finds room", Throw(low, motionLow, data, itemId, 0, 0, out record), true);
        }

        private void CheckSchedule(DataImport data, int itemId)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWMobileRecord record;
            UWCritterClock clock = new UWCritterClock();

            Throw(world, motion, data, itemId, 3, 0, out record);

            // Launched at clock 0 it is due at 1 - and the due test wants the clock PAST the
            // phase, so the first unit leaves it, the second steps it (seg007_1798_3825).
            clock.Advance(16, false);
            ExpectBool("motion: the first clock unit leaves a launched missile", motion.RunDueSteps(record, clock), true);
            ExpectInt("motion: ... its phase stays", record.Phase, 1);
            clock.Advance(16, false);
            motion.RunDueSteps(record, clock);
            ExpectInt("motion: the second unit steps it, a unit on", record.Phase, 2);

            // Speed halves the world: 32 ticks are one unit.
            clock.Advance(32, true);
            motion.RunDueSteps(record, clock);
            ExpectInt("motion: under Speed 32 ticks are one step", record.Phase, 3);
        }
        /// <summary>
        /// A magic missile (0x17: weightless, elasticity 0, culling 8) at a goblin on the floor, shot
        /// level or a little down from the player's launch height (five sixths of 23 = 19, the goblin
        /// 20 high): the hit is reported once, the bounce of elasticity 0 leaves it no speed, it comes
        /// to rest at once and the landing's culling removes it - it vanishes at the creature. Acid
        /// (0x16, not weightless) falls at the creature and is removed where it lands. Shot from
        /// above onto a creature's HEAD the vertical pass lands on it and, the creature being nothing
        /// to stand on, the missile HOPS off (DoCollision, see the hop in UWMotionCore) and vanishes
        /// where it lands - the mountainman is 18 high, one below the launch height, so a shot a
        /// little down at one lands on its head.
        /// </summary>
        private void CheckMissileAtCreature(DataImport data)
        {
            foreach (int packed in new[] { 0x1700, 0x17FF, 0x17FE, 0x1600 })
            {
                int itemId = packed >> 8;
                int pitch = (sbyte)(packed & 0xFF);
                FakeMotionWorld world = new FakeMotionWorld(_context);
                UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
                UWMobileRecord record;

                world.AddBody(8, 10, new UWMotionBody { Index = 5, ItemId = GoblinKind, XPos = 4, YPos = 4, ZPos = 16, IsMobile = true, IsCreature = true });

                Throw(world, motion, data, itemId, pitch, 0, out record);

                int lowest;
                int steps = Fly(world, motion, record, out lowest);
                string name = (itemId == 0x17 ? "magic missile" : "acid") + " at pitch " + pitch;

                ExpectBool("motion: the " + name + " hits the creature", world.Log.Contains("missile 1024 hits 5"), true);
                ExpectInt("motion: ... is removed", world.Removed, 1);
                ExpectInt("motion: ... never lies down", world.Rested, 0);
                ExpectBool("motion: ... within " + (itemId == 0x17 ? "six" : "twelve") + " steps (" + steps + ")",
                    steps > 0 && steps <= (itemId == 0x17 ? 6 : 12), true);
                ExpectBool("motion: ... at the creature's tile", record.TileY == 10, true);
            }

            // From a ledge onto the goblin's head: the hop.
            FakeMotionWorld above = new FakeMotionWorld(_context);
            UWMobileObjectMotion motionAbove = new UWMobileObjectMotion(above, above, data.GameData.CommonObjectProperties);
            UWMobileRecord recordAbove;

            above.AddBody(8, 10, new UWMotionBody { Index = 5, ItemId = GoblinKind, XPos = 4, YPos = 4, ZPos = 16, IsMobile = true, IsCreature = true });
            Throw(above, motionAbove, data, 0x17, -5, 0, out recordAbove, 40);

            bool hopped = false;

            for (int step = 0; step < 60; step++)
            {
                if (!motionAbove.Step(recordAbove))
                    break;

                if (recordAbove.SpeedByte == 5 && recordAbove.GravityBit)
                    hopped = true;
            }

            ExpectBool("motion: a magic missile coming down on the creature's head hits it", above.Log.Contains("missile 1024 hits 5"), true);
            ExpectBool("motion: ... and hops off (speed 5, gravity on)", hopped, true);
            ExpectInt("motion: ... and is removed where it lands", above.Removed, 1);
        }

        /// <summary>The open door 0x14C (radius 3, height 128) and the goblin of audit B5, as SAVE4
        /// has them on level 1: both on one tile at fine 3/3, the door raised to z 120, the goblin
        /// at 96. The map here is shifted: the player's tile 13/43 is 13/13.</summary>
        private const int BlowDoorKind = 0x14C;

        private static int Blow(FakeMotionWorld world, DataImport data, int x8, int y8, int z, int attackerX8,
            int attackerY8, out UWMotionCore core)
        {
            core = new UWMotionCore(world, data.GameData.CommonObjectProperties);
            core.Mover = new UWMotionBody { Index = 1, ItemId = 0x7F, IsMobile = true, IsCreature = true };

            // The fist's radius 2: the probe's radius 3 and height (2 * 2 + 1) * 4.
            core.SetCalc(x8, y8, z, 3, 20, 1);

            return UWPlayerAttack.PickBlowTarget(core, attackerX8, attackerY8, null);
        }

        private void CheckBlowTarget(DataImport data)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.AddBody(12, 14, new UWMotionBody { Index = 4096, ItemId = BlowDoorKind, XPos = 3, YPos = 3, ZPos = 120 });
            world.AddBody(12, 14, new UWMotionBody { Index = 5, ItemId = GoblinKind, XPos = 3, YPos = 3, ZPos = 96, IsMobile = true, IsCreature = true });

            // From the load position (fine 4/4 of tile 13/13, heading 315 degrees) move_along puts
            // the probe 5 eighths ahead at 104/112; a slash's bottom is 96 + 23 / 3.
            UWMotionCore core;
            int found = Blow(world, data, 104, 112, 103, 108, 108, out core);

            ExpectInt("blow: from the load spot the door's box is struck (B5)",
                found >= 0 ? core.Records[found].Body.Index : found, 4096);

            // A stab's probe (bottom 96, top 116) passes below the raised open door.
            found = Blow(world, data, 104, 112, 96, 108, 108, out core);
            ExpectInt("blow: ... a stab passes below the open door, no wall test", found, UWPlayerAttack.BlowStruckNothing);

            // Two eighths closer to the corner the goblin's box (radius 2 less one) is in reach too;
            // it lies as near as the door and comes first by its lower bottom.
            found = Blow(world, data, 102, 114, 103, 106, 110, out core);
            ExpectInt("blow: closer to the corner the goblin is struck (B5)",
                found >= 0 ? core.Records[found].Body.Index : found, 5);

            // In the open room nothing is in the probe: the terrain decides.
            found = Blow(world, data, 160, 160, 103, 164, 156, out core);
            ExpectInt("blow: nothing in the probe leaves it to the wall test", found, UWPlayerAttack.BlowFoundNothing);

            // An ally is struck only as the last record with nothing before it.
            FakeMotionWorld allies = new FakeMotionWorld(_context);

            allies.AddBody(12, 14, new UWMotionBody { Index = 5, ItemId = GoblinKind, XPos = 3, YPos = 3, ZPos = 96, IsMobile = true, IsCreature = true });
            core = new UWMotionCore(allies, data.GameData.CommonObjectProperties);
            core.Mover = new UWMotionBody { Index = 1, ItemId = 0x7F, IsMobile = true, IsCreature = true };
            core.SetCalc(102, 114, 103, 3, 20, 1);
            found = UWPlayerAttack.PickBlowTarget(core, 106, 110, body => body.Index == 5);
            ExpectInt("blow: an ally alone in the probe is struck", found >= 0 ? core.Records[found].Body.Index : found, 5);
        }
    }
}
