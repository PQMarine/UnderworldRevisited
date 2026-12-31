#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Raw data of a chunk mesh: the drawn faces of a block of 16 by 16 tiles as vertex streams in world space (x east,
    /// y up, z north, our world units).
    ///
    /// ENGINE-FREE: the engine makes its mesh from these streams (UWLevelAssembler.CreateMesh), and the core can
    /// meet exactly the triangles that are drawn (the picker). The streams of every level of both games are pinned
    /// (self-check group ChunkGeometry, Pins/chunk-geometry.txt).
    /// </summary>
    public sealed class UWChunkGeometry
    {
        /// <summary>Edge length of a chunk in tiles.</summary>
        public const int ChunkSizeInTiles = 16;

        /// <summary>Chunks per axis at 64x64 tiles.</summary>
        public const int ChunksPerAxis = UWWorldScale.TilesPerAxis / ChunkSizeInTiles;

        public readonly int ChunkX;
        public readonly int ChunkZ;

        public readonly List<UWVector3> Positions = new List<UWVector3>();

        /// <summary>Per vertex: the sum of the cross products of its triangles' edges - the face's direction, NOT of
        /// length one (zero for a vertex of triangles without area). The engine brings it to length one when it makes
        /// the mesh (UWLevelAssembler.CreateMesh); no rule reads it, and the core keeps clear of the square root.</summary>
        public readonly List<UWVector3> Normals = new List<UWVector3>();

        /// <summary>xy = texture coordinate, z = slice in the texture array.</summary>
        public readonly List<UWVector3> TexCoords = new List<UWVector3>();

        public readonly List<int> Triangles = new List<int>();

        /// <summary>
        /// Per vertex: the tile the face belongs to (x, z) and its kind (UV channel 1) - what the
        /// palette path needs to paint in the original's order (Assets/UWShaders/UWPainterOrder.hlsl).
        /// A wall belongs to the open tile it bounds, as in the original. Kinds, see the constants.
        /// </summary>
        public readonly List<UWVector3> TileInfo = new List<UWVector3>();

        public const int KindFloor = 1;

        public const int KindCeiling = 2;

        public const int KindWall = 3;

        public const int KindDiagonal = 4;

        /// <summary>
        /// Per triangle, the tile index it comes from. Without this table, after merging
        /// the tiles into chunks it would not be possible to tell which
        /// wall the player is looking at.
        /// </summary>
        public readonly List<int> TriangleToTile = new List<int>();

        public bool IsEmpty
        {
            get { return Triangles.Count == 0; }
        }

        public UWChunkGeometry(int chunkX, int chunkZ)
        {
            ChunkX = chunkX;
            ChunkZ = chunkZ;
        }

        /// <summary>
        /// Appends a face. Vertices, indices and UVs are taken unchanged from the
        /// build code, only the index offset is added. Normals are derived
        /// from the triangle faces; since no vertices are shared between faces,
        /// this yields the desired hard edges.
        /// </summary>
        public void Append(int tileIndex, UWVector3 origin, UWVector3[] vertices, int[] indices, UWVector2[] uVs, int slice,
            int kind)
        {
            int baseIndex = Positions.Count;

            for (int i = 0; i < vertices.Length; i++)
            {
                Positions.Add(origin + vertices[i]);
                TexCoords.Add(new UWVector3(uVs[i].X, uVs[i].Y, slice));
                TileInfo.Add(new UWVector3(tileIndex % UWWorldScale.TilesPerAxis, tileIndex / UWWorldScale.TilesPerAxis, kind));
                Normals.Add(new UWVector3(0f, 0f, 0f));
            }

            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = baseIndex + indices[i];
                int b = baseIndex + indices[i + 1];
                int c = baseIndex + indices[i + 2];

                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
                TriangleToTile.Add(tileIndex);

                UWVector3 normal = UWVector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
                Normals[a] += normal;
                Normals[b] += normal;
                Normals[c] += normal;
            }
        }
    }
}
