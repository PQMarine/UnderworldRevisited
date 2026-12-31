using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature brain, part of the CritterBrain group: what a creature perceives, how far it
    /// follows, how it turns, the kin alarm and water.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Spec 3.1, deviation 22: heard while hear2 / 4 &gt; d2 (strict), seen while
        /// d2 &lt;= see^2 with the facing and the sight line, unchanged below hear2 * 4, lost
        /// from there. Loudness 8 and hearing 8 give hear 4; visibility 8 and sight 8 see 4.</summary>
        private void CheckPerceptionThresholds()
        {
            FakeCritterHost host;
            UWNpc npc;
            UWCritterBrain brain;

            // Heard: d2 3 < 4.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 4;
            host.PlacePlayer((6 << 3) + 4, (6 << 3) + 4);
            brain.Update(host);
            ExpectInt("hearing: d2 2 below hear2 / 4 = 4 is heard, goal 5", npc.Goal, 5);

            // Not heard at d2 4 (strict), not seen when facing away, unchanged: heard bit and walk over.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 0;
            host.PlacePlayer((7 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("hearing: d2 4 equal to hear2 / 4 is not heard", npc.Goal, 0);
            ExpectBool("hearing: within hear2 * 4 the heard bit is set", npc.HeardSomething, true);
            ExpectInt("hearing: and with the coin it walks over to look", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimWalking);

            // Seen at d2 4 when facing east.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 2;
            host.PlacePlayer((7 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("sight: d2 4 facing the player is seen, goal 5", npc.Goal, 5);
            ExpectBool("sight: the target bit is set", npc.TargetConfirmed, true);

            // Seen at d2 16 (non-strict), one eighth off.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 1;
            host.PlacePlayer((9 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("sight: d2 16 equal to see^2 is seen, one eighth off the facing", npc.Goal, 5);

            // Blocked sight line: not seen, unchanged.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 2;
            host.LineOfSight = false;
            host.PlacePlayer((9 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("sight: without a sight line it is not seen", npc.Goal, 0);

            // d2 25: beyond sight, below hear2 * 4 = 64 -> unchanged.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 2;
            host.PlacePlayer((10 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("sight: d2 25 beyond see^2 is not seen", npc.Goal, 0);
            ExpectBool("sight: but still unchanged, heard bit set", npc.HeardSomething, true);

            // d2 64: lost, the target bit cleared.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.FacingEighth = 2;
            npc.TargetConfirmed = false;
            npc.HeardSomething = false;
            host.PlacePlayer((13 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("hearing: d2 64 equal to hear2 * 4 is lost", npc.Goal, 0);
            ExpectBool("hearing: lost sets no heard bit", npc.HeardSomething, false);
        }

        /// <summary>Spec 6.11: the leash of goal 5 needs the target beyond 2 tiles, backup 4,
        /// bit 5 clear and the creature beyond twice its travel range from home.</summary>
        private void CheckLeash()
        {
            FakeCritterHost host;
            UWNpc npc;
            UWCritterBrain brain;

            // Home 5/5, travel range 3: leash beyond 4 * 9 = 36 squared tiles, i.e. from 7 tiles.
            host = new FakeCritterHost();
            npc = MakeRecord(12, 5, 5, 0, 5, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.BackupGoal = 4;
            npc.TargetConfirmed = true;
            host.PlacePlayer((15 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("leash: 7 tiles from home with backup 4 gives goal 4", npc.Goal, 4);
            ExpectInt("leash: with gtarg 0", npc.GTarg, 0);
            ExpectBool("leash: the target bit is cleared", npc.TargetConfirmed, false);

            // The destination is the player's tile in the cases that pursue, so the 1-in-8
            // re-search of AttackGoalSearchForTarget (which would reset the goal on "unchanged"
            // with the coin) does not run.
            host = new FakeCritterHost();
            npc = MakeRecord(11, 5, 5, 0, 5, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.BackupGoal = 4;
            npc.SetDestination(14, 5, 0);
            host.PlacePlayer((14 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("leash: at twice the travel range (6 tiles) it still pursues", npc.Goal, 5);

            host = new FakeCritterHost();
            npc = MakeRecord(12, 5, 5, 0, 5, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.BackupGoal = 4;
            npc.Relentless = true;
            npc.SetDestination(15, 5, 0);
            host.PlacePlayer((15 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("leash: bit 5 set, no leash", npc.Goal, 5);

            host = new FakeCritterHost();
            npc = MakeRecord(12, 5, 5, 0, 5, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.SetDestination(15, 5, 0);
            host.PlacePlayer((15 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("leash: without backup 4, no leash", npc.Goal, 5);

            host = new FakeCritterHost();
            npc = MakeRecord(12, 5, 5, 0, 5, 5);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            npc.BackupGoal = 4;
            host.PlacePlayer((13 << 3) + 4, 44);
            brain.Update(host);
            ExpectInt("leash: the target within 2 tiles (0x100 squared eighths), no leash", npc.Goal, 5);
        }

        /// <summary>Spec 7.7: the facing turns at most 45 degrees per update; a moving
        /// creature that wants to turn 90 degrees or more stands one update and then takes
        /// the new heading; a 45 degree turn is taken directly; a deflected heading is kept.</summary>
        private void CheckTurnLimiter()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 5, 0);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((8 << 3) + 4, 44);
            npc.Speed = 8;
            npc.FineHeading = 0;
            npc.FacingEighth = 0;
            host.DefaultRoll = 1;
            brain.Update(host);

            ExpectInt("turn: the facing turns one eighth per update", npc.FacingEighth, 1);
            ExpectInt("turn: a 90 degree reversal stops the creature", npc.Speed, 0);
            ExpectInt("turn: and keeps the old heading for that update", npc.FineHeading, 0);

            brain.Update(host);
            ExpectInt("turn: the next update takes the new heading", npc.FineHeading, 64);
            ExpectInt("turn: at full speed", npc.Speed, 8);
            ExpectInt("turn: the facing completes the turn", npc.FacingEighth, 2);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((8 << 3) + 4, (8 << 3) + 4);
            npc.Speed = 8;
            npc.FineHeading = 0;
            host.DefaultRoll = 1;
            brain.Update(host);

            ExpectInt("turn: a 45 degree turn is taken directly", npc.FineHeading, 32);
            ExpectInt("turn: without stopping", npc.Speed, 8);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((8 << 3) + 4, 44);
            npc.Speed = 8;
            npc.FineHeading = 200;
            host.DefaultRoll = 1;
            host.Step = new StepResult { Collided = true, HeadingDeflected = true };
            brain.Update(host);

            ExpectInt("turn: a deflected heading is kept as the physics left it", npc.FineHeading, 200);
            ExpectInt("turn: at the goal's speed", npc.Speed, 8);
            ExpectBool("turn: a deflection never sets the blocked bit", npc.Blocked, false);
        }

        /// <summary>Spec 4.2: the kin alarm reaches creatures of the same kind within the
        /// hearing range in Manhattan tiles for 0x200 PIT ticks after the player's blow.</summary>
        private void CheckKinAlarm()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc victim = MakeRecord(5, 5, 0, 2);
            UWCritterBrain victimBrain = MakeBrain(victim, MakeRow(3, 20, 5, 4), 5, host);

            host.ClockValue = 1000;
            host.PlacePlayer((6 << 3) + 4, 44);
            victimBrain.OnDamaged(host, 1, 2);

            ExpectInt("alarm: the player's blow writes the victim's kind", host.Alarm.Kind, 3);
            ExpectInt("alarm: and its tile", host.Alarm.TileX * 100 + host.Alarm.TileY, 505);

            UWNpc kin = MakeRecord(8, 5, 0, 2);
            UWCritterBrain kinBrain = MakeBrain(kin, MakeRow(3, 20, 5, 4), 9, host);

            // The alarm's destination is the victim's tile, not the player's, so the goal 5
            // routine that follows in the same update would re-search with 1 in 8 (and reset
            // on "unchanged" with the coin): a default roll of 1 keeps that path shut.
            host.ClockValue = 1000 + 0x1FF;
            host.DefaultRoll = 1;
            kinBrain.Update(host);
            ExpectInt("alarm: kin at Manhattan 3 with hearing 4 attacks", kin.Goal, 5);
            ExpectBool("alarm: the alarm itself set goal 5", host.HasEvent("goal 0>5"), true);
            ExpectInt("alarm: and turns hostile", kin.Attitude, 0);
            ExpectBool("alarm: with the target confirmed", kin.TargetConfirmed, true);
            host.DefaultRoll = 0;

            kin = MakeRecord(9, 5, 0, 2);
            kinBrain = MakeBrain(kin, MakeRow(3, 20, 5, 4), 9, host);
            kinBrain.Update(host);
            ExpectInt("alarm: kin at Manhattan 4 is out of hearing", kin.Goal, 0);

            kin = MakeRecord(8, 5, 0, 2);
            kinBrain = MakeBrain(kin, MakeRow(4, 20, 5, 4), 9, host);
            kinBrain.Update(host);
            ExpectInt("alarm: another kind does not care", kin.Goal, 0);

            // An ALLY of another kind answers too (53524-53549): hostile, goal 5 at the victim
            // (a summoned creature turns hostile when the player hits a creature nearby).
            kin = MakeRecord(8, 5, 0, 2);
            kin.IsAlly = true;
            kinBrain = MakeBrain(kin, MakeRow(4, 20, 5, 4), 9, host);
            host.Objects[5] = new CritterTarget
            {
                Exists = true, Index = 5, IsCreature = true, TileX = 5, TileY = 5,
                X = (5 << 3) + 4, Y = (5 << 3) + 4, HitPoints = 20
            };
            host.Events.Clear();
            host.DefaultRoll = 1;
            kinBrain.Update(host);
            host.DefaultRoll = 0;
            host.Objects.Remove(5);
            ExpectBool("alarm: an ally of another kind answers (goal 0>5)", host.HasEvent("goal 0>5"), true);
            ExpectInt("alarm: an ally of another kind attacks", kin.Goal, 5);
            ExpectInt("alarm: ... the creature the player hit", kin.GTarg, 5);
            ExpectInt("alarm: ... and turns hostile", kin.Attitude, 0);

            kin = MakeRecord(8, 5, 0, 2);
            kinBrain = MakeBrain(kin, MakeRow(3, 20, 5, 4), 9, host);
            host.ClockValue = 1000 + 0x200;
            kinBrain.Update(host);
            ExpectInt("alarm: at 0x200 PIT ticks the alarm is over", kin.Goal, 0);

            kin = MakeRecord(8, 5, 0, 2);
            kinBrain = MakeBrain(kin, MakeRow(3, 20, 5, 4), 5, host);
            host.ClockValue = 1000;
            kinBrain.Update(host);
            ExpectInt("alarm: the victim itself is not its own kin", kin.Goal, 0);
        }

        /// <summary>
        /// Deviation 43: a land creature that ends its step in
        /// deep water drowns. The original refuses water only in the TILE tests; the step
        /// itself walks in (seg006_1477_476, asm lines 41417-41460), which is why a creature
        /// can only get there while it closes in on the player in melee. The death removal afterwards is the
        /// ordinary one; what it puts down in deep water is destroyed there, which is why
        /// nothing is left (see CheckWaterSwallowsRemains).
        /// </summary>
        private void CheckDrowning()
        {
            // The rule itself (41418-41421 "and ax, 0F8h; cmp ax, 10h").
            ExpectBool("drowning: water under the feet drowns a land creature",
                UWCritterRules.Drowns(0x10, false, false), true);
            ExpectBool("drowning: plain floor does not",
                UWCritterRules.Drowns(0x08, false, false), false);
            ExpectBool("drowning: lava does not - it burns instead",
                UWCritterRules.Drowns(0x20, false, false), false);
            ExpectBool("drowning: standing on an object in the water does not (bit 0x80)",
                UWCritterRules.Drowns(0x10 | 0x80, false, false), false);
            ExpectBool("drowning: the bits outside the 0xF8 mask are ignored",
                UWCritterRules.Drowns(0x10 | 0x1000 | 0x07, false, false), true);
            ExpectBool("drowning: a swimmer never drowns",
                UWCritterRules.Drowns(0x10, true, false), false);
            ExpectBool("drowning: a flier never drowns",
                UWCritterRules.Drowns(0x10, false, true), false);

            // The chain in the brain: the step's verdict and the removal in the SAME update.
            // In the original the drowning is written during the physics, which is step 6, and
            // the animation machine of the same update (step 9) finds animation 0x0C at frame 3
            // and removes the creature. Nothing of the death picture is ever drawn, only the splash.
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 5, 0);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            npc.Speed = 8;
            host.Step = new StepResult { Drowned = true };

            UWCritterBrain.Motion motion = brain.Update(host);

            ExpectInt("drowning: the death animation 0x0C is set", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimDying);
            ExpectInt("drowning: at frame 3", npc.Frame, UWCritterRules.DeathRemovalFrame);
            ExpectInt("drowning: with interval 1", npc.Interval, UWCritterRules.IntervalStuck);
            // As the original: crit_hndlr_walk writes no hp (PATHFIND.C:251-253).
            ExpectInt("drowning: the hit points stay (crit_hndlr_walk)", npc.HitPoints, 20);
            ExpectInt("drowning: exactly one splash", host.CountEvents("drowned"), 1);
            ExpectBool("drowning: the body goes in the same update", motion.Removed, true);
            ExpectInt("drowning: the death removal ran once", host.CountEvents("removed"), 1);

            // A further update on the same record must not drown it a second time.
            motion = brain.Update(host);

            ExpectInt("drowning: no second splash", host.CountEvents("drowned"), 1);

            // Goal 3 skips the animation machine: drowned, it never reaches the removal and lives on
            // with its hit points and sequence 0x0C; a blow to 0 starts no death (crit_die refuses a
            // creature in sequence 0x0C, AI.C:1438), as in the original.
            FakeCritterHost goal3Host = new FakeCritterHost();
            UWNpc goal3 = MakeRecord(5, 5, 3, 0);

            goal3Host.PlacePlayer((5 << 3) + 4, (6 << 3) + 4);
            goal3.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            goal3Host.Step = new StepResult { Drowned = true };

            UWCritterBrain goal3Brain = MakeBrain(goal3, MakeRow(), 5, goal3Host);

            motion = goal3Brain.Update(goal3Host);
            ExpectBool("drowning, goal 3: the splash, sequence 0x0C at frame 3, the hit points kept, not removed",
                goal3Host.CountEvents("drowned") == 1 && goal3.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying
                && goal3.Frame == UWCritterRules.DeathRemovalFrame && goal3.HitPoints == 20 && !motion.Removed
                && goal3Host.CountEvents("removed") == 0, true);

            goal3Brain.OnDamaged(goal3Host, 1, 500);
            ExpectBool("drowning, goal 3: a blow to 0 starts no death",
                goal3.HitPoints == 0 && goal3Host.CountEvents("death") == 0, true);

            // A swimmer and a flier: the host never reports the water, so nothing happens.
            foreach (bool flier in new[] { false, true })
            {
                FakeCritterHost waterHost = new FakeCritterHost();
                UWNpc water = MakeRecord(5, 5, 5, 0);
                UWObjectClassProperties.Critter row = MakeRow();

                row.Row[0x0A] = (byte)(flier ? 0x80 : 0x40);
                waterHost.PlacePlayer((5 << 3) + 4, (5 << 3) + 4);

                UWCritterBrain waterBrain = MakeBrain(water, row, 5, waterHost);

                waterHost.Step = new StepResult
                {
                    Drowned = UWCritterRules.Drowns(0x10, !flier, flier)
                };
                waterBrain.Update(waterHost);

                ExpectBool((flier ? "drowning: a flier" : "drowning: a swimmer") + " crosses the water alive",
                    water.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying, false);
            }
        }
    }
}
