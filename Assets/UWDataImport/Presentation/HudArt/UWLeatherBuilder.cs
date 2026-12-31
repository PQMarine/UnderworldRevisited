#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE LEATHER of the bags and the action bar (INV.GR 6) with its cloud inside, its tab, and the
    /// heading strip with the gargoyle's head. Build reads the pictures from the data, Compose works on pictures
    /// given - INV.GR 6 without its transparent right columns (Source) and the gargoyle's head
    /// (GargoyleHead) - so the core runs on synthetic input too. UWHudArt forwards to this builder.
    ///
    /// THE SECOND GAME'S PANEL: its INV.GR 6 is the
    /// open bag's dark marble, 75 x 41, with a thinner frame and no transparent columns. The panel's measures
    /// are a Frame per game (FrameOf); the constants below stay the first game's and stay what the windows lay
    /// their contents out by - on the second game the marble simply runs on under the two pixels the frame is
    /// thinner by.
    /// </summary>
    public static class UWLeatherBuilder
    {
        /// <summary>Where a game's panel picture has its frame and its calm parts.</summary>
        public sealed class Frame
        {
            public int Left;

            public int Right;

            public int Top;

            public int Bottom;

            /// <summary>Fully transparent columns at the picture's right edge, cut off.</summary>
            public int TransparentRight;

            /// <summary>The most even part of the inside: the clouds' shades.</summary>
            public UWRectInt CalmCentre;

            /// <summary>The stretch of the top and bottom edge with the least variation.</summary>
            public int CalmEdgeX0;

            public int CalmEdgeX1;

            /// <summary>The same for the left and right edge.</summary>
            public int CalmEdgeY0;

            public int CalmEdgeY1;
        }

        // ------------------------------------------------- The leather (INV.GR 6)

        /// <summary>The panel's frame: 4 columns on the left, 3 on the right, 3 rows on top, 4 at
        /// the bottom - after the two fully transparent columns at the panel's right edge (83 and 84,
        /// LeatherTransparentRight) are cut off; left in, the windows would show a see-through strip on
        /// the right.</summary>
        public const int LeatherLeft = 4;

        public const int LeatherRight = 3;

        public const int LeatherTransparentRight = 2;

        public const int LeatherTop = 3;

        public const int LeatherBottom = 4;

        public const int LeatherImage = 6;

        /// <summary>The most even part of the leather, 40 x 12, no highlight and no dark patch.</summary>
        private static readonly UWRectInt s_calmCentre = new UWRectInt(28, 23, 40, 12);

        /// <summary>The stretch of the top and bottom edge with the least variation.</summary>
        private const int CalmEdgeX0 = 36;

        private const int CalmEdgeX1 = 50;

        /// <summary>The same for the left and right edge.</summary>
        private const int CalmEdgeY0 = 14;

        private const int CalmEdgeY1 = 26;

        /// <summary>The first game's leather (the constants above).</summary>
        public static readonly Frame Uw1Frame = new Frame
        {
            Left = LeatherLeft, Right = LeatherRight, Top = LeatherTop, Bottom = LeatherBottom, TransparentRight = LeatherTransparentRight,
            CalmCentre = s_calmCentre, CalmEdgeX0 = CalmEdgeX0, CalmEdgeX1 = CalmEdgeX1, CalmEdgeY0 = CalmEdgeY0, CalmEdgeY1 = CalmEdgeY1
        };

        /// <summary>
        /// The second game's marble: one light row on top, a light and a shadow row at the bottom, a light and a
        /// dark column on the left, one light column on the right. The calm centre is a part without the
        /// near-black blotches (as a shade of the clouds they made the panels heavy); the calm edges are where
        /// the frame's lines change least.
        /// </summary>
        public static class Uw2
        {
            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int Left = 2;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int Right = 1;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int Top = 1;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int Bottom = 2;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public static readonly UWRectInt CalmCentre = new UWRectInt(40, 12, 18, 10);

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int CalmEdgeX0 = 43;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int CalmEdgeX1 = 53;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int CalmEdgeY0 = 10;

            [UWClassicLayout.Measured("UW2 INV.GR 6")]
            public const int CalmEdgeY1 = 18;
        }

        public static readonly Frame Uw2Frame = new Frame
        {
            Left = Uw2.Left, Right = Uw2.Right, Top = Uw2.Top, Bottom = Uw2.Bottom, TransparentRight = 0,
            CalmCentre = Uw2.CalmCentre, CalmEdgeX0 = Uw2.CalmEdgeX0, CalmEdgeX1 = Uw2.CalmEdgeX1, CalmEdgeY0 = Uw2.CalmEdgeY0, CalmEdgeY1 = Uw2.CalmEdgeY1
        };

        /// <summary>The measures of the panel picture the data carries.</summary>
        public static Frame FrameOf(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).LeatherFrame;
        }

        // ------------------------------------------------- The leather's pictures

        /// <summary>The leather's source: INV.GR 6 without its transparent right columns (the first game's two).</summary>
        public static UWPicture Source(UWTextures textures)
        {
            UWPicture panel = UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.INV, LeatherImage));

            return panel.Crop(new UWRectInt(0, 0, panel.Width - FrameOf(textures).TransparentRight, panel.Height));
        }

        /// <summary>The gargoyle's head's crop of the game's frame (UWHudMasks.GargoyleHeadOf's place).</summary>
        public static UWPicture GargoyleHead(UWTextures textures)
        {
            return UWMainFrame.Picture(textures).Crop(UWHudMasks.GargoyleHeadOf(textures).Place);
        }

        /// <summary>The leather at any size, its inside the clouds (Clouds); variant picks another
        /// part of the cloud field, so neighbouring panels do not start alike.</summary>
        public static UWPicture Build(UWTextures textures, int width, int height, int variant = 0)
        {
            return Compose(Source(textures), width, height, variant, 0, FrameOf(textures));
        }

        /// <summary>A tab of leather, framed on the top, left and bottom and OPEN on the right. Laid
        /// over a panel's left frame (LeatherLeft columns wider than it shows), its top and bottom
        /// frame lines turn into the panel's frame and its leather runs on into the panel's - the
        /// handle is one piece with the panel (beside the panel it would look cut
        /// off).</summary>
        public static UWPicture BuildTab(UWTextures textures, int width, int height)
        {
            return ComposeTab(Source(textures), width, height, FrameOf(textures));
        }

        public static UWPicture ComposeTab(UWPicture source, int width, int height, Frame? frame = null)
        {
            UWPicture full = Compose(source, width + LeatherRight + LeatherLeft, height, 0, 0, frame);

            return full.Crop(new UWRectInt(0, 0, width, height));
        }

        // ------------------------------------------------- The heading strip

        /// <summary>
        /// THE HEADING STRIP: the modern scheme's heading on a strip
        /// of leather at the top centre, the gargoyle's head of the original's frame at the left in its
        /// own colours (burned into the leather it would look like a graphics fault in so few pixels), its eyes lit by the original's EYES.GR after a hit, the foe's name at
        /// the right. Closed it is only as wide as the heading; while the eyes are lit it opens
        /// as wide as the brand and the foe's name need, the same to both sides (UWModernHeadingStrip.UpdateStrip;
        /// a fixed 150 would leave too much room). The clouds are anchored at the strip's
        /// centre and the brand at the open strip's left edge, so both stand still while it opens.
        /// </summary>
        public const int StripHeight = 24;

        public const int StripClosedWidth = 44;

        /// <summary>The open strip's least half width: the brand at the left with its margin, the
        /// heading's half and a gap.</summary>
        public const int StripMinOpenHalf = 46;

        /// <summary>The brand's distance from the open strip's left edge, and its top.</summary>
        public const int BrandMargin = 6;

        public const int BrandTop = 3;

        public const int BrandWidth = 24;

        /// <summary>The original's eyes (EYES.GR, 20 x 3) on the brand, as both games' frames have them on the head
        /// (IUWClassicLayout.Eyes): two columns in, from row 4.</summary>
        public const int EyesLeftInBrand = 2;

        public const int EyesTopInBrand = 4;

        /// <summary>The brand's left edge in a strip of this width that opens to openHalf.</summary>
        public static int BrandLeft(int width, int openHalf)
        {
            return (width / 2) - openHalf + BrandMargin;
        }

        /// <summary>The brand's left edge in the middle of a strip of this width - where it sits in the
        /// closed strip while the original's compass stands in for the heading's text (the closed strip
        /// would be empty otherwise).</summary>
        public static int BrandCentredLeft(int width)
        {
            return (width / 2) - (BrandWidth / 2);
        }

        /// <summary>The strip; closedWidth is the closed strip's width in the strip's own pixels
        /// (wider when the modern scheme shows the strip narrowed, UWModernHud). PER GAME: the game's panel and frame measures, its gargoyle's head and that head's mask.</summary>
        public static UWPicture BuildHeadingStrip(UWTextures textures, int width, int openHalf, int closedWidth = StripClosedWidth)
        {
            return ComposeHeadingStrip(Source(textures), width > closedWidth ? GargoyleHead(textures) : null, width, openHalf,
                closedWidth, FrameOf(textures), UWHudMasks.GargoyleHeadOf(textures));
        }

        /// <summary>The strip from the leather's source and the gargoyle's head's crop (none: no
        /// brand); the frame and the head's mask the first game's unless given.</summary>
        public static UWPicture ComposeHeadingStrip(UWPicture source, UWPicture? head, int width, int openHalf,
            int closedWidth = StripClosedWidth, Frame? frame = null, UWMaskText? headMask = null)
        {
            UWPicture strip = Compose(source, width, StripHeight, 4, -(width / 2), frame);

            if (width > closedWidth && head != null)
                PasteGargoyle(head, strip, BrandLeft(width, openHalf), BrandTop, headMask);

            return strip;
        }

        /// <summary>The strip with the brand at a left edge of the caller's choosing, also on the
        /// closed strip (the compass variant: centred when closed, moving to the left as it opens).</summary>
        public static UWPicture BuildHeadingStripWithBrandAt(UWTextures textures, int width, int brandLeft)
        {
            return ComposeHeadingStripWithBrandAt(Source(textures), GargoyleHead(textures), width, brandLeft, FrameOf(textures),
                UWHudMasks.GargoyleHeadOf(textures));
        }

        public static UWPicture ComposeHeadingStripWithBrandAt(UWPicture source, UWPicture head, int width, int brandLeft,
            Frame? frame = null, UWMaskText? headMask = null)
        {
            UWPicture strip = Compose(source, width, StripHeight, 4, -(width / 2), frame);

            PasteGargoyle(head, strip, brandLeft, BrandTop, headMask);

            return strip;
        }

        /// <summary>Lays the gargoyle's head onto the strip's inside at the given top left - its own
        /// pixels (UWHudMasks.GargoyleHead). BuildHeadingStrip leaves it off the closed strip: there
        /// its edge would show a sliver of it.</summary>
        private static void PasteGargoyle(UWPicture head, UWPicture strip, int left, int top, UWMaskText? mask = null)
        {
            UWPicture headPicture = head;
            UWMaskText activeMask = mask ?? UWHudMasks.GargoyleHead;
            int insideRight = strip.Width - LeatherRight;
            int insideBottom = strip.Height - LeatherBottom;

            for (int y = 0; y < headPicture.Height; y++)
            {
                for (int x = 0; x < headPicture.Width; x++)
                {
                    UWColor32 colour = headPicture.Get(x, y);
                    int atX = left + x;
                    int atY = top + y;

                    if (colour.A == 0 || UWPixelRules.Luma(colour) > UWHudTuning.Leather.GargoyleMaxLuma || !activeMask.Is(x, y, 'X')
                        || atX < LeatherLeft || atY < LeatherTop || atX >= insideRight || atY >= insideBottom)
                        continue;

                    strip.Set(atX, atY, colour);
                }
            }
        }

        // ------------------------------------------------- The cloud leather

        /// <summary>
        /// THE CLOUD LEATHER: the mirrored tiling of the calm centre would show as a
        /// regular pattern on the larger panels, and the leather's stripes do not tile without seams
        /// either - so the inside is drawn as soft clouds, as the original's leather has them,
        /// from its own colours (CloudColours) with a little grain; the frame stays the original's.
        /// Variant C of three offline renders: five shades, a dark one among them, as the
        /// light text wants a darker ground; the same for every modern background.
        ///
        /// ONE FIXED FIELD, anchored at the inside's top left: every value comes from its coordinates
        /// alone (UWNoise.Hash), so a panel that grows or shrinks shows more or less of the same
        /// clouds - a seed per size would draw it anew at every change and look
        /// odd. The noise (three octaves, UWNoise.Clouds) is the modern backs' too, its range and
        /// grain UWHudTuning.Leather's.
        /// </summary>
        private static UWPicture Clouds(UWPicture source, int width, int height, int variant, int shiftX, Frame frame)
        {
            UWPicture output = new UWPicture(Math.Max(0, width), Math.Max(0, height));
            List<UWColor32> shades = CloudColours(source, frame);

            if (shades.Count == 0)
                return output;

            // Another variant: another part of the same field, far away.
            int offsetX = (variant * 977) + shiftX;
            int offsetY = variant * 613;

            for (int y = 0; y < output.Height; y++)
            {
                for (int x = 0; x < output.Width; x++)
                {
                    int noiseX = x + offsetX;
                    int noiseY = y + offsetY;
                    float value = UWNoise.Clouds(noiseX, noiseY, 0);

                    value += (UWNoise.Hash(noiseX, noiseY, UWNoise.GrainLayer) - 0.5f) * UWHudTuning.Leather.CloudGrain;
                    value = UWMath.Clamp((value - UWHudTuning.Leather.CloudLow) / (UWHudTuning.Leather.CloudHigh - UWHudTuning.Leather.CloudLow),
                        0f, 0.999f);

                    output.Set(x, y, shades[(int)(value * shades.Count)]);
                }
            }

            return output;
        }

        /// <summary>The shades, darkest first: the calm centre's colours, and below them the most
        /// frequent darker colour of the leather's inside (not the near-black of the scratches). The
        /// modern backs' leather ramp too (UWBackdropArt).</summary>
        public static List<UWColor32> CloudColours(UWPicture source, Frame? frame = null)
        {
            Frame activeFrame = frame ?? Uw1Frame;
            List<UWColor32> shades = new List<UWColor32>();
            UWPicture calm = source.Crop(activeFrame.CalmCentre);

            foreach (UWColor32 colour in calm.Pixels)
            {
                if (!shades.Exists(other => UWPixelRules.Same(other, colour)))
                    shades.Add(colour);
            }

            shades.Sort((a, b) => UWPixelRules.Luma(a).CompareTo(UWPixelRules.Luma(b)));

            if (shades.Count == 0)
                return shades;

            float darkest = UWPixelRules.Luma(shades[0]);
            Dictionary<int, int> counts = new Dictionary<int, int>();
            UWColor32 dark = shades[0];
            int best = 0;

            for (int y = activeFrame.Top; y < source.Height - activeFrame.Bottom; y++)
            {
                for (int x = activeFrame.Left; x < source.Width - activeFrame.Right; x++)
                {
                    UWColor32 colour = source.Get(x, y);
                    float luma = UWPixelRules.Luma(colour);

                    if (colour.A == 0 || luma >= darkest || luma < darkest * UWHudTuning.Leather.DarkShadeShare)
                        continue;

                    int key = (colour.R << 16) | (colour.G << 8) | colour.B;

                    counts.TryGetValue(key, out int count);
                    counts[key] = ++count;

                    if (count > best)
                    {
                        best = count;
                        dark = colour;
                    }
                }
            }

            if (best > 0)
                shades.Insert(0, dark);

            return shades;
        }

        /// <summary>The leather at any size from its source (Source); shiftX moves the clouds (the
        /// heading strip anchors them at its centre). frame says where the source has its frame (the first
        /// game's when left out).</summary>
        public static UWPicture Compose(UWPicture source, int width, int height, int variant, int shiftX = 0, Frame? frame = null)
        {
            Frame activeFrame = frame ?? Uw1Frame;
            UWPicture sourcePicture = source;
            int sourceWidth = sourcePicture.Width;
            int sourceHeight = sourcePicture.Height;
            int left = activeFrame.Left;
            int right = activeFrame.Right;
            int top = activeFrame.Top;
            int bottom = activeFrame.Bottom;

            // The least size is the windows' (the constants), whatever the frame's own thickness.
            width = Math.Max(width, LeatherLeft + LeatherRight + 1);
            height = Math.Max(height, LeatherTop + LeatherBottom + 1);

            int innerWidth = width - left - right;
            int innerHeight = height - top - bottom;

            UWPicture output = new UWPicture(width, height);

            // The clouds stay anchored where the windows' inside begins, so a thinner frame shows the same field.
            output.Paste(Clouds(sourcePicture, innerWidth, innerHeight, variant, shiftX - (LeatherLeft - left), activeFrame), left, top);

            UWRectInt topStrip = new UWRectInt(activeFrame.CalmEdgeX0, 0, activeFrame.CalmEdgeX1 - activeFrame.CalmEdgeX0, top);
            UWRectInt bottomStrip = new UWRectInt(activeFrame.CalmEdgeX0, sourceHeight - bottom, activeFrame.CalmEdgeX1 - activeFrame.CalmEdgeX0, bottom);
            UWRectInt leftStrip = new UWRectInt(0, activeFrame.CalmEdgeY0, left, activeFrame.CalmEdgeY1 - activeFrame.CalmEdgeY0);
            UWRectInt rightStrip = new UWRectInt(sourceWidth - right, activeFrame.CalmEdgeY0, right, activeFrame.CalmEdgeY1 - activeFrame.CalmEdgeY0);

            output.Paste(UWPixelOps.MirrorTile(sourcePicture.Crop(topStrip), innerWidth, top, true, false), left, 0);
            output.Paste(UWPixelOps.MirrorTile(sourcePicture.Crop(bottomStrip), innerWidth, bottom, true, false), left, height - bottom);
            output.Paste(UWPixelOps.MirrorTile(sourcePicture.Crop(leftStrip), left, innerHeight, false, true), 0, top);
            output.Paste(UWPixelOps.MirrorTile(sourcePicture.Crop(rightStrip), right, innerHeight, false, true), width - right, top);

            output.Paste(sourcePicture.Crop(new UWRectInt(0, 0, left, top)), 0, 0);
            output.Paste(sourcePicture.Crop(new UWRectInt(sourceWidth - right, 0, right, top)), width - right, 0);
            output.Paste(sourcePicture.Crop(new UWRectInt(0, sourceHeight - bottom, left, bottom)), 0, height - bottom);
            output.Paste(sourcePicture.Crop(new UWRectInt(sourceWidth - right, sourceHeight - bottom, right, bottom)),
                width - right, height - bottom);

            return output;
        }
    }
}
