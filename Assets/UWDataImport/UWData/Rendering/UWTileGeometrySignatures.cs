#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT EACH TILE'S FACES WERE LAST BUILT FROM, and which chunks a change of the tiles touches: the rebuild after a
    /// lever or a change terrain trap makes only those anew (UWLevelMeshBuilder.Build with the marks). A tile's walls
    /// hang on its neighbours' heights, so a changed tile marks the chunks of its eight neighbours too. Engine-free.
    /// </summary>
    public sealed class UWTileGeometrySignatures
    {
        /// <summary>By tile index; null before a build.</summary>
        private ulong[]? _signatures;

        /// <summary>A build has been taken, so a later Take can tell what changed.</summary>
        public bool HasAny => _signatures != null;

        public void Clear()
        {
            _signatures = null;
        }

        /// <summary>The fields of a tile its faces and its neighbours' depend on (UWLevelMeshBuilder).</summary>
        public static ulong Of(UWTile tile)
        {
            if (tile == null)
                return 0UL;

            ulong signature = (ulong)tile.TileType;

            signature = (signature * 31UL) + tile.FloorHeight;
            signature = (signature * 31UL) + tile.CeilingHeight;
            signature = (signature * 31UL) + tile.Slope;
            signature = (signature * 31UL) + tile.TextureWall;
            signature = (signature * 31UL) + tile.TextureFloor;
            signature = (signature * 31UL) + tile.TextureCeiling;
            signature = (signature * 31UL) + (tile.HasDoor ? 1UL : 0UL);

            return signature;
        }

        /// <summary>Takes every tile's signature now; with chunks (indexed as UWLevelMeshBuilder.ChunkIndexOf) marks the
        /// chunks a changed tile or its neighbours lie in. False when nothing changed; true on the first take of a level,
        /// which marks nothing.</summary>
        public bool Take(UWLevel level, bool[] chunks)
        {
            if (level == null)
            {
                _signatures = null;

                return false;
            }

            ulong[]? signatures = _signatures;
            bool first = signatures == null || signatures.Length != level.TileData.Length;
            bool changed = false;

            if (signatures == null || first)
                _signatures = signatures = new ulong[level.TileData.Length];

            for (int z = 0; z < UWWorldScale.TilesPerAxis; z++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    int at = new UWTilePos(x, z).Index;
                    ulong now = Of(level.TileData[at]);

                    if (!first && now != signatures[at] && chunks != null)
                    {
                        changed = true;

                        for (int dz = -1; dz <= 1; dz++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                int nz = z + dz;

                                if (nx >= 0 && nz >= 0 && nx < UWWorldScale.TilesPerAxis && nz < UWWorldScale.TilesPerAxis)
                                    chunks[UWLevelMeshBuilder.ChunkIndexOf(nx, nz)] = true;
                            }
                        }
                    }

                    signatures[at] = now;
                }
            }

            return first || changed;
        }
    }
}
