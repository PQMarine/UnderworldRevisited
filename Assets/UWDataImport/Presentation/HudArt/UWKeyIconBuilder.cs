#nullable enable

using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE KEY ICON UNDER THE MODERN CROSSHAIR (GitHub issue 30: the text "(unlock with the key)"
    /// was too large; every key of the original is named "a_key" anyway). A locked door shows beside its name the
    /// picture of the key in the bags that fits it (the key's own picture cut to the key, Crop), or where none fits
    /// a GENERIC KEY of our own drawing (no key of the game, so its shape tells nothing) with a red X over its
    /// middle, both with a dark outline - in palette 0's nearest colours.
    /// </summary>
    public static class UWKeyIconBuilder
    {
        /// <summary>The icon's colour before the palette's nearest is taken: the modern HUD's text (UWModernPalette.HudText).</summary>
        public static readonly UWColor32 InkWanted = new UWColor32(219, 219, 214, 255);

        /// <summary>The stroke's colour before the palette's nearest is taken: a clear red.</summary>
        public static readonly UWColor32 StrokeWanted = new UWColor32(200, 30, 30, 255);

        /// <summary>The outline's colour before the palette's nearest is taken.</summary>
        public static readonly UWColor32 DarkWanted = new UWColor32(0, 0, 0, 255);

        /// <summary>The palette 0 colour nearest to a wanted one - the icon keeps to the game's colours.</summary>
        public static UWColor32 Nearest(UWPalette palette, UWColor32 wanted)
        {
            UWColor32 colour = palette.GetUWColor(palette.GetNearestIndex(wanted.R, wanted.G, wanted.B));

            colour.A = 255;

            return colour;
        }

        /// <summary>
        /// The picture cut to its visible pixels and one transparent pixel round them (the key fills
        /// only a corner of its 16 x 16 picture and would look small beside the name). An empty one stays as it is.
        /// </summary>
        public static UWPicture Crop(UWPicture picture)
        {
            int left = picture.Width;
            int top = picture.Height;
            int right = -1;
            int bottom = -1;

            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    if (picture.Get(x, y).A == 0)
                        continue;

                    left = System.Math.Min(left, x);
                    right = System.Math.Max(right, x);
                    top = System.Math.Min(top, y);
                    bottom = System.Math.Max(bottom, y);
                }
            }

            if (right < 0)
                return picture;

            UWPicture cropped = new UWPicture(right - left + 3, bottom - top + 3);

            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                    cropped.Set(x - left + 1, y - top + 1, picture.Get(x, y));
            }

            return cropped;
        }

        /// <summary>The generic key: a ring, the shaft and two teeth ('X' the key, '.' nothing).</summary>
        private static readonly string[] s_key =
        {
            ".XX...........",
            "X..X..........",
            "X..XXXXXXXXXXX",
            "X..X.......X.X",
            ".XX........X.X"
        };

        /// <summary>The picture's size: the key with its outline, as long and as high as the game's keys (16 x 7
        /// with their own outline), the X on its middle.</summary>
        public const int NoKeyWidth = 16;

        public const int NoKeyHeight = 7;

        /// <summary>The height both pictures are scaled by (UWModernCrosshair): the same whole-pixel scale for each - a key
        /// cut to its picture is about this high, so a fitting key looks as the user approved it and the icon smaller.</summary>
        public const int ScaleHeight = 9;

        /// <summary>
        /// THE NO-KEY ICON: the generic key in ink, outlined in dark, and over its middle a red X (stroke) of five
        /// pixels each way, outlined in dark too.
        /// </summary>
        public static UWPicture BuildNoKey(UWColor32 ink, UWColor32 stroke, UWColor32 dark)
        {
            UWPicture icon = new UWPicture(NoKeyWidth, NoKeyHeight);
            bool[,] key = new bool[NoKeyWidth, NoKeyHeight];

            for (int y = 0; y < s_key.Length; y++)
            {
                for (int x = 0; x < s_key[y].Length; x++)
                    key[x + 1, y + 1] = s_key[y][x] == 'X';
            }

            Outline(icon, key, dark);

            for (int y = 0; y < NoKeyHeight; y++)
            {
                for (int x = 0; x < NoKeyWidth; x++)
                {
                    if (key[x, y])
                        icon.Set(x, y, ink);
                }
            }

            const int CentreX = 8;
            const int CentreY = 3;
            const int Reach = 2;
            bool[,] cross = new bool[NoKeyWidth, NoKeyHeight];

            for (int at = -Reach; at <= Reach; at++)
            {
                cross[CentreX + at, CentreY + at] = true;
                cross[CentreX + at, CentreY - at] = true;
            }

            Outline(icon, cross, dark);

            for (int y = 0; y < NoKeyHeight; y++)
            {
                for (int x = 0; x < NoKeyWidth; x++)
                {
                    if (cross[x, y])
                        icon.Set(x, y, stroke);
                }
            }

            return icon;
        }

        /// <summary>Every pixel next to a set one (eight ways) that is not set itself, in colour.</summary>
        private static void Outline(UWPicture picture, bool[,] set, UWColor32 colour)
        {
            int width = set.GetLength(0);
            int height = set.GetLength(1);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!set[x, y])
                        continue;

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx;
                            int ny = y + dy;

                            if (nx >= 0 && ny >= 0 && nx < width && ny < height && !set[nx, ny])
                                picture.Set(nx, ny, colour);
                        }
                    }
                }
            }
        }
    }
}
