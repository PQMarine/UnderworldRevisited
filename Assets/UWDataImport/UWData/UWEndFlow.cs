using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// Where the two games' ends part (cleanup plan 2 phase E2 step E10e): the end cutscene, the menu's theme as it starts,
	/// the credits after the two end screens. The first game's EndGameFunctions_ovr143_1186 plays cutscene 1, WIN1.BYT and
	/// WIN2.BYT (no credits, the reference's credits are not the original's); the second game's player_won_game (uw2
	/// game/SKILLS.C, from cs_check) loads the menu's theme (show_cutscene(2)'s load_new_music), plays cutscene 2, BYT.ARK 8
	/// and 9, then the credits (10).
	/// </summary>
	public sealed class UWEndRows
	{
		/// <summary>The end's cutscene.</summary>
		public int EndCutscene { get; }

		/// <summary>The credits' cutscene after the end screens, -1 for none.</summary>
		public int CreditsCutscene { get; }

		/// <summary>The menu's theme starts with the end.</summary>
		public bool StartsMenuTheme { get; }

		/// <summary>The tick's victory check runs (UWGameTick.StepVictory: the end trap's mode, the talisman counter): the
		/// first game's; the second game ends by cs_check (twins Z1, 2026-12-16; a game test in the tick until then).</summary>
		public bool ChecksVictory { get; }

		public UWEndRows(int piEndCutscene, int piCreditsCutscene, bool pbStartsMenuTheme, bool pbChecksVictory)
		{
			EndCutscene = piEndCutscene;
			CreditsCutscene = piCreditsCutscene;
			StartsMenuTheme = pbStartsMenuTheme;
			ChecksVictory = pbChecksVictory;
		}

		/// <summary>The first game's: cutscene 1, no credits, no theme of its own, the tick's victory check.</summary>
		public static readonly UWEndRows Uw1 = new UWEndRows(UWObjectMechanics.EndgameCutscene, -1, false, true);

		/// <summary>The second game's: cutscene 2 (Escape does not end it, UWCutsceneRunnerUw2), the credits (10), the menu's
		/// theme; then real_death(0), no final death cutscene.</summary>
		public static readonly UWEndRows Uw2 = new UWEndRows(UWStoryRulesUw2.EndingCutscene, UWStoryRulesUw2.CreditsCutscene, true, false);
	}

	/// <summary>What the end asks of the scene (UWEndFlow). The engine's one implementation is UWEndSeat.</summary>
	public interface IUWEndSeat
	{
		void Log(string psLine);

		/// <summary>The world stands (UWGameClock.VictoryHold): what it keeps sounding goes quiet.</summary>
		void HoldClock();

		void ReleaseClock();

		/// <summary>The menu's theme.</summary>
		void MenuTheme();

		/// <summary>A cutscene, then the action; at once without a cutscene player.</summary>
		void PlayCutscene(int piCutscene, Action pOThen);

		/// <summary>The two end screens, each until a key or a click, then the action; at once without a player.</summary>
		void PlayScreens(Action pOThen);

		/// <summary>The finished game left for the main menu; false without a menu in the scene.</summary>
		bool LeaveToMenu();
	}

	/// <summary>
	/// THE END ONCE (cleanup plan 2 phase E2 step E10e, 2026-12-12; UWEndgame.PlayVictory and UWEndingUw2.Play until then):
	/// the session marks the end (UWSessionFlow.IsEnding, once - a second call does nothing), the world stands, the game's
	/// theme if its row says so, the end's cutscene, the two end screens, the credits if the game has them, then the main
	/// menu. The end stays marked until the scene goes; without a menu the clock is let go and the end ends, so the game
	/// does not go on frozen.
	/// </summary>
	public sealed class UWEndFlow
	{
		private readonly UWGameSession mOSession;
		private readonly UWEndRows mORows;
		private readonly IUWEndSeat mISeat;

		public UWEndFlow(UWGameSession pOSession, UWEndRows pORows, IUWEndSeat pISeat)
		{
			mOSession = pOSession ?? throw new ArgumentNullException(nameof(pOSession));
			mORows = pORows ?? throw new ArgumentNullException(nameof(pORows));
			mISeat = pISeat ?? throw new ArgumentNullException(nameof(pISeat));
		}

		/// <summary>Starts the end; false when it runs already.</summary>
		public bool Run()
		{
			if (!mOSession.Flow.BeginEnding())
				return false;

			mISeat.Log("[Session] The game is won: the ending.");
			mISeat.HoldClock();

			if (mORows.StartsMenuTheme)
				mISeat.MenuTheme();

			mISeat.PlayCutscene(mORows.EndCutscene, () => mISeat.PlayScreens(fAfterScreens));

			return true;
		}

		private void fAfterScreens()
		{
			if (mORows.CreditsCutscene >= 0)
				mISeat.PlayCutscene(mORows.CreditsCutscene, fLeave);
			else
				fLeave();
		}

		private void fLeave()
		{
			if (mISeat.LeaveToMenu())
				return;

			mISeat.ReleaseClock();
			mOSession.Flow.EndEnding();
		}
	}
}
