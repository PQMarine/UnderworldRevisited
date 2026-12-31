#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S PLAYER STEPS: the experience change, the sleep and the trap disarming
    /// of the first game.
    /// </summary>
    public sealed class UWPlayerVariantUw1 : IUWPlayerVariant
    {
        /// <summary>The trap checks' target, finding and disarming alike (reference:
        /// trapdisarming.DetectTrapTrigger and DoTrapSkillCheck).</summary>
        public const int TrapCheckDifficulty = 8;

        /// <summary>"You have attained experience level " (block 1, our numbering).</summary>
        public const int LevelUpMessage = 148;

        public UWPlayerFile NewCharacter(UWNewCharacter character) => UWPlayerRecordUw1.NewCharacter(character);

        public UWPlayerFile BlankRecord() => UWPlayerRecordUw1.Blank();

        public int ExplorationWeight(int dungeonLevel) => dungeonLevel;

        public bool IsParalysed(UWPlayerStore record) => false;

        public void PassMinutes(UWGameSession session, int minutes)
        {
            session.PlayerState.Vitals?.AdvanceClockMinutes(minutes);
        }

        /// <summary>Only a loss still works above the cap (the original tests the amount first and
        /// subtracts before this comparison); a gain then counts in full.</summary>
        public UWExperienceGateEnum ExperienceGate(UWRulesExperience rules, int experience, int gain)
        {
            return experience > rules.AwardCap ? UWExperienceGateEnum.Ignore : UWExperienceGateEnum.Count;
        }

        /// <summary>On a dungeon level too shallow for one's own level there is less.</summary>
        public int ExperienceGain(IUWRandom random, int gain, int dungeonLevel, int characterLevel)
        {
            if ((dungeonLevel << 1) + 2 < characterLevel)
                return 1 + (gain / 2);

            return gain;
        }

        /// <summary>Not in the Void (label D44 of the sleep: refused like water or lava).</summary>
        public bool MaySleepAt(UWRules rules, int dungeonLevel)
        {
            return dungeonLevel != UWLevelIds.Number(rules.Levels.Void);
        }

        public bool IsHeldAwake(UWSessionPlayer player) => false;

        public int CampLine(int how)
        {
            return UWSleepRules.MakeCampMessage;
        }

        public bool PassingOutKills(UWSessionPlayer player) => false;

        public bool SleepWakesFromVoid(UWPlayerRecordUw2? file, int dungeonLevel) => false;

        public bool KeepCrashesInSleep(UWPlayerRecordUw2? file) => false;

        public bool DreamIsVoid(UWPlayerRecordUw2? file) => false;

        public int PickDream(UWPlayerRecordUw2 file, int comfort, System.Func<int, int> roll) => -1;

        public int DreamCutscene(int dream) => -1;

        /// <summary>The first game's dreams are Sleep's (its quest flag), none comes through here.</summary>
        public void DreamShown(UWPlayerRecordUw2 file, int dream)
        {
        }

        public int TrapDetectTarget(UWSessionPlayer player)
        {
            return TrapCheckDifficulty;
        }

        public int TrapDisarmTarget(UWSessionPlayer player)
        {
            return TrapCheckDifficulty;
        }

        public bool MayRestoreMana(int dungeonLevel, int tileX)
        {
            return true;
        }
        public bool RefusesFight(UWSessionPlayer player) => false;

        /// <summary>This game's UWPlayerFacts.</summary>
        public static readonly UWPlayerFacts Facts = new UWPlayerFacts(
            levelUpString: LevelUpMessage,
            tickSeconds: UWPlayerTick.Seconds,
            hasOrbLair: true,
            hasVoidDrain: true,
            hasGaramonDreams: true,
            wakingWalkingThemes: false,
            nightSetsDayClock: false,
            passOutBlackSeconds: 2f * UWSleepRules.FadeSeconds,
            longCycleTicks: UWPlayerTick.FiveMinuteTicks,
            swimLowersReach: false,
            nightRefusesSleep: false);
    }
}
