using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC FLASK AS ONE PICTURE (cleanup plan 2, phase F step F-c4, D72): until then the classic
    /// screen stacked the empty flask, a picture per slice (opaque; the poisoned ones hatched where the slice's liquid
    /// lies inside the glass), the bubble picture (opaque) at the liquid's top and the glass's BubbleRows rows over it
    /// (clear in 0), each at its place. That rule is restated here and compared, colour by colour through each picture's
    /// own palette, with UWFlasksUw2.Compose(..., pbKeepBackdrop: true) for every flask, level 0 to 12, hatch and bubble
    /// frame - and nothing of the old layers lay outside the empty flask's picture.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckFlaskComposePin(CheckContext pOContext)
        {
            Check.Group("The second game's classic flasks as one picture (UWFlasksUw2.Compose, keep backdrop)");

            if (pOContext.Uw2DataPath == null)
            {
                Check.Pass("flasks", "no second game here: skipped");

                return;
            }

            UWTextures lOTextures = new UWGameData(pOContext.Uw2DataPath, null, UWGameProfiles.Uw2).Textures;
            int[] liFirsts = { UWClassicLayoutUw2.Flasks.HealthFirst, UWClassicLayoutUw2.Flasks.PoisonFirst, UWClassicLayoutUw2.Flasks.ManaFirst };
            int liKeys = 0;
            int liWrong = 0;
            int liSpilled = 0;
            string lsFirstWrong = null;

            foreach (int liFirst in liFirsts)
            {
                foreach (bool lbHatch in liFirst == UWClassicLayoutUw2.Flasks.PoisonFirst ? new[] { false, true } : new[] { false })
                {
                    for (int liLevel = 0; liLevel <= UWClassicLayoutUw2.Flasks.Levels; liLevel++)
                    {
                        for (int liBubble = -1; liBubble <= 11; liBubble++)
                        {
                            liKeys++;

                            UWColor32[] lOOld = fOldClassicFlask(lOTextures, liFirst, liLevel, lbHatch, liBubble, ref liSpilled);
                            UWTexture lONew = UWFlasksUw2.Compose(lOTextures, liFirst, liLevel, lbHatch, liBubble, true);
                            UWColor32[] lONewColours = lONew != null ? lONew.GetUWColor32() : null;
                            string lsDiffers = fFirstColourDifference(lOOld, lONewColours);

                            if (lsDiffers == null)
                                continue;

                            liWrong++;

                            if (lsFirstWrong == null)
                                lsFirstWrong = "first " + liFirst + " level " + liLevel + " hatch " + lbHatch + " bubble " + liBubble + ": " + lsDiffers;
                        }
                    }
                }
            }

            Check.Int("flasks: keys compared (health, poison with and without the hatch, mana; levels 0-12; no bubble, 0 to 11)", liKeys, 4 * 13 * 13);
            Check.Str("flasks: the old layers and the composed picture agree on every pixel", liWrong == 0 ? "all" : liWrong + " differ, " + lsFirstWrong, "all");
            Check.Int("flasks: no old layer reached past the empty flask's picture", liSpilled, 0);
        }

        /// <summary>The classic screen's layers until F-c4, as colours of the empty flask's rectangle.</summary>
        private static UWColor32[] fOldClassicFlask(UWTextures pOTextures, int piFirst, int piLevel, bool pbHatch, int piBubble, ref int piSpilled)
        {
            UWTexture lOEmpty = pOTextures.GetTextureByType(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty);

            if (lOEmpty == null)
                return null;

            int liWidth = lOEmpty.Width;
            int liHeight = lOEmpty.Height;
            UWColor32[] lOCanvas = lOEmpty.GetUWColor32();
            bool[] lbBackdrop = fFlaskBackdrop(lOEmpty);
            int liLevel = System.Math.Max(0, System.Math.Min(UWClassicLayoutUw2.Flasks.Levels, piLevel));

            for (int liSlice = 0; liSlice < liLevel; liSlice++)
            {
                UWTexture lOSlice = pOTextures.GetTextureByType(UWTexture.TextureTypes.FLASKS, piFirst + liSlice);

                if (lOSlice == null)
                    continue;

                // UWFlasksUw2.HatchedSlice as it was: the hatch on the slice's liquid inside the glass.
                if (pbHatch)
                {
                    UWTexture lOHatched = new UWTexture(lOSlice);
                    int liTop = UWFlasksUw2.SliceTop(liSlice);

                    for (int liRow = 0; liRow < lOSlice.Height; liRow++)
                    {
                        int liTo = liTop + liRow;

                        if (liTo < 0 || liTo >= liHeight)
                            continue;

                        for (int liColumn = 0; liColumn < lOSlice.Width && liColumn < liWidth; liColumn++)
                        {
                            int liFrom = (liRow * lOSlice.Width) + liColumn;

                            if (lOHatched.PaletteIndices[liFrom] != 0 && !lbBackdrop[(liTo * liWidth) + liColumn] && UWFlasksUw2.IsHatched(liColumn, liTo))
                                lOHatched.PaletteIndices[liFrom] = UWFlasks.HatchColour;
                        }
                    }

                    lOSlice = lOHatched;
                }

                fLay(lOCanvas, liWidth, liHeight, lOSlice.GetUWColor32(), null, lOSlice.Width, lOSlice.Height, 0, UWFlasksUw2.SliceTop(liSlice), ref piSpilled);
            }

            if (piBubble > 0 && liLevel > 0)
            {
                int liTop = UWFlasksUw2.SliceTop(liLevel - 1);
                UWTexture lOBubble = pOTextures.GetTextureByType(UWTexture.TextureTypes.FLASKS, piFirst + UWClassicLayoutUw2.Flasks.BubbleOffset + piBubble);
                UWTexture lOGlass = pOTextures.GetTextureByType(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.BubbleGlass);

                if (lOBubble != null)
                    fLay(lOCanvas, liWidth, liHeight, lOBubble.GetUWColor32(), null, lOBubble.Width, lOBubble.Height, 0, liTop, ref piSpilled);

                // fBubbleGlass: the glass's rows from liTop, BubbleRows high and BubbleWidth wide, clear in 0.
                if (lOGlass != null && liTop >= 0 && liTop < lOGlass.Height)
                {
                    int liPartWidth = System.Math.Min(UWClassicLayoutUw2.Flasks.BubbleWidth, lOGlass.Width);
                    int liPartHeight = System.Math.Min(UWClassicLayoutUw2.Flasks.BubbleRows, lOGlass.Height - liTop);
                    UWColor32[] lOGlassColours = lOGlass.GetUWColor32();
                    UWColor32[] lOPart = new UWColor32[liPartWidth * liPartHeight];
                    bool[] lbClear = new bool[lOPart.Length];

                    for (int liRow = 0; liRow < liPartHeight; liRow++)
                    {
                        for (int liColumn = 0; liColumn < liPartWidth; liColumn++)
                        {
                            int liFrom = ((liTop + liRow) * lOGlass.Width) + liColumn;

                            lOPart[(liRow * liPartWidth) + liColumn] = lOGlassColours[liFrom];
                            lbClear[(liRow * liPartWidth) + liColumn] = lOGlass.PaletteIndices[liFrom] == 0;
                        }
                    }

                    fLay(lOCanvas, liWidth, liHeight, lOPart, lbClear, liPartWidth, liPartHeight, 0, liTop, ref piSpilled);
                }
            }

            return lOCanvas;
        }

        /// <summary>A layer onto the canvas at (piX, piTop), its clear pixels left out; what falls outside is counted.</summary>
        private static void fLay(UWColor32[] pOCanvas, int piWidth, int piHeight, UWColor32[] pOLayer, bool[] pbClear, int piLayerWidth,
            int piLayerHeight, int piX, int piTop, ref int piSpilled)
        {
            for (int liRow = 0; liRow < piLayerHeight; liRow++)
            {
                for (int liColumn = 0; liColumn < piLayerWidth; liColumn++)
                {
                    int liFrom = (liRow * piLayerWidth) + liColumn;

                    if (pbClear != null && pbClear[liFrom])
                        continue;

                    int liX = piX + liColumn;
                    int liY = piTop + liRow;

                    if (liX < 0 || liX >= piWidth || liY < 0 || liY >= piHeight)
                    {
                        piSpilled++;

                        continue;
                    }

                    pOCanvas[(liY * piWidth) + liX] = pOLayer[liFrom];
                }
            }
        }

        /// <summary>The black round the empty flask, flooded from its edges (UWFlasksUw2's rule restated).</summary>
        private static bool[] fFlaskBackdrop(UWTexture pOEmpty)
        {
            int liWidth = pOEmpty.Width;
            int liHeight = pOEmpty.Height;
            byte[] lyIndices = pOEmpty.PaletteIndices;
            bool[] lbSeen = new bool[liWidth * liHeight];
            byte lyBack = lyIndices[0];
            Stack<int> lOOpen = new Stack<int>();

            for (int liColumn = 0; liColumn < liWidth; liColumn++)
            {
                lOOpen.Push(liColumn);
                lOOpen.Push(((liHeight - 1) * liWidth) + liColumn);
            }

            for (int liRow = 0; liRow < liHeight; liRow++)
            {
                lOOpen.Push(liRow * liWidth);
                lOOpen.Push((liRow * liWidth) + liWidth - 1);
            }

            while (lOOpen.Count > 0)
            {
                int liAt = lOOpen.Pop();

                if (lbSeen[liAt] || lyIndices[liAt] != lyBack)
                    continue;

                lbSeen[liAt] = true;

                int liRow = liAt / liWidth;
                int liColumn = liAt % liWidth;

                if (liColumn > 0) lOOpen.Push(liAt - 1);
                if (liColumn < liWidth - 1) lOOpen.Push(liAt + 1);
                if (liRow > 0) lOOpen.Push(liAt - liWidth);
                if (liRow < liHeight - 1) lOOpen.Push(liAt + liWidth);
            }

            return lbSeen;
        }

        private static string fFirstColourDifference(UWColor32[] pOOld, UWColor32[] pONew)
        {
            if (pOOld == null || pONew == null)
                return pOOld == pONew ? null : "one side has no picture";

            if (pOOld.Length != pONew.Length)
                return "sizes " + pOOld.Length + " and " + pONew.Length;

            for (int liAt = 0; liAt < pOOld.Length; liAt++)
            {
                if (pOOld[liAt].R != pONew[liAt].R || pOOld[liAt].G != pONew[liAt].G || pOOld[liAt].B != pONew[liAt].B)
                    return "pixel " + liAt;
            }

            return null;
        }
    }
}
