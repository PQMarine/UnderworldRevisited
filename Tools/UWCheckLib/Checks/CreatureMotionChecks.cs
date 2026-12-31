using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A CREATURE ON THE MOTION CORE: real steps of a
    /// goblin, a bat and a lurker on the small map of the object checks, with the real COMOBJ.DAT
    /// and critter table and the original's RNG. What the land callback decides at a wall, a
    /// door, the player, a water edge, a drop and lava; the flier's ceiling; the swimmer's bank;
    /// the clock under Freeze Time and the easy step; the push.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int GoblinKind = 0x47;

        private const int BatKind = 0x41;

        private const int FireElementalKind = 0x78;

        /// <summary>Tyball's kind: a lava-proof flier (COMOBJ byte 8 bit 3, byte 0x0A 0xA0).</summary>
        private const int TyballKind = 0x7B;

        private const int ClosedDoorId = UWObjectIds.FirstClosedDoor;

        private static int FindKind(DataImport data, bool flier, bool swimmer)
        {
            for (int id = 0x40; id < 0x80; id++)
            {
                UWObjectClassProperties.Critter row;

                if (data.GameData.ObjectClassProperties.TryGetCritter(id, out row) && row.IsFlier == flier && row.IsSwimmer == swimmer)
                    return id;
            }

            return -1;
        }

        private void CheckCreatureMotion(DataImport data)
        {
            Check.Group("Creature motion (the engine-free core, stage 2)");

            if (data == null || data.GameData.CommonObjectProperties == null || data.GameData.ObjectClassProperties == null)
            {
                Fail("creature motion", "no COMOBJ.DAT or OBJECTS.DAT");

                return;
            }

            UWObjectClassProperties.Critter goblin;

            ExpectBool("creature motion: the goblin walks", data.GameData.ObjectClassProperties.TryGetCritter(GoblinKind, out goblin)
                && UWCreatureMotion.KindOf(goblin) == UWCreatureMotion.Kind.Land, true);

            int flier = FindKind(data, true, false);
            int swimmer = FindKind(data, false, true);

            ExpectBool("creature motion: a flier and a swimmer exist in the table", flier > 0 && swimmer > 0, true);

            CheckCreatureWalk(data);
            CheckCreatureWalls(data);
            CheckCreatureObjects(data);
            CheckCreatureWaterEdge(data);
            CheckCreatureDrop(data);
            CheckCreatureLava(data);

            if (flier > 0)
                CheckFlier(data, flier);

            if (swimmer > 0)
                CheckSwimmer(data, swimmer);

            CheckCreatureClock();
            CheckCreaturePush();
            CheckBumpSetsPath(data);
            CheckSlope(data);
            CheckTileRoute();
            CheckTileTraverse(data);
        }

        private UWCreatureMotion NewCreatureMotion(DataImport data, out FakeMotionWorld world)
        {
            Session.Quirks.ResetHandlers();
            world = new FakeMotionWorld(_context);

            return new UWCreatureMotion(world, data.GameData.CommonObjectProperties);
        }

        /// <summary>Open floor: speed 8 over 64 ticks is 8 * 47 * 64 / 0x2000 = 2.9 eighths along
        /// +y, so the creature goes from eighth 4 to 6 or 7 (the random spot inside the eighth
        /// decides), stays on its height and in its column, and nothing collides.</summary>
        private void CheckCreatureWalk(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);
            UWNpc npc = MakeCreature(GoblinKind, 8, 8, 4, 4, 16, 0, 8);

            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: a walk on open floor collides with nothing", step.Collided, false);
            ExpectInt("creature motion: ... keeps its column", npc.FineX, 4);
            ExpectBool("creature motion: ... advances 2.9 eighths along +y", npc.RecordTileY == 8 && (npc.FineY == 6 || npc.FineY == 7), true);
            ExpectInt("creature motion: ... stays on the floor", npc.ZPos, 16);
            ExpectInt("creature motion: ... keeps its heading", npc.FineHeading, 0);
            ExpectInt("creature motion: ... keeps its speed byte", npc.Speed, 8);
            ExpectBool("creature motion: ... is not stuck", step.Stuck, false);
            ExpectInt("creature motion: ... stands on the ground (contact state 0)", npc.TileState, 0);

            // Across a tile edge the record's tile changes and the host is told to relink.
            npc = MakeCreature(GoblinKind, 8, 8, 4, 7, 16, 0, 8);
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);
            ExpectBool("creature motion: a walk across the tile edge reports the relink", step.TileChanged && step.OldTileY == 8, true);
            ExpectInt("creature motion: ... into the next tile", npc.RecordTileY, 9);

            // Standing still is no physics at all.
            npc = MakeCreature(GoblinKind, 8, 8, 4, 4, 16, 0, 0);
            npc.IsStanding = true;
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);
            ExpectBool("creature motion: standing with speed 0 runs no physics", !step.Collided && npc.FineY == 4, true);
        }

        /// <summary>A wall ahead: head-on the step stops before it with the heading kept; at 45
        /// degrees the slide turns the heading along the wall (HeadingDeflected, the core's
        /// TurnAlongWall) and the creature moves sideways instead of stopping.</summary>
        private void CheckCreatureWalls(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(0, 10, FakeMotionWorld.Size - 1, 10, 0, 2, 0);

            UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: a wall head-on collides", step.Collided, true);
            ExpectBool("creature motion: ... without an object", step.HitObject, false);
            ExpectInt("creature motion: ... keeps the heading", npc.FineHeading, 0);
            ExpectBool("creature motion: ... and the creature stays before the wall", npc.RecordTileY == 9, true);

            npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0x20, 8);
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: a wall at 45 degrees deflects the heading", step.HeadingDeflected, true);
            ExpectBool("creature motion: ... along the wall (east or west)", npc.FineHeading == 0x40 || npc.FineHeading == 0xC0, true);
            ExpectBool("creature motion: ... and the creature moved sideways", npc.FineX != 4 || npc.RecordTileX != 8, true);
            ExpectBool("creature motion: ... staying before the wall", npc.RecordTileY == 9, true);
        }

        /// <summary>A closed door in the next tile is reported as such with its index; the
        /// player's body as an object hit with item 0x7F.</summary>
        private void CheckCreatureObjects(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.AddBody(8, 10, new UWMotionBody { Index = 50, ItemId = ClosedDoorId, XPos = 4, YPos = 4, ZPos = 16 });

            // Six eighths from the door's centre: the step of 2.9 brings the goblin's radius 2
            // into the door's radius 3.
            UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 6, 16, 0, 8);
            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: a closed door ahead is hit", step.Collided && step.HitObject, true);
            ExpectBool("creature motion: ... and reported as a closed door", step.HitClosedDoor, true);
            ExpectInt("creature motion: ... with its index", step.HitObjectIndex, 50);
            ExpectBool("creature motion: ... not as a creature", step.HitObjectIsCreature, false);
            ExpectInt("creature motion: ... the heading kept", npc.FineHeading, 0);

            motion = NewCreatureMotion(data, out world);
            world.AddBody(8, 10, new UWMotionBody
            {
                Index = 1,
                ItemId = UWObjectMechanics.AdventurerObjectId,
                XPos = 4,
                YPos = 3,
                ZPos = 16,
                IsMobile = true,
                IsCreature = true
            });

            // Creature against creature the scan takes one off both radii (ScanForCollisions'
            // NPC shrink), so the bodies have to come within 2 eighths: 4 - 2.9.
            npc = MakeCreature(GoblinKind, 8, 9, 4, 7, 16, 0, 8);
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: the player ahead is hit", step.Collided && step.HitObject, true);
            ExpectInt("creature motion: ... as item 0x7F", step.HitObjectItemId, UWObjectMechanics.AdventurerObjectId);
            ExpectBool("creature motion: ... a creature, not a door", step.HitObjectIsCreature && !step.HitClosedDoor, true);
            ExpectBool("creature motion: ... and the creature stays two eighths off his centre", (10 * 8) + 3 - npc.EighthsY >= 2, true);
        }

        /// <summary>Water ahead on the same floor: a creature without a path stops at the edge
        /// (it cannot be pushed in); one with a path walks
        /// on and drowns when water alone is under it.</summary>
        private void CheckCreatureWaterEdge(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(0, 10, FakeMotionWorld.Size - 1, 12, 1, 2, 1);

            UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            StepResult step = default(StepResult);

            for (int at = 0; at < 3 && !step.Drowned; at++)
                step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: water ahead stops a creature without a path", step.Collided && !step.Drowned, true);
            ExpectBool("creature motion: ... before the water", npc.RecordTileY == 9, true);

            npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            npc.HasPath = true;

            bool drowned = false;

            for (int at = 0; at < 4 && !drowned; at++)
                drowned = motion.Step(npc, 5, UWCreatureMotion.Kind.Land).Drowned;

            ExpectBool("creature motion: with a path it walks in and drowns", drowned, true);
            ExpectBool("creature motion: ... in the water tile", npc.RecordTileY >= 10, true);
        }

        /// <summary>A ledge of two floor levels ahead: without a path the creature stops at the
        /// edge; with one it steps over, is stuck in the air (gravity on, interval 1) and lands
        /// on the lower floor within a few updates.</summary>
        private void CheckCreatureDrop(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(0, 10, FakeMotionWorld.Size - 1, FakeMotionWorld.Size - 2, 1, 0, 0);

            UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: a drop ahead stops a creature without a path", step.Collided && !step.Stuck, true);
            ExpectBool("creature motion: ... on the upper floor", npc.RecordTileY == 9 && npc.ZPos == 16, true);

            npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            npc.HasPath = true;

            bool stuck = false;
            bool gravity = false;

            for (int at = 0; at < 3 && !stuck; at++)
            {
                stuck = motion.Step(npc, 5, UWCreatureMotion.Kind.Land).Stuck;
                gravity |= npc.Gravity;
            }

            ExpectBool("creature motion: with a path it steps over the edge and is stuck in the air", stuck, true);
            ExpectBool("creature motion: ... with gravity on and interval 1", gravity && npc.Interval == 1, true);

            for (int at = 0; at < 12 && npc.ZPos > 0; at++)
                motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectInt("creature motion: ... and lands on the lower floor", npc.ZPos, 0);
        }

        /// <summary>Lava ahead stops a goblin without a path; a fire elemental walks on, and after it
        /// the goblin still stops: the original sets the lava flag back into the land block after
        /// the elemental's step, where it was from the start (Exhumed audit row 8). Tyball's step
        /// leaves the flag in the flier block for the session, until the handlers are reset.</summary>
        private void CheckCreatureLava(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(0, 10, FakeMotionWorld.Size - 1, 12, 1, 2, 2);

            UWNpc npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: lava ahead stops a goblin without a path", step.Collided && npc.RecordTileY == 9, true);
            ExpectBool("creature motion: no block keeps the lava flag yet", Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Land], false);

            UWCommonObjectProperties.Entry golem;

            data.GameData.CommonObjectProperties.TryGet(FireElementalKind, out golem);
            ExpectBool("creature motion: the fire elemental is lava-proof (COMOBJ byte 8 bit 3)",
                (golem.Resistances & UWCreatureMotion.LavaProofResistanceBit) != 0, true);

            npc = MakeCreature(FireElementalKind, 8, 9, 4, 4, 16, 0, 8);

            for (int at = 0; at < 3 && npc.RecordTileY == 9; at++)
                step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("creature motion: the fire elemental walks onto the lava", npc.RecordTileY >= 10, true);
            ExpectBool("creature motion: ... and the land block is marked (it held the flag from the start)",
                Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Land], true);

            npc = MakeCreature(GoblinKind, 8, 9, 4, 4, 16, 0, 8);
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);
            ExpectBool("creature motion: after the golem a goblin still stops at the lava", step.Collided && npc.RecordTileY == 9, true);
            ExpectBool("creature motion: ... and the flier block is untouched", Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Flier], false);

            npc = MakeCreature(TyballKind, 8, 4, 4, 4, 32, 0, 4);
            motion.Step(npc, 5, UWCreatureMotion.Kind.Flier);
            ExpectBool("creature motion: Tyball's update leaves the lava flag in the flier block",
                Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Flier], true);

            Session.Quirks.ResetHandlers();
            ExpectBool("creature motion: ... until the handlers are reset", Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Flier], false);

            // On lava the burn comes on one update in five: over many updates some, not all.
            motion = NewCreatureMotion(data, out world);
            world.Paint(0, 0, FakeMotionWorld.Size - 1, FakeMotionWorld.Size - 1, 1, 2, 2);
            npc = MakeCreature(GoblinKind, 8, 8, 4, 4, 16, 0, 0);
            npc.TileState = 2;

            int burns = 0;

            for (int at = 0; at < 40; at++)
            {
                npc.Speed = 1;
                npc.FineHeading = (at * 0x40) & 0xFF;

                if (motion.Step(npc, 5, UWCreatureMotion.Kind.Land).LavaBurn)
                    burns++;
            }

            ExpectBool("creature motion: a creature moving on lava burns on about one update in five", burns > 2 && burns < 20, true);
        }

        /// <summary>A flier: pitch 18 climbs (vz +128 per tick), pitch 14 sinks but not below
        /// the floor; a raised floor ahead (the step flag 0x100) is the "ceiling" mark of the
        /// flier's callback, which pushes it up (vz 0x80, pitch 18) so the brain climbs over.</summary>
        private void CheckFlier(DataImport data, int kind)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);
            UWNpc npc = MakeCreature(kind, 8, 8, 4, 4, 32, 0, 4);

            npc.Pitch = UWCritterRules.FlierPitchUp;

            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Flier);

            ExpectBool("creature motion: a flier with pitch 18 climbs", npc.ZPos > 32, true);
            ExpectBool("creature motion: ... and is never stuck in the air", step.Stuck, false);

            npc = MakeCreature(kind, 8, 8, 4, 4, 20, 0, 4);
            npc.Pitch = UWCritterRules.FlierPitchDown;

            for (int at = 0; at < 4; at++)
                motion.Step(npc, 5, UWCreatureMotion.Kind.Flier);

            ExpectBool("creature motion: a flier with pitch 14 sinks to the floor and not below", npc.ZPos == 16, true);

            npc = MakeCreature(kind, 8, 8, 4, 4, 0x70, 0, 4);
            npc.Pitch = UWCritterRules.FlierPitchUp;

            for (int at = 0; at < 6; at++)
                motion.Step(npc, 5, UWCreatureMotion.Kind.Flier);

            ExpectBool("creature motion: a flier climbing under the ceiling stays below 0x80", npc.ZPos < 0x80, true);

            world.Paint(0, 10, FakeMotionWorld.Size - 1, 12, 1, 6, 0);
            npc = MakeCreature(kind, 8, 9, 4, 4, 16, 0, 4);

            bool ceiling = false;

            for (int at = 0; at < 4 && !ceiling; at++)
                ceiling = motion.Step(npc, 5, UWCreatureMotion.Kind.Flier).TouchedCeiling;

            ExpectBool("creature motion: a raised floor ahead gives a flier the ceiling mark", ceiling, true);
        }

        /// <summary>A swimmer: moves through water, and the bank (plain floor ahead) collides.</summary>
        private void CheckSwimmer(DataImport data, int kind)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(4, 4, 12, 12, 1, 1, 1);

            UWNpc npc = MakeCreature(kind, 8, 8, 4, 4, 8, 0, 4);
            npc.TileState = 1;

            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Swimmer);

            ExpectBool("creature motion: a swimmer moves through the water", !step.Collided && npc.FineY > 4, true);

            npc = MakeCreature(kind, 8, 12, 4, 4, 8, 0, 4);
            npc.TileState = 1;

            for (int at = 0; at < 3 && !step.Collided; at++)
                step = motion.Step(npc, 5, UWCreatureMotion.Kind.Swimmer);

            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Swimmer);
            ExpectBool("creature motion: the bank ahead collides", step.Collided, true);
            ExpectBool("creature motion: ... and the swimmer stays in the water", npc.RecordTileY <= 12, true);
        }

        /// <summary>The clock: under Freeze Time the units are consumed and the phase stands
        /// still; the easy step gives 4 units, 2 under Speed; Speed keeps the odd unit.</summary>
        private static void CheckCreatureClock()
        {
            UWCritterClock clock = new UWCritterClock();

            ExpectInt("creature clock: a frozen frame hands out no units", clock.Advance(64, false, true), 0);
            ExpectInt("creature clock: ... the phase stands still", clock.Phase, 0);
            ExpectInt("creature clock: ... the game clock runs on", (int)clock.Clock, 64);
            ExpectInt("creature clock: the next frame after the freeze gives its own units only", clock.Advance(32, false, false), 2);
            ExpectInt("creature clock: ... phase 2", clock.Phase, 2);
            ExpectInt("creature clock: the easy step gives 4 units", clock.AdvanceFixedStep(false), 4);
            ExpectInt("creature clock: ... 2 under Speed", clock.AdvanceFixedStep(true), 2);
            ExpectInt("creature clock: ... none while frozen", clock.AdvanceFixedStep(false, true), 0);
            ExpectInt("creature clock: Speed keeps the odd unit", clock.Advance(16, true), 0);
            ExpectInt("creature clock: ... and hands it out with the next", clock.Advance(16, true), 1);
        }

        private void CheckCreaturePush()
        {
            UWNpc npc = MakeCreature(GoblinKind, 8, 8, 4, 4, 16, 0, 0);

            UWCreatureMotion.Push(npc, 0x4000, UWCreatureMotion.PushSpeed, 0);
            ExpectInt("creature push: the heading byte is the pusher's", npc.FineHeading, 0x40);
            ExpectInt("creature push: the speed byte is 5", npc.Speed, 5);
            ExpectInt("creature push: the pitch stays level", npc.Pitch, 16);
            ExpectBool("creature push: the position stays", npc.FineX == 4 && npc.FineY == 4, true);
        }
        /// <summary>
        /// A bump against the player at the pool (SAVE4 level 1): a goblin walking at him on the bank stops at the water
        /// without a path; one that has touched him carries the "collided with a mobile" bit -
        /// byte 0x15 bit 7, the same bit as "has a path" (CollideObjects, see UWMotionCore) - and
        /// walks on into the water and drowns. The bank is floor 10, the pool floor 9.
        /// </summary>
        private void CheckBumpSetsPath(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(8, 11, 16, 19, 1, 10, 0);
            world.Paint(11, 14, 12, 16, 1, 9, 1);
            world.AddBody(11, 15, new UWMotionBody { Index = 1, ItemId = UWObjectMechanics.AdventurerObjectId, XPos = 4, YPos = 4, ZPos = 72, IsMobile = true, IsCreature = true });

            UWNpc npc = MakeCreature(GoblinKind, 10, 15, 4, 4, 80, 0x40, 8);
            StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("pool: a goblin without a path stops at the bank", step.Collided && !step.Drowned && npc.RecordTileX == 10, true);
            ExpectBool("pool: ... and has no path bit", npc.HasPath, false);

            // The bump: the player on open floor right in front of the goblin.
            motion = NewCreatureMotion(data, out world);
            world.AddBody(8, 10, new UWMotionBody { Index = 1, ItemId = UWObjectMechanics.AdventurerObjectId, XPos = 4, YPos = 3, ZPos = 16, IsMobile = true, IsCreature = true });
            npc = MakeCreature(GoblinKind, 8, 9, 4, 7, 16, 0, 8);
            step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

            ExpectBool("pool: a bump against the player is a hit on item 0x7F", step.HitObject && step.HitObjectItemId == UWObjectMechanics.AdventurerObjectId, true);
            ExpectBool("pool: ... and sets the path bit (byte 0x15 bit 7)", npc.HasPath, true);

            // With the bit the goblin follows into the pool: over the water it is airborne (the
            // bank corners no longer hold it up), falls with gravity at interval 1, lands in the
            // water and drowns. The player stands further in, out of contact - against his body
            // every sub-step would be undone and the goblin would hang in the air.
            motion = NewCreatureMotion(data, out world);
            world.Paint(8, 11, 16, 19, 1, 10, 0);
            world.Paint(11, 14, 12, 16, 1, 9, 1);
            world.AddBody(12, 15, new UWMotionBody { Index = 1, ItemId = UWObjectMechanics.AdventurerObjectId, XPos = 4, YPos = 4, ZPos = 72, IsMobile = true, IsCreature = true });
            npc = MakeCreature(GoblinKind, 10, 15, 4, 4, 80, 0x40, 8);
            npc.HasPath = true;

            bool drowned = false;

            for (int at = 0; at < 8 && !drowned; at++)
            {
                drowned = motion.Step(npc, 5, UWCreatureMotion.Kind.Land).Drowned;
                npc.Speed = 8;
                npc.FineHeading = 0x40;
                npc.IsStanding = false;
            }

            ExpectBool("pool: with the bit it walks into the pool and drowns", drowned, true);
        }
        /// <summary>A slope (tile type 8, rising with x, from floor 2 to 3): the creature walks
        /// up and down it in eighth-steps, its height following the slope, never stuck.</summary>
        private void CheckSlope(DataImport data)
        {
            FakeMotionWorld world;
            UWCreatureMotion motion = NewCreatureMotion(data, out world);

            world.Paint(9, 4, 9, 12, 8, 2, 0);
            world.Paint(10, 4, 14, 12, 1, 3, 0);

            UWNpc npc = MakeCreature(GoblinKind, 7, 8, 4, 4, 16, 0x40, 8);
            bool stuck = false;
            bool collided = false;
            int top = 0;

            for (int at = 0; at < 14; at++)
            {
                StepResult step = motion.Step(npc, 5, UWCreatureMotion.Kind.Land);

                stuck |= step.Stuck;
                collided |= step.Collided;
                top = Math.Max(top, npc.ZPos);

                if (at == 6)
                    npc.FineHeading = 0xC0;

                npc.Speed = 8;
                npc.Interval = 4;
                npc.IsStanding = false;
            }

            ExpectBool("slope: a goblin walks up and down a slope without a collision", collided, false);
            ExpectBool("slope: ... and is never stuck", stuck, false);
            ExpectInt("slope: ... reaches the upper floor", top, 24);
            ExpectBool("slope: ... and is back on the lower floor", npc.RecordTileX == 7 && npc.ZPos == 16, true);
        }
        /// <summary>The straight line and the path search of UWTileRoute with a plain triple test
        /// (solid tiles of the small map block, nothing else): the line's tile sequence, a wall
        /// across it, the untested adjacent goal, a path around a wall, the zero budget.</summary>
        private void CheckTileRoute()
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWTileRoute route = new UWTileRoute();
            int tested = 0;

            UWTileRoute.TripleDelegate triple = (int ax, int ay, int bx, int by, int cx, int cy,
                int heightIn, ref int heightOut, ref int cost, out bool climb) =>
            {
                climb = false;
                heightOut = heightIn;
                tested++;

                int type;
                int floor;
                int terrain;

                // The middle tile: solid blocks, water (terrain 1) blocks; the next tile: solid
                // blocks (the walls between), its terrain is not looked at - the shape of the
                // original's triple test.
                if (!world.TryGetTile(bx, by, out type, out floor, out terrain) || type == 0 || terrain == 1)
                    return false;

                if (cx != 0 && (!world.TryGetTile(cx, cy, out type, out floor, out terrain) || type == 0))
                    return false;

                return true;
            };

            ExpectInt("route: a line to the same tile", route.StraightLine(8, 8, 8, 8, 2, triple), UWTileRoute.LineSameTile);
            ExpectInt("route: a line over open floor is clear", route.StraightLine(8, 8, 12, 10, 2, triple), UWTileRoute.LineClear);
            ExpectBool("route: ... it starts at the start and ends at the destination",
                route.Tiles[0] == new UWTilePos(8, 8) && route.Tiles[route.Tiles.Count - 1] == new UWTilePos(12, 10), true);
            ExpectBool("route: ... with 7 tiles (4 along x, 2 carried along y, the start)", route.Tiles.Count == 7, true);
            ExpectBool("route: ... every tile adjacent to the one before", AdjacentChain(route.Tiles), true);

            world.Paint(10, 4, 10, 12, 0, 2, 0);
            ExpectInt("route: a wall across the line blocks it", route.StraightLine(8, 8, 12, 8, 2, triple), UWTileRoute.LineBlocked);

            // The path around the wall (it ends at y 12, the room is open from 13 on).
            ExpectBool("route: the search finds a way round the wall", route.FindPath(8, 8, 2, 12, 8, 2, 4, triple), true);
            ExpectBool("route: ... from the start to the goal", route.Tiles[0] == new UWTilePos(8, 8) && route.Tiles[route.Tiles.Count - 1] == new UWTilePos(12, 8), true);
            ExpectBool("route: ... adjacent tiles all the way", AdjacentChain(route.Tiles), true);
            ExpectBool("route: ... and never through the wall", !route.Tiles.Exists(t => t.X == 10 && t.Y >= 4 && t.Y <= 12), true);

            // The untested adjacent goal: a solid goal next to the start is still a path.
            tested = 0;
            ExpectBool("route: a goal right beside the start is a path", route.FindPath(8, 8, 2, 9, 8, 2, 4, triple), true);
            ExpectInt("route: ... of two tiles", route.Tiles.Count, 2);
            world.Paint(9, 8, 9, 8, 1, 2, 1);
            ExpectBool("route: ... even when the goal is water (the first wave does not test the goal)", route.FindPath(8, 8, 2, 9, 8, 2, 4, triple), true);
            world.Paint(9, 8, 10, 8, 1, 2, 1);
            ExpectBool("route: a water goal two tiles away finds no path (tested as the middle)", route.FindPath(8, 8, 2, 10, 8, 2, 4, triple), false);

            ExpectBool("route: a line to a water destination is blocked (tested as the middle)", route.StraightLine(8, 8, 9, 8, 2, triple) == UWTileRoute.LineBlocked, true);
            ExpectInt("route: the line's budget is zero", route.Budget, 0);

            CheckRouteLimits(route);
        }

        /// <summary>
        /// THE SEARCH'S LIMITS (PathFindBetweenTiles_seg006_1477_12BB): only inside the box around start and goal, five
        /// tiles wider on every side (labels 12F9-13C8), the map's border row and column 0 outside it, and at most 0x20
        /// waves - Biden's way home on level 4, 42 steps, is never found.
        /// </summary>
        private void CheckRouteLimits(UWTileRoute route)
        {
            // Open floor everywhere but for a wall in column 15 from one row to another.
            int wallFrom = 0;
            int wallTo = -1;

            UWTileRoute.TripleDelegate triple = (int ax, int ay, int bx, int by, int cx, int cy,
                int heightIn, ref int heightOut, ref int cost, out bool climb) =>
            {
                climb = false;
                heightOut = heightIn;

                return !(bx == 15 && by >= wallFrom && by <= wallTo);
            };

            // From 10/10 to 20/10 the box reaches from row 5 to 15.
            wallFrom = 6;
            wallTo = 14;
            ExpectBool("route window: a way round inside the box is found", route.FindPath(10, 10, 2, 20, 10, 2, 4, triple), true);
            wallFrom = 4;
            wallTo = 16;
            ExpectBool("route window: a way round outside it is not", route.FindPath(10, 10, 2, 20, 10, 2, 4, triple), false);
            wallFrom = 1;
            wallTo = 63;
            ExpectBool("route window: the border row 0 is no way round", route.FindPath(12, 2, 2, 18, 2, 2, 4, triple), false);
            wallTo = -1;
            ExpectBool("route length: 32 steps are found", route.FindPath(10, 10, 2, 42, 10, 2, 4, triple), true);
            ExpectBool("route length: 33 steps are not", route.FindPath(10, 10, 2, 43, 10, 2, 4, triple), false);
        }

        private static bool AdjacentChain(System.Collections.Generic.List<UWTilePos> tiles)
        {
            for (int at = 1; at < tiles.Count; at++)
            {
                if (Math.Abs(tiles[at].X - tiles[at - 1].X) + Math.Abs(tiles[at].Y - tiles[at - 1].Y) != 1)
                    return false;
            }

            return true;
        }
        /// <summary>TraverseMultipleTiles on the small map with the real COMOBJ: the terrain of
        /// the middle tile per kind, drops and steps, a closed door's orientation, a bridge over
        /// water, the jump, and the routes built on it (a water line blocked, a lava goal
        /// costing, a drop costing).</summary>
        private void CheckTileTraverse(DataImport data)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWTileRoute route = new UWTileRoute();
            UWTileTraverse traverse = new UWTileTraverse(world, data.GameData.CommonObjectProperties, route);
            int height = 2;
            int cost = 0;
            bool climb;

            Session.Quirks.ResetHandlers();
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);

            ExpectBool("traverse: open floor passes", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb), true);
            ExpectInt("traverse: ... height out is the floor", height, 2);

            world.Paint(9, 8, 9, 8, 1, 2, 1);
            ExpectBool("traverse: water as the middle blocks a land creature", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb), false);
            traverse.SetCreature(UWCreatureMotion.Kind.Swimmer, 9, false);
            ExpectBool("traverse: ... a swimmer passes water", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb), true);
            ExpectBool("traverse: ... but not plain floor", traverse.Triple(9, 8, 10, 8, 11, 8, 2, ref height, ref cost, out climb), false);
            traverse.SetCreature(UWCreatureMotion.Kind.Flier, 9, false);
            ExpectInt("traverse: a flier's paths charge nothing for lava", traverse.CostMask, 0);
            Session.Quirks.LavaFlagKept[(int)UWCreatureMotion.Kind.Flier] = true;
            traverse.SetCreature(UWCreatureMotion.Kind.Flier, 9, false);
            ExpectInt("traverse: ... until a lava-proof flier has moved (the lava-proof quirk)", traverse.CostMask, 0x20);
            Session.Quirks.ResetHandlers();
            traverse.SetCreature(UWCreatureMotion.Kind.Flier, 9, false);
            ExpectBool("traverse: a flier passes water and floor alike", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb)
                && traverse.Triple(9, 8, 10, 8, 11, 8, 2, ref height, ref cost, out climb), true);
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);

            ExpectBool("traverse: the first tile is not tested (water start)", traverse.Triple(0, 0, 9, 8, 10, 8, 2, ref height, ref cost, out climb), true);

            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, true);
            ExpectInt("traverse: a jumper's line over water is still blocked (budget 0)", route.StraightLine(8, 8, 10, 8, 2, traverse.Triple), UWTileRoute.LineBlocked);
            ExpectBool("traverse: ... but its path jumps the water", route.FindPath(8, 8, 2, 10, 8, 2, 3, traverse.Triple), true);
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);
            ExpectBool("traverse: a goblin's path goes round it", route.FindPath(8, 8, 2, 10, 8, 2, 3, traverse.Triple)
                && !route.Tiles.Exists(t => t.X == 9 && t.Y == 8), true);

            world.AddBody(9, 8, new UWMotionBody { Index = 50, ItemId = 0x164, XPos = 4, YPos = 4, ZPos = 16 });
            cost = 0;
            ExpectBool("traverse: a bridge over the water carries a land creature", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb), true);

            world = new FakeMotionWorld(_context);
            route = new UWTileRoute();
            traverse = new UWTileTraverse(world, data.GameData.CommonObjectProperties, route);
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);
            world.Paint(9, 8, 9, 8, 1, 2, 2);
            ExpectInt("traverse: a line across lava is clear for a land creature", route.StraightLine(8, 8, 10, 8, 2, traverse.Triple), UWTileRoute.LineClear);
            ExpectInt("traverse: a line ending on lava is blocked (the goal costs 2 against 0)", route.StraightLine(8, 8, 9, 8, 2, traverse.Triple), UWTileRoute.LineBlocked);
            ExpectBool("traverse: a path to a lava goal two tiles off needs budget 2", !route.FindPath(7, 8, 2, 9, 8, 2, 1, traverse.Triple)
                && route.FindPath(7, 8, 2, 9, 8, 2, 2, traverse.Triple), true);

            world = new FakeMotionWorld(_context);
            route = new UWTileRoute();
            traverse = new UWTileTraverse(world, data.GameData.CommonObjectProperties, route);
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);
            world.Paint(10, 4, 14, 12, 1, 4, 0);
            ExpectInt("traverse: a step up of two levels blocks the line", route.StraightLine(8, 8, 11, 8, 2, traverse.Triple), UWTileRoute.LineBlocked);
            ExpectInt("traverse: a drop of two levels blocks the line (cost 1 against 0)", route.StraightLine(12, 8, 8, 8, 4, traverse.Triple), UWTileRoute.LineBlocked);
            ExpectBool("traverse: ... but a path with budget 1 takes the drop", route.FindPath(12, 8, 4, 8, 8, 2, 1, traverse.Triple), true);
            world.Paint(10, 4, 14, 12, 1, 3, 0);
            ExpectInt("traverse: a step up of one level is free", route.StraightLine(8, 8, 11, 8, 2, traverse.Triple), UWTileRoute.LineClear);

            world = new FakeMotionWorld(_context);
            route = new UWTileRoute();
            traverse = new UWTileTraverse(world, data.GameData.CommonObjectProperties, route);
            traverse.SetCreature(UWCreatureMotion.Kind.Land, 20, false);
            world.AddBody(9, 8, new UWMotionBody { Index = 51, ItemId = 0x140, XPos = 4, YPos = 7, ZPos = 16, Direction = 0 });
            cost = 0;
            ExpectBool("traverse: a closed door across the way blocks (south to north)", traverse.Triple(9, 7, 9, 8, 9, 9, 2, ref height, ref cost, out climb), false);
            ExpectBool("traverse: ... and lets a pass along it through (west to east)", traverse.Triple(8, 8, 9, 8, 10, 8, 2, ref height, ref cost, out climb), true);
            ExpectBool("traverse: ... a turn from the west towards the north is blocked by the door on the north edge",
                traverse.Triple(8, 8, 9, 8, 9, 9, 2, ref height, ref cost, out climb), false);
            ExpectBool("traverse: ... a turn from the west towards the south passes (the door is on the north edge)",
                traverse.Triple(8, 8, 9, 8, 9, 7, 2, ref height, ref cost, out climb), true);
            ExpectInt("traverse: the line through the door tile from the south is blocked", route.StraightLine(9, 6, 9, 10, 2, traverse.Triple), UWTileRoute.LineBlocked);
        }
    }
}
