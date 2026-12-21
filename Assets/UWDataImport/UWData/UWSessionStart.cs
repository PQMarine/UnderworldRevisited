using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GAME'S START ON THE SESSION (cleanup plan 2 phase G step G-f4a, 2026-12-20; the front ends' TryStart, the loader's
	/// placement and the first game's character and inventory components did it until then): after the session began, the
	/// level the save names built (UWLevelBuild), the save's kin alarm back, the player on the saved spot over the floor with
	/// the saved heading, the carried things arrived in the level, and the player's vitals and inventory made. The front
	/// ends call it, then make their components and draw what it made. Every placement here is the motion core's in the
	/// original's units.
	/// </summary>
	public static class UWSessionStart
	{
		/// <summary>
		/// THE FIRST GAME'S START: from a save the level it was made on, a new character on the first level with its
		/// PLAYER.DAT's initial values; else piFallbackLevel (the front end's test start). The quest flags and game variables
		/// come from the player data (SeedFrom); the level is built; a save's kin alarm comes back, as RestoreGame calls
		/// set_creatures_from_saved_game after GetLevel (audit round 2 C7); the player stands where the data says and the
		/// carried things take their slots in this level in the order of their chain (RestoreGame, UWCarriedSlots) - then room
		/// for them if the level is full. Last the vitals begin, the inventory is made (the vitals take their numbers once it
		/// is the session's: seeding the active spells runs the status pass, which reads it) and loaded, handedness too, a new
		/// character's as well - the order the character's and the inventory's components kept until G-f4a. True when the player was placed from the data (false: the caller's
		/// test start places him).
		/// </summary>
		public static bool StartFirstGame(UWGameSession pOSession, DataImport pOData, bool pbNewCharacter, int piFallbackLevel,
			IUWLevelBuildSeat pISeat)
		{
			UWPlayerData lOPlayer = pOSession.PlayerState.Record.CharacterUw1;

			bool lbFromSave = pOData.IsSavegame && lOPlayer != null && lOPlayer.IsLoaded
				&& lOPlayer.DungeonLevel >= 1 && lOPlayer.DungeonLevel <= pOData.Levels.Count;
			bool lbNewCharacter = !lbFromSave && pbNewCharacter && lOPlayer != null;
			int liLevel = lbFromSave ? lOPlayer.DungeonLevel - 1 : lbNewCharacter ? 0 : piFallbackLevel;

			if (lbFromSave || lbNewCharacter)
				pOSession.SeedFrom(lOPlayer);

			pOSession.World.HasWorld = true;
			UWLevelBuild.Build(pOSession, pOData, liLevel, pISeat);

			// The level build cleared the kin alarm; a save brings its own back, its height from the floor of the victim's tile.
			if (lbFromSave)
			{
				UWTile lOTile = pOSession.World.CurrentLevel.GetTile(lOPlayer.AlarmTileX, lOPlayer.AlarmTileY);

				pOSession.CritterAlarm.RestoreFrom(lOPlayer, pOSession.CritterClock.Clock, lOTile != null ? lOTile.FloorHeight >> 4 : 0);
			}

			if (lbFromSave || lbNewCharacter)
			{
				// The new character exactly like a loaded one: via its tile (32/2) and the tile floor.
				PlaceAtSavedSpot(pOSession, lOPlayer.PositionX, lOPlayer.PositionY, lOPlayer.ZPosition);
				Face(pOSession, lOPlayer.Heading);

				List<UWObject> lOCarried = new List<UWObject>(lOPlayer.Equipment);

				lOCarried.AddRange(lOPlayer.Backpack);

				UWLevelChangeRules.Arrive(pOSession.World.Edit, lOPlayer.GetCarriedChain(), UWObjectLimitRules.CountObjects(lOCarried),
					lOPlayer.PositionX >> 8, lOPlayer.PositionY >> 8);

				// RestorePlayerInv ends with FixPlayerEquips - a worn curse strikes on arrival (the player host's pass).
				UWSessionPlayer.Current?.Host?.RequestStatusPass();
			}

			UWSessionPlayer lOSessionPlayer = pOSession.PlayerState;
			UWPlayerVitals lOVitals = lOSessionPlayer.BeginFirstGame(pOData);
			UWSessionWorld lOWorld = pOSession.World;
			UWInventoryModel lOInventory = lOSessionPlayer.MakeInventory(() => lOWorld.Data, () => lOWorld.CurrentLevel);

			lOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default);

			// Handedness applies to a new character too (per user, 2026-09-14: a left-hander fought with the right hand).
			if (lOPlayer != null && lOPlayer.IsLoaded)
				lOInventory.IsLeftHanded = lOPlayer.IsLeftHanded;

			// Equipment and backpack from the save game; without one the inventory stays empty.
			if (pOData.IsSavegame)
				lOInventory.LoadFromPlayerData(lOPlayer);

			return lbFromSave || lbNewCharacter;
		}

		/// <summary>
		/// THE SECOND GAME'S START: the level the record names, else the new game's; the level built; from a save the heading
		/// and the saved spot, else the new game's tile and heading (player_setup); the arena's runtime flags (npp_func,
		/// running_away) belong to the session that set them; the inventory made from the record (UWSessionInventoryUw2 - the
		/// session controller made it at the game screen's next frame until G-f4a). False when the level is missing;
		/// pbFromSave tells whether the record's spot was taken.
		/// </summary>
		public static bool StartSecondGame(UWGameSession pOSession, DataImport pOData, IUWLevelBuildSeat pISeat, out bool pbFromSave)
		{
			pbFromSave = false;

			UWArenaRulesUw2.InArenaOnArrival = false;
			UWArenaRulesUw2.RunningAway = false;

			// The second game's world runs (as the first game's HasWorld above; its front end marked it alone until cleanup
			// plan 2 G-f4c-2, before the scene's setup, which reads it too): the terrain's band sweeps only then.
			pOSession.World.IsSecondGameRunning = true;

			UWPlayerFile lOPlayer = pOSession.PlayerState.Record.FileUw2;
			int liSavedLevel = lOPlayer != null ? UWPlayerRecordUw2.Level(lOPlayer) - 1 : -1;
			int liLevel = liSavedLevel >= 0 && liSavedLevel < pOData.Levels.Count && pOData.Levels[liSavedLevel] != null
				? liSavedLevel : UWGameProfileUw2.NewGameLevel - 1;

			if (!UWLevelBuild.Build(pOSession, pOData, liLevel, pISeat))
				return false;

			if (lOPlayer != null && liSavedLevel == liLevel)
			{
				pbFromSave = true;
				Face(pOSession, UWPlayerRecordUw2.Heading(lOPlayer));

				// saved_z holds zpos times eight, as the first game's 0x58 (UWPlayerData reads it >> 3).
				PlaceAtSavedSpot(pOSession, UWPlayerRecordUw2.PositionX(lOPlayer), UWPlayerRecordUw2.PositionY(lOPlayer),
					UWPlayerRecordUw2.ZPosition(lOPlayer) >> 3);
			}
			else
			{
				Face(pOSession, UWGameProfileUw2.NewGameHeading);
				PlaceAtTile(pOSession, UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY);
			}

			UWSessionInventoryUw2.Load(pOSession, pOData, null);

			return true;
		}

		/// <summary>zpos to the motion's fine z (zpos * 8, player_setup's units).</summary>
		private const int ZPosToFineShift = 3;

		/// <summary>
		/// Places the character where the save game has it: tile in the upper byte, position within
		/// the tile in the lower byte, 256 steps per tile, as the save writes it (UWSessionSave).
		///
		/// Until 2026-09-17 a loaded game went through fPlacePlayerAtTile and stood in the TILE
		/// CENTRE, the fine position was dropped. Found in a comparison with the original in front
		/// of Drog (per user with screenshots, SAVE4 level 1, 15/36 at fine 130/251): the original
		/// stood at the far edge of the tile, ours half a tile closer, so everything looked a third
		/// larger. A new character carries 0x80, the centre, so nothing changes for it.
		///
		/// AND AT THE SAVED HEIGHT when that lies a little above the floor under the centre
		/// (per user, 2026-09-22, shrine on level 3, 28/44): the original stands the player on the
		/// HIGHEST floor under the four corners of the footprint (the motion core's tile heights, UWMotionCore;
		/// see Todo "Standing height at a step"), so one saved an eighth of a tile before a step
		/// stands ON it, at height 13 over a floor of 12. Taking the floor under the centre put the
		/// eye a whole step lower, and the capsule into the riser.
		///
		/// ANY HEIGHT ABOVE THE FLOOR SINCE 2026-11-07 (per user: saved on a bridge in the second game, loaded
		/// under it, the original on it): the original sets PN.z from saved_z as it is (uw2 game/PLAYDATA.C
		/// read_player_data), whatever is below - a bridge carries the player, nothing lets him fall. Until then
		/// only one floor step above the floor counted and anything higher was taken for a mistake in the data,
		/// so the floor won. Below the floor the floor still wins.
		///
		/// THE CORE'S SINCE G-f4a (cleanup plan 2, 2026-12-20; the loader's PlacePlayerAtSavedPosition until then).
		/// </summary>
		public static void PlaceAtSavedSpot(UWGameSession pOSession, int piPositionX, int piPositionY, int piZPosition)
		{
			int liTileX = Clamp(piPositionX >> 8, 0, UWWorldScale.TilesPerAxis - 1);
			int liTileY = Clamp(piPositionY >> 8, 0, UWWorldScale.TilesPerAxis - 1);

			int liX = (liTileX << 8) | (piPositionX & 0xFF);
			int liY = (liTileY << 8) | (piPositionY & 0xFF);

			Place(pOSession, liX, liY, Math.Max(piZPosition << ZPosToFineShift, FloorFineZ(pOSession, liX, liY)));
		}

		/// <summary>The player in the tile's centre on its floor, as player_setup puts him (a new game, a level's arrival).</summary>
		public static void PlaceAtTile(UWGameSession pOSession, int piTileX, int piTileY)
		{
			int liX = (Clamp(piTileX, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
			int liY = (Clamp(piTileY, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;

			Place(pOSession, liX, liY, FloorFineZ(pOSession, liX, liY));
		}

		/// <summary>The floor at a point in the original's units as fine z - from the tile data, interpolated on slopes
		/// (UWTileQueries.FloorHeightAt, the motion core's floor).</summary>
		public static int FloorFineZ(UWGameSession pOSession, int piX, int piY)
		{
			UWTileQueries lOQueries = pOSession.World.Queries;

			return lOQueries != null
				? UWUnits.WorldHeightToOriginal(lOQueries.FloorHeightAt(UWUnits.OriginalToWorldAxis(piX), UWUnits.OriginalToWorldAxis(piY)))
				: 0;
		}

		/// <summary>
		/// THE PLACEMENT (the session player's, G-f2): the feet's spot onto the motion, or waiting for the build; the motion's
		/// step time reset and the picture's interpolation states snapped onto it, as the body's placement did (UWPlayerMovement
		/// .PlaceAt, which only draws it since G-f4a).
		/// </summary>
		public static void Place(UWGameSession pOSession, int piX, int piY, int piFineZ)
		{
			pOSession.PlayerState.PlaceAt(piX, piY, piFineZ);

			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (lOMotion == null)
				return;

			pOSession.Movement.Stepper.ResetTime();
			pOSession.Movement.Snap(lOMotion);
		}

		/// <summary>The player faces piAngle, the original's 16-bit heading (0 north): the motion's two yaws and the picture's
		/// state before the step.</summary>
		public static void Face(UWGameSession pOSession, int piAngle)
		{
			piAngle &= 0xFFFF;
			pOSession.PlayerState.SetHeading(piAngle);

			if (pOSession.PlayerState.Motion != null)
				pOSession.Movement.SetPrevYaw(piAngle);
		}

		private static int Clamp(int piValue, int piMin, int piMax)
		{
			return piValue < piMin ? piMin : piValue > piMax ? piMax : piValue;
		}
	}
}
