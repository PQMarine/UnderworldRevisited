namespace UWDataImport.UWData
{
	/// <summary>
	/// THE COMPASS TURNING TOWARDS ITS GOAL, BOTH GAMES' (cleanup plan 2 phase B step 11, cluster 16, 2026-11-29):
	/// adjust_compass of uw1 and uw2 ui/PANELS.C - the view's step (or a frozen one) is only the goal; the face and the
	/// needle follow it one of sixteen steps the short way on each slow update, so a quick turn or a teleport swings the
	/// needle round. Until then the first game's classic compass (UWHudCompass, cleanup plan 2 U10, 2026-11-27) and the
	/// second game's (UWGameScreenUw2.fUpdateCompass) each carried the same loop. On the game clock: held, it stands.
	/// What differs stays with the callers - the goal (the first game's frozen Void step, the second game's still world)
	/// and how the step is drawn.
	/// </summary>
	public sealed class UWCompassTurn
	{
		/// <summary>The compass's steps, a full turn.</summary>
		public const int Steps = 16;

		/// <summary>The step shown, -1 before the first update (it starts on its goal).</summary>
		public int Shown { get; private set; } = -1;

		/// <summary>The time towards the next step.</summary>
		private float mfTime;

		/// <summary>One update with the game clock's seconds since the last: the step shown afterwards. Steps by
		/// pfStepSeconds while it is not on its goal; on the goal the time starts again.</summary>
		public int Advance(int piGoal, float pfDeltaSeconds, float pfStepSeconds)
		{
			int liStep = Shown < 0 ? piGoal : Shown;

			mfTime += pfDeltaSeconds;

			if (liStep == piGoal)
				mfTime = 0f;

			while (liStep != piGoal && mfTime >= pfStepSeconds)
			{
				mfTime -= pfStepSeconds;

				int liAhead = (piGoal - liStep + Steps) & (Steps - 1);

				liStep = (liStep + (liAhead <= Steps / 2 ? 1 : -1) + Steps) & (Steps - 1);
			}

			Shown = liStep;

			return liStep;
		}
	}
}
