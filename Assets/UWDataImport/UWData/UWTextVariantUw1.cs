using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S SENTENCE NUMBERS (phase B step 5, 2026-11-28): the constants of the rules that print them, which
	/// stay where they are - the first game's numbers are the shared code's own.
	/// </summary>
	public sealed class UWTextVariantUw1 : IUWTextVariant
	{
		public int GeneralMessage(int piFirstGameId)
		{
			return piFirstGameId;
		}

		public int CannotRepairMessage => UWRepairRules.CannotRepairMessage;

		public int RepairEstimatePrefix => UWRepairRules.RepairEstimatePrefix;

		public int RepairEstimateInfix => UWRepairRules.RepairEstimateInfix;

		public int RepairEstimateSuffix => UWRepairRules.RepairEstimateSuffix;

		public int FirstRepairDifficultyWord => UWRepairRules.FirstRepairDifficultyWord;

		public int TheftMessageBase => UWCritterRules.TheftMessageBase;

		public int LevelUpMessage => UWPlayerVariantUw1.LevelUpMessage;

		public int FirstTasteMessage => UWItemMessages.FirstTasteMessage;

		/// <summary>The shrine's pieces 29 and 30 of block 1.</summary>
		public int ShrineAdvancedGreatlyMessage => 29;

		public int ShrineAdvancedMessage => 30;

		private IReadOnlyList<UWTextFragments.Use> mOUses;

		public IReadOnlyList<UWTextFragments.Use> FragmentUses => mOUses ?? (mOUses = UWTextFragments.Build(UWGame.Uw1, this));
	}
}
