#nullable enable

using System.Collections.Generic;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S FLASK AS ONE PICTURE, for the modern interface's host and the colour page's
    /// preview (UWFlasks is the first game's layout of FLASKS.GR). The classic screen draws a flask as set_flask does (uw2
    /// ui/PANELS.C:115): the empty flask and over it a slice for each twelfth filled, each slice's top at its
    /// liquid_y row. Here the same in the picture's palette indices, so it goes through the colour help as every
    /// other picture does.
    ///
    /// THE FLASK STANDS FREE: the black round it (the colour of the empty flask's top-left pixel, reached from the
    /// picture's edges) becomes index 0, and the slices, which carry the same black, do not draw there. The strip of
    /// stone under the stand stays as the flask's foot.
    ///
    /// THE HATCH while poisoned (UWUserSettings.MarkPoison, the colour help's switch for a red-green deficiency)
    /// is the first game's: every third diagonal of the liquid in UWFlasks' hatch colour.
    ///
    /// THE CLASSIC SCREEN'S FLASK TOO: with keepBackdrop the picture is the
    /// classic screen's layers in one - the empty flask with its black round, each slice whole over it (the slices are
    /// drawn opaque there), the bubble picture whole at the liquid's top and the glass's rows over it, index 0 of the
    /// glass clear (FlaskComposePin compares it with the stacked layers).
    /// </summary>
    public static class UWFlasksUw2
    {
        /// <summary>The flask at level twelfths of the liquid whose first slice is first (UWClassicLayoutUw2.Flasks:
        /// HealthFirst, PoisonFirst, ManaFirst), null without the pictures; bubbleFrame a bubble picture over the liquid's
        /// top (UWFlaskGauge, 1 to 11) or -1.</summary>
        public static UWTexture? Compose(UWTextures textures, int first, int level, bool hatch, int bubbleFrame = -1,
            bool keepBackdrop = false)
        {
            UWTexture? empty = Picture(textures, UWClassicLayoutUw2.Flasks.Empty);

            if (empty == null)
                return null;

            int width = empty.Width;
            int height = empty.Height;
            byte[] flask = (byte[])empty.PaletteIndices.Clone();
            bool[] cleared = ClearBackdrop(keepBackdrop ? (byte[])empty.PaletteIndices.Clone() : flask, width, height);
            int clampedLevel = System.Math.Max(0, System.Math.Min(UWClassicLayoutUw2.Flasks.Levels, level));

            for (int sliceIndex = 0; sliceIndex < clampedLevel; sliceIndex++)
            {
                UWTexture? slice = Picture(textures, first + sliceIndex);

                if (slice == null)
                    continue;

                int top = SliceTop(sliceIndex);

                for (int row = 0; row < slice.Height; row++)
                {
                    int to = top + row;

                    if (to < 0 || to >= height)
                        continue;

                    for (int column = 0; column < slice.Width && column < width; column++)
                    {
                        int from = (row * slice.Width) + column;
                        int at = (to * width) + column;

                        if (from >= slice.PaletteIndices.Length)
                            continue;

                        byte pixel = slice.PaletteIndices[from];
                        bool liquid = pixel != 0 && !cleared[at];

                        // The classic screen's slice covers its whole rectangle; the free flask's draws its liquid only.
                        if (!liquid && !keepBackdrop)
                            continue;

                        flask[at] = liquid && hatch && IsHatched(column, to) ? UWFlasks.HatchColour : pixel;
                    }
                }
            }

            if (bubbleFrame > 0 && clampedLevel > 0)
                DrawBubbles(textures, flask, cleared, width, height, first, clampedLevel, bubbleFrame, keepBackdrop);

            UWTexture composed = new UWTexture(empty);

            composed.ReplaceIndices(0, flask);

            return composed;
        }

        /// <summary>adjust_flasks' bubbles at the liquid's top (UWClassicLayoutUw2.Flasks.BubbleOffset): the bubble picture
        /// opaque over BubbleRows rows, the glass picture's same rows drawn transparent over it; the black round the flask
        /// stays clear.</summary>
        private static void DrawBubbles(UWTextures textures, byte[] flask, bool[] cleared, int width, int height, int first,
            int level, int frame, bool keepBackdrop)
        {
            UWTexture? bubble = Picture(textures, first + UWClassicLayoutUw2.Flasks.BubbleOffset + frame);
            UWTexture? glass = Picture(textures, UWClassicLayoutUw2.Flasks.BubbleGlass);
            int top = SliceTop(level - 1);

            // The classic screen's bubble picture lies whole at the liquid's top, the glass's rows over it after.
            if (keepBackdrop && bubble != null)
            {
                for (int row = 0; row < bubble.Height; row++)
                {
                    for (int column = 0; column < bubble.Width && column < width; column++)
                    {
                        if (top + row >= 0 && top + row < height)
                            flask[((top + row) * width) + column] = bubble.PaletteIndices[(row * bubble.Width) + column];
                    }
                }

                bubble = null;
            }

            for (int row = 0; row < UWClassicLayoutUw2.Flasks.BubbleRows; row++)
            {
                int to = top + row;

                if (to < 0 || to >= height)
                    continue;

                for (int column = 0; column < UWClassicLayoutUw2.Flasks.BubbleWidth && column < width; column++)
                {
                    int at = (to * width) + column;

                    if (cleared[at] && !keepBackdrop)
                        continue;

                    if (bubble != null && row < bubble.Height && column < bubble.Width)
                        flask[at] = bubble.PaletteIndices[(row * bubble.Width) + column];

                    if (glass != null && to < glass.Height && column < glass.Width)
                    {
                        byte glassPixel = glass.PaletteIndices[(to * glass.Width) + column];

                        if (glassPixel != 0)
                            flask[at] = glassPixel;
                    }
                }
            }
        }

        /// <summary>A slice's top row under the empty flask's top: liquid_y counts up from the screen's bottom.</summary>
        public static int SliceTop(int slice)
        {
            return (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Flasks.LiquidY[slice + 1]) - UWClassicLayoutUw2.Flasks.Top;
        }

        /// <summary>Whether the hatch lies on a pixel of the flask (its column and its row from the flask's top).</summary>
        public static bool IsHatched(int column, int row)
        {
            return (column + row) % UWFlasks.HatchSpacing == 0;
        }

        /// <summary>A composed flask as upload bytes (RGBA, the bottom row first) through the colour help's filter,
        /// index 0 clear.</summary>
        public static byte[] ToRgba(UWTexture flask, UWColourFilter filter)
        {
            byte[] rgba = UWUploadPixels.FromTexture(flask, filter);
            byte[] indices = flask.PaletteIndices;
            int width = flask.Width;
            int height = flask.Height;

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int index = (row * width) + column;
                    bool clear = index < indices.Length && indices[index] == 0;

                    rgba[((((height - 1 - row) * width) + column) * UWUploadPixels.BytesPerPixel) + 3] = clear ? (byte)0 : (byte)255;
                }
            }

            return rgba;
        }

        private static UWTexture? Picture(UWTextures textures, int id)
        {
            try
            {
                UWTexture source = textures.GetTextureByType(UWTexture.TextureTypes.FLASKS, id);

                return UWTexture.IsUsable(source) && source.PaletteIndices.Length >= source.Width * source.Height ? source : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Floods the black round the flask from the picture's edges and sets it to index 0; the answer says
        /// which pixels went, rows from the top.</summary>
        private static bool[] ClearBackdrop(byte[] indices, int width, int height)
        {
            bool[] seen = new bool[width * height];
            byte back = indices[0];
            Stack<int> open = new Stack<int>();

            for (int column = 0; column < width; column++)
            {
                open.Push(column);
                open.Push(((height - 1) * width) + column);
            }

            for (int row = 0; row < height; row++)
            {
                open.Push(row * width);
                open.Push((row * width) + width - 1);
            }

            while (open.Count > 0)
            {
                int at = open.Pop();

                if (seen[at] || indices[at] != back)
                    continue;

                seen[at] = true;

                int row = at / width;
                int column = at % width;

                if (column > 0) open.Push(at - 1);
                if (column < width - 1) open.Push(at + 1);
                if (row > 0) open.Push(at - width);
                if (row < height - 1) open.Push(at + width);
            }

            for (int at = 0; at < seen.Length; at++)
            {
                if (seen[at])
                    indices[at] = 0;
            }

            return seen;
        }
    }
}
