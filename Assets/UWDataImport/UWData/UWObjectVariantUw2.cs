using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S ITEM STEPS: the valuable a critter carries, from Underworld Exhumed's uw2
	/// obj/TREASURE.C (a conversation rolls the partner's inventory before its script runs, per user
	/// 2026-10-31: the refused roll left the trade without goods). The light and the lock come with the
	/// game's rules in phase 4 of Docs/UW2-PLAN.md.
	/// </summary>
	public sealed class UWObjectVariantUw2 : IUWObjectVariant
	{
		private const int LevelsPerWorld = 8;

		private const int WorldStep = 3;

		private const int FirstWorldSpan = 37;

		private const int FirstWorldShift = 30;

		/// <summary>A roll of this type becomes the first: the coin, never the gold coin.</summary>
		private const int RolledAway = 1;

		/// <summary>Lit, a light sounds (UseLight, USEITEMS.C:664).</summary>
		public const int LightSound = 0x20;

		public bool LightUsedUp(int piQuality)
		{
			return piQuality <= 1;
		}

		private const int FirstLight = 0x90;

		private const int FirstBlackrockGem = 0x118;

		private const int ClassMask = 0x1F8;

		/// <summary>Our number of game_sprint 0x164, "cool "; the next is "warm ".</summary>
		private const int CoolWord = 0x164 + 1;

		public int LookQuality(int piItemId, int piQuality)
		{
			return piQuality == 1 && (piItemId & ClassMask) == FirstLight ? 0 : piQuality;
		}

		public int LastOwnerRace => 0x1E;

		/// <summary>do_mods: warm or cool by the owner field.</summary>
		public int NameWordString(UWObject pOItem)
		{
			if ((pOItem.ID & ClassMask) != FirstBlackrockGem)
				return -1;

			return CoolWord + (pOItem.Owner > 0 ? 1 : 0);
		}

		public int NothingToSeeString => 0xA6 + 2 + 1;

		/// <summary>No talismans (per user 2026-11-22, SAVE2: an identified copper ring 0x37 - the first game's shield of
		/// Valor - said "You see You put the instrument away.", our block 1 string 267 of the second game).</summary>
		public bool HasTalismans => false;

		public bool GathersGlowingRocks => false;

		/// <summary>CritterLook's goal for the kind by sequence (11).</summary>
		private const int SequenceKindGoal = 11;

		/// <summary>game_sprint 0x115, the first kind by sequence, in our numbering.</summary>
		private const int FirstSequenceKind = 0x115 + 1;

		/// <summary>OBJ_SEQ: byte 0x15, bits 0-5.</summary>
		private const int SequenceMask = 0x3F;

		/// <summary>CritterLook (uw2 LOOK.C): a nameless kind with goal 11 is named by its animation sequence (per user
		/// 2026-11-22 on the original: the Void's eye is "an eyeball", ours said "You see .").</summary>
		public int NamelessCreatureKindString(UWNpc pONpc)
		{
			if (pONpc == null || pONpc.NPCGoal != SequenceKindGoal || pONpc.RawNpcBytes == null
				|| pONpc.RawNpcBytes.Length <= UWNpcRecordCodec.AnimationByte)
				return -1;

			return FirstSequenceKind + (pONpc.RawNpcBytes[UWNpcRecordCodec.AnimationByte] & SequenceMask);
		}

		public int DoorSpikedString => 0x91 + 1;

		public int BonesLeadString => 0x1A + 1;

		public int BurntOutQuality => 1;

		/// <summary>The storage crystal (ITEM_STORAGE_CRYSTAL), which AddTogether never merges (inv/INVPANEL.C:705).</summary>
		public const int StorageCrystalId = 0xA1;

		public bool NeverStacks(int piItemId) => piItemId == StorageCrystalId;

		public int LightUsedUpString => 0x8A + 1;

		public int HandsFullString => 0x105 + 1;

		/// <summary>uw2 ui/INTERACT.C:390 player_3dget, game_sprint(inrange + 0x6A), and EncumCheck's 0x6C.</summary>
		public int TooFarToTakeString => 0x6A + 1;

		public int CannotReachToTakeString => 0x6B + 1;

		public int TooHeavyToPickUpString => 0x6C + 1;

		/// <summary>rand() % (37 - world * 3) - (30 - world * 3), at least 0 and never 1; the world is the
		/// level's (TREASURE.C:103-107).</summary>
		public int RollValuableType(int piDungeonLevel)
		{
			int liWorld = ((piDungeonLevel - 1) / LevelsPerWorld) * WorldStep;
			int liType = UWRandom.Next(0, FirstWorldSpan - liWorld) - (FirstWorldShift - liWorld);

			return liType < 0 || liType == RolledAway ? 0 : liType;
		}

		/// <summary>checkLock's roll (uw2 obj/OBJUSE.C): skill_check(skill, z * 3), as the first game's. The lockpick's
		/// "+ 1" is its caller's (USEITEMS.C passes -(Picklock + 1)); Open passes 45 (part D2, 2026-11-12: until then this
		/// threw and the spell vanished without a word, per user on test list 30.5).</summary>
		public UWSkillCheck.ResultEnum PickRoll(int piPicklock, int piLockHeight)
		{
			return UWSkillCheck.Check(piPicklock, piLockHeight * 3);
		}

		/// <summary>checkLock (uw2 obj/OBJUSE.C) rolls first, on every lock: a critical failure is a fumble (the lockpick breaks
		/// unless Dexterity saves it, UWLockRulesUw2.PickLock), the hard lock wants 0x20 of the skill it is handed - its
		/// lockpick hands Picklock + 1, so the same 31 of Picklock as the first game's. The roll is the session game's
		/// PickRoll, as it was in UWLockRules until phase B step 8 (both games roll alike).</summary>
		public UWLockRules.Outcome? PickLock(int piSkill, int piDifficulty)
		{
			UWSkillCheck.ResultEnum leRoll = UWGameSession.Current.Game.Objects.PickRoll(piSkill, piDifficulty);

			if ((piDifficulty == UWLockRules.HardLockDifficulty && piSkill < UWLockRules.HardLockSkill + 1)
				|| piDifficulty == UWLockRules.UnpickableLockDifficulty || leRoll == UWSkillCheck.ResultEnum.Failure)
				return leRoll == UWSkillCheck.ResultEnum.CriticalFailure ? UWLockRules.Outcome.Fumbled : UWLockRules.Outcome.Failed;

			if (leRoll == UWSkillCheck.ResultEnum.CriticalFailure)
				return UWLockRules.Outcome.Fumbled;

			return null;
		}

		public bool LocksFreedOnSpill => true;

		public bool SaysEmptied => true;

		public bool MarkedChestOnlyBreaks => true;

		public bool HidesInvisibleThings => true;
	}
}
