#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace UWDataImport.UWData
{
    /// <summary>A picture extended by a mod: the larger picture and where the original's top left lies in it.
    /// A view draws it at the original's place minus (Left, Top).</summary>
    public sealed class UWExtendedPicture
    {
        public readonly UWTexture Picture;

        public int Left;

        public int Top;

        /// <summary>The mod whose pixels these are.</summary>
        public string? ModId;

        /// <summary>Made from the other hand's picture, mirrored (UW1's left hand).</summary>
        public bool Mirrored;

        public UWExtendedPicture(UWTexture picture)
        {
            Picture = picture;
        }
    }

    /// <summary>
    /// COMPOSING AN EXTENDED PICTURE: the pack's pixels
    /// around the original's, which come from the player's own files. Where both have a pixel the original's wins,
    /// so a pack holds only what the artist added and cannot change the original. It stays palette indices: the
    /// palette effects, the colour modes and UW2's skin colours act on the extension as on the original.
    /// </summary>
    public static class UWPictureExtension
    {
        /// <summary>The palette's first transparent index, -1 for none.</summary>
        public static int TransparentIndex(UWTexture picture)
        {
            UWColor32[] palette = picture.PaletteColours();

            for (int at = 0; at < palette.Length; at++)
            {
                if (palette[at].A == 0)
                    return at;
            }

            return -1;
        }

        /// <summary>
        /// The extended picture: the pack's picture (width x height, rows top-down, alpha below 128 is no
        /// pixel) with the original at (left, top) in it. The two need not overlap; the result covers both.
        /// The pack's colours are taken to the original's palette (the nearest colour). Null with a reason where
        /// the palette has no transparent colour or the sizes do not match.
        /// </summary>
        public static UWExtendedPicture? Compose(UWTexture original, UWColor32[] pack, int width, int height, int left, int top,
            out string? problem)
        {
            problem = null;

            if (!original.HasPixels)
            {
                problem = "no original picture";

                return null;
            }

            if (pack == null || width <= 0 || height <= 0 || pack.Length != width * height)
            {
                problem = "the picture's size does not match its pixels";

                return null;
            }

            int clear = TransparentIndex(original);

            if (clear < 0)
            {
                problem = "the original's palette has no transparent colour";

                return null;
            }

            UWColor32[] palette = original.PaletteColours();
            byte[] packIndices = UWPicturePack.ToIndices(original, pack);
            int originalWidth = original.Width;
            int originalHeight = original.Height;
            int minX = Math.Min(0, left);
            int minY = Math.Min(0, top);
            int canvasWidth = Math.Max(width, left + originalWidth) - minX;
            int canvasHeight = Math.Max(height, top + originalHeight) - minY;
            byte[] canvas = new byte[canvasWidth * canvasHeight];

            for (int at = 0; at < canvas.Length; at++)
                canvas[at] = (byte)clear;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int packIndex = (y * width) + x;

                    if (pack[packIndex].A >= 128)
                        canvas[((y - minY) * canvasWidth) + (x - minX)] = packIndices[packIndex];
                }
            }

            int originalX = left - minX;
            int originalY = top - minY;

            for (int y = 0; y < originalHeight; y++)
            {
                for (int x = 0; x < originalWidth; x++)
                {
                    int at = (y * originalWidth) + x;

                    if (at >= original.PaletteIndices.Length)
                        break;

                    byte index = original.PaletteIndices[at];

                    if (index < palette.Length && palette[index].A != 0)
                        canvas[((y + originalY) * canvasWidth) + x + originalX] = index;
                }
            }

            UWTexture picture = original.WithPixels(canvas);

            picture.Width = canvasWidth;
            picture.Height = canvasHeight;

            return new UWExtendedPicture(picture) { Left = originalX, Top = originalY };
        }

        /// <summary>
        /// The pack's picture mirrored left to right, with the original's place mirrored: the other hand's
        /// extension (UW1's left hand mirrors the right, Docs/WIDESCREEN-WEAPONS-PLAN.md 4.2). originalWidth is
        /// the width of the original the shift belongs to.
        /// </summary>
        public static UWColor32[] Mirror(UWColor32[] pack, int width, int height, int left, int originalWidth, out int mirroredLeft)
        {
            UWColor32[] mirrored = new UWColor32[pack.Length];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    mirrored[(y * width) + x] = pack[(y * width) + (width - 1 - x)];
            }

            mirroredLeft = width - left - originalWidth;

            return mirrored;
        }

        // ------------------------------------------------- For the artist (uwdump pack-strip, pack-check)

        /// <summary>
        /// WHERE THE ORIGINAL LIES IN A PAINTED PICTURE (pack-strip, decision 3: the artist paints on whole
        /// pictures): the place where the most of the original's pixels are found unchanged - each painted pixel
        /// taken to the palette's nearest colour, so a colour a program shifted a little still matches. A place
        /// with more than a twentieth of the original's pixels changed is no match. changed: the original's
        /// pixels painted over at the place found. False where the original is found nowhere.
        /// </summary>
        public static bool TryFindOriginal(UWTexture original, UWColor32[] painted, int width, int height,
            out int left, out int top, out int changed)
        {
            left = 0;
            top = 0;
            changed = 0;

            int originalWidth = original.Width, originalHeight = original.Height;

            if (originalWidth > width || originalHeight > height)
                return false;

            UWColor32[] palette = original.PaletteColours();
            byte[] paintedIndices = UWPicturePack.ToIndices(original, painted);
            List<int> opaque = new List<int>();

            for (int at = 0; at < originalWidth * originalHeight && at < original.PaletteIndices.Length; at++)
            {
                if (palette[original.PaletteIndices[at]].A != 0)
                    opaque.Add(at);
            }

            if (opaque.Count == 0)
                return false;

            int allowed = opaque.Count / 20;
            int best = int.MaxValue;

            for (int candidateTop = 0; candidateTop <= height - originalHeight; candidateTop++)
            {
                for (int candidateLeft = 0; candidateLeft <= width - originalWidth; candidateLeft++)
                {
                    int misses = 0;

                    foreach (int at in opaque)
                    {
                        int x = at % originalWidth, y = at / originalWidth;
                        int paintedAt = ((y + candidateTop) * width) + x + candidateLeft;

                        if (painted[paintedAt].A < 128 || !SameColour(palette[paintedIndices[paintedAt]], palette[original.PaletteIndices[at]]))
                        {
                            misses++;

                            if (misses > allowed || misses >= best)
                                break;
                        }
                    }

                    if (misses <= allowed && misses < best)
                    {
                        best = misses;
                        left = candidateLeft;
                        top = candidateTop;

                        if (best == 0)
                        {
                            changed = 0;

                            return true;
                        }
                    }
                }
            }

            changed = best == int.MaxValue ? 0 : best;

            return best != int.MaxValue;
        }

        /// <summary>
        /// THE NEW PIXELS ALONE (pack-strip): the painted picture without the pixels where the original has one,
        /// cut to what is left plus the original's place, so the pack holds only the artist's pixels. The
        /// original's place in the result is (newLeft, newTop). Null where nothing new was painted.
        /// </summary>
        public static UWColor32[]? Strip(UWTexture original, UWColor32[] painted, int width, int height, int left, int top,
            out int newWidth, out int newHeight, out int newLeft, out int newTop, out int newPixels)
        {
            UWColor32[] palette = original.PaletteColours();
            int originalWidth = original.Width, originalHeight = original.Height;
            int minX = left, minY = top, maxX = left + originalWidth - 1, maxY = top + originalHeight - 1;
            bool[] added = new bool[painted.Length];

            newPixels = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;

                    if (painted[at].A < 128)
                        continue;

                    int ox = x - left, oy = y - top;
                    bool isOriginal = ox >= 0 && oy >= 0 && ox < originalWidth && oy < originalHeight
                        && palette[original.PaletteIndices[(oy * originalWidth) + ox]].A != 0;

                    if (isOriginal)
                        continue;

                    added[at] = true;
                    newPixels++;
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            newWidth = maxX - minX + 1;
            newHeight = maxY - minY + 1;
            newLeft = left - minX;
            newTop = top - minY;

            if (newPixels == 0)
                return null;

            UWColor32[] stripped = new UWColor32[newWidth * newHeight];

            for (int y = 0; y < newHeight; y++)
            {
                for (int x = 0; x < newWidth; x++)
                {
                    int at = ((y + minY) * width) + x + minX;

                    if (added[at])
                        stripped[(y * newWidth) + x] = painted[at];
                }
            }

            return stripped;
        }

        /// <summary>The pack's opaque pixels whose colour is none of the palette's (pack-check): the game takes the
        /// nearest, which may not be what was painted.</summary>
        public static int CountOutsidePalette(UWTexture original, UWColor32[] pack)
        {
            HashSet<int> colours = new HashSet<int>();

            foreach (UWColor32 colour in original.PaletteColours())
            {
                if (colour.A != 0)
                    colours.Add((colour.R << 16) | (colour.G << 8) | colour.B);
            }

            int count = 0;

            foreach (UWColor32 pixel in pack)
            {
                if (pixel.A >= 128 && !colours.Contains((pixel.R << 16) | (pixel.G << 8) | pixel.B))
                    count++;
            }

            return count;
        }

        /// <summary>The pack's opaque pixels where the original has one (pack-check): the game keeps the original's.</summary>
        public static int CountOverlap(UWTexture original, UWColor32[] pack, int width, int height, int left, int top)
        {
            UWColor32[] palette = original.PaletteColours();
            int count = 0;

            for (int y = 0; y < original.Height; y++)
            {
                for (int x = 0; x < original.Width; x++)
                {
                    int px = x + left, py = y + top;

                    if (px < 0 || py < 0 || px >= width || py >= height)
                        continue;

                    if (pack[(py * width) + px].A >= 128 && palette[original.PaletteIndices[(y * original.Width) + x]].A != 0)
                        count++;
                }
            }

            return count;
        }

        /// <summary>The pixels with alpha neither 0 nor 255 (pack-check): the game takes below 128 as none, the rest as whole.</summary>
        public static int CountHalfClear(UWColor32[] pack)
        {
            int count = 0;

            foreach (UWColor32 pixel in pack)
            {
                if (pixel.A != 0 && pixel.A != 255)
                    count++;
            }

            return count;
        }

        private static bool SameColour(UWColor32 a, UWColor32 b)
        {
            return a.R == b.R && a.G == b.G && a.B == b.B;
        }

        // ------------------------------------------------- extend.json

        /// <summary>A folder's extend.json read: its default shift and the shifts of single pictures by index.</summary>
        public sealed class Shifts
        {
            public bool HasDefault;

            public int DefaultLeft;

            public int DefaultTop;

            public readonly Dictionary<int, (int Left, int Top)> Pictures = new Dictionary<int, (int Left, int Top)>();

            /// <summary>
            /// Where the original lies in a pack's picture: the picture's own entry here, then the PNG's grAb,
            /// then the file's default, then 0, 0.
            /// </summary>
            public (int Left, int Top) For(int index, UWPngReader.Image image)
            {
                if (Pictures.TryGetValue(index, out (int Left, int Top) shift))
                    return shift;

                if (image.HasGrab)
                    return (image.GrabX, image.GrabY);

                return HasDefault ? (DefaultLeft, DefaultTop) : (0, 0);
            }
        }

        /// <summary>No extend.json: every shift from the grAb or 0, 0.</summary>
        public static readonly Shifts NoShifts = new Shifts();

        /// <summary>An extend.json - { "default": { "left": 0, "top": 0 }, "pictures": { "012": { "left": 40, "top": 0 } } } -
        /// or null with the reason.</summary>
        public static Shifts? ParseShifts(string json, out string? error)
        {
            Dictionary<string, object?>? root = UWJsonReader.TryParseObject(json, out error);

            if (root == null)
                return null;

            Shifts shifts = new Shifts();
            Dictionary<string, object?>? defaultShift = UWJsonReader.GetObject(root, "default");

            if (defaultShift != null)
            {
                shifts.HasDefault = true;
                shifts.DefaultLeft = (int)UWJsonReader.GetNumber(defaultShift, "left", 0);
                shifts.DefaultTop = (int)UWJsonReader.GetNumber(defaultShift, "top", 0);
            }

            Dictionary<string, object?>? pictures = UWJsonReader.GetObject(root, "pictures");

            if (pictures != null)
            {
                foreach (KeyValuePair<string, object?> pair in pictures)
                {
                    if (!TryParseIndex(pair.Key, out int index) || !(pair.Value is Dictionary<string, object?> shift))
                    {
                        error = "\"" + pair.Key + "\" is no picture number with left and top";

                        return null;
                    }

                    shifts.Pictures[index] = ((int)UWJsonReader.GetNumber(shift, "left", 0), (int)UWJsonReader.GetNumber(shift, "top", 0));
                }
            }

            return shifts;
        }

        /// <summary>A picture's number as the pack names it: hex, "012" or "12".</summary>
        public static bool TryParseIndex(string name, out int index)
        {
            index = -1;

            return !string.IsNullOrEmpty(name) && name.Length <= 4
                && int.TryParse(name, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out index) && index >= 0;
        }
    }
}
