using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// TIME PASSING FOR THE CREATURES: the level pass of
    /// CRITTIME.C (update_all_critters_whilst_player_snoozes, up_crit) on a level change and after
    /// a night - healing half way to the average, the transient bits, the record written so the
    /// mind sees it at once - and the five-minute block's yearly_checkup.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCreatureTimePass(DataImport data)
        {
            Check.Group("Creature time pass (CRITTIME.C up_crit)");

            // up_crit: (hp + avghit) / 2 below the average, never above it.
            ExpectInt("heal: avghit 20, hp 18 -> 19", UWLevelExit.HealedHitPoints(18, 20), 19);
            ExpectInt("heal: avghit 20, hp 2 -> 11", UWLevelExit.HealedHitPoints(2, 20), 11);
            ExpectInt("heal: avghit 30, hp 28 -> 29", UWLevelExit.HealedHitPoints(28, 30), 29);
            ExpectInt("heal: at the average nothing", UWLevelExit.HealedHitPoints(20, 20), 20);
            ExpectInt("heal: above the average nothing", UWLevelExit.HealedHitPoints(25, 20), 25);
            ExpectInt("mood: hostile counts -1", UWLevelExit.MoodOf(0), -1);
            ExpectInt("mood: friendly counts +1", UWLevelExit.MoodOf(3), 1);
            ExpectInt("mood: upset and mellow count nothing", UWLevelExit.MoodOf(1) + UWLevelExit.MoodOf(2), 0);
            ExpectInt("mood: clamped at hostile", UWLevelExit.ShiftedAttitude(1, -3), 0);
            ExpectInt("mood: clamped at friendly", UWLevelExit.ShiftedAttitude(2, 4), 3);

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                ExpectBool("time pass: level 1 loaded", false, true);
                return;
            }

            MissileFixture fixture = BuildMissileFixture(data, level, UWGame.Uw1);
            UWTileQueries queries = new UWTileQueries(level, data, Session);
            UWWorldEdit edit = new UWWorldEdit(queries);
            UWWorldPlacement placement = new UWWorldPlacement(edit) { MotionWorld = () => fixture };

            if (!FindMovableCreature(queries, out UWNpc npc, out UWTilePos away, out UWObjectClassProperties.Critter stats))
            {
                ExpectBool("time pass: a creature with a free home post on level 1", false, true);
                return;
            }

            UWNpc temporary = FindOtherCreature(queries, npc);

            int homeX = npc.HomeX;
            int homeY = npc.HomeY;

            // Pushed off its post, wounded, an ally that had seen the player and made a stand.
            edit.Move(npc, away.X, away.Y);
            npc.RecordTileX = away.X;
            npc.RecordTileY = away.Y;
            npc.HitPoints = 1;
            npc.IsAlly = true;
            npc.Fed = true;
            npc.TargetConfirmed = true;
            npc.HeardSomething = true;
            npc.MadeStand = true;
            npc.Relentless = true;
            npc.SpellSlot = 2;
            npc.Goal = UWNpc.GoalWantToTalk;

            if (temporary != null)
                temporary.IsTemporary = true;

            RecordingTimeHost host = new RecordingTimeHost(edit);

            Session.LevelExit.PassTime(placement, host, out int removed, UWGameProfiles.Uw1);

            ExpectBool("time pass: sent home in the record's word 0x16", npc.RecordTileX == homeX && npc.RecordTileY == homeY, true);
            ExpectBool("time pass: ... and in the home tile's list", level.GetTile(homeX, homeY).ObjectsInTile.Contains(npc), true);
            ExpectBool("time pass: ... and out of the other's", level.GetTile(away.X, away.Y).ObjectsInTile.Contains(npc), false);
            ExpectInt("time pass: healed half way in the record", npc.HitPoints, (1 + stats.Vitality) / 2);
            ExpectBool("time pass: the ally bit cleared in the record", npc.IsAlly, false);
            ExpectBool("time pass: fed cleared", npc.Fed, false);
            ExpectBool("time pass: bits 0, 1, 4, 5 cleared",
                npc.TargetConfirmed || npc.HeardSomething || npc.MadeStand || npc.Relentless, false);
            ExpectInt("time pass: the spell slot (bits 2-3) kept", npc.SpellSlot, 2);
            ExpectInt("time pass: the goal kept (goal 10 too)", npc.Goal, UWNpc.GoalWantToTalk);
            ExpectBool("time pass: the host was told", host.Changed.Contains(npc), true);

            if (temporary != null)
            {
                ExpectInt("time pass: the temporary creature removed", removed, 1);
                ExpectBool("time pass: ... out of every tile list", queries.FindTileHolding(temporary) == null, true);
                ExpectBool("time pass: ... through the host", host.Removed.Contains(temporary), true);
            }

            // WHAT IS IN THE WAY keeps it where it is (can_place over the tile lists), pushed off again each time: the player
            // on the home spot (a vorz of Talorus at home on the sleeper's tile is not set down on him), a barrel there; the
            // same player high above the spot does not.
            UWTile homeTile = level.GetTile(homeX, homeY);
            int homeZ = Math.Max(0, Math.Min(127, UWUnits.RoundToInt(homeTile.FloorHeight / UWWorldScale.ZPosStep)));

            UWSleepRules.TryGetAmbushSpot(homeTile.TileType, out int subX, out int subY);

            bool GoesHome()
            {
                edit.Move(npc, away.X, away.Y);

                npc.RecordTileX = away.X;
                npc.RecordTileY = away.Y;

                Session.LevelExit.PassTime(placement, new RecordingTimeHost(edit), out _, UWGameProfiles.Uw1);

                return npc.RecordTileX == homeX && npc.RecordTileY == homeY;
            }

            fixture.PlayerX8 = (homeX << 3) + subX;
            fixture.PlayerY8 = (homeY << 3) + subY;
            fixture.PlayerZ = homeZ;
            fixture.HasPlayer = true;
            ExpectBool("time pass: the player on the home spot keeps it where it is (in the record and the list)",
                !GoesHome() && level.GetTile(away.X, away.Y).ObjectsInTile.Contains(npc), true);
            fixture.PlayerZ = homeZ + 100;
            ExpectBool("time pass: the player high above the home spot does not keep it away", GoesHome(), true);
            fixture.HasPlayer = false;

            UWObject barrel = new UWObject(BarrelId) { XPos = (ushort)subX, YPos = (ushort)subY, ZPos = homeZ };

            homeTile.ObjectsInTile.Add(barrel);

            try
            {
                ExpectBool("time pass: a barrel on the home spot keeps it where it is", GoesHome(), false);
            }
            finally
            {
                homeTile.ObjectsInTile.Remove(barrel);
            }

            ExpectBool("time pass: ... and without it it goes home", GoesHome(), true);
        }

        private const ushort BarrelId = 0x15B;

        /// <summary>yearly_checkup (CRITTIME.C) from the 24th player tick (PLAYTIME.C).</summary>
        private void CheckYearlyCheckup(DataImport data)
        {
            Check.Group("Five-minute checkup (CRITTIME.C yearly_checkup)");

            FakeVitalsHost vitalsHost = new FakeVitalsHost();
            UWPlayerVitals vitals = vitalsHost.Watch(new UWPlayerVitals(vitalsHost, Session));

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            for (int tick = 0; tick < UWPlayerTick.FiveMinuteTicks - 1; tick++)
                vitals.RunGameTick(0);

            ExpectInt("checkup: nothing for 23 ticks", vitalsHost.FiveMinuteBlocks, 0);
            vitals.RunGameTick(0);
            ExpectInt("checkup: the level's share on the 24th", vitalsHost.FiveMinuteBlocks, 1);

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                ExpectBool("checkup: level 1 loaded", false, true);
                return;
            }

            UWTileQueries queries = new UWTileQueries(level, data, Session);
            UWNpc npc = FindOtherCreature(queries, null);

            try
            {
                // rand() % 2 == 1 fed; rand() % 4 == 1 keeps the ally bit.
                npc.IsAlly = true;
                npc.Fed = false;
                Session.Random.Use(new ConstantRandom(1));
                Session.LevelExit.YearlyCheckup(queries);
                ExpectBool("checkup: a 1 feeds it", npc.Fed, true);
                ExpectBool("checkup: ... and a 1 of four keeps the ally", npc.IsAlly, true);

                Session.Random.Use(new ConstantRandom(3));
                Session.LevelExit.YearlyCheckup(queries);
                ExpectBool("checkup: a 3 of four clears the ally bit", npc.IsAlly, false);

                Session.Random.Use(new ConstantRandom(0));
                Session.LevelExit.YearlyCheckup(queries);
                ExpectBool("checkup: a 0 leaves it unfed", npc.Fed, false);

                // The same block's wandering monsters: (rand() & 3) == 0.
                ExpectBool("wandering monsters: a 0 of four calls them", Session.RespawnRules.RollOpportunity(), true);
                Session.Random.Use(new ConstantRandom(1));
                ExpectBool("wandering monsters: ... a 1 does not", Session.RespawnRules.RollOpportunity(), false);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>A25: a dying creature captured before a save or a level change stays in its
        /// tile list with 0 hit points (critter_ai keeps it until frame 3).</summary>
        private void CheckDyingCreatureKept(DataImport data)
        {
            Check.Group("A dying creature stays in the data (AI.C critter_ai)");

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
            {
                ExpectBool("dying: level 1 loaded", false, true);
                return;
            }

            UWTileQueries queries = new UWTileQueries(level, data, Session);
            UWNpc npc = FindOtherCreature(queries, null);
            UWTile tile = queries.FindTileHolding(npc);

            Session.WorldCapture.CaptureCritter(queries, npc, true, false);

            ExpectBool("dying: still in its tile list", tile != null && tile.ObjectsInTile.Contains(npc), true);
            ExpectInt("dying: with 0 hit points", npc.HitPoints, 0);
        }

        /// <summary>damage_critter (AI.C) with from 0 - the ward rune, a damage trap, the lava:
        /// the tally grows, but no attacker, no kin alarm, no music; a kill is nobody's.</summary>
        private void CheckDamageWithoutAttacker()
        {
            Check.Group("Damage without an attacker (AI.C damage_critter, who 0)");

            FakeCritterHost host = new FakeCritterHost();
            UWNpc npc = MakeRecord(5, 5, 0, 2);
            UWCritterBrain brain = MakeBrain(npc, MakeRow(3, 20, 5, 4), 5, host);

            host.ClockValue = 1000;
            host.PlacePlayer((6 << 3) + 4, 44);
            brain.OnDamaged(host, 0, 3);

            ExpectInt("no attacker: the tally grows", npc.DamageTaken, 3);
            ExpectInt("no attacker: ... the hit points fall", npc.HitPoints, 17);
            ExpectInt("no attacker: no attacker recorded", npc.Attacker, 0);
            ExpectInt("no attacker: no kin alarm", host.Alarm.Kind, UWCritterAlarm.NoKind);
            ExpectBool("no attacker: no combat music", host.HasEvent("music"), false);

            brain.OnDamaged(host, 0, 30);
            ExpectBool("no attacker: it can still die", host.HasEvent("death"), true);
        }

        /// <summary>critter_ai (AI.C:1133-1135): goals 3 and 11 skip the animation machine, so a
        /// flutterer that dies never reaches frame 3 - no removal, however long it runs; a further
        /// blow starts no second death.
        /// A goal-8 creature beside it finishes as usual.</summary>
        private void CheckEndlessDying()
        {
            Check.Group("Endless dying of goals 3 and 11 (AI.C critter_ai)");

            ExpectBool("goal 3 skips the animation machine", UWCritterRules.SkipsAnimationMachine(3), true);
            ExpectBool("goal 11 too", UWCritterRules.SkipsAnimationMachine(11), true);
            ExpectBool("goal 8 does not", UWCritterRules.SkipsAnimationMachine(8), false);

            foreach (int goal in new[] { 11, 8 })
            {
                FakeCritterHost host = new FakeCritterHost { DefaultRoll = 1 };
                UWNpc npc = MakeRecord(5, 5, goal, 2, -1, -1, 3);
                UWCritterBrain brain = MakeBrain(npc, MakeRow(), 5, host);

                host.PlacePlayer((9 << 3) + 4, (9 << 3) + 4);
                brain.OnDamaged(host, 0, 10);

                bool removed = false;

                for (int at = 0; at < 20 && !removed; at++)
                    removed = brain.Update(host).Removed;

                string who = "goal " + goal;

                ExpectInt(who + ": dying with 0 hit points", npc.HitPoints, 0);
                ExpectBool(who + ": removed within 20 updates", removed, goal == 8);

                if (goal != 11)
                    continue;

                ExpectInt(who + ": still the death animation", npc.Animation(Session.Game.Critter), UWCritterBrain.AnimDying);
                ExpectInt(who + ": goal unchanged", npc.Goal, 11);

                host.Events.Clear();
                brain.OnDamaged(host, 0, 5);
                ExpectBool(who + ": a further blow starts no second death", host.HasEvent("death"), false);
            }
        }

        /// <summary>CRITTIME.C set_creatures_to/from_saved_game:
        /// the kin alarm goes into PLAYER.DAT 0xBA-0xC1 with its time as a game clock value and
        /// comes back on loading as old as it was, against a critter clock that restarted at 0.</summary>
        private void CheckKinAlarmSaved()
        {
            Check.Group("Kin alarm in the save (CRITTIME.C set_creatures_to/from_saved_game)");

            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "UWSelfCheck-alarm-" + Guid.NewGuid().ToString("N"));

            try
            {
                System.IO.Directory.CreateDirectory(folder);

                UWPlayerRecordUw1 record = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

                ExpectInt("fresh character: no victim", record.AlarmIndex, 0);
                ExpectInt("fresh character: kind 0xFF", record.AlarmKind, UWCritterAlarm.NoKind);

                // The blow 0x80 ticks before saving, on a critter clock at 5000 and a game clock at 90000 - written into the
                // record at the save's moment (UWCritterAlarm.WriteInto).
                UWCritterAlarm alarm = new UWCritterAlarm();

                alarm.Record(37, 4, 12, 50, 2, 5000 - 0x80);
                record.GameClock = 90000;
                alarm.WriteInto(record, 5000);

                string playerFile = System.IO.Path.Combine(folder, UWSaveCodec.PlayerFileName);

                System.IO.File.WriteAllBytes(playerFile, record.ToBytes());

                UWPlayerRecordUw1 loaded = UWPlayerRecordUw1.Load(folder);

                ExpectInt("0xBA: the victim", loaded.AlarmIndex, 37);
                ExpectInt("0xBB: its kind", loaded.AlarmKind, 4);
                ExpectInt("0xBC: the game clock at the blow", (int)loaded.AlarmTime, 90000 - 0x80);
                ExpectInt("0xC0: the tile x", loaded.AlarmTileX, 12);
                ExpectInt("0xC1: the tile y", loaded.AlarmTileY, 50);

                // Loaded on a fresh critter clock: the same age, so fresh while under 0x180 more ticks.
                UWCritterAlarm restored = new UWCritterAlarm();

                restored.RestoreFrom(loaded, 0, 3);

                ExpectInt("restored: the victim", restored.Index, 37);
                ExpectInt("restored: the floor level from the caller", restored.FloorLevel, 3);
                ExpectBool("restored: fresh right after loading", restored.IsFresh(0), true);
                ExpectBool("restored: fresh up to the window's end", restored.IsFresh(0x17F), true);
                ExpectBool("restored: stale after it", restored.IsFresh(0x180), false);

                // A level change before saving: victim and kind cleared, time and tile left.
                loaded.GameClock = 95000;
                new UWCritterAlarm().WriteInto(loaded, 0);
                System.IO.File.WriteAllBytes(playerFile, loaded.ToBytes());
                loaded = UWPlayerRecordUw1.Load(folder);

                ExpectInt("level change: no victim", loaded.AlarmIndex, 0);
                ExpectInt("level change: kind 0xFF", loaded.AlarmKind, UWCritterAlarm.NoKind);
                ExpectInt("level change: the stale time stays", (int)loaded.AlarmTime, 90000 - 0x80);

                restored.RestoreFrom(loaded, 0, 3);
                ExpectBool("level change: nothing restored", restored.IsFresh(0), false);
            }
            finally
            {
                try
                {
                    System.IO.Directory.Delete(folder, true);
                }
                catch (System.IO.IOException)
                {
                }
            }
        }

        /// <summary>A creature with stats, not a loner, below whose post an open tile with no
        /// other creature lies, and an open tile next to the post to push it to.</summary>
        private bool FindMovableCreature(UWTileQueries queries, out UWNpc npc, out UWTilePos away,
            out UWObjectClassProperties.Critter stats)
        {
            npc = null;
            away = default;
            stats = default;

            foreach (UWTile tile in queries.Level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    UWNpc candidate = obj as UWNpc;

                    if (candidate == null || candidate.IsTemporary
                        || !queries.Data.GameData.ObjectClassProperties.TryGetCritter(candidate.ID, out UWObjectClassProperties.Critter candidateStats)
                        || candidateStats.Vitality < 4)
                        continue;

                    UWTile home = queries.GetTile(candidate.HomeX, candidate.HomeY);

                    if (candidate.AttitudeLocked || home == null || home.TileType != UWTile.TileTypeEnum.open
                        || candidate.RecordTileX != candidate.HomeX || candidate.RecordTileY != candidate.HomeY)
                        continue;

                    bool alone = true;

                    foreach (UWObject other in home.ObjectsInTile)
                        alone &= other == candidate || !(other is UWNpc);

                    UWTile next = queries.GetTile(candidate.HomeX + 1, candidate.HomeY);

                    if (!alone || next == null || next.TileType != UWTile.TileTypeEnum.open)
                        continue;

                    npc = candidate;
                    away = new UWTilePos(candidate.HomeX + 1, candidate.HomeY);
                    stats = candidateStats;

                    return true;
                }
            }

            return false;
        }

        private static UWNpc FindOtherCreature(UWTileQueries queries, UWNpc not)
        {
            foreach (UWTile tile in queries.Level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj is UWNpc npc && npc != not)
                        return npc;
                }
            }

            return null;
        }
    }
}
