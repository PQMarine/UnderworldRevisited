using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CREATURE BRAIN AGAINST AI.C AND PATHFIND.C: the
    /// smaller differences of the per-update brain, each one sentence of the original run on the
    /// fake host of the CritterBrain group.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckBrainRound2()
        {
            Check.Group("Creature brain, audit round 2 (AI.C, PATHFIND.C)");

            CheckGuardFallsToMill();
            CheckWanderWalkPicture();
            CheckStandingBit();
            CheckBendAway();
            CheckFleeTurn();
            CheckNeighbourOrder();
            CheckFlierWanderPitch();
            CheckFlierPathPitch();
            CheckArrivingHome();

            // A23: line_of_sight is never clear for more than ten tile steps along its major axis.
            UWTile[] open = new UWTile[64 * 64];

            for (int at = 0; at < open.Length; at++)
                open[at] = SightTile(at, UWTile.TileTypeEnum.open, 0);

            ExpectBool("sight: ten tiles east over open floor is clear",
                UWTilePath.TestBetweenPoints(open, (10 << 3) + 4, (10 << 3) + 4, 20, (20 << 3) + 4, (10 << 3) + 4, 20), true);
            ExpectBool("sight: eleven tiles is never clear",
                UWTilePath.TestBetweenPoints(open, (10 << 3) + 4, (10 << 3) + 4, 20, (21 << 3) + 4, (10 << 3) + 4, 20), false);
            ExpectBool("sight: ... nor eleven north with five east",
                UWTilePath.TestBetweenPoints(open, (10 << 3) + 4, (30 << 3) + 4, 20, (15 << 3) + 4, (19 << 3) + 4, 20), false);

            CheckDeadAttacker();
            CheckStoredPaths();
            CheckPathLeap();

            // A21: acceptable_danger's exception, conversation 0x16 on level 6.
            ExpectInt("danger: a hostile one with full hit points and nerve 8 may risk 6",
                UWCritterRules.GetPathRangeBudget(0, 20, 20, 8, false, 5, 0x16), 6);
            ExpectInt("danger: ... conversation 0x16 on level 6 none",
                UWCritterRules.GetPathRangeBudget(0, 20, 20, 8, false, 6, 0x16), 0);
            ExpectInt("danger: ... another one on level 6 the usual",
                UWCritterRules.GetPathRangeBudget(0, 20, 20, 8, false, 6, 0x17), 6);
        }

        /// <summary>A22: store_path, set_next_square_on_path, close_to_square and the sixteen slots;
        /// a creature searches once, follows its stored path, lets it go on a new destination, and
        /// wanders blocked when all sixteen slots are taken.</summary>
        private void CheckStoredPaths()
        {
            UWCritterPath path = new UWCritterPath();

            path.Store(new[] { new UWTilePos(5, 5), new UWTilePos(6, 5), new UWTilePos(6, 6) }, new[] { false, false, true });
            ExpectBool("stored path: starts on its first square, no step taken", path.X == 5 && path.Y == 5 && path.Count == 0, true);
            ExpectBool("stored path: the next square", path.Advance() && path.X == 6 && path.Y == 5 && !path.JumpStep, true);
            ExpectBool("stored path: ... a leap into the last", path.Advance() && path.X == 6 && path.Y == 6 && path.JumpStep, true);
            ExpectBool("stored path: ... and the end", path.Advance(), false);

            ExpectBool("close: on the square", UWCritterPath.CloseToSquare(false, 6, 5, 4, 4, 6, 5), true);
            ExpectBool("close: two eighths from the edge towards it counts", UWCritterPath.CloseToSquare(false, 5, 5, 6, 4, 6, 5), true);
            ExpectBool("close: ... not three", UWCritterPath.CloseToSquare(false, 5, 5, 5, 4, 6, 5), false);
            ExpectBool("close: ... nor for a leap", UWCritterPath.CloseToSquare(true, 5, 5, 6, 4, 6, 5), false);

            UWCritterPathSlots slots = new UWCritterPathSlots();

            for (int at = 0; at < UWCritterPathSlots.SlotCount; at++)
            {
                slots.TryFindFree(out int slot);
                slots.Take(slot, 100 + at);
            }

            ExpectBool("slots: sixteen, then none", slots.TryFindFree(out int _), false);
            slots.Free(9);
            ExpectBool("slots: a freed one is found again", slots.TryFindFree(out int found) && found == 9, true);

            // The brain: home at 12/5, no straight line, a path over 6/5.
            FakeCritterHost host = new FakeCritterHost { StraightClear = false, NextPathTileX = 6, NextPathTileY = 5, DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 1, 2, 12, 5);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((12 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectBool("path: found, stored in a slot", npc.HasPath && host.Slots.FreeCount == 15, true);
            ExpectInt("path: ... heading for its next square, east", npc.FineHeading, 0x40);

            brain.Update(host);
            ExpectInt("path: the next update follows it without a new search", host.PathSearches, 1);

            // A new destination lets the path go (crit_head_for_loc: B18_5 with B15_7).
            npc.Goal = 5;
            npc.GTarg = 1;
            npc.TargetConfirmed = true;
            npc.Attitude = 0;
            host.PathAvailable = false;
            brain.Update(host);
            ExpectBool("path: a new destination gives the slot back", host.Slots.FreeCount == 16 && !npc.HasPath, true);

            // All sixteen taken: find_free_path fails, the creature wanders blocked.
            host = new FakeCritterHost { StraightClear = false, DefaultRoll = 1 };

            for (int at = 0; at < UWCritterPathSlots.SlotCount; at++)
                host.Slots.Take(at, 100 + at);

            npc = MakeRecord(5, 5, 1, 2, 12, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((12 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectBool("path: with all sixteen slots taken no search, blocked", host.PathSearches == 0 && npc.Blocked && !npc.HasPath, true);

            // The bit from touching a mobile (no path of its own): another creature's slot 0 is
            // neither followed nor freed; the creature searches its own next time.
            host = new FakeCritterHost { StraightClear = false, DefaultRoll = 1, PathAvailable = false };
            host.Slots.Take(0, 77);
            npc = MakeRecord(5, 5, 1, 2, 12, 5);
            npc.SetDestination(12, 5, 0);
            npc.NewDestination = false;
            npc.HasPath = true;
            npc.PathSlot = 0;
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((12 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectBool("path: a bit from a touch frees no other creature's slot", host.Slots.IsOwner(0, 77), true);
            ExpectBool("path: ... and is let go", npc.HasPath, false);
        }

        /// <summary>A12: do_that_jump_kinda_thing - a path step into a flagged square: at the edge
        /// point (Manhattan below 3) the creature leaps towards the square after it, interval 1,
        /// pitch 0x16, speed 11, and the walk block is skipped.</summary>
        private void CheckPathLeap()
        {
            FakeCritterHost host = new FakeCritterHost
            {
                StraightClear = false,
                NextPathTileX = 6,
                NextPathTileY = 5,
                PathJumps = new[] { false, true, false },
                DefaultRoll = 1
            };

            UWNpc npc = MakeRecord(5, 5, 1, 2, 7, 5);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimStanding);
            host.PlacePlayer((12 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectInt("leap: pitch 0x16", npc.Pitch, UWCritterRules.HopPitch);
            ExpectInt("leap: speed 11", npc.Speed, UWCritterRules.HopSpeed);
            ExpectInt("leap: interval 1", npc.Interval, UWCritterRules.IntervalStuck);
            ExpectInt("leap: towards the square after the jump square, east", npc.FineHeading, 0x40);
            ExpectInt("leap: no walk block (the picture stays)", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimStanding);
        }

        /// <summary>A24: critter_mv's damage reaction against an attacker that no longer exists
        /// jumps to the goal and keeps last_hit and the tally (byte 0x11).</summary>
        private void CheckDeadAttacker()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 0, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            // An ally hit by creature 7, which is gone.
            npc.IsAlly = true;
            npc.Attacker = 7;
            npc.DamageTaken = 5;
            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("dead attacker: the attacker is kept", npc.Attacker, 7);
            ExpectInt("dead attacker: ... and the tally", npc.DamageTaken, 5);
        }

        /// <summary>A20: crit_head_for_loc at the destination with goal 1 sets goal 8 and goes on:
        /// with the straight-line bit the creature heads south (deltatotheta(0, 0) = 4) and
        /// walks; without it the line to its own tile is none and it wanders blocked.</summary>
        private void CheckArrivingHome()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 1, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.SetDestination(5, 5, 0);
            npc.NewDestination = false;
            npc.StraightLineKnown = true;
            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("home: arrived, it mills", npc.Goal, 8);
            ExpectInt("home: ... and still takes a step south", npc.FineHeading, 0x80);
            ExpectInt("home: ... walking", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimWalking);
        }

        /// <summary>A18: move_along_path aims a flier's height at the destination's floor
        /// (adjust_height(OBJ_DESTX, OBJ_DESTY)): low over a next tile of floor 0 with the
        /// destination at floor 4, it climbs.</summary>
        private void CheckFlierPathPitch()
        {
            FakeCritterHost host = new FakeCritterHost { StraightClear = false, NextPathTileX = 6, NextPathTileY = 5, DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 1, 2, 12, 5);
            UWObjectClassProperties.Critter row = MakeRow();

            row.Row[0x0A] = 0x80;
            npc.ZPos = UWCritterRules.FlierTargetHeightBase;
            host.SetFloor(12, 5, 4);

            UWCritterBrain brain = MakeBrain(npc, row, 5, host);

            host.PlacePlayer((12 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectInt("flier: on a path it climbs towards the destination's height", npc.Pitch, UWCritterRules.FlierPitchUp);
        }

        /// <summary>A17: crit_drunkwalk tests the flier's own height (myzpos > 0xE): a bat at
        /// zpos 0x78 over a floor of 0 dips, 0xE + rand() % 3.</summary>
        private void CheckFlierWanderPitch()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 4 };
            UWNpc npc = MakeRecord(5, 5, 2, 2);
            UWObjectClassProperties.Critter row = MakeRow();

            row.Row[0x0A] = 0x80;
            npc.ZPos = 0x78;

            UWCritterBrain brain = MakeBrain(npc, row, 5, host);

            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("flier: high up by its own height it dips", npc.Pitch, UWCritterRules.FlierPitchDown + 1);
        }

        /// <summary>A16: flood_path walks the neighbours +y, +x, -y, -x (PathingOffset), so of the
        /// two equal routes to the diagonal tile the one over +y comes first.</summary>
        private static void CheckNeighbourOrder()
        {
            UWTileRoute route = new UWTileRoute();

            bool found = route.FindPath(10, 10, 0, 11, 11, 0, 0,
                (int ax, int ay, int bx, int by, int cx, int cy, int incoming, ref int outgoing, ref int cost, out bool climb) =>
                {
                    outgoing = incoming;
                    climb = false;

                    return true;
                });

            ExpectBool("path order: found on an open floor", found, true);
            ExpectBool("path order: the route over +y (10/11) comes first",
                route.Tiles.Count == 3 && route.Tiles[1] == new UWTilePos(10, 11), true);
        }

        /// <summary>A15: a fleeing creature that bumps far from its pursuer turns a quarter from
        /// its own travel heading (crit_flee: meptr->heading >> 5), whatever the pursuer's
        /// direction. Travelling east (0x40), the player north, a roll of 1: 0x80 + 1.</summary>
        private void CheckFleeTurn()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 6, 1);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.FineHeading = 0x40;
            host.Step = new StepResult { Collided = true };
            host.PlacePlayer((5 << 3) + 4, (9 << 3) + 4);
            brain.Update(host);

            ExpectInt("flee: bumped far off, a quarter turn from its own heading", npc.FineHeading, 0x81);
        }

        /// <summary>A14: crit_avoid_player's bands, away = 0x80 (the player to the north).</summary>
        private static void CheckBendAway()
        {
            ExpectInt("bend: 0x30 off away is kept", UWCritterRules.BendAwayFromPlayer(0x50, 0x80), 0x50);
            ExpectInt("bend: 0x50 off gives away - 0x20", UWCritterRules.BendAwayFromPlayer(0x30, 0x80), 0x60);
            ExpectInt("bend: 0x70 off gives the heading + 0x20", UWCritterRules.BendAwayFromPlayer(0x10, 0x80), 0x30);
            ExpectInt("bend: 0x90 off gives the heading - 0x20", UWCritterRules.BendAwayFromPlayer(0xF0, 0x80), 0xD0);
            ExpectInt("bend: 0xB0 off gives away + 0x20", UWCritterRules.BendAwayFromPlayer(0xD0, 0x80), 0xA0);
            ExpectInt("bend: 0xD0 off is kept", UWCritterRules.BendAwayFromPlayer(0xB0, 0x80), 0xB0);
        }

        /// <summary>A10: crit_guard's stand (goals 0 and 7) leaves B15_6 clear, so the physics
        /// keeps running; only the wander step's stand sets it.</summary>
        private void CheckStandingBit()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 0, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("stand: a guard at its post stands", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimStanding);
            ExpectBool("stand: ... without the standing bit, its physics runs", npc.IsStanding, false);

            // The wander stand: standing, frame 3, a roll of 15 keeps it standing (lazy 5 > 15 fails).
            npc = MakeRecord(5, 5, 2, 2);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimStanding);
            host.DefaultRoll = 15;
            brain.Update(host);

            ExpectBool("stand: the wander step's stand sets the standing bit", npc.IsStanding, true);
        }

        /// <summary>A9: crit_drunkwalk's non-standing branch sets SEQ_WALK unless the frame-3 roll
        /// makes it stand - a creature backing off (sequence 7) that drops into the wander step
        /// walks off in the walking picture.</summary>
        private void CheckWanderWalkPicture()
        {
            FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
            UWNpc npc = MakeRecord(5, 5, 2, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.SetAnimation(Session.Game.Critter, 7);
            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("wander: a creature backing off walks off in the walking picture", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimWalking);
        }

        /// <summary>A8: crit_guard's tail sends every goal but 2, 0 and 7 to crit_mill, which
        /// turns a hostile creature into a guard. A hostile creature on its way home (goal 1)
        /// that finds no path wanders, the wander step's hostile half runs crit_guard - and the
        /// creature becomes a guard instead of standing for an update.</summary>
        private void CheckGuardFallsToMill()
        {
            FakeCritterHost host = new FakeCritterHost
            {
                PathAvailable = false,
                StraightClear = false,
                DefaultRoll = 1
            };

            UWNpc npc = MakeRecord(5, 5, 1, 0, 12, 12);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((12 << 3) + 4, (5 << 3) + 4);
            brain.Update(host);

            ExpectInt("guard check: a hostile one going home that falls through becomes a guard", npc.Goal, 4);
        }
    }
}
