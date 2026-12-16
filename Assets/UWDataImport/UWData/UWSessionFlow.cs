namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SESSION'S FLOWS THAT TAKE THE GAME OUT OF PLAY (cleanup plan 2 phase E2 step E10b, 2026-12-12): whether a death's
	/// flow runs and whether the won game's end runs. Until E10b four statics held this beside the session - UWDeath.IsDying,
	/// UWDeathUw2.IsDying, UWEndgame.IsVictoryRunning and UWEndingUw2.IsRunning -, reset by the components' OnDestroy and
	/// by a load's SeedFrom; the tick host read them back into the session (IUWTickHost.IsDeathRunning and
	/// IsVictoryRunning). Now they are the session's: a new or loaded game starts with neither, by construction, and the
	/// session's own steps read them (the death's detection, the victory check). The flows themselves stay the games'
	/// until E10c (the death) and E10e (the end).
	/// </summary>
	public sealed class UWSessionFlow
	{
		/// <summary>A death's flow runs (the first game's from the death to the tree or the menu, the second game's final
		/// death): a second death waits, the first game's pending move waits.</summary>
		public bool IsDying { get; private set; }

		/// <summary>The won game's end runs (the first game's victory: cutscene 1 and the two screens; the second game's
		/// ending: cutscene 2, the two screens and the credits), until the main menu: the first game's death waits, the
		/// victory check finds nothing.</summary>
		public bool IsEnding { get; private set; }

		public void BeginDeath()
		{
			IsDying = true;
		}

		public void EndDeath()
		{
			IsDying = false;
		}

		/// <summary>False when the end runs already.</summary>
		public bool BeginEnding()
		{
			if (IsEnding)
				return false;

			IsEnding = true;

			return true;
		}

		public void EndEnding()
		{
			IsEnding = false;
		}
	}
}
