using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Writes every _UW* shader global, the resource counts and where the camera stands into a
    /// text file (Shift+F12, see DebugFunctions). It is the oracle of rendering changes: a dump taken at a
    /// known spot before a change and one taken there after it must be identical, except for the two values
    /// that move with time (_UWRotationStep and the shadow and light arrays while something moves).
    ///
    /// The names are the ones the scripts set (grep SetGlobal) and the shaders read; a global that
    /// is neither a texture nor set at all prints as 0, which is the point: a refactor that forgets
    /// to set one shows up as a changed line.
    ///
    /// The names come from UWShaderIds, sorted, so dumps of two builds compare line by line. At the end
    /// it checks the cache of UWShaderGlobals against what Unity holds: a "stale in UWShaderGlobals"
    /// line appears only when they differ (a global written past the owner, a destroyed texture not
    /// invalidated).
    /// </summary>
    public static class UWShaderGlobalsDump
    {
        /// <summary>Writes the dump next to the settings and returns its path, or null when it failed.</summary>
        public static string Dump(UWSceneObjects scene)
        {
            StringBuilder text = new StringBuilder();

            text.Append("Underworld Revisited shader globals, ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            AppendWhere(scene, text);
            text.Append('\n');

            List<string> names = new List<string>(UWShaderIds.GlobalNames);

            names.Sort(StringComparer.Ordinal);

            foreach (string name in names)
                text.Append(name).Append(" = ").Append(Describe(name)).Append('\n');

            text.Append('\n');
            AppendResources(text);

            int stale = UWShaderGlobals.AppendStale(text);

            try
            {
                string path = Path.Combine(scene.UserFolder.Path,
                    "shader-globals-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");

                File.WriteAllText(path, text.ToString());
                Debug.Log("Shader globals written to " + path);

                if (stale > 0)
                    Debug.LogWarning(stale + " shader globals differ from the cache of UWShaderGlobals, see " + path);

                scene.Scroll.AddMessage("Shader globals written to " + Path.GetFileName(path));

                return path;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Shader globals not written: " + error.Message);

                return null;
            }
        }

        private static void AppendWhere(UWSceneObjects scene, StringBuilder text)
        {
            Camera camera = Camera.main;

            text.Append("level = ").Append(scene.Level != null ? (scene.LevelIndex + 1).ToString() : "none").Append('\n');

            if (camera != null)
            {
                Vector3 position = camera.transform.position;
                Vector3 angles = camera.transform.eulerAngles;

                text.Append("camera = ").Append(Vector(position)).Append(" angles ").Append(Vector(angles)).Append('\n');
                UnityEngine.Rendering.Universal.UniversalAdditionalCameraData data =
                    camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

                if (data != null)
                    text.Append("camera flags = colour ").Append(data.requiresColorOption)
                        .Append(", depth ").Append(data.requiresDepthOption)
                        .Append(", post ").Append(data.renderPostProcessing).Append('\n');
            }

            text.Append("render mode = ").Append(scene.Tuning != null ? scene.Tuning.RenderMode.ToString() : "?")
                .Append(", detail ").Append(scene.Graphics.CurrentLevel)
                .Append(", palette active ").Append(scene.RenderPaths != null && scene.RenderPaths.IsPaletteApplied).Append('\n');
            text.Append("screen = ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n');
        }

        private static string Describe(string name)
        {
            Texture texture = Shader.GetGlobalTexture(name);

            if (texture != null)
                return DescribeTexture(texture);

            Vector4[] vectors = Shader.GetGlobalVectorArray(name);

            if (vectors != null && vectors.Length > 0)
            {
                StringBuilder text = new StringBuilder("vectors[" + vectors.Length + "]");
                int count = 0;

                foreach (Vector4 vector in vectors)
                {
                    if (vector == Vector4.zero)
                        continue;

                    count++;

                    if (count <= 8)
                        text.Append(' ').Append(Vector(vector));
                }

                return text.Append(" (").Append(count).Append(" non-zero)").ToString();
            }

            float[] floats = Shader.GetGlobalFloatArray(name);

            if (floats != null && floats.Length > 0)
                return "floats[" + floats.Length + "] " + string.Join(" ", Array.ConvertAll(floats, at => at.ToString("R")));

            Vector4 value = Shader.GetGlobalVector(name);

            if (value.y != 0f || value.z != 0f || value.w != 0f)
                return "vector " + Vector(value);

            return "float " + Shader.GetGlobalFloat(name).ToString("R");
        }

        private static string DescribeTexture(Texture texture)
        {
            StringBuilder text = new StringBuilder();

            text.Append(texture.GetType().Name).Append(' ').Append(texture.width).Append('x').Append(texture.height);

            if (texture is Texture3D volume)
                text.Append('x').Append(volume.depth).Append(' ').Append(volume.format);
            else if (texture is Texture2D flat)
                text.Append(' ').Append(flat.format);
            else if (texture is Texture2DArray array)
                text.Append(" slices ").Append(array.depth).Append(' ').Append(array.format);
            else if (texture is RenderTexture render)
                text.Append(' ').Append(render.format);

            text.Append(" filter ").Append(texture.filterMode).Append(" wrap ").Append(texture.wrapMode);
            text.Append(" \"").Append(texture.name).Append('"');

            try
            {
                if (texture is Texture2D readable && readable.isReadable)
                    text.Append(" crc ").Append(Crc32(readable.GetRawTextureData<byte>().ToArray()).ToString("X8"));
                else if (texture is Texture3D readableVolume && readableVolume.isReadable)
                    text.Append(" crc ").Append(Crc32(readableVolume.GetPixelData<byte>(0).ToArray()).ToString("X8"));
            }
            catch (Exception error)
            {
                text.Append(" (pixels not readable: ").Append(error.GetType().Name).Append(')');
            }

            return text.ToString();
        }

        private static void AppendResources(StringBuilder text)
        {
            text.Append("textures = ").Append(Resources.FindObjectsOfTypeAll<Texture2D>().Length).Append('\n');
            text.Append("render textures = ").Append(Resources.FindObjectsOfTypeAll<RenderTexture>().Length).Append('\n');
            text.Append("meshes = ").Append(Resources.FindObjectsOfTypeAll<Mesh>().Length).Append('\n');
            text.Append("materials = ").Append(Resources.FindObjectsOfTypeAll<Material>().Length).Append('\n');
            text.Append("sprites = ").Append(Resources.FindObjectsOfTypeAll<Sprite>().Length).Append('\n');
        }

        private static string Vector(Vector4 vector)
        {
            return string.Format("({0:R}, {1:R}, {2:R}, {3:R})", vector.x, vector.y, vector.z, vector.w);
        }

        private static string Vector(Vector3 vector)
        {
            return string.Format("({0:R}, {1:R}, {2:R})", vector.x, vector.y, vector.z);
        }

        private static uint[] s_crcTable;

        private static uint Crc32(byte[] bytes)
        {
            if (s_crcTable == null)
            {
                s_crcTable = new uint[256];

                for (uint at = 0; at < 256; at++)
                {
                    uint crc = at;

                    for (int bit = 0; bit < 8; bit++)
                        crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;

                    s_crcTable[at] = crc;
                }
            }

            uint result = 0xFFFFFFFFu;

            foreach (byte dataByte in bytes)
                result = s_crcTable[(result ^ dataByte) & 0xFF] ^ (result >> 8);

            return result ^ 0xFFFFFFFFu;
        }
    }
}
