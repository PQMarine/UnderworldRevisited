namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT EACH TILE'S FACES WERE LAST BUILT FROM, and which chunks a change of the tiles touches: the rebuild after a
	/// lever or a change terrain trap makes only those anew (UWLevelMeshBuilder.Build with the marks). A tile's walls
	/// hang on its neighbours' heights, so a changed tile marks the chunks of its eight neighbours too. Engine-free since
	/// cleanup plan 2, phase D2 step W12a (2026-12-02; until then UWLevelLoader.fTakeTileSignatures).
	/// </summary>
	public sealed class UWTileGeometrySignatures
	{
		/// <summary>By tile index; null before a build.</summary>
		private ulong[] mlSignatures;

		/// <summary>A build has been taken, so a later Take can tell what changed.</summary>
		public bool HasAny => mlSignatures != null;

		public void Clear()
		{
			mlSignatures = null;
		}

		/// <summary>The fields of a tile its faces and its neighbours' depend on (UWLevelMeshBuilder).</summary>
		public static ulong Of(UWTile pOTile)
		{
			if (pOTile == null)
				return 0UL;

			ulong luSignature = (ulong)pOTile.TileType;

			luSignature = (luSignature * 31UL) + pOTile.FloorHeight;
			luSignature = (luSignature * 31UL) + pOTile.CeilingHeight;
			luSignature = (luSignature * 31UL) + pOTile.Slope;
			luSignature = (luSignature * 31UL) + pOTile.TextureWall;
			luSignature = (luSignature * 31UL) + pOTile.TextureFloor;
			luSignature = (luSignature * 31UL) + pOTile.TextureCeiling;
			luSignature = (luSignature * 31UL) + (pOTile.HasDoor ? 1UL : 0UL);

			return luSignature;
		}

		/// <summary>Takes every tile's signature now; with pbChunks (indexed as UWLevelMeshBuilder.ChunkIndexOf) marks the
		/// chunks a changed tile or its neighbours lie in. False when nothing changed; true on the first take of a level,
		/// which marks nothing.</summary>
		public bool Take(UWLevel pOLevel, bool[] pbChunks)
		{
			if (pOLevel == null || pOLevel.TileData == null)
			{
				mlSignatures = null;

				return false;
			}

			bool lbFirst = mlSignatures == null || mlSignatures.Length != pOLevel.TileData.Length;
			bool lbChanged = false;

			if (lbFirst)
				mlSignatures = new ulong[pOLevel.TileData.Length];

			for (int liZ = 0; liZ < UWWorldScale.TilesPerAxis; liZ++)
			{
				for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
				{
					int liAt = new UWTilePos(liX, liZ).Index;
					ulong luNow = Of(pOLevel.TileData[liAt]);

					if (!lbFirst && luNow != mlSignatures[liAt] && pbChunks != null)
					{
						lbChanged = true;

						for (int liDz = -1; liDz <= 1; liDz++)
						{
							for (int liDx = -1; liDx <= 1; liDx++)
							{
								int liNx = liX + liDx;
								int liNz = liZ + liDz;

								if (liNx >= 0 && liNz >= 0 && liNx < UWWorldScale.TilesPerAxis && liNz < UWWorldScale.TilesPerAxis)
									pbChunks[UWLevelMeshBuilder.ChunkIndexOf(liNx, liNz)] = true;
							}
						}
					}

					mlSignatures[liAt] = luNow;
				}
			}

			return lbFirst || lbChanged;
		}
	}
}
