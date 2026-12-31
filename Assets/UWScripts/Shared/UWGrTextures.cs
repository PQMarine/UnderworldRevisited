using System.Collections.Generic;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAME'S PICTURES AS SHARED TEXTURES: one texture per
    /// picture (.GR type and index), filter and look, made once and kept for as long as the game's
    /// data is loaded (the data import itself survives a scene restart, UWLevelArt).
    ///
    /// THE LOOKS:
    ///   Icon    - palette indices for the shader UW/IconPalette (UWIconCache): inventory icons,
    ///             runes, spells, the options buttons, the scroll edges.
    ///   Picture - colours with the colour help, transparent pixels cleared, clamped: the modern
    ///             pages (UWModernHudArt.BuildPicture and BuildPanelPage).
    ///   Colours - colours with the colour help, transparent pixels keeping theirs, clamped: the
    ///             original's panel pages as the modern rune tablet shows them.
    ///   ZeroClear - colours with the colour help, clear in the picture's own colour 0 alone: the
    ///             second game's buttons, body and armour as its classic page draws them.
    ///   Opaque  - colours with the colour help, every pixel opaque: the second game's panel pages
    ///             and the open bag's back.
    ///
    /// THE COLOUR HELP is followed IN PLACE: when UWColourVision.Version has changed since a
    /// colour picture was made, the next Get uploads its pixels anew into the same texture, so
    /// whoever shows it never holds a destroyed one. A caller that sets a picture once and never
    /// asks again must therefore not take a colour picture from here if it is to keep the colours
    /// it was built with - the classic panels, the compass, the map and the frame make theirs with
    /// UWTextureFactory and own them (they follow the colour help when they are built).
    ///
    /// THE CACHE OWNS what it hands out: nobody destroys these textures.
    /// </summary>
    public static class UWGrTextures
    {
        public enum ModeEnum
        {
            Icon = 0,
            Picture = 1,
            Colours = 2,
            ZeroClear = 3,
            Opaque = 4
        }

        private sealed class Entry
        {
            public Texture2D Texture;

            public int ColourVersion;
        }

        private static readonly Dictionary<(UWTexture, FilterMode, ModeEnum), Entry> s_entries =
            new Dictionary<(UWTexture, FilterMode, ModeEnum), Entry>();

        /// <summary>The palette set the cached pictures were made from (one per data import).</summary>
        private static UWPalettes s_palettes;

        /// <summary>A picture of the game's files, or null without it (a missing index, a file with
        /// fewer pictures, an empty picture).</summary>
        public static UWTexture Source(UWTextures data, UWTexture.TextureTypes type, int index)
        {
            if (data == null)
                return null;

            UWTexture source;

            try
            {
                source = data.GetTextureByType(type, index);
            }
            catch
            {
                return null;
            }

            return source != null && source.Width > 0 && source.Height > 0 ? source : null;
        }

        /// <summary>A picture of the game's files in a look; null without it.</summary>
        public static Texture2D Get(UWTextures data, UWTexture.TextureTypes type, int index, FilterMode filter, ModeEnum mode)
        {
            UWTexture source = Source(data, type, index);

            if (source == null)
                return null;

            if (mode == ModeEnum.Icon)
                return UWIconCache.Texture(source, filter);

            ForgetOtherData(source);

            (UWTexture, FilterMode, ModeEnum) key = (source, filter, mode);
            int version = UWColourVision.Version;

            if (s_entries.TryGetValue(key, out Entry entry) && entry.Texture != null)
            {
                if (entry.ColourVersion != version)
                {
                    UWTextureFactory.Reupload(entry.Texture, Pixels(source, mode));
                    entry.ColourVersion = version;
                }

                return entry.Texture;
            }

            Texture2D texture = UWTextureFactory.Upload(Pixels(source, mode), source.Width, source.Height, filter,
                TextureWrapMode.Clamp, "UWGrTextures " + type + " " + index + " " + mode);

            s_entries[key] = new Entry { Texture = texture, ColourVersion = version };

            return texture;
        }

        /// <summary>A picture of the game's files as an icon sprite for an Image (UWIconCache.Sprite);
        /// null without it.</summary>
        public static Sprite IconSprite(UWTextures data, UWTexture.TextureTypes type, int index, FilterMode filter)
        {
            return UWIconCache.Sprite(Source(data, type, index), filter);
        }

        private static byte[] Pixels(UWTexture source, ModeEnum mode)
        {
            if (mode == ModeEnum.ZeroClear)
                return UWUploadPixels.FromPicture(UWPicture.FromZeroClear(source), UWColourVision.Filter);

            if (mode == ModeEnum.Opaque)
                return UWUploadPixels.FromPicture(UWPicture.FromOpaque(source), UWColourVision.Filter);

            return mode == ModeEnum.Picture
                ? UWUploadPixels.FromPicture(UWPicture.From(source), UWColourVision.Filter)
                : UWUploadPixels.FromTexture(source, UWColourVision.Filter);
        }

        /// <summary>Pictures of another data import (a new game folder): the old ones can never be
        /// asked for again.</summary>
        private static void ForgetOtherData(UWTexture source)
        {
            if (source.Palettes == s_palettes)
                return;

            foreach (Entry entry in s_entries.Values)
            {
                if (entry.Texture != null)
                    Object.Destroy(entry.Texture);
            }

            s_entries.Clear();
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
