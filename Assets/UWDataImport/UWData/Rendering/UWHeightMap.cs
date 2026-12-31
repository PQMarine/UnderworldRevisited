#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The height of a wall or floor texture for the Remastered render mode - from the
    /// MORTAR JOINTS instead of from the brightness.
    ///
    /// WHY: guessed from brightness, every dark spot on a stone becomes a hole
    /// and every bright streak an edge. The relief is noisy, and parallax only makes it
    /// more visible.
    ///
    /// HOW IT WORKS:
    ///   1. Joints are pixels that are clearly darker than their surroundings.
    ///   2. Small dark spots are grain, not joints - only connected lines
    ///      above a minimum size remain.
    ///   3. Each stone bulges with the distance to the nearest joint: deep in the joint,
    ///      rounded towards the edge, flat in the middle.
    ///   4. The grain on the stone is added only weakly.
    /// If a texture has no joints (wood, earth, plaster), it stays flat with light
    /// grain.
    ///
    /// Everything is computed wrapping around: the textures tile, a joint at the right edge
    /// continues on the left.
    ///
    /// Engine-free: it takes brightness values
    /// instead of Unity pixels; UWHeightMapBuilder on the Unity side converts.
    /// </summary>
    public static class UWHeightMap
    {
        public struct Result
        {
            public float[] Heights;

            /// <summary>Which pixels were detected as joints.</summary>
            public bool[] Mortar;

            /// <summary>Whether the texture counts as masonry - otherwise grain only.</summary>
            public bool HasMortar;
        }

        /// <summary>Half the edge length of the window for the surrounding brightness.</summary>
        public const int NeighbourhoodRadius = 6;

        /// <summary>A pixel this much darker than its surroundings is a joint
        /// (fraction of the surrounding brightness).
        ///
        /// A threshold based on the variance of the surroundings does not work:
        /// in cobblestones the joints themselves drive the variance
        /// up and vanish, on earth floors random spots appear. Weak joints
        /// (sandstone, grey slabs) thus stay undetected and come through the grain as
        /// a slight depression.</summary>
        public const float MortarContrast = 0.25f;

        /// <summary>Below this a pixel is always a joint, no matter what lies around it.</summary>
        public const float MortarAbsolute = 0.1f;

        /// <summary>Smaller dark islands are grain. With 24, dark grains on the ceiling become pits; a joint network has hundreds of pixels.</summary>
        public const int MinMortarPixels = 64;

        /// <summary>Share of joints within which a texture counts as masonry.</summary>
        public const float MinMortarShare = 0.04f;

        public const float MaxMortarShare = 0.45f;

        /// <summary>How wide the rounded edge of a stone is, in pixels.</summary>
        public const float BevelPixels = 4f;

        /// <summary>
        /// How differently far the stones protrude: each stone gets its own
        /// height between 1 minus this value and 1.
        ///
        /// WHAT FOR: if all stones are equally high, a stone only casts shadow into the joint - and that
        /// is black in the texture anyway. The self-shadowing then changes barely a few hundred
        /// pixels, barely noticeable. If a stone protrudes further, its
        /// shadow falls across the joint onto the neighbour's edge.
        ///
        /// The height depends only on the position of the stone, not on randomness at startup -
        /// the same wall every time.
        /// </summary>
        public const float StoneHeightVariation = 0.4f;

        /// <summary>Height of the stone edge right at the joint.</summary>
        public const float EdgeHeight = 0.2f;

        /// <summary>How strongly the grain on the stone changes the height.</summary>
        public const float GrainOnStone = 0.5f;

        /// <summary>Grain on textures without joints.</summary>
        public const float GrainFlat = 0.8f;

        /// <summary>
        /// FAINT JOINTS, THE SECOND GAME'S: its joints are thinner and less dark than the
        /// first game's: at MortarContrast only pieces of them are found, many bricks run together into one "stone" and
        /// the edges and shadows fall where the pieces happen to end, across the bricks. With faint joints asked for, a
        /// texture whose largest stone covers more than FaintJointStoneLimit of it is searched again with each of
        /// FaintJointContrasts, and the first search whose largest stone is no larger is taken; otherwise it stays as it
        /// was. Measured on the second game's 256 walls: bricks and stones come out whole (72, 76, 17, 105, 127, 206,
        /// 207, 222), while water, carpet and mud stay above the limit at every contrast and keep their old relief
        /// instead of turning to noise.
        /// </summary>
        public const float FaintJointStoneLimit = 0.3f;

        public static readonly float[] FaintJointContrasts = { 0.2f, 0.15f, 0.12f };

        /// <summary>
        /// THE SECOND GAME'S WALLS WITH LIGHT JOINTS (wall 143: red bricks with light grey
        /// joints and a few black bricks among them). The search takes the dark for joints: here it finds the black bricks
        /// alone and sinks them as hollows, and the real joints not at all. On these walls a joint is what is LIGHTER than
        /// its surroundings by the contrast, and the black bricks are stones (grain only is too flat). Measured over the 256
        /// walls: no rule by the joints' width tells them apart - the widest dark areas are
        /// pictures (172, 164, 166, the stairs 1, the drain 123), and 143's black bricks are too thin for it.
        /// </summary>
        public static readonly int[] LightJointWallsUw2 = { 143 };

        /// <summary>
        /// THE SECOND GAME'S ICE TEXTURES, whose relief depth the viewer sets on its own (UWUserData.IceRelief). The textures
        /// TERRAIN.DAT marks as ice that are drawn in its two ramps, pure blue and a whitish blue:
        /// 48 to 52 and 54; by number, for walls, floors and ceilings alike (T64.TR serves both). Not the grid 210, the snow
        /// 100 and 215, the pictures 172 and 175 of the same class.
        /// </summary>
        public static readonly int[] IceTexturesUw2 = { 48, 49, 50, 51, 52, 54 };

        /// <summary>From this share of water or lava colours on, a texture stays completely flat:
        /// its spots are waves or embers, not shape - they would turn into bumps and
        /// holes. The lava floors with rock are at 28 percent.</summary>
        public const float MaxLiquidShare = 0.2f;

        /// <summary>Edge length of a texture slice; UWTextureArrayBuilder.SliceResolution has to match.</summary>
        public const int Size = 64;

        /// <param name="indices">The palette indices of the same pixels (see
        /// UWTextureArrayBuilder.GetSliceIndices), for detecting water and lava.
        /// May be null.</param>
        /// <param name="luminance">Brightness 0 to 1 per pixel, Size * Size values (0.299 R +
        /// 0.587 G + 0.114 B).</param>
        public static Result Build(float[] luminance, byte[] indices)
        {
            return Build(luminance, indices, false);
        }

        /// <param name="faintJoints">Search again for joints too faint for MortarContrast (FaintJointStoneLimit) - the
        /// second game's textures.</param>
        public static Result Build(float[] luminance, byte[] indices, bool faintJoints)
        {
            return Build(luminance, indices, faintJoints, false);
        }

        /// <param name="lightJoints">The joints are lighter than the stones (LightJointWallsUw2).</param>
        public static Result Build(float[] luminance, byte[] indices, bool faintJoints, bool lightJoints)
        {
            int count = Size * Size;

            Result result = new Result();

            result.Heights = new float[count];
            result.Mortar = new bool[count];

            if (GetLiquidShare(indices) >= MaxLiquidShare)
            {
                for (int i = 0; i < count; i++)
                    result.Heights[i] = 0.5f;

                return result;
            }

            float[] luminanceMap = luminance;

            float[] local = BoxBlur(luminanceMap, NeighbourhoodRadius);

            bool[] mortar = DetectMortar(luminanceMap, local, MortarContrast, lightJoints);

            result.HasMortar = IsMasonry(mortar);

            if (faintJoints && result.HasMortar && MeasureLargestStoneShare(mortar) > FaintJointStoneLimit)
            {
                foreach (float contrast in FaintJointContrasts)
                {
                    bool[] again = DetectMortar(luminanceMap, local, contrast, lightJoints);

                    if (IsMasonry(again) && MeasureLargestStoneShare(again) <= FaintJointStoneLimit)
                    {
                        mortar = again;
                        break;
                    }
                }
            }

            result.Mortar = mortar;

            if (!result.HasMortar)
            {
                for (int i = 0; i < count; i++)
                {
                    result.Heights[i] = Math.Clamp(0.5f + ((luminanceMap[i] - local[i]) * GrainFlat), 0f, 1f);
                    mortar[i] = false;
                }

                return result;
            }

            float[] distance = DistanceToMortar(mortar, (int)System.Math.Ceiling(BevelPixels) + 1);
            float[] stoneTop = GetStoneTops(mortar);

            for (int i = 0; i < count; i++)
            {
                if (mortar[i])
                {
                    result.Heights[i] = 0f;
                    continue;
                }

                // Rounded edge: steep at the joint, flat towards the middle.
                float t = Math.Clamp((distance[i] - 0.5f) / BevelPixels, 0f, 1f);
                float profile = 1f - ((1f - t) * (1f - t));
                float height = EdgeHeight + ((stoneTop[i] - EdgeHeight) * profile);

                height += (luminanceMap[i] - local[i]) * GrainOnStone;

                result.Heights[i] = Math.Clamp(height, 0f, 1f);
            }

            return result;
        }

        /// <summary>Joints at this contrast: darker than MortarAbsolute or than the surroundings by the contrast - with
        /// light joints lighter than the surroundings by it -, small islands removed.</summary>
        private static bool[] DetectMortar(float[] luminance, float[] local, float contrast, bool light)
        {
            bool[] mortar = new bool[Size * Size];

            for (int i = 0; i < mortar.Length; i++)
            {
                mortar[i] = light
                    ? luminance[i] > local[i] * (1f + contrast)
                    : luminance[i] < MortarAbsolute || luminance[i] < local[i] * (1f - contrast);
            }

            RemoveSmallIslands(mortar, MinMortarPixels);

            return mortar;
        }

        /// <summary>Whether the joints' share lies between MinMortarShare and MaxMortarShare.</summary>
        private static bool IsMasonry(bool[] mortar)
        {
            int mortarCount = 0;

            foreach (bool isMortar in mortar)
            {
                if (isMortar)
                    mortarCount++;
            }

            float share = mortarCount / (float)mortar.Length;

            return share >= MinMortarShare && share <= MaxMortarShare;
        }

        /// <summary>The largest connected area without joints (four neighbours, wrapping around), as a share of the
        /// texture.</summary>
        public static float LargestStoneShare(bool[] mortar)
        {
            return mortar == null || mortar.Length == 0 ? 0f : MeasureLargestStoneShare(mortar);
        }

        private static float MeasureLargestStoneShare(bool[] mortar)
        {
            bool[] done = new bool[mortar.Length];
            Stack<int> open = new Stack<int>();
            int largest = 0;

            for (int i = 0; i < mortar.Length; i++)
            {
                if (mortar[i] || done[i])
                    continue;

                int pixels = 0;

                open.Push(i);
                done[i] = true;

                while (open.Count > 0)
                {
                    int at = open.Pop();
                    int x = at % Size;
                    int y = at / Size;

                    pixels++;

                    foreach (int n in new[] { (y * Size) + Wrap(x + 1), (y * Size) + Wrap(x - 1),
                        (Wrap(y + 1) * Size) + x, (Wrap(y - 1) * Size) + x })
                    {
                        if (!mortar[n] && !done[n])
                        {
                            done[n] = true;
                            open.Push(n);
                        }
                    }
                }

                largest = Math.Max(largest, pixels);
            }

            return largest / (float)mortar.Length;
        }

        /// <summary>Water (palette 48 to 63) and lava (16 to 23), the same ranges as
        /// in UWLookupTables.MaterialLookup.</summary>
        private static float GetLiquidShare(byte[] indices)
        {
            if (indices == null || indices.Length == 0)
                return 0f;

            int liquid = 0;

            foreach (byte index in indices)
            {
                if ((index >= 48 && index <= 63) || (index >= 16 && index <= 23))
                    liquid++;
            }

            return liquid / (float)indices.Length;
        }

        /// <summary>The top of each stone: connected areas without joints (four
        /// neighbours, wrapping around) get a fixed height from their first pixel.</summary>
        private static float[] GetStoneTops(bool[] mortar)
        {
            float[] top = new float[mortar.Length];
            bool[] done = new bool[mortar.Length];
            Stack<int> open = new Stack<int>();
            List<int> stone = new List<int>();

            for (int i = 0; i < mortar.Length; i++)
            {
                if (mortar[i] || done[i])
                    continue;

                stone.Clear();
                open.Push(i);
                done[i] = true;

                while (open.Count > 0)
                {
                    int at = open.Pop();

                    stone.Add(at);

                    int x = at % Size;
                    int y = at / Size;

                    Visit(mortar, done, open, (Wrap(y) * Size) + Wrap(x + 1));
                    Visit(mortar, done, open, (Wrap(y) * Size) + Wrap(x - 1));
                    Visit(mortar, done, open, (Wrap(y + 1) * Size) + Wrap(x));
                    Visit(mortar, done, open, (Wrap(y - 1) * Size) + Wrap(x));
                }

                // Fixed variation from the position: a simple integer hash, no Random.
                uint hash = (uint)i * 2654435761u;

                hash ^= hash >> 13;
                hash *= 1274126177u;
                hash ^= hash >> 16;

                float stoneTop = 1f - (StoneHeightVariation * ((hash & 0xFFFF) / 65535f));

                foreach (int at in stone)
                    top[at] = stoneTop;
            }

            return top;
        }

        private static void Visit(bool[] mortar, bool[] done, Stack<int> open, int at)
        {
            if (mortar[at] || done[at])
                return;

            done[at] = true;
            open.Push(at);
        }

        private static int Wrap(int value)
        {
            return ((value % Size) + Size) % Size;
        }

        private static float[] BoxBlur(float[] source, int radius)
        {
            float[] target = new float[source.Length];
            float weight = 1f / ((2 * radius + 1) * (2 * radius + 1));

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float sum = 0f;

                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        int row = Wrap(y + dy) * Size;

                        for (int dx = -radius; dx <= radius; dx++)
                            sum += source[row + Wrap(x + dx)];
                    }

                    target[(y * Size) + x] = sum * weight;
                }
            }

            return target;
        }

        /// <summary>Connected joint pieces (eight neighbours, wrapping around) below the
        /// minimum size are removed.</summary>
        private static void RemoveSmallIslands(bool[] mask, int minPixels)
        {
            int[] label = new int[mask.Length];
            List<int> island = new List<int>();
            Stack<int> open = new Stack<int>();
            int next = 1;

            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i] || label[i] != 0)
                    continue;

                island.Clear();
                open.Push(i);
                label[i] = next;

                while (open.Count > 0)
                {
                    int at = open.Pop();

                    island.Add(at);

                    int x = at % Size;
                    int y = at / Size;

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int n = (Wrap(y + dy) * Size) + Wrap(x + dx);

                            if (mask[n] && label[n] == 0)
                            {
                                label[n] = next;
                                open.Push(n);
                            }
                        }
                    }
                }

                if (island.Count < minPixels)
                {
                    foreach (int at in island)
                        mask[at] = false;
                }

                next++;
            }
        }

        /// <summary>Distance to the nearest joint, up to at most limit (then limit).</summary>
        private static float[] DistanceToMortar(bool[] mortar, int limit)
        {
            float[] distance = new float[mortar.Length];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float best = limit;

                    for (int dy = -limit; dy <= limit; dy++)
                    {
                        int row = Wrap(y + dy) * Size;

                        for (int dx = -limit; dx <= limit; dx++)
                        {
                            if (!mortar[row + Wrap(x + dx)])
                                continue;

                            float d = (float)System.Math.Sqrt((dx * dx) + (dy * dy));

                            if (d < best)
                                best = d;
                        }
                    }

                    distance[(y * Size) + x] = best;
                }
            }

            return distance;
        }
    }
}
