using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature's death as one state machine on
    /// UWCreatureActor (Alive, Dying, Removed), run headless with the fakes (FakeCreatureWorld,
    /// FakeCreatureView) and the brain's own updates on a clock of the check's. Pinned: the kill by
    /// the player (experience once, the body committed once, a second blow starting no second
    /// death), the end at frame 3 with the special death and the remains exactly once, a dying
    /// creature far from the player and under Freeze Time staying Dying until its updates run again
    /// (critter_ai's distance cull, no updates under the freeze), the drowning (the splash, then the commit
    /// and the end in one go), the golem's refusal (Alive at 0 hit points, saved so), the creature
    /// saved while dying and the goal that never finishes dying. Needs the installation (the
    /// creature table, level 1 for the world).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The tile the check's creatures stand on; the player stands beside it or far away.</summary>
        private const int DeathCheckTile = 5;

        private const int DeathCheckFarTile = 40;

        private void CheckCreatureDeath(DataImport data)
        {
            Check.Group("Creature death machine (cleanup step 4.12)");

            if (data == null || data.Session.World.Levels == null || data.Session.World.Levels.Count == 0 || data.GameData.ObjectClassProperties == null
                || data.GameData.CommonObjectProperties == null)
            {
                Fail("creature death", "no data");

                return;
            }

            // A walking kind of level 1 with a table row (the goblins), as the actor's checks take it.
            UWNpc model = null;
            UWObjectClassProperties.Critter row = default;

            foreach (UWObject obj in data.Session.World.Levels[0].Masterlist)
            {
                if (obj is UWNpc npc && UWObjectIds.IsCreature(npc.ID) && npc.HitPoints > 0
                    && data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter candidate)
                    && !candidate.IsFlier && !candidate.IsSwimmer && candidate.Vitality > 0)
                {
                    model = npc;
                    row = candidate;

                    break;
                }
            }

            if (model == null)
            {
                Fail("creature death", "level 1 has no walking creature");

                return;
            }

            int dreams = Session.Quests.Get(UWPlayerRecordUw1.DreamQuestFlag);

            try
            {
                CheckDeathByPlayer(data, model.ID, row);
                CheckDyingStruckThroughRouting(data, model.ID, row);
                CheckDeathFarAway(data, model.ID, row);
                CheckDeathFrozen(data, model.ID, row);
                CheckDeathDrowned(data, model.ID, row);
                CheckDeathRefused(data, model.ID, row);
                CheckDeathLoaded(data, model.ID, row);
                CheckDeathNeverEnding(data, model.ID, row);
                CheckDeathWithoutPicture(data, model.ID, row);
                CheckDeathDropChain();
                CheckDyingInTileList(data, model.ID, row);
            }
            finally
            {
                Session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, dreams);
            }
        }

        /// <summary>As the original, the record is in its tile list
        /// while alive and while dying, until the removal at frame 3 (critter/AI.C:1135-1140) - what
        /// the collision scan of can_place finds (motion/COLLIDE.C:466-527, no dying test), so a
        /// dying body is in a summon's way (IUWWorldObjects.CanPlace); the blows ask the same.</summary>
        private void CheckDyingInTileList(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            ICritterHost host = one.Host;

            bool alive = one.Actor.IsInTileList;

            host.OnDeathStarted(false);

            bool dying = one.Actor.Death.State == UWCreatureDeathState.Dying && one.Actor.IsInTileList
                && one.Actor.TakesBlows;

            host.OnDeathFinished();
            ExpectBool("tile list: alive and dying the body is in the way (can_place), removed it is not",
                alive && dying && !one.Actor.IsInTileList && !one.Actor.TakesBlows, true);
        }

        /// <summary>A creature of the check's own on tile 5/5, not in the level's list: 20 hit points,
        /// this goal and whoami, standing, due at slot 0 every four slots.</summary>
        private ActorUnderTest DeathActor(FakeCreatureWorld world, int itemId, UWObjectClassProperties.Critter row,
            int whoami, int goal = 8, int hitPoints = 20, int animation = UWCritterBrain.AnimStanding, int frame = 0)
        {
            UWNpc npc = new UWNpc((ushort)itemId);

            npc.RecordTileX = DeathCheckTile;
            npc.RecordTileY = DeathCheckTile;
            npc.FineX = 4;
            npc.FineY = 4;
            npc.HitPoints = hitPoints;
            npc.Goal = goal;
            npc.SetAnimation(Session.Game.Critter, animation);
            npc.Frame = frame;
            npc.Interval = UWCritterRules.IntervalWalking;
            npc.DueSlot = 0;
            npc.WhoAmI = whoami;

            return MakeActor(world, npc, row);
        }

        /// <summary>The player beside the creature, or far from it (more than ten tiles: the brain's
        /// distance cull, the view being far as well in the fake world).</summary>
        private static void PlacePlayerForDeath(FakeCreatureWorld world, bool near)
        {
            int tile = near ? DeathCheckTile : DeathCheckFarTile;

            world.PlayerThere = true;
            world.Player = new CritterTarget
            {
                Exists = true,
                Index = UWCritterBrain.PlayerIndex,
                IsPlayer = true,
                TileX = tile,
                TileY = tile + 1,
                X = (tile << 3) + 4,
                Y = ((tile + 1) << 3) + 4,
                HitPoints = 30
            };
        }

        /// <summary>Frames of the driver: the clock advances by a frame's four slots (frozen: by none,
        /// as UWCritterDriver hands it Freeze Time) and the creature runs what is due.</summary>
        private static void RunDeathFrames(ActorUnderTest actor, UWCritterClock clock, int frames, bool frozen = false)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                clock.Advance(UWCritterRules.SlotPitTicks * UWCritterRules.MaxSlotsPerFrame, false, frozen);
                actor.Actor.RunDueUpdates(clock);
            }
        }

        private static int CountLines(List<string> log, string line)
        {
            return log.FindAll(entry => entry == line).Count;
        }

        /// <summary>The player's kill near him: Alive, Dying with the experience and the body committed
        /// once, a second blow without a second death, Removed at frame 3 with the remains once.</summary>
        private void CheckDeathByPlayer(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            UWCritterClock clock = new UWCritterClock();
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;

            PlacePlayerForDeath(world, true);
            ExpectBool("by the player: a new creature is alive", one.Actor.Death.State == UWCreatureDeathState.Alive
                && !one.Actor.IsDead && !one.Health.IsDestroyed, true);

            int experience = vitals.Skills.Experience;

            one.Actor.TakeBlow(500, UWCritterBrain.PlayerIndex);

            int gained = vitals.Skills.Experience - experience;

            ExpectBool("by the player: Dying, the body committed once",
                one.Actor.Death.State == UWCreatureDeathState.Dying && one.Actor.IsDead && one.Health.IsDestroyed
                && CountLines(one.View.Log, "destroyed") == 1, true);
            ExpectBool("by the player: the kill's experience (" + gained + ")", gained > 0, true);
            ExpectBool("by the player: sequence 0x0C from frame 0 with 0 hit points",
                one.Actor.Npc.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying && one.Actor.Npc.Frame == 0
                && one.Actor.Npc.HitPoints == 0, true);

            experience = vitals.Skills.Experience;
            one.Actor.TakeBlow(5, UWCritterBrain.PlayerIndex);
            ExpectBool("by the player: a blow on the dying one lands, but starts no second death",
                vitals.Skills.Experience == experience && CountLines(one.View.Log, "destroyed") == 1
                && one.View.Events.FindAll(eventName => eventName.StartsWith("dying")).Count == 1
                && one.Actor.Npc.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying, true);

            RunDeathFrames(one, clock, 3);
            ExpectBool("by the player: three updates later still dying, at frame 3",
                one.Actor.Death.State == UWCreatureDeathState.Dying && one.Actor.Npc.Frame == UWCritterRules.DeathRemovalFrame
                && !one.View.Log.Contains("complete death"), true);

            RunDeathFrames(one, clock, 1);
            ExpectBool("by the player: frame 3's update removes it, remains once",
                one.Actor.Death.State == UWCreatureDeathState.Removed && one.Actor.IsRemoved
                && CountLines(one.View.Log, "complete death") == 1, true);

            RunDeathFrames(one, clock, 8);
            one.Actor.Host.OnDeathFinished();
            ExpectBool("by the player: nothing more - no update, no second end",
                CountLines(one.View.Log, "complete death") == 1 && CountLines(one.View.Log, "destroyed") == 1, true);
        }

        /// <summary>
        /// The player's blow on
        /// a DYING creature reaches DamageNPC through the world's routing - damage_critter has no dying
        /// test (UnderworldExhumed critter/AI.C:1458-1513): the attacker byte, the kin alarm, the
        /// foe-hurt music; the tally grows by the whole damage (UWCreatureActor.TakeBlow); crit_die starts no second death and no second experience.
        /// A removed one takes nothing.
        /// </summary>
        private void CheckDyingStruckThroughRouting(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;
            ActorBlowBodies bodies = new ActorBlowBodies(one.Actor);
            UWDamageTarget target = UWDamageTarget.Creature(one.Actor.Index);
            UWCritterClock clock = new UWCritterClock();

            PlacePlayerForDeath(world, true);
            one.Actor.Npc.IsAlly = false;
            ExpectBool("dying, routed: a living one takes blows", one.Actor.TakesBlows, true);

            Session.BlowRouting.Land(bodies, target, UWBlow.PlayerBlow(500));

            int experience = vitals.Skills.Experience;

            ExpectBool("dying, routed: the player's blow kills - Dying, the body committed once",
                one.Actor.Death.State == UWCreatureDeathState.Dying && CountLines(one.View.Log, "destroyed") == 1
                && one.Actor.TakesBlows, true);

            // Another attacker in byte 0x12, the tally and the alarm cleared, the music logs emptied:
            // what the next blow writes is its own.
            one.Actor.Npc.Attacker = 7;
            one.Actor.Npc.DamageTaken = 0;
            Session.CritterAlarm.Reset();
            world.Log.Clear();
            world.WorldFake.Shown.Log.Clear();

            Session.BlowRouting.Land(bodies, target, UWBlow.PlayerBlow(6));

            ExpectBool("dying, routed: the player's blow stores the player as attacker (byte 0x12)",
                one.Actor.Npc.Attacker == UWCritterBrain.PlayerIndex, true);
            ExpectBool("dying, routed: the kin alarm names the dying one",
                Session.CritterAlarm.Kind != UWCritterAlarm.NoKind
                && Session.CritterAlarm.Index == one.Actor.Index, true);
            ExpectBool("dying, routed: the foe-hurt music and the combat timer",
                world.WorldFake.Shown.Log.Contains("music " + UWCritterRules.HurtCombatTheme)
                && world.Log.Contains("mark combat"), true);
            ExpectInt("dying, routed: the tally grows by the whole damage (SET_DAMAGE)", one.Actor.Npc.DamageTaken, 6);

            // The byte wraps as the original's field does (include/object.h:286).
            one.Actor.Npc.DamageTaken = 250;
            Session.BlowRouting.Land(bodies, target, UWBlow.PlayerBlow(10));
            ExpectInt("dying, routed: the tally is a byte - 250 and 10 wrap to 4", one.Actor.Npc.DamageTaken, 4);
            ExpectBool("dying, routed: no second death, no second experience, still at 0 hit points",
                vitals.Skills.Experience == experience && CountLines(one.View.Log, "destroyed") == 1
                && one.View.Events.FindAll(eventName => eventName.StartsWith("dying")).Count == 1
                && one.Actor.Death.State == UWCreatureDeathState.Dying && one.Actor.Npc.HitPoints == 0, true);

            // A creature's blow the same way: its index in byte 0x12, no alarm.
            Session.CritterAlarm.Reset();
            Session.BlowRouting.Land(bodies, target, UWBlow.CreatureBlow(4, 9));
            ExpectBool("dying, routed: a creature's blow stores its attacker, no alarm",
                one.Actor.Npc.Attacker == 9 && Session.CritterAlarm.Kind == UWCritterAlarm.NoKind, true);

            RunDeathFrames(one, clock, 4);
            one.Actor.Npc.Attacker = 7;
            Session.BlowRouting.Land(bodies, target, UWBlow.PlayerBlow(6));
            ExpectBool("dying, routed: once removed it takes nothing",
                one.Actor.IsRemoved && !one.Actor.TakesBlows && one.Actor.Npc.Attacker == 7, true);
        }

        /// <summary>B22: killed by another creature far from the player, Tyball's whoami: no end while
        /// the brain culls it, the special death and the remains once when the player comes near.</summary>
        private void CheckDeathFarAway(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest tyball = DeathActor(world, itemId, row, UWSpecialDeaths.TyballWhoami);
            UWCritterClock clock = new UWCritterClock();
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;

            Session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, 0);
            PlacePlayerForDeath(world, false);

            int experience = vitals.Skills.Experience;

            tyball.Actor.TakeBlow(500, 7);
            ExpectBool("far: another creature's kill gives no experience, the machine is Dying",
                vitals.Skills.Experience == experience && tyball.Actor.Death.State == UWCreatureDeathState.Dying, true);

            RunDeathFrames(tyball, clock, 40);
            ExpectBool("far: forty frames later still Dying at frame 0 - no remains, no special death (B22)",
                tyball.Actor.Death.State == UWCreatureDeathState.Dying && tyball.Actor.Npc.Frame == 0
                && !tyball.View.Log.Contains("complete death") && !world.WorldFake.Shown.Log.Contains("cutscene 2"), true);

            PlacePlayerForDeath(world, true);
            RunDeathFrames(tyball, clock, 12);
            ExpectBool("far: the player near, it ends on its own updates - the special death once and the remains once",
                tyball.Actor.Death.State == UWCreatureDeathState.Removed
                && CountLines(world.WorldFake.Shown.Log, "cutscene 2") == 1
                && CountLines(tyball.View.Log, "complete death") == 1, true);
            ExpectInt("far: Tyball's dream bit", Session.Quests.Get(UWPlayerRecordUw1.DreamQuestFlag) & 4, 4);
        }

        /// <summary>B22: killed, then Freeze Time - no updates, so it stays Dying; it ends once when the
        /// freeze is over.</summary>
        private void CheckDeathFrozen(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            UWCritterClock clock = new UWCritterClock();

            PlacePlayerForDeath(world, true);
            one.Actor.TakeBlow(500, UWCritterBrain.PlayerIndex);

            // The first death picture at once, with no update of its own (go_into_dying_sequence writes
            // sequence 0x0C frame 0 and the renderer draws the record).
            string deathPicture = "motion " + UWCritterBrain.AnimDying + "/0";

            ExpectBool("frozen: the first death picture at once, right after the commit",
                one.View.Log.Count >= 2 && one.View.Log[one.View.Log.Count - 2] == "destroyed"
                && one.View.Log[one.View.Log.Count - 1] == deathPicture, true);

            RunDeathFrames(one, clock, 40, true);
            ExpectBool("frozen: forty frozen frames later still Dying at frame 0, no remains (B22)",
                one.Actor.Death.State == UWCreatureDeathState.Dying && one.Actor.Npc.Frame == 0
                && !one.View.Log.Contains("complete death"), true);
            ExpectBool("frozen: the first death picture stays - no other picture while frozen",
                one.View.Log.FindAll(line => line.StartsWith("motion")).Count == 1
                && one.View.Log[one.View.Log.Count - 1] == deathPicture, true);

            RunDeathFrames(one, clock, 12);
            ExpectBool("frozen: after the freeze it ends once",
                one.Actor.Death.State == UWCreatureDeathState.Removed && CountLines(one.View.Log, "complete death") == 1, true);
        }

        /// <summary>The drowning as the brain raises it in one update (the splash, then frame 3): from
        /// Alive straight to Removed, the body committed on the way, no experience.</summary>
        private void CheckDeathDrowned(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            ICritterHost host = one.Host;
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;
            int experience = vitals.Skills.Experience;

            host.OnDrowned();
            ExpectBool("drowned: the splash leaves the machine Alive",
                one.Actor.Death.State == UWCreatureDeathState.Alive && one.View.Log.Contains("drowning"), true);

            host.OnDeathFinished();
            ExpectBool("drowned: splash, commit, end - in that order, once",
                string.Join(",", one.View.Log) == "drowning,destroyed,complete death"
                && one.Actor.Death.State == UWCreatureDeathState.Removed && vitals.Skills.Experience == experience, true);
            ExpectInt("drowned: the hit points stay (crit_hndlr_walk)", one.Actor.Npc.HitPoints, 20);

            // A goal-3 creature that drowned: sequence 0x0C at frame 3 with its hit points (the brain's
            // drowning, as the original since 4.12b). It is no creature saved while dying - Alive, saved
            // with its hit points and the sequence - and it never finishes (goal 3 skips the machine).
            FakeCreatureWorld goal3World = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest goal3 = DeathActor(goal3World, itemId, row, 0, 3, 20, UWCritterBrain.AnimDying,
                UWCritterRules.DeathRemovalFrame);
            UWCritterClock clock = new UWCritterClock();

            PlacePlayerForDeath(goal3World, true);
            Session.WorldCapture.CaptureCritter(new UWTileQueries(null, null, Session), goal3.Actor.Npc, goal3.Actor.IsDead, false);
            ExpectBool("drowned, goal 3: Alive, not loaded dying, saved with its hit points and the sequence",
                !goal3.Actor.Death.IsLoadedDying && goal3.Actor.Death.State == UWCreatureDeathState.Alive
                && goal3.Actor.Npc.HitPoints == 20 && goal3.Actor.Npc.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying, true);

            RunDeathFrames(goal3, clock, 40);
            ExpectBool("drowned, goal 3: it never finishes - no end, no remains",
                goal3.Actor.Death.State == UWCreatureDeathState.Alive && !goal3.View.Log.Contains("complete death"), true);
        }

        /// <summary>The golem refuses: the machine stays Alive at 0 hit points, nothing committed, and a
        /// save keeps the 0; his reward once.</summary>
        private void CheckDeathRefused(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest golem = DeathActor(world, itemId, row, UWSpecialDeaths.MetalGolemWhoami);
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;

            PlacePlayerForDeath(world, true);

            int experience = vitals.Skills.Experience;

            golem.Actor.TakeBlow(500, UWCritterBrain.PlayerIndex);

            int gained = vitals.Skills.Experience - experience;

            ExpectBool("golem: the death refused - Alive with 0 hit points, the body not destroyed",
                golem.Actor.Death.State == UWCreatureDeathState.Alive && !golem.Actor.IsDead && !golem.Health.IsDestroyed
                && golem.Actor.Npc.HitPoints == 0 && !golem.View.Log.Contains("destroyed")
                && golem.View.HasEvent("death refused"), true);
            ExpectBool("golem: his reward (" + gained + ") and his talk", gained > 0
                && world.WorldFake.Log.Exists(line => line.StartsWith("talk")), true);

            experience = vitals.Skills.Experience;
            golem.Actor.TakeBlow(5, UWCritterBrain.PlayerIndex);
            ExpectBool("golem: the next blow is refused again, no second reward",
                golem.Actor.Death.State == UWCreatureDeathState.Alive && vitals.Skills.Experience == experience, true);

            Session.WorldCapture.CaptureCritter(new UWTileQueries(null, null, Session), golem.Actor.Npc, golem.Actor.IsDead, false);
            ExpectInt("golem: saved with his 0", golem.Actor.Npc.HitPoints, 0);
        }

        /// <summary>B11: saved while dying, it starts Dying - the body committed once, no experience -
        /// a blow starts no second death, and it ends at frame 3 once.</summary>
        private void CheckDeathLoaded(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            UWPlayerVitals vitals = world.WorldFake.Body.Numbers;
            int experience = vitals.Skills.Experience;
            ActorUnderTest loaded = DeathActor(world, itemId, row, 0, 8, 0, UWCritterBrain.AnimDying, 2);
            UWCritterClock clock = new UWCritterClock();

            ExpectBool("loaded dying: starts Dying, committed once, no experience",
                loaded.Actor.Death.IsLoadedDying && loaded.Actor.Death.State == UWCreatureDeathState.Dying
                && CountLines(loaded.View.Log, "destroyed") == 1 && vitals.Skills.Experience == experience, true);

            PlacePlayerForDeath(world, true);
            loaded.Actor.TakeBlow(5, UWCritterBrain.PlayerIndex);
            ExpectBool("loaded dying: a blow starts no second death",
                !loaded.View.HasEvent("dying") && vitals.Skills.Experience == experience && loaded.Actor.Npc.Frame == 2, true);

            // Through the level's capture over the session world's actors.
            UWGameSession own = new UWGameSession(UWGameProfiles.Uw1, 1);

            own.World.Actors.Join(loaded.Actor);
            own.WorldCapture.CaptureLevel(new UWTileQueries(null, null, Session));
            ExpectBool("loaded dying: saved again with 0 hit points and the sequence",
                loaded.Actor.Npc.HitPoints == 0 && loaded.Actor.Npc.Animation(Session.Game.Critter) == UWCritterBrain.AnimDying, true);

            RunDeathFrames(loaded, clock, 12);
            ExpectBool("loaded dying: it ends from the saved frame, once",
                loaded.Actor.Death.State == UWCreatureDeathState.Removed && CountLines(loaded.View.Log, "complete death") == 1
                && CountLines(loaded.View.Log, "destroyed") == 1, true);
        }

        /// <summary>
        /// A creature without a picture. Its picture gone, the core's view shows it (found by
        /// its record, a blow on its own body), it stays in the world (a hidden one too), and its death runs to the end
        /// without a picture: its body committed once, Removed at frame 3, out of the list at once. A picture
        /// attached again shows it; a picture that is not its own going changes nothing.
        /// </summary>
        private void CheckDeathWithoutPicture(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0);
            UWCreatureActor actor = one.Actor;
            UWLevelActors list = new UWLevelActors();
            UWCritterClock clock = new UWCritterClock();

            list.Join(actor);
            actor.DetachView(one.View);

            UWCreatureRef creatureRef = actor.View.Ref;
            UWDamageTarget target = actor.View.DamageTarget;

            ExpectBool("no picture (G-f1b): the core's view, found by its record, a blow on its own body, still in the world",
                actor.View is UWCreatureNoView && !actor.HasPicture && list.Contains(actor) && actor.Joined == list
                && creatureRef.BodyTile.X == actor.Npc.RecordTileX && creatureRef.BodyTile.Y == actor.Npc.RecordTileY && creatureRef.Index == actor.Index
                && target.Kind == UWDamageTargetKind.Creature && target.Index == actor.Index && target.Body == (object)actor.Body,
                true);

            actor.AttachView(one.View);
            bool shown = actor.HasPicture && actor.View == one.View;
            actor.DetachView(new FakeCreatureView());
            shown &= actor.View == one.View;
            actor.DetachView(one.View);
            ExpectBool("no picture (G-f1b): a picture attached shows it, another going changes nothing", shown && !actor.HasPicture,
                true);

            PlacePlayerForDeath(world, true);
            actor.TakeBlow(500, 7);
            RunDeathFrames(one, clock, 40);
            ExpectBool("no picture (G-f1a): it dies to the end - committed, Removed, out of the list at once, no picture asked",
                actor.Death.State == UWCreatureDeathState.Removed && one.Health != null && one.Health.IsDestroyed
                && !list.Contains(actor) && actor.Joined == null && !one.View.Log.Contains("complete death"), true);
        }

        /// <summary>Goal 11 skips the animation machine: dying, it never reaches frame 3, so nothing
        /// removes it, as in the original.</summary>
        private void CheckDeathNeverEnding(DataImport data, int itemId, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, data.Session.World.Levels[0]);
            ActorUnderTest one = DeathActor(world, itemId, row, 0, 11);
            UWCritterClock clock = new UWCritterClock();

            PlacePlayerForDeath(world, true);
            one.Actor.TakeBlow(500, 7);
            RunDeathFrames(one, clock, 40);
            ExpectBool("goal 11: dying for good - no end, no remains",
                one.Actor.Death.State == UWCreatureDeathState.Dying && !one.View.Log.Contains("complete death"), true);
        }

        /// <summary>As the original, generate_inventory puts each rolled
        /// piece at the head of the creature's chain (Obj_Add), so the one spill of the death
        /// (drop_some_objects) goes through the loot last rolled first, then what it carried.</summary>
        private static void CheckDeathDropChain()
        {
            UWObject carriedA = new UWObject(0x01);
            UWObject carriedB = new UWObject(0x02);
            UWObject coin = new UWObject(0xA0);
            UWObject meat = new UWObject(0xB0);
            UWObject club = new UWObject(0x04);
            List<UWObject> chain = new List<UWObject> { carriedA, carriedB };

            UWCritterLoot.AddToChain(chain, new List<UWObject> { coin, meat, null, club });
            ExpectBool("drop chain: the loot at the head, the last rolled first, then the carried items",
                chain.Count == 5 && chain[0] == club && chain[1] == meat && chain[2] == coin
                && chain[3] == carriedA && chain[4] == carriedB, true);
        }
    }
}
