using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE ONE OWNER OF THE GLOBAL SHADER VALUES: every
    /// Shader.SetGlobal* of the game goes through here, by an id of UWShaderIds. It remembers the
    /// last value written per id and writes only when the value changes, so the callers may keep
    /// handing over their values every frame - what does not change costs a lookup, not a write - and
    /// what really changes every frame (the light level, the rotation step, the shadow array, the
    /// light map of the palette effects) still reaches the shaders that frame.
    ///
    /// Values are compared exactly (the bits of a float, each component of a vector, the reference of
    /// a texture), never approximately: a skipped write must leave exactly the value an unconditional
    /// write would have left. A texture filled anew in place (SetPixelData and Apply on the same object,
    /// as the sweep mask and the light map do) needs no new write - the global holds the object.
    ///
    /// STALE CACHE: a texture that is destroyed
    /// while it is set must be dropped from the cache with Invalidate before or when it goes, so the
    /// next set writes again whatever it is. The cache also starts empty with every play session
    /// (UWProgramStart), as the editor may keep statics with domain reload off.
    /// </summary>
    public static class UWShaderGlobals
    {
        private static readonly Dictionary<int, float> s_floats = new Dictionary<int, float>();

        private static readonly Dictionary<int, Vector4> s_vectors = new Dictionary<int, Vector4>();

        private static readonly Dictionary<int, Texture> s_textures = new Dictionary<int, Texture>();

        /// <summary>A copy of the last array written per id (Unity copies it as well, so the caller
        /// may fill the same array again).</summary>
        private static readonly Dictionary<int, Vector4[]> s_vectorArrays = new Dictionary<int, Vector4[]>();

        private static readonly List<int> s_scratch = new List<int>();

        public static void SetFloat(int id, float value)
        {
            if (s_floats.TryGetValue(id, out float last) && Same(last, value))
                return;

            s_floats[id] = value;
            Shader.SetGlobalFloat(id, value);
        }

        public static void SetVector(int id, Vector4 value)
        {
            if (s_vectors.TryGetValue(id, out Vector4 last) && Same(last, value))
                return;

            s_vectors[id] = value;
            Shader.SetGlobalVector(id, value);
        }

        public static void SetTexture(int id, Texture value)
        {
            if (s_textures.TryGetValue(id, out Texture last) && ReferenceEquals(last, value))
                return;

            s_textures[id] = value;
            Shader.SetGlobalTexture(id, value);
        }

        public static void SetVectorArray(int id, Vector4[] values)
        {
            if (values == null)
                return;

            s_vectorArrays.TryGetValue(id, out Vector4[] last);

            if (last != null && last.Length == values.Length && Same(last, values))
                return;

            if (last == null || last.Length != values.Length)
            {
                last = new Vector4[values.Length];
                s_vectorArrays[id] = last;
            }

            Array.Copy(values, last, values.Length);
            Shader.SetGlobalVectorArray(id, values);
        }

        /// <summary>
        /// Takes a texture global away (none). For a render path that goes and leaves the globals
        /// only it reads clean (IUWRenderPath.Deactivate): the dump
        /// then shows no texture there, and the next set writes the texture again.
        /// </summary>
        public static void ClearTexture(int id)
        {
            SetTexture(id, null);
        }

        /// <summary>
        /// Sets a vector array global to zeros, at the length it was written with (Unity keeps an
        /// array global's length from its first write, so it cannot be taken away). Nothing happens for
        /// an array never written. For a render path that goes, like ClearTexture.
        /// </summary>
        public static void ClearVectorArray(int id)
        {
            if (!s_vectorArrays.TryGetValue(id, out Vector4[] last))
                return;

            bool zero = true;

            for (int at = 0; zero && at < last.Length; at++)
                zero = Same(last[at], Vector4.zero);

            if (zero)
                return;

            Array.Clear(last, 0, last.Length);
            Shader.SetGlobalVectorArray(id, last);
        }

        /// <summary>Forgets what was written for this id: the next set writes again.</summary>
        public static void Invalidate(int id)
        {
            s_floats.Remove(id);
            s_vectors.Remove(id);
            s_textures.Remove(id);
            s_vectorArrays.Remove(id);
        }

        /// <summary>Forgets every id that holds this texture - for a texture about to be destroyed.</summary>
        public static void Invalidate(Texture texture)
        {
            if (ReferenceEquals(texture, null))
                return;

            s_scratch.Clear();

            foreach (KeyValuePair<int, Texture> entry in s_textures)
            {
                if (ReferenceEquals(entry.Value, texture))
                    s_scratch.Add(entry.Key);
            }

            foreach (int id in s_scratch)
                s_textures.Remove(id);
        }

        public static void InvalidateAll()
        {
            s_floats.Clear();
            s_vectors.Clear();
            s_textures.Clear();
            s_vectorArrays.Clear();
        }

        /// <summary>
        /// The check for the dump (UWShaderGlobalsDump): every remembered value against what Unity
        /// holds now, one line per id that differs - none when the cache is right. A line here means a
        /// global was written past this owner, or a destroyed texture was not invalidated. Returns
        /// how many differ.
        /// </summary>
        public static int AppendStale(StringBuilder text)
        {
            int stale = 0;

            foreach (KeyValuePair<int, float> entry in s_floats)
            {
                float now = Shader.GetGlobalFloat(entry.Key);

                if (!Same(now, entry.Value))
                    stale += AppendStaleEntry(text, entry.Key, entry.Value.ToString("R"), now.ToString("R"));
            }

            foreach (KeyValuePair<int, Vector4> entry in s_vectors)
            {
                Vector4 now = Shader.GetGlobalVector(entry.Key);

                if (!Same(now, entry.Value))
                    stale += AppendStaleEntry(text, entry.Key, entry.Value.ToString("R"), now.ToString("R"));
            }

            foreach (KeyValuePair<int, Texture> entry in s_textures)
            {
                Texture now = Shader.GetGlobalTexture(entry.Key);

                // Unity's equality: a destroyed texture counts as null on both sides.
                if (now != entry.Value)
                    stale += AppendStaleEntry(text, entry.Key, TextureName(entry.Value), TextureName(now));
            }

            foreach (KeyValuePair<int, Vector4[]> entry in s_vectorArrays)
            {
                Vector4[] now = Shader.GetGlobalVectorArray(entry.Key);
                bool same = now != null && now.Length >= entry.Value.Length;

                for (int at = 0; same && at < entry.Value.Length; at++)
                    same = Same(now[at], entry.Value[at]);

                if (!same)
                    stale += AppendStaleEntry(text, entry.Key, "vectors[" + entry.Value.Length + "]",
                        now != null ? "vectors[" + now.Length + "], other values" : "none");
            }

            return stale;
        }

        private static int AppendStaleEntry(StringBuilder text, int id, string cached, string now)
        {
            text.Append("stale in UWShaderGlobals: ").Append(UWShaderIds.GlobalName(id) ?? id.ToString())
                .Append(" cached ").Append(cached).Append(", set ").Append(now).Append('\n');

            return 1;
        }

        private static string TextureName(Texture texture)
        {
            return texture == null ? "none" : "\"" + texture.name + "\"";
        }

        private static bool Same(float a, float b)
        {
            return BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);
        }

        private static bool Same(Vector4 a, Vector4 b)
        {
            return Same(a.x, b.x) && Same(a.y, b.y) && Same(a.z, b.z) && Same(a.w, b.w);
        }

        private static bool Same(Vector4[] a, Vector4[] b)
        {
            for (int at = 0; at < a.Length; at++)
            {
                if (!Same(a[at], b[at]))
                    return false;
            }

            return true;
        }
    }
}
