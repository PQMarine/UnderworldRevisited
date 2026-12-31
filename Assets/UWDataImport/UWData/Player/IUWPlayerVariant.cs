#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What happens to an experience gain at the player's present total (IUWPlayerVariant).</summary>
    public enum UWExperienceGateEnum
    {
        /// <summary>The gain is ignored, skill points and levels too.</summary>
        Ignore,

        /// <summary>The gain counts and gives skill points, but no more levels.</summary>
        CountWithoutLevels,

        /// <summary>The gain counts in full.</summary>
        Count
    }

    /// <summary>
    /// THE STEPS OF THE PLAYER'S RULES WHERE THE GAMES PART, after Underworld Exhumed's list of differences
    /// ("Skills, experience and the player record"). The numbers that differ (a skill point every 3000
    /// or 1500, the food's healing, the interrupted sleep, the new character's fatigue and clock, the
    /// light's last quality) are rule set entries; death, which the second game replaces as a whole
    /// (jail, the pits, the blackrock gem), is each game's own system.
    /// </summary>
    public interface IUWPlayerVariant
    {
        /// <summary>The PLAYER.DAT of a character just made, as the game's creation begins one.</summary>
        UWPlayerFile NewCharacter(UWNewCharacter character);

        /// <summary>An empty PLAYER.DAT of the game, for a player without a character.</summary>
        UWPlayerFile BlankRecord();

        /// <summary>What a newly mapped tile counts for, before the tenth (process_grid: the dungeon level in UW1,
        /// the world in UW2, GRIDDB.C:256).</summary>
        int ExplorationWeight(int dungeonLevel);
        // THE PLAYER'S RECORD AND LEVELS AS THE SHARED TICK AND MOVEMENT ASK THEM (UWGameSession's tick and UWSessionMovement).
        /// <summary>Whether the player is paralysed: no input, no easy step (UW2 the record's paralysis; UW1 never).</summary>
        bool IsParalysed(UWPlayerStore record);

        /// <summary>Time a piece of the player's work takes (the repair): UW1 adds the minutes to the game clock, UW2's
        /// pass_time with the schedules catching up.</summary>
        void PassMinutes(UWGameSession session, int minutes);

        /// <summary>player_get_exp's gate, asked with the present total and the gain as it counts (after
        /// ExperienceGain). UW1: above the award cap a gain is ignored entirely, tested on the total BEFORE it
        /// (SKILLCHK.C:85). UW2: a gain past 0x7FFF0 is refused, and no level is counted once the total AFTER the
        /// gain is above the cap (SKILLCHK.C:88-91) - so level 16, at the cap itself, comes only to a total of
        /// exactly 96000.</summary>
        UWExperienceGateEnum ExperienceGate(UWRulesExperience rules, int experience, int gain);

        /// <summary>The gain that counts (UW1: halved, plus one, on a dungeon level too shallow for
        /// the character - twice the level plus 2 below its level, SKILLCHK.C:88; UW2: every gain halved
        /// first, rounding at random, and the shallow test by the world number, SKILLCHK.C:70-79).</summary>
        int ExperienceGain(IUWRandom random, int gain, int dungeonLevel, int characterLevel);

        /// <summary>Whether a chosen sleep is allowed on this level (UW1: not in the Void, SKILLS.C:525;
        /// UW2: everywhere, the Void wakes the player instead, SKILLS.C:436).</summary>
        bool MaySleepAt(UWRules rules, int dungeonLevel);

        /// <summary>Refused as if enemies stood near (UW2: in the pits, SKILLS.C:441; UW1: never).</summary>
        bool IsHeldAwake(UWSessionPlayer player);

        /// <summary>The line of lying down, in our numbering: how 0 on the ground, 1 a bedroll, 2 a bed (UW1: "You
        /// make camp." for all; UW2 has a line each for the last two, SKILLS.C:449).</summary>
        int CampLine(int how);

        /// <summary>Passing out here kills (UW2: in the pits, SKILLS.C:486; UW1: never).</summary>
        bool PassingOutKills(UWSessionPlayer player);

        /// <summary>A chosen sleep wakes the player instead of a night (UW2: in the Void's world while in the Void, punt_void,
        /// SKILLS.C:436; UW1: never). UWSleepRules.Night's rows from here to DreamShown ask the variant.</summary>
        bool SleepWakesFromVoid(UWPlayerRecordUw2? file, int dungeonLevel);

        /// <summary>The night crashes Killorn Keep (UW2: while it falls, SKILLS.C:467-489; UW1: never).</summary>
        bool KeepCrashesInSleep(UWPlayerRecordUw2? file);

        /// <summary>The night's dream is the Void (UW2: sleepbits set by the dream plant; UW1: never).</summary>
        bool DreamIsVoid(UWPlayerRecordUw2? file);

        /// <summary>The night's dream after it, -1 for none (UW2: UWStoryRulesUw2.PickDream; UW1: none here, its dreams of
        /// Garamon are Sleep's).</summary>
        int PickDream(UWPlayerRecordUw2 file, int comfort, System.Func<int, int> roll);

        /// <summary>The dream's cutscene.</summary>
        int DreamCutscene(int dream);

        /// <summary>The dream's bit flipped once it is shown.</summary>
        void DreamShown(UWPlayerRecordUw2 file, int dream);

        /// <summary>The target the Search skill rolls against to find a trap on an object (UW1: 8,
        /// SKILLS.C:898; UW2: 10 plus twice the world number, SKILLS.C:885).</summary>
        int TrapDetectTarget(UWSessionPlayer player);

        /// <summary>The target the Traps skill rolls against to disarm one (UW1: 8, SKILLS.C:928;
        /// UW2: 8 plus the world number, SKILLS.C:923).</summary>
        int TrapDisarmTarget(UWSessionPlayer player);

        /// <summary>Whether restore_mana gives anything here - every mana gain but the plain regeneration of
        /// worn things goes through it: the mana spell, the minute's regeneration, a night, a mushroom (UW1:
        /// always; UW2: not in the Scintillus Academy, world 5, but on its first level and on its eighth from
        /// x 25 on, SPELLS.C:160). dungeonLevel 1-based, tileX -1 unknown.</summary>
        bool MayRestoreMana(int dungeonLevel, int tileX);

        /// <summary>Whether the fight command is refused besides while swimming (deal_with_icons, pick_fightmode: UW1 asks
        /// motion_state bit 0 alone, uw1 ui/INTERACT.C:771; UW2 also paralysed or asleep in the Void, uw2 ui/INTERACT.C).</summary>
        bool RefusesFight(UWSessionPlayer player);
    }

    /// <summary>
    /// The player's facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWPlayerVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWPlayerFacts
    {
        public UWPlayerFacts(int levelUpString, int tickSeconds, bool hasOrbLair, bool hasVoidDrain, bool hasGaramonDreams, bool wakingWalkingThemes, bool nightSetsDayClock, float passOutBlackSeconds, int longCycleTicks, bool swimLowersReach, bool nightRefusesSleep)
        {
            LevelUpString = levelUpString;
            TickSeconds = tickSeconds;
            HasOrbLair = hasOrbLair;
            HasVoidDrain = hasVoidDrain;
            HasGaramonDreams = hasGaramonDreams;
            WakingWalkingThemes = wakingWalkingThemes;
            NightSetsDayClock = nightSetsDayClock;
            PassOutBlackSeconds = passOutBlackSeconds;
            LongCycleTicks = longCycleTicks;
            SwimLowersReach = swimLowersReach;
            NightRefusesSleep = nightRefusesSleep;
        }

        /// <summary>The string of block 1 a new level's line begins with (advance: game_sprint 0x93 in UW1, 0xA1 in
        /// UW2, one more in our block).</summary>
        public int LevelUpString { get; }

        /// <summary>THE PLAYER TICK'S LENGTH in real seconds (duration_check's counter, one a second of game_clock >> 8):
        /// UW1 sets DurCount to 0 once it passes 0x14, so a tick every 21 seconds (uw1 ui/INTERACT.C:251-253); UW2
        /// takes 0x14 off it, so every 20 (uw2 ui/INTERACT.C:116-118).</summary>
        public int TickSeconds { get; }

        /// <summary>The maximum mana goes aside on one level (UW1's Tybal, player_compute; UW2 has no such case).</summary>
        public bool HasOrbLair { get; }

        /// <summary>Whether the Void level drains the player's hit points on its ticks (UWGameSession.StepVoid; UW1's level 9,
        /// UWVoidRules; UW2 none).</summary>
        public bool HasVoidDrain { get; }

        /// <summary>The first game's dreams of Garamon by its quest flag; the second game's are its own, by the castle's
        /// clock, and come with its cutscenes (SKILLS.C:334).</summary>
        public bool HasGaramonDreams { get; }

        /// <summary>The walking themes on waking (UW2: player_sleep's two, SKILLS.C:452, :487, :555; UW1: one theme for the
        /// night, "Maps &amp; Legends", inside Sleep).</summary>
        public bool WakingWalkingThemes { get; }

        /// <summary>The night sets the day clock and runs the schedules (UW2: pass_time; UW1: no).</summary>
        public bool NightSetsDayClock { get; }

        /// <summary>Passing out's black after the night, in seconds of black between its fades (UW1: a hard black two fades
        /// long; UW2: only the fades, 0).</summary>
        public float PassOutBlackSeconds { get; }

        /// <summary>duration_check's long cycle, hunger and healing, in player ticks (UW1: 24, PLAYTIME.C:128;
        /// UW2: 30, PLAYTIME.C:137).</summary>
        public int LongCycleTicks { get; }

        /// <summary>Whether swimming lowers the reach to pick and use (the second game's InPickRange swimming term,
        /// UWReachRules.SwimLowering; UWPlayerReach.SwimLoweringOf).</summary>
        public bool SwimLowersReach { get; }

        /// <summary>Sleep is refused while the night's black runs (the second game).</summary>
        public bool NightRefusesSleep { get; }
    }
}
