using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Assembles the actual GameObjects from the computed chunk data.
    /// Used both by editor baking and at runtime, so that both
    /// paths are guaranteed to produce the same result.
    /// </summary>
    public static class UWLevelAssembler
    {
        public const string DungeonShaderName = "UW/Dungeon";

        /// <summary>Counterpart for the palette renderer. Expects an array of
        /// palette indices from UWTextureArrayBuilder.BuildIndexed.</summary>
        public const string PaletteDungeonShaderName = "UW/DungeonPalette";

        /// <summary>
        /// The material for floor, ceiling and walls.
        ///
        /// Both render paths differ here only in shader and texture name - the
        /// slice layout is the same, so the same meshes fit both. See
        /// UWSettings.RenderModeEnum for everything else that has to follow along when switching.
        /// </summary>
        public static Material CreateMaterial(Texture2DArray textures, string name,
            UWSettings.RenderModeEnum mode = UWSettings.RenderModeEnum.Remastered)
        {
            bool palette = mode == UWSettings.RenderModeEnum.Palette;
            string shaderName = palette ? PaletteDungeonShaderName : DungeonShaderName;

            Shader shader = Shader.Find(shaderName);

            if (shader == null)
            {
                Debug.LogError("Shader " + shaderName + " not found - geometry stays unpainted.");
                return null;
            }

            Material material = new Material(shader);
            material.name = name;
            material.SetTexture(palette ? UWShaderIds.IndexArray : UWShaderIds.TexArray, textures);

            return material;
        }

        /// <summary>
        /// Builds the chunk objects under a shared root object.
        /// </summary>
        public static GameObject CreateLevelRoot(string name, UWChunkGeometry[] chunks, Material material, int levelIndex, bool addPickBodies)
        {
            GameObject root = new GameObject(name);

            for (int i = 0; i < chunks.Length; i++)
            {
                if (!chunks[i].IsEmpty)
                    CreateChunk(chunks[i], root.transform, material, levelIndex, addPickBodies);
            }

            return root;
        }

        /// <summary>The name of a chunk's object under the level's "Geometry".</summary>
        public static string ChunkName(int chunkX, int chunkZ)
        {
            return string.Format("Chunk {0}_{1}", chunkX, chunkZ);
        }

        /// <summary>One chunk's object: its mesh, material, pick body and triangle-to-tile table.</summary>
        public static GameObject CreateChunk(UWChunkGeometry chunk, Transform parent, Material material, int levelIndex, bool addPickBodies)
        {
            string chunkName = ChunkName(chunk.ChunkX, chunk.ChunkZ);

            GameObject chunkObject = new GameObject(chunkName);
            chunkObject.transform.SetParent(parent, false);

            Mesh mesh = CreateMesh(chunk, chunkName);

            chunkObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            chunkObject.AddComponent<MeshRenderer>().sharedMaterial = material;

            if (addPickBodies)
            {
                UWPickTarget.AttachMesh(chunkObject, mesh);
            }

            chunkObject.AddComponent<UWLevelChunk>().Initialise(levelIndex, chunk.TriangleToTile.ToArray());

            return chunkObject;
        }

        /// <summary>The engine's mesh from a chunk's streams (the core's UWChunkGeometry; here the only place a
        /// UnityEngine.Object is made of it).</summary>
        public static Mesh CreateMesh(UWChunkGeometry chunk, string name)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;

            // 4096 tiles per level do not overflow 16-bit indices, but the chunk size
            // is configurable - better to switch as a precaution than to silently get
            // wrong geometry later.
            if (chunk.Positions.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            // The streams carry each vertex's summed face direction; the mesh wants it at length one. A vertex of
            // triangles without area points up.
            Vector3[] normals = ToEngine(chunk.Normals);

            for (int i = 0; i < normals.Length; i++)
                normals[i] = normals[i].sqrMagnitude > 0f ? normals[i].normalized : Vector3.up;

            mesh.SetVertices(ToEngine(chunk.Positions));
            mesh.SetNormals(normals);
            mesh.SetUVs(0, ToEngine(chunk.TexCoords));
            mesh.SetUVs(1, ToEngine(chunk.TileInfo));
            mesh.SetTriangles(chunk.Triangles, 0);
            mesh.RecalculateBounds();

            return mesh;
        }

        private static Vector3[] ToEngine(List<UWVector3> stream)
        {
            Vector3[] result = new Vector3[stream.Count];

            for (int i = 0; i < result.Length; i++)
                result[i] = new Vector3(stream[i].X, stream[i].Y, stream[i].Z);

            return result;
        }

        /// <summary>Sums triangles over all chunks, for log output.</summary>
        public static int CountTriangles(UWChunkGeometry[] chunks)
        {
            int count = 0;

            for (int i = 0; i < chunks.Length; i++)
                count += chunks[i].TriangleToTile.Count;

            return count;
        }
    }
}
