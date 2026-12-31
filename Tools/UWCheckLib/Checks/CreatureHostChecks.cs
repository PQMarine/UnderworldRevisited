using System;
using System.Collections.Generic;
using System.Reflection;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// ICritterHost holds the questions about the world around
    /// one creature and the events out of its mind. Pinned: the host's member count; the session as
    /// the brain's services (ICritterServices: the random source, the clock, the kin alarm and the
    /// path slots, read anew at every call so a level build's fresh clock and alarm reach it); a
    /// brain on the session draws from the session's source and never from its host; the goal
    /// trace as the brain's event, which may have no listener; the injected own height and
    /// ammunition velocities, the actor's from COMOBJ and OBJECTS.DAT (and the fallbacks without
    /// a world).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCreatureHost(DataImport data)
        {
            Check.Group("Creature host (cleanup step 4.13)");

            CheckHostMembers();
            CheckSessionServices();
            CheckBrainOnSession();
            CheckGoalEvent();
            CheckInjectedConstants(data);
        }

        /// <summary>25 members: the level queries, the other objects, the movement, the doors and
        /// the events (32 until the step).</summary>
        private static void CheckHostMembers()
        {
            int count = 0;

            foreach (MemberInfo member in typeof(ICritterHost).GetMembers())
            {
                if (member is PropertyInfo || (member is MethodInfo method && !method.IsSpecialName))
                    count++;
            }

            ExpectInt("host: ICritterHost has 25 members", count, 25);
            ExpectBool("host: no random, clock, alarm, path slots, height, velocity or goal trace on it",
                typeof(ICritterHost).GetMember("Random").Length == 0 && typeof(ICritterHost).GetMember("Clock").Length == 0
                && typeof(ICritterHost).GetMember("Alarm").Length == 0 && typeof(ICritterHost).GetMember("PathSlots").Length == 0
                && typeof(ICritterHost).GetMember("OwnObjectHeight").Length == 0
                && typeof(ICritterHost).GetMember("MissileVelocity").Length == 0
                && typeof(ICritterHost).GetMember("OnGoalChanged").Length == 0, true);
        }

        /// <summary>The session's four services, read anew after ResetCritterServices.</summary>
        private static void CheckSessionServices()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 5);
            ICritterServices services = session;

            ExpectBool("session: the services are the session's own",
                ReferenceEquals(services.Random, session.Random) && ReferenceEquals(services.Alarm, session.CritterAlarm)
                && ReferenceEquals(services.PathSlots, session.CritterPaths) && services.Clock == session.CritterClock.Clock, true);

            session.CritterClock.Advance(64, false);
            ExpectBool("session: the clock as it runs", services.Clock == session.CritterClock.Clock && services.Clock > 0, true);

            UWCritterAlarm old = services.Alarm;

            session.ResetCritterServices();
            ExpectBool("session: a level build's fresh alarm and clock reach the services",
                !ReferenceEquals(services.Alarm, old) && ReferenceEquals(services.Alarm, session.CritterAlarm)
                && services.Clock == 0, true);
        }

        /// <summary>A brain on the session draws from the session's source (a scripted one in front
        /// of it here), its host's own queue untouched.</summary>
        private void CheckBrainOnSession()
        {
            UWGameSession before = Session;
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 9);
            ScriptedRolls script = new ScriptedRolls();
            FakeCritterHost host = new FakeCritterHost();

            Session = session;
            session.Random.Use(script);

            try
            {
                UWNpc npc = MakeRecord(5, 5, 5, 0);
                UWCritterBrain brain = new UWCritterBrain(npc, Session.Game.Critter, MakeRow(), 5, session, host.OwnObjectHeight,
                    host.MissileVelocities);

                // At 8 eighths the 1-in-4 roll starts the swing (CheckMeleeRange): the session's
                // script answers 0, the host's queue would answer 1.
                host.Rolls.Enqueue(1);
                host.PlacePlayer(44 + 8, 44);
                brain.Update(host);

                ExpectInt("services: the session's script answered the swing roll (animation 1)", npc.Animation(Session.Game.Critter), 1);
                ExpectInt("services: the host's own queue is not drawn", host.Rolls.Count, 1);
            }
            finally
            {
                session.Random.Use(null);
                Session = before;
            }
        }

        /// <summary>The goal trace as the brain's event: raised with old and new goal and the
        /// target, and a brain without a listener changes its goal all the same.</summary>
        private void CheckGoalEvent()
        {
            FakeCritterHost host = new FakeCritterHost { ClockValue = 1000 };
            UWNpc victim = MakeRecord(5, 5, 0, 2);
            UWCritterBrain victimBrain = MakeBrain(victim, MakeRow(3, 20, 5, 4), 5, host);
            List<string> heard = new List<string>();

            host.PlacePlayer((6 << 3) + 4, 44);
            victimBrain.OnDamaged(host, 1, 2);

            // The kin alarm of CheckKinAlarm: kin three tiles away joins with goal 5.
            UWNpc kin = MakeRecord(8, 5, 0, 2);
            UWCritterBrain kinBrain = new UWCritterBrain(kin, Session.Game.Critter, MakeRow(3, 20, 5, 4), 9, host, host.OwnObjectHeight,
                host.MissileVelocities);

            kinBrain.GoalChanged += (old, current, target) => heard.Add(old + ">" + current + " at " + target);
            host.ClockValue = 1000 + 0x1FF;
            host.DefaultRoll = 1;
            kinBrain.Update(host);

            ExpectBool("goal event: the alarm's goal 5 is raised with its target",
                heard.Count > 0 && heard[0].StartsWith("0>5", StringComparison.Ordinal), true);
            ExpectBool("goal event: nothing of it reaches the host", host.HasEvent("goal"), false);

            UWNpc quiet = MakeRecord(8, 5, 0, 2);
            UWCritterBrain quietBrain = new UWCritterBrain(quiet, Session.Game.Critter, MakeRow(3, 20, 5, 4), 9, host, host.OwnObjectHeight,
                host.MissileVelocities);

            quietBrain.Update(host);
            ExpectInt("goal event: without a listener the goal changes all the same", quiet.Goal, 5);
        }

        /// <summary>The own height and the velocities the actor hands its brain: COMOBJ's and
        /// OBJECTS.DAT's, the old fallbacks (0x20 and 15) without a world; the brain takes entry n's
        /// low four bits.</summary>
        private void CheckInjectedConstants(DataImport data)
        {
            int[] table = new int[UWObjectProperties.RangedObjectCount];

            for (int at = 0; at < table.Length; at++)
                table[at] = 30 + at;

            UWCritterBrain brain = new UWCritterBrain(MakeRecord(5, 5, 0, 2), Session.Game.Critter, MakeRow(), 5, new FakeCritterHost(), 12, table);

            ExpectBool("constants: the brain's own height and entry n of its table, n's low four bits",
                brain.OwnObjectHeight == 12 && brain.MissileVelocity(3) == 33 && brain.MissileVelocity(0x13) == 33, true);

            UWCreatureActor noWorld = new UWCreatureActor(null, MakeRow(), true, null, new FakeCreatureView(), null,
                Session);
            bool fallback = noWorld.Brain.OwnObjectHeight == 0x20;

            for (int at = 0; at < UWObjectProperties.RangedObjectCount; at++)
                fallback &= noWorld.Brain.MissileVelocity(at) == 15;

            ExpectBool("constants: without a world height 0x20 and velocity 15 (the old fallbacks)", fallback, true);

            if (data == null || data.Session.World.Levels == null || data.Session.World.Levels.Count == 0 || data.GameData.ObjectProperties == null
                || data.GameData.CommonObjectProperties == null || data.GameData.ObjectClassProperties == null)
            {
                Fail("constants: the actor's", "no data");

                return;
            }

            UWLevel level = data.Session.World.Levels[0];
            UWNpc npc = null;
            UWObjectClassProperties.Critter row = default;

            for (int index = 2; index < level.Masterlist.Count && npc == null; index++)
            {
                if (level.Masterlist[index] is UWNpc candidate && UWObjectIds.IsCreature(candidate.ID)
                    && data.GameData.ObjectClassProperties.TryGetCritter(candidate.ID, out row))
                    npc = candidate;
            }

            if (npc == null)
            {
                Fail("constants: the actor's", "no creature on level 1");

                return;
            }

            UWCreatureActor actor = new UWCreatureActor(npc, row, true, ActorWorld(data, level), new FakeCreatureView(), null,
                Session);
            bool constantsMatch = data.GameData.CommonObjectProperties.TryGet(npc.ID, out UWCommonObjectProperties.Entry own)
                && actor.Brain.OwnObjectHeight == own.Height;

            for (int at = 0; at < UWObjectProperties.RangedObjectCount; at++)
                constantsMatch &= actor.Brain.MissileVelocity(at)
                    == data.GameData.ObjectProperties.GetRangedSpeed(UWObjectMechanics.FirstAmmunitionObjectId + at);

            ExpectBool("constants: the actor's from COMOBJ and the ammunition table", constantsMatch, true);
        }
    }
}
