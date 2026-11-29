using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S SENTENCE NUMBERS (phase B step 5, 2026-11-28), read off its STRINGS.PAK, our numbering one above
	/// the program's. Until then constants of UWStringIds, UWRepairRules and UWCritterRules.
	/// </summary>
	public sealed class UWTextVariantUw2 : IUWTextVariant
	{
		// The sentences both games' windows say (UW2 plan, the modern interface's part U4b step 3, 2026-11-23: the bag
		// windows run on the second game).

		/// <summary>"You cannot barter a container. Instead, remove the contents you want to trade."</summary>
		private const int CannotBarterContainer = 202;

		/// <summary>"You can only put runes in the rune bag."</summary>
		private const int RunesOnly = 263;

		/// <summary>"That item does not fit."</summary>
		private const int DoesNotFit = 264;

		/// <summary>"There is no place to put that."</summary>
		private const int NoPlaceToPut = 275;

		public int GeneralMessage(int piFirstGameId)
		{
			switch (piFirstGameId)
			{
				case UWStringIds.CannotBarterContainerMessage: return CannotBarterContainer;
				case UWStringIds.RunesOnlyMessage: return RunesOnly;
				case UWStringIds.DoesNotFitMessage: return DoesNotFit;
				case UWStringIds.NoPlaceToPutMessage: return NoPlaceToPut;
				default: return -1;
			}
		}

		/// <summary>
		/// THE ANVIL (2026-11-18, uses part 2): repair_item, get_rep_diff and do_repair are the first game's in uw2
		/// event/WORLDEV.C, the lines elsewhere in block 1: the estimate 0xE7, 0xE8, 0xE9 and the words from 0xEA, the
		/// outcomes from 0x9C (the first game's 0xD8, 0xD9, 0xDA, 0xDB and 0x8E).
		/// </summary>
		public int CannotRepairMessage => 0x9C + 1;

		public int RepairEstimatePrefix => 0xE7 + 1;

		public int RepairEstimateInfix => 0xE8 + 1;

		public int RepairEstimateSuffix => 0xE9 + 1;

		public int FirstRepairDifficultyWord => 0xEA + 1;

		/// <summary>The anger lines: 0xF0 + attitude.</summary>
		public int TheftMessageBase => 0xF0 + 1;

		public int LevelUpMessage => UWPlayerVariantUw2.LevelUpMessage;

		public int FirstTasteMessage => UWFoodUw2.FirstTasteMessage;

		/// <summary>The second game has no shrines.</summary>
		public int ShrineAdvancedGreatlyMessage => -1;

		public int ShrineAdvancedMessage => -1;

		private IReadOnlyList<UWTextFragments.Use> mOUses;

		public IReadOnlyList<UWTextFragments.Use> FragmentUses => mOUses ?? (mOUses = UWTextFragments.Build(UWGame.Uw2, this));
	}
}
