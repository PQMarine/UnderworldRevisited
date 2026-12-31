using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// ONE ICON PER PICTURE AND FILTER. An icon is a picture of the
    /// game's files as palette indices for the shader UW/IconPalette (UWUploadPixels.IconIndices) -
    /// it does not depend on the colour help or the palette rotation, both live in the shader's
    /// tables, so it never has to be rebuilt.
    ///
    /// Every place that shows an icon asks here: the inventory slots, the open container, the scroll
    /// arrows, the selected runes and the active spells, the conversation's edges and pictures, the
    /// options buttons, the icon on the pointer. Nothing keeps a dictionary of its own or builds a
    /// texture (and sprite) on every change.
    ///
    /// THE CACHE OWNS what it hands out: nobody destroys an icon or its sprite. The icons live as
    /// long as the game's data (the data import survives a scene restart, UWLevelArt) and are
    /// forgotten when it is read anew from another folder (another palette set behind the pictures).
    /// </summary>
    public static class UWIconCache
    {
        private struct Entry
        {
            public Texture2D Texture;

            public Sprite Sprite;
        }

        private static readonly Dictionary<(UWTexture, FilterMode), Entry> s_entries = new Dictionary<(UWTexture, FilterMode), Entry>();

        /// <summary>The palette set the cached icons were made from (one per data import).</summary>
        private static UWPalettes s_palettes;

        /// <summary>The icon texture of a picture (null for none).</summary>
        public static Texture2D Texture(UWTexture source, FilterMode filter)
        {
            if (source == null)
                return null;

            ForgetOtherData(source);

            (UWTexture, FilterMode) key = (source, filter);

            if (s_entries.TryGetValue(key, out Entry entry) && entry.Texture != null)
                return entry.Texture;

            entry.Texture = UWIconTextureBuilder.Build(source, filter);
            entry.Sprite = null;
            s_entries[key] = entry;

            return entry.Texture;
        }

        /// <summary>The icon as a sprite for an Image: the whole picture, pivot in the middle, one
        /// pixel per unit - what every classic Image made of an icon used.</summary>
        public static Sprite Sprite(UWTexture source, FilterMode filter)
        {
            Texture2D texture = Texture(source, filter);

            if (texture == null)
                return null;

            (UWTexture, FilterMode) key = (source, filter);
            Entry entry = s_entries[key];

            if (entry.Sprite == null)
            {
                entry.Sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
                s_entries[key] = entry;
            }

            return entry.Sprite;
        }

        /// <summary>Destroys every icon and sprite (when the data changes).</summary>
        private static void Clear()
        {
            foreach (Entry entry in s_entries.Values)
            {
                if (entry.Sprite != null)
                    Object.Destroy(entry.Sprite);

                if (entry.Texture != null)
                    Object.Destroy(entry.Texture);
            }

            s_entries.Clear();
            s_palettes = null;
        }

        /// <summary>Pictures of another data import: the old icons can never be asked for again.</summary>
        private static void ForgetOtherData(UWTexture source)
        {
            if (source.Palettes == s_palettes)
                return;

            if (s_palettes != null)
                Clear();

            s_palettes = source.Palettes;
        }

        /// <summary>With the editor's domain reload off the statics survive a play session.</summary>
        public static void Reset()
        {
            s_entries.Clear();
            s_palettes = null;
        }
    }
}
