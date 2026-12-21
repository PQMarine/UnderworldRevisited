namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SAVE ON THE SESSION (cleanup plan 2 phase G step G-f4a, 2026-12-20; UWSavegameWriter with its two variants read the
	/// loader, the character, the inventory component and the terrain component until then): the place from the player's
	/// motion, the world's runtime state captured into the level data (UWWorldCapture), then the game's writer - the first
	/// game's PLAYER.DAT with the moment of the vitals, the inventory and the scene's parts (UWSavegameStore), the second
	/// game's record with its vitals and inventory (UWSaveCodec). The sound and music switches belong to the save in the
	/// original: the caller hands its options in. Null when it went well, else what failed.
	/// </summary>
	public static class UWSessionSave
	{
		public const string NoGameMessage = "No game to save.";

		public const string NoLevelMessage = "No level loaded.";

		/// <summary>The modern place moved to the nearest one the original accepts at the last save (for the caller's log).</summary>
		public static bool MovedModernSpot { get; private set; }

		public static string Write(UWGameSession pOSession, string psTarget, string psDescription, bool pbSoundEnabled, bool pbMusicEnabled)
		{
			MovedModernSpot = false;

			if (pOSession == null)
				return NoGameMessage;

			UWSessionWorld lOWorld = pOSession.World;
			DataImport lOData = lOWorld.Data;

			if (lOWorld.CurrentLevel == null || lOData == null)
				return NoLevelMessage;

			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (lOMotion == null)
				return NoGameMessage;

			int liX = lOMotion.Params.X;
			int liY = lOMotion.Params.Y;
			int liZ = lOMotion.Params.Z;

			// MODERN'S PLACE AS THE ORIGINAL ACCEPTS IT (per user 2026-11-11): the round body may stand where the original's
			// square box reaches into rock, and the original would load the player stuck there (UWPlayerMotion.OriginalSpot).
			// Only the file gets the nearest such place; the player stays.
			if (lOMotion.Modern && lOMotion.OriginalSpot(out int liSpotX, out int liSpotY, out int liSpotZ)
				&& (liSpotX != (liX & 0xFFFF) || liSpotY != (liY & 0xFFFF)))
			{
				MovedModernSpot = true;
				liX = liSpotX;
				liY = liSpotY;
				liZ = liSpotZ;
			}

			int liLevel = lOWorld.LevelIndex;
			int liHeading = lOMotion.CameraYaw;
			bool lbSecondGame = lOData.GameData != null && lOData.GameData.Profile.Game == UWGame.Uw2;

			if (lbSecondGame && psTarget == null)
				return "No savegame folder found.";

			// Creatures, doors, locks and switches have their runtime state outside the data - put them into it first.
			UWWorldCapture.CaptureLevel(lOWorld, lOWorld.Queries);

			if (!lbSecondGame)
				return UWSavegameStore.Write(lOData, psTarget, new UWSavegameStore.Snapshot
				{
					LevelIndex = liLevel,
					PositionX = liX & 0x3FFF,
					PositionY = liY & 0x3FFF,
					PositionZ = liZ & 0x3FF,
					Heading = liHeading & 0xFFFF,
					Moment = fMomentUw1(pOSession, lOData, pbSoundEnabled, pbMusicEnabled)
				}, psDescription);

			if (pOSession.PlayerState.Policy is UWPlayerPolicyUw2 lOPolicy)
				lOPolicy.WriteToRecord();

			// The inventory as it is now into the session's PLAYER.DAT (phase 3 step 3 part D).
			string lsInventoryError = UWSessionInventoryUw2.WriteInto(pOSession, pOSession.PlayerState.Record.FileUw2);

			if (lsInventoryError != null)
				return lsInventoryError;

			return UWSaveCodec.Save(pOSession, psTarget, new UWSaveCodecUw2(liLevel, liX, liY, liZ, liHeading, pbSoundEnabled,
				pbMusicEnabled), psDescription);
		}

		/// <summary>The first game's moment: the vitals, the inventory and the scene's parts; none without vitals.</summary>
		private static UWSavedStateUw1.Moment fMomentUw1(UWGameSession pOSession, DataImport pOData, bool pbSoundEnabled,
			bool pbMusicEnabled)
		{
			UWSessionPlayer lOPlayer = pOSession.PlayerState;

			if (lOPlayer.Vitals == null)
				return null;

			return new UWSavedStateUw1.Moment
			{
				Vitals = lOPlayer.Vitals,
				Inventory = lOPlayer.Inventory,
				Properties = pOData.CommonObjectProperties,
				Scene = new UWSavedStateUw1.SceneParts
				{
					Shelf = lOPlayer.RuneShelf.Selected,
					SwimCounter = pOSession.Terrain.SwimCounter,
					SoundEnabled = pbSoundEnabled,
					MusicEnabled = pbMusicEnabled,
					CritterClock = pOSession.CritterClock.Clock
				}
			};
		}
	}
}
