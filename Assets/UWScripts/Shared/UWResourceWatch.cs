using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Reports when graphics resources pile up.
    ///
    /// REASON: after playing for a long time the screen can go dark, torch and inventory disappear,
    /// and the log fills with "Resource ID out of range in GetResource ... (max is 1048575)" - Unity
    /// has run out of IDs for graphics resources because somewhere textures or meshes keep being
    /// created that are never released. This watch shows where.
    ///
    /// A count is taken every 20 seconds. A message is only issued when a kind has grown by more than
    /// MinGrowth - then with the most frequent texture sizes, because the created
    /// textures usually carry no name, but their size reveals where they come from.
    /// </summary>
    public class UWResourceWatch : MonoBehaviour
    {
        private const float Interval = 20f;

        private const int MinGrowth = 200;

        private float _next;

        private int _textures = -1;

        private int _meshes = -1;

        private int _renderTextures = -1;

        private void Update()
        {
            if (Time.unscaledTime < _next)
                return;

            _next = Time.unscaledTime + Interval;

            Texture2D[] textures = Resources.FindObjectsOfTypeAll<Texture2D>();
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            int renderTextures = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;

            bool first = _textures < 0;
            bool grew = !first && (textures.Length - _textures > MinGrowth
                || meshes - _meshes > MinGrowth || renderTextures - _renderTextures > MinGrowth);

            if (grew)
            {
                Dictionary<string, int> bySize = new Dictionary<string, int>();

                foreach (Texture2D texture in textures)
                {
                    string key = (string.IsNullOrEmpty(texture.name) ? "(unnamed)" : texture.name)
                        + " " + texture.width + "x" + texture.height;
                    int count;

                    bySize.TryGetValue(key, out count);
                    bySize[key] = count + 1;
                }

                List<KeyValuePair<string, int>> sorted = new List<KeyValuePair<string, int>>(bySize);

                sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

                System.Text.StringBuilder text = new System.Text.StringBuilder();

                text.Append("Resources growing: textures ").Append(_textures).Append(" -> ").Append(textures.Length)
                    .Append(", Meshes ").Append(_meshes).Append(" -> ").Append(meshes)
                    .Append(", RenderTextures ").Append(_renderTextures).Append(" -> ").Append(renderTextures)
                    .Append(". Most frequent textures:");

                for (int at = 0; at < sorted.Count && at < 8; at++)
                    text.Append(" [").Append(sorted[at].Key).Append(": ").Append(sorted[at].Value).Append("]");

                Debug.LogWarning(text.ToString());
            }

            _textures = textures.Length;
            _meshes = meshes;
            _renderTextures = renderTextures;
        }
    }
}
