using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE DRAWN LEVEL GEOMETRY, IN THE CORE (cleanup plan 2, phase D2 step W12a, 2026-12-02): UWLevelMeshBuilder and
        /// UWChunkGeometry moved from the engine side onto the core's vectors. Before the old builder went, the running
        /// game built every level of both games with both and compared the streams value by value (smoke step
        /// 'geometry'); from then on the streams are pinned here - positions, normals, texture coordinates, tile and kind,
        /// triangles and the triangle-to-tile table of every level, as a hash per level in Pins/chunk-geometry.txt. Beside
        /// the pin: every triangle points at vertices of its chunk and at an open tile, the core's vector has no square
        /// root (the engine brings the normals to length one), the unlit levels of the second game carry no ceiling, a rebuild of marked chunks gives those chunks as a whole build
        /// does, and a changed tile marks its own chunk and its neighbours' (UWTileGeometrySignatures). Re-record with
        /// --only ChunkGeometry --record when a change of the drawn geometry is meant.
        /// </summary>
        private static void fCheckChunkGeometry(CheckContext pOContext)
        {
            Check.Group("ChunkGeometry (the level's drawn faces from the core: streams pinned per level, the rebuild of marked chunks)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    UWGameSession.MakeCurrent(pOContext.Data.Session);
                    fChunkGeometryOf("uw1", pOContext.Data, lONow);
                    fChunkRebuild(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    UWGameSession.MakeCurrent(lOUw2.Session);
                    fChunkGeometryOf("uw2", lOUw2, lONow);
                }
                else
                    Check.Pass("chunk geometry: uw2", "no second game here: skipped");

                fComparePins(pOContext, "chunk-geometry.txt", "chunk geometry", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The first slice of the floor textures, as the engine side passes it (UWTextureArrayBuilder.
        /// GetFloorSliceOffset): the number of wall textures.</summary>
        private static int fFloorSliceOffset(DataImport pOData)
        {
            return pOData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL).Count;
        }

        private static void fWrite(BinaryWriter pOOut, List<UWVector3> pOStream)
        {
            pOOut.Write(pOStream.Count);

            for (int i = 0; i < pOStream.Count; i++)
            {
                pOOut.Write(BitConverter.SingleToInt32Bits(pOStream[i].X));
                pOOut.Write(BitConverter.SingleToInt32Bits(pOStream[i].Y));
                pOOut.Write(BitConverter.SingleToInt32Bits(pOStream[i].Z));
            }
        }

        private static void fWrite(BinaryWriter pOOut, List<int> pOStream)
        {
            pOOut.Write(pOStream.Count);

            for (int i = 0; i < pOStream.Count; i++)
                pOOut.Write(pOStream[i]);
        }

        /// <summary>Every stream of a chunk, bit for bit.</summary>
        private static void fWriteChunk(BinaryWriter pOOut, UWChunkGeometry pOChunk)
        {
            pOOut.Write(pOChunk.ChunkX);
            pOOut.Write(pOChunk.ChunkZ);
            fWrite(pOOut, pOChunk.Positions);
            fWrite(pOOut, pOChunk.Normals);
            fWrite(pOOut, pOChunk.TexCoords);
            fWrite(pOOut, pOChunk.TileInfo);
            fWrite(pOOut, pOChunk.Triangles);
            fWrite(pOOut, pOChunk.TriangleToTile);
        }

        private static string fChunkHash(UWChunkGeometry pOChunk)
        {
            using (MemoryStream lOBytes = new MemoryStream())
            using (BinaryWriter lOOut = new BinaryWriter(lOBytes))
            using (SHA256 lOHash = SHA256.Create())
            {
                fWriteChunk(lOOut, pOChunk);
                lOOut.Flush();

                return Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
            }
        }

        private static void fChunkGeometryOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liOffset = fFloorSliceOffset(pOData);
            int liLevels = 0;
            long liVertices = 0;
            long liTriangles = 0;
            int liBadIndex = 0;
            int liSolidTile = 0;
            int liBadCount = 0;
            int liUnlitCeilings = 0;
            int liLitWithoutCeiling = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.TileData == null)
                    continue;

                UWChunkGeometry[] lOChunks = UWLevelMeshBuilder.Build(lOLevel, liOffset);
                int liLevelVertices = 0;
                int liLevelTriangles = 0;
                int liCeilings = 0;
                string lsHash;

                using (MemoryStream lOBytes = new MemoryStream())
                using (BinaryWriter lOOut = new BinaryWriter(lOBytes))
                using (SHA256 lOHash = SHA256.Create())
                {
                    foreach (UWChunkGeometry lOChunk in lOChunks)
                    {
                        fWriteChunk(lOOut, lOChunk);

                        liLevelVertices += lOChunk.Positions.Count;
                        liLevelTriangles += lOChunk.TriangleToTile.Count;

                        if (lOChunk.Triangles.Count != lOChunk.TriangleToTile.Count * 3
                            || lOChunk.Normals.Count != lOChunk.Positions.Count
                            || lOChunk.TexCoords.Count != lOChunk.Positions.Count
                            || lOChunk.TileInfo.Count != lOChunk.Positions.Count)
                            liBadCount++;

                        foreach (int liIndex in lOChunk.Triangles)
                            if (liIndex < 0 || liIndex >= lOChunk.Positions.Count)
                                liBadIndex++;

                        foreach (int liTile in lOChunk.TriangleToTile)
                            if (liTile < 0 || liTile >= lOLevel.TileData.Length
                                || lOLevel.TileData[liTile].TileType == UWTile.TileTypeEnum.solid)
                                liSolidTile++;

                        foreach (UWVector3 lOInfo in lOChunk.TileInfo)
                            if ((int)lOInfo.Z == UWChunkGeometry.KindCeiling)
                                liCeilings++;
                    }

                    lOOut.Flush();
                    lsHash = Convert.ToHexString(lOHash.ComputeHash(lOBytes.ToArray())).Substring(0, 24);
                }

                bool lbUnlit = psGame == "uw2" && UWDarknessUw2.IsUnlitLevel(lOLevel.LevelNumber);

                if (lbUnlit && liCeilings > 0)
                    liUnlitCeilings++;

                if (!lbUnlit && liLevelTriangles > 0 && liCeilings == 0)
                    liLitWithoutCeiling++;

                liLevels++;
                liVertices += liLevelVertices;
                liTriangles += liLevelTriangles;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} vertices, {1} triangles, {2}",
                    liLevelVertices, liLevelTriangles, lsHash);
            }

            string lsName = "chunk geometry: " + psGame;

            Check.Pass(lsName, liLevels + " levels, " + liVertices + " vertices, " + liTriangles + " triangles");
            fWallThat(liBadCount == 0, lsName + ": every stream as long as its chunk's vertices, three indices a triangle", liBadCount + " chunks differ");
            fWallThat(liBadIndex == 0, lsName + ": every index points at a vertex of its chunk", liBadIndex + " do not");
            fWallThat(liSolidTile == 0, lsName + ": every triangle belongs to an open tile", liSolidTile + " do not");
            fWallThat(liUnlitCeilings == 0, lsName + ": no ceiling on an unlit level", liUnlitCeilings + " levels carry one");
            fWallThat(liLitWithoutCeiling == 0, lsName + ": a ceiling on every other level", liLitWithoutCeiling + " levels lack it");
        }

        /// <summary>A tile's floor raised by one step on the first game's first level: the signatures mark the chunks of
        /// the tile and its eight neighbours and no other, the rebuild of the marked chunks equals a whole build's chunks,
        /// and leaves the others empty. The tile is put back.</summary>
        private static void fChunkRebuild(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels[0];
            int liOffset = fFloorSliceOffset(pOData);
            int liChunkCount = UWChunkGeometry.ChunksPerAxis * UWChunkGeometry.ChunksPerAxis;
            UWTileGeometrySignatures lOSignatures = new UWTileGeometrySignatures();
            bool[] lbMarks = new bool[liChunkCount];

            fWallThat(!lOSignatures.HasAny && lOSignatures.Take(lOLevel, lbMarks) && lOSignatures.HasAny && Array.IndexOf(lbMarks, true) < 0,
                "chunk rebuild: the first take of a level says 'build' and marks nothing", "it did not");
            fWallThat(!lOSignatures.Take(lOLevel, lbMarks) && Array.IndexOf(lbMarks, true) < 0,
                "chunk rebuild: a second take without a change says 'nothing to do'", "it asked for a rebuild");

            // An open tile on a chunk's corner, so its neighbours lie in four chunks.
            int liTileX = -1;
            int liTileZ = -1;

            for (int liZ = UWChunkGeometry.ChunkSizeInTiles; liZ < UWWorldScale.TilesPerAxis && liTileX < 0; liZ += UWChunkGeometry.ChunkSizeInTiles)
            {
                for (int liX = UWChunkGeometry.ChunkSizeInTiles; liX < UWWorldScale.TilesPerAxis; liX += UWChunkGeometry.ChunkSizeInTiles)
                {
                    if (lOLevel.TileData[new UWTilePos(liX, liZ).Index].TileType == UWTile.TileTypeEnum.open)
                    {
                        liTileX = liX;
                        liTileZ = liZ;
                        break;
                    }
                }
            }

            if (liTileX < 0)
            {
                // Any open tile then; the expected marks follow from where it lies.
                for (int liAt = 0; liAt < lOLevel.TileData.Length && liTileX < 0; liAt++)
                {
                    if (lOLevel.TileData[liAt].TileType == UWTile.TileTypeEnum.open)
                    {
                        liTileX = liAt % UWWorldScale.TilesPerAxis;
                        liTileZ = liAt / UWWorldScale.TilesPerAxis;
                    }
                }
            }

            if (liTileX < 0)
            {
                fWallThat(false, "chunk rebuild: an open tile on level 1", "none found");
                return;
            }

            UWTile lOTile = lOLevel.TileData[new UWTilePos(liTileX, liTileZ).Index];
            ushort luFloorBefore = lOTile.FloorHeight;
            bool[] lbExpected = new bool[liChunkCount];
            int liExpected = 0;

            for (int liDz = -1; liDz <= 1; liDz++)
            {
                for (int liDx = -1; liDx <= 1; liDx++)
                {
                    int liNx = liTileX + liDx;
                    int liNz = liTileZ + liDz;

                    if (liNx >= 0 && liNz >= 0 && liNx < UWWorldScale.TilesPerAxis && liNz < UWWorldScale.TilesPerAxis)
                        lbExpected[UWLevelMeshBuilder.ChunkIndexOf(liNx, liNz)] = true;
                }
            }

            foreach (bool lbMark in lbExpected)
                if (lbMark)
                    liExpected++;

            try
            {
                lOTile.FloorHeight = (ushort)(luFloorBefore + 16);

                bool lbChanged = lOSignatures.Take(lOLevel, lbMarks);
                bool lbSameMarks = true;

                for (int liAt = 0; liAt < liChunkCount; liAt++)
                    lbSameMarks &= lbMarks[liAt] == lbExpected[liAt];

                fWallThat(lbChanged && lbSameMarks, "chunk rebuild: the floor of " + liTileX + "/" + liTileZ
                    + " raised marks the chunks of the tile and its neighbours, no other", liExpected + " chunks expected");

                UWChunkGeometry[] lOWhole = UWLevelMeshBuilder.Build(lOLevel, liOffset);
                UWChunkGeometry[] lOPart = UWLevelMeshBuilder.Build(lOLevel, liOffset, lbMarks);
                int liDiffer = 0;
                int liNotEmpty = 0;

                for (int liAt = 0; liAt < liChunkCount; liAt++)
                {
                    if (lbMarks[liAt])
                    {
                        if (fChunkHash(lOWhole[liAt]) != fChunkHash(lOPart[liAt]))
                            liDiffer++;
                    }
                    else if (!lOPart[liAt].IsEmpty)
                        liNotEmpty++;
                }

                fWallThat(liDiffer == 0, "chunk rebuild: the marked chunks built alone equal a whole build's", liDiffer + " differ");
                fWallThat(liNotEmpty == 0, "chunk rebuild: the chunks not marked stay empty", liNotEmpty + " are filled");
            }
            finally
            {
                lOTile.FloorHeight = luFloorBefore;
            }
        }
    }
}
