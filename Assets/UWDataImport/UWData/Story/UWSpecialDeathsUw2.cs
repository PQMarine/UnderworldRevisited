#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PLOT DEATHS, from Underworld Exhumed's uw2 event/WORLDEV.C:
    /// death_check (:703), stop_and_talk (:913), call_out_the_guards (:931) and genocide (:1686).
    ///
    /// death_check runs twice, as the first game's SpecialDeathCases does (UWSpecialDeaths): with mode 0 before a creature
    /// with a whoami starts to die (go_into_dying_sequence, critter/AI.C:1419), where false keeps it alive, and with mode 1
    /// for every creature at the end of its dying sequence (critter_ai, AI.C:1109), right before its body goes. instant_kill
    /// (a schedule's kill, genocide) asks both and ignores the answer.
    ///
    /// WHAT IT DOES, in the original's order: mode 1 on a creature of race 0xB turns every other of the race hostile; a
    /// bloodworm killed on level 4 counts in quest byte 7 (up to 200); the castle's people (whoami 0x81 to 0x8F, Syria 0xA8,
    /// the guard 0x95, loners not) cannot die - they keep a third of their table's hit points less one and the guards are
    /// called out to their home, except Lady Tory once the castle plot reached 8; then the named ones by whoami (see the
    /// constants); at the end the pit record's best goes into X clock 14.
    ///
    /// THE PITS: a listed pit fighter's death leaves the fight (remove_opponent) and counts in the
    /// pit record (UWArenaRulesUw2 for the rest of the arena). NOT HERE: the original's TimeStop = 0 and FixPlayerEquips in
    /// stop_and_talk have no counterpart wired for the second game.
    ///
    /// A TALK: the original's TalkTo is modal, ours opens the conversation and returns. What the original does after
    /// TalkTo comes back is handed out as an action for the end of the conversation (Patterson's castle clock, Mors Gotha's
    /// quest), and a talk in mode 1 holds the body until then (UWCreatureActor).
    /// </summary>
    public sealed class UWSpecialDeathsUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SpecialDeathsUw2).</summary>
        public UWSpecialDeathsUw2(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- Who (the names from WORLDEV.C's notes)

        public const int MystellWhoAmI = 0x2C;

        public const int AltaraWhoAmI = 0x2D;

        public const int MokpoWhoAmI = 0x48;

        public const int BliySkupWhoAmI = 0x98;

        /// <summary>The guard that turns into a hordling the first time he would die.</summary>
        public const int HordlingGuardWhoAmI = 0x4B;

        public const int FreemisWhoAmI = 0x0B;

        public const int ZariaWhoAmI = 0x62;

        public const int DorstagWhoAmI = 0x63;

        public const int BlogWhoAmI = 0x65;

        public const int BishopWhoAmI = 6;

        public const int RelkWhoAmI = 0x31;

        public const int UmbriaWhoAmI = 0x1F;

        public const int LothWhoAmI = 0x20;

        public const int GothaWhoAmI = 0x2F;

        public const int ListenerWhoAmI = 0x91;

        public const int KrilnerWhoAmI = 0x64;

        public const int FissifWhoAmI = 0x80;

        public const int PattersonWhoAmI = UWScheduleRulesUw2.PattersonWhoAmI;

        public const int NelsonWhoAmI = UWScheduleRulesUw2.NelsonWhoAmI;

        public const int ToryWhoAmI = UWScheduleRulesUw2.ToryWhoAmI;

        /// <summary>The two brain creatures of level 18 that keep Killorn Keep aloft: the second's death sets quest 50 and shakes
        /// the screen.</summary>
        public const int CountedWhoAmI = 0x3A;

        /// <summary>
        /// The deviation's default (UWRulesDeviations.KeepFallsWithLastBrain). The original counts the two deaths in quest byte
        /// 134, where the goblin guards keep the number of the Prison Tower's password (1 to 9, conversations 1, 3, 5, 9, 15 and
        /// 19): with a password given out, the first death makes two and the keep falls. Ours looks for another one on the
        /// level instead. While one lives the byte is only raised from 0 to 1, as the original does, so the original still counts
        /// the second death of a save of ours.
        /// </summary>
        public const bool KeepFallsWithLastBrainApplied = true;

        /// <summary>case 3: dies without the pit record's check.</summary>
        public const int PlainWhoAmI = 3;

        /// <summary>The castle guard that cannot die beside the castle's people.</summary>
        public const int CastleGuardWhoAmI = 0x95;

        // ------------------------------------------------- What (uw2 include/items.h, player.h)

        public const int HostileRace = 0xB;

        public const int LichRace = 0x17;

        public const int BloodwormId = 0x4E;

        public const int HordlingId = 0x5E;

        public const int JewelledDaggerId = 0x0A;

        public const int BrokenDaggerId = 0xC7;

        public const int WormLevel = 4;

        public const int WormCountLimit = 0xC8;

        /// <summary>The quest numbers of quest_bytes[n]: 128 + n (QB_PIT_RECORD 1, QB_WORMS_KILLED 7, the counter 6).</summary>
        public const int PitRecordQuest = 0x80 + 1;

        public const int WormsKilledQuest = 0x80 + 7;

        public const int CountedQuest = 0x80 + 6;

        /// <summary>XC_PIT_KILLS: the best pit record.</summary>
        public const int PitKillsClock = 14;

        public const int HordlingHitPoints = 0x5C;

        public const int AttackGoal = 5;

        public const int GoHomeGoal = 1;

        /// <summary>The guards' post: the scheduled triggers in this square (Obj_FindInMapSquare(MAJOR_TRAP, 2, 0xC, ...)).</summary>
        public const int GuardPostX = 0xF;

        public const int GuardPostY = 0x1D;

        /// <summary>Where Nelson calls them to, and the square his home must lie in (castle plot 0xB on).</summary>
        public const int NelsonCallX = 0x12;

        public const int NelsonCallY = 0x28;

        /// <summary>Killorn Keep's world (Mors Gotha talks there instead of dying).</summary>
        public const int KillornWorld = 2;

        /// <summary>
        /// death_check(obj, mode) for the creature behind creature. True lets the death go on (mode 1's answer is not
        /// asked by anyone). afterTalk is non-null when a conversation was opened: run it once the conversation is over
        /// (what follows TalkTo in the original). Without a host or a record nothing happens and the death goes on.
        /// </summary>
        public bool Check(UWCreatureRef creature, int mode, IUWScheduleHost? host, out Action? afterTalk)
        {
            afterTalk = null;

            UWNpc npc = creature.Npc;
            UWPlayerRecordUw2? file = host != null ? host.Record : null;

            if (host == null || npc == null || file == null || host.World == null)
                return true;

            bool modeSet = mode != 0;
            IUWWorld world = host.World;
            int whoAmI = npc.WhoAmI;
            UWLevel? level = world.Level;

            if (modeSet && UWScheduleRulesUw2.RaceOf(npc, host.Properties) == HostileRace)
            {
                foreach (UWNpc kin in _session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByRace | (HostileRace << 8), host.Properties))
                    _session.ScheduleRulesUw2.GronkAttitude(kin, 0);
            }

            if (modeSet && npc.ID == BloodwormId && host.LevelNumber == WormLevel
                && file.GetQuest(WormsKilledQuest) < WormCountLimit)
                file.AddQuestByte(WormsKilledQuest, 1);

            // A pit fighter's death (G6 part 4): remove_opponent, and one that was listed counts in the pit record; quest 24
            // unless it was Krilner.
            bool pit = modeSet && file.IsInPits && file.RemovePitOpponent(creature.Index);

            if (pit)
            {
                file.AddQuestByte(PitRecordQuest, 1);

                if (whoAmI != KrilnerWhoAmI)
                    file.SetQuest(24, 1);
            }

            if (!modeSet && IsCastlePerson(whoAmI) && !npc.AttitudeLocked)
            {
                if (whoAmI == ToryWhoAmI && file.XClock(UWScheduleRulesUw2.CastleClock) >= 8)
                    return true;

                npc.HitPoints = (AverageHits(npc, host.Properties) / 3 - 1) & 0xFF;
                CallOutTheGuards(npc.HomeX, npc.HomeY, host);

                return false;
            }

            switch (whoAmI)
            {
                case AltaraWhoAmI:
                    file.SetQuest(69, mode);
                    break;

                case MokpoWhoAmI:
                    if (modeSet)
                    {
                        file.SetQuest(53, 1);
                        file.StepChangedClock();
                    }
                    break;

                case MystellWhoAmI:
                    if (modeSet)
                    {
                        file.SetQuest(66, 1);
                        file.StepChangedClock();
                    }
                    break;

                case BliySkupWhoAmI:
                    if (modeSet)
                    {
                        FireTriggerAt(0x3A, 0x12, host);
                        FireTriggerAt(0x3C, 0x12, host);
                        file.SetQuest(122, 1);
                    }
                    break;

                case HordlingGuardWhoAmI:
                    if (!modeSet && npc.ID != HordlingId)
                    {
                        npc.ID = HordlingId;
                        npc.HitPoints = HordlingHitPoints;
                        SetGoal(npc, AttackGoal);
                        world.Objects.Redraw(npc);

                        return false;
                    }
                    break;

                case FreemisWhoAmI:
                    file.SetQuest(10, 1);
                    break;

                case ZariaWhoAmI:
                    file.SetQuest(25, 1);

                    if (pit)
                        file.AddQuestByte(PitRecordQuest, 3);
                    break;

                case DorstagWhoAmI:
                    if (modeSet)
                    {
                        file.SetQuest(121, 1);

                        if (file.GetQuest(23) == 0)
                            file.AddQuestByte(PitRecordQuest, 6);
                    }
                    break;

                case BlogWhoAmI:
                    if (modeSet)
                    {
                        file.SetQuest(65, 1);
                        file.StepChangedClock();

                        if (file.GetQuest(22) != 0 && file.GetQuest(23) == 0)
                            file.SetQuest(22, 0);

                        if (file.GetQuest(23) != 0)
                            file.AddQuestByte(PitRecordQuest, 6);
                    }
                    break;

                case BishopWhoAmI:
                    if (modeSet)
                        file.SetQuest(4, 1);
                    break;

                case RelkWhoAmI:
                    if (modeSet)
                        file.SetQuest(123, 1);
                    break;

                case UmbriaWhoAmI:
                    if (modeSet)
                    {
                        // set_numbered_variable(0xF3, 2, 1) and player_did_bad(0x15): a crime against the golems' race.
                        file.SetNumbered(0xF3, 1);

                        if (host.Traps != null)
                            _session.TheftRules.PlayerSeen(host.Traps.World, 0x15, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward);
                    }
                    break;

                case LothWhoAmI:
                    if (modeSet)
                    {
                        Genocide(LichRace, host);
                        file.SetQuest(7, 1);
                        FireTriggerAt(1, 2, host);
                    }
                    break;

                case GothaWhoAmI:
                    if (!modeSet)
                    {
                        if ((host.LevelNumber - 1) / UWScheduleRulesUw2.LevelsPerWorld == KillornWorld)
                        {
                            if (file.GetQuest(54) == 0)
                                afterTalk = StopAndTalk(creature, host, null);
                            else
                                world.Objects.Remove(npc);
                        }
                        else
                        {
                            afterTalk = StopAndTalk(creature, host, () =>
                            {
                                file.SetQuest(64, 1);
                                file.StepChangedClock();
                            });

                            return true;
                        }

                        return false;
                    }
                    break;

                case ListenerWhoAmI:
                    if (!modeSet)
                    {
                        Action? daggerStrike = _session.Quirks.AltarasDaggerStrike;

                        if (daggerStrike == null)
                        {
                            npc.HitPoints = 1;
                            SetGoal(npc, AttackGoal);

                            return false;
                        }

                        daggerStrike();
                        file.SetXClock(UWScheduleRulesUw2.CastleClock, file.XClock(UWScheduleRulesUw2.CastleClock) + 1);
                        file.SetQuest(11, 1);
                    }
                    break;

                case KrilnerWhoAmI:
                case FissifWhoAmI:
                    if (whoAmI == KrilnerWhoAmI)
                    {
                        if (pit)
                            file.AddQuestByte(PitRecordQuest, -1);

                        if (file.GetQuest(28) != 0)
                            return true;
                    }

                    if (whoAmI == FissifWhoAmI && file.GetQuest(119) != 0)
                        return true;

                    if (!modeSet)
                    {
                        // The terrain bits of byte 0x0A mark "has yielded once", as the first game's golem's do.
                        if (npc.TileState != 0)
                            return true;

                        npc.TileState = 1;

                        if (world.Player.Vitals != null)
                            world.Player.Vitals.Skills.ChangeExperience(0x32, host.LevelNumber);

                        afterTalk = StopAndTalk(creature, host, null);

                        return false;
                    }
                    break;

                case PattersonWhoAmI:
                    if (modeSet)
                    {
                        int old = file.XClock(UWScheduleRulesUw2.CastleClock);

                        afterTalk = StopAndTalk(creature, host, () =>
                        {
                            int newClock = file.XClock(UWPlayerRecordUw2.DjinnClock) >= 6 ? 0xE : 0xD;

                            file.SetXClock(UWScheduleRulesUw2.CastleClock, newClock < old ? old : newClock);
                        });
                    }
                    return true;

                case NelsonWhoAmI:
                    if (modeSet)
                    {
                        if (file.XClock(UWScheduleRulesUw2.CastleClock) >= 0xB && npc.HomeX >= 0x14 && npc.HomeY >= 0x25
                            && npc.HomeX <= 0x16 && npc.HomeY <= 0x27)
                            CallOutTheGuards(NelsonCallX, NelsonCallY, host);

                        return true;
                    }
                    break;

                case ToryWhoAmI:
                    return !(modeSet && file.XClock(UWScheduleRulesUw2.CastleClock) < 8);

                case CountedWhoAmI:
                    if (modeSet)
                    {
                        bool byBrains = _session.Rules.Deviations.KeepFallsWithLastBrain;
                        bool isLast = byBrains && !AnotherLives(level, npc, host);

                        if (!byBrains || file.GetQuest(CountedQuest) == 0)
                            file.AddQuestByte(CountedQuest, 1);

                        if (byBrains ? isLast : file.GetQuest(CountedQuest) >= 2)
                        {
                            file.SetQuest(50, 1);

                            // do_sfx(4, 0x2C): the screen shakes by 0x58.
                            if (world.Presentation != null)
                                world.Presentation.ShakeScreen(0x2C << 1);

                            file.SetQuest(CountedQuest, 0x18);
                        }
                    }
                    return true;

                case PlainWhoAmI:
                    return true;
            }

            int pitRecord = file.GetQuest(PitRecordQuest);

            if (pitRecord > file.XClock(PitKillsClock))
                file.SetXClock(PitKillsClock, pitRecord);

            return true;
        }

        /// <summary>The castle's people who cannot die (whoami 0x81 to 0x8F, Syria 0xA8, the guard 0x95).</summary>
        public static bool IsCastlePerson(int whoAmI)
        {
            return (whoAmI >= UWScheduleRulesUw2.FirstCastleWhoAmI && whoAmI <= UWScheduleRulesUw2.LastCastleWhoAmI)
                || whoAmI == UWScheduleRulesUw2.SyriaWhoAmI || whoAmI == CastleGuardWhoAmI;
        }

        /// <summary>
        /// stop_and_talk: no attacker, the player out of the fight, sequence 0 frame 0, attitude 2, goal 8, the talk, the
        /// no-heal bit cleared. Returns the action for the conversation's end: then, or an empty one, so the caller
        /// knows a talk was opened.
        /// </summary>
        public Action StopAndTalk(UWCreatureRef creature, IUWScheduleHost host, Action? then)
        {
            UWNpc npc = creature.Npc;
            IUWWorld world = host.World ?? throw new InvalidOperationException("A talk needs the level's world.");

            npc.Attacker = 0;

            world.Player.LeaveCombatMode();

            npc.Sequence = 0;
            npc.Frame = 0;
            npc.Attitude = 2;
            SetGoal(npc, 8);
            world.Creatures.TalkTo(creature);
            npc.NoLevelExitHealing = false;

            return then ?? (() => { });
        }

        /// <summary>
        /// call_out_the_guards(x, y): from the first scheduled trigger (trap minor class 2, in-class 0xC) on the guards' post
        /// square on through the rest of its list, each one's target's link - a creation trap's guard template - gets the
        /// home x/y, goal 1 (go home), the temporary bit and the powerful bit, and the trigger goes off (UseTrigger with
        /// mode -1, by nobody). The original's player_looking test here has an empty body; it is left out. Returns how
        /// many fired.
        /// </summary>
        public int CallOutTheGuards(int homeX, int homeY, IUWScheduleHost host)
        {
            UWLevel? level = host.World != null ? host.World.Level : null;
            UWTile? tile = level != null ? level.GetTile(GuardPostX, GuardPostY) : null;

            if (level == null || tile == null || host.Traps == null)
                return 0;

            List<UWObject> list = new List<UWObject>(tile.ObjectsInTile);
            int first = list.FindIndex(o => o != null && UWTrapRulesUw2.IsTrigger(o.ID)
                && (o.ID & 0xF) == UWScheduleRulesUw2.ScheduledTriggerInClass);
            int fired = 0;

            if (first < 0)
                return 0;

            for (int at = first; at < list.Count; at++)
            {
                UWObject trigger = list[at];

                if (trigger == null)
                    continue;

                UWObject? target = UWObjectMechanics.GetLinkedObject(trigger, level.Masterlist);

                if (target != null && UWObjectMechanics.GetLinkedObject(target, level.Masterlist) is UWNpc guard)
                {
                    guard.Quality = (ushort)((guard.Quality & ~0x3F) | (homeX & 0x3F));
                    guard.Owner = (ushort)((guard.Owner & ~0x3F) | (homeY & 0x3F));
                    SetGoal(guard, GoHomeGoal);
                    guard.IsTemporary = true;
                    guard.IsStrong = true;
                }

                // Only a trigger is used: the post's square holds nothing else in the shipped data.
                if (UWTrapRulesUw2.IsTrigger(trigger.ID))
                {
                    _session.TrapRulesUw2.UseTrigger(null, trigger, UWTrapRulesUw2.ChainMode, host.Traps);
                    fired++;
                }
            }

            return fired;
        }

        /// <summary>Whether another creature of this one's whoami is on the level.</summary>
        private bool AnotherLives(UWLevel? level, UWNpc npc, IUWScheduleHost host)
        {
            foreach (UWNpc other in _session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByWhoAmI | (npc.WhoAmI << 8), host.Properties))
            {
                if (other != npc)
                    return true;
            }

            return false;
        }

        /// <summary>genocide(race): every active creature of the race dies at once (instant_kill), loners too.</summary>
        public int Genocide(int race, IUWScheduleHost host)
        {
            IUWWorld? world = host.World;
            int killed = 0;

            if (world == null)
                return killed;

            foreach (UWNpc npc in _session.ScheduleRulesUw2.Select(world.Level, UWScheduleRulesUw2.AllCritters, host.Properties))
            {
                if (UWScheduleRulesUw2.RaceOf(npc, host.Properties) == race && world.Creatures.Kill(world.Creatures.IndexOf(npc)))
                    killed++;
            }

            return killed;
        }

        private void FireTriggerAt(int x, int y, IUWScheduleHost host)
        {
            if (host.Traps != null)
                _session.TrapRulesUw2.FireTriggerAt(x, y, host.Traps);
        }

        /// <summary>SET_GOAL: the goal alone (stop_and_talk, the hordling, the Listener).</summary>
        private static void SetGoal(UWNpc npc, int goal)
        {
            npc.Goal = goal & UWNpcRecordCodec.GoalMask;
        }

        /// <summary>Creature[].avghit, the table's average hit points (CRIT.DAT byte 4); 0 without a row.</summary>
        private static int AverageHits(UWNpc npc, UWObjectClassProperties? properties)
        {
            return properties != null && properties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter critter) ? critter.Vitality : 0;
        }
    }
}
