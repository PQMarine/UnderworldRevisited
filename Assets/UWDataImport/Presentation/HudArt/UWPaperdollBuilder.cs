#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE PAPERDOLL PAGE, its freed circles and the whole figure without the page (MAIN.BYT,
    /// BODIES.GR, CHRBTNS.GR). The Build methods read the pictures, the Compose methods work on the pictures given -
    /// the frame picture, the body, the character creation's silhouette, the armour. UWHudArt forwards to this builder.
    /// </summary>
    public static class UWPaperdollBuilder
    {
        // ------------------------------------------------- The paperdoll page (MAIN.BYT)

        /// <summary>
        /// The original's inventory page above the backpack - MAIN.BYT x 236 to 317, rows 7 to 81:
        /// the leather with the circles of the shoulders, hands and rings, on which the paperdoll
        /// stands (the character panel of the modern scheme).
        /// WIDENED BY FOUR to the backpack window's 86, so that it docks onto it: the two
        /// leather columns inside each border are doubled (UWMainFrame.PaperdollWidenLeft/Right), so
        /// everything on the page sits PaperdollShift further right.
        /// </summary>
        public static UWPicture BuildPage(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildPaperdollPage(textures);
        }

        // ------------------------------------------------- The second game

        /// <summary>The second game's inventory page (PANELS.GR 0) as a picture.</summary>
        internal static UWPicture Uw2Page(UWTextures textures)
        {
            return UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.PANELS, 0));
        }

        /// <summary>
        /// THE SECOND GAME'S PAGE: the marble above the backpack with the rings of the shoulders, the hands and the
        /// fingers, as PANELS.GR 0 has it - its rows down to the light line over the pack's circles
        /// (UWPaperdollGeometry.Uw2PageRows). Nothing is widened and nothing removed: the page is the panel's width
        /// near enough, and the weight is written on the bare marble.
        /// </summary>
        public static UWPicture ComposePageUw2(UWPicture page)
        {
            return page.Crop(new UWRectInt(0, 0, Math.Min(page.Width, UWPaperdollGeometry.Uw2PageWidth),
                Math.Min(page.Height, UWPaperdollGeometry.Uw2PageRows)));
        }

        /// <summary>
        /// THE SECOND GAME'S PAGE WITHOUT ITS MARBLE, for a back of the panel's own: only the rings, which are the
        /// page's pixels darker or lighter than any of the marble (UWHudTuning.Slot's bounds for the second game) -
        /// inside the page's black border. With carve they are carved into the back as the first game's.
        /// </summary>
        public static UWPicture ComposeMarksUw2(UWPicture page, List<UWColor32>? carve = null)
        {
            UWPicture crop = ComposePageUw2(page);
            UWPicture result = new UWPicture(crop.Width, crop.Height);

            for (int y = 1; y < crop.Height - 1; y++)
            {
                // Not the page's shaded left edge, whose darkest pixels are the rings' black.
                for (int x = Uw2MarksLeft; x < crop.Width - 1; x++)
                {
                    UWColor32 pixel = crop.Get(x, y);
                    float luma = UWPixelRules.Luma(pixel);
                    bool dark = luma <= UWHudTuning.PaperdollMarks.RingDarkLumaUw2;

                    if (!dark && luma < UWHudTuning.Slot.RingLightLumaUw2)
                        continue;

                    result.Set(x, y, carve != null && carve.Count > 0 ? (dark ? carve[0] : carve[carve.Count - 1]) : pixel);
                }
            }

            return result;
        }

        /// <summary>The first column of the second game's page that can carry a ring's mark.</summary>
        private const int Uw2MarksLeft = 5;

        /// <summary>
        /// A piece of the second game's armour (ARMOR_F, ARMOR_M) as a picture, as the classic screen draws it: the
        /// picture's own colour 0 is clear and EVERY OTHER PIXEL IS DRAWN - also the black outline. That outline is
        /// the second game's near black (0, 0, 4), and a colour with no red, no green and some blue is what the
        /// FIRST game uses as its transparency marker (UWPalette's rule), so the resolved
        /// colour would come out clear. The first game's finding does not hold for the second game.
        /// </summary>
        public static UWPicture PieceUw2(UWTexture piece)
        {
            UWPicture picture = UWPicture.From(piece);
            byte[] indices = piece.PaletteIndices;

            for (int at = 0; at < picture.Pixels.Length && at < indices.Length; at++)
            {
                picture.Pixels[at] = indices[at] == 0 ? UWPixelOps.Transparent : UWPixelOps.Opaque(picture.Pixels[at]);
            }

            return picture;
        }

        /// <summary>
        /// THE SECOND GAME'S FIGURE without the page: the body picture (BODIES.GR) is a rectangle of the page with
        /// the figure painted on it, as the first game's - but the marble is grey and the figure is not, so the
        /// body is simply every pixel that differs from the page's pixel under it - opaque, for the pictures paint
        /// hair and outline in the near black (0, 0, 4) that the first game's palette rule takes for its
        /// transparency marker (PieceUw2). The armour is drawn over it in the game's order
        /// (UWPaperdollGeometry.Uw2.ArmourOrder), transparent round each piece; A HELMET that paints the page over
        /// the long hair it hides (the women's, as in the first game) is freed the same way and takes the figure
        /// out where its page was. What is left apart from the figure - a few pixels where the body's marble is
        /// not quite the page's, beside the shoulder's ring - goes: only the largest connected piece stays.
        /// armour and at go by UWPaperdollGeometry's Helmet to Boots; the places are the screen's.
        /// </summary>
        public static UWPicture ComposeFigureUw2(UWPicture page, UWPicture body, IList<UWPicture> armour, IList<(int X, int Y)> at,
            out int originX, out int originY)
        {
            UWPaperdollGeometry geometry = UWPaperdollGeometry.Uw2;
            int left = geometry.BodyX;
            int top = geometry.BodyY;
            int right = left + body.Width;
            int bottom = top + body.Height;

            for (int armourIndex = 0; armourIndex < armour.Count; armourIndex++)
            {
                if (armour[armourIndex] == null)
                    continue;

                left = Math.Min(left, at[armourIndex].X);
                top = Math.Min(top, at[armourIndex].Y);
                right = Math.Max(right, at[armourIndex].X + armour[armourIndex].Width);
                bottom = Math.Max(bottom, at[armourIndex].Y + armour[armourIndex].Height);
            }

            UWPicture figure = new UWPicture(right - left, bottom - top);

            for (int y = 0; y < body.Height; y++)
            {
                for (int x = 0; x < body.Width; x++)
                {
                    int pageX = geometry.BodyX - geometry.Page.X + x;
                    int pageY = geometry.BodyY - geometry.Page.Y + y;
                    UWColor32 colour = body.Get(x, y);
                    bool showsPage = pageX >= 0 && pageY >= 0 && pageX < page.Width && pageY < page.Height
                        && UWPixelRules.SameRgb(colour, page.Get(pageX, pageY));

                    if (!showsPage)
                        figure.Set(geometry.BodyX - left + x, geometry.BodyY - top + y, UWPixelOps.Opaque(colour));
                }
            }

            foreach (int pieceIndex in geometry.ArmourOrder)
            {
                UWPicture? piece = pieceIndex < armour.Count ? armour[pieceIndex] : null;

                if (piece == null)
                    continue;

                int x0 = at[pieceIndex].X;
                int y0 = at[pieceIndex].Y;

                if (pieceIndex != UWPaperdollGeometry.Helmet)
                {
                    figure.Overlay(piece, x0 - left, y0 - top);

                    continue;
                }

                for (int y = 0; y < piece.Height; y++)
                {
                    for (int x = 0; x < piece.Width; x++)
                    {
                        UWColor32 colour = piece.Get(x, y);

                        if (colour.A == 0)
                            continue;

                        int pageX = x0 - geometry.Page.X + x;
                        int pageY = y0 - geometry.Page.Y + y;
                        bool showsPage = pageX >= 0 && pageY >= 0 && pageX < page.Width && pageY < page.Height
                            && UWPixelRules.SameRgb(colour, page.Get(pageX, pageY));

                        figure.Set(x0 - left + x, y0 - top + y, showsPage ? UWPixelOps.Transparent : colour);
                    }
                }
            }

            KeepLargestPiece(figure);

            originX = left;
            originY = top;

            return figure;
        }

        /// <summary>Clears every visible pixel that is not part of the picture's largest piece (pixels joined side
        /// to side).</summary>
        private static void KeepLargestPiece(UWPicture picture)
        {
            int width = picture.Width;
            int[] piece = new int[picture.Pixels.Length];
            List<int> sizes = new List<int> { 0 };
            Stack<int> open = new Stack<int>();

            for (int start = 0; start < piece.Length; start++)
            {
                if (piece[start] != 0 || picture.Pixels[start].A == 0)
                    continue;

                int number = sizes.Count;
                int size = 0;

                piece[start] = number;
                open.Push(start);

                while (open.Count > 0)
                {
                    int at = open.Pop();
                    int x = at % width;

                    size++;

                    foreach (int next in new[] { x > 0 ? at - 1 : -1, x < width - 1 ? at + 1 : -1, at - width, at + width })
                    {
                        if (next < 0 || next >= piece.Length || piece[next] != 0 || picture.Pixels[next].A == 0)
                            continue;

                        piece[next] = number;
                        open.Push(next);
                    }
                }

                sizes.Add(size);
            }

            int largest = 0;

            for (int number = 1; number < sizes.Count; number++)
            {
                if (sizes[number] > sizes[largest])
                    largest = number;
            }

            for (int at = 0; at < piece.Length; at++)
            {
                if (piece[at] != largest)
                    picture.Pixels[at] = UWPixelOps.Transparent;
            }
        }

        public static UWPicture ComposePage(UWPicture main)
        {
            UWPicture page = main.Crop(PaperdollPage);

            RemoveWeightStone(page);

            UWPicture result = new UWPicture(PaperdollPageWidth, page.Height);

            for (int x = 0; x < PaperdollPageWidth; x++)
            {
                int column = PageColumnToMain(x) - PaperdollPage.X;

                for (int y = 0; y < page.Height; y++)
                    result.Set(x, y, RightWideningPixel(page, x, y, column));
            }

            return result;
        }

        /// <summary>
        /// A pixel of the widened page where the right doubling meets the right circles (the right
        /// shoulder's and the left hand's, UWMainFrame.PageCircles 1 and 3): their edges reach into the
        /// doubled columns 74 and 75, and plain doubling would draw those arcs twice. A circle keeps the left part's shift (PaperdollShift) up to its own right edge,
        /// and where the doubled copy would show a circle again, the leather a few rows away in the same
        /// column stands in. Elsewhere the plain mapping (column).
        /// </summary>
        private static UWColor32 RightWideningPixel(UWPicture page, int x, int y, int column)
        {
            int first = UWMainFrame.PaperdollWidenRight + 4;

            if (x < first || x >= first + 4)
                return page.Get(column, y);

            // The circle's own column, at the left part's shift - not past its edge into the border.
            int shifted = x - PaperdollShift;

            if (shifted <= UWMainFrame.PaperdollWidenRight + 2 && OnRightCircle(shifted, y))
                return page.Get(shifted, y);

            if (!OnRightCircle(column, y))
                return page.Get(column, y);

            foreach (int rows in new[] { 6, -6, 9, -9, 12, -12 })
            {
                int row = y + rows;

                if (row >= 0 && row < page.Height && !OnRightCircle(column, row))
                    return page.Get(column, row);
            }

            return page.Get(column, y);
        }

        /// <summary>Whether a page pixel (before the widening) lies on the line of a right circle.</summary>
        private static bool OnRightCircle(int x, int y)
        {
            foreach (int circle in new[] { 1, 3 })
            {
                float offsetX = x - UWMainFrame.PageCircles[circle, 0];
                float offsetY = y - UWMainFrame.PageCircles[circle, 1];
                float distance = (float)Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));

                if (Math.Abs(distance - UWMainFrame.PageCircles[circle, 2]) <= UWMainFrame.PageCircles[circle, 3])
                    return true;
            }

            return false;
        }

        /// <summary>The grey stone on which the classic page writes the weight left (MAIN.BYT 298 to 310,
        /// rows 57 to 66): the modern panel shows the weight above the backpack, and the empty stone
        /// would look like something was missing (GitHub issue 22).</summary>
        public static readonly UWRectInt WeightStone = new UWRectInt(298, 57, 13, 10);

        /// <summary>How many rows below the stone the plain leather that covers it is taken from.</summary>
        public const int WeightStoneFillRows = 12;

        /// <summary>A pixel of the stone: grey or black, not the leather's brown (saturation below this).</summary>
        private const float WeightStoneSaturation = 0.35f;

        /// <summary>
        /// The weight stone painted over with the leather WeightStoneFillRows below it - its grey and black
        /// pixels and one pixel round them, its dark outline. The page is the crop of PaperdollPage.
        /// </summary>
        private static void RemoveWeightStone(UWPicture page)
        {
            int left = WeightStone.X - PaperdollPage.X;
            int top = WeightStone.Y - PaperdollPage.Y;
            bool[,] stone = new bool[WeightStone.Width + 2, WeightStone.Height + 2];

            for (int y = 0; y < WeightStone.Height; y++)
            {
                for (int x = 0; x < WeightStone.Width; x++)
                {
                    UWColor32 colour = page.Get(left + x, top + y);
                    int max = Math.Max(colour.R, Math.Max(colour.G, colour.B));
                    int min = Math.Min(colour.R, Math.Min(colour.G, colour.B));

                    if (max == 0 || (max - min) / (float)max < WeightStoneSaturation)
                    {
                        for (int dy = 0; dy <= 2; dy++)
                        {
                            for (int dx = 0; dx <= 2; dx++)
                                stone[x + dx, y + dy] = true;
                        }
                    }
                }
            }

            UWPicture source = page.Crop(new UWRectInt(0, 0, page.Width, page.Height));

            for (int y = 0; y < WeightStone.Height + 2; y++)
            {
                for (int x = 0; x < WeightStone.Width + 2; x++)
                {
                    int pageX = left - 1 + x;
                    int pageY = top - 1 + y;

                    if (stone[x, y] && pageY + WeightStoneFillRows < page.Height)
                        page.Set(pageX, pageY, source.Get(pageX, pageY + WeightStoneFillRows));
                }
            }
        }

        /// <summary>The page's place in MAIN.BYT (rows from the top).</summary>
        public static readonly UWRectInt PaperdollPage = UWClassicLayout.Paperdoll.Page;

        /// <summary>The widened page: as wide as the backpack window.</summary>
        public const int PaperdollPageWidth = 86;

        /// <summary>How far the left doubling moves what lies on the page.</summary>
        public const int PaperdollShift = 2;

        /// <summary>The MAIN.BYT column a column of the widened page shows.</summary>
        public static int PageColumnToMain(int column)
        {
            int mainColumn;

            if (column < UWMainFrame.PaperdollWidenLeft + 2)
                mainColumn = column;
            else if (column < UWMainFrame.PaperdollWidenLeft + 4)
                mainColumn = column - 2;
            else if (column < UWMainFrame.PaperdollWidenRight + 4)
                mainColumn = column - PaperdollShift;
            else
                mainColumn = column - 4;

            return PaperdollPage.X + Math.Min(Math.Max(mainColumn, 0), PaperdollPage.Width - 1);
        }

        /// <summary>
        /// THE PAPERDOLL PAGE WITHOUT ITS LEATHER (with the slot rings): the
        /// widened page's size, transparent but for the circles of the shoulders, hands and rings -
        /// without the grey stone, the place where the original shows the weight (MAIN.BYT 305/62).
        /// The circles
        /// (UWMainFrame.PageCircles) are their pixels that stand out from the leather around them
        /// (more than 9 of luma from the median of their 7 x 7 neighbourhood,
        /// UWHudTuning.PaperdollMarks) near their line; they are taken from the page BEFORE
        /// the widening and moved by PaperdollShift, so the right ones lose the doubled edge the
        /// widening gives them on the leather page. With carve the circles are carved into the back
        /// (as UWSlotBuilder.BuildRing).
        /// </summary>
        public static UWPicture BuildMarks(UWTextures textures, List<UWColor32>? carve = null)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildPaperdollMarks(textures, carve);
        }

        public static UWPicture ComposeMarks(UWPicture main, List<UWColor32>? carve = null)
        {
            UWPicture page = main.Crop(PaperdollPage);
            UWPicture result = new UWPicture(PaperdollPageWidth, page.Height);
            float[] luma = new float[page.Width * page.Height];
            float[] window = new float[((2 * UWHudTuning.PaperdollMarks.MedianReach) + 1) * ((2 * UWHudTuning.PaperdollMarks.MedianReach) + 1)];

            for (int y = 0; y < page.Height; y++)
            {
                for (int x = 0; x < page.Width; x++)
                    luma[(y * page.Width) + x] = UWPixelRules.Luma(page.Get(x, y));
            }

            for (int y = 0; y < page.Height; y++)
            {
                for (int x = 0; x < page.Width; x++)
                {
                    UWColor32 colour = page.Get(x, y);
                    bool keep = false;

                    for (int circle = 0; !keep && circle < UWMainFrame.PageCircles.GetLength(0); circle++)
                    {
                        float offsetX = x - UWMainFrame.PageCircles[circle, 0];
                        float offsetY = y - UWMainFrame.PageCircles[circle, 1];
                        float radius = UWMainFrame.PageCircles[circle, 2];
                        float distance = (float)Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY));
                        float band = UWMainFrame.PageCircles[circle, 3];

                        // The hollow inside the large circles, as in a freed slot.
                        if (carve != null && radius > UWHudTuning.PaperdollMarks.HollowMinRadius && distance < radius - band)
                        {
                            colour = UWHudTuning.Slot.Hollow;
                            keep = true;
                            continue;
                        }

                        if (distance < radius - band || distance > radius + band)
                            continue;

                        int count = 0;

                        for (int dy = -UWHudTuning.PaperdollMarks.MedianReach; dy <= UWHudTuning.PaperdollMarks.MedianReach; dy++)
                        {
                            for (int dx = -UWHudTuning.PaperdollMarks.MedianReach; dx <= UWHudTuning.PaperdollMarks.MedianReach; dx++)
                            {
                                int sampleX = Math.Min(Math.Max(x + dx, 0), page.Width - 1);
                                int sampleY = Math.Min(Math.Max(y + dy, 0), page.Height - 1);

                                window[count++] = luma[(sampleY * page.Width) + sampleX];
                            }
                        }

                        Array.Sort(window, 0, count);

                        float standOut = luma[(y * page.Width) + x] - window[count / 2];

                        keep = Math.Abs(standOut) > UWHudTuning.PaperdollMarks.StandOut;

                        if (keep && carve != null && carve.Count > 0)
                            colour = standOut < 0f ? carve[0] : carve[carve.Count - 1];
                    }

                    if (keep && x + PaperdollShift < result.Width)
                        result.Set(x + PaperdollShift, y, colour);
                }
            }

            return result;
        }

        /// <summary>Where the body picture lies on MAIN.BYT (UWModernPanel places it).</summary>
        public const int PaperdollBodyX = UWClassicLayout.Paperdoll.BodyLeft;

        public const int PaperdollBodyY = UWClassicLayout.Paperdoll.BodyTop;

        /// <summary>The first body picture of CHRBTNS.GR, the character creation's (bodies in the
        /// order of BODIES.GR).</summary>
        private const int CreationBodyImage = 17;

        /// <summary>
        /// THE WHOLE FIGURE - body and armour - without the page it was painted on.
        /// Freeing the paperdoll's body from the page by its colours does not come out
        /// clean - shirt and trousers are the page's own browns, the shadow is painted by hand.
        /// So THE CHARACTER CREATION'S SAME FIGURES (CHRBTNS.GR 17 to
        /// 26) on colour index 0, without the outline and the shadow, serve as the original's own
        /// silhouette:
        ///   - The body: the pixels inside that silhouette, plus the black pixels of the paperdoll's
        ///     picture touching it (the outline). The two lie apart by two columns and a row for the
        ///     men, four and two for the women (found by brightness, the mean difference 7 to 9
        ///     there against 14 and more one step off - the creation has its own palette).
        ///   - The armour in the classic order (helmet, gloves, legs, chest, boots), drawn as it is -
        ///     the pieces are transparent around them - but for THE HELMET: the women's helmets paint
        ///     the page and its shadow over the long hair they hide. The helmet is freed from the page by itself (UWPageFreer, its own
        ///     transparent pixels taken as black, so they hold the flood like the outline); what stays
        ///     is drawn, what goes takes the figure out there too. (Freeing the other pieces by colour
        ///     would take a leather boot's cuff - leather and page share their browns.)
        /// The pieces are top-down pictures with their places on MAIN.BYT; originX/Y is where the
        /// result lies on MAIN.BYT.
        /// </summary>
        public static UWPicture BuildFigure(UWTextures textures, int body, IList<UWPicture> armour, IList<(int X, int Y)> at,
            out int originX, out int originY)
        {
            UWTexture bodySource = textures.GetTextureByType(UWTexture.TextureTypes.BODIES, body);
            UWPicture bodyPicture = UWPicture.From(bodySource);

            return UWClassicLayouts.LayoutOf(textures).BuildPaperdollFigure(textures, body, bodyPicture, armour, at, out originX, out originY);
        }

        /// <summary>The first game's figure (BuildFigure, through UWClassicLayout): the body freed by the creation
        /// screen's picture, the armour laid on it.</summary>
        public static UWPicture BuildFigureUw1(UWTextures textures, int body, UWPicture bodyPicture, IList<UWPicture> armour,
            IList<(int X, int Y)> at, out int originX, out int originY)
        {
            UWTexture? creation = null;

            try
            {
                creation = textures.GetTextureByType(UWTexture.TextureTypes.CHRBTNS, CreationBodyImage + body);
            }
            catch
            {
                creation = null;
            }

            byte[]? indices = creation != null ? creation.GetMainPaletteIndices() : null;

            return ComposeFigure(UWMainFrame.Picture(textures), bodyPicture, body, indices, creation != null && indices != null ? creation.Width : 0,
                creation != null && indices != null ? creation.Height : 0, armour, at, out originX, out originY);
        }

        /// <summary>The figure from the pictures given: the frame picture, the body (BODIES.GR body),
        /// the creation's silhouette as palette indices (creation, null: none - the body is freed
        /// by its colours then), the armour and its places.</summary>
        public static UWPicture ComposeFigure(UWPicture main, UWPicture bodyPicture, int body, byte[]? creation, int creationWidth,
            int creationHeight, IList<UWPicture> armour, IList<(int X, int Y)> at, out int originX, out int originY)
        {
            UWPicture mainPicture = main;
            UWPicture bodyArt = bodyPicture;
            int left = PaperdollBodyX;
            int top = PaperdollBodyY;
            int right = PaperdollBodyX + bodyArt.Width;
            int bottom = PaperdollBodyY + bodyArt.Height;

            for (int armourIndex = 0; armourIndex < armour.Count; armourIndex++)
            {
                if (armour[armourIndex] == null)
                    continue;

                left = Math.Min(left, at[armourIndex].X);
                top = Math.Min(top, at[armourIndex].Y);
                right = Math.Max(right, at[armourIndex].X + armour[armourIndex].Width);
                bottom = Math.Max(bottom, at[armourIndex].Y + armour[armourIndex].Height);
            }

            UWPicture figure = new UWPicture(right - left, bottom - top);

            // The body inside the creation's silhouette, and its outline.
            UWMask inside = new UWMask(bodyArt.Width, bodyArt.Height);
            byte[]? indices = creation;

            if (indices != null)
            {
                int shiftX = body < 5 ? 2 : 4;
                int shiftY = body < 5 ? 1 : 2;

                for (int y = 0; y < creationHeight; y++)
                {
                    for (int x = 0; x < creationWidth; x++)
                    {
                        int shiftedX = x + shiftX;
                        int shiftedY = y + shiftY;

                        if (indices[(y * creationWidth) + x] != 0 && shiftedX < bodyArt.Width && shiftedY < bodyArt.Height)
                            inside[shiftedX, shiftedY] = true;
                    }
                }

                // The creation's figure is a pixel wider at places (the women's thigh, bodies
                // 5, 7, 8, 9): a pixel at the silhouette's edge that is the page itself is not figure -
                // nor one with no outline before it whose colour the page has within two pixels (the
                // page's sheen moves its colours a little).
                bool PageNear(int x, int y)
                {
                    UWColor32 a = bodyArt.Get(x, y);

                    for (int dy = -2; dy <= 2; dy++)
                    {
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            UWColor32 b = mainPicture.Get(PaperdollBodyX + x + dx, PaperdollBodyY + y + dy);

                            if (UWPixelRules.SameRgb(a, b))
                                return true;
                        }
                    }

                    return false;
                }

                bool OpenSide(int x, int y)
                {
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int neighbourX = x + (dir == 0 ? 1 : dir == 1 ? -1 : 0);
                        int neighbourY = y + (dir == 2 ? 1 : dir == 3 ? -1 : 0);

                        if (!inside.Contains(neighbourX, neighbourY))
                            return true;

                        if (!inside[neighbourX, neighbourY] && !UWPixelRules.IsOutlineBlack(bodyArt.Get(neighbourX, neighbourY)))
                            return true;
                    }

                    return false;
                }

                for (int pass = 0; pass < 2; pass++)
                {
                    List<int> cleared = new List<int>();

                    for (int y = 0; y < bodyArt.Height; y++)
                    {
                        for (int x = 0; x < bodyArt.Width; x++)
                        {
                            int pixel = (y * bodyArt.Width) + x;

                            if (!inside.Bits[pixel])
                                continue;

                            bool edge = x == 0 || y == 0 || x == bodyArt.Width - 1 || y == bodyArt.Height - 1
                                || !inside.Bits[pixel - 1] || !inside.Bits[pixel + 1] || !inside.Bits[pixel - bodyArt.Width]
                                || !inside.Bits[pixel + bodyArt.Width];
                            UWColor32 a = bodyArt.Get(x, y);
                            UWColor32 b = mainPicture.Get(PaperdollBodyX + x, PaperdollBodyY + y);

                            if (edge && (UWPixelRules.SameRgb(a, b) || (OpenSide(x, y) && PageNear(x, y))))
                                cleared.Add(pixel);
                        }
                    }

                    foreach (int pixel in cleared)
                        inside.Bits[pixel] = false;
                }
            }
            else
            {
                // Without the creation's picture: the body freed from the page by its colours.
                UWPicture freed = UWPageFreer.Free(mainPicture, bodyArt, PaperdollBodyX, PaperdollBodyY);

                for (int pixel = 0; pixel < inside.Bits.Length; pixel++)
                    inside.Bits[pixel] = freed.Pixels[pixel].A > 0;
            }

            for (int y = 0; y < bodyArt.Height; y++)
            {
                for (int x = 0; x < bodyArt.Width; x++)
                {
                    UWColor32 colour = bodyArt.Get(x, y);
                    bool keep = inside[x, y] || (UWPixelRules.IsOutlineBlack(colour) && inside.AnyAround(x, y));

                    if (keep)
                        figure.Set(PaperdollBodyX - left + x, PaperdollBodyY - top + y, colour);
                }
            }

            // The armour as it is; only the helmet freed from the page, and its page takes the figure
            // out.
            for (int armourIndex = 0; armourIndex < armour.Count; armourIndex++)
            {
                UWPicture piece = armour[armourIndex];

                if (piece == null)
                    continue;

                int x0 = at[armourIndex].X;
                int y0 = at[armourIndex].Y;

                // Only the helmet paints page and shadow; the other pieces are transparent around
                // them already, and freeing them by colour would take a leather boot's cuff.
                if (armourIndex != 0)
                {
                    figure.Overlay(piece, x0 - left, y0 - top);

                    continue;
                }

                // The piece's own transparent pixels count as outline (black): a helmet's face opening
                // filled with the page let the flood eat the brim around it.
                UWPicture onPage = new UWPicture(piece.Width, piece.Height);

                for (int y = 0; y < piece.Height; y++)
                {
                    for (int x = 0; x < piece.Width; x++)
                        onPage.Set(x, y, piece.Get(x, y).A > 0 ? piece.Get(x, y) : UWPixelOps.Black);
                }

                UWPicture freed = UWPageFreer.Free(mainPicture, onPage, x0, y0, false);

                for (int y = 0; y < piece.Height; y++)
                {
                    for (int x = 0; x < piece.Width; x++)
                    {
                        if (piece.Get(x, y).A == 0)
                            continue;

                        if (freed.Get(x, y).A > 0)
                            figure.Set(x0 - left + x, y0 - top + y, piece.Get(x, y));
                        else
                            figure.Set(x0 - left + x, y0 - top + y, UWPixelOps.Transparent);
                    }
                }
            }

            originX = left;
            originY = top;

            return figure;
        }
    }
}
