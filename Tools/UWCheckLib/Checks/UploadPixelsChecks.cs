using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The pixels of every picture the interface shows are made engine-free (UWUploadPixels) and Unity only uploads them
    /// (UWTextureFactory). Pinned: the row flip, both transparency rules (Keep: a transparent pixel keeps its colour and
    /// the colour help runs over it; Clear: 0,0,0,0), the keep mask (a mask of the wrong size changes nothing), and
    /// against the real data the icon indices and the eyes' index-0 keying.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUploadPixels()
        {
            Check.Group("Upload pixels (UWUploadPixels - cleanup step 5.4)");

            // Two by two, rows top down: an opaque red and a transparent green on top, an opaque
            // blue and a transparent grey below.
            UWColor32[] topDown =
            {
                new UWColor32(200, 0, 0, 255), new UWColor32(0, 200, 0, 0),
                new UWColor32(0, 0, 200, 255), new UWColor32(90, 90, 90, 0)
            };

            byte[] keep = UWUploadPixels.FromColours(topDown, 2, 2, null, UWUploadPixels.TransparentEnum.Keep);

            ExpectInt("upload: four bytes per pixel", keep.Length, 16);
            ExpectBool("upload: the bottom row comes first (blue, then the grey)",
                keep[2] == 200 && keep[3] == 255 && keep[4] == 90 && keep[7] == 0, true);
            ExpectBool("upload: Keep leaves a transparent pixel its colour",
                keep[12] == 0 && keep[13] == 200 && keep[15] == 0, true);

            byte[] clear = UWUploadPixels.FromColours(topDown, 2, 2, null, UWUploadPixels.TransparentEnum.Clear);

            ExpectBool("upload: Clear makes a transparent pixel 0,0,0,0",
                clear[12] == 0 && clear[13] == 0 && clear[14] == 0 && clear[15] == 0
                && clear[4] == 0 && clear[5] == 0, true);
            ExpectBool("upload: Clear keeps the opaque ones", clear[8] == 200 && clear[11] == 255, true);

            UWColourFilter filter = new UWColourFilter();

            filter.Set(UWColourFilter.ModeEnum.Red, 1f, 1f, 1f);

            byte red = 200;
            byte green = 0;
            byte blue = 0;

            filter.Apply(ref red, ref green, ref blue);

            byte[] filtered = UWUploadPixels.FromColours(topDown, 2, 2, filter, UWUploadPixels.TransparentEnum.Keep);

            ExpectBool("upload: the colour help runs over the opaque red",
                filtered[8] == red && filtered[9] == green && filtered[10] == blue, true);

            byte greyRed = 90;
            byte greyGreen = 90;
            byte greyBlue = 90;

            filter.Apply(ref greyRed, ref greyGreen, ref greyBlue);

            ExpectBool("upload: under Keep it runs over the transparent ones too",
                filtered[4] == greyRed && filtered[5] == greyGreen && filtered[6] == greyBlue, true);

            byte[] filteredClear = UWUploadPixels.FromColours(topDown, 2, 2, filter, UWUploadPixels.TransparentEnum.Clear);

            ExpectBool("upload: under Clear a transparent pixel stays 0,0,0,0 with the help on",
                filteredClear[4] == 0 && filteredClear[5] == 0 && filteredClear[6] == 0, true);

            UWColourFilter off = new UWColourFilter();

            ExpectBool("upload: an inactive filter changes nothing",
                System.Linq.Enumerable.SequenceEqual(UWUploadPixels.FromColours(topDown, 2, 2, off, UWUploadPixels.TransparentEnum.Keep),
                    keep), true);

            // The keep mask, top down: keep only the top-left pixel (the red, bottom-up the third).
            byte[] masked = UWUploadPixels.Keep(keep, 2, 2, new[] { true, false, false, false });

            ExpectBool("upload: the mask keeps the top-left pixel", masked[8] == 200 && masked[11] == 255, true);
            ExpectBool("upload: and clears the bottom-left one", masked[0] == 0 && masked[2] == 0 && masked[3] == 0, true);
            ExpectBool("upload: the mask works on a copy", keep[2] == 200, true);
            ExpectBool("upload: a mask of the wrong size changes nothing",
                System.Linq.Enumerable.SequenceEqual(UWUploadPixels.Keep(keep, 2, 2, new[] { false }), keep), true);

            // The plate legs' drop (UWPaperdollView): one column, three rows bottom up 1, 2, 3 moved down by one - 2, 3 and a
            // cleared top row.
            byte[] column = { 1, 1, 1, 255, 2, 2, 2, 255, 3, 3, 3, 255 };
            byte[] moved = UWUploadPixels.MoveDown(column, 1, 3, 1);

            ExpectBool("upload: moved down, the bottom row shows the one above it", moved[0] == 2 && moved[3] == 255, true);
            ExpectBool("upload: moved down, the middle row shows the top one", moved[4] == 3, true);
            ExpectBool("upload: moved down, the top row is 0,0,0,0",
                moved[8] == 0 && moved[9] == 0 && moved[10] == 0 && moved[11] == 0, true);
            ExpectBool("upload: moving works on a copy", column[0] == 1, true);
            ExpectBool("upload: moving by no rows changes nothing",
                System.Linq.Enumerable.SequenceEqual(UWUploadPixels.MoveDown(column, 1, 3, 0), column), true);
            ExpectBool("upload: moving by more rows than the picture has clears it",
                System.Linq.Enumerable.SequenceEqual(UWUploadPixels.MoveDown(column, 1, 3, 5), new byte[12]), true);
        }

        private static void CheckUploadPixelsData(DataImport data)
        {
            Check.Group("Upload pixels on the data (UWUploadPixels - cleanup step 5.4)");

            // An object icon (4-bit, auxiliary palette) as UWIconTextureBuilder built it.
            UWTexture icon = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, 232);
            UWColor32[] colours = icon.GetUWColor32();
            byte[] indices = icon.GetMainPaletteIndices();
            byte[] iconBytes = UWUploadPixels.IconIndices(icon);
            bool same = iconBytes.Length == icon.Width * icon.Height * 4;
            int offset = 0;

            for (int y = icon.Height - 1; y >= 0 && same; y--)
            {
                for (int x = 0; x < icon.Width; x++)
                {
                    int at = (y * icon.Width) + x;
                    byte index = indices != null && at < indices.Length ? indices[at] : (byte)0;
                    bool opaque = colours[at].A != 0;

                    same &= iconBytes[offset] == (opaque ? index : 0) && iconBytes[offset + 1] == 0 && iconBytes[offset + 2] == 0
                        && iconBytes[offset + 3] == (opaque ? 255 : 0);
                    offset += 4;
                }
            }

            ExpectBool("upload: a rune icon's indices and opacity as the icon builder made them", same, true);
        }
    }
}
