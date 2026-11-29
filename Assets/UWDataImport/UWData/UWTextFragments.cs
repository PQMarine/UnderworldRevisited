using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHERE THE GAME'S STRINGS ARE PIECES OF A FRAME (translation wave 4, 2026-10-26): the strings
	/// of STRINGS.PAK that the code puts into one of the port's frames as an argument
	/// (UWTextFragment) - the anvil's outcomes and estimate, the taste, the theft, the level-up, the
	/// shrine's advance. A language may write slots into these strings ({n}, select, plural - the
	/// frame's arguments, UWMessageFormat) and, in its Languages/&lt;code&gt;.tsv, leave out of such a
	/// frame an argument its fragments name instead ("Halb geflickt hast du {1}" with the frame
	/// msg.repair.result "{0}."). Only these frames may leave an argument out (UWTextLanguageFile);
	/// `uwdump validate-tsv` checks a fragment's slots against its frame and that a frame's left-out
	/// argument is named by every fragment of it. A new call site that passes UWText.Fragment belongs
	/// in this table (the self-check MessageFormat compares them).
	///
	/// PER GAME (2026-11-25, the second game's game-text pack): the same frames take the second game's
	/// own lines, at other places of its block 1 - the anvil, the taste, the theft and the level-up (it
	/// has no shrines). Each use names its game.
	/// </summary>
	public static class UWTextFragments
	{
		/// <summary>A range of strings used as one argument of a frame.</summary>
		public sealed class Use
		{
			public int Block;

			public int First;

			public int Last;

			/// <summary>The frame's id (UWText).</summary>
			public string Frame;

			/// <summary>Which argument of the frame the string is.</summary>
			public int Argument;

			/// <summary>What the frame's arguments are, for the translator.</summary>
			public string Arguments;

			/// <summary>The game whose strings these are.</summary>
			public UWGame Game = UWGame.Uw1;
		}

		/// <summary>Every use of both games, the first game's first, each game's by block and first index: the games'
		/// text variants' (IUWTextVariant.FragmentUses, phase B step 5, 2026-11-28; until then this table listed them
		/// with the second game's numbers as constants beside the first's).</summary>
		public static readonly Use[] Uses = fAll();

		private static Use[] fAll()
		{
			List<Use> lOAll = new List<Use>();

			foreach (IUWGameProfile lOGame in UWGameProfiles.All)
				lOAll.AddRange(lOGame.Texts.FragmentUses);

			return lOAll.ToArray();
		}

		/// <summary>A game's uses, built from its text variant's numbers in the table's old order: the shrine (a game
		/// with shrines), the anvil's outcomes around "cannot repair", the level-up, the taste, the estimate's pieces and
		/// words, the theft.</summary>
		internal static Use[] Build(UWGame peGame, IUWTextVariant pITexts)
		{
			List<Use> lOUses = new List<Use>();
			string lsEstimate = "{0} 1:" + pITexts.RepairEstimatePrefix + ", {1} the difficulty word 1:" + pITexts.FirstRepairDifficultyWord + "-"
				+ (pITexts.FirstRepairDifficultyWord + UWRepairRules.DifficultyWordCount - 1) + ", {2} 1:" + pITexts.RepairEstimateInfix
				+ ", {3} the thing (accusative), {4} 1:" + pITexts.RepairEstimateSuffix;

			if (pITexts.ShrineAdvancedGreatlyMessage >= 0)
				lOUses.Add(new Use { Block = 1, First = pITexts.ShrineAdvancedGreatlyMessage, Last = pITexts.ShrineAdvancedGreatlyMessage,
					Frame = "msg.shrine.advanced_greatly", Argument = 0, Arguments = "{0} this piece, {1} the skill" });

			if (pITexts.ShrineAdvancedMessage >= 0)
				lOUses.Add(new Use { Block = 1, First = pITexts.ShrineAdvancedMessage, Last = pITexts.ShrineAdvancedMessage, Frame = "msg.shrine.advanced",
					Argument = 0, Arguments = "{0} this piece, {1} the skills" });

			lOUses.Add(new Use { Block = 1, First = pITexts.CannotRepairMessage - 2, Last = pITexts.CannotRepairMessage - 1, Frame = "msg.repair.result",
				Argument = 0, Arguments = RepairResult });
			lOUses.Add(new Use { Block = 1, First = pITexts.CannotRepairMessage + 1, Last = pITexts.CannotRepairMessage + 3, Frame = "msg.repair.result",
				Argument = 0, Arguments = RepairResult });
			lOUses.Add(new Use { Block = 1, First = pITexts.LevelUpMessage, Last = pITexts.LevelUpMessage, Frame = "msg.level_up", Argument = 0,
				Arguments = "{0} this piece, {1} the level (a blank before one digit)" });
			lOUses.Add(new Use { Block = 1, First = pITexts.FirstTasteMessage, Last = pITexts.FirstTasteMessage + 4, Frame = "msg.item.taste", Argument = 1,
				Arguments = "{0} the food (nominative), {1} this piece" });
			lOUses.Add(new Use { Block = 1, First = pITexts.RepairEstimatePrefix, Last = pITexts.RepairEstimatePrefix, Frame = "msg.repair.estimate",
				Argument = 0, Arguments = lsEstimate });
			lOUses.Add(new Use { Block = 1, First = pITexts.RepairEstimateInfix, Last = pITexts.RepairEstimateInfix, Frame = "msg.repair.estimate",
				Argument = 2, Arguments = lsEstimate });
			lOUses.Add(new Use { Block = 1, First = pITexts.RepairEstimateSuffix, Last = pITexts.RepairEstimateSuffix, Frame = "msg.repair.estimate",
				Argument = 4, Arguments = lsEstimate });
			lOUses.Add(new Use { Block = 1, First = pITexts.FirstRepairDifficultyWord,
				Last = pITexts.FirstRepairDifficultyWord + UWRepairRules.DifficultyWordCount - 1, Frame = "msg.repair.estimate", Argument = 1, Arguments = lsEstimate });
			lOUses.Add(new Use { Block = 1, First = pITexts.TheftMessageBase, Last = pITexts.TheftMessageBase + 2, Frame = "msg.item.angered", Argument = 1,
				Arguments = Angered });

			foreach (Use lOUse in lOUses)
				lOUse.Game = peGame;

			return lOUses.ToArray();
		}

		private const string RepairResult = "{0} this piece, {1} the thing (accusative)";

		private const string Angered = "{0} the creature with its indefinite article (nominative), {1} this piece";

		/// <summary>The port's words a grammar puts before or after a name (UWGrammarGeneric): their text
		/// is a fragment with {0} the name, so a language may make them agree with it
		/// ("{0,select,f{maudite}other{maudit}}"); the English has no {0} there.</summary>
		public static readonly string[] WordIds = { "grammar.word.magical", "grammar.word.cursed" };

		/// <summary>Whether an id's text is such a word.</summary>
		public static bool IsWord(string psId)
		{
			return System.Array.IndexOf(WordIds, psId) >= 0;
		}

		/// <summary>The use of a string of a game, or null when it is no piece of a frame.</summary>
		public static Use Find(int piBlock, int piIndex, UWGame peGame)
		{
			foreach (Use lOUse in UWGameProfiles.Of(peGame).Texts.FragmentUses)
			{
				if (lOUse.Block == piBlock && piIndex >= lOUse.First && piIndex <= lOUse.Last)
					return lOUse;
			}

			return null;
		}

		/// <summary>Whether a frame takes game fragments among its arguments (in either game: the port's
		/// own texts serve both).</summary>
		public static bool TakesFragments(string psFrame)
		{
			foreach (Use lOUse in Uses)
			{
				if (lOUse.Frame == psFrame)
					return true;
			}

			return false;
		}

		/// <summary>The uses of one frame in a game, in the table's order.</summary>
		public static List<Use> Of(string psFrame, UWGame peGame)
		{
			List<Use> lOUses = new List<Use>();

			foreach (Use lOUse in UWGameProfiles.Of(peGame).Texts.FragmentUses)
			{
				if (lOUse.Frame == psFrame)
					lOUses.Add(lOUse);
			}

			return lOUses;
		}
	}
}
