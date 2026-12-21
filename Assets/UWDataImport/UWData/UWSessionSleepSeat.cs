namespace UWDataImport.UWData
{
	/// <summary>The scene's part of a night (G-f4c-1): the lines, punt_void with the pointer and the scroll, the music, the
	/// dream's picture. Null without a scene: the night runs on the core's own seat.</summary>
	public interface IUWNightScene
	{
		/// <summary>Where the night's lines go: the first game's interaction, the second game's sleep scroll.</summary>
		IUWPresentation NightLines { get; }

		/// <summary>punt_void with the scene's pointer, scroll and music director.</summary>
		void WakeFromVoid();

		/// <summary>The world's first walking theme as the night begins and a walking theme by chance on waking.</summary>
		void WakingMusic();

		/// <summary>The dream's picture: the session's sequence shown (it is already playing on the core).</summary>
		void ShowDream(int piCutscene);
	}

	/// <summary>
	/// THE NIGHT'S SEAT OF THE SESSION (cleanup plan 2, phase G step G-f4c-1, 2026-12-20; IUWSleepSeat): what
	/// UWSleepRules.Night asks of the game, answered by the session - the log, the second game's schedules and record, the
	/// dream as the session's sequence (UWSessionSequence) - with the scene's part (IUWNightScene) for the pictures, the
	/// music and the Void's pointer. Without a scene the night still runs: punt_void with a silent host, no music, the dream
	/// a sequence that the run ends. Until G-f4c-1 the scene's UWSleepSeat was the whole seat.
	/// </summary>
	public sealed class UWSessionSleepSeat : IUWSleepSeat
	{
		private readonly UWGameSession mOSession;

		public UWSessionSleepSeat(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		private IUWNightScene fScene => mOSession.World.Scene != null ? mOSession.World.Scene.NightScene : null;

		public void WakeFromVoid()
		{
			IUWNightScene lIScene = fScene;

			if (lIScene != null)
			{
				lIScene.WakeFromVoid();

				return;
			}

			UWVoidRulesUw2.PuntVoid(UWPlayerStore.CurrentFileUw2, mOSession.World.LevelWorld, new SilentVoidHost(mOSession), out _);
		}

		public void Log(string psLine)
		{
			UWLog.Info(psLine);
		}

		public void RunSchedules()
		{
			UWSessionScheduleHost.RunAll(mOSession);
		}

		public void WakingMusic()
		{
			fScene?.WakingMusic();
		}

		/// <summary>At once: the record is what comes back before the next tick.</summary>
		public void WriteRecord()
		{
			UWPlayerPolicyUw2.Current?.WriteToRecord();
		}

		/// <summary>The session's sequence plays the dream, shown or not.</summary>
		public bool CanShowDreams => true;

		/// <summary>The night's black ends and the dream takes its place (the original's full-screen cutscene covers the
		/// faded view).</summary>
		public void ShowDream(int piCutscene)
		{
			mOSession.Black.EndNight();
			mOSession.Sequence.Play(piCutscene, null);
			fScene?.ShowDream(piCutscene);
		}

		/// <summary>punt_void without a scene: no pointer, the line to the world's presentation, no music.</summary>
		private sealed class SilentVoidHost : IUWVoidHost
		{
			private readonly UWGameSession mOSession;

			public SilentVoidHost(UWGameSession pOSession)
			{
				mOSession = pOSession;
			}

			public void DropCursorThing()
			{
			}

			public void Say(string psLine)
			{
				IUWWorld lIWorld = mOSession.World.LevelWorld;

				if (lIWorld != null && lIWorld.Presentation != null)
					lIWorld.Presentation.AddMessage(psLine);
			}

			public IUWMusicDirector Music => null;
		}
	}

	/// <summary>
	/// THE NIGHT FROM THE SESSION (G-f4c-1): UWSleepRules.Night over the session's world, vitals and seat, the lines to the
	/// presentation given (an item's use hands its interaction's) or to the scene's night lines, silent without both. The
	/// scene's UWSleep.Sleep and UWSleepUw2 made it each with its own seat until then.
	/// </summary>
	public static class UWSessionSleep
	{
		public static bool Night(UWGameSession pOSession, IUWPresentation pOLines, bool pbPassedOut, bool pbBedroll, bool pbBed)
		{
			if (pOSession == null || pOSession.World.LevelWorld == null)
				return false;

			UWPlayerVitals lOVitals = pOSession.PlayerState != null ? pOSession.PlayerState.Vitals : null;

			if (lOVitals == null)
				return false;

			// The second game's night refuses while one runs.
			if (pOSession.Game.Game == UWGame.Uw2 && UWClockHolds.IsHeldBy(UWClockHolds.NightHold))
				return false;

			IUWNightScene lIScene = pOSession.World.Scene != null ? pOSession.World.Scene.NightScene : null;
			IUWPresentation lOLines = pOLines ?? (lIScene != null ? lIScene.NightLines : pOSession.World.Lines) ?? UWSilentPresentation.Of(null);
			IUWWorld lINight = UWScopedWorld.With(pOSession.World.LevelWorld, lOLines);

			return UWSleepRules.Night(lOVitals, UWWorldLevels.NumberOr(pOSession.World.LevelWorld, 1), lINight,
				pOSession.World.SleepSeat, pbPassedOut, pbBedroll, pbBed);
		}
	}
}
