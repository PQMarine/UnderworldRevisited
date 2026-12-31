#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PLAYER STEPS (UW2 plan phase 4), from Underworld Exhumed's uw2 game/SKILLCHK.C, SKILLS.C and
    /// PLAYTIME.C. The trap targets depend on the world and wait for the objects' domain.
    /// </summary>
    public sealed class UWPlayerVariantUw2 : IUWPlayerVariant
    {
        /// <summary>player_get_exp's ceiling: a gain that would pass it is refused.</summary>
        public const int ExperienceCeiling = 0x7FFF0;

        private const int LevelsPerWorld = 8;

        /// <summary>duration_check's long cycle: every thirtieth step (the first game's every twenty-fourth).</summary>
        public const int CycleTicks = 30;

        /// <summary>"Congratulations! You've reached experience level " (block 1, our numbering).</summary>
        public const int LevelUpMessage = 162;

        /// <summary>duration_check every 20 seconds: DurCount -= 0x14 once it passes 0x14 (uw2 ui/INTERACT.C:116-118).</summary>
        public const int TickLength = 20;

        /// <summary>The same in PIT ticks, 256 a second: what the tick's count collects (UWPlayerTickCounter).</summary>
        public const int TickPitTicks = TickLength * UWPlayerTick.PitTicksPerSecond;

        public UWPlayerFile NewCharacter(UWNewCharacter character) => UWPlayerRecordUw2.NewCharacter(character);

        public UWPlayerFile BlankRecord() => UWPlayerRecordUw2.Blank();

        public int ExplorationWeight(int dungeonLevel) => (dungeonLevel / LevelsPerWorld) + 1;

        public bool IsParalysed(UWPlayerStore record)
        {
            UWPlayerRecordUw2? file = record.FileUw2;

            return file != null && file.Paralysis != 0;
        }

        /// <summary>pass_time(minutes * 60), and the schedules catch up - as the jail's night (UWDeathRulesUw2.PutInJail).</summary>
        public void PassMinutes(UWGameSession session, int minutes)
        {
            UWPlayerRecordUw2? file = session.PlayerState.Record.FileUw2;

            if (file == null || minutes <= 0)
                return;

            file.PassTime(minutes * 60);
            session.SchedulesUw2.RunAll();
        }

        /// <summary>
        /// Past the ceiling nothing counts; with the total above the cap AFTER the gain it counts and gives skill
        /// points but no levels (SKILLCHK.C:88-96: exp += n, then "if (exp > 0x17700) return" before the level
        /// count). The total after the gain is tested, so a gain crossing 96000 gives no level 16; in the original
        /// only a total of exactly 96000 reaches it.
        /// The original gives the skill points of a gain it then refuses at the ceiling; ours does not (52427.2
        /// points, never reached in play).
        /// </summary>
        public UWExperienceGateEnum ExperienceGate(UWRulesExperience rules, int experience, int gain)
        {
            if (experience + gain > ExperienceCeiling)
                return UWExperienceGateEnum.Ignore;

            return experience + gain > rules.AwardCap ? UWExperienceGateEnum.CountWithoutLevels : UWExperienceGateEnum.Count;
        }

        /// <summary>Every gain halved, rounding at random, then halved again, plus one, in a world too early for
        /// the character (SKILLCHK.C:70-79).</summary>
        public int ExperienceGain(IUWRandom random, int gain, int dungeonLevel, int characterLevel)
        {
            int halvedGain = gain > 0 ? (gain + random.Next(2)) / 2 : gain;

            if ((((dungeonLevel - 1) / LevelsPerWorld) * 2) + 2 < characterLevel)
                return (halvedGain / 2) + 1;

            return halvedGain;
        }

        /// <summary>Everywhere; the Void's own rule, sleeping wakes the player from it, comes with the Void.</summary>
        public bool MaySleepAt(UWRules rules, int dungeonLevel)
        {
            return true;
        }

        private bool IsInPits(UWSessionPlayer player) => player.Record.FileUw2?.IsInPits == true;

        public bool IsHeldAwake(UWSessionPlayer player) => IsInPits(player);

        private const int BedrollLine = 0x17;

        private const int BedLine = 0x18;

        public int CampLine(int how)
        {
            return how == 1 ? BedrollLine : how == 2 ? BedLine : UWSleepRules.MakeCampMessage;
        }

        public bool PassingOutKills(UWSessionPlayer player) => IsInPits(player);

        public bool SleepWakesFromVoid(UWPlayerRecordUw2? file, int dungeonLevel) => file != null && file.Void.SleepWakes(dungeonLevel);

        public bool KeepCrashesInSleep(UWPlayerRecordUw2? file) => file?.Void.KeepCrashesInSleep == true;

        public bool DreamIsVoid(UWPlayerRecordUw2? file) => file != null && file.Void.DreamIsVoid;

        public int PickDream(UWPlayerRecordUw2 file, int comfort, Func<int, int> roll) => file.Story.PickDream(comfort, roll);

        public int DreamCutscene(int dream) => UWStoryRulesUw2.FirstDreamCutscene + dream;

        public void DreamShown(UWPlayerRecordUw2 file, int dream) => file.Story.MarkDreamShown(dream);

        /// <summary>DetectedTrap's target, 10 and twice the world (UWObjectSpellRulesUw2.DetectTarget).</summary>
        public int TrapDetectTarget(UWSessionPlayer player)
        {
            return UWObjectSpellRulesUw2.DetectTarget(DungeonLevel(player));
        }

        /// <summary>RemoveTrap's target, 8 and the world.</summary>
        public int TrapDisarmTarget(UWSessionPlayer player)
        {
            return UWObjectSpellRulesUw2.DisarmTarget(DungeonLevel(player));
        }

        /// <summary>The player's dungeon level counted from 1, from the record.</summary>
        private int DungeonLevel(UWSessionPlayer player) => player.Record.FileUw2 != null
            ? player.Record.FileUw2.Level : 1;

        /// <summary>The world of the Scintillus Academy (levels 41 to 48).</summary>
        public const int AcademyWorld = 5;

        /// <summary>From this column on the Academy's eighth level gives mana again.</summary>
        public const int AcademyManaColumn = 25;

        /// <summary>restore_mana's test (uw2 combat/SPELLS.C:160): outside world 5, on its first level, or on its
        /// eighth at x 25 or more. A level unknown (0 or less) gives mana.</summary>
        public bool MayRestoreMana(int dungeonLevel, int tileX)
        {
            if (dungeonLevel <= 0)
                return true;

            int levelInWorld = ((dungeonLevel - 1) % LevelsPerWorld) + 1;

            return (dungeonLevel - 1) / LevelsPerWorld != AcademyWorld || levelInWorld <= 1
                || (levelInWorld >= LevelsPerWorld && tileX >= AcademyManaColumn);
        }
        public bool RefusesFight(UWSessionPlayer player)
        {
            return player != null && (player.IsParalysedUw2 || player.Record.FileUw2?.Void.IsAsleepInVoid == true);
        }

        /// <summary>This game's UWPlayerFacts.</summary>
        public static readonly UWPlayerFacts Facts = new UWPlayerFacts(
            levelUpString: LevelUpMessage,
            tickSeconds: TickLength,
            hasOrbLair: false,
            hasVoidDrain: false,
            hasGaramonDreams: false,
            wakingWalkingThemes: true,
            nightSetsDayClock: true,
            passOutBlackSeconds: 0f,
            longCycleTicks: CycleTicks,
            swimLowersReach: true,
            nightRefusesSleep: true);
    }
}
