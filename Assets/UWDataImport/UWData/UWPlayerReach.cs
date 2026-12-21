namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER'S REACH, ONE SERVICE FOR BOTH GAMES (cleanup plan 2 phase E2, E7f, 2026-12-11; decision D41 (a)):
	/// InPickRange and BlockingTerrain (uw1 and uw2 ui/INTERACT.C; the rules are UWReachRules) for the use, the take,
	/// the target mode, a target spell and the close look, answered from the session alone.
	///
	/// WHERE THE PLAYER REACHES FROM is the motion core's place and feet (the player object's x, y and zpos, as the
	/// rules see the player since decision D21). Until E7f the first game measured from the body's transform with the
	/// core's feet (Interaction.fReach), the second from the feet under the camera (three callers), 8 fine units beside
	/// the core: near the reach's edge a use or a take could differ from the original's.
	///
	/// WHERE THE THING IS: its record - tile, fine place and height. A wall decal stands on the wall in the world, a
	/// door's node at its hinge, but the original reckons with the spot the thing is stored on; a creature's record is
	/// written as it walks (UWMobileObjectMotion, UWCreatureActor), so it is the measure too (until E7f the second
	/// game took a creature's node).
	///
	/// WHAT DIFFERS BY GAME: the second game's swimmer reaches lower (SwimLowering); the first game has no such term.
	/// Telekinesis lifts the distance in both (the vitals'), the pole doubles distance and height window.
	///
	/// The measure before this was the Unity side's UWReachMeasure (2026-11-26, duplication audit G10), which read the
	/// level through the loader; it keeps only the step from a scene's thing to its record.
	/// </summary>
	public static class UWPlayerReach
	{
		public enum Result
		{
			Reached,
			OutOfRange,
			Blocked
		}

		/// <summary>Telekinesis is on the session's player.</summary>
		public static bool HasTelekinesis(UWGameSession pOSession)
		{
			UWPlayerVitals lOVitals = pOSession != null ? pOSession.PlayerState.Vitals : null;

			return lOVitals != null && lOVitals.HasTelekinesis;
		}

		/// <summary>player_3duse's and mous_in_3d's test: the hand's reach (the pole's with pbPole), Telekinesis and
		/// the terrain between.</summary>
		public static Result ForUse(UWGameSession pOSession, UWObject pOThing, bool pbPole)
		{
			if (pOThing == null)
				return Result.OutOfRange;

			GridOf(pOThing, out int liX, out int liY, out int liZ);

			return ForUse(pOSession, liX, liY, liZ, pbPole);
		}

		/// <summary>The use reach to a spot on the grid (eighths of a tile, zpos).</summary>
		public static Result ForUse(UWGameSession pOSession, int piX, int piY, int piZ, bool pbPole)
		{
			return Measure(pOSession, piX, piY, piZ, UWReachRules.GetDistanceSquared(pbPole, HasTelekinesis(pOSession)), pbPole, true);
		}

		/// <summary>player_3dget's test: the bare hand's reach, which the pole does not help and Telekinesis lifts,
		/// and the terrain between. OutOfRange is "That is too far away to take.", Blocked "You cannot reach
		/// that.".</summary>
		public static Result ForTake(UWGameSession pOSession, UWObject pOThing)
		{
			if (pOThing == null)
				return Result.OutOfRange;

			GridOf(pOThing, out int liX, out int liY, out int liZ);

			return ForTake(pOSession, liX, liY, liZ);
		}

		/// <summary>The take reach to a spot on the grid.</summary>
		public static Result ForTake(UWGameSession pOSession, int piX, int piY, int piZ)
		{
			return Measure(pOSession, piX, piY, piZ, UWReachRules.GetPickupDistanceSquared(HasTelekinesis(pOSession)), false, true);
		}

		/// <summary>player_3dget's game_sprint(inrange + ...) for a measured take: -1 when reached, else the game's
		/// "That is too far away to take." out of range and "You cannot reach that." past the terrain (the first game's
		/// lines without a game).</summary>
		public static int TakeRefusalString(Result peReach, IUWObjectVariant pIGame)
		{
			switch (peReach)
			{
				case Result.Reached:
					return -1;

				case Result.Blocked:
					return pIGame != null ? pIGame.CannotReachToTakeString : UWReachRules.CannotReachMessage;

				default:
					return pIGame != null ? pIGame.TooFarToTakeString : UWReachRules.TooFarToTakeMessage;
			}
		}

		/// <summary>player_3dlook's close look: within 0x48 (UWReachRules.LookDetailDistanceSquared), the range
		/// alone, no terrain.</summary>
		public static bool IsWithinLookDetail(UWGameSession pOSession, int piX, int piY, int piZ)
		{
			return Measure(pOSession, piX, piY, piZ, UWRules.Current.Inventory.Reach.LookDetailDistanceSquared, false, false) == Result.Reached;
		}

		/// <summary>
		/// The measurement from the session's player to a spot on the grid: InPickRange with the game's swimmer, then
		/// with pbTerrain BlockingTerrain over the session's level. Out of range without a session, a motion core or
		/// a level's player.
		/// </summary>
		public static Result Measure(UWGameSession pOSession, int piTargetX, int piTargetY, int piTargetZ,
			int piDistanceSquared, bool pbUsingPole, bool pbTerrain)
		{
			if (!TryGetPlayerGrid(pOSession, out int liX, out int liY, out int liZ))
				return Result.OutOfRange;

			return Measure(pOSession.World.CurrentLevel, pOSession.Data != null ? pOSession.Data.Terrain : null,
				liX, liY, liZ, piTargetX, piTargetY, piTargetZ, piDistanceSquared, pbUsingPole, SwimLowering(pOSession), pbTerrain);
		}

		/// <summary>Positions in eighths of a tile, heights in zpos steps. piSwimLowering: what the swimmer's height
		/// window goes down by (0 in the first game).</summary>
		public static Result Measure(UWLevel pOLevel, UWTerrain pOTerrain, int piPlayerX, int piPlayerY, int piPlayerZ,
			int piTargetX, int piTargetY, int piTargetZ, int piDistanceSquared, bool pbUsingPole, int piSwimLowering, bool pbTerrain)
		{
			// The swimmer's lowering moves the height window only (dz -= swim_count >> 3), not the line the terrain is
			// walked on.
			if (!UWReachRules.CanReach(piPlayerX, piPlayerY, piPlayerZ - piSwimLowering, piTargetX, piTargetY, piTargetZ,
				piDistanceSquared, pbUsingPole))
				return Result.OutOfRange;

			if (!pbTerrain)
				return Result.Reached;

			return IsBlockedByTerrain(pOLevel, pOTerrain, piPlayerX, piPlayerY, piPlayerZ, piTargetX, piTargetY, piTargetZ,
				piDistanceSquared, pbUsingPole) ? Result.Blocked : Result.Reached;
		}

		/// <summary>The player on the grid: the motion core's place in eighths of a tile and its feet in zpos steps
		/// (UWSessionAvatar.FeetSpotOf). False without a motion core.</summary>
		public static bool TryGetPlayerGrid(UWGameSession pOSession, out int piX, out int piY, out int piZ)
		{
			UWPlayerMotion lOMotion = pOSession != null ? pOSession.PlayerState.Motion : null;

			if (lOMotion == null)
			{
				piX = 0;
				piY = 0;
				piZ = 0;

				return false;
			}

			UWSpot lOFeet = UWSessionAvatar.FeetSpotOf(lOMotion);

			piX = lOFeet.EighthsX;
			piY = lOFeet.EighthsY;
			piZ = lOFeet.ZPos;

			return true;
		}

		/// <summary>A thing by its record: tile, fine place and height.</summary>
		public static void GridOf(UWObject pOThing, out int piX, out int piY, out int piZ)
		{
			piX = UWReachRules.ToEighths(pOThing.TileX, pOThing.XPos);
			piY = UWReachRules.ToEighths(pOThing.TileY, pOThing.YPos);
			piZ = pOThing.ZPos;
		}

		/// <summary>What the swimmer's reach goes down by in the session's game: the second game's swim counter's
		/// eighth once it passes 0x50 (InPickRange, uw2 ui/INTERACT.C:154-155), nothing in the first.</summary>
		public static int SwimLowering(UWGameSession pOSession)
		{
			return pOSession != null ? SwimLoweringOf(pOSession.Game.Player, pOSession.Terrain.SwimCounter) : 0;
		}

		/// <summary>The game's swimming term of InPickRange for a swim counter.</summary>
		public static int SwimLoweringOf(IUWPlayerVariant pIPlayer, int piSwimCount)
		{
			return pIPlayer.SwimLowersReach ? UWReachRules.SwimLowering(piSwimCount) : 0;
		}

		/// <summary>BlockingTerrain over a level (UWReachRules.IsBlockedByTerrain): a tile's floor height, its terrain
		/// class and the highest bridge's z are read here. False without a level.</summary>
		public static bool IsBlockedByTerrain(UWLevel pOLevel, UWTerrain pOTerrain, int piPlayerX, int piPlayerY, int piPlayerZ,
			int piTargetX, int piTargetY, int piTargetZ, int piDistanceSquared, bool pbUsingPole)
		{
			if (pOLevel == null)
				return false;

			return UWReachRules.IsBlockedByTerrain(piPlayerX >> 3, piPlayerY >> 3, piPlayerZ,
				piTargetX >> 3, piTargetY >> 3, piTargetZ, piDistanceSquared, pbUsingPole,
				(piX, piY) =>
				{
					UWTile lOTile = pOLevel.GetTile(piX, piY);

					return lOTile != null ? (lOTile.FloorHeight >> 4) & 0xF : 0;
				},
				(piX, piY) => TerrainClassAt(pOTerrain, pOLevel.GetTile(piX, piY)),
				(piX, piY) =>
				{
					UWTile lOTile = pOLevel.GetTile(piX, piY);
					int liBridge = -1;

					if (lOTile != null && lOTile.ObjectsInTile != null)
					{
						foreach (UWObject lOObject in lOTile.ObjectsInTile)
						{
							if (lOObject != null && lOObject.ID == UWObjectIds.Bridge && lOObject.ZPos > liBridge)
								liBridge = lOObject.ZPos;
						}
					}

					return liBridge;
				});
		}

		/// <summary>A tile's terrain class for the reach: 0 normal, 1 water, 2 lava (3 ice in the second game) - the
		/// second game's floor texture class in TERRAIN.DAT (TERRAIN(t), uw2 ui/INTERACT.C:46), the first game's floor
		/// terrain's high nibble.</summary>
		public static int TerrainClassAt(UWTerrain pOTerrain, UWTile pOTile)
		{
			if (pOTile == null || pOTerrain == null)
				return 0;

			if (pOTerrain.Uw2 != null)
				return pOTerrain.Uw2.Class(pOTile.TextureFloor);

			return ((int)pOTerrain.GetFloorTerrain(pOTile.TextureFloor) & 0xFF) >> 4;
		}
	}
}
