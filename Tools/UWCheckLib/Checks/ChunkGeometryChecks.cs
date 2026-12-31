using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE DRAWN LEVEL GEOMETRY, IN THE CORE: UWLevelMeshBuilder and
        /// UWChunkGeometry work on the core's vectors. The streams are pinned here - positions, normals, texture coordinates, tile and kind,
        /// triangles and the triangle-to-tile table of every level, as a hash per level in Pins/chunk-geometry.txt. Beside
        /// the pin: every triangle points at vertices of its chunk and at an open tile, the core's vector has no square
        /// root (the engine brings the normals to length one), the unlit levels of the second game carry no ceiling, a rebuild of marked chunks gives those chunks as a whole build
        /// does, and a changed tile marks its own chunk and its neighbours' (UWTileGeometrySignatures). Re-record with
        /// --only ChunkGeometry --record when a change of the drawn geometry is meant.
        /// </summary>
        private void CheckChunkGeometry(CheckContext context)
        {
            Check.Group("ChunkGeometry (the level's drawn faces from the core: streams pinned per level, the rebuild of marked chunks)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    Session = context.Data.Session;
                    ChunkGeometryOf("uw1", context.Data, now);
                    ChunkRebuild(context.Data);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    Session = uw2.Session;
                    ChunkGeometryOf("uw2", uw2, now);
                }
                else
                    Check.Pass("chunk geometry: uw2", "no second game here: skipped");

                ComparePins(context, "chunk-geometry.txt", "chunk geometry", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The first slice of the floor textures, as the engine side passes it (UWTextureArrayBuilder.
        /// GetFloorSliceOffset): the number of wall textures.</summary>
        private static int FloorSliceOffset(DataImport data)
        {
            return data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL).Count;
        }

        private static void Write(BinaryWriter writer, List<UWVector3> stream)
        {
            writer.Write(stream.Count);

            for (int i = 0; i < stream.Count; i++)
            {
                writer.Write(BitConverter.SingleToInt32Bits(stream[i].X));
                writer.Write(BitConverter.SingleToInt32Bits(stream[i].Y));
                writer.Write(BitConverter.SingleToInt32Bits(stream[i].Z));
            }
        }

        private static void Write(BinaryWriter writer, List<int> stream)
        {
            writer.Write(stream.Count);

            for (int i = 0; i < stream.Count; i++)
                writer.Write(stream[i]);
        }

        /// <summary>Every stream of a chunk, bit for bit.</summary>
        private static void WriteChunk(BinaryWriter writer, UWChunkGeometry chunk)
        {
            writer.Write(chunk.ChunkX);
            writer.Write(chunk.ChunkZ);
            Write(writer, chunk.Positions);
            Write(writer, chunk.Normals);
            Write(writer, chunk.TexCoords);
            Write(writer, chunk.TileInfo);
            Write(writer, chunk.Triangles);
            Write(writer, chunk.TriangleToTile);
        }

        private static string ChunkHash(UWChunkGeometry chunk)
        {
            using (MemoryStream bytes = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(bytes))
            using (SHA256 hash = SHA256.Create())
            {
                WriteChunk(writer, chunk);
                writer.Flush();

                return Convert.ToHexString(hash.ComputeHash(bytes.ToArray())).Substring(0, 24);
            }
        }

        private static void ChunkGeometryOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int offset = FloorSliceOffset(data);
            int levels = 0;
            long vertices = 0;
            long triangles = 0;
            int badIndex = 0;
            int solidTile = 0;
            int badCount = 0;
            int unlitCeilings = 0;
            int litWithoutCeiling = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(data.Session.Game, level, offset);
                int levelVertices = 0;
                int levelTriangles = 0;
                int ceilings = 0;
                string hash;

                using (MemoryStream bytes = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(bytes))
                using (SHA256 hasher = SHA256.Create())
                {
                    foreach (UWChunkGeometry chunk in chunks)
                    {
                        WriteChunk(writer, chunk);

                        levelVertices += chunk.Positions.Count;
                        levelTriangles += chunk.TriangleToTile.Count;

                        if (chunk.Triangles.Count != chunk.TriangleToTile.Count * 3
                            || chunk.Normals.Count != chunk.Positions.Count
                            || chunk.TexCoords.Count != chunk.Positions.Count
                            || chunk.TileInfo.Count != chunk.Positions.Count)
                            badCount++;

                        foreach (int index in chunk.Triangles)
                            if (index < 0 || index >= chunk.Positions.Count)
                                badIndex++;

                        foreach (int tile in chunk.TriangleToTile)
                            if (tile < 0 || tile >= level.TileData.Length
                                || level.TileData[tile].TileType == UWTile.TileTypeEnum.solid)
                                solidTile++;

                        foreach (UWVector3 info in chunk.TileInfo)
                            if ((int)info.Z == UWChunkGeometry.KindCeiling)
                                ceilings++;
                    }

                    writer.Flush();
                    hash = Convert.ToHexString(hasher.ComputeHash(bytes.ToArray())).Substring(0, 24);
                }

                bool unlit = game == "uw2" && UWDarknessUw2.IsUnlitLevel(level.LevelNumber);

                if (unlit && ceilings > 0)
                    unlitCeilings++;

                if (!unlit && levelTriangles > 0 && ceilings == 0)
                    litWithoutCeiling++;

                levels++;
                vertices += levelVertices;
                triangles += levelTriangles;

                now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = string.Format("{0} vertices, {1} triangles, {2}",
                    levelVertices, levelTriangles, hash);
            }

            string name = "chunk geometry: " + game;

            Check.Pass(name, levels + " levels, " + vertices + " vertices, " + triangles + " triangles");
            WallThat(badCount == 0, name + ": every stream as long as its chunk's vertices, three indices a triangle", badCount + " chunks differ");
            WallThat(badIndex == 0, name + ": every index points at a vertex of its chunk", badIndex + " do not");
            WallThat(solidTile == 0, name + ": every triangle belongs to an open tile", solidTile + " do not");
            WallThat(unlitCeilings == 0, name + ": no ceiling on an unlit level", unlitCeilings + " levels carry one");
            WallThat(litWithoutCeiling == 0, name + ": a ceiling on every other level", litWithoutCeiling + " levels lack it");
        }

        /// <summary>A tile's floor raised by one step on the first game's first level: the signatures mark the chunks of
        /// the tile and its eight neighbours and no other, the rebuild of the marked chunks equals a whole build's chunks,
        /// and leaves the others empty. The tile is put back.</summary>
        private static void ChunkRebuild(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            int offset = FloorSliceOffset(data);
            int chunkCount = UWChunkGeometry.ChunksPerAxis * UWChunkGeometry.ChunksPerAxis;
            UWTileGeometrySignatures signatures = new UWTileGeometrySignatures();
            bool[] marks = new bool[chunkCount];

            WallThat(!signatures.HasAny && signatures.Take(level, marks) && signatures.HasAny && Array.IndexOf(marks, true) < 0,
                "chunk rebuild: the first take of a level says 'build' and marks nothing", "it did not");
            WallThat(!signatures.Take(level, marks) && Array.IndexOf(marks, true) < 0,
                "chunk rebuild: a second take without a change says 'nothing to do'", "it asked for a rebuild");

            // An open tile on a chunk's corner, so its neighbours lie in four chunks.
            int tileX = -1;
            int tileZ = -1;

            for (int z = UWChunkGeometry.ChunkSizeInTiles; z < UWWorldScale.TilesPerAxis && tileX < 0; z += UWChunkGeometry.ChunkSizeInTiles)
            {
                for (int x = UWChunkGeometry.ChunkSizeInTiles; x < UWWorldScale.TilesPerAxis; x += UWChunkGeometry.ChunkSizeInTiles)
                {
                    if (level.TileData[new UWTilePos(x, z).Index].TileType == UWTile.TileTypeEnum.open)
                    {
                        tileX = x;
                        tileZ = z;
                        break;
                    }
                }
            }

            if (tileX < 0)
            {
                // Any open tile then; the expected marks follow from where it lies.
                for (int at = 0; at < level.TileData.Length && tileX < 0; at++)
                {
                    if (level.TileData[at].TileType == UWTile.TileTypeEnum.open)
                    {
                        tileX = at % UWWorldScale.TilesPerAxis;
                        tileZ = at / UWWorldScale.TilesPerAxis;
                    }
                }
            }

            if (tileX < 0)
            {
                WallThat(false, "chunk rebuild: an open tile on level 1", "none found");
                return;
            }

            UWTile tile = level.TileData[new UWTilePos(tileX, tileZ).Index];
            ushort floorBefore = tile.FloorHeight;
            bool[] expected = new bool[chunkCount];
            int expectedCount = 0;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = tileX + dx;
                    int nz = tileZ + dz;

                    if (nx >= 0 && nz >= 0 && nx < UWWorldScale.TilesPerAxis && nz < UWWorldScale.TilesPerAxis)
                        expected[UWLevelMeshBuilder.ChunkIndexOf(nx, nz)] = true;
                }
            }

            foreach (bool mark in expected)
                if (mark)
                    expectedCount++;

            try
            {
                tile.FloorHeight = (ushort)(floorBefore + 16);

                bool changed = signatures.Take(level, marks);
                bool sameMarks = true;

                for (int at = 0; at < chunkCount; at++)
                    sameMarks &= marks[at] == expected[at];

                WallThat(changed && sameMarks, "chunk rebuild: the floor of " + tileX + "/" + tileZ
                    + " raised marks the chunks of the tile and its neighbours, no other", expectedCount + " chunks expected");

                UWChunkGeometry[] whole = UWLevelMeshBuilder.Build(data.Session.Game, level, offset);
                UWChunkGeometry[] part = UWLevelMeshBuilder.Build(data.Session.Game, level, offset, marks);
                int differ = 0;
                int notEmpty = 0;

                for (int at = 0; at < chunkCount; at++)
                {
                    if (marks[at])
                    {
                        if (ChunkHash(whole[at]) != ChunkHash(part[at]))
                            differ++;
                    }
                    else if (!part[at].IsEmpty)
                        notEmpty++;
                }

                WallThat(differ == 0, "chunk rebuild: the marked chunks built alone equal a whole build's", differ + " differ");
                WallThat(notEmpty == 0, "chunk rebuild: the chunks not marked stay empty", notEmpty + " are filled");
            }
            finally
            {
                tile.FloorHeight = floorBefore;
            }
        }
    }
}
