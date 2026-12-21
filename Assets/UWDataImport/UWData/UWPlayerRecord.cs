namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT BOTH GAMES' PLAYER RECORDS HOLD ALIKE, READ AND WRITTEN LIVE (cleanup plan 2 phase E step E11a-2, 2026-12-05):
	/// the rune bag and the load's limit sit at the same offsets in both games' PLAYER.DAT (UWPlayerRecordLayout), so one
	/// reader and writer serves the session's record of either game (UWPlayerStore.File). The second game's had these as
	/// UWPlayerRecordUw2's own since its phase 2; the first game kept them on its UWPlayerData until this step, which reads
	/// them here now from its live record (UWPlayerData.UseRecord).
	/// </summary>
	public static class UWPlayerRecord
	{
		/// <summary>The rune bag: a bit per rune, rune r at bit 7 - (r &amp; 7) of byte r / 8 (An at bit 7 of the first
		/// byte, Ylem at bit 0 of the third; UE include/player.h:20).</summary>
		public const int RuneBagOffset = UWPlayerRecordLayout.RuneBag;

		public const int RuneCount = 0x18;

		/// <summary>The load's limit in tenths of a stone, made once with the character (the first game Str x 20, the
		/// second Str x 13 + 300) and never rewritten.</summary>
		public const int MaxWeightOffset = UWPlayerRecordLayout.MaxWeight;

		public static bool HasRune(UWPlayerFile pOFile, int piRune) => piRune >= 0 && piRune < RuneCount
			&& ((pOFile.Record[RuneBagOffset + (piRune >> 3)] >> (7 - (piRune & 7))) & 1) != 0;

		public static void SetRune(UWPlayerFile pOFile, int piRune)
		{
			if (piRune >= 0 && piRune < RuneCount)
				pOFile.Record[RuneBagOffset + (piRune >> 3)] |= (byte)(1 << (7 - (piRune & 7)));
		}

		/// <summary>clear_runes: the bag empty (Armageddon; uw2 combat/SPELLS2.C:786, the first game's the same spell).</summary>
		public static void ClearRuneBag(UWPlayerFile pOFile)
		{
			for (int liAt = 0; liAt < 3; liAt++)
				pOFile.Record[RuneBagOffset + liAt] = 0;
		}

		/// <summary>Armageddon was cast in this game: the record's bit in both games (the first game's 0x60 bit 4, the
		/// second's UWPlayerRecordUw2.IsArmageddon).</summary>
		public static bool IsArmageddon(UWPlayerFile pOFile)
		{
			if (pOFile == null)
				return false;

			return pOFile.Game == UWGame.Uw2 ? UWPlayerRecordUw2.IsArmageddon(pOFile)
				: UWPlayerRecordUw1.GetBit(pOFile.Record, UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.ArmageddonBit);
		}

		/// <summary>Armageddon's bit set in the record, both games.</summary>
		public static void SetArmageddon(UWPlayerFile pOFile)
		{
			if (pOFile == null)
				return;

			if (pOFile.Game == UWGame.Uw2)
				UWPlayerRecordUw2.SetArmageddon(pOFile);
			else
				UWPlayerRecordUw1.SetBit(pOFile.Record, UWPlayerRecordUw1.StoryBitsOffset, UWPlayerRecordUw1.ArmageddonBit, true);
		}

		public static int MaxWeight(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, MaxWeightOffset);

		/// <summary>The swim counter's place in either game's record (phase E step E11a-3): the first game's 0xB9
		/// (UWPlayerRecordUw1.SwimCountOffset), the second's swim_count at 0x307.</summary>
		public static int SwimCountOffset(UWPlayerFile pOFile) => pOFile.Game == UWGame.Uw2 ? UWPlayerRecordUw2.SwimCountOffset : UWPlayerRecordUw1.SwimCountOffset;

		/// <summary>The swim counter (UWPlayerTerrainRules): 0x60 on entering water, 0 out of it.</summary>
		public static int SwimCount(UWPlayerFile pOFile) => pOFile.Record[SwimCountOffset(pOFile)];

		public static void SetSwimCount(UWPlayerFile pOFile, int piValue)
		{
			pOFile.Record[SwimCountOffset(pOFile)] = (byte)(piValue & 0xFF);
		}
	}
}
