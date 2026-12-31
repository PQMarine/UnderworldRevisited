using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature brain against the specification (Docs/AI/creature-ai.md), on FakeCritterHost:
    /// the slot clock, the distance cull, melee range and cadence, the damage reaction, the morale
    /// formula, the blocked step and the goals. BrainSenseChecks and BrainCombatChecks hold the rest
    /// of the group.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// The creature brain against the specification (Docs/AI/creature-ai.md): each
        /// check is one sentence of the spec run on the fake host. Needs no data.
        /// </summary>
        private void CheckCritterBrain()
        {
            Console.WriteLine("Creature brain");

            CheckSlotClock();
            CheckDistanceCull();
            CheckMeleeRange();
            CheckMeleeCadence();
            CheckDamageReaction();
            CheckMoraleFormula();
            CheckBlockedStep();
            CheckTalkGoal();
            CheckUnknownGoals();
            CheckMantras();
            CheckPerceptionThresholds();
            CheckLeash();
            CheckTurnLimiter();
            CheckKinAlarm();
            CheckCombatExecution();
            CheckPlayerAsDefender();
            CheckDrowning();

            Console.WriteLine();
        }

        /// <summary>Spec 1.1-1.2: interval 4 is due every fourth slot at one slot per frame, the
        /// wrap of the 16-slot clock included; a slow frame is clamped to 4 units; Speed halves.</summary>
        private static void CheckSlotClock()
        {
            UWCritterClock clock = new UWCritterClock();
            int slot = 0;
            int due = 0;
            // Slot 0 fires when the phase has moved past it, at frame 1; then every fourth.
            int lastDueFrame = -3;
            bool gapsOfFour = true;

            for (int frame = 1; frame <= 64; frame++)
            {
                clock.Advance(16, false);

                while (clock.IsDue(slot))
                {
                    due++;

                    if (frame - lastDueFrame != 4)
                        gapsOfFour = false;

                    lastDueFrame = frame;
                    slot = UWCritterClock.NextSlot(slot, 4);
                }
            }

            ExpectInt("clock: interval 4 fires 16 times in 64 slots", due, 16);
            ExpectBool("clock: every fourth slot, across the wrap", gapsOfFour, true);

            clock = new UWCritterClock();
            ExpectInt("clock: a slow frame of 200 ticks hands out 4 units", clock.Advance(200, false), 4);
            ExpectBool("clock: slot 0 is due after 4 units", clock.IsDue(0), true);
            ExpectBool("clock: slot 4 is not due after 4 units", clock.IsDue(4), false);

            clock = new UWCritterClock();
            int first = clock.Advance(16, true);
            int second = clock.Advance(16, true);

            ExpectInt("clock: Speed halves the units, odd one kept", first * 10 + second, 1);
        }

        /// <summary>Spec 1.3: beyond 10 tiles the update returns with the slot advanced by 8;
        /// at exactly 10 tiles it runs.</summary>
        private void CheckDistanceCull()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(2, 2, 0, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((13 << 3) + 4, (2 << 3) + 4);

            UWCritterBrain.Motion motion = brain.Update(host);

            ExpectBool("cull: 11 tiles away is culled", motion.Culled, true);
            ExpectInt("cull: the slot advances by 8", npc.DueSlot, 8);

            host.PlacePlayer((12 << 3) + 4, (2 << 3) + 4);
            motion = brain.Update(host);
            ExpectBool("cull: 10 tiles away runs", motion.Culled, false);
        }

        /// <summary>Spec 6.5 and 8.2: at 9 eighths goal 5 walks in and never strikes, because
        /// NPC_Goto overwrites the rolled swing; at 8 eighths it stands and the swing survives.</summary>
        private void CheckMeleeRange()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 5, 0);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer(44 + 9, 44);

            bool alwaysWalking = true;

            for (int at = 0; at < 8; at++)
            {
                brain.Update(host);

                if (npc.Animation(Session.Game.Critter) != UWCritterBrain.AnimWalking)
                    alwaysWalking = false;
            }

            ExpectBool("melee: at 9 eighths the creature walks in every update", alwaysWalking, true);
            ExpectBool("melee: at 9 eighths no swing survives, no blow", host.HasEvent("swing") || host.HasEvent("blow"), false);
            ExpectInt("melee: it walks at the pursuit speed", npc.Speed, 8);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer(44 + 8, 44);
            brain.Update(host);

            ExpectInt("melee: at 8 eighths the 1-in-4 roll starts the swing (animation 1)", npc.Animation(Session.Game.Critter), 1);
            ExpectInt("melee: the swing starts at frame 0", npc.Frame, 0);
            ExpectInt("melee: standing, speed 0", npc.Speed, 0);
        }

        /// <summary>Spec 8.2: failed rolls raise the charge index, the swing lands on the fifth
        /// update after the decision with the charge table value, and the blow clears it.</summary>
        private void CheckMeleeCadence()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 5, 0);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            // The player looks east, away from the creature east of him: a blow from behind.
            host.PlacePlayer(44 + 8, 44, 2);
            npc.SetDestination(6, 5, 0);
            npc.NewDestination = false;
            host.DefaultRoll = 1;

            for (int at = 0; at < 3; at++)
                brain.Update(host);

            ExpectInt("cadence: three failed rolls raise the charge index to 3", npc.ChargeIndex, 3);
            ExpectInt("cadence: the combat idle stays animation 0", npc.Animation(Session.Game.Critter), 0);

            // Dexterity roll, the start roll, the attack pick.
            host.Rolls.Enqueue(1);
            host.Rolls.Enqueue(0);
            host.Rolls.Enqueue(0);
            brain.Update(host);

            ExpectInt("cadence: the swing starts", npc.Animation(Session.Game.Critter), 1);

            int blowUpdate = 0;

            for (int at = 1; at <= 6 && blowUpdate == 0; at++)
            {
                brain.Update(host);

                if (host.HasEvent("blow"))
                    blowUpdate = at;
            }

            ExpectInt("cadence: the blow lands on the fifth update after the decision", blowUpdate, 5);
            ExpectBool("cadence: the blow carries charge 80 (index 3) and flank 4 from behind",
                host.HasEvent("blow 1 0 charge 80 flank 4"), true);
            ExpectInt("cadence: the blow clears the charge index", npc.ChargeIndex, 0);
            ExpectBool("cadence: the swing started the combat music", host.HasEvent("music 6"), true);
            ExpectInt("cadence: after the blow the combat idle resumes", npc.Animation(Session.Game.Critter), 0);
        }

        /// <summary>Spec 4.3: a far hit sets bit 5 and goal 5 without a roll; a near hit rolls
        /// the morale check; bit 4 gives goal 9; bit 5 gives goal 5 at any distance.</summary>
        private void CheckDamageReaction()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 0, 2, -1, -1, 10);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);

            host.PlacePlayer((8 << 3) + 4, 44);
            brain.OnDamaged(host, 1, 3);

            ExpectInt("reaction: DamageNPC stores the attacker", npc.Attacker, 1);
            ExpectInt("reaction: DamageNPC adds the damage", npc.DamageTaken, 3);
            ExpectInt("reaction: DamageNPC subtracts the hit points", npc.HitPoints, 7);

            host.Rolls.Enqueue(9);
            brain.Update(host);

            ExpectBool("reaction: a far hit sets the relentless bit", npc.Relentless, true);
            ExpectInt("reaction: a far hit gives goal 5", npc.Goal, 5);
            ExpectInt("reaction: the attacker becomes the target", npc.GTarg, 1);
            ExpectInt("reaction: the attacker byte is cleared", npc.Attacker, 0);
            ExpectInt("reaction: the damage byte is cleared", npc.DamageTaken, 0);
            ExpectInt("reaction: a far hit makes the creature hostile", npc.Attitude, 0);

            // Near: hp 10 of 20, morale 0, damage 3 -> 15 >= 8 + roll, flee on any roll.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 2, -1, -1, 13);
            brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);
            host.PlacePlayer((6 << 3) + 4, 44);
            brain.OnDamaged(host, 1, 3);
            host.Rolls.Enqueue(2);
            brain.Update(host);

            ExpectInt("reaction: a near hit rolls the morale check and flees (goal 6)", npc.Goal, 6);
            ExpectBool("reaction: the roll was consumed", host.Rolls.Count == 0, true);
            ExpectBool("reaction: a near hit leaves bit 5 clear", npc.Relentless, false);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 2, -1, -1, 13);
            brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);
            host.PlacePlayer((6 << 3) + 4, 44);
            npc.MadeStand = true;
            brain.OnDamaged(host, 1, 3);
            brain.Update(host);

            ExpectInt("reaction: bit 4 gives goal 9 without a roll", npc.Goal, 9);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 2, -1, -1, 13);
            brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);
            host.PlacePlayer((6 << 3) + 4, 44);
            npc.MadeStand = true;
            npc.Relentless = true;
            brain.OnDamaged(host, 1, 3);
            brain.Update(host);

            ExpectInt("reaction: bit 5 gives goal 5 before bit 4", npc.Goal, 5);

            // THE WHOLE SEQUENCE ON ONE CREATURE: first a hit from afar, then one in melee that would certainly
            // make it flee on its own - it must not. Same numbers as the near case above, where
            // the same creature does flee.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 2, -1, -1, 13);
            brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);

            host.PlacePlayer((8 << 3) + 4, 44);
            brain.OnDamaged(host, 1, 3);
            brain.Update(host);

            ExpectBool("flee block: the far hit sets the bit", npc.Relentless, true);

            // And now from one tile away, with hit points that would flee on any roll.
            host.PlacePlayer((6 << 3) + 4, 44);
            npc.HitPoints = 10;
            brain.OnDamaged(host, 1, 3);
            brain.Update(host);

            ExpectInt("flee block: the melee hit afterwards pursues instead of fleeing", npc.Goal, 5);
            ExpectBool("flee block: no morale roll was needed", host.Rolls.Count == 0, true);
            ExpectBool("flee block: the bit stays", npc.Relentless, true);

            // Another creature's blow does not provoke a bystander.
            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 0, 2, -1, -1, 13);
            brain = MakeBrain(npc, MakeRow(3, 20, 0), 5, host);
            host.PlacePlayer((6 << 3) + 4, 44);
            host.Objects[7] = new CritterTarget { Exists = true, Index = 7, IsCreature = true, ItemId = 0x45, X = 52, Y = 44, TileX = 6, TileY = 5, HitPoints = 9 };
            brain.OnDamaged(host, 7, 3);
            brain.Update(host);

            ExpectInt("reaction: a hit by a creature that is no ally is ignored", npc.Goal, 0);
        }

        /// <summary>Spec 4.4: the four boundaries of the morale check.</summary>
        private static void CheckMoraleFormula()
        {
            ExpectBool("morale: hp above three quarters never withdraws", UWCritterRules.MoraleCheck(16, 13, 0, 0, 0), false);
            ExpectBool("morale: hp at three quarters goes on to the roll", UWCritterRules.MoraleCheck(16, 12, 0, 0, 0), true);
            ExpectBool("morale: hp below an eighth fights to the death", UWCritterRules.MoraleCheck(16, 1, 0, 9, 0), false);
            ExpectBool("morale: hp at an eighth goes on", UWCritterRules.MoraleCheck(16, 2, 0, 9, 0), true);
            ExpectBool("morale: damage above half the vitality withdraws", UWCritterRules.MoraleCheck(16, 8, 15, 9, 3), true);
            ExpectBool("morale: damage at half goes on to the roll", UWCritterRules.MoraleCheck(16, 8, 15, 8, 3), false);
            ExpectBool("morale: 15 - morale >= hp * 16 / vitality + roll, at equality", UWCritterRules.MoraleCheck(16, 8, 7, 0, 0), true);
            ExpectBool("morale: one above and it stays", UWCritterRules.MoraleCheck(16, 8, 7, 0, 1), false);
            ExpectBool("morale: vitality 0 never withdraws", UWCritterRules.MoraleCheck(0, 0, 0, 0, 0), false);
        }

        /// <summary>Spec 7.1, 7.3, 6.3: a collision with the player sets the blocked bit and the
        /// wander step turns a quarter with speed 0; two attackers do not block; one in eight
        /// clears the bit.</summary>
        private void CheckBlockedStep()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 5, 0);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer((8 << 3) + 4, 44);
            npc.SetDestination(8, 5, 0);
            npc.NewDestination = false;
            npc.StraightLineKnown = true;
            npc.FineHeading = 64;
            npc.FacingEighth = 2;
            npc.Speed = 8;
            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            host.DefaultRoll = 2;
            host.Step = new StepResult { Collided = true, HitObject = true, HitObjectIndex = 1, HitObjectItemId = 0x7F, HitObjectIsCreature = true };
            brain.Update(host);

            ExpectBool("blocked: a collision with the player sets the blocked bit", npc.Blocked, true);
            ExpectInt("blocked: the wander step turns a quarter circle", npc.FineHeading, 0);
            ExpectInt("blocked: and stands this update", npc.Speed, 0);
            ExpectBool("blocked: the straight line is forgotten", npc.StraightLineKnown, false);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((8 << 3) + 4, 44);
            host.Objects[7] = new CritterTarget { Exists = true, Index = 7, IsCreature = true, ItemId = 0x45, X = 52, Y = 44, TileX = 6, TileY = 5, HitPoints = 9, Goal = 5 };
            npc.SetDestination(8, 5, 0);
            npc.NewDestination = false;
            npc.StraightLineKnown = true;
            npc.Speed = 8;
            host.DefaultRoll = 2;
            host.Step = new StepResult { Collided = true, HitObject = true, HitObjectIndex = 7, HitObjectItemId = 0x45, HitObjectIsCreature = true };
            brain.Update(host);

            ExpectBool("blocked: two attackers bumping do not block", npc.Blocked, false);
            ExpectBool("blocked: the bump still drops the straight line and takes the path", npc.HasPath, true);
            ExpectInt("blocked: and the walk goes on", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimWalking);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((8 << 3) + 4, 44);
            npc.SetDestination(8, 5, 0);
            npc.NewDestination = false;
            npc.Blocked = true;
            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            host.DefaultRoll = 1;
            brain.Update(host);

            ExpectBool("blocked: RNG(8) != 0 keeps the bit", npc.Blocked, true);
            ExpectInt("blocked: the reset sends it to goal 2", npc.Goal, 2);

            host = new FakeCritterHost();
            npc = MakeRecord(5, 5, 5, 0);
            brain = MakeBrain(npc, MakeRow(), 5, host);
            host.PlacePlayer((8 << 3) + 4, 44);
            npc.SetDestination(8, 5, 0);
            npc.NewDestination = false;
            npc.Blocked = true;
            npc.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimWalking);
            host.DefaultRoll = 0;
            brain.Update(host);

            ExpectBool("blocked: RNG(8) == 0 clears the bit", npc.Blocked, false);
            ExpectInt("blocked: the wander step walks on", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimWalking);
            ExpectInt("blocked: goal 5 stays", npc.Goal, 5);
        }

        /// <summary>Spec 6.8: goal 10 turns within 0x190 squared eighths and talks within 0x90
        /// when the player looks back.</summary>
        private void CheckTalkGoal()
        {
            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 10, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

            host.PlacePlayer(44 + 20, 44, 6, 15, 15);
            brain.Update(host);

            ExpectInt("talk: at 0x190 the creature only stands", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimStanding);
            ExpectInt("talk: and does not turn", npc.FacingEighth, 0);

            host.PlacePlayer(44 + 19, 44, 6, 15, 15);
            brain.Update(host);

            ExpectInt("talk: below 0x190 it turns, one eighth per update", npc.FacingEighth, 1);
            ExpectBool("talk: but does not speak yet", host.HasEvent("talk"), false);

            brain.Update(host);
            ExpectInt("talk: the second update completes the turn", npc.FacingEighth, 2);

            host.PlacePlayer(44 + 12, 44, 6, 15, 15);
            brain.Update(host);
            ExpectBool("talk: at 0x90 it does not speak", host.HasEvent("talk"), false);

            host.PlacePlayer(44 + 11, 44, 2, 15, 15);
            brain.Update(host);
            ExpectBool("talk: below 0x90 with the player looking away it waits", host.HasEvent("talk"), false);

            host.PlacePlayer(44 + 11, 44, 6, 15, 15);
            brain.Update(host);
            ExpectBool("talk: below 0x90 with the player looking back it speaks", host.HasEvent("talk"), true);
            ExpectInt("talk: interval 6 while waiting", npc.Interval, 6);
        }

        /// <summary>
        /// Goals 13 to 15 are the default case of the goal switch and do nothing but set the
        /// interval (SwitchGoals_seg007_1798_3247, 54050-54056). The shipped level data places no creature with such a goal.
        /// </summary>
        private void CheckUnknownGoals()
        {
            Check.Group("Goals 13 to 15");

            for (int goal = 13; goal <= 15; goal++)
            {
                FakeCritterHost host = new FakeCritterHost();
                UWNpc npc = MakeRecord(5, 5, goal, 0);
                UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

                host.PlacePlayer((6 << 3) + 4, (6 << 3) + 4);
                brain.Update(host);

                ExpectInt("goal " + goal + ": takes the interval of the default case",
                    npc.Interval, UWCritterRules.IntervalUnknownGoal);
                ExpectInt("goal " + goal + ": and keeps its goal", npc.Goal, goal);
                ExpectBool("goal " + goal + ": and never starts walking",
                    npc.Animation(Session.Game.Critter) == UWCritterBrain.AnimWalking, false);
                ExpectInt("goal " + goal + ": the player right beside it changes nothing",
                    npc.Goal, goal);
            }
        }

        /// <summary>
        /// The two quest mantras, built out of
        /// ChantMantraAtShrine_ovr143_48D label 581 and the direction routine
        /// GetDetectedCreatureDirections_ovr154_11B.
        /// </summary>
        private static void CheckMantras()
        {
            Check.Group("Mantras");

            ExpectInt("mantra: INSAHN is the Cup of Wonder", UWShrineRules.CupOfWonderMantra, 20);
            ExpectInt("mantra: FANLO is the Key of Truth", UWShrineRules.KeyOfTruthMantra, 21);
            ExpectInt("mantra: NO is the empty one", UWShrineRules.EmptyMantra, 22);
            ExpectInt("mantra: the cup lies on tile 24", UWShrineRules.CupTileX, 24);
            ExpectInt("mantra: and on 45", UWShrineRules.CupTileY, 45);
            ExpectInt("mantra: on level three", UWShrineRules.CupLevel, 3);
            ExpectInt("mantra: the key is object 225", UWShrineRules.KeyOfTruthObjectId, 225);

            // The eight directions of GetCardinal_ovr154_7C: 0 north, clockwise, and the Y
            // axis runs north. A straight direction needs one distance to be more than twice
            // the other.
            ExpectInt("mantra: straight north is 0",
                UWShrineRules.GetCardinalDirection(10, 10, 10, 20), 0);
            ExpectInt("mantra: straight east is 2",
                UWShrineRules.GetCardinalDirection(10, 10, 20, 10), 2);
            ExpectInt("mantra: straight south is 4",
                UWShrineRules.GetCardinalDirection(10, 10, 10, 0), 4);
            ExpectInt("mantra: straight west is 6",
                UWShrineRules.GetCardinalDirection(10, 10, 0, 10), 6);
            ExpectInt("mantra: northeast is 1",
                UWShrineRules.GetCardinalDirection(10, 10, 20, 20), 1);
            ExpectInt("mantra: southeast is 3",
                UWShrineRules.GetCardinalDirection(10, 10, 20, 0), 3);
            ExpectInt("mantra: southwest is 5",
                UWShrineRules.GetCardinalDirection(10, 10, 0, 0), 5);
            ExpectInt("mantra: northwest is 7",
                UWShrineRules.GetCardinalDirection(10, 10, 0, 20), 7);

            // The boundary: straight needs half of the one distance to be GREATER than the
            // other, so twice as far is still the diagonal and anything beyond it is straight.
            ExpectInt("mantra: exactly twice as far is still the diagonal",
                UWShrineRules.GetCardinalDirection(0, 0, 20, 10), 1);
            ExpectInt("mantra: one step less and it is straight east",
                UWShrineRules.GetCardinalDirection(0, 0, 20, 9), 2);
        }
    }
}
