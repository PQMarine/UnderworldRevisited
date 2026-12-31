using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ONE PLACE WHERE A PICTURE BECOMES A UNITY TEXTURE. The pixels are prepared engine-free
    /// (UWUploadPixels: rows turned bottom up, the colour help, the transparency rule, icon indices,
    /// keep masks, so that the interface does not hang on Unity); here they are only uploaded.
    ///
    /// Every texture is RGBA32 without mipmaps and stays readable (some callers read it back:
    /// the cursor scaling, the plate legs' drop, the shelf's keyed flasks). The filter, the wrap
    /// mode, the colour space and the name stay each caller's own.
    ///
    /// The caller owns what it gets here and destroys it; shared pictures come from UWGrTextures,
    /// UWIconCache and UWArtCache, which own theirs.
    ///
    /// The renderer's lookup tables are made here as well (see "Lookup tables" below); the world's
    /// texture arrays come from UWTextureCache.
    /// </summary>
    public static class UWTextureFactory
    {
        /// <summary>Finished bytes (UWUploadPixels: RGBA, the bottom row first) as a new texture.</summary>
        public static Texture2D Upload(byte[] rgba, int width, int height, FilterMode filter, TextureWrapMode wrap,
            string name, bool linear = false)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
            texture.name = name;
            texture.filterMode = filter;
            texture.wrapMode = wrap;
            texture.SetPixelData(rgba, 0);
            texture.Apply(false, false);

            return texture;
        }

        /// <summary>New bytes into a texture of this size that already exists (a picture following
        /// the colour help in place, UWGrTextures).</summary>
        public static void Reupload(Texture2D texture, byte[] rgba)
        {
            texture.SetPixelData(rgba, 0);
            texture.Apply(false, false);
        }

        /// <summary>A composed picture (UWHudArt and friends, rows top down) with the colour help,
        /// transparent pixels cleared - the modern HUD's art.</summary>
        public static Texture2D FromPicture(UWPicture picture, FilterMode filter, string name)
        {
            return Upload(UWUploadPixels.FromPicture(picture, UWColourVision.Filter), picture.Width, picture.Height, filter,
                TextureWrapMode.Clamp, name);
        }

        /// <summary>A composed picture with the game pictures' transparency rule (colours kept) - the
        /// Classic Wide frame, MAIN.BYT widened.</summary>
        public static Texture2D FromPictureKeepingColours(UWPicture picture, FilterMode filter, TextureWrapMode wrap, string name)
        {
            return Upload(UWUploadPixels.FromPicture(picture, UWColourVision.Filter, UWUploadPixels.TransparentEnum.Keep),
                picture.Width, picture.Height, filter, wrap, name);
        }

        /// <summary>One of the game's pictures in its colours with the colour help. The wrap mode is
        /// the caller's: Repeat is what a new texture has where a caller does not set one.</summary>
        public static Texture2D FromTexture(UWTexture texture, FilterMode filter, string name,
            TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            return Follow(Upload(UWUploadPixels.FromTexture(texture, UWColourVision.Filter), texture.Width, texture.Height, filter,
                wrap, name), texture);
        }

        // ------------------------------------------------- Following the colour help

        // EVERY GAME PICTURE FOLLOWS THE COLOUR HELP AT ONCE: with a filter switched in the Colours
        // window, every picture made here changes its colours without a restart. One rule instead
        // of a check in every owner: what FromTexture makes is remembered with its source, and a
        // change of the colour help (UWColourVision.Follow) uploads the pixels of every one still alive
        // anew IN PLACE - the same texture object, so sprites and images that show it keep working.
        // Owners that rebuild on UWColourVision.Version themselves (caches stamped with UWArtStamp)
        // lose nothing: their old texture is refreshed once more before it is replaced. Nobody
        // writes into a texture made here afterwards, so nothing of a caller's own is overwritten.
        // A copy made FROM such a texture (a scaled pointer, a keyed flask) is its owner's to rebuild.

        private sealed class FollowEntry
        {
            public Texture2D Texture;

            public UWTexture Source;
        }

        private static readonly List<FollowEntry> s_following = new List<FollowEntry>();

        /// <summary>The list's size at which destroyed textures are dropped from it next.</summary>
        private static int s_pruneAt = 256;

        private static Texture2D Follow(Texture2D texture, UWTexture source)
        {
            s_following.Add(new FollowEntry { Texture = texture, Source = source });

            if (s_following.Count >= s_pruneAt)
            {
                s_following.RemoveAll(entry => entry.Texture == null);
                s_pruneAt = Mathf.Max(256, s_following.Count * 2);
            }

            return texture;
        }

        /// <summary>The colour help changed (UWColourVision.Follow): every live picture made by
        /// FromTexture takes its pixels anew.</summary>
        public static void FollowColourHelp()
        {
            s_following.RemoveAll(entry => entry.Texture == null || entry.Source == null);

            foreach (FollowEntry entry in s_following)
            {
                if (entry.Texture.width == entry.Source.Width && entry.Texture.height == entry.Source.Height)
                    Reupload(entry.Texture, UWUploadPixels.FromTexture(entry.Source, UWColourVision.Filter));
            }
        }

        /// <summary>With the editor's domain reload off the statics survive a play session.</summary>
        public static void ResetFollowing()
        {
            s_following.Clear();
            s_pruneAt = 256;
        }

        /// <summary>The same pixels as FromTexture as Unity colours (rows bottom up), for the few
        /// pictures still put together on the Unity side (the compass composite, the help window's
        /// grey runes).</summary>
        public static Color32[] Colours(UWTexture texture)
        {
            return ToColours(UWUploadPixels.FromTexture(texture, UWColourVision.Filter));
        }

        /// <summary>An icon for the palette shader UW/IconPalette: palette indices in red, opacity in
        /// alpha, LINEAR so that no gamma curve touches the index (see UWIconTextureBuilder).</summary>
        public static Texture2D FromIndices(UWTexture texture, FilterMode filter, string name)
        {
            return Upload(UWUploadPixels.IconIndices(texture), texture.Width, texture.Height, filter, TextureWrapMode.Repeat,
                name, true);
        }

        /// <summary>Colours made on the Unity side (rows bottom up) - the procedural rings, circles,
        /// arrows and discs of the modern scheme.</summary>
        public static Texture2D FromColours(Color32[] bottomUp, int width, int height, FilterMode filter, TextureWrapMode wrap,
            string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.filterMode = filter;
            texture.wrapMode = wrap;
            texture.SetPixels32(bottomUp);
            texture.Apply(false, false);

            return texture;
        }

        /// <summary>A copy of a texture with the pixels outside a top-down keep mask transparent;
        /// the source's filter, wrap Clamp.</summary>
        public static Texture2D ApplyMask(Texture2D source, bool[] keepTopDown)
        {
            int width = source.width;
            int height = source.height;
            byte[] kept = UWUploadPixels.Keep(ToBytes(source.GetPixels32()), width, height, keepTopDown);

            return Upload(kept, width, height, source.filterMode, TextureWrapMode.Clamp, "UWModernHudArt keyed");
        }

        // ------------------------------------------------- Lookup tables

        // THE RENDERER'S LOOKUP TABLES: the bytes come engine-free from UWLookupTables, the texture
        // settings of every table live here - so the colour-space flags (colour tables linear =
        // false, index tables linear = true, no mipmaps on index textures) hold by construction.
        // Every table is Point, Clamp, without mipmaps and stays readable (the inverse cube
        // excepted). The caller owns what it gets: UWPaletteCommon the palette tables,
        // UWTextureCache the material lookup, UWPaletteEffects the grime tint.
        //
        // COLOUR SPACE (see UWShadePalette's class comment): a COLOUR table holds real colours and is
        // sRGB (linear = false); an INDEX table holds palette indices or steps and is linear, so no
        // gamma curve would ever touch an index. Today the project runs in gamma colour space and
        // Unity converts nothing - it only matters if the project is ever switched to linear.

        /// <summary>The colour table (UWLookupTables.ColourTable): LIGHT.DAT, or MONO.DAT for Night
        /// Vision, through palette palette (the hallucination's other palette) with the colour
        /// help.</summary>
        public static Texture2D ColourTable(DataImport data, int palette = 0, bool monochrome = false)
        {
            byte[] pixels = UWLookupTables.ColourTable(data?.GameData, palette, monochrome, UWColourVision.Filter, out bool mono);

            return pixels == null ? null : ColourTableFromRgba(mono ? "UWColourTable (mono)" : "UWColourTable", UWLookupTables.PaletteSize,
                UWLookupTables.ShadeLevelCount, pixels);
        }

        /// <summary>The shade table (UWLookupTables.ShadeTable), one byte per cell.</summary>
        public static Texture2D ShadeTable(DataImport data, bool diagonalStretch = false)
        {
            byte[] pixels = UWLookupTables.ShadeTable(data?.GameData, diagonalStretch);

            return pixels == null ? null : IndexTable("UWShadeTable", UWLookupTables.DistanceCount, UWLookupTables.LightLevelCount,
                TextureFormat.R8, pixels);
        }

        /// <summary>The rotation table (UWLookupTables.RotationTable): indices in red.</summary>
        public static Texture2D RotationTable(UWGame game)
        {
            return IndexTable("UWRotationTable", UWLookupTables.PaletteSize, UWLookupTables.RotationStepCount, TextureFormat.RGBA32,
                UWLookupTables.RotationTable(game));
        }

        /// <summary>The inverse cube of the XFER mixing (UWLookupTables.InverseLookup): indices, so
        /// linear (a Texture3D is), and not readable after the upload.</summary>
        public static Texture3D InverseLookup(DataImport data, bool colourHelp = true)
        {
            byte[] cubeBytes = UWLookupTables.InverseLookup(data?.GameData, colourHelp ? UWColourVision.Filter : null);

            if (cubeBytes == null)
                return null;

            int size = UWTransparencyTables.InverseLookupSize;
            Texture3D cube = new Texture3D(size, size, size, TextureFormat.R8, false);

            cube.name = colourHelp ? "UWInverseLookup" : "UWInverseLookup (raw)";
            cube.filterMode = FilterMode.Point;
            cube.wrapMode = TextureWrapMode.Clamp;
            cube.SetPixelData(cubeBytes, 0);
            cube.Apply(false, true);

            return cube;
        }

        /// <summary>What every table of XFER.DAT makes of every index (UWLookupTables.XferColours).</summary>
        public static Texture2D XferColours(DataImport data, bool colourHelp = true)
        {
            byte[] pixels = UWLookupTables.XferColours(data?.GameData, colourHelp ? UWColourVision.Filter : null);

            return pixels == null ? null : ColourTableFromRgba(colourHelp ? "UWXferColours" : "UWXferColours (raw)",
                UWLookupTables.PaletteSize, UWTransparencyTables.Count, pixels);
        }

        /// <summary>The hallucination's light table effect (UWLookupTables.LightTableEffect).</summary>
        public static Texture2D LightTableEffect(DataImport data, bool colourHelp = true)
        {
            byte[] pixels = UWLookupTables.LightTableEffect(data?.GameData, colourHelp ? UWColourVision.Filter : null);

            return pixels == null ? null : ColourTableFromRgba(colourHelp ? "UWLightTableEffect" : "UWLightTableEffect (raw)",
                UWLookupTables.PaletteSize, pixels.Length / (UWLookupTables.PaletteSize * UWLookupTables.BytesPerColour), pixels);
        }

        /// <summary>The eight palettes in raw colours (UWLookupTables.RawPalettes), for Remastered.</summary>
        public static Texture2D RawPalettes(DataImport data)
        {
            byte[] pixels = UWLookupTables.RawPalettes(data?.GameData);

            return pixels == null ? null : ColourTableFromRgba("UWRawPalettes", UWLookupTables.PaletteSize, UWLookupTables.RawPaletteCount,
                pixels);
        }

        /// <summary>The grime's colour tables (UWLookupTables.GrimeTint): palette indices.</summary>
        public static Texture2D GrimeTintTable(UWPalette palette, UWGame game)
        {
            return IndexTable("UW Grime Tint", UWGrimeTint.PaletteSize, UWGrimeTint.ToneCount, TextureFormat.R8,
                UWLookupTables.GrimeTint(palette, game));
        }

        /// <summary>Remastered's gloss and glow per palette index (UWLookupTables.MaterialLookup) -
        /// looked up by index, so linear like an index table.</summary>
        public static Texture2D MaterialLookup(UWGame game)
        {
            return IndexTable("UWSurfaces", UWLookupTables.PaletteSize, 1, TextureFormat.RGBA32, UWLookupTables.MaterialLookup(game));
        }

        /// <summary>A table of real colours: RGBA, sRGB (linear = false).</summary>
        private static Texture2D ColourTableFromRgba(string name, int width, int height, byte[] rgba)
        {
            return Table(name, width, height, TextureFormat.RGBA32, false, rgba);
        }

        /// <summary>A table of indices or steps: linear, whatever its format.</summary>
        private static Texture2D IndexTable(string name, int width, int height, TextureFormat format, byte[] bytes)
        {
            return Table(name, width, height, format, true, bytes);
        }

        private static Texture2D Table(string name, int width, int height, TextureFormat format, bool linear, byte[] bytes)
        {
            Texture2D table = new Texture2D(width, height, format, false, linear);

            table.name = name;
            table.filterMode = FilterMode.Point;
            table.wrapMode = TextureWrapMode.Clamp;
            table.SetPixelData(bytes, 0);
            table.Apply(false, false);

            return table;
        }

        /// <summary>Upload bytes as Unity colours.</summary>
        public static Color32[] ToColours(byte[] rgba)
        {
            Color32[] colours = new Color32[rgba.Length / UWUploadPixels.BytesPerPixel];

            for (int at = 0, offset = 0; at < colours.Length; at++, offset += UWUploadPixels.BytesPerPixel)
                colours[at] = new Color32(rgba[offset], rgba[offset + 1], rgba[offset + 2], rgba[offset + 3]);

            return colours;
        }

        /// <summary>Unity colours as upload bytes.</summary>
        public static byte[] ToBytes(Color32[] colours)
        {
            byte[] bytes = new byte[colours.Length * UWUploadPixels.BytesPerPixel];

            for (int at = 0, offset = 0; at < colours.Length; at++, offset += UWUploadPixels.BytesPerPixel)
            {
                bytes[offset] = colours[at].r;
                bytes[offset + 1] = colours[at].g;
                bytes[offset + 2] = colours[at].b;
                bytes[offset + 3] = colours[at].a;
            }

            return bytes;
        }
    }
}
