using System;
using System.IO;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GAME WITHOUT AN ENGINE (cleanup plan 2, phase G step G-f4c-2, 2026-12-20; D108 (a), D110 (a), D136 (a)): one
	/// object a front end drives - a game started from a save folder, a frame run with its real time and the movement's
	/// input, the lines said as events - over the session alone. The run without Unity (Tools/UWTraceRun) plays the session
	/// trace's script through it; a second front end would start here.
	///
	/// WHAT A FRAME IS: what Unity's three slots do, in their order - the clock's feed (UWSessionClockFeed: BeginFrame with
	/// the holds and the talking, the program's timer), the movement's switches and input (UWPlayerMovement's part before
	/// its step: the original motion of 16 ticks the trace runs), the attack's input (none: a script writes
	/// UWAttackFrameScript), the tick and its late part (UWGameTickDriver) with no pictures joined.
	///
	/// WITHOUT A SCENE: the world's, the traps' and the night's lines go to this facade (UWSessionWorld.Lines), the death
	/// takes the session's seat (UWSessionDeathSeat), the attack the session's strike host; a cutscene asked is the session's
	/// sequence and lasts until someone ends it (UWSessionSequence.End).
	/// </summary>
	public sealed class UWGameFacade
	{
		/// <summary>The original motion's frame length the trace runs (UWUserSettings.OriginalFrameTicks there).</summary>
		public const int OriginalFrameTicks = 16;

		/// <summary>The precision mode's core step (UWPlayerMovement's miCoreStepTicks).</summary>
		private const int SmoothStepTicks = 4;

		private readonly LineList mOLines;

		private UWGameFacade(DataImport pOData)
		{
			Data = pOData;
			Session = pOData.Session;
			mOLines = new LineList(this);
		}

		/// <summary>The game's data and the save it was started from.</summary>
		public DataImport Data { get; }

		/// <summary>The game's session, begun.</summary>
		public UWGameSession Session { get; }

		/// <summary>A line said: the message scroll's, the second game's scrolls, the night's - one list.</summary>
		public event Action<string> LineSaid;

		/// <summary>
		/// A game started from a save folder (its LEV.ARK and PLAYER.DAT): the data read, the session begun with the
		/// seed given (null: the clock's), the rules of the original with its bugs fixed (the game window's defaults, no
		/// rules file), the level the save names built at the saved spot (UWSessionStart), the first game's restore line
		/// said (to pfLineSaid, which keeps listening: LineSaid). Null with psError when the data or the save cannot be read.
		/// </summary>
		public static UWGameFacade Start(string psDataPath, string psSaveFolder, IUWGameProfile pOGame, int? piSeed, Action<string> pfLineSaid,
			out string psError)
		{
			psError = null;

			if (string.IsNullOrEmpty(psSaveFolder) || !File.Exists(Path.Combine(psSaveFolder, "LEV.ARK")))
			{
				psError = "no LEV.ARK in " + psSaveFolder;
				return null;
			}

			UWSessionRandom.FixedSeed = piSeed;

			DataImport lOData;

			try
			{
				lOData = new DataImport(psDataPath, psSaveFolder, null, pOGame);
			}
			catch (Exception lOError)
			{
				psError = lOError.GetType().Name + ": " + lOError.Message;
				return null;
			}

			UWGameFacade lOFacade = new UWGameFacade(lOData);
			UWGameSession lOSession = lOFacade.Session;

			if (pfLineSaid != null)
				lOFacade.LineSaid += pfLineSaid;

			UWClockHolds.ReleaseAll();
			UWGameSession.Begin(lOSession);
			UWProgramRun.Current.TickHost = new TickHost();
			lOSession.ApplyRulesFile(null);
			lOSession.World.Lines = lOFacade.mOLines;

			bool lbStarted = pOGame.Game == UWGame.Uw2
				? UWSessionStart.StartSecondGame(lOSession, lOData, null, out _)
				: UWSessionStart.StartFirstGame(lOSession, lOData, false, 0, null);

			if (!lbStarted || !lOSession.World.IsLevelBuilt)
			{
				psError = "the save's game did not start";
				return null;
			}

			if (pOGame.Game == UWGame.Uw1)
				lOFacade.Say(RestoreLine(lOData));

			return lOFacade;
		}

		/// <summary>The first game's line after a restore (UWFrontEndUw1): "Restoring Game", the dots, "Restore Game
		/// Complete."; empty without a save.</summary>
		public static string RestoreLine(DataImport pOData)
		{
			if (pOData == null || !pOData.IsSavegame)
				return string.Empty;

			return pOData.GetGeneralMessage(RestoringGameMessage) + ProgressDots
				+ pOData.GetGeneralMessage(RestoreGameCompleteMessage).TrimEnd('\r', '\n');
		}

		/// <summary>The dots of the first game's save and restore lines (UWHudOptions.ProgressDots).</summary>
		public const string ProgressDots = "............";

		private const int RestoringGameMessage = 167;

		private const int RestoreGameCompleteMessage = 163;

		/// <summary>
		/// One frame of pfSeconds real time: the clock's feed, the movement's switches (the original motion) and input
		/// (pIInput; null stands still), the tick and its late part. The attack reads a script's frame or nothing.
		/// </summary>
		public void Frame(float pfSeconds, IUWMovementInput pIInput)
		{
			UWGameSession lOSession = Session;

			lOSession.BeginFrame(new UWFrameInput(pfSeconds, UWClockHolds.IsHeld, UWClockHolds.IsTalking));
			UWProgramRun.Current.TimerTicks += lOSession.Clock.FrameRawTicks;

			lOSession.Movement.Switches = new UWMovementSwitches
			{
				Smooth = false,
				Modern = false,
				SmoothStepTicks = SmoothStepTicks,
				OriginalFrameTicks = OriginalFrameTicks,
				ModernRampTicks = ModernRampTicks,
				SmoothRampTicks = SmoothRampTicks,
				InputBlocked = false
			};
			lOSession.Movement.Input = pIInput ?? mOStill;

			lOSession.Attack.UseScene(null);
			lOSession.Attack.TakeNoInput();

			IUWTickHost lIHost = UWProgramRun.Current.TickHost;

			lOSession.Tick(lIHost, null);
			lOSession.LateTick(lIHost, null);
		}

		/// <summary>The game is left: the session ends, its holds go.</summary>
		public void End()
		{
			UWGameSession.End();
			Session.World.Lines = null;
		}

		/// <summary>A line into the list as the message scroll takes it (UWMessageLog.AddMessage): an empty one is dropped.</summary>
		public void Say(string psLine)
		{
			if (!string.IsNullOrEmpty(psLine))
				LineSaid?.Invoke(psLine);
		}

		/// <summary>The settings' defaults of the two ramps (UWUserData: Modern at once, Smooth 8 ticks); the original motion
		/// reads neither.</summary>
		private const int ModernRampTicks = 0;

		private const int SmoothRampTicks = 8;

		private readonly StillInput mOStill = new StillInput();

		/// <summary>No movement: no key, no walk, no turn, no jump (the devices with nothing pressed).</summary>
		private sealed class StillInput : IUWMovementInput
		{
			public bool ReadEasyMovement()
			{
				return false;
			}

			public void BuildCommand(UWPlayerMotion pOMotion, bool pbEasyHeld, UWMotionStepper pOStepper)
			{
				if (!pbEasyHeld)
					pOMotion.TurnInput = 0;
			}

			public void EndWalk()
			{
			}
		}

		/// <summary>The tick's host without a scene: the view counts as shown, the late triggers are the session's.</summary>
		private sealed class TickHost : IUWTickHost
		{
			public bool IsViewShown => true;

			public IUWLateTriggerHost LateTriggers => UWGameSession.Current != null ? UWGameSession.Current.World.Traps.LateTriggers : null;
		}

		/// <summary>
		/// THE LINES WITHOUT A SCENE: a presentation that says its lines to the facade as the message scroll takes them (a
		/// general message by its text, an empty one dropped), shows messages (the rules that only talk act), plays a cutscene
		/// as the session's sequence, runs the window's flash and the night's black on the session's black (their time holds
		/// the game, as the scene's presentation does), and draws, shakes and sounds nothing.
		/// </summary>
		private sealed class LineList : IUWPresentation
		{
			private readonly UWGameFacade mOFacade;

			public LineList(UWGameFacade pOFacade)
			{
				mOFacade = pOFacade;
			}

			public bool ShowsMessages => true;

			public void AddMessage(string psMessage)
			{
				mOFacade.Say(psMessage);
			}

			public void AddGeneralMessage(int piIndex)
			{
				string lsMessage = GetGeneralMessage(piIndex);

				if (!string.IsNullOrWhiteSpace(lsMessage))
					mOFacade.Say(lsMessage);
			}

			public string GetGeneralMessage(int piIndex)
			{
				return UWText.General(mOFacade.Data, piIndex);
			}

			public void PlaySoundAtPlayer(int piEffect, int piVolume = 0)
			{
			}

			public void ShowEffect(int piEffectObjectId, UWSpot pOAt, float pfSeconds, int piStartFrame = 0)
			{
			}

			public void ShakeScreen(int piDuration)
			{
			}

			public void FlashWindow(int piPaletteColour, float pfSeconds)
			{
				mOFacade.Session.Black.Flash(piPaletteColour, pfSeconds);
			}

			public void ShowNightBlack(float pfSeconds)
			{
				mOFacade.Session.Black.Night(pfSeconds);
			}

			public bool PlayCutscene(int piCutscene)
			{
				mOFacade.Session.Sequence.Play(piCutscene, null);

				return true;
			}

			public void ChangeMusicTheme(int piTheme)
			{
			}
		}
	}
}
