using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The renderer's lookup tables are built engine-free
    /// (UWLookupTables) and Unity only uploads them (UWTextureFactory). Pinned: the bytes of every
    /// table against what the Unity builders (UWShadePalette, UWTextureArrayBuilder,
    /// UWPaletteEffects) put into their textures - CRC-32 of the raw texture data - with the colour
    /// help off and in two of its modes. The inverse cubes were never readable after their upload; theirs are
    /// pinned against the Unity builder's bytes.
    ///
    /// ONE KNOWN RUNTIME DIFFERENCE: with the colour help ON, a few cells of the palette 0 tables
    /// (the colour table, the XFER colours, the inverse cube) come out one step apart here and in
    /// Unity - UWColourFilter's float arithmetic rounds a value on the .5 edge differently under
    /// .NET and under Unity's Mono (2 to 15 bytes of 16384, never more than 1).
    /// Those three pins are this runtime's values; everything with the colour help off, and every
    /// other table, equals the Unity bytes.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLookupTables(DataImport data)
        {
            Check.Group("Lookup tables (UWLookupTables - cleanup step 6.2)");

            // The colour help as the scratch run set it: mode, strength, brightness, contrast.
            CheckShownTables(data, "off", Filter(UWColourFilter.ModeEnum.Off, 1f, 1f, 1f),
                0x80A74A7Bu, 0x011D6B9Fu, 0x89C459D5u, 0x5EB3EDFBu, 0x30CC0BFBu, 0x576346F9u, 0xD9ECBE4Bu);
            CheckShownTables(data, "green", Filter(UWColourFilter.ModeEnum.Green, 1f, 1.1f, 0.9f),
                0x85209BBCu, 0x4C4F567Cu, 0x05ED18DAu, 0x13B510BEu, 0xF539B747u, 0x377F9D28u, 0x1C1F4A2Cu);
            CheckShownTables(data, "red", Filter(UWColourFilter.ModeEnum.Red, 0.6f, 1.1f, 0.9f),
                0xE7C5671Eu, 0x588CF7F5u, 0xDA73BCAFu, 0x1CCEB443u, 0x657BA5EAu, 0x59AB7F4Eu, 0x7D9FED25u);

            ExpectTable("shade table", UWLookupTables.ShadeTable(data.GameData, false), 16 * 8, 0x041D66B6u);
            ExpectTable("shade table, diagonal stretch", UWLookupTables.ShadeTable(data.GameData, true), 16 * 8, 0x5985B459u);
            ExpectTable("rotation table", UWLookupTables.RotationTable(data.GameData.Profile.Game), 256 * 60 * 4, 0xBB726572u);
            ExpectTable("XFER colours raw", UWLookupTables.XferColours(data.GameData, null), 256 * 6 * 4, 0x30CC0BFBu);
            ExpectTable("light table effect raw", UWLookupTables.LightTableEffect(data.GameData, null), 256 * 48 * 4, 0x576346F9u);
            ExpectTable("inverse lookup raw", UWLookupTables.InverseLookup(data.GameData, null), 64 * 64 * 64, 0xD9ECBE4Bu);
            ExpectTable("raw palettes", UWLookupTables.RawPalettes(data.GameData), 256 * 8 * 4, 0xB83F5EA4u);
            ExpectTable("grime tint", UWLookupTables.GrimeTint(data.GameData.Palettes.GetPalette(0), data.GameData.Profile.Game), 256 * 4, 0xB53D1D93u);
            ExpectTable("material lookup", UWLookupTables.MaterialLookup(data.GameData.Profile.Game), 256 * 4, 0xDB3AA241u);
        }

        private static void CheckShownTables(DataImport data, string filterName, UWColourFilter filter, uint colour,
            uint palette3, uint mono, uint monoPalette5, uint xfer, uint lightEffect, uint inverse)
        {
            string suffix = ", colour help " + filterName;

            ExpectTable("colour table" + suffix, UWLookupTables.ColourTable(data.GameData, 0, false, filter, out bool usesMono),
                256 * 16 * 4, colour);
            ExpectBool("colour table uses LIGHT.DAT" + suffix, usesMono, false);
            ExpectTable("colour table, palette 3" + suffix, UWLookupTables.ColourTable(data.GameData, 3, false, filter, out _),
                256 * 16 * 4, palette3);
            ExpectTable("Night Vision table" + suffix, UWLookupTables.ColourTable(data.GameData, 0, true, filter, out usesMono),
                256 * 16 * 4, mono);
            ExpectBool("Night Vision table uses MONO.DAT" + suffix, usesMono, true);
            ExpectTable("Night Vision table, palette 5" + suffix, UWLookupTables.ColourTable(data.GameData, 5, true, filter, out _),
                256 * 16 * 4, monoPalette5);
            ExpectTable("XFER colours" + suffix, UWLookupTables.XferColours(data.GameData, filter), 256 * 6 * 4, xfer);
            ExpectTable("light table effect" + suffix, UWLookupTables.LightTableEffect(data.GameData, filter), 256 * 48 * 4,
                lightEffect);
            ExpectTable("inverse lookup" + suffix, UWLookupTables.InverseLookup(data.GameData, filter), 64 * 64 * 64, inverse);
        }

        private static UWColourFilter Filter(UWColourFilter.ModeEnum mode, float strength, float brightness, float contrast)
        {
            UWColourFilter filter = new UWColourFilter();

            filter.Set(mode, strength, brightness, contrast);

            return filter;
        }

        private static void ExpectTable(string name, byte[] bytes, int length, uint crc)
        {
            if (bytes == null)
            {
                Check.Fail("lookup table: " + name, "not built");

                return;
            }

            uint actualCrc = Crc32(bytes);

            if (bytes.Length == length && actualCrc == crc)
                Check.Pass("lookup table: " + name, string.Format("{0} bytes, CRC {1:X8}", length, crc));
            else
                Check.Fail("lookup table: " + name, string.Format("{0} bytes, CRC {1:X8}; expected {2} bytes, CRC {3:X8}",
                    bytes.Length, actualCrc, length, crc));
        }
    }
}
