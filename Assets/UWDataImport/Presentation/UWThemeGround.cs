#nullable enable

using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE CARVED THEMES' WINDOW GROUNDS AS PIXELS, engine-free like the
    /// HUD art builders (the engine only uploads the finished picture). Four pictures a
    /// carved theme lays under a window (UWKitRows' grounds), each made once per theme and kept:
    ///
    ///   - GRADIENT: the icon's "stoneLight" - a radial gradient from the light stop at the top left
    ///     through the middle to the dark - with the torch's warm light over it, stretched over the
    ///     window as the SVG's gradient is over its block (both in the box's own units);
    ///   - CLOUDS: seeded fractal value noise that tiles, coloured from the stone's three stops; laid
    ///     at one texel per layout unit and repeated (CloudTileUnits), so a cloud keeps its size in
    ///     every window;
    ///   - LIGHT: what the clouds get of the gradient - the torch at the top left and the shadow
    ///     towards the far corner - as one see-through picture stretched over the window;
    ///   - GRAIN: the icon's feTurbulence grain as faint light and dark specks, repeated at one texel
    ///     per screen pixel over either ground.
    ///
    /// DETERMINISTIC: whole numbers only - 16.16 fixed point, an integer square root and an integer
    /// hash, no floating point and no Math call - so the bytes are the same on every machine, runtime
    /// and engine; the self-check pins a small picture of each (group WindowThemes).
    /// </summary>
    public static class UWThemeGround
    {
        /// <summary>The gradient's picture, stretched over the window (bilinear).</summary>
        public const int GradientSize = 256;

        /// <summary>The clouds' tile, and the layout units it covers: one texel per unit.</summary>
        public const int CloudTileSize = 512;

        public const int CloudTileUnits = 512;

        /// <summary>The clouds' light, stretched over the window (bilinear).</summary>
        public const int LightSize = 128;

        /// <summary>The grain's tile, one texel per screen pixel (point sampled).</summary>
        public const int GrainSize = 128;

        /// <summary>1.0 in 16.16 fixed point.</summary>
        private const long One = 65536;

        // ------------------------------------------------- The pictures

        /// <summary>The stone's radial light with the torch over it, opaque, size square.</summary>
        public static UWPicture Gradient(UWStoneLook look, int size)
        {
            UWPicture picture = new UWPicture(size, size);

            for (int y = 0; y < size; y++)
            {
                long v = CentreOf(y, size);

                for (int x = 0; x < size; x++)
                {
                    long u = CentreOf(x, size);

                    Stone(look, GradientAt(look, u, v), out long r, out long g, out long b);
                    Torch(look, u, v, out long torchR, out long torchG, out long torchB, out long torchA);

                    r = Over(r, torchR, torchA);
                    g = Over(g, torchG, torchA);
                    b = Over(b, torchB, torchA);

                    picture.Set(x, y, new UWColor32(Byte(r), Byte(g), Byte(b), 255));
                }
            }

            return picture;
        }

        /// <summary>The cloud pattern, opaque, size square; it tiles (its lattice wraps). size should
        /// be a multiple of the finest octave's cells (CloudCells times 2 to the octaves less one).</summary>
        public static UWPicture Clouds(UWStoneLook look, int size)
        {
            UWPicture picture = new UWPicture(size, size);
            long weights = 0;

            for (int octave = 0; octave < look.CloudOctaves; octave++)
                weights += One >> octave;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    long sum = 0;

                    for (int octave = 0; octave < look.CloudOctaves; octave++)
                    {
                        int cells = look.CloudCells << octave;

                        sum += (ValueNoise(look.CloudSeed, octave, cells, x, y, size) * (One >> octave)) >> 16;
                    }

                    // The sum's middle spread by the contrast, then the stone's colour of it: dark at
                    // 0, the middle at one half, light at one.
                    long noise = (sum << 16) / weights;

                    noise = Clamp((((noise - (One / 2)) * look.CloudContrast) / 1000) + (One / 2), 0, One);

                    long r;
                    long g;
                    long b;

                    if (noise < One / 2)
                    {
                        long at = noise * 2;

                        r = Lerp(Channel(look.Dark, 16), Channel(look.Middle, 16), at);
                        g = Lerp(Channel(look.Dark, 8), Channel(look.Middle, 8), at);
                        b = Lerp(Channel(look.Dark, 0), Channel(look.Middle, 0), at);
                    }
                    else
                    {
                        long at = (noise - (One / 2)) * 2;

                        r = Lerp(Channel(look.Middle, 16), Channel(look.Light, 16), at);
                        g = Lerp(Channel(look.Middle, 8), Channel(look.Light, 8), at);
                        b = Lerp(Channel(look.Middle, 0), Channel(look.Light, 0), at);
                    }

                    picture.Set(x, y, new UWColor32(Byte(Shade(look, r)), Byte(Shade(look, g)), Byte(Shade(look, b)), 255));
                }
            }

            return picture;
        }

        /// <summary>
        /// The light the clouds get, size square and see-through: black towards the gradient's far
        /// side (CloudShadow at its radius, nothing inside its middle stop) and the torch over that, as
        /// one layer - drawn over a ground d it gives torch * a + d * (1 - shadow) * (1 - a), the two
        /// layers' result.
        /// </summary>
        public static UWPicture Light(UWStoneLook look, int size)
        {
            UWPicture picture = new UWPicture(size, size);
            long middle = (look.MiddleAt * One) / 1000;

            for (int y = 0; y < size; y++)
            {
                long v = CentreOf(y, size);

                for (int x = 0; x < size; x++)
                {
                    long u = CentreOf(x, size);
                    long at = GradientAt(look, u, v);
                    long shadow = at <= middle ? 0 : (((at - middle) << 16) / (One - middle) * look.CloudShadow) / 1000;

                    Torch(look, u, v, out long r, out long g, out long b, out long torch);

                    long alpha = One - (((One - shadow) * (One - torch)) >> 16);

                    if (alpha <= 0)
                    {
                        picture.Set(x, y, new UWColor32(0, 0, 0, 0));
                        continue;
                    }

                    // The colour that, at alpha, puts the torch's share on: torch * a / alpha.
                    picture.Set(x, y, new UWColor32(Byte((r * torch) / alpha), Byte((g * torch) / alpha),
                        Byte((b * torch) / alpha), Byte(alpha * 255)));
                }
            }

            return picture;
        }

        /// <summary>The grain, size square and see-through, tiling: each texel a light or dark speck of
        /// its own strength (two hashes added, so faint specks are the many and strong ones the few), at
        /// most GrainAlpha.</summary>
        public static UWPicture Grain(UWStoneLook look, int size)
        {
            UWPicture picture = new UWPicture(size, size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    uint hash = Hash(x, y, 1000, look.GrainSeed);
                    int value = (int)(hash & 0xFF) + (int)((hash >> 8) & 0xFF) - 255;
                    int alpha = ((value < 0 ? -value : value) * look.GrainAlpha + 127) / 255;
                    byte level = value > 0 ? (byte)255 : (byte)0;

                    picture.Set(x, y, new UWColor32(level, level, level, (byte)alpha));
                }
            }

            return picture;
        }

        // ------------------------------------------------- The stone and the torch

        /// <summary>Where a point stands in the stone's gradient: 0 at its centre, One at its radius and
        /// beyond (u, v in One of the box from the top left).</summary>
        private static long GradientAt(UWStoneLook look, long u, long v)
        {
            long distance = Distance(u - ((look.CentreX * One) / 1000), v - ((look.CentreY * One) / 1000));

            return Clamp((distance * 1000) / look.Radius, 0, One);
        }

        /// <summary>The stone's colour at a place of its gradient, in shade, channels in 16.16.</summary>
        private static void Stone(UWStoneLook look, long at, out long r, out long g, out long b)
        {
            long middle = (look.MiddleAt * One) / 1000;
            int from;
            int to;
            long fraction;

            if (at <= middle)
            {
                from = look.Light;
                to = look.Middle;
                fraction = (at << 16) / middle;
            }
            else
            {
                from = look.Middle;
                to = look.Dark;
                fraction = ((at - middle) << 16) / (One - middle);
            }

            r = Shade(look, Lerp(Channel(from, 16), Channel(to, 16), fraction));
            g = Shade(look, Lerp(Channel(from, 8), Channel(to, 8), fraction));
            b = Shade(look, Lerp(Channel(from, 0), Channel(to, 0), fraction));
        }

        /// <summary>The torch at a point: its colour (channels in 16.16) and its opacity (One = opaque),
        /// the icon's opacities times TorchStrength.</summary>
        private static void Torch(UWStoneLook look, long u, long v, out long r, out long g, out long b, out long alpha)
        {
            long distance = Distance(u - ((look.TorchX * One) / 1000), v - ((look.TorchY * One) / 1000));
            long at = Clamp((distance * 1000) / look.TorchRadius, 0, One);
            long outerAt = (look.TorchOuterAt * One) / 1000;
            long innerAlpha = (look.TorchInnerAlpha * One) / 1000;
            long outerAlpha = (look.TorchOuterAlpha * One) / 1000;
            long opacity;
            long colourAt;

            if (at <= outerAt)
            {
                colourAt = (at << 16) / outerAt;
                opacity = Lerp(innerAlpha, outerAlpha, colourAt);
            }
            else
            {
                colourAt = One;
                opacity = Lerp(outerAlpha, 0, ((at - outerAt) << 16) / (One - outerAt));
            }

            r = Lerp(Channel(look.TorchInner, 16), Channel(look.TorchOuter, 16), colourAt);
            g = Lerp(Channel(look.TorchInner, 8), Channel(look.TorchOuter, 8), colourAt);
            b = Lerp(Channel(look.TorchInner, 0), Channel(look.TorchOuter, 0), colourAt);
            alpha = (opacity * look.TorchStrength) / 1000;
        }

        // ------------------------------------------------- The noise

        /// <summary>Tiling value noise of one octave at texel (x, y) of a size tile with cells cells
        /// across: the lattice's values (0 to One) wrap at cells, eased between them (smoothstep).</summary>
        private static long ValueNoise(int seed, int octave, int cells, int x, int y, int size)
        {
            long u = ((((2L * x) + 1) * cells) << 16) / (2L * size);
            long v = ((((2L * y) + 1) * cells) << 16) / (2L * size);
            int x0 = (int)(u >> 16) % cells;
            int y0 = (int)(v >> 16) % cells;
            int x1 = (x0 + 1) % cells;
            int y1 = (y0 + 1) % cells;
            long fx = Ease(u & 0xFFFF);
            long fy = Ease(v & 0xFFFF);
            long top = Lerp(Lattice(seed, octave, x0, y0), Lattice(seed, octave, x1, y0), fx);
            long bottom = Lerp(Lattice(seed, octave, x0, y1), Lattice(seed, octave, x1, y1), fx);

            return Lerp(top, bottom, fy);
        }

        /// <summary>A lattice point's value, 0 to One.</summary>
        private static long Lattice(int seed, int octave, int x, int y)
        {
            return Hash(x, y, octave, seed) & 0xFFFF;
        }

        /// <summary>3f^2 - 2f^3 in 16.16.</summary>
        private static long Ease(long at)
        {
            return (((at * at) >> 16) * ((3 * One) - (2 * at))) >> 16;
        }

        /// <summary>An integer hash of a place, a layer and a seed (MurmurHash3's finaliser over a mix).</summary>
        private static uint Hash(int x, int y, int layer, int seed)
        {
            unchecked
            {
                uint hash = ((uint)seed * 0x9E3779B1u) ^ ((uint)layer * 0x7F4A7C15u);

                hash ^= (uint)x * 0x85EBCA77u;
                hash = (hash << 13) | (hash >> 19);
                hash ^= (uint)y * 0xC2B2AE3Du;
                hash = (hash << 17) | (hash >> 15);
                hash ^= hash >> 16;
                hash *= 0x85EBCA6Bu;
                hash ^= hash >> 13;
                hash *= 0xC2B2AE35u;
                hash ^= hash >> 16;

                return hash;
            }
        }

        // ------------------------------------------------- Fixed point

        /// <summary>The middle of texel at of size, in One of the side.</summary>
        private static long CentreOf(int at, int size)
        {
            return ((((2L * at) + 1) << 16) / (2L * size));
        }

        /// <summary>One channel of 0xRRGGBB (shift 16, 8 or 0) in 16.16.</summary>
        private static long Channel(int rgb, int shift)
        {
            return (long)((rgb >> shift) & 0xFF) << 16;
        }

        private static long Shade(UWStoneLook look, long channel)
        {
            return (channel * look.Shade) / 1000;
        }

        private static long Lerp(long from, long to, long at)
        {
            return from + (((to - from) * at) >> 16);
        }

        /// <summary>A colour over another at an opacity (One = opaque), channels in 16.16.</summary>
        private static long Over(long under, long over, long alpha)
        {
            return ((under * (One - alpha)) + (over * alpha)) >> 16;
        }

        /// <summary>A 16.16 channel as a byte, rounded and held to 0 to 255.</summary>
        private static byte Byte(long channel)
        {
            return (byte)Clamp((channel + (One / 2)) >> 16, 0, 255);
        }

        private static long Clamp(long value, long min, long max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        /// <summary>The length of (x, y) in the same fixed point, by the integer square root.</summary>
        private static long Distance(long x, long y)
        {
            return SquareRoot((x * x) + (y * y));
        }

        /// <summary>The integer square root, rounded down (bit by bit).</summary>
        private static long SquareRoot(long value)
        {
            if (value <= 0)
                return 0;

            long root = 0;
            long bit = 1L << 62;

            while (bit > value)
                bit >>= 2;

            while (bit != 0)
            {
                if (value >= root + bit)
                {
                    value -= root + bit;
                    root = (root >> 1) + bit;
                }
                else
                    root >>= 1;

                bit >>= 2;
            }

            return root;
        }
    }
}
