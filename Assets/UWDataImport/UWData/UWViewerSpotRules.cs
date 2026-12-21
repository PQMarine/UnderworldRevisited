namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SPOT AHEAD OF THE PLAYER (cleanup plan 2, phase G step G-b7, 2026-12-18): go_fish (uw1 event/WORLDEV.C) and plant_seed
	/// (uw1 game/SKILLS.C) both take the player's eighth (PN.x &gt;&gt; 5, PN.y &gt;&gt; 5), move it 0x0B eighths along the
	/// facing (move_along(PlayerFacing &gt;&gt; 8, 0xB)) and ask the tile under it. The place and the facing are the motion
	/// core's (D121 (b)); until G-b7 UWFishing and UWSilverTree went 11/8 of a tile along the camera transform's forward in
	/// world units and read the tile under that point.
	/// </summary>
	public static class UWViewerSpotRules
	{
		/// <summary>move_along's distance for the fishing pole and the silver seed, in eighths.</summary>
		public const int AheadEighths = 0x0B;

		/// <summary>The eighth cell 0x0B eighths along a heading (256ths of the circle) from another.</summary>
		public static UWTilePos Ahead(UWTilePos pOFromEighth, int piHeading)
		{
			return UWAreaSpellRules.MoveAlong(pOFromEighth, piHeading & 0xFF, AheadEighths);
		}

		/// <summary>The spot ahead of the player of the motion core, and his feet's zpos (OBJ_Z(ThePlayer)); false without
		/// one.</summary>
		public static bool TryAhead(UWPlayerMotion pOMotion, out UWTilePos pOAt, out int piFeetZPos)
		{
			pOAt = new UWTilePos(-1, -1);
			piFeetZPos = 0;

			if (pOMotion == null)
				return false;

			pOAt = Ahead(new UWTilePos(pOMotion.Params.X >> 5, pOMotion.Params.Y >> 5), pOMotion.CameraYaw >> 8);
			piFeetZPos = pOMotion.FeetZPos;

			return true;
		}

		/// <summary>TryAhead for the current session's player.</summary>
		public static bool TryAheadOfSessionPlayer(out UWTilePos pOAt, out int piFeetZPos)
		{
			UWSessionPlayer lOPlayer = UWSessionPlayer.Current;

			return TryAhead(lOPlayer != null ? lOPlayer.Motion : null, out pOAt, out piFeetZPos);
		}
	}
}
