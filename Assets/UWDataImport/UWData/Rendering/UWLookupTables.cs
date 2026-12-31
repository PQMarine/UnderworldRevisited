#nullable enable

using System;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE BYTES OF THE RENDERER'S LOOKUP TABLES. The
    /// contents are the game's rules (LIGHT.DAT, MONO.DAT, SHADES.DAT, XFER.DAT, the palette
    /// rotation, the hallucination's light table), so they are built here without an engine type
    /// (nothing that describes the game may hang on Unity), and
    /// UWTextureFactory only uploads them, with each table's format, colour space, filter and mip
    /// setting in one place. The self-check pins every table (LookupTables).
    ///
    /// Every method returns the bytes in texture order: row 0 first, x along the row. RGBA tables
    /// hold four bytes per cell (R G B A), index tables one. A null filter means raw colours (no
    /// colour help) - Remastered draws the world in raw colours and puts the colour help on
    /// afterwards, in its post-processing (UWRemasterRenderPath).
    /// </summary>
    public static class UWLookupTables
    {
        /// <summary>Width of the colour and rotation tables - one pixel per palette index.</summary>
        public const int PaletteSize = 256;

        public const int BytesPerColour = 4;

        /// <summary>Brightness steps, i.e. rows of the colour table. Corresponds to the blocks in
        /// LIGHT.DAT.</summary>
        public const int ShadeLevelCount = UWLightLevels.LevelCount;

        /// <summary>Tile distances, i.e. columns of the shade table.</summary>
        public const int DistanceCount = UWShades.ShadeTableLength;

        /// <summary>Player light levels, i.e. rows of the shade table.</summary>
        public const int LightLevelCount = UWShades.EntryCount;

        /// <summary>The palettes of PALS.DAT, the hallucination's choice (RNG &amp; 7).</summary>
        public const int RawPaletteCount = 8;

        /// <summary>Height of the rotation table - least common multiple of both
        /// rotation cycles.</summary>
        public static int RotationStepCount
        {
            get { return UWPaletteRotation.GetCycleLength(true, true); }
        }

        /// <summary>
        /// The colour table: for each palette index the colour it takes on at a given
        /// brightness step. Row 0 is the original colours, row 15 is black. 256 by 16, RGBA.
        /// monochromeUsed tells whether MONO.DAT was there to be used.
        /// </summary>
        public static byte[]? ColourTable(UWGameData data, int palette, bool monochrome, UWColourFilter filter,
            out bool monochromeUsed)
        {
            monochromeUsed = false;

            if (data == null)
                return null;

            // Another palette only for the hallucination's colours (UWHallucinationState).
            UWPalette loaded = GetPalette(data, palette);

            if (loaded == null)
                return null;

            UWMiscDataFiles.MonochromeMapping? mapping = monochrome ? data.MiscDataFiles.Monochrome : null;
            bool mono = mapping != null && mapping.IsLoaded;

            monochromeUsed = mono;

            byte[] pixels = new byte[PaletteSize * ShadeLevelCount * BytesPerColour];

            for (int level = 0; level < ShadeLevelCount; level++)
            {
                for (int index = 0; index < PaletteSize; index++)
                {
                    // MONO.DAT instead of LIGHT.DAT at light level 5, Night Vision
                    // (OpenAndApplyShadesDat_ovr142_0) - see UWShadePalette.MonochromeLightLevel.
                    byte shaded = mapping != null && mono
                        ? mapping.Remap(level, index)
                        : data.LightLevels.Remap(level, index);

                    // Colour help for colour vision deficiencies - the interface and the palette
                    // renderer both read their colours from this table (see UWColourVision).
                    Put(pixels, (level * PaletteSize) + index, Shown(loaded, shaded, filter));
                }
            }

            return pixels;
        }

        /// <summary>
        /// The shade table: for each player light level and each whole tile distance
        /// the brightness step. That is SHADES.DAT, computed out - see
        /// UWShades.GetShadeTable. 16 by 8, one byte each.
        ///
        /// The shader interpolates between two columns, which is why the step is stored here
        /// raw and not already as a colour.
        /// </summary>
        public static byte[]? ShadeTable(UWGameData data, bool diagonalStretch)
        {
            if (data == null || !data.Shades.IsLoaded)
                return null;

            byte[] pixels = new byte[DistanceCount * LightLevelCount];

            for (int light = 0; light < LightLevelCount; light++)
            {
                byte[]? shades = data.Shades.GetShadeTable(light, diagonalStretch);

                for (int distance = 0; distance < DistanceCount; distance++)
                    pixels[(light * DistanceCount) + distance] =
                        shades != null ? shades[distance] : (byte)0;
            }

            return pixels;
        }

        /// <summary>
        /// The rotation table: for each palette index and each step of the palette rotation the
        /// index currently visible there. Indices outside the lava and
        /// water ranges stand still, their row is the same in every step. 256 by
        /// RotationStepCount, RGBA.
        ///
        /// The value is stored in the red channel as index divided by 255. The shader multiplies it
        /// back by 255 and rounds.
        /// </summary>
        public static byte[] RotationTable(UWGame game)
        {
            int steps = RotationStepCount;
            byte[] pixels = new byte[PaletteSize * steps * BytesPerColour];

            for (int step = 0; step < steps; step++)
            {
                for (int index = 0; index < PaletteSize; index++)
                {
                    byte source = (byte)UWPaletteRotation.GetSourceIndex(game, index, step);

                    Put(pixels, (step * PaletteSize) + index, new UWColor32(source, 0, 0, 255));
                }
            }

            return pixels;
        }

        /// <summary>
        /// THE TRANSLUCENT COLOURS AS THE ORIGINAL MIXES THEM: the
        /// cube that turns a colour of the picture back into its palette index
        /// (UWTransparencyTables.BuildInverseLookup), built from the colours exactly as the
        /// colour table shows them - colour help included, so the picture's own colours are
        /// found again. InverseLookupSize cubed, one byte each.
        /// </summary>
        public static byte[]? InverseLookup(UWGameData data, UWColourFilter filter)
        {
            if (data == null)
                return null;

            UWPalette palette = data.Palettes.GetPalette(0);
            UWColor32[] colours = new UWColor32[PaletteSize];

            for (int i = 0; i < PaletteSize; i++)
                colours[i] = Shown(palette, i, filter);

            return UWTransparencyTables.BuildInverseLookup(colours);
        }

        /// <summary>
        /// For every table of XFER.DAT (rows) and every background index (columns) the colour the
        /// table turns it into - the table and the palette in one step, so the shader needs one
        /// lookup after the inverse one. 256 by UWTransparencyTables.Count, RGBA.
        /// </summary>
        public static byte[]? XferColours(UWGameData data, UWColourFilter filter)
        {
            if (data == null
                || !data.TransparencyTables.IsLoaded)
                return null;

            UWPalette palette = data.Palettes.GetPalette(0);
            int tables = UWTransparencyTables.Count;
            byte[] pixels = new byte[PaletteSize * tables * BytesPerColour];

            for (int table = 0; table < tables; table++)
            {
                for (int index = 0; index < PaletteSize; index++)
                {
                    byte result = data.TransparencyTables.Apply((UWTransparencyTables.FadeTable)table, index);

                    Put(pixels, (table * PaletteSize) + index, Shown(palette, result, filter));
                }
            }

            return pixels;
        }

        /// <summary>
        /// The hallucination's light table effect (UWHallucinationState.LightTableEffect) as a
        /// colour table like ColourTable, but three times as tall: sixteen levels each for
        /// everything else, floors and walls (UWPaletteLookup's UWSurfacePart picks the part). For
        /// every index and level the colour of the index UWHallucinationState.BuildLightTableEffect
        /// maps it to - bands of green, grey and purple by distance (an approximation after the
        /// user's screenshots of the original). 256 wide, RGBA; the rows are the length / 1024.
        /// </summary>
        public static byte[]? LightTableEffect(UWGameData data, UWColourFilter filter)
        {
            if (data == null)
                return null;

            byte[] table = UWHallucinationState.BuildLightTableEffect();
            int rows = table.Length / PaletteSize;

            UWPalette palette = data.Palettes.GetPalette(0);
            byte[] pixels = new byte[PaletteSize * rows * BytesPerColour];

            for (int level = 0; level < rows; level++)
            {
                for (int index = 0; index < PaletteSize; index++)
                    Put(pixels, (level * PaletteSize) + index,
                        Shown(palette, table[(level * PaletteSize) + index], filter));
            }

            return pixels;
        }

        /// <summary>
        /// The eight palettes as they are, one row each (256 by 8, RGBA), for Remastered while the
        /// hallucination swaps the palette (UWHallucinationState.PaletteEffect): its surfaces know
        /// their palette index (the index array, the index atlases, the model faces' vertex) and
        /// take the colour of that index from the row of the hallucination's palette, then light it
        /// as usual. Raw colours - Remastered puts the colour help on in its post-processing.
        /// </summary>
        public static byte[]? RawPalettes(UWGameData data)
        {
            if (data == null)
                return null;

            byte[] pixels = new byte[PaletteSize * RawPaletteCount * BytesPerColour];

            for (int paletteIndex = 0; paletteIndex < RawPaletteCount; paletteIndex++)
            {
                UWPalette palette = GetPalette(data, paletteIndex);

                for (int index = 0; index < PaletteSize; index++)
                    Put(pixels, (paletteIndex * PaletteSize) + index, Shown(palette, index, null));
            }

            return pixels;
        }

        /// <summary>The grime's colour tables (UWGrimeTint), one row per tone: 256 by
        /// UWGrimeTint.ToneCount, one byte each - the palette index a grimy pixel takes.</summary>
        public static byte[] GrimeTint(UWPalette palette, UWGame game)
        {
            byte[] all = new byte[UWGrimeTint.PaletteSize * UWGrimeTint.ToneCount];

            for (int row = 0; row < UWGrimeTint.ToneCount; row++)
                Array.Copy(UWGrimeTint.Build(palette, game, (UWGrimeTint.ToneEnum)row), 0, all, row * UWGrimeTint.PaletteSize,
                    UWGrimeTint.PaletteSize);

            return all;
        }

        /// <summary>
        /// The surface table for the "Remastered" render mode: for each of the 256
        /// palette indices, what kind of material it is (256 by 1, RGBA).
        ///
        /// WHY VIA THE PALETTE: the original has no material data, but its palette
        /// is ordered. Two ranges are assigned and treated specially by the game itself,
        /// because it ROTATES them (see UWPaletteRotation): 16 to 23 is lava, 48 to
        /// 63 is water. Whatever is painted in these colours in a texture IS lava or
        /// water - regardless of which texture it appears in.
        ///
        /// This yields per index:
        ///   R = gloss factor applied to the gloss strength (0.5 is neutral). Water reflects,
        ///       lava barely, stone lies in between.
        ///   G = emission. Only lava glows; that way it glimmers even without a light source
        ///       and drives the bloom.
        ///   B = metal. NOT BUILT - there is no assigned range for metal in the palette,
        ///       and guessing would be wrong here. Stays zero.
        ///
        /// A table of 256 entries instead of a third texture per slice: the index is
        /// already stored pixel by pixel in the index array (UWTextureArrayBuilder.BuildIndexed), and so
        /// the whole stage costs 1 KB instead of several megabytes.
        /// </summary>
        public static byte[] MaterialLookup(UWGame game)
        {
            byte[] pixels = new byte[PaletteSize * BytesPerColour];

            for (int index = 0; index < PaletteSize; index++)
            {
                byte gloss = 128;
                byte glow = 0;

                if (UWPaletteRotation.IsWaterIndex(game, index))
                    gloss = 255;
                else if (UWPaletteRotation.IsLavaIndex(game, index))
                {
                    gloss = 40;
                    glow = 255;
                }

                Put(pixels, index, new UWColor32(gloss, glow, 0, 255));
            }

            return pixels;
        }

        /// <summary>A palette of PALS.DAT, palette 0 where the index is not there.</summary>
        private static UWPalette GetPalette(UWGameData data, int palette)
        {
            try
            {
                return data.Palettes.GetPalette(palette);
            }
            catch (Exception)
            {
                return data.Palettes.GetPalette(0);
            }
        }

        /// <summary>A palette colour as the colour table shows it (colour help applied when a
        /// filter is given and on), or raw; always opaque.</summary>
        private static UWColor32 Shown(UWPalette palette, int index, UWColourFilter? filter)
        {
            UWColor32 colour = palette.GetUWColor(index);
            byte red = colour.R;
            byte green = colour.G;
            byte blue = colour.B;

            if (filter != null && filter.IsActive)
                filter.Apply(ref red, ref green, ref blue);

            return new UWColor32(red, green, blue, 255);
        }

        private static void Put(byte[] pixels, int cell, UWColor32 colour)
        {
            int offset = cell * BytesPerColour;

            pixels[offset] = colour.R;
            pixels[offset + 1] = colour.G;
            pixels[offset + 2] = colour.B;
            pixels[offset + 3] = colour.A;
        }
    }
}
