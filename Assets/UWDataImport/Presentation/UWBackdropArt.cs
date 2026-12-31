#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// BACKS FOR THE MODERN INTERFACE'S PARTS. Cut from the frame they would look
    /// stuck on - the original's compass lay embedded in its stone and light -, so a back is
    /// GENERATED: a SHAPE (none, oval, rectangular) filled with a PATTERN in a COLOUR, chosen apart
    /// (colours leather, marble, stone, bronze; patterns the clouds, which are the leather's, marble and granite),
    /// and an optional border.
    ///
    ///   - The COLOURS are shade ramps of the game's own colours, darkest first, so the back stays
    ///     pixel art in the original's palette: leather the cloud leather's shades (INV.GR 6,
    ///     UWLeatherBuilder.CloudColours), marble the frame's blue-grey slate beside the classic compass
    ///     (MAIN.BYT 82/135, 22 x 22, without the rust's warm colours), stone the plain grey of the
    ///     classic compass's pedestal (MAIN.BYT 104/136, 68 x 18, its top without the light rim:
    ///     more even than the shelves), bronze the character panel's copper (MAIN.BYT
    ///     240/12, 74 x 100, without the rings, the sheen and its yellow specks).
    ///   - The PATTERNS give each pixel a value from 0 to 1, which picks the shade: the clouds are the
    ///     cloud leather's soft noise; the other three are WALL TEXTURES OF THE GAME, their brightness
    ///     stretched between its 2nd and 98th percentile and tiled (they tile seamlessly), so they
    ///     keep the original's hand-drawn stone: W64 126 rough rock with soft shadows, 207 rock with
    ///     large soft blots, 201 the dark marble with light veins. Four patterns go to the four colours,
    ///     offered unnamed.
    ///   - The BORDER: an outer ring in the darkest shade and inside it a bevel, the lightest shade at
    ///     the top and the left, the second darkest at the bottom and the right - so the back sits in
    ///     the interface instead of on it.
    ///
    /// Every value comes from the pixel's coordinates (UWNoise.Hash), so a back that grows shows
    /// more of the same pattern; variant picks another part of it. First used for the compass
    /// (UWModernCompass); meant for every part.
    ///
    /// THE SECOND GAME'S: its own frame's colours and walls (UWClassicLayoutUw2.BackSources) - leather the
    /// scroll's brown rods, marble the ledge's, stone the compass hollow's grey, bronze the compass's gold; the
    /// patterns T64.TR 209, 62, 88.
    /// </summary>
    public static class UWBackdropArt
    {
        public enum ShapeEnum
        {
            None,
            Oval,
            Rect
        }

        public enum ColourEnum
        {
            Leather,
            Marble,
            Stone,
            Bronze
        }

        public enum PatternEnum
        {
            Clouds,
            Rock,
            Blots,
            Marble
        }

        /// <summary>The wall texture behind each pattern but the clouds (see the class comment).</summary>
        private static readonly int[] s_patternWalls = { -1, 126, 207, 201 };

        /// <summary>The textures' values, made once per data set.</summary>
        private static UWTextures? s_patternSource;

        private static readonly Dictionary<PatternEnum, PatternTexture?> s_patternTextures = new Dictionary<PatternEnum, PatternTexture?>();

        private sealed class PatternTexture
        {
            public readonly float[] Values;

            public int Width;

            public int Height;

            public PatternTexture(float[] values)
            {
                Values = values;
            }
        }

        /// <summary>How many shades a ramp keeps at most.</summary>
        private const int RampShades = 6;

        /// <summary>A back of the given size; transparent outside the shape, empty for None.</summary>
        public static UWPicture Build(UWTextures textures, int width, int height, ShapeEnum shape, ColourEnum colour,
            PatternEnum pattern, bool border, int variant = 0)
        {
            return Build(textures, width, height, shape, Ramp(textures, colour), pattern, border, variant);
        }

        /// <summary>The same in the shades given, darkest first: the second game's frame has its colours
        /// elsewhere than the first game's the ramps are measured on.</summary>
        public static UWPicture Build(UWTextures textures, int width, int height, ShapeEnum shape, List<UWColor32> ramp,
            PatternEnum pattern, bool border, int variant = 0)
        {
            UWPicture picture = new UWPicture(Math.Max(0, width), Math.Max(0, height));

            if (shape == ShapeEnum.None || width <= 0 || height <= 0)
                return picture;

            List<UWColor32> shades = ramp;

            if (shades.Count == 0)
                return picture;

            UWMask mask = Shape(shape, width, height);
            UWMask inner = mask.Eroded();
            UWMask core = inner.Eroded();
            int offsetX = variant * 977;
            int offsetY = variant * 613;
            PatternTexture? texture = LoadPatternTexture(textures, pattern);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;

                    if (!mask.Bits[at])
                        continue;

                    if (border && !inner.Bits[at])
                    {
                        picture.Set(x, y, shades[0]);
                        continue;
                    }

                    if (border && !core.Bits[at])
                    {
                        // The bevel: light from the top left, shade to the bottom right.
                        bool lit = (x * height) + (y * width) < width * height;

                        picture.Set(x, y, lit ? shades[shades.Count - 1] : shades[Math.Min(1, shades.Count - 1)]);
                        continue;
                    }

                    float value = texture != null
                        ? texture.Values[(((y + offsetY) % texture.Height) * texture.Width) + ((x + offsetX) % texture.Width)]
                        : CloudsPattern(x + offsetX, y + offsetY);

                    picture.Set(x, y, shades[(int)(UWMath.Clamp(value, 0f, 0.999f) * shades.Count)]);
                }
            }

            return picture;
        }

        /// <summary>The ramps, made once per data set (a back that changes size every frame - the
        /// heading's - would read the whole frame picture each time).</summary>
        private static UWTextures? s_rampSource;

        private static readonly Dictionary<ColourEnum, List<UWColor32>> s_ramps = new Dictionary<ColourEnum, List<UWColor32>>();

        /// <summary>The shades of a colour, darkest first (see the class comment).</summary>
        public static List<UWColor32> Ramp(UWTextures textures, ColourEnum colour)
        {
            if (!ReferenceEquals(s_rampSource, textures))
            {
                s_ramps.Clear();
                s_rampSource = textures;
            }

            if (!s_ramps.TryGetValue(colour, out List<UWColor32> ramp))
            {
                ramp = ReadRamp(textures, colour);
                s_ramps[colour] = ramp;
            }

            return ramp;
        }

        private static List<UWColor32> ReadRamp(UWTextures? textures, ColourEnum colour)
        {
            if (textures == null)
                return new List<UWColor32>();

            if (textures.Game == UWGame.Uw2)
                return RampUw2(textures, colour);

            List<UWColor32> colours = new List<UWColor32>();

            try
            {
                switch (colour)
                {
                    case ColourEnum.Leather:
                    {
                        return UWLeatherBuilder.CloudColours(UWLeatherBuilder.Source(textures), UWLeatherBuilder.FrameOf(textures));
                    }

                    case ColourEnum.Marble:
                    {
                        UWPicture main = UWMainFrame.Picture(textures);
                        UWRectInt source = UWMainFrame.MarbleSource;

                        for (int y = source.Y; y < source.Y + source.Height; y++)
                        {
                            for (int x = source.X; x < source.X + source.Width; x++)
                            {
                                UWColor32 pixel = main.Get(x, y);

                                // The slate's greys and blues; the rust's warm browns stay out.
                                if (pixel.A > 0 && pixel.B + 10 >= pixel.R)
                                    colours.Add(pixel);
                            }
                        }

                        break;
                    }

                    case ColourEnum.Stone:
                    {
                        UWPicture main = UWMainFrame.Picture(textures);
                        UWRectInt source = UWMainFrame.StoneSource;

                        for (int y = source.Y; y < source.Y + source.Height; y++)
                        {
                            for (int x = source.X; x < source.X + source.Width; x++)
                            {
                                UWColor32 pixel = main.Get(x, y);

                                // The pedestal's plain greys, its top only: the cross's gold, the dark
                                // outline and the light rim stay out (with them the stone came out blotchy).
                                if (pixel.A > 0 && pixel.R >= 48 && pixel.R <= 108 && Math.Abs(pixel.R - pixel.G) < 8
                                    && Math.Abs(pixel.G - pixel.B) < 8)
                                    colours.Add(pixel);
                            }
                        }

                        break;
                    }

                    case ColourEnum.Bronze:
                    {
                        UWPicture main = UWMainFrame.Picture(textures);
                        UWRectInt source = UWMainFrame.BronzeSource;

                        for (int y = source.Y; y < source.Y + source.Height; y++)
                        {
                            for (int x = source.X; x < source.X + source.Width; x++)
                            {
                                UWColor32 pixel = main.Get(x, y);

                                // The panel's warm body: the rings' greys and greens, the sheen and its yellow specks stay out.
                                if (pixel.A > 0 && pixel.R >= 100 && pixel.R <= 176 && pixel.R - pixel.G > 40
                                    && pixel.R - pixel.B >= 60)
                                    colours.Add(pixel);
                            }
                        }

                        break;
                    }
                }
            }
            catch
            {
                return new List<UWColor32>();
            }

            return Reduce(colours);
        }

        /// <summary>The second game's shades from its own frame (UWClassicLayoutUw2.BackSources): the warm browns and golds
        /// of the rods and the compass (the stone between them and the dark ground left out), the marble's greys and blues,
        /// the hollow's plain greys.</summary>
        private static List<UWColor32> RampUw2(UWTextures textures, ColourEnum colour)
        {
            List<UWColor32> colours = new List<UWColor32>();

            try
            {
                UWPicture main = UWMainFrame.Picture(textures);
                UWRectInt source = colour == ColourEnum.Leather ? UWClassicLayoutUw2.BackSources.Leather
                    : colour == ColourEnum.Marble ? UWClassicLayoutUw2.BackSources.Marble
                    : colour == ColourEnum.Stone ? UWClassicLayoutUw2.BackSources.Stone
                    : UWClassicLayoutUw2.BackSources.Bronze;

                for (int y = source.Y; y < source.Y + source.Height; y++)
                {
                    for (int x = source.X; x < source.X + source.Width; x++)
                    {
                        UWColor32 pixel = main.Get(x, y);
                        bool keep;

                        switch (colour)
                        {
                            case ColourEnum.Marble:
                                keep = pixel.B + 10 >= pixel.R;
                                break;

                            case ColourEnum.Stone:
                                keep = pixel.R >= 48 && pixel.R <= 140 && Math.Abs(pixel.R - pixel.G) < 10
                                    && Math.Abs(pixel.G - pixel.B) < 12;
                                break;

                            default:
                                keep = pixel.R >= 90 && pixel.R - pixel.G > 30 && pixel.R - pixel.B >= 50;
                                break;
                        }

                        if (pixel.A > 0 && keep)
                            colours.Add(pixel);
                    }
                }
            }
            catch
            {
                return new List<UWColor32>();
            }

            return Reduce(colours);
        }

        /// <summary>The distinct colours sorted by brightness, RampShades of them picked evenly.</summary>
        private static List<UWColor32> Reduce(List<UWColor32> colours)
        {
            List<UWColor32> distinct = new List<UWColor32>();

            foreach (UWColor32 colour in colours)
            {
                if (!distinct.Exists(other => UWPixelRules.Same(other, colour)))
                    distinct.Add(colour);
            }

            distinct.Sort((a, b) => UWPixelRules.Luma(a).CompareTo(UWPixelRules.Luma(b)));

            if (distinct.Count <= RampShades)
                return distinct;

            List<UWColor32> ramp = new List<UWColor32>();

            for (int at = 0; at < RampShades; at++)
                ramp.Add(distinct[UWRounding.HalfToEven(at * (distinct.Count - 1) / (double)(RampShades - 1))]);

            return ramp;
        }

        /// <summary>The cloud leather's clouds (UWNoise), with a little grain.</summary>
        private static float CloudsPattern(int x, int y)
        {
            float value = UWNoise.Clouds(x, y, 0) + ((UWNoise.Hash(x, y, UWNoise.GrainLayer) - 0.5f) * 0.08f);

            return (value - 0.2f) / 0.6f;
        }

        /// <summary>A pattern's wall texture as values from 0 to 1; null for the clouds or when the
        /// texture cannot be read (the clouds stand in then).</summary>
        private static PatternTexture? LoadPatternTexture(UWTextures textures, PatternEnum pattern)
        {
            int[] walls = textures.Game == UWGame.Uw2 ? UWClassicLayoutUw2.BackSources.PatternWalls : s_patternWalls;
            int wallIndex = walls[Math.Max(0, Math.Min(walls.Length - 1, (int)pattern))];

            if (wallIndex < 0)
                return null;

            if (!ReferenceEquals(s_patternSource, textures))
            {
                s_patternTextures.Clear();
                s_patternSource = textures;
            }

            if (s_patternTextures.TryGetValue(pattern, out PatternTexture? cached))
                return cached;

            PatternTexture? texture = null;

            try
            {
                UWPicture wall = UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.WALL, wallIndex));
                float[] luma = new float[wall.Width * wall.Height];

                for (int y = 0; y < wall.Height; y++)
                {
                    for (int x = 0; x < wall.Width; x++)
                        luma[(y * wall.Width) + x] = UWPixelRules.Luma(wall.Get(x, y));
                }

                float[] sorted = (float[])luma.Clone();

                Array.Sort(sorted);

                // Stretched between the 2nd and the 98th percentile: the texture keeps its own calm
                // ground, only its veins and grains reach the ends of the ramp.
                float low = sorted[(int)(sorted.Length * 0.02f)];
                float high = sorted[(int)(sorted.Length * 0.98f)];
                float range = Math.Max(1f, high - low);

                for (int at = 0; at < luma.Length; at++)
                    luma[at] = (luma[at] - low) / range;

                if (luma.Length > 0)
                    texture = new PatternTexture(luma) { Width = wall.Width, Height = wall.Height };
            }
            catch
            {
                texture = null;
            }

            s_patternTextures[pattern] = texture;

            return texture;
        }

        private static UWMask Shape(ShapeEnum shape, int width, int height)
        {
            UWMask mask = new UWMask(width, height);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float offsetX = ((x + 0.5f) / width) - 0.5f;
                    float offsetY = ((y + 0.5f) / height) - 0.5f;

                    mask[x, y] = shape == ShapeEnum.Rect || ((offsetX * offsetX) + (offsetY * offsetY)) <= 0.25f;
                }
            }

            return mask;
        }
    }
}
