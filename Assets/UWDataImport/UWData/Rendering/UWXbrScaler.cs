#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TEXTURES' xBR SCALER: the xBR edge
    /// interpolation of level 1 at twice the size, written here after the published description of Hyllian's algorithm
    /// (no code taken over). Each source pixel becomes four; for each of its corners the two diagonals of its 5x5
    /// neighbourhood are weighed by colour distance, and where the edge runs across the corner that quarter takes half of
    /// the nearer neighbour's colour. The textures repeat, so the neighbourhood wraps round. Twice applied it gives 4x.
    /// Pixels are packed 0xAABBGGRR (R in the low byte); alpha stays opaque.
    ///
    /// FAST: every distance the corners
    /// weigh is between two pixels side by side, one above the other or diagonal, so the four kinds are worked out once
    /// per pixel (Distance) and looked up; the wrapped rows and columns come from tables instead of a
    /// remainder per neighbour.
    /// </summary>
    public static class UWXbrScaler
    {
        /// <summary>The weights of the colour distance on Y, U and V (the luma counts most).</summary>
        private const float LumaWeight = 48f;

        private const float UWeight = 7f;

        private const float VWeight = 6f;

        /// <summary>The cross diagonal counts four times against the four edges beside it.</summary>
        private const float CrossWeight = 4f;

        /// <summary>How far the neighbourhood reaches from a pixel: two each way.</summary>
        private const int Reach = 2;

        /// <summary>passes times twice the size: 1 gives 2x, 2 gives 4x. The source unchanged.</summary>
        public static uint[] Scale(uint[] source, int width, int height, int passes)
        {
            uint[] image = source;
            int currentWidth = width;
            int currentHeight = height;

            for (int pass = 0; pass < passes; pass++)
            {
                image = Scale2x(image, currentWidth, currentHeight);
                currentWidth *= 2;
                currentHeight *= 2;
            }

            return image;
        }

        /// <summary>The distances a pass looks up, each pixel's to its neighbour on the right, below, below right and below
        /// left; and the wrapped columns and rows (index + Reach for -Reach to the size + Reach - 1).</summary>
        private sealed class Pass
        {
            public readonly float[] Right;
            public readonly float[] Down;
            public readonly float[] DownRight;
            public readonly float[] DownLeft;
            public readonly int[] Column;
            public readonly int[] Row;

            public Pass(int width, int height)
            {
                int count = width * height;

                Right = new float[count];
                Down = new float[count];
                DownRight = new float[count];
                DownLeft = new float[count];
                Column = new int[width + (2 * Reach)];
                Row = new int[height + (2 * Reach)];
            }

            public int At(int x, int y)
            {
                return Row[y + Reach] + Column[x + Reach];
            }

            /// <summary>The distance between two diagonal neighbours.</summary>
            public float Diagonal(int x1, int y1, int x2, int y2)
            {
                if (y2 < y1)
                {
                    int x = x1;
                    x1 = x2;
                    x2 = x;
                    y1 = y2;
                }

                return x2 > x1 ? DownRight[At(x1, y1)] : DownLeft[At(x1, y1)];
            }
        }

        /// <summary>One pass, twice the size.</summary>
        public static uint[] Scale2x(uint[] source, int width, int height)
        {
            int count = width * height;
            float[] luma = new float[count];
            float[] u = new float[count];
            float[] v = new float[count];

            for (int at = 0; at < count; at++)
            {
                uint pixel = source[at];
                float r = pixel & 0xFF;
                float g = (pixel >> 8) & 0xFF;
                float b = (pixel >> 16) & 0xFF;

                luma[at] = 0.299f * r + 0.587f * g + 0.114f * b;
                u[at] = -0.169f * r - 0.331f * g + 0.5f * b;
                v[at] = 0.5f * r - 0.419f * g - 0.081f * b;
            }

            Pass pass = new Pass(width, height);

            for (int x = -Reach; x < width + Reach; x++)
                pass.Column[x + Reach] = Wrap(x, width);

            for (int y = -Reach; y < height + Reach; y++)
                pass.Row[y + Reach] = Wrap(y, height) * width;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = pass.At(x, y);

                    pass.Right[at] = Distance(luma, u, v, at, pass.At(x + 1, y));
                    pass.Down[at] = Distance(luma, u, v, at, pass.At(x, y + 1));
                    pass.DownRight[at] = Distance(luma, u, v, at, pass.At(x + 1, y + 1));
                    pass.DownLeft[at] = Distance(luma, u, v, at, pass.At(x - 1, y + 1));
                }
            }

            int outWidth = width * 2;
            uint[] scaled = new uint[count * 4];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int outIndex = (y * 2) * outWidth + x * 2;

                    // The four corners as "down right" with the neighbourhood mirrored: x by sx, y by sy.
                    scaled[outIndex] = Corner(source, pass, x, y, -1, -1);
                    scaled[outIndex + 1] = Corner(source, pass, x, y, 1, -1);
                    scaled[outIndex + outWidth] = Corner(source, pass, x, y, -1, 1);
                    scaled[outIndex + outWidth + 1] = Corner(source, pass, x, y, 1, 1);
                }
            }

            return scaled;
        }

        private static int Wrap(int value, int size)
        {
            int wrapped = value % size;

            return wrapped < 0 ? wrapped + size : wrapped;
        }

        private static float Distance(float[] y, float[] u, float[] v, int a, int b)
        {
            return LumaWeight * Math.Abs(y[a] - y[b]) + UWeight * Math.Abs(u[a] - u[b])
                + VWeight * Math.Abs(v[a] - v[b]);
        }

        /// <summary>The corner of e towards (sx, sy): e its pixel, f the one beside it that way, h the one below it that way,
        /// i the diagonal; the far ones as in the published layout (c, g, d, b, f4, i4, h5, i5). Every distance is
        /// looked up (Pass.Diagonal, Right, Down); the sums in the order the first version added them.</summary>
        private static uint Corner(uint[] source, Pass pass, int x, int y, int sx, int sy)
        {
            int xf = x + sx;
            int yh = y + sy;

            float across = pass.Diagonal(x, y, xf, y - sy)                 // e, c
                + pass.Diagonal(x, y, x - sx, yh)                            // e, g
                + pass.Diagonal(xf, yh, x + 2 * sx, y)                       // i, f4
                + pass.Diagonal(xf, yh, x, y + 2 * sy)                       // i, h5
                + CrossWeight * pass.Diagonal(x, yh, xf, y);                   // h, f
            float along = pass.Diagonal(x, yh, x - sx, y)                  // h, d
                + pass.Diagonal(x, yh, xf, y + 2 * sy)                       // h, i5
                + pass.Diagonal(xf, y, x + 2 * sx, yh)                       // f, i4
                + pass.Diagonal(xf, y, x, y - sy)                            // f, b
                + CrossWeight * pass.Diagonal(x, y, xf, yh);                   // e, i

            int e = pass.At(x, y);

            if (across >= along)
                return source[e];

            float toF = pass.Right[pass.At(Math.Min(x, xf), y)];
            float toH = pass.Down[pass.At(x, Math.Min(y, yh))];
            int near = toF <= toH ? pass.At(xf, y) : pass.At(x, yh);

            return Half(source[e], source[near]);
        }

        // ------------------------------------------------- Sprites

        /// <summary>The weight of a difference in opacity, per step of 0..255: as far as the most different luma, so the
        /// outline against the clear counts as an edge.</summary>
        private const float AlphaWeight = 48f;

        /// <summary>From this opacity on a scaled sprite pixel is shown: half of 255, the billboards' cutoff of 0.5, so a
        /// corner mixed half with the clear stays (the comparison sheets the user chose from).</summary>
        public const float SpriteShownFrom = 127.5f;

        /// <summary>
        /// THE SPRITES' xBR: the same edge rule on a picture with clear pixels. Clear counts as a colour of its own (AlphaWeight), outside the
        /// picture is clear (sprites do not repeat), and two pixels are mixed by their opacity, so a clear neighbour gives
        /// its corner no dark seam but half the opacity. Between the passes the opacity stays as mixed; at the end a pixel is
        /// shown from SpriteShownFrom on and clear below it - the hard edge. Pixels 0xAABBGGRR; alpha must be 0 or 255.
        /// clampEdges: outside is the nearest edge pixel instead of clear, for a picture without clear pixels (a door, a
        /// model's texture), whose corners would else round off into holes.
        /// </summary>
        public static uint[] ScaleSprite(uint[] source, int width, int height, int passes, bool clampEdges = false)
        {
            int count = width * height;
            float[] r = new float[count];
            float[] g = new float[count];
            float[] b = new float[count];
            float[] a = new float[count];

            for (int at = 0; at < count; at++)
            {
                uint pixel = source[at];

                a[at] = pixel >> 24;
                r[at] = a[at] > 0f ? pixel & 0xFF : 0f;
                g[at] = a[at] > 0f ? (pixel >> 8) & 0xFF : 0f;
                b[at] = a[at] > 0f ? (pixel >> 16) & 0xFF : 0f;
            }

            int currentWidth = width;
            int currentHeight = height;

            for (int pass = 0; pass < passes; pass++)
            {
                SpritePass(ref r, ref g, ref b, ref a, currentWidth, currentHeight, clampEdges);
                currentWidth *= 2;
                currentHeight *= 2;
            }

            uint[] scaled = new uint[currentWidth * currentHeight];

            for (int at = 0; at < scaled.Length; at++)
            {
                if (a[at] < SpriteShownFrom)
                    continue;

                scaled[at] = 0xFF000000u | ((uint)UWRounding.HalfToEven(b[at]) << 16) | ((uint)UWRounding.HalfToEven(g[at]) << 8)
                    | (uint)UWRounding.HalfToEven(r[at]);
            }

            return scaled;
        }

        /// <summary>
        /// A sprite with translucent pixels as well (the second game's people: nearly
        /// every frame of theirs has a translucent shadow at the feet, and such pictures must not be left whole): the opaque part
        /// by ScaleSprite with the translucent pixels taken as clear, and where that leaves a pixel clear while the source
        /// pixel under it is translucent, that pixel enlarged as it is. A ghost, translucent throughout, so stays as plainly
        /// enlarged; a figure gets its round outline and keeps its shadow.
        /// </summary>
        public static uint[] ScaleSpriteKeepingTranslucent(uint[] source, int width, int height, int passes, bool clampEdges = false)
        {
            uint[] opaque = new uint[source.Length];

            for (int at = 0; at < source.Length; at++)
                opaque[at] = source[at] >> 24 == 255 ? source[at] : 0u;

            uint[] scaled = ScaleSprite(opaque, width, height, passes, clampEdges);
            int scale = 1 << passes;
            int outWidth = width * scale;

            for (int y = 0; y < height * scale; y++)
            {
                for (int x = 0; x < outWidth; x++)
                {
                    int at = y * outWidth + x;
                    uint sourcePixel = source[(y / scale) * width + (x / scale)];
                    uint alpha = sourcePixel >> 24;

                    if (scaled[at] == 0u && alpha > 0 && alpha < 255)
                        scaled[at] = sourcePixel;
                }
            }

            return scaled;
        }

        private static void SpritePass(ref float[] r, ref float[] g, ref float[] b, ref float[] a, int width, int height,
            bool clampEdges)
        {
            int count = width * height;
            float[] luma = new float[count];
            float[] u = new float[count];
            float[] v = new float[count];

            for (int at = 0; at < count; at++)
            {
                luma[at] = 0.299f * r[at] + 0.587f * g[at] + 0.114f * b[at];
                u[at] = -0.169f * r[at] - 0.331f * g[at] + 0.5f * b[at];
                v[at] = 0.5f * r[at] - 0.419f * g[at] - 0.081f * b[at];
            }

            int outWidth = width * 2;
            int outCount = count * 4;
            float[] outR = new float[outCount];
            float[] outG = new float[outCount];
            float[] outB = new float[outCount];
            float[] outA = new float[outCount];
            SpriteImage image = new SpriteImage(luma, u, v, a) { Width = width, Height = height, Clamp = clampEdges };

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int outIndex = (y * 2) * outWidth + x * 2;

                    for (int corner = 0; corner < 4; corner++)
                    {
                        int sx = (corner & 1) == 0 ? -1 : 1;
                        int sy = corner < 2 ? -1 : 1;
                        int to = outIndex + (corner & 1) + (corner < 2 ? 0 : outWidth);
                        int e = y * width + x;
                        int near = SpriteCorner(image, x, y, sx, sy);

                        if (near == OutsideNeighbour)
                        {
                            // Mixed with the clear outside: e's colour at half its opacity.
                            outR[to] = r[e];
                            outG[to] = g[e];
                            outB[to] = b[e];
                            outA[to] = a[e] / 2f;

                            continue;
                        }

                        if (near == KeepCorner)
                        {
                            outR[to] = r[e];
                            outG[to] = g[e];
                            outB[to] = b[e];
                            outA[to] = a[e];

                            continue;
                        }

                        float sum = a[e] + a[near];

                        outA[to] = sum / 2f;

                        if (sum <= 0f)
                            continue;

                        outR[to] = (r[e] * a[e] + r[near] * a[near]) / sum;
                        outG[to] = (g[e] * a[e] + g[near] * a[near]) / sum;
                        outB[to] = (b[e] * a[e] + b[near] * a[near]) / sum;
                    }
                }
            }

            r = outR;
            g = outG;
            b = outB;
            a = outA;
        }

        /// <summary>A sprite pass's picture: colour as Y, U, V of the opacity-weighted colour (clear is black), and the
        /// opacity. Outside it is clear (index -1).</summary>
        private sealed class SpriteImage
        {
            public int Width;
            public int Height;
            public bool Clamp;
            public readonly float[] Y;
            public readonly float[] U;
            public readonly float[] V;
            public readonly float[] A;

            public SpriteImage(float[] y, float[] u, float[] v, float[] a)
            {
                Y = y;
                U = u;
                V = v;
                A = a;
            }

            public int At(int x, int y)
            {
                if (Clamp)
                    return Math.Min(Math.Max(y, 0), Height - 1) * Width + Math.Min(Math.Max(x, 0), Width - 1);

                return x < 0 || y < 0 || x >= Width || y >= Height ? -1 : y * Width + x;
            }

            public float Distance(int a, int b)
            {
                float ya = a < 0 ? 0f : Y[a], ua = a < 0 ? 0f : U[a], va = a < 0 ? 0f : V[a], aa = a < 0 ? 0f : A[a];
                float yb = b < 0 ? 0f : Y[b], ub = b < 0 ? 0f : U[b], vb = b < 0 ? 0f : V[b], ab = b < 0 ? 0f : A[b];

                return LumaWeight * Math.Abs(ya - yb) + UWeight * Math.Abs(ua - ub) + VWeight * Math.Abs(va - vb)
                    + AlphaWeight * Math.Abs(aa - ab);
            }
        }

        /// <summary>SpriteCorner's answer where the corner keeps e.</summary>
        private const int KeepCorner = -2;

        /// <summary>SpriteCorner's answer where the corner mixes with a neighbour outside the picture (clear).</summary>
        private const int OutsideNeighbour = -1;

        /// <summary>The sprite corner's rule as Corner's: KeepCorner where e stays, else the neighbour (f or h) it mixes
        /// with, OutsideNeighbour (-1, SpriteImage.At's outside) when that one lies outside the picture.</summary>
        private static int SpriteCorner(SpriteImage image, int x, int y, int sx, int sy)
        {
            int e = image.At(x, y);
            int f = image.At(x + sx, y);
            int h = image.At(x, y + sy);
            int i = image.At(x + sx, y + sy);
            int c = image.At(x + sx, y - sy);
            int g = image.At(x - sx, y + sy);
            int d = image.At(x - sx, y);
            int b = image.At(x, y - sy);
            int f4 = image.At(x + 2 * sx, y);
            int i4 = image.At(x + 2 * sx, y + sy);
            int h5 = image.At(x, y + 2 * sy);
            int i5 = image.At(x + sx, y + 2 * sy);

            float across = image.Distance(e, c) + image.Distance(e, g) + image.Distance(i, f4) + image.Distance(i, h5)
                + CrossWeight * image.Distance(h, f);
            float along = image.Distance(h, d) + image.Distance(h, i5) + image.Distance(f, i4) + image.Distance(f, b)
                + CrossWeight * image.Distance(e, i);

            if (across >= along)
                return KeepCorner;

            return image.Distance(e, f) <= image.Distance(e, h) ? f : h;
        }

        /// <summary>Half of each colour, opaque.</summary>
        private static uint Half(uint a, uint b)
        {
            uint result = 0xFF000000u;

            for (int shift = 0; shift < 24; shift += 8)
            {
                uint channelA = (a >> shift) & 0xFF;
                uint channelB = (b >> shift) & 0xFF;

                result |= ((channelA + channelB + 1) >> 1) << shift;
            }

            return result;
        }
    }
}
