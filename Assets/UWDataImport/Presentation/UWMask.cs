#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// A PICTURE OF YES AND NO beside UWPicture: rows top
    /// down, one bit per pixel, for what the HUD art builders keep, clear, have finished or may draw
    /// from. It serves the floods, the pieces and the neighbour counts the builders need.
    ///
    /// A flood's or a piece's SET does not depend on the order it is walked in, so one walk serves
    /// them all; where a builder depends on the order (FreeOnPage's depths) it keeps its own.
    /// </summary>
    public sealed class UWMask
    {
        public readonly int Width;

        public readonly int Height;

        /// <summary>The bits, rows top down (index y * Width + x).</summary>
        public readonly bool[] Bits;

        public UWMask(int width, int height)
            : this(width, height, new bool[Math.Max(0, width) * Math.Max(0, height)])
        {
        }

        /// <summary>A mask over the given bits (not copied).</summary>
        public UWMask(int width, int height, bool[] bits)
        {
            Width = Math.Max(0, width);
            Height = Math.Max(0, height);
            Bits = bits;
        }

        public bool this[int x, int y]
        {
            get { return Bits[(y * Width) + x]; }
            set { Bits[(y * Width) + x] = value; }
        }

        public bool Contains(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Width && y < Height;
        }

        /// <summary>The bit, false outside the mask.</summary>
        public bool IsSet(int x, int y)
        {
            return Contains(x, y) && Bits[(y * Width) + x];
        }

        /// <summary>The pixels of a picture a rule holds for.</summary>
        public static UWMask Where(UWPicture picture, Func<UWColor32, bool> rule)
        {
            UWMask mask = new UWMask(picture.Width, picture.Height);

            for (int at = 0; at < mask.Bits.Length; at++)
                mask.Bits[at] = rule(picture.Pixels[at]);

            return mask;
        }

        /// <summary>
        /// A 4-connected flood: the seeds (indices) and every pixel reached from them through pixels
        /// inside the mask's size that passes holds for. The seeds are in whatever passes says of
        /// them.
        /// </summary>
        public static UWMask Flood(int width, int height, IEnumerable<int> seeds, Func<int, int, bool> passes)
        {
            UWMask mask = new UWMask(width, height);
            Queue<int> queue = new Queue<int>();

            foreach (int seed in seeds)
            {
                if (mask.Bits[seed])
                    continue;

                mask.Bits[seed] = true;
                queue.Enqueue(seed);
            }

            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                int x0 = at % mask.Width;
                int y0 = at / mask.Width;

                for (int step = 0; step < 4; step++)
                {
                    int x = x0 + (step == 0 ? 1 : step == 1 ? -1 : 0);
                    int y = y0 + (step == 2 ? 1 : step == 3 ? -1 : 0);

                    if (!mask.Contains(x, y) || mask.Bits[(y * mask.Width) + x] || !passes(x, y))
                        continue;

                    mask.Bits[(y * mask.Width) + x] = true;
                    queue.Enqueue((y * mask.Width) + x);
                }
            }

            return mask;
        }

        /// <summary>The pixels of a picture reached from its border through pixels rule holds for
        /// (4-connected) - a backdrop or a black edge around what stays.</summary>
        public static UWMask FloodFromBorder(UWPicture picture, Func<UWColor32, bool> rule)
        {
            int width = picture.Width;
            int height = picture.Height;
            List<int> seeds = new List<int>();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if ((x == 0 || y == 0 || x == width - 1 || y == height - 1) && rule(picture.Get(x, y)))
                        seeds.Add((y * width) + x);
                }
            }

            return Flood(width, height, seeds, (x, y) => rule(picture.Get(x, y)));
        }

        /// <summary>The set pixels among a pixel's eight neighbours.</summary>
        public int CountAround(int x, int y)
        {
            int count = 0;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dy != 0) && IsSet(x + dx, y + dy))
                        count++;
                }
            }

            return count;
        }

        /// <summary>Whether one of the eight neighbours of a pixel is set.</summary>
        public bool AnyAround(int x, int y)
        {
            return CountAround(x, y) > 0;
        }

        /// <summary>The largest connected piece of the set pixels (4- or 8-connected); of pieces as
        /// large the first found, scanning rows top down.</summary>
        public UWMask Largest(bool eightConnected)
        {
            UWMask best = new UWMask(Width, Height);
            bool[] seen = new bool[Bits.Length];
            List<int> piece = new List<int>();
            Queue<int> queue = new Queue<int>();
            int bestSize = 0;

            for (int start = 0; start < Bits.Length; start++)
            {
                if (!Bits[start] || seen[start])
                    continue;

                piece.Clear();
                seen[start] = true;
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    int at = queue.Dequeue();
                    int x = at % Width;
                    int y = at / Width;

                    piece.Add(at);

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if ((dx == 0 && dy == 0) || (!eightConnected && dx != 0 && dy != 0) || !IsSet(x + dx, y + dy))
                                continue;

                            int next = ((y + dy) * Width) + x + dx;

                            if (seen[next])
                                continue;

                            seen[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                }

                if (piece.Count > bestSize)
                {
                    bestSize = piece.Count;
                    Array.Clear(best.Bits, 0, best.Bits.Length);

                    foreach (int at in piece)
                        best.Bits[at] = true;
                }
            }

            return best;
        }

        /// <summary>One pixel smaller all round: a pixel stays when it and its four neighbours are
        /// set; the outermost rows and columns go.</summary>
        public UWMask Eroded()
        {
            UWMask eroded = new UWMask(Width, Height);

            for (int y = 1; y < Height - 1; y++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    int at = (y * Width) + x;

                    eroded.Bits[at] = Bits[at] && Bits[at - 1] && Bits[at + 1] && Bits[at - Width] && Bits[at + Width];
                }
            }

            return eroded;
        }
    }
}
