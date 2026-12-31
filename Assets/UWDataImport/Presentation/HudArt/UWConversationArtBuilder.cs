#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE ORIGINAL'S CONVERSATION PIECES freed (CONV.BYT) and their outline, the answers'
    /// parchment with the message scroll's knob rollers (MAIN.BYT). The Build methods read the pictures, the
    /// Compose methods work on CONV.BYT and MAIN.BYT given. UWHudArt forwards to this builder.
    /// </summary>
    public static class UWConversationArtBuilder
    {
        // ------------------------------------------------- The original's conversation (CONV.BYT)

        /// <summary>The conversation's top in CONV.BYT: the two name plates, the portraits' frames
        /// and the two trade areas between them (x 43 to 232, rows 0 to 46).</summary>
        public static readonly UWRectInt ConversationHeader = UWClassicLayout.Conversation.Header;

        /// <summary>The parchment under it, its rolled rims included, and the ends of its two wooden
        /// rollers over the view's bars (x 42 to 233, rows 47 to 135; the bars and the vines on them
        /// go).</summary>
        public static readonly UWRectInt ConversationParchment = UWClassicLayout.Conversation.Parchment;

        /// <summary>The side columns of that crop where the bars lie (10 at either side), and the
        /// rows the rollers' ends take there: the upper roller 47 to 56 with the chain it hangs on
        /// (rows 47 to 54, from the conversation's top down over the roller), the lower 127 to 133.</summary>
        private const int ParchmentSide = 10;

        private static readonly (int Top, int Bottom)[] s_rollerRows = { (47 - 47, 56 - 47), (127 - 47, 133 - 47) };

        private const int ChainBottom = 54 - 47;

        private const int UpperWoodTop = 50 - 47;

        /// <summary>The parchment's plain colour (#8C6854) and where CONV.BYT's sample text lies on
        /// it (x 56 to 218, rows 52 to 130).</summary>
        private static readonly UWColor32 s_parchmentColour = new UWColor32(140, 104, 84, 255);

        private static readonly UWRectInt s_parchmentText = new UWRectInt(56, 52, 163, 79);

        /// <summary>The rows of the parchment's rolled rims (with the rollers' ends) kept at the top and the bottom when it is
        /// made lower or taller (BuildConversationParchment).</summary>
        private const int ParchmentRim = 14;

        /// <summary>The name plates' text rows and colours: CONV.BYT's sample names (#8C8CA8) on the
        /// plates' brown (#48280C).</summary>
        private static readonly UWColor32 s_namePlateColour = new UWColor32(72, 40, 12, 255);

        /// <summary>The two portraits' places (34 x 34), filled with black under the real ones.</summary>
        private static readonly UWRectInt[] s_portraitPlaces =
        {
            new UWRectInt(UWClassicLayout.Conversation.NpcPortraitLeft, UWClassicLayout.Conversation.PortraitTop,
                UWClassicLayout.Conversation.PortraitSize, UWClassicLayout.Conversation.PortraitSize),
            new UWRectInt(UWClassicLayout.Conversation.PlayerPortraitLeft, UWClassicLayout.Conversation.PortraitTop,
                UWClassicLayout.Conversation.PortraitSize, UWClassicLayout.Conversation.PortraitSize)
        };

        /// <summary>
        /// THE ORIGINAL'S CONVERSATION TOP (Classic+): CONV.BYT's top block - the file is a sample conversation, so its names ("Derek",
        /// "Tyrone Pop") go (the plates' text colour turned into the plates' brown) and its two
        /// portraits too (black under the real ones); the black reached from the block's edge
        /// becomes transparent. The names, portraits and traded things are drawn on it
        /// (UWModernConversation, original look).
        /// </summary>
        public static UWPicture BuildHeader(UWTextures textures)
        {
            return ComposeHeader(UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0)));
        }

        public static UWPicture ComposeHeader(UWPicture conv)
        {
            UWPicture header = conv.Crop(ConversationHeader);

            for (int y = 1; y <= 7; y++)
            {
                for (int x = 0; x < header.Width; x++)
                {
                    UWColor32 colour = header.Get(x, y);

                    if (colour.A > 0 && colour.R == 140 && colour.G == 140 && colour.B == 168)
                        header.Set(x, y, s_namePlateColour);
                }
            }

            foreach (UWRectInt place in s_portraitPlaces)
                UWPixelOps.Fill(header, new UWRectInt(place.X - ConversationHeader.X, place.Y - ConversationHeader.Y, place.Width, place.Height),
                    UWPixelOps.Black);

            ClearEdgeBlack(header);

            return header;
        }

        /// <summary>
        /// THE ORIGINAL'S CONVERSATION PARCHMENT (Classic+): only the scroll is freed - the vines beside it belong to the view's bars, as the dragons do. CONV.BYT's
        /// parchment with its rolled rims, its sample text painted over in the plain colour, the
        /// black of the frame around it transparent. rows other than the original's 89: the rims'
        /// 14 rows kept at both ends and the plain middle repeated (the answers' parchment is a
        /// lower one, with always the same size for the area of the player's lines).
        /// </summary>
        public static UWPicture BuildParchment(UWTextures textures, int rows, bool knobRollers = false)
        {
            return ComposeParchment(UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0)),
                knobRollers ? UWMainFrame.Picture(textures) : null, rows, knobRollers);
        }

        /// <summary>The parchment from CONV.BYT (not changed) and, with knobRollers, MAIN.BYT (the
        /// message scroll's rollers).</summary>
        public static UWPicture ComposeParchment(UWPicture conv, UWPicture? main, int rows, bool knobRollers = false)
        {
            UWPicture convCopy = UWPixelOps.Copy(conv);

            UWPixelOps.Fill(convCopy, s_parchmentText, s_parchmentColour);

            UWPicture full = convCopy.Crop(ConversationParchment);
            UWPicture source = UWPixelOps.Copy(full);

            // The frame's grey stone at the top right corner (the parchment has no neutral grey), and
            // the side columns with the bars, the brackets and the vines.
            for (int y = 0; y < full.Height; y++)
            {
                for (int x = 0; x < full.Width; x++)
                {
                    UWColor32 colour = full.Get(x, y);
                    bool side = x < ParchmentSide || x >= full.Width - ParchmentSide;
                    bool grey = colour.A > 0 && colour.R == colour.G && colour.G == colour.B && colour.R > 20;

                    if (side || grey)
                        full.Set(x, y, UWPixelOps.Transparent);
                }
            }

            ClearEdgeBlack(full);

            // THE ROLLERS' ENDS: the wooden rollers are taken along, outlined in black, and the upper ones hang on a chain.
            // In the side columns: their wood
            // (UWPixelRules.IsWood), the upper ones' chain (IsChain) and the black touching either; the
            // bars and the vines left out.
            foreach ((int top, int bottom) in s_rollerRows)
            {
                for (int y = top; y <= bottom; y++)
                {
                    for (int x = 0; x < full.Width; x++)
                    {
                        if (x >= ParchmentSide && x < full.Width - ParchmentSide)
                            continue;

                        UWColor32 colour = source.Get(x, y);
                        bool chainRow = top == 0 && y <= ChainBottom;
                        // The upper roller's wood from row 50: above it the bar's copper edge.
                        bool woodRow = top != 0 || y >= UpperWoodTop;
                        bool keep = (woodRow && UWPixelRules.IsWood(colour)) || (chainRow && UWPixelRules.IsChain(colour));

                        if (!keep && UWPixelRules.IsEdgeBlack(colour))
                        {
                            for (int step = 0; step < 4 && !keep; step++)
                            {
                                int neighbourX = x + (step == 0 ? 1 : step == 1 ? -1 : 0);
                                int neighbourY = y + (step == 2 ? 1 : step == 3 ? -1 : 0);

                                keep = neighbourX >= 0 && neighbourY >= top && neighbourX < full.Width && neighbourY <= bottom
                                    && (((top != 0 || neighbourY >= UpperWoodTop) && UWPixelRules.IsWood(source.Get(neighbourX, neighbourY)))
                                        || (top == 0 && neighbourY <= ChainBottom && UWPixelRules.IsChain(source.Get(neighbourX, neighbourY))));
                            }
                        }

                        if (keep)
                            full.Set(x, y, UWPixelOps.Opaque(colour));
                    }
                }
            }

            // A black outline round the rollers' ends and the chains (in the original the chain runs out into the black
            // around it; the answers' parchment's chain
            // hangs right under the history's lower roller): every empty side pixel touching one of
            // them, also diagonally, within the rollers' rows.
            UWPicture ends = UWPixelOps.Copy(full);

            bool Side(int x)
            {
                return x < ParchmentSide || x >= ends.Width - ParchmentSide;
            }

            // Only round their coloured pixels: where the original's black edge already is, nothing
            // more.
            bool End(int x, int y)
            {
                return x >= 0 && y >= 0 && x < ends.Width && y < ends.Height && Side(x)
                    && UWPixelRules.IsColoured(ends.Get(x, y));
            }

            // Within the rollers' rows only: under the lower ones a row too many.
            bool EmptySide(int x, int y)
            {
                return ((y >= s_rollerRows[0].Top && y <= s_rollerRows[0].Bottom) || (y >= s_rollerRows[1].Top && y <= s_rollerRows[1].Bottom))
                    && Side(x) && ends.Get(x, y).A == 0;
            }

            UWPixelOps.Outline(full, EmptySide, End, UWPixelOps.Black);

            int clampedRows = Math.Max(2 * ParchmentRim + 1, rows);

            if (clampedRows == full.Height && !knobRollers)
                return full;

            UWPicture result = new UWPicture(full.Width, clampedRows);
            int middle = full.Height / 2;

            for (int y = 0; y < clampedRows; y++)
            {
                int from = y < ParchmentRim ? y
                    : y >= clampedRows - ParchmentRim ? full.Height - (clampedRows - y)
                    : middle;

                for (int x = 0; x < full.Width; x++)
                    result.Set(x, y, full.Get(x, from));
            }

            if (knobRollers && main != null)
            {
                // Above: the parchment's chain and roller give way to the message scroll's upper
                // roller with its own chain (it has a chain too, it only looks a little
                // different), from the picture's top.
                LayKnobRollers(main, result, 0, 0, ParchmentRim - 1, UWMainFrame.KnobUpperTop, UWMainFrame.KnobUpperRows);
                LayKnobRollers(main, result,
                    clampedRows - (full.Height - s_rollerRows[1].Top) - (UWMainFrame.KnobRollerOutlineTop - UWMainFrame.KnobRollerTop),
                    clampedRows - (full.Height - s_rollerRows[1].Top) - 1, clampedRows - 1, UWMainFrame.KnobRollerTop, UWMainFrame.KnobRollerRows);
            }

            return result;
        }

        /// <summary>
        /// THE ANSWERS' PARCHMENT WITH THE MESSAGE SCROLL'S KNOB ROLLERS (in the original the answers stand in that scroll;
        /// the history's parchment above keeps its own): the side columns' rows clearFrom to
        /// clearTo cleared (the parchment's roller, above also its chain) and the message scroll's
        /// rows sourceTop on (sourceRows of them) laid there from row at, knob to rod in the 10
        /// side columns: below its lower rollers, above its upper ones with their chains.
        /// </summary>
        private static void LayKnobRollers(UWPicture main, UWPicture parchment, int at, int clearFrom, int clearTo,
            int sourceTop, int sourceRows)
        {
            UWPicture mainPicture = main;
            int width = parchment.Width;

            for (int y = Math.Max(0, clearFrom); y <= clearTo && y < parchment.Height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (x < ParchmentSide || x >= width - ParchmentSide)
                        parchment.Set(x, y, UWPixelOps.Transparent);
                }
            }

            for (int row = 0; row < sourceRows; row++)
            {
                int y = at + row;

                if (y < 0 || y >= parchment.Height)
                    continue;

                for (int column = 0; column < ParchmentSide; column++)
                {
                    UWColor32 left = mainPicture.Get(UWMainFrame.KnobRollerLeftX + column, sourceTop + row);
                    UWColor32 right = mainPicture.Get(UWMainFrame.KnobRollerRightX + column, sourceTop + row);

                    if (left.A > 0)
                        parchment.Set(column, y, UWPixelOps.Opaque(left));

                    if (right.A > 0)
                        parchment.Set(width - ParchmentSide + column, y, UWPixelOps.Opaque(right));
                }
            }
        }

        /// <summary>
        /// A picture a pixel larger each way, and with outline a black outline in that room and in
        /// its gaps: every empty pixel touching a coloured one, also diagonally - not round black,
        /// where the original's edge already is (the conversation's pieces in the original's look,
        /// the outline being an option); without it the
        /// black edge the pieces bring goes as well.
        /// </summary>
        public static UWPicture PadAndOutline(UWPicture picture, bool outline)
        {
            UWPicture result = UWPixelOps.Pad(picture, 1, 1, 1, 1);
            UWPicture shape = UWPixelOps.Copy(result);

            bool Inside(int x, int y)
            {
                return x >= 0 && y >= 0 && x < shape.Width && y < shape.Height;
            }

            // Without the outline no black edge at all (the rollers' too): every black pixel touching the
            // empty outside, also diagonally, goes - once.
            if (!outline)
            {
                UWPixelOps.Outline(result,
                    (x, y) => shape.Get(x, y).A != 0 && UWPixelRules.IsEdgeBlack(shape.Get(x, y)),
                    (x, y) => !Inside(x, y) || shape.Get(x, y).A == 0,
                    UWPixelOps.Transparent);

                return result;
            }

            UWPixelOps.Outline(result,
                (x, y) => shape.Get(x, y).A == 0,
                (x, y) => Inside(x, y) && UWPixelRules.IsColoured(shape.Get(x, y)),
                UWPixelOps.Black);

            return result;
        }

        // ------------------------------------------------- The second game's conversation screen (BYT.ARK screen 2)

        /// <summary>
        /// THE SECOND GAME'S CONVERSATION TOP: BYT.ARK screen 2's top
        /// (UWClassicLayoutUw2.Conversation.Header) - the two portrait boxes, the trade grids of 2 x 3 and the name bars,
        /// all opaque, its black too: a closed rectangle (the black column between the grids, reached
        /// from the edge, would go clear and show what lies under it). The names, portraits and traded things are drawn on it.
        /// </summary>
        public static UWPicture BuildHeaderUw2(UWTextures textures)
        {
            return ComposeHeaderUw2(UWPicture.FromOpaque(textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0)));
        }

        public static UWPicture ComposeHeaderUw2(UWPicture screen)
        {
            return screen.Crop(UWClassicLayoutUw2.Conversation.Header);
        }

        /// <summary>
        /// THE SECOND GAME'S CONVERSATION PARCHMENT (UW2 plan stage U7 step 3a): screen 2's parchment with its rolling
        /// edges (UWClassicLayoutUw2.Conversation.Parchment), the black round it transparent; rows other than its 85:
        /// the rims' ParchmentRim rows kept at both ends and the plain middle repeated, as the first game's.
        /// </summary>
        public static UWPicture BuildParchmentUw2(UWTextures textures, int rows)
        {
            return ComposeParchmentUw2(UWPicture.FromOpaque(textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0)), rows);
        }

        public static UWPicture ComposeParchmentUw2(UWPicture screen, int rows)
        {
            UWPicture full = screen.Crop(UWClassicLayoutUw2.Conversation.Parchment);

            // A pixel of the pillars' dark edge stands over each top corner: cleared.
            ClearPillarEdge(full);
            ClearEdgeBlack(full);

            return Rows(full, rows, UWClassicLayoutUw2.Conversation.ParchmentRim);
        }

        /// <summary>
        /// THE SECOND GAME'S ANSWERS' SCROLL (UW2 plan stage U7 step 3a): screen 2's bottom scroll from rod to rod
        /// (UWClassicLayoutUw2.Conversation.AnswersScroll), the knobs at both ends, width columns wide - plain columns
        /// taken out from AnswersNarrowFrom on, or the plain column there repeated -, the black round the knobs and the
        /// pillars' dark edge beside them transparent.
        /// </summary>
        public static UWPicture BuildAnswersUw2(UWTextures textures, int width, int rows = -1)
        {
            return ComposeAnswersUw2(UWPicture.FromOpaque(textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0)), width, rows);
        }

        /// <summary>The answers' scroll width wide and rows high (its own 33 for -1; taller with its plain middle
        /// repeated, the rods and knobs kept - the modern original look makes it as high as the first game's answers'
        /// parchment, UWConversationLook.AnswersRowsFixed).</summary>
        public static UWPicture ComposeAnswersUw2(UWPicture screen, int width, int rows = -1)
        {
            UWPicture full = Rows(screen.Crop(UWClassicLayoutUw2.Conversation.AnswersScroll),
                rows > 0 ? rows : UWClassicLayoutUw2.Conversation.AnswersScroll.Height, UWClassicLayoutUw2.Conversation.AnswersRim);
            int from = UWClassicLayoutUw2.Conversation.AnswersNarrowFrom;
            int clampedWidth = Math.Max(2 * from, width);
            int cut = full.Width - clampedWidth;
            UWPicture result = new UWPicture(clampedWidth, full.Height);

            for (int y = 0; y < full.Height; y++)
            {
                for (int x = 0; x < clampedWidth; x++)
                {
                    int source = x < from ? x : cut >= 0 ? x + cut : x < from - cut ? from : x + cut;

                    result.Set(x, y, full.Get(source, y));
                }
            }

            // The pillars' dark edge beside the knobs: cleared.
            ClearPillarEdge(result);
            ClearEdgeBlack(result);

            return result;
        }

        /// <summary>
        /// THE PILLARS' DARK EDGE (colour 163, bluish, dithered) where screen 2's pieces meet the stone columns - beside the
        /// answers' knobs, over the parchment's top corners - is the frame's, not the piece's: cleared, as the main scroll's
        /// bluish stone (UWScrollPaperBuilder.ComposeUw2). The pieces' own colours are brown or grey (R not below B); their
        /// black goes by the edge flood afterwards.
        /// </summary>
        private static void ClearPillarEdge(UWPicture picture)
        {
            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    UWColor32 colour = picture.Get(x, y);

                    if (colour.B > colour.R && colour.R + colour.G + colour.B > 8)
                        picture.Set(x, y, UWPixelOps.Transparent);
                }
            }
        }

        /// <summary>A picture rows high: rim rows kept at the top and the bottom, its middle row repeated or left
        /// out between them.</summary>
        private static UWPicture Rows(UWPicture full, int rows, int rim)
        {
            int clampedRows = Math.Max(2 * rim + 1, rows);

            if (clampedRows == full.Height)
                return full;

            UWPicture result = new UWPicture(full.Width, clampedRows);
            int middle = full.Height / 2;

            for (int y = 0; y < clampedRows; y++)
            {
                int from = y < rim ? y : y >= clampedRows - rim ? full.Height - (clampedRows - y) : middle;

                for (int x = 0; x < full.Width; x++)
                    result.Set(x, y, full.Get(x, from));
            }

            return result;
        }

        /// <summary>The black (or transparent) reached from a picture's edge through black becomes
        /// transparent; black inside, an outline or a gap between parts, stays.</summary>
        private static void ClearEdgeBlack(UWPicture picture)
        {
            UWMask edge = UWMask.FloodFromBorder(picture, colour => colour.A == 0 || UWPixelRules.IsEdgeBlack(colour));

            UWPixelOps.Clear(picture, edge);

            // Opaque elsewhere: the picture's black (palette index 0) comes transparent.
            UWPixelOps.MakeOpaque(picture, edge);
        }
    }
}
