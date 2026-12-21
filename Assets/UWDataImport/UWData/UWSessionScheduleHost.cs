namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S SCHEDULES' HOST ON THE SESSION (cleanup plan 2, phase G step G-f4b, 2026-12-20; the scene's
	/// UWScheduleHostUw2 until then, which read the level loader; UW2 plan G6 part 1, 2026-11-16): what UWScheduleRulesUw2
	/// asks of the game (IUWScheduleHost) and the moments the original brings them up to date - after a conversation
	/// (free_converse), a level change (ChangeLevel), passing time (pass_time) and on the day clock's step (duration_check's
	/// hour). The schedules themselves are the session's (UWScheduleBookUw2.Of).
	/// </summary>
	public sealed class UWSessionScheduleHost : IUWScheduleHost
	{
		private readonly UWGameSession mOSession;

		private readonly UWObject mOTalkingTo;

		private IUWTrapHost mITraps;

		private UWSessionScheduleHost(UWGameSession pOSession, UWObject pOTalkingTo)
		{
			mOSession = pOSession;
			mOTalkingTo = pOTalkingTo;
		}

		/// <summary>A host for the castle hacks (36, 37) fired from a trap; null outside the second game's session.</summary>
		public static UWSessionScheduleHost For(UWGameSession pOSession)
		{
			return fCanRun(pOSession) ? new UWSessionScheduleHost(pOSession, null) : null;
		}

		/// <summary>Sched_SetAllClocks(1): every schedule up to date for the current level. pOTalkingTo: the partner of the
		/// conversation that just ended, whom a kill row spares.</summary>
		public static void RunAll(UWGameSession pOSession, UWObject pOTalkingTo = null)
		{
			UWScheduleBookUw2 lOBook = UWScheduleBookUw2.Of(pOSession);

			if (lOBook == null || !fCanRun(pOSession))
				return;

			int liError = UWScheduleRulesUw2.SetAllClocks(lOBook, new UWSessionScheduleHost(pOSession, pOTalkingTo));

			if (liError != 0)
				UWLog.Info("[Session] The schedules stopped with " + liError + ".");
		}

		/// <summary>duration_check's hour: block 0 after X clock 0 stepped on.</summary>
		public static void StepDay(UWGameSession pOSession)
		{
			UWScheduleBookUw2 lOBook = UWScheduleBookUw2.Of(pOSession);

			if (lOBook != null && fCanRun(pOSession))
				UWScheduleRulesUw2.StepDay(lOBook, new UWSessionScheduleHost(pOSession, null));
		}

		private static bool fCanRun(UWGameSession pOSession)
		{
			return pOSession != null && pOSession.Game.Game == UWGame.Uw2 && pOSession.World.CurrentLevel != null
				&& pOSession.World.LevelWorld != null && UWPlayerStore.CurrentFileUw2 != null;
		}

		// ------------------------------------------------- IUWScheduleHost

		public UWPlayerFile Record => UWPlayerStore.CurrentFileUw2;

		public int LevelNumber => mOSession.World.LevelIndex + 1;

		public IUWWorld World => mOSession.World.LevelWorld;

		public IUWTrapHost Traps => mITraps ?? (mITraps = mOSession.World.Traps.ForSchedules());

		public UWObjectClassProperties Properties => mOSession.World.Data != null ? mOSession.World.Data.ObjectClassProperties : null;

		public UWObject TalkingTo => mOTalkingTo;

		public int PlayerX8
		{
			get
			{
				UWSpot lOSpot = World.Player.FeetSpot;

				return (lOSpot.Tile.X << 3) + lOSpot.FineX;
			}
		}

		public int PlayerY8
		{
			get
			{
				UWSpot lOSpot = World.Player.FeetSpot;

				return (lOSpot.Tile.Y << 3) + lOSpot.FineY;
			}
		}

		public int PlayerFacingEighth => (UWHeadings.DegreesToHeadingByte(World.Player.ViewYawDegrees) >> 5) & 7;
	}
}
