namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S RECORD, WHERE ITS WORLD STATE SITS (cleanup plan 2 phase E step E11a-3, 2026-12-05, decision D24 a):
	/// the quest flags, the game variables, the story's bits and the swim counter, read and written in the session's
	/// PLAYER.DAT record (UWPlayerStore.FileUw1) as UWPlayerRecordUw2 does it for the second game. Offsets are the
	/// decrypted record's, as UWPlayerData reads them (player.h of UnderworldExhumed, one lower than its file offsets).
	///
	/// The quest flags (BABLHACK.C get_quest/set_quest): 0 to 31 one bit each from 0x65 (a value other than zero sets
	/// the bit, so it reads back as 1), 32 to 36 a byte each from 0x69, 37 the dreams' word at 0x6E. The game variables:
	/// a byte each from 0x70, six bits kept (UWGameVariables.ValueMask).
	/// </summary>
	public static class UWPlayerRecordUw1
	{
		public const int QuestBitsOffset = 0x65;

		public const int QuestBitCount = 32;

		public const int QuestBytesOffset = QuestBitsOffset + QuestBitCount / 8;

		/// <summary>The dreams' word (UWPlayerData.DreamQuestFlag).</summary>
		public const int DreamsOffset = 0x6E;

		public const int QuestCount = UWPlayerData.QuestFlagCount;

		public const int VariablesOffset = 0x70;

		public const int VariableCount = UWPlayerData.GameVariableCount;

		/// <summary>The swim counter (UWPlayerData.SwimCounterOffset).</summary>
		public const int SwimCountOffset = UWPlayerData.SwimCounterOffset;

		/// <summary>The moonstone's level (low nibble) and the silver tree's (high nibble).</summary>
		public const int StoryNibblesOffset = 0x5E;

		/// <summary>Bit 7 the Cup of Wonder, bit 6 the Key of Truth, bit 5 the orb destroyed, bit 4 Armageddon cast.</summary>
		public const int StoryBitsOffset = 0x60;

		/// <summary>Bit 2 the talismans destroyable, bit 3 Garamon buried.</summary>
		public const int EndgameBitsOffset = 0x62;

		/// <summary>The orb's mana kept when it was destroyed.</summary>
		public const int OrbManaOffset = 0xB0;

		public const int CupOfWonderBit = 0x80;

		public const int KeyOfTruthBit = 0x40;

		public const int OrbDestroyedBit = 0x20;

		/// <summary>Armageddon cast (uw1 player.h armageddon:1, bit 4 beside nrunes): every level entered afterwards is
		/// cleared. The record's since cleanup plan 2 G-f4a (2026-12-20), so a save keeps it as the original's does - the
		/// level loader held it until then and a load forgot it.</summary>
		public const int ArmageddonBit = 0x10;

		public const int TalismansDestroyableBit = 0x04;

		public const int GaramonBuriedBit = 0x08;

		public static int GetQuest(byte[] pyRecord, int piQuest)
		{
			if (piQuest < 0 || piQuest >= QuestCount)
				return 0;

			if (piQuest < QuestBitCount)
				return (pyRecord[QuestBitsOffset + (piQuest >> 3)] >> (piQuest & 7)) & 1;

			if (piQuest == UWPlayerData.DreamQuestFlag)
				return UWBinary.ReadU16(pyRecord, DreamsOffset);

			return pyRecord[QuestBytesOffset + piQuest - QuestBitCount];
		}

		/// <summary>As the save writer did it (UWPlayerData.fWriteQuestFlags): a bit set for any value but zero, a byte's
		/// low eight bits, the dreams' low sixteen.</summary>
		public static void SetQuest(byte[] pyRecord, int piQuest, int piValue)
		{
			if (piQuest < 0 || piQuest >= QuestCount)
				return;

			if (piQuest < QuestBitCount)
			{
				int liByte = QuestBitsOffset + (piQuest >> 3);
				int liBit = 1 << (piQuest & 7);

				pyRecord[liByte] = (byte)(piValue != 0 ? pyRecord[liByte] | liBit : pyRecord[liByte] & ~liBit);

				return;
			}

			if (piQuest == UWPlayerData.DreamQuestFlag)
			{
				UWBinary.Write16(pyRecord, DreamsOffset, piValue & 0xFFFF);

				return;
			}

			pyRecord[QuestBytesOffset + piQuest - QuestBitCount] = (byte)(piValue & 0xFF);
		}

		public static int GetVariable(byte[] pyRecord, int piVariable)
		{
			return piVariable >= 0 && piVariable < VariableCount ? pyRecord[VariablesOffset + piVariable] & UWGameVariables.ValueMask : 0;
		}

		/// <summary>The value's six bits as the whole byte, as the save writer did it.</summary>
		public static void SetVariable(byte[] pyRecord, int piVariable, int piValue)
		{
			if (piVariable >= 0 && piVariable < VariableCount)
				pyRecord[VariablesOffset + piVariable] = (byte)(piValue & UWGameVariables.ValueMask);
		}

		public static bool GetBit(byte[] pyRecord, int piOffset, int piBit) => (pyRecord[piOffset] & piBit) != 0;

		public static void SetBit(byte[] pyRecord, int piOffset, int piBit, bool pbOn)
		{
			pyRecord[piOffset] = (byte)(pbOn ? pyRecord[piOffset] | piBit : pyRecord[piOffset] & ~piBit);
		}

		// THE VITALS (phase E step E11a-4, 2026-12-05, D25): the places the save writer wrote them to (UWPlayerData.fWriteState,
		// which writes through these since), so that the record holds them at the second game's named moments.

		public const int HungerOffset = 0x39;

		public const int FatigueOffset = 0x3A;

		public const int MealHealOffset = 0x3B;

		public const int Counter3COffset = 0x3C;

		/// <summary>The game clock, a long.</summary>
		public const int ClockOffset = 0xCE;

		/// <summary>The byte holding the poison in bits 2-5 (bit 1 the drawn weapon) - the lower byte of the word whose
		/// bits 6-9 count the active spells (ActiveSpellCountOffset).</summary>
		public const int PoisonOffset = 0x5F;

		public const int ActiveSpellCountOffset = 0x5F;

		/// <summary>The word holding the mushrooms in bits 2-3 and the drink in bits 4-9 (a plot marker above).</summary>
		public const int DrinkWordOffset = 0x61;

		public const int ActiveSpellsOffset = UWPlayerRecordLayout.ActiveSpells;

		public const int ActiveSpellSlots = UWPlayerData.MaxActiveSpells;

		/// <summary>The player object's hit points in the workspace (0xDC in the decrypted file), as the second game's.</summary>
		public const int WorkspaceHitPointsOffset = 8;

		/// <summary>Bit 1 of the poison's byte: the weapon is drawn (player->drawn, UnderworldExhumed player.h; play_drawn).</summary>
		public const int WeaponDrawnBit = 0x02;

		public static bool IsWeaponDrawn(byte[] pyRecord) => GetBit(pyRecord, PoisonOffset, WeaponDrawnBit);

		public static void WriteWeaponDrawn(byte[] pyRecord, bool pbDrawn) => SetBit(pyRecord, PoisonOffset, WeaponDrawnBit, pbDrawn);

		public static int Poison(byte[] pyRecord) => (pyRecord[PoisonOffset] >> 2) & 0xF;

		public static void WritePoison(byte[] pyRecord, int piPoison)
		{
			pyRecord[PoisonOffset] = (byte)((pyRecord[PoisonOffset] & 0xC3) | ((piPoison & 0xF) << 2));
		}

		/// <summary>The drink (bits 4-9 of the word) and the mushrooms (bits 2-3), each masked in.</summary>
		public static void WriteDrink(byte[] pyRecord, int piIntoxication, int piHallucination)
		{
			UWBinary.Write16(pyRecord, DrinkWordOffset,
				(UWBinary.Read16OrZero(pyRecord, DrinkWordOffset) & 0xFC0F) | ((piIntoxication & 0x3F) << 4));
			pyRecord[DrinkWordOffset] = (byte)((pyRecord[DrinkWordOffset] & 0xF3) | ((piHallucination & 0x3) << 2));
		}

		/// <summary>One active spell's word (the classes' nibbles swapped, the stability above), or 0 for an empty slot.</summary>
		public static void WriteActiveSpell(byte[] pyRecord, int piSlot, int piMajorClass, int piMinorClass, int piStability)
		{
			UWBinary.Write16(pyRecord, ActiveSpellsOffset + (piSlot * 2),
				(((piMinorClass & 0xF) << 4) | (piMajorClass & 0xF)) | ((piStability & 0xFF) << 8));
		}

		public static void ClearActiveSpell(byte[] pyRecord, int piSlot)
		{
			UWBinary.Write16(pyRecord, ActiveSpellsOffset + (piSlot * 2), 0);
		}

		public static void WriteActiveSpellCount(byte[] pyRecord, int piCount)
		{
			int liFlags = UWBinary.Read16OrZero(pyRecord, ActiveSpellCountOffset);

			UWBinary.Write16(pyRecord, ActiveSpellCountOffset, (liFlags & 0xFC3F) | ((piCount & 0xF) << 6));
		}

		public static int Clock(byte[] pyRecord) => (int)((uint)UWBinary.ReadU16(pyRecord, ClockOffset) | ((uint)UWBinary.ReadU16(pyRecord, ClockOffset + 2) << 16));

		public static int MoonstoneLevel(byte[] pyRecord) => pyRecord[StoryNibblesOffset] & 0xF;

		public static void SetMoonstoneLevel(byte[] pyRecord, int piLevel)
		{
			pyRecord[StoryNibblesOffset] = (byte)((pyRecord[StoryNibblesOffset] & 0xF0) | (piLevel & 0xF));
		}

		public static int SilverTreeLevel(byte[] pyRecord) => (pyRecord[StoryNibblesOffset] >> 4) & 0xF;

		public static void SetSilverTreeLevel(byte[] pyRecord, int piLevel)
		{
			pyRecord[StoryNibblesOffset] = (byte)((pyRecord[StoryNibblesOffset] & 0x0F) | ((piLevel & 0xF) << 4));
		}
	}
}
