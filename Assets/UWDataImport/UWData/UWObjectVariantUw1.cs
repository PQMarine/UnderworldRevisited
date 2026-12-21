namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S ITEM STEPS (phase 0 step 2, 2026-10-28): what UWItemUse, UWCritterLoot and
	/// UWLockRules did at these steps until then, moved here unchanged.
	/// </summary>
	public sealed class UWObjectVariantUw1 : IUWObjectVariant
	{
		/// <summary>A light burned down to quality zero.</summary>
		public bool LightUsedUp(int piQuality)
		{
			return piQuality == 0;
		}

		public int LookQuality(int piItemId, int piQuality)
		{
			return piQuality;
		}

		public int LastOwnerRace => UWItemDescriptions.LastOwnerValue;

		public int NameWordString(UWObject pOItem)
		{
			return -1;
		}

		public int NothingToSeeString => 155;

		public bool HasTalismans => true;

		public bool GathersGlowingRocks => true;

		public int NamelessCreatureKindString(UWNpc pONpc)
		{
			return -1;
		}

		public int DoorSpikedString => UWItemApplications.DoorIsSpikedMessage;

		public int BonesLeadString => 0x16 + 1;

		public int BurntOutQuality => 0;

		/// <summary>The first game's AddTogether has no such kind (uw1 inv/INVPANEL.C:697-721; its 0xA1 is the gold coin).</summary>
		public bool NeverStacks(int piItemId) => false;

		public int LightUsedUpString => 125;

		public int HandsFullString => 247;

		/// <summary>uw1 ui/INTERACT.C player_3dget, game_sprint(inrange + 0x5D), and EncumCheck's 0x5F.</summary>
		public int TooFarToTakeString => UWReachRules.TooFarToTakeMessage;

		public int CannotReachToTakeString => UWReachRules.CannotReachMessage;

		public int TooHeavyToPickUpString => UWStringIds.TooHeavyToPickUpMessage;

		/// <summary>A roll of 0 to 39 - 3 * level, less 33 - 3 * level, at least 0: the deeper the
		/// level, the dearer the valuable.</summary>
		public int RollValuableType(int piDungeonLevel)
		{
			int liSpan = 40 - (piDungeonLevel * 3);
			int liShift = 33 - (piDungeonLevel * 3);

			if (liSpan < 1)
				liSpan = 1;

			int liType = UWRandom.Next(0, liSpan) - liShift;

			if (liType < 0)
				liType = 0;

			return liType;
		}

		public UWSkillCheck.ResultEnum PickRoll(int piPicklock, int piLockHeight)
		{
			return UWSkillCheck.Check(piPicklock, piLockHeight * 3);
		}

		public UWLockRules.Outcome? PickLock(int piSkill, int piDifficulty)
		{
			return UWLockRules.PlainPick(piSkill, piDifficulty);
		}

		public bool LocksFreedOnSpill => false;

		public bool SaysEmptied => false;

		public bool MarkedChestOnlyBreaks => false;

		public bool HidesInvisibleThings => false;
	}
}
