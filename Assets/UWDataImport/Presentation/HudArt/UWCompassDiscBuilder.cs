#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE COMPASS ON ITS STONE DISC and the compass's cross freed (MAIN.BYT, COMPASS.GR). Build reads the pictures,
    /// Compose works on the frame picture and the disc picture given. UWHudArt forwards to this builder.
    /// </summary>
    public static class UWCompassDiscBuilder
    {
        // ------------------------------------------------- The compass on its stone disc (MAIN.BYT, COMPASS.GR)

        /// <summary>The compass on its stone disc: its picture's top left in MAIN.BYT (the cross's
        /// top, row 131, down to the pedestal's foot, row 166; the disc's left to its right edge),
        /// with a pixel of room left, right and below for the outline.</summary>
        public const int CompassDiscX = UWMainFrame.CompassMaskX - 1;

        public const int CompassDiscY = UWClassicLayout.Compass.Top;

        /// <summary>The rows of the disc picture whose stone is the disc's top (MAIN.BYT down to row
        /// 156): the F pixels draw from there only, not from the pedestal's lighter front.</summary>
        private const int CompassDiscTopRows = UWMainFrame.CompassDiscTopRow - CompassDiscY + 1;

        /// <summary>
        /// THE COMPASS ON ITS STONE DISC (Classic+): the compass freed with its
        /// stone disc, so the movement arrows can show on the compass's stone disc:
        /// the frame's compass pedestal with the disc picture COMPASS.GR 0, freed by UWHudMasks.CompassDisc,
        /// the arrows on its front kept. The cross and the rim under it (F) are grown anew: on the
        /// top edge in the colour of the nearest outline pixel the disc kept, the rest from the
        /// disc's own granite, pixel by pixel - those first that have the most finished neighbours -
        /// each taking the granite pixel (X, on the disc's top, within six rows) whose surroundings
        /// within two pixels match best, one of the three best by a fixed seeded sequence. The
        /// turning cross (UWHudCompass.BuildComposite, freed) is laid on top of it per step.
        /// outline: THE BLACK OUTLINE the original's disc has in the frame, which the mask leaves
        /// out - one pixel all round, as an option.
        /// </summary>
        public static UWPicture Build(UWTextures textures, bool outline)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildCompassDisc(textures, outline);
        }

        /// <summary>The first game's disc (Build, through UWClassicLayout).</summary>
        public static UWPicture BuildUw1(UWTextures textures, bool outline)
        {
            UWTexture stone = textures.GetTextureByType(UWTexture.TextureTypes.COMPASS, 0);

            return Compose(UWMainFrame.Picture(textures), stone != null ? UWPicture.From(stone) : null, outline);
        }

        /// <summary>The disc from the frame picture and the disc picture (COMPASS.GR 0; null: the
        /// frame's own).</summary>
        public static UWPicture Compose(UWPicture main, UWPicture? stone, bool outline)
        {
            UWMaskText mask = UWHudMasks.CompassDisc;
            int width = mask.Width;
            int height = mask.Height;
            UWPicture disc = main.Crop(mask.Place);

            if (stone != null)
                disc.Overlay(stone, UWClassicLayout.Compass.Left - UWMainFrame.CompassMaskX, UWClassicLayout.Compass.Top - CompassDiscY);

            UWMask known = new UWMask(width, height);
            List<int> todo = new List<int>();
            List<int> sources = new List<int>();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    char maskChar = mask.At(x, y);
                    UWColor32 colour = disc.Get(x, y);

                    if (maskChar == '.')
                    {
                        disc.Set(x, y, UWPixelOps.Transparent);
                        continue;
                    }

                    // Opaque: the frame picture's black (palette index 0) comes transparent.
                    disc.Set(x, y, UWPixelOps.Opaque(colour));

                    if (maskChar == 'F')
                        todo.Add((y * width) + x);
                    else
                        known[x, y] = true;
                }
            }

            // The sources: the disc top's granite - not its dark outline at the top edge, not the
            // darker rim, else they spread into the middle as streaks.
            for (int y = 0; y < CompassDiscTopRows; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    UWColor32 colour = disc.Get(x, y);

                    if (mask.Is(x, y, 'X') && !CompassDiscEdge(x, y) && UWPixelRules.Sum(colour) >= UWHudTuning.Compass.GraniteMin)
                        sources.Add((y * width) + x);
                }
            }

            // The top edge first: an F pixel with nothing above it takes the colour of the nearest
            // edge pixel the disc kept (its dark outline).
            foreach (int at in todo.ToArray())
            {
                int x = at % width;
                int y = at / width;

                if (!CompassDiscEdge(x, y))
                    continue;

                int nearest = -1;

                for (int distance = 1; distance < width && nearest < 0; distance++)
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        int sx = x + (side * distance);

                        for (int sy = Math.Max(0, y - 1); sy <= Math.Min(height - 1, y + 1) && nearest < 0; sy++)
                        {
                            if (sx >= 0 && sx < width && mask.Is(sx, sy, 'X') && CompassDiscEdge(sx, sy))
                                nearest = (sy * width) + sx;
                        }
                    }
                }

                if (nearest >= 0)
                    disc.Set(x, y, disc.Get(nearest % width, nearest / width));

                known[x, y] = true;
                todo.Remove(at);
            }

            UWSeededRandom random = new UWSeededRandom(CompassDiscSeed);
            long[] bestCosts = new long[UWTextureSynth.Best];
            int[] best = new int[UWTextureSynth.Best];

            while (todo.Count > 0)
            {
                // The pixels with the most finished neighbours first, an onion from the edge in.
                int most = -1;

                foreach (int at in todo)
                    most = Math.Max(most, known.CountAround(at % width, at / width));

                List<int> batch = todo.FindAll(at => known.CountAround(at % width, at / width) == most);

                foreach (int at in batch)
                {
                    int x = at % width;
                    int y = at / width;
                    int found = 0;

                    foreach (int source in sources)
                    {
                        int sourceX = source % width;
                        int sourceY = source / width;

                        if (Math.Abs(sourceY - y) > UWHudTuning.Compass.SourceRows)
                            continue;

                        // The disc against itself: both neighbourhoods only where the disc is finished; at
                        // least three pixels compared.
                        if (!UWTextureSynth.MatchCost(disc, known, x, y, 0, height, disc, known, 0, sourceX, sourceY, 3,
                            out long cost))
                            continue;

                        UWTextureSynth.PickBest3(bestCosts, best, ref found, cost, source);
                    }

                    if (found > 0)
                    {
                        int pick = UWTextureSynth.PickOne(best, found, random);

                        disc.Set(x, y, disc.Get(pick % width, pick / width));
                    }

                    known[x, y] = true;
                    todo.Remove(at);
                }
            }

            // The room for the outline, and the outline: every empty pixel touching the disc, also
            // diagonally.
            UWPicture result = UWPixelOps.Pad(disc, UWMainFrame.CompassMaskX - CompassDiscX, 0, 1, 1);

            if (!outline)
                return result;

            UWPicture shape = UWPixelOps.Copy(result);

            UWPixelOps.Outline(result, (x, y) => shape.Get(x, y).A == 0,
                (x, y) => x >= 0 && y >= 0 && x < shape.Width && y < shape.Height && shape.Get(x, y).A != 0, UWPixelOps.Black);

            return result;
        }

        /// <summary>The seed of the F pixels' sequence (UWSeededRandom).</summary>
        private const uint CompassDiscSeed = 0x5BD1E995u;

        /// <summary>Whether a disc pixel lies on its top edge: nothing of the disc right above it.</summary>
        private static bool CompassDiscEdge(int x, int y)
        {
            return !UWHudMasks.CompassDisc.Is(x, y, '.') && (y == 0 || UWHudMasks.CompassDisc.Is(x, y - 1, '.'));
        }

        /// <summary>The easy-movement arrow at a pixel of the disc picture (rows from the top), -1
        /// for none - the original's own click areas (UWClickRules.EasyArrows, y counted from the
        /// bottom of the 200-row screen).</summary>
        public static int CompassDiscArrowAt(int x, int y)
        {
            int screenX = CompassDiscX + x;
            int screenY = UWClassicLayout.Screen.Height - 1 - (CompassDiscY + y);

            for (int arrow = 0; arrow < UWClickRules.EasyArrows.Length; arrow++)
            {
                if (UWClickRules.EasyArrows[arrow].Contains(screenX, screenY))
                    return arrow;
            }

            return -1;
        }

        // ------------------------------------------------- The second game's recess and compass (UW2 plan stage U6 step 1)

        /// <summary>The room round the second game's disc for its outline, a pixel each way.</summary>
        public const int Uw2DiscPad = 1;

        /// <summary>
        /// THE SECOND GAME'S DISC: the middle recess of the marble ledge (UWClassicLayoutUw2.CompassRecess) cut from the
        /// frame by its mask (UWHudMasks.CompassRecessUw2), every pixel opaque (the frame's near black is no clear colour
        /// there, UWMainFrame.Picture), with its cross, gem and needle baked in - the compass's whole picture covers them
        /// (UWCompassGeometry.IsFreedOnDisc false). A pixel of room each way; outline: black there, as the first game's.
        /// </summary>
        public static UWPicture BuildUw2(UWTextures textures, bool outline)
        {
            return ComposeUw2(UWMainFrame.Picture(textures), outline);
        }

        public static UWPicture ComposeUw2(UWPicture main, bool outline)
        {
            UWMaskText mask = UWHudMasks.CompassRecessUw2;
            UWPicture recess = main.Crop(mask.Place);

            UWPixelOps.MakeOpaque(recess);
            UWPixelOps.Clear(recess, mask.Where('.'));

            UWPicture result = UWPixelOps.Pad(recess, Uw2DiscPad, Uw2DiscPad, Uw2DiscPad, Uw2DiscPad);

            if (!outline)
                return result;

            UWPicture shape = UWPixelOps.Copy(result);

            UWPixelOps.Outline(result, (x, y) => shape.Get(x, y).A == 0,
                (x, y) => x >= 0 && y >= 0 && x < shape.Width && y < shape.Height && shape.Get(x, y).A != 0, UWPixelOps.Black);

            return result;
        }

        /// <summary>The second game's compass pictures: the four faces (COMPASS.GR 0 to 3, by step & 3) and the sixteen
        /// needles (4 to 19, by step).</summary>
        private const int Uw2Faces = 4;

        /// <summary>Where a second-game compass picture lies on the screen (rows from the top): the face at 0x5E/0x33,
        /// a needle at nedl_x + 0x78, nedl_y + 0x2B (UWClassicLayoutUw2.Compass).</summary>
        private static void Uw2PictureAt(int picture, out int x, out int y)
        {
            if (picture < Uw2Faces)
            {
                x = UWClassicLayoutUw2.Compass.Left;
                y = UWClassicLayoutUw2.Compass.Top;

                return;
            }

            int step = picture - UWClassicLayoutUw2.Compass.FirstNeedle;

            x = UWClassicLayoutUw2.Compass.NeedleBaseX + UWClassicLayoutUw2.Compass.NeedleX[step];
            y = UWClassicLayout.Screen.Height - 1 - (UWClassicLayoutUw2.Compass.NeedleBaseY + UWClassicLayoutUw2.Compass.NeedleY[step]);
        }

        private static UWTexture? Uw2Picture(UWTextures textures, int picture)
        {
            try
            {
                UWTexture? texture = textures != null ? textures.GetTextureByType(UWTexture.TextureTypes.COMPASS, picture) : null;

                return texture != null && texture.Width > 0 && texture.Height > 0 ? texture : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The box all four faces and sixteen needles take together on the screen, so every step's picture has
        /// one size and place (as the first game's UWHudCompass.BuildComposite); empty without the pictures.</summary>
        public static UWRectInt Uw2CompassBox(UWTextures textures)
        {
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;

            for (int picture = 0; picture < UWClassicLayoutUw2.Compass.FirstNeedle + UWClassicLayoutUw2.Compass.NeedleX.Length; picture++)
            {
                UWTexture? texture = Uw2Picture(textures, picture);

                if (texture == null)
                    return new UWRectInt(UWClassicLayoutUw2.Compass.Left, UWClassicLayoutUw2.Compass.Top, 0, 0);

                Uw2PictureAt(picture, out int x, out int y);
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + texture.Width);
                bottom = Math.Max(bottom, y + texture.Height);
            }

            return new UWRectInt(left, top, right - left, bottom - top);
        }

        /// <summary>
        /// THE SECOND GAME'S COMPASS OF A STEP over the box of all its pictures (Uw2CompassBox): the face of step & 3 and
        /// the step's needle, both opaque as the classic screen draws them; freed: the cross and the needle's tip alone,
        /// by the first game's rules (CompassCrossMask, CompassTipKeeps) on the pictures' opaque colours. Null without the
        /// pictures.
        /// </summary>
        public static UWPicture? ComposeUw2Compass(UWTextures textures, int step, bool freed)
        {
            UWRectInt box = Uw2CompassBox(textures);

            if (box.Width <= 0 || box.Height <= 0)
                return null;

            int needles = UWClassicLayoutUw2.Compass.NeedleX.Length;
            int wrappedStep = ((step % needles) + needles) % needles;
            UWPicture result = new UWPicture(box.Width, box.Height);

            foreach (int pictureIndex in new[] { wrappedStep & (Uw2Faces - 1), UWClassicLayoutUw2.Compass.FirstNeedle + wrappedStep })
            {
                UWTexture? texture = Uw2Picture(textures, pictureIndex);

                if (texture == null)
                    return null;

                UWPicture picture = UWPicture.FromOpaque(texture);
                bool[]? keep = null;

                if (freed)
                {
                    if (pictureIndex < Uw2Faces)
                        keep = CompassCrossMask(picture.Pixels, picture.Width, picture.Height);
                    else
                    {
                        keep = new bool[picture.Pixels.Length];

                        for (int at = 0; at < keep.Length; at++)
                            keep[at] = CompassTipKeeps(picture.Pixels[at]);
                    }

                    for (int at = 0; at < keep.Length; at++)
                    {
                        if (!keep[at])
                            picture.Pixels[at] = UWPixelOps.Transparent;
                    }
                }

                Uw2PictureAt(pictureIndex, out int x, out int y);
                result.Overlay(picture, x - box.X, y - box.Y);
            }

            return result;
        }

        // ------------------------------------------------- The compass's cross, freed (COMPASS.GR)

        /// <summary>
        /// THE COMPASS'S CROSS WITHOUT ITS STONE: the compass stands free in
        /// the modern interface (the original's disc has a black edge, except north, which has a red pixel).
        /// The four disc pictures (COMPASS.GR 0-3) are opaque 52x26 and carry the cross in four turns
        /// over the disc's slate rim and granite; what belongs to the cross is the LARGEST connected
        /// piece of WARM pixels (gold and brown: red minus blue over 25) and the PURE BLACK pixels
        /// touching it (the outline is 0/0/0; the stone's darkest greys are 28 to 48). Grey and blue
        /// stone drops out, also inside the rings of the turned crosses, and so do the rust spots on
        /// the rim, which do not touch the cross.
        /// Pixels top-down, as UWTexture.GetUWColor32 gives them; true for the cross.
        /// </summary>
        public static bool[] CompassCrossMask(UWColor32[] pixels, int width, int height)
        {
            int count = width * height;
            UWMask warm = new UWMask(width, height);

            for (int at = 0; at < count; at++)
                warm.Bits[at] = pixels[at].A > 0 && pixels[at].R - pixels[at].B > UWHudTuning.Compass.CrossWarm;

            // The largest 4-connected piece (of pieces as large the first found) and the pure black
            // among its eight neighbours.
            UWMask body = warm.Largest(false);
            bool[] mask = new bool[count];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;

                    mask[at] = body.Bits[at] || (UWPixelRules.IsPureBlack(pixels[at]) && body.AnyAround(x, y));
                }
            }

            return mask;
        }

        /// <summary>The needle tips (COMPASS.GR 4-19) are small opaque pictures with the disc's stone
        /// around the red point: only their red and their pure black belong to the tip.</summary>
        public static bool CompassTipKeeps(UWColor32 pixel)
        {
            return pixel.A > 0 && (UWPixelRules.IsPureBlack(pixel)
                || (pixel.R > UWHudTuning.Compass.TipRed && pixel.R - pixel.G > UWHudTuning.Compass.TipRedOverGreen));
        }
    }
}
