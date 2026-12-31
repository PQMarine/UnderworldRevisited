#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S DEATH (player_is_dead, uw2 game/SKILLS.C:802): a ninth of the experience goes, and outside
    /// Britannia (above the eighth level) the player wakes by the blackrock gem on level 5 (do_gem, :667), near
    /// 28/40; in Britannia it is the end (real_death). The numbers at the gem are do_resurrect's, UWDeathRules'.
    ///
    /// Killed on level 1 by one of the castle's people (UWSpecialDeathsUw2.IsCastlePerson, not a loner), the player wakes
    /// in jail instead (put_player_in_jail, event/WORLDEV.C:2283); a fight in the pits lost, the pit fighters stand down
    /// before the death goes on. Who killed him is the player object's last_hit, which damage_critter writes
    /// (critter/AI.C:1493) and arriving on level 1 clears (do_level_hacks). Waking from the Ethereal Void (punt_void)
    /// comes with the Void, which ours does not send the player into yet.
    /// </summary>
    public sealed class UWDeathRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.DeathRulesUw2).</summary>
        public UWDeathRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public enum OutcomeEnum
        {
            Gem,

            Final,

            Jail
        }

        /// <summary>The last level of Britannia, the first world.</summary>
        public const int LastBritanniaLevel = 8;

        /// <summary>The blackrock gem's level and the place do_gem moves the player from.</summary>
        public const int GemLevel = 5;

        public const int GemTileX = 0x1C;

        public const int GemTileY = 0x28;

        /// <summary>move_along(rand(), 8): how far from that place.</summary>
        public const int GemDistance = 8;

        /// <summary>"You regain awareness in the cavern containing the pulsating blackrock gem."</summary>
        public const int RegainString = 0x169;

        private const int ExperienceLossDivisor = 9;

        /// <summary>ITEM_BLOOD_STAIN_DF, left where the player wakes.</summary>
        public const int WakingStain = 0xDF;

        public static OutcomeEnum Decide(int level)
        {
            return level > LastBritanniaLevel ? OutcomeEnum.Gem : OutcomeEnum.Final;
        }

        /// <summary>player_is_dead's order: jail first (level 1, the last one to hit a castle person not a loner), then the
        /// gem or the end.</summary>
        public OutcomeEnum Decide(int level, UWNpc? killer)
        {
            return JailsKiller(level, killer) ? OutcomeEnum.Jail : Decide(level);
        }

        // ------------------------------------------------- Jail (G6 part 3)

        /// <summary>The cell: level 1, 0x2A/0x26 (and 0x2B beside it, do_teleport's test).</summary>
        public const int JailLevel = 1;

        public const int JailTileX = 0x2A;

        public const int JailTileY = 0x26;

        public const int JailCellLastX = 0x2B;

        /// <summary>The castle guards' race (0x1C), calmed: attitude 2, goal 1 with target 0.</summary>
        public const int GuardRace = 0x1C;

        public const int CalmAttitude = 2;

        public const int GoHomeGoal = 1;

        /// <summary>Quest 112: in jail; 124: escaped.</summary>
        public const int JailedQuest = 112;

        public const int EscapedQuest = 124;

        /// <summary>Lord British (0x8E) taken outside the cell: to 0x2A/0x22, home 0x28/0x27, goal 1.</summary>
        public const int BritishWhoAmI = 0x8E;

        public const int BritishTileX = 0x2A;

        public const int BritishTileY = 0x22;

        public const int BritishHomeX = 0x28;

        public const int BritishHomeY = 0x27;

        /// <summary>The cell's trigger (fire_trigger_at(0x27, 0x25)).</summary>
        public const int JailTriggerX = 0x27;

        public const int JailTriggerY = 0x25;

        /// <summary>Whether this killer sends the player to jail: on level 1, one of the castle's people, no loner.</summary>
        public bool JailsKiller(int level, UWNpc? killer)
        {
            return level == JailLevel && killer != null && UWSpecialDeathsUw2.IsCastlePerson(killer.WhoAmI)
                && !killer.AttitudeLocked;
        }

        /// <summary>The time put_player_in_jail passes, in seconds: (40 - the clock's minute modulo 20) minutes less 60 to
        /// 149 seconds (roll is rand()).</summary>
        public static int JailSeconds(int gameClock, int roll)
        {
            int hour = (int)((uint)gameClock / 0x3C00 % 0x14);

            return ((0x28 - hour) * 0x3C) - ((roll % 0x5A) + 0x3C);
        }

        /// <summary>The jail's world part: the guards' race calmed (attitude 2, then goal 1 with target 0, loners passed by)
        /// and quest 112 set. Lord British, the trigger and the time are the caller's.</summary>
        public void CalmTheGuards(UWLevel? level, UWObjectClassProperties? properties, UWPlayerRecordUw2 file)
        {
            List<UWNpc> guards = _session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByRace | (GuardRace << 8), properties);

            foreach (UWNpc guard in guards)
                _session.ScheduleRulesUw2.GronkAttitude(guard, CalmAttitude);

            foreach (UWNpc guard in guards)
                _session.ScheduleRulesUw2.GronkChangeGoal(guard, GoHomeGoal, 0);

            file.SetQuest(JailedQuest, 1);
        }

        /// <summary>Lord British, null without him.</summary>
        public static UWNpc? FindBritish(UWLevel? level)
        {
            return UWTrapRules.FindActiveByWhoAmI(level, BritishWhoAmI);
        }

        /// <summary>Lord British outside the cell after the move: his home and goal 1.</summary>
        public void SendBritishHome(UWNpc british)
        {
            if (british == null)
                return;

            british.Quality = (ushort)((british.Quality & ~0x3F) | BritishHomeX);
            british.Owner = (ushort)((british.Owner & ~0x3F) | BritishHomeY);
            british.Goal = GoHomeGoal;
        }

        /// <summary>do_teleport's jail test: with quest 112 set, a teleport of the player anywhere but the cell (level 0 or
        /// 1, y 0x26, x 0x2A or 0x2B) is an escape - quest 112 cleared, 124 set. True when it was one.</summary>
        public bool CheckEscape(UWPlayerRecordUw2 file, int destLevel, int x, int y)
        {
            if (file.GetQuest(JailedQuest) == 0)
                return false;

            if ((destLevel == 0 || destLevel == JailLevel) && y == JailTileY && x >= JailTileX && x <= JailCellLastX)
                return false;

            file.SetQuest(JailedQuest, 0);
            file.SetQuest(EscapedQuest, 1);

            return true;
        }

        // ------------------------------------------------- The pits lost (G6 part 3)

        /// <summary>player_is_dead in the pits: every pit fighter stands down - attitude 1, no last hit, goal 1 - before
        /// UWPlayerRecordUw2.ClearPits empties the list. Returns how many were found in the level.</summary>
        public int PitFightersStandDown(UWLevel? level, UWPlayerRecordUw2? file)
        {
            if (level == null || file == null || !file.IsInPits)
                return 0;

            int found = 0;

            for (int at = 0; at < UWPlayerRecordUw2.PitFighterCount; at++)
            {
                int index = file.PitFighter(at);

                if (index <= 0 || index >= level.Masterlist.Count || !(level.Masterlist[index] is UWNpc fighter))
                    continue;

                fighter.Attitude = 1;
                fighter.Attacker = 0;
                fighter.Goal = GoHomeGoal;
                found++;
            }

            return found;
        }

        public static int ExperienceLoss(int experience)
        {
            return experience / ExperienceLossDivisor;
        }

        /// <summary>
        /// put_player_in_jail (event/WORLDEV.C:2283): the hit points set to the strength, a ninth of the experience gone, up
        /// to forty minutes passed (the schedules catch up), the guards calmed (attitude 2, goal 1) and quest 112, the
        /// level's creatures moved on as by a night, Lord British outside the cell, the cell's trigger, punt_fightmode (the
        /// drawn weapon put away), the door hack at the cell (no door there in the shipped level) and last the move with its
        /// fade. The theme and the classic panel's bag are the scene's.
        /// </summary>
        public void PutInJail(UWPlayerVitals? vitals, int level)
        {
            UWPlayerRecordUw2? file = _session.PlayerState.Record.FileUw2;
            UWSessionWorld worldState = _session.World;
            IUWWorld? world = worldState.LevelWorld;

            UWLog.Info("[Session] Killed by the castle's people: the player wakes in jail.");

            if (vitals == null)
                throw new ArgumentNullException(nameof(vitals));

            vitals.ApplyConversationValues(vitals.Needs.Hunger, vitals.Skills.Strength, vitals.CurrentMana, vitals.Poison);
            vitals.Skills.ChangeExperience(-ExperienceLoss(vitals.Skills.Experience), level);

            if (file == null)
                throw new InvalidOperationException("The jail is the second game's: its record is missing.");

            file.PassTime(JailSeconds(file.GameClock, _session.Random.Next(UWOriginalRandom.Range)));
            _session.SchedulesUw2.RunAll();

            // No cursor drop: put_player_in_jail keeps what the pointer holds (no punt_mouse_obj).
            UWLevel? currentLevel = worldState.CurrentLevel;
            UWObjectClassProperties? properties = worldState.Data != null ? worldState.Data.GameData.ObjectClassProperties : null;

            CalmTheGuards(currentLevel, properties, file);

            if (world != null)
                world.Creatures.LetTimePass();

            UWNpc? british = FindBritish(currentLevel);

            if (british != null && world != null)
            {
                bool flier = properties != null && properties.TryGetCritter(british.ID, out UWObjectClassProperties.Critter row) && row.IsFlier;

                _session.ConversationRulesUw2.TeleportCritter(world, british, BritishTileX, BritishTileY, flier);
                SendBritishHome(british);
            }

            IUWScheduleHost? host = _session.SchedulesUw2.Host();

            if (host != null && host.Traps != null)
                _session.TrapRulesUw2.FireTriggerAt(JailTriggerX, JailTriggerY, host.Traps);

            _session.Command.PuntFight();

            // gruesome_door_hack(0x2A, 0x26): the cell's square holds no door in the game's data, a mod's would open.
            if (_session.LevelHacksUw2.GruesomeDoorHack(world != null ? world.Doors : null, JailTileX, JailTileY))
                UWLog.Info("[Session] A door on the cell's square: it opens.");

            // The move last, with its fade: do_teleport to the cell, then new_player_pos with NewPlyFade 3 after the
            // guards, the trigger and punt_fightmode (WORLDEV.C:2296-2314).
            if (world != null)
                world.Travel(UWTravelTarget.Faded(JailLevel, JailTileX, JailTileY));
        }

        // move_along is UWAreaSpellRules.MoveAlong for both games: the table's sine and cosine as the original's.
    }
}
