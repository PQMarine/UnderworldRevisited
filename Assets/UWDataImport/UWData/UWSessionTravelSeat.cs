using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SCENE'S PART OF A LEVEL CHANGE (cleanup plan 2, phase G step G-f4b, 2026-12-20): the pictures' seat of the build,
	/// the pictures drawn after it, the body drawn where the motion stands, the music and the attack's and the use-on mode's
	/// end on the game's screen. The Unity side's level loader answers it; the self-check has none.
	/// </summary>
	public interface IUWTravelScene
	{
		/// <summary>The pictures' seat of a level's build (UWLevelBuild).</summary>
		IUWLevelBuildSeat BuildSeat { get; }

		/// <summary>The level built: the render path's refresh (its material swap remembers the level number).</summary>
		void LevelBuilt();

		/// <summary>The body drawn where the session's motion stands and faces, after a placement or a turn.</summary>
		void PlayerMoved();

		/// <summary>The level's load as the music hears it (IUWMusicDirector.LevelChanged).</summary>
		void LevelMusic();

		/// <summary>ChangeLevel's clear_fight_state and the use-on mode's end: each game's attack, the one use-on mode.</summary>
		void EndFightAndUseOn();
	}

	/// <summary>
	/// THE TRAVEL'S SEAT ON THE SESSION (cleanup plan 2, phase G step G-f4b, 2026-12-20): what the request and the move ask of
	/// the game's world (IUWTravelSeat) from the session alone - the level's world, its edit and the schedules' trap host,
	/// the capture and the build (UWLevelBuild), the carried chain, the player's place, heading, setup, ceiling drop and
	/// raise (UWSessionStart's placement and the motion's fall), the schedules' catch-up, the black with the clock held, the
	/// arrival search (UWArrivalRules over the placement's arrival core) and the talk after the arena run; the pictures,
	/// the music and the screen's fight through the scene (IUWTravelScene). Until G-f4b the level loader was the seat and
	/// answered every row with its own wrappers.
	/// </summary>
	public sealed class UWSessionTravelSeat : IUWTravelSeat
	{
		private readonly UWGameSession mOSession;

		/// <summary>player_setup's ceiling for a falling arrival: 1000 in fine z, 125 in zpos.</summary>
		private const int TeleportCeilingZPos = 1000 >> 3;

		/// <summary>zpos to the motion's fine z (zpos * 8, player_setup's units).</summary>
		private const int ZPosToFineShift = 3;

		public UWSessionTravelSeat(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		private UWSessionWorld fWorld => mOSession.World;

		private IUWTravelScene fScene => fWorld.Scene != null ? fWorld.Scene.TravelScene : null;

		private DataImport fData => fWorld.Data;

		// ------------------------------------------------- The arrival

		/// <summary>find_good_x_and_y over the current level (UWArrivalRules): pbClear is the second pass, which removes
		/// from every tile it tries what UWArrivalRules.IsClearedForArrival names.</summary>
		public bool FindArrivalTile(int piTileX, int piTileY, bool pbClear, out int piFoundX, out int piFoundY)
		{
			piFoundX = piTileX;
			piFoundY = piTileY;

			UWLevel lOLevel = fWorld.CurrentLevel;
			UWWorldPlacement lOPlacement = lOLevel != null ? fWorld.Placement : null;
			UWMotionCore lOArrivalCore = lOPlacement != null ? lOPlacement.ArrivalCore : null;
			UWCommonObjectProperties lOProperties = fData != null ? fData.CommonObjectProperties : null;

			if (lOArrivalCore == null)
				return false;

			Action<int, int> lfClear = null;

			if (pbClear)
			{
				lfClear = (piX, piY) =>
				{
					UWTile lOTile = lOLevel.GetTile(piX, piY);

					if (lOTile == null || lOTile.ObjectsInTile == null)
						return;

					foreach (UWObject lOObject in new List<UWObject>(lOTile.ObjectsInTile))
					{
						if (UWArrivalRules.IsClearedForArrival(lOObject, lOProperties))
							fWorld.OwnWorld.Remove(lOObject);
					}
				};
			}

			return UWArrivalRules.FindGoodXAndY(piTileX, piTileY,
				(piX, piY) =>
				{
					UWTile lOTile = lOLevel.GetTile(piX, piY);

					return lOTile != null ? lOTile.TileType : UWTile.TileTypeEnum.solid;
				},
				(piX, piY) => UWArrivalRules.AdventurerFits(lOArrivalCore, lOLevel.GetTile(piX, piY), piX, piY),
				lfClear, out piFoundX, out piFoundY);
		}

		/// <summary>arena_player_runs' talk, through the schedules' trap host (the second game's).</summary>
		public void TalkAfterRun(UWNpc pOFighter)
		{
			IUWTrapHost lIHost = Traps;

			if (pOFighter != null && lIHost != null)
				lIHost.TalkTo(pOFighter);
		}

		// ------------------------------------------------- The carrying out's rows (E8b)

		public IUWWorld World => fWorld.LevelWorld;

		public UWWorldEdit Edit => fWorld.Edit;

		public IUWTrapHost Traps
		{
			get
			{
				IUWScheduleHost lIHost = UWSessionScheduleHost.For(mOSession);

				return lIHost != null ? lIHost.Traps : null;
			}
		}

		public bool HasLevel(int piLevel)
		{
			return fData != null && piLevel >= 1 && piLevel <= fData.Levels.Count && fData.Levels[piLevel - 1] != null;
		}

		/// <summary>The level in play into its data before it is left (UWWorldCapture.CaptureLevel).</summary>
		public void CaptureLevel()
		{
			if (fWorld.CurrentLevel != null)
				UWWorldCapture.CaptureLevel(fWorld, fWorld.Queries);
		}

		/// <summary>The level (1-based) built over the scene's pictures' seat, then the scene's refresh.</summary>
		public void BuildLevel(int piLevel)
		{
			IUWTravelScene lIScene = fScene;

			UWLevelBuild.Build(mOSession, fData, piLevel - 1, lIScene != null ? lIScene.BuildSeat : null);

			lIScene?.LevelBuilt();
		}

		public IList<UWObject> CarriedChain()
		{
			UWInventoryModel lOModel = mOSession.PlayerState.Inventory;

			return lOModel != null ? lOModel.CarriedRoots() : new List<UWObject>();
		}

		public int CarriedObjectCount() => fWorld.CarriedObjectCount();

		/// <summary>The tile's centre, as player_setup puts him. Until 2026-10-17 a landing on a tile with a trigger to a
		/// teleport was set 16 units away from it (2026-08-23); no teleport of the original data lands on such a tile (all
		/// 60 checked), and the user's comparison of the level 1 -> 2 stairs (35/20) showed the same spot in both (audit
		/// round 2 C8).</summary>
		public void PlacePlayer(int piTileX, int piTileY)
		{
			UWSessionStart.PlaceAtTile(mOSession, piTileX, piTileY);
			fScene?.PlayerMoved();
		}

		public void SetHeading(int piHeading)
		{
			UWSessionStart.Face(mOSession, piHeading);
			fScene?.PlayerMoved();
		}

		/// <summary>player_setup (UWMobileWorld.PlayerSetUp). The first game follows no plates, there the word waits unread.</summary>
		public void PlayerSetUp()
		{
			UWSessionMotion lOMotion = fWorld.Motion;

			if (lOMotion != null)
				lOMotion.Mobile.PlayerSetUp();
		}

		/// <summary>player_setup with how 0: near the ceiling, 1000 less the player's height in fine z (zpos * 8), when that
		/// is above where he stands.</summary>
		public void DropFromCeiling(int piTileX, int piTileY)
		{
			if (fData == null || fData.CommonObjectProperties == null
				|| !fData.CommonObjectProperties.TryGet(UWObjectIds.LastCreature, out UWCommonObjectProperties.Entry lOPlayerProperties))
				return;

			fRaiseAndFall(piTileX, piTileY, TeleportCeilingZPos - lOPlayerProperties.Height);
		}

		/// <summary>The Void's return to a bridge (UWTravelTarget.HasArrivalZPos): at the tile's centre at that height when
		/// it is above the floor there, then falling onto what holds him.</summary>
		public void RaisePlayerTo(int piTileX, int piTileY, int piZPos)
		{
			fRaiseAndFall(piTileX, piTileY, piZPos);
		}

		/// <summary>The ceiling drop's and the Void raise's one way (G-c2): the core puts him at the tile's centre at that
		/// zpos when it is above the floor there, then he falls.</summary>
		private void fRaiseAndFall(int piTileX, int piTileY, int piZPos)
		{
			int liX = (Clamp(piTileX, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
			int liY = (Clamp(piTileY, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
			int liHigh = piZPos << ZPosToFineShift;

			if (liHigh <= UWSessionStart.FloorFineZ(mOSession, liX, liY))
				return;

			UWSessionStart.Place(mOSession, liX, liY, liHigh);

			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;

			if (lOMotion != null)
				lOMotion.StartFall();

			fScene?.PlayerMoved();
		}

		/// <summary>ChangeLevel's Sched_SetAllClocks (the second game's).</summary>
		public void CatchUpSchedules()
		{
			UWSessionScheduleHost.RunAll(mOSession);
		}

		public void LevelMusic()
		{
			fScene?.LevelMusic();
		}

		/// <summary>
		/// The move's black (E8c): the view black's blink (UWViewBlack, one for both games since E10a) with the clock held
		/// from the fade's start to its end (UWClockHolds.TravelHold, D44). False when the view is black already: nothing
		/// held.
		/// </summary>
		public bool Black(Action pfAtBlack, Action pfAtEnd)
		{
			Action lfEnd = () =>
			{
				UWClockHolds.Release(UWClockHolds.TravelHold);
				pfAtEnd?.Invoke();
			};

			bool lbShown = mOSession.Black.Blink(pfAtBlack, lfEnd);

			if (lbShown)
				UWClockHolds.Hold(UWClockHolds.TravelHold);

			return lbShown;
		}

		/// <summary>Another blink holds the view's black - the move waits (UWViewBlack.IsBusy).</summary>
		public bool BlackBusy => mOSession.Black.IsBusy;

		public void EndFightAndUseOn()
		{
			fScene?.EndFightAndUseOn();
		}

		private static int Clamp(int piValue, int piMin, int piMax)
		{
			return piValue < piMin ? piMin : piValue > piMax ? piMax : piValue;
		}
	}
}
