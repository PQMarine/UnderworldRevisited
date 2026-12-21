namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FISHING POLE (go_fish, UnderworldExhumed event/WORLDEV.C, read 2026-10-15), both games: the spot 0x0B eighths
	/// ahead (UWViewerSpotRules) must lie on a tile that is not solid, whose floor is water and not above the player's
	/// feet; then a bite (the game's IUWTrapVariant.Bites; the first game one in five), the fish (0xB6, quality 0x3F) if it
	/// can be carried. The whole cast is the core's since phase G step G-b7 (2026-12-18); the hosts give the fish and say
	/// the line. Until then UWFishing found the tile from the camera transform and compared the floor under the player.
	/// </summary>
	public static class UWFishingRules
	{
		public const int FishObjectId = 0xB6;

		/// <summary>What UseMagic writes onto the caught fish after place_new: 0x3F (USEITEMS.C).</summary>
		public const int CaughtFishQuality = UWObjectIds.MaxQuality;

		/// <summary>The cast's four ends, in go_fish's order.</summary>
		public enum CastOutcome
		{
			NotThere,
			NoLuck,
			GetsAway,
			Caught
		}

		/// <summary>
		/// go_fish's place: the tile under the eighth cell is not solid, its floor is water (TERRAIN.DAT) and low enough for
		/// the feet's zpos (WaterLowEnough with zpos &gt;&gt; 3 against the tile's height).
		/// </summary>
		public static bool WaterAt(DataImport pOData, UWLevel pOLevel, UWTilePos pOEighth, int piFeetZPos)
		{
			UWTile lOTile = pOLevel != null && pOEighth.X >= 0 && pOEighth.Y >= 0 ? pOLevel.GetTile(pOEighth.X >> 3, pOEighth.Y >> 3) : null;

			if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return false;

			if (pOData == null || pOData.Terrain == null || !pOData.Terrain.IsWaterFloor(lOTile.TextureFloor))
				return false;

			return WaterLowEnough(piFeetZPos >> 3, lOTile.FloorHeight >> 4);
		}

		/// <summary>go_fish's place for the session's player: the water 0x0B eighths ahead of him.</summary>
		public static bool CanFishAhead(IUWWorld pOWorld)
		{
			return pOWorld != null && UWViewerSpotRules.TryAheadOfSessionPlayer(out UWTilePos lOAt, out int liFeetZPos)
				&& WaterAt(pOWorld.Data, pOWorld.Level, lOAt, liFeetZPos);
		}

		/// <summary>
		/// go_fish: the place, the bite (by the Track skill where the game asks it), the fish if it can be carried; pOFish is
		/// the caught fish, not yet given (the hosts give it: the first game to the pointer, else the pack, else the feet;
		/// the second onto the empty pointer).
		/// </summary>
		public static CastOutcome Cast(IUWWorld pOWorld, UWInventoryModel pOInventory, int piTrackSkill, out UWObject pOFish)
		{
			pOFish = null;

			if (!CanFishAhead(pOWorld))
				return CastOutcome.NotThere;

			if (!pOWorld.Session.Game.Traps.Bites(piTrackSkill))
				return CastOutcome.NoLuck;

			UWObject lOFish = CreateFish(pOWorld.Data);

			if (lOFish == null || pOInventory == null || !pOInventory.CanCarry(lOFish))
				return CastOutcome.GetsAway;

			pOFish = lOFish;

			return CastOutcome.Caught;
		}

		/// <summary>The caught fish, 0xB6 of quality 0x3F (both games): CreateObj's fresh object with its picture, and the
		/// catch's own quality (UseMagic sets 0x3F on the fish place_new made, USEITEMS.C, read 2026-10-12).</summary>
		public static UWObject CreateFish(DataImport pOData)
		{
			if (pOData == null)
				return null;

			UWObject lOFish = UWObjectFactory.Create(FishObjectId, pOData, UWObjectFactory.Unset, CaughtFishQuality);

			if (lOFish != null)
				lOFish.WasSpawned = true;

			return lOFish;
		}

		/// <summary>The first game's line for the cast (block 1 in our export numbering, the original's 0x63 to 0x66).</summary>
		public static int GeneralLineUw1(CastOutcome peOutcome)
		{
			switch (peOutcome)
			{
				case CastOutcome.Caught: return 100;
				case CastOutcome.NoLuck: return 101;
				case CastOutcome.NotThere: return 102;
				default: return 103;
			}
		}

		/// <summary>The second game's line for the cast (block 1, UWToolRulesUw2).</summary>
		public static int LineUw2(CastOutcome peOutcome)
		{
			switch (peOutcome)
			{
				case CastOutcome.Caught: return UWToolRulesUw2.FishCaughtString;
				case CastOutcome.NoLuck: return UWToolRulesUw2.FishNoLuckString;
				case CastOutcome.NotThere: return UWToolRulesUw2.FishNotThereString;
				default: return UWToolRulesUw2.FishGetsAwayString;
			}
		}

		/// <summary>
		/// Whether the water's floor lies low enough: go_fish refuses with "You cannot fish there."
		/// when (player zpos &gt;&gt; 3) &lt;= (uint16)(water height - 1), so the player's height
		/// step must be at least the water's - the water may not lie above the player. Until
		/// 2026-10-15 ours let it lie up to two steps above (the reference's rule; reference audit
		/// round 2, A49).
		///
		/// WATER OF HEIGHT 0 REFUSES EVERY CAST: the comparison is unsigned, 0 - 1 is 0xFFFF. Per
		/// user in the original 2026-10-17 (audit round 2 B8, level 1 at 7/7 facing the channel at
		/// 6/7): "You cannot fish there." every time; up a slope in higher water it worked, while
		/// swimming too. Until then ours let water of height 0 be fished.
		/// </summary>
		public static bool WaterLowEnough(int piPlayerHeightSteps, int piWaterHeightSteps)
		{
			return piPlayerHeightSteps > (ushort)(piWaterHeightSteps - 1);
		}
	}
}
