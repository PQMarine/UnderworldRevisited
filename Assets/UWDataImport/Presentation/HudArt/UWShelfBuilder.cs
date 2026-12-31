#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE FLASKS' SHELF with the gem's pedestal, and the keep masks of the flasks and the gem
    /// (MAIN.BYT, FLASKS.GR, POWER.GR). UWHudArt forwards to this builder. The Build methods read
    /// the pictures, the Compose methods work on the pictures given.
    /// </summary>
    public static class UWShelfBuilder
    {
        // ------------------------------------------------- The shelf (MAIN.BYT)

        /// <summary>The flask the left part holds, from its left edge.</summary>
        private const int HealthFlaskX = UWClassicLayout.Flasks.HealthLeft - UWMainFrame.ShelfLeftX0;

        /// <summary>Where MAIN.BYT draws the power gem.</summary>
        private const int GemX = UWClassicLayout.PowerGem.Left;

        private const int GemY = UWClassicLayout.PowerGem.Top;

        /// <summary>Where the shelf picture puts the flasks and the gem, top-left corners in its
        /// own pixels, rows counted from the top.</summary>
        public struct ShelfLayout
        {
            public int HealthFlaskX;

            public int HealthFlaskY;

            public int ManaFlaskX;

            public int ManaFlaskY;

            public int GemX;

            public int GemY;

            public int Width;

            public int Height;
        }

        /// <summary>
        /// The stone shelf, without the flasks and the gem themselves (they change; they are laid
        /// on top, keyed with FlaskMask and GemMask) but with the gem's pedestal: the shelf of
        /// MAIN.BYT split between the flasks and widened there with the 12 columns between them,
        /// the chain ring cut off; the black backdrop, the frame's wood at the left end and the
        /// loose dither dots of the back edge keyed out.
        /// </summary>
        /// <param name="gemApart">THE GEM APART (Classic+; in the original the power gem stands alone):
        /// the shelf as the original has it - the two flasks with the chain
        /// ring between them, no gem and no pedestal (GemX/GemY -1); the gem stands on its own
        /// (UWFrameCutBuilder.BuildGemStand).</param>
        public static UWPicture Build(UWTextures textures, out ShelfLayout layout, bool gemApart = false)
        {
            return Compose(UWMainFrame.Picture(textures), out layout, gemApart);
        }

        public static UWPicture Compose(UWPicture main, out ShelfLayout layout, bool gemApart = false)
        {
            UWPicture mainPicture = main;
            int rows = UWMainFrame.ShelfBottom - UWMainFrame.ShelfTop;

            UWPicture left = mainPicture.Crop(new UWRectInt(UWMainFrame.ShelfLeftX0, UWMainFrame.ShelfTop,
                UWMainFrame.ShelfLeftX1 - UWMainFrame.ShelfLeftX0, rows));
            UWPicture right = mainPicture.Crop(new UWRectInt(UWMainFrame.ShelfRightX0, UWMainFrame.ShelfTop,
                UWMainFrame.ShelfRightX1 - UWMainFrame.ShelfRightX0, rows));
            UWPicture middleSource = mainPicture.Crop(new UWRectInt(UWMainFrame.ShelfLeftX1, UWMainFrame.ShelfTop,
                UWMainFrame.ShelfRightX0 - UWMainFrame.ShelfLeftX1, rows));

            if (!gemApart)
                UWPixelOps.Fill(middleSource, new UWRectInt(0, 0, middleSource.Width, UWMainFrame.ChainRows), UWPixelOps.Transparent);

            int middleWidth = gemApart ? middleSource.Width : UWMainFrame.GemWidth + (2 * UWHudTuning.Shelf.GemMargin);
            UWPicture middle = gemApart ? middleSource : UWPixelOps.MirrorTile(middleSource, middleWidth, rows, true, false);

            UWPicture shelf = new UWPicture(left.Width + middleWidth + right.Width, rows);
            shelf.Paste(left, 0, 0);
            shelf.Paste(middle, left.Width, 0);
            shelf.Paste(right, left.Width + middleWidth, 0);

            UWPixelOps.Clear(shelf, UWMask.FloodFromBorder(shelf, UWPixelRules.IsBackdrop));

            for (int y = 0; y < shelf.Height; y++)
            {
                for (int x = 0; x < shelf.Width; x++)
                {
                    UWColor32 colour = shelf.Get(x, y);

                    if (colour.A == 0)
                        continue;

                    bool wood = colour.R > colour.G + UWHudTuning.Shelf.WoodRedOverGreen;
                    bool ditherDot = y < UWMainFrame.ShelfDitherRows && UWPixelRules.Sum(colour) < UWHudTuning.Shelf.DitherDotSum;

                    if (wood || ditherDot)
                        shelf.Set(x, y, UWPixelOps.Transparent);
                }
            }

            int gemX = gemApart ? -1 : left.Width + UWHudTuning.Shelf.GemMargin;
            int gemY = gemApart ? -1 : UWHudTuning.Shelf.GemBottom - UWMainFrame.PedestalRows - UWMainFrame.GemHeight;

            if (!gemApart)
                shelf.Overlay(mainPicture.Crop(new UWRectInt(GemX, GemY + UWMainFrame.GemHeight, UWMainFrame.GemWidth, UWMainFrame.PedestalRows)),
                    gemX, gemY + UWMainFrame.GemHeight);

            layout = new ShelfLayout
            {
                HealthFlaskX = HealthFlaskX,
                HealthFlaskY = 0,
                ManaFlaskX = left.Width + middleWidth,
                ManaFlaskY = 0,
                GemX = gemX,
                GemY = gemY,
                Width = shelf.Width,
                Height = shelf.Height
            };

            return shelf;
        }

        /// <summary>
        /// Which pixels of a flask picture to keep: not the backdrop reached from its border.
        /// Taken from the empty and the full flask together - the fill and the bubbles only ever
        /// paint inside the glass, so every flask picture shares this outline. Rows top down.
        /// </summary>
        public static bool[]? BuildFlaskMask(UWFlasks flasks)
        {
            return KeepMask(new[]
            {
                flasks.GetFlask(UWFlasks.FlaskTypeEnum.Red, 0f),
                flasks.GetFlask(UWFlasks.FlaskTypeEnum.Red, 1f)
            });
        }

        /// <summary>
        /// THE FLASK STANDING FREE (Classic+, the flasks freed one by one):
        /// BuildFlaskMask, and from UWHudTuning.Shelf.FlaskStoneTop down also the shelf's stone gone
        /// that the flask pictures carry beside and under the gold foot - a flood from the kept
        /// area's edge through pixels that are grey (channels within 16) in every flask picture (red,
        /// blue, green; empty, half, full), so the glass, its fill and the gold foot stay. Rows top
        /// down.
        /// </summary>
        public static bool[]? BuildFreeFlaskMask(UWFlasks flasks)
        {
            List<UWPicture> pictures = new List<UWPicture>();

            foreach (UWFlasks.FlaskTypeEnum type in new[] { UWFlasks.FlaskTypeEnum.Red, UWFlasks.FlaskTypeEnum.Blue, UWFlasks.FlaskTypeEnum.Green })
            {
                foreach (float fill in new[] { 0f, 0.5f, 1f })
                {
                    UWTexture texture = flasks.GetFlask(type, fill);

                    pictures.Add(UWPicture.From(texture));
                }
            }

            return ComposeFreeFlaskMask(BuildFlaskMask(flasks), pictures);
        }

        /// <summary>The free flask's mask from the flask's keep mask (BuildFlaskMask) and the flask
        /// pictures; changes and returns keep.</summary>
        public static bool[]? ComposeFreeFlaskMask(bool[]? keep, IList<UWPicture> pictures)
        {
            bool[]? keepMask = keep;
            IList<UWPicture> flaskPictures = pictures;

            if (keepMask == null || flaskPictures.Count == 0)
                return keepMask;

            int width = flaskPictures[0].Width;
            int height = flaskPictures[0].Height;
            UWMask stone = new UWMask(width, height);

            for (int y = UWHudTuning.Shelf.FlaskStoneTop; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool grey = true;

                    foreach (UWPicture picture in flaskPictures)
                    {
                        UWColor32 colour = picture.Get(x, y);
                        int max = Math.Max(colour.R, Math.Max(colour.G, colour.B));
                        int min = Math.Min(colour.R, Math.Min(colour.G, colour.B));

                        grey &= colour.A > 0 && max - min <= UWHudTuning.Shelf.FlaskGreySpread;
                    }

                    stone[x, y] = grey;
                }
            }

            // The flood starts at the kept stone on the kept area's edge (left, right, below) and runs
            // through kept stone from UWHudTuning.Shelf.FlaskStoneTop down.
            List<int> seeds = new List<int>();

            for (int y = UWHudTuning.Shelf.FlaskStoneTop; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;

                    if (!keepMask[at] || !stone[x, y])
                        continue;

                    if (x == 0 || x == width - 1 || y == height - 1 || !keepMask[at - 1] || !keepMask[at + 1] || !keepMask[at + width])
                        seeds.Add(at);
                }
            }

            UWMask gone = UWMask.Flood(width, height, seeds,
                (x, y) => y >= UWHudTuning.Shelf.FlaskStoneTop && keepMask[(y * width) + x] && stone[x, y]);

            for (int at = 0; at < keepMask.Length; at++)
                keepMask[at] &= !gone.Bits[at];

            return keepMask;
        }

        /// <summary>The same for the power gem, over all its fourteen pictures: a pixel goes only
        /// where every one of them shows backdrop.</summary>
        public static bool[]? BuildGemMask(UWPowerGem gem)
        {
            List<UWTexture> all = new List<UWTexture> { gem.Inactive, gem.Unpowered };

            all.AddRange(gem.Powering);
            all.AddRange(gem.FullyPowered);

            return KeepMask(all);
        }

        private static bool[]? KeepMask(IEnumerable<UWTexture> textures)
        {
            List<UWPicture> pictures = new List<UWPicture>();

            foreach (UWTexture texture in textures)
            {
                if (texture != null)
                    pictures.Add(UWPicture.From(texture));
            }

            return ComposeKeepMask(pictures);
        }

        /// <summary>The pixels to keep over all the pictures: not the backdrop reached from the border
        /// in at least one of them; null for none.</summary>
        public static bool[]? ComposeKeepMask(IEnumerable<UWPicture> pictures)
        {
            bool[]? keep = null;

            foreach (UWPicture picture in pictures)
            {
                bool[] backdrop = UWMask.FloodFromBorder(picture, UWPixelRules.IsBackdrop).Bits;

                if (keep == null)
                    keep = new bool[backdrop.Length];

                for (int at = 0; at < keep.Length && at < backdrop.Length; at++)
                    keep[at] |= !backdrop[at];
            }

            return keep;
        }
    }
}
