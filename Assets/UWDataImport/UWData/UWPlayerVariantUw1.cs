namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S PLAYER STEPS (phase 0 step 2, 2026-10-28): what UWExperience.Change,
	/// UWSleepRules.Sleep and UWTrapDisarming did at these steps until then, moved here unchanged.
	/// </summary>
	public sealed class UWPlayerVariantUw1 : IUWPlayerVariant
	{
		/// <summary>The trap checks' target, finding and disarming alike (reference:
		/// trapdisarming.DetectTrapTrigger and DoTrapSkillCheck).</summary>
		public const int TrapCheckDifficulty = 8;

		public int LongCycleTicks => UWPlayerTick.FiveMinuteTicks;

		/// <summary>"You have attained experience level " (block 1, our numbering).</summary>
		public const int LevelUpMessage = 148;

		public int LevelUpString => LevelUpMessage;

		public int TickSeconds => UWPlayerTick.Seconds;

		public int ExplorationWeight(int piDungeonLevel) => piDungeonLevel;

		public bool HasOrbLair => true;

		public bool HasVoidDrain => true;

		public bool IsParalysed(UWPlayerStore pORecord) => false;

		public bool MotionSkills(UWPlayerStore pORecord, out int piSwimming, out int piAcrobat)
		{
			piSwimming = 0;
			piAcrobat = 0;

			return false;
		}

		public int MotionMaxWeight(UWPlayerStore pORecord)
		{
			return pORecord.CharacterUw1 != null ? pORecord.CharacterUw1.MaxWeight : -1;
		}

		public void EasyStepTaken(UWPlayerStore pORecord, UWPlayerVitals pOVitals)
		{
			pOVitals?.ReportEasyMovementStep();
		}

		/// <summary>Only a loss still works above the cap (the original tests the amount first and
		/// subtracts before this comparison); a gain then counts in full.</summary>
		public UWExperienceGateEnum ExperienceGate(UWRulesExperience pORules, int piExperience, int piGain)
		{
			return piExperience > pORules.AwardCap ? UWExperienceGateEnum.Ignore : UWExperienceGateEnum.Count;
		}

		/// <summary>On a dungeon level too shallow for one's own level there is less.</summary>
		public int ExperienceGain(int piGain, int piDungeonLevel, int piCharacterLevel)
		{
			if ((piDungeonLevel << 1) + 2 < piCharacterLevel)
				return 1 + (piGain / 2);

			return piGain;
		}

		/// <summary>Not in the Void (label D44 of the sleep: refused like water or lava).</summary>
		public bool MaySleepAt(UWRules pORules, int piDungeonLevel)
		{
			return piDungeonLevel != UWLevelIds.Number(pORules.Levels.Void);
		}

		public bool IsHeldAwake => false;

		public int CampLine(int piHow)
		{
			return UWSleepRules.MakeCampMessage;
		}

		public bool PassingOutKills => false;

		public bool HasGaramonDreams => true;

		public bool SleepWakesFromVoid(UWPlayerFile pOFile, int piDungeonLevel) => false;

		public bool KeepCrashesInSleep(UWPlayerFile pOFile) => false;

		public bool DreamIsVoid(UWPlayerFile pOFile) => false;

		public bool WakingWalkingThemes => false;

		public bool NightSetsDayClock => false;

		public float PassOutBlackSeconds => 2f * UWSleepRules.FadeSeconds;

		public int PickDream(UWPlayerFile pOFile, int piComfort, System.Func<int, int> pFRoll) => -1;

		public int DreamCutscene(int piDream) => -1;

		/// <summary>The first game's dreams are Sleep's (its quest flag), none comes through here.</summary>
		public void DreamShown(UWPlayerFile pOFile, int piDream)
		{
		}

		public int TrapDetectTarget()
		{
			return TrapCheckDifficulty;
		}

		public int TrapDisarmTarget()
		{
			return TrapCheckDifficulty;
		}

		public bool MayRestoreMana(int piDungeonLevel, int piTileX)
		{
			return true;
		}

		public bool SwimLowersReach => false;

		public bool RefusesFight(UWSessionPlayer pOPlayer) => false;
	}
}
