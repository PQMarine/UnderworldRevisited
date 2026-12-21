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

		public int LongCycleTicks => CycleTicks;

		/// <summary>"Congratulations! You've reached experience level " (block 1, our numbering).</summary>
		public const int LevelUpMessage = 162;

		public int LevelUpString => LevelUpMessage;

		/// <summary>duration_check every 20 seconds: DurCount -= 0x14 once it passes 0x14 (uw2 ui/INTERACT.C:116-118).</summary>
		public const int TickLength = 20;

		/// <summary>The same in PIT ticks, 256 a second: what the tick's count collects (UWPlayerTickCounter).</summary>
		public const int TickPitTicks = TickLength * UWPlayerTick.PitTicksPerSecond;

		public int TickSeconds => TickLength;

		public int ExplorationWeight(int piDungeonLevel) => (piDungeonLevel / LevelsPerWorld) + 1;

		public bool HasOrbLair => false;

		public bool HasVoidDrain => false;

		public bool IsParalysed(UWPlayerStore pORecord)
		{
			UWPlayerFile lOFile = pORecord.FileUw2;

			return lOFile != null && UWPlayerRecordUw2.Paralysis(lOFile) != 0;
		}

		public bool MotionSkills(UWPlayerStore pORecord, out int piSwimming, out int piAcrobat)
		{
			UWPlayerFile lOFile = pORecord.FileUw2;

			piSwimming = lOFile != null ? UWPlayerRecordUw2.Skill(lOFile, UWPlayerRecordUw2.SwimmingSkill) : 0;
			piAcrobat = lOFile != null ? UWPlayerRecordUw2.Skill(lOFile, UWPlayerRecordUw2.NamedSkillsFrom + (int)UWPlayerData.Skill.Acrobat) : 0;

			return lOFile != null;
		}

		public int MotionMaxWeight(UWPlayerStore pORecord)
		{
			UWPlayerFile lOFile = pORecord.FileUw2;

			return lOFile != null ? UWPlayerRecord.MaxWeight(lOFile) : -1;
		}

		public void EasyStepTaken(UWPlayerStore pORecord, UWPlayerVitals pOVitals)
		{
			UWPlayerFile lOFile = pORecord.FileUw2;

			if (pOVitals != null && lOFile != null)
			{
				pOVitals.ReportEasyMovementStep();
				UWPlayerRecordUw2.SetGameClock(lOFile, UWPlayerRecordUw2.GameClock(lOFile) + UWEasyMovement.ClockAdvance);
			}
		}

		/// <summary>
		/// Past the ceiling nothing counts; with the total above the cap AFTER the gain it counts and gives skill
		/// points but no levels (SKILLCHK.C:88-96: exp += n, then "if (exp > 0x17700) return" before the level
		/// count). Until 2026-11-07 the total before the gain was tested (per user's question about the cap), so a
		/// gain crossing 96000 still gave level 16; in the original only a total of exactly 96000 reaches it.
		/// The original gives the skill points of a gain it then refuses at the ceiling; ours does not (52427.2
		/// points, never reached in play).
		/// </summary>
		public UWExperienceGateEnum ExperienceGate(UWRulesExperience pORules, int piExperience, int piGain)
		{
			if (piExperience + piGain > ExperienceCeiling)
				return UWExperienceGateEnum.Ignore;

			return piExperience + piGain > pORules.AwardCap ? UWExperienceGateEnum.CountWithoutLevels : UWExperienceGateEnum.Count;
		}

		/// <summary>Every gain halved, rounding at random, then halved again, plus one, in a world too early for
		/// the character (SKILLCHK.C:70-79).</summary>
		public int ExperienceGain(int piGain, int piDungeonLevel, int piCharacterLevel)
		{
			int liGain = piGain > 0 ? (piGain + UWRandom.Next(2)) / 2 : piGain;

			if ((((piDungeonLevel - 1) / LevelsPerWorld) * 2) + 2 < piCharacterLevel)
				return (liGain / 2) + 1;

			return liGain;
		}

		/// <summary>Everywhere; the Void's own rule, sleeping wakes the player from it, comes with the Void.</summary>
		public bool MaySleepAt(UWRules pORules, int piDungeonLevel)
		{
			return true;
		}

		private static bool fIsInPits => UWPlayerRecordUw2.IsInPits(UWPlayerStore.CurrentFileUw2);

		public bool IsHeldAwake => fIsInPits;

		private const int BedrollLine = 0x17;

		private const int BedLine = 0x18;

		public int CampLine(int piHow)
		{
			return piHow == 1 ? BedrollLine : piHow == 2 ? BedLine : UWSleepRules.MakeCampMessage;
		}

		public bool PassingOutKills => fIsInPits;

		public bool HasGaramonDreams => false;

		public bool SleepWakesFromVoid(UWPlayerFile pOFile, int piDungeonLevel) => pOFile != null && UWVoidRulesUw2.SleepWakes(pOFile, piDungeonLevel);

		public bool KeepCrashesInSleep(UWPlayerFile pOFile) => UWVoidRulesUw2.KeepCrashesInSleep(pOFile);

		public bool DreamIsVoid(UWPlayerFile pOFile) => pOFile != null && UWVoidRulesUw2.DreamIsVoid(pOFile);

		public bool WakingWalkingThemes => true;

		public bool NightSetsDayClock => true;

		public float PassOutBlackSeconds => 0f;

		public int PickDream(UWPlayerFile pOFile, int piComfort, Func<int, int> pFRoll) => UWStoryRulesUw2.PickDream(pOFile, piComfort, pFRoll);

		public int DreamCutscene(int piDream) => UWStoryRulesUw2.FirstDreamCutscene + piDream;

		public void DreamShown(UWPlayerFile pOFile, int piDream) => UWStoryRulesUw2.MarkDreamShown(pOFile, piDream);

		/// <summary>DetectedTrap's target, 10 and twice the world (UWObjectSpellRulesUw2.DetectTarget; part D2).</summary>
		public int TrapDetectTarget()
		{
			return UWObjectSpellRulesUw2.DetectTarget(fDungeonLevel);
		}

		/// <summary>RemoveTrap's target, 8 and the world.</summary>
		public int TrapDisarmTarget()
		{
			return UWObjectSpellRulesUw2.DisarmTarget(fDungeonLevel);
		}

		/// <summary>The player's dungeon level counted from 1, from the record.</summary>
		private static int fDungeonLevel => UWPlayerStore.CurrentFileUw2 != null
			? UWPlayerRecordUw2.Level(UWPlayerStore.CurrentFileUw2) : 1;

		/// <summary>The world of the Scintillus Academy (levels 41 to 48).</summary>
		public const int AcademyWorld = 5;

		/// <summary>From this column on the Academy's eighth level gives mana again.</summary>
		public const int AcademyManaColumn = 25;

		/// <summary>restore_mana's test (uw2 combat/SPELLS.C:160): outside world 5, on its first level, or on its
		/// eighth at x 25 or more. A level unknown (0 or less) gives mana.</summary>
		public bool MayRestoreMana(int piDungeonLevel, int piTileX)
		{
			if (piDungeonLevel <= 0)
				return true;

			int liLevelInWorld = ((piDungeonLevel - 1) % LevelsPerWorld) + 1;

			return (piDungeonLevel - 1) / LevelsPerWorld != AcademyWorld || liLevelInWorld <= 1
				|| (liLevelInWorld >= LevelsPerWorld && piTileX >= AcademyManaColumn);
		}

		public bool SwimLowersReach => true;

		public bool RefusesFight(UWSessionPlayer pOPlayer)
		{
			return pOPlayer != null && (pOPlayer.IsParalysedUw2 || UWVoidRulesUw2.IsAsleepInVoid(pOPlayer.Record.FileUw2));
		}
	}
}
