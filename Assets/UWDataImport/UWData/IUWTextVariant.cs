using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GAME'S OWN NUMBERS OF THE SENTENCES THE SHARED RULES PRINT (cleanup plan 2 phase B step 5, 2026-11-28): the
	/// same sentence stands at another place of each game's block 1 (our numbering, one above the program's). Until then
	/// the second game's numbers were constants beside the first game's in the shared classes (UWStringIds' four,
	/// UWRepairRules' Uw2 ones, UWCritterRules.Uw2TheftMessageBase) with a game test at each use, and UWTextFragments
	/// listed both games' pieces of a frame in one table. A sentence only one game's own code prints keeps its constant
	/// there (the second game's lock lines with PickLockSecondGame, which step 8 moves).
	/// </summary>
	public interface IUWTextVariant
	{
		/// <summary>A general sentence's number in this game's block 1, given the first game's number: itself on the first
		/// game; on the second the sentence's own place there, -1 for one it does not know (nothing is said then, rather
		/// than another sentence). The sentences both games' windows say.</summary>
		int GeneralMessage(int piFirstGameId);

		/// <summary>The anvil's "cannot repair" line; the outcomes stand around it (UWRepairRules.ResultMessage).</summary>
		int CannotRepairMessage { get; }

		/// <summary>The estimate's pieces: "You think it will be ", " to repair the ", the question mark's end
		/// (UWRepairRules.EstimateQuestion).</summary>
		int RepairEstimatePrefix { get; }

		int RepairEstimateInfix { get; }

		int RepairEstimateSuffix { get; }

		/// <summary>The first of the estimate's five difficulty words, "trivial" to "very difficult".</summary>
		int FirstRepairDifficultyWord { get; }

		/// <summary>The anger lines of a theft, one per attitude from here (UWItemMessages.Angered).</summary>
		int TheftMessageBase { get; }

		/// <summary>The level-up line (the player variant's).</summary>
		int LevelUpMessage { get; }

		/// <summary>The first of the five taste lines.</summary>
		int FirstTasteMessage { get; }

		/// <summary>The shrine's "advanced greatly" and "advanced" pieces; -1 for a game without shrines.</summary>
		int ShrineAdvancedGreatlyMessage { get; }

		int ShrineAdvancedMessage { get; }

		/// <summary>The game's strings that are pieces of a frame (UWTextFragments), built from the numbers above.</summary>
		IReadOnlyList<UWTextFragments.Use> FragmentUses { get; }
	}
}
