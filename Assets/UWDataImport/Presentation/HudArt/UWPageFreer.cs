#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// A PICTURE LYING ON MAIN.BYT FREED FROM THE PAGE AROUND IT - the paperdoll's body when the
    /// character creation's silhouette is missing, the helmet that paints the page. UWHudArt.FreeOnPage forwards to this builder;
    /// the six steps are local functions, and their depths depend on the walk's order, which stays fixed.
    /// Free(UWPicture main, ...) is the core on pictures alone.
    /// </summary>
    public static class UWPageFreer
    {
        // ------------------------------------------------- The page freer

        /// <summary>Not taken out (Free's state per pixel).</summary>
        private const int Kept = int.MinValue;

        /// <summary>
        /// A picture lying on MAIN.BYT at mainX/Y freed from the page around it (on a back of its own the figure
        /// would stand in a box of copper; BODIES.GR
        /// pictures are opaque, their background the page itself at UWPaperdollBuilder.PaperdollBodyX/Y
        /// - pixel for pixel, but for a drop shadow). The SHADOW the original paints along the figure is
        /// wide and in its own colours, so in steps:
        ///   1. From the edges: every pixel that equals the page; from there two more steps into what
        ///      does not (near the page) - but only into light pixels (luma 50 and more): the legs are
        ///      outlined in dark brown at places, not black.
        ///   2. The shadow: it falls to the right, so further steps go only LEFTWARD into it (or up
        ///      and down within it), six at most, and only into pixels darker than the page there.
        ///   No step enters a black pixel or one SANDWICHED between two black ones (a gap in the
        ///   outline); the shadow also stays out of the outline's band (a pixel around every black
        ///   one), so it does not slip through wider gaps into the figure.
        ///   3. The shadow the band kept: a pixel darker than the page with the taken-out background
        ///      on one side and the outline two away on the other, then one away (shadow at the shoulder); then any pixel with the outline on one side and the taken-out
        ///      background on the opposite side.
        ///   4. Enclosed strips of background, between the arms and the body and between the legs,
        ///      which no flood from outside reaches: 4-connected pieces between the
        ///      outlines of at most 40 pixels and at most 3 wide or high, every pixel the page or
        ///      darker than it by more than 20 (the armour's own dark patches are not that dark).
        ///   5. Spurs and specks: a pixel with five or more of its eight neighbours gone (six for a
        ///      black one) goes too, twice.
        ///   6. Of what stays, only the largest 8-connected piece (unless largestOnly is off - an
        ///      armour piece may be two gloves or two boots; then the shadow may also start at the
        ///      picture's edge, where a piece's painted shadow reaches it).
        /// The shirts and trousers are the page's own browns, so where a gap between the
        /// legs is as wide and as dark as a leg, neither shape nor colour tells them apart.
        /// </summary>
        public static UWPicture Free(UWTextures textures, UWPicture body, int mainX, int mainY, bool largestOnly = true)
        {
            return Free(UWMainFrame.Picture(textures), body, mainX, mainY, largestOnly);
        }

        /// <summary>The same on the frame picture given (main).</summary>
        public static UWPicture Free(UWPicture main, UWPicture body, int mainX, int mainY, bool largestOnly = true)
        {
            UWPicture framePicture = main;
            int width = body.Width;
            int height = body.Height;
            int[] depth = new int[width * height];
            bool[] band = new bool[width * height];
            Queue<int> open = new Queue<int>();

            for (int at = 0; at < depth.Length; at++)
                depth[at] = Kept;

            bool Page(int x, int y)
            {
                return UWPixelRules.SameRgb(body.Get(x, y), framePicture.Get(mainX + x, mainY + y));
            }

            bool Black(int x, int y)
            {
                return UWPixelRules.IsOutlineBlack(body.Get(x, y));
            }

            bool Darker(int x, int y)
            {
                return UWPixelRules.Luma(body.Get(x, y)) < UWPixelRules.Luma(framePicture.Get(mainX + x, mainY + y)) - UWHudTuning.PageFreer.DarkerBy;
            }

            bool Gone(int x, int y)
            {
                return x < 0 || y < 0 || x >= width || y >= height || depth[(y * width) + x] != Kept;
            }

            bool BlackAt(int x, int y)
            {
                return x >= 0 && y >= 0 && x < width && y < height && Black(x, y);
            }

            bool Sandwiched(int x, int y)
            {
                return (BlackAt(x + 1, y) && BlackAt(x - 1, y)) || (BlackAt(x, y + 1) && BlackAt(x, y - 1))
                    || (BlackAt(x + 1, y + 1) && BlackAt(x - 1, y - 1)) || (BlackAt(x + 1, y - 1) && BlackAt(x - 1, y + 1));
            }

            float BelowPage(int x, int y)
            {
                return UWPixelRules.Luma(framePicture.Get(mainX + x, mainY + y)) - UWPixelRules.Luma(body.Get(x, y));
            }

            // The fringe lists of steps 3 and 5.
            List<int> fringe = new List<int>();

            // The outline's band: a pixel around every black one.
            void MarkBand()
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (!Black(x, y))
                            continue;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (x + dx >= 0 && y + dy >= 0 && x + dx < width && y + dy < height)
                                    band[((y + dy) * width) + x + dx] = true;
                            }
                        }
                    }
                }
            }

            void PageAndShadow()
            {
                // 1 and 2: the page, the steps near it, the shadow.
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (x != 0 && y != 0 && x != width - 1 && y != height - 1)
                            continue;

                        if (Page(x, y))
                        {
                            depth[(y * width) + x] = 0;
                            open.Enqueue((y * width) + x);
                        }
                        else if (!largestOnly && !Black(x, y) && Darker(x, y))
                        {
                            // An armour piece's shadow reaching its edge (a woman's helmet paints three
                            // or four columns of it at its right).
                            depth[(y * width) + x] = -1;
                            open.Enqueue((y * width) + x);
                        }
                    }
                }

                while (open.Count > 0)
                {
                    int at = open.Dequeue();
                    int x = at % width;
                    int y = at / width;
                    int from = depth[at];

                    for (int dir = 0; dir < 4; dir++)
                    {
                        int dx = dir == 0 ? 1 : dir == 1 ? -1 : 0;
                        int dy = dir == 2 ? 1 : dir == 3 ? -1 : 0;
                        int nx = x + dx;
                        int ny = y + dy;

                        if (Gone(nx, ny) || Black(nx, ny))
                            continue;

                        int next = (ny * width) + nx;
                        int to;

                        if (from == 0 && Page(nx, ny))
                            to = 0;
                        else if (Sandwiched(nx, ny))
                            continue;
                        else if (from >= 0 && from < UWHudTuning.PageFreer.NearSteps && UWPixelRules.Luma(body.Get(nx, ny)) >= UWHudTuning.PageFreer.NearLuma)
                            to = from + 1;
                        else if (band[next])
                            continue;
                        else if ((dx == -1 || (dx == 0 && from < 0)) && Math.Abs(from) < UWHudTuning.PageFreer.ShadowSteps && Darker(nx, ny))
                            to = -(Math.Abs(from) + 1);
                        else
                            continue;

                        depth[next] = to;
                        open.Enqueue(next);
                    }
                }
            }

            void ShadowKept()
            {
                // 3: the shadow the band kept (outline two away, then one away), then the fringe along the
                // outline.
                for (int reach = 2; reach >= 1; reach--)
                {
                    fringe.Clear();

                    for (int y = 1; y < height - 1; y++)
                    {
                        for (int x = 1; x < width - 1; x++)
                        {
                            if (Gone(x, y) || Black(x, y) || !Darker(x, y))
                                continue;

                            for (int dir = 0; dir < 4; dir++)
                            {
                                int dx = dir == 0 ? 1 : dir == 1 ? -1 : 0;
                                int dy = dir == 2 ? 1 : dir == 3 ? -1 : 0;
                                int outX = x - (dx * reach);
                                int outY = y - (dy * reach);
                                bool betweenFree = reach == 1 || (!BlackAt(x - dx, y - dy) && !Gone(x - dx, y - dy));

                                if (Gone(x + dx, y + dy) && BlackAt(outX, outY) && betweenFree)
                                {
                                    fringe.Add((y * width) + x);
                                    break;
                                }
                            }
                        }
                    }

                    foreach (int at in fringe)
                        depth[at] = -9;
                }

                fringe.Clear();

                for (int y = 1; y < height - 1; y++)
                {
                    for (int x = 1; x < width - 1; x++)
                    {
                        if (Gone(x, y) || Black(x, y))
                            continue;

                        if ((Black(x - 1, y) && Gone(x + 1, y)) || (Black(x + 1, y) && Gone(x - 1, y))
                            || (Black(x, y - 1) && Gone(x, y + 1)) || (Black(x, y + 1) && Gone(x, y - 1)))
                            fringe.Add((y * width) + x);
                    }
                }

                foreach (int at in fringe)
                    depth[at] = -9;
            }

            void EnclosedStrips()
            {
                // 4: enclosed strips of background.
                bool[] seen = new bool[depth.Length];
                List<int> strip = new List<int>();

                for (int start = 0; start < depth.Length; start++)
                {
                    if (seen[start] || depth[start] != Kept || Black(start % width, start / width))
                        continue;

                    strip.Clear();
                    seen[start] = true;
                    open.Enqueue(start);

                    int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
                    bool background = true;

                    while (open.Count > 0)
                    {
                        int at = open.Dequeue();
                        int x = at % width;
                        int y = at / width;

                        strip.Add(at);
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                        background &= Page(x, y) || BelowPage(x, y) > UWHudTuning.PageFreer.StripBelowPage;

                        for (int dir = 0; dir < 4; dir++)
                        {
                            int nx = x + (dir == 0 ? 1 : dir == 1 ? -1 : 0);
                            int ny = y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);

                            if (Gone(nx, ny) || Black(nx, ny) || seen[(ny * width) + nx])
                                continue;

                            seen[(ny * width) + nx] = true;
                            open.Enqueue((ny * width) + nx);
                        }
                    }

                    bool narrow = Math.Min(maxX - minX + 1, maxY - minY + 1) <= UWHudTuning.PageFreer.StripMaxThickness;

                    if (background && narrow && strip.Count <= UWHudTuning.PageFreer.StripMaxPixels)
                    {
                        foreach (int at in strip)
                            depth[at] = -8;
                    }
                }
            }

            void Specks()
            {
                // 5: spurs and specks.
                for (int pass = 0; pass < 2; pass++)
                {
                    fringe.Clear();

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (Gone(x, y))
                                continue;

                            int around = 0;

                            for (int dy = -1; dy <= 1; dy++)
                            {
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    if ((dx != 0 || dy != 0) && Gone(x + dx, y + dy))
                                        around++;
                                }
                            }

                            if (around >= (Black(x, y) ? UWHudTuning.PageFreer.BlackSpeckGone : UWHudTuning.PageFreer.SpeckGone))
                                fringe.Add((y * width) + x);
                        }
                    }

                    foreach (int at in fringe)
                        depth[at] = -9;
                }
            }

            UWPicture LargestPiece()
            {
                // 6: the largest piece of what stays.
                int[] piece = new int[depth.Length];
                int best = 0;
                int bestSize = 0;
                int pieces = 0;

                for (int start = 0; start < depth.Length; start++)
                {
                    if (depth[start] != Kept || piece[start] != 0)
                        continue;

                    int size = 0;

                    pieces++;
                    piece[start] = pieces;
                    open.Enqueue(start);

                    while (open.Count > 0)
                    {
                        int at = open.Dequeue();
                        int x = at % width;
                        int y = at / width;

                        size++;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                int ny = y + dy;

                                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                                    continue;

                                int next = (ny * width) + nx;

                                if (depth[next] != Kept || piece[next] != 0)
                                    continue;

                                piece[next] = pieces;
                                open.Enqueue(next);
                            }
                        }
                    }

                    if (size > bestSize)
                    {
                        bestSize = size;
                        best = pieces;
                    }
                }

                UWPicture result = new UWPicture(width, height);

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int pieceOf = piece[(y * width) + x];

                        if (pieceOf != 0 && (pieceOf == best || !largestOnly))
                            result.Set(x, y, body.Get(x, y));
                    }
                }

                return result;
            }

            MarkBand();
            PageAndShadow();
            ShadowKept();
            EnclosedStrips();
            Specks();

            return LargestPiece();
        }
    }
}
