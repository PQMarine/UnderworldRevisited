namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PICTURE'S SIDE OF A LEVEL BUILD (cleanup plan 2 phase G step G-f4a, 2026-12-20): the level loader, or nothing in a run
	/// without pictures. Called at the build's points where the loader did its picture work until then.
	/// </summary>
	public interface IUWLevelBuildSeat
	{
		/// <summary>The level is entered: the scene's world becomes the core world's seat, the old level's pictures go.</summary>
		void Entered();

		/// <summary>The session's motion cores for the level: the picture's presentation, scene and modern motor go onto them.</summary>
		void MotionMade(UWSessionMotion pOMotion);

		/// <summary>The level's creatures, bodies and doors are made: the geometry and the pictures, bound to what the core made.</summary>
		void Draw();
	}

	/// <summary>
	/// THE LEVEL BUILD (cleanup plan 2 phase G step G-f4a, 2026-12-20; the order was UWLevelLoader.BuildCurrentLevel's and
	/// fSpawnObjects', mixed with the meshes, until then): the original's full refresh of a level (editchng(0x7FFE): the
	/// game's start, ChangeLevel) on the session - the victory check flagged, the creatures' alarm reset, the level entered,
	/// the motion cores made, the flights of the level left forgotten, the automap ensured, the doors in mid-motion
	/// finished, the maze navigation followed, the level built (the player's motion, the creatures in the build's walk, the
	/// bodies, the doors), the pictures drawn, the level cleared after Armageddon (the record's bit, both games), the level's
	/// flights resumed.
	/// </summary>
	public static class UWLevelBuild
	{
		/// <summary>The level piIndex (zero-based) of the session's data built; false when there is no such level.</summary>
		public static bool Build(UWGameSession pOSession, DataImport pOData, int piIndex, IUWLevelBuildSeat pISeat)
		{
			if (pOSession == null || pOData == null || pOData.Levels == null || piIndex < 0 || piIndex >= pOData.Levels.Count
				|| pOData.Levels[piIndex] == null)
				return false;

			UWLevel lOLevel = pOData.Levels[piIndex];
			UWSessionWorld lOWorld = pOSession.World;

			// A world's build is the original's full refresh: the victory check runs at the next frame's start (phase E step
			// E4b-8).
			pOSession.FlagVictoryCheck();
			pOSession.ResetCritterServices();

			// The carried objects take their numbers from this level (UWCarriedSlots); the world's edit, placement and core
			// world are made from the level with the data.
			lOWorld.EnterLevel(piIndex, lOLevel, pOData);
			pISeat?.Entered();

			// The flights of the level left stay in its data (UWLevel.InFlight) and are not stepped any more (2026-10-19).
			UWSessionMotion lOMotion = lOWorld.MakeMotion(pOSession, pOData);

			pISeat?.MotionMade(lOMotion);
			lOMotion.ForgetFlights();

			// Entering means: the level has an automap (UWLevel.EnsureAutomap).
			lOLevel.EnsureAutomap();

			// A door the level data holds in the middle of its motion ends as the original's first animation step ends it (the
			// second game's Academy, level 41, ships a closing portcullis so).
			UWDoorRules.FinishMovingDoors(lOLevel);

			// Before the pictures, so that the recoloured tiles are drawn right away.
			lOWorld.FollowMazeNavigation();

			// THE LEVEL IS THE CORE'S (G-f1): the build is a fact of the session's world, and the creatures, the things' bodies
			// and the doors are made from the level data before any picture.
			lOWorld.IsLevelBuilt = true;
			fMakePlayerMotion(pOSession, pOData, lOMotion);
			lOWorld.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties,
				pOData.GameData != null && pOData.GameData.Profile.Game == UWGame.Uw2 ? UWGame.Uw2 : UWGame.Uw1, lOWorld.Creatures, pOSession);
			lOWorld.Bodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);
			lOWorld.Doors.BuildFrom(lOLevel, lOWorld.Bodies, lOWorld.DoorHost);

			pISeat?.Draw();

			// After Armageddon every level is empty, even one never entered: cleared after the build, when the tile lists are
			// complete. The record's bit in both games (the first game's loader flag until G-f4a).
			if (UWPlayerRecord.IsArmageddon(pOSession.PlayerState.Record.File))
				WipeLevel(pOSession);

			// The things in flight of the level data fly on - a save's, or the ones left in the air (2026-10-19).
			lOMotion.Missiles.ResumeFlights(lOLevel);

			return true;
		}

		/// <summary>Everything of the level gone (Armageddon): the flights end, the tile lists and their slots are emptied
		/// (UWWorldEdit.WipeAll); the pictures follow the edit's LevelCleared.</summary>
		public static void WipeLevel(UWGameSession pOSession)
		{
			UWSessionMotion lOMotion = pOSession.World.Motion;

			if (lOMotion != null)
				lOMotion.EndAllFlights();

			UWWorldEdit lOEdit = pOSession.World.Edit;

			if (lOEdit != null)
				lOEdit.WipeAll();
		}

		/// <summary>
		/// THE PLAYER'S MOTION BY THE BUILD (G-f2): the session's player gets its motion on the level's motion world (a level
		/// change on the same world keeps it), with the walk through peaceful people (UWCreaturePass) and the second game's
		/// floor terrain words for the ice and the currents (UWPlayerMotion.TerrainWordAt).
		/// </summary>
		private static void fMakePlayerMotion(UWGameSession pOSession, DataImport pOData, UWSessionMotion pOMotion)
		{
			UWSessionPlayer lOPlayer = pOSession.PlayerState;

			if (pOMotion == null || !lOPlayer.MakeMotion(pOMotion, pOData.CommonObjectProperties))
				return;

			UWPlayerMotion lOMotion = lOPlayer.Motion;

			lOMotion.PassesThrough = pOMotion.PassesThrough;

			UWTerrainUw2 lOUw2 = pOData.Terrain != null ? pOData.Terrain.Uw2 : null;

			if (lOUw2 != null)
			{
				UWSessionWorld lOWorld = pOSession.World;

				lOMotion.TerrainWordAt = (piX, piY) =>
				{
					UWTile lOTile = lOWorld.CurrentLevel != null ? lOWorld.CurrentLevel.GetTile(piX, piY) : null;

					return lOTile != null ? lOUw2.Word(lOTile.TextureFloor) : 0;
				};
			}
		}
	}
}
