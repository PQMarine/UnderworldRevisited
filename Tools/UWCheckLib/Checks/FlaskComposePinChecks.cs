using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC FLASK AS ONE PICTURE: the classic
    /// screen stacked the empty flask, a picture per slice (opaque; the poisoned ones hatched where the slice's liquid
    /// lies inside the glass), the bubble picture (opaque) at the liquid's top and the glass's BubbleRows rows over it
    /// (clear in 0), each at its place. That rule is restated here and compared, colour by colour through each picture's
    /// own palette, with UWFlasksUw2.Compose(..., keepBackdrop: true) for every flask, level 0 to 12, hatch and bubble
    /// frame - and nothing of the layers lies outside the empty flask's picture.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckFlaskComposePin(CheckContext context)
        {
            Check.Group("The second game's classic flasks as one picture (UWFlasksUw2.Compose, keep backdrop)");

            if (context.Uw2DataPath == null)
            {
                Check.Pass("flasks", "no second game here: skipped");

                return;
            }

            UWTextures textures = new UWGameData(context.Uw2DataPath, null, UWGameProfiles.Uw2).Textures;
            int[] firsts = { UWClassicLayoutUw2.Flasks.HealthFirst, UWClassicLayoutUw2.Flasks.PoisonFirst, UWClassicLayoutUw2.Flasks.ManaFirst };
            int keys = 0;
            int wrong = 0;
            int spilled = 0;
            string firstWrong = null;

            foreach (int first in firsts)
            {
                foreach (bool hatch in first == UWClassicLayoutUw2.Flasks.PoisonFirst ? new[] { false, true } : new[] { false })
                {
                    for (int level = 0; level <= UWClassicLayoutUw2.Flasks.Levels; level++)
                    {
                        for (int bubble = -1; bubble <= 11; bubble++)
                        {
                            keys++;

                            UWColor32[] old = OldClassicFlask(textures, first, level, hatch, bubble, ref spilled);
                            UWTexture composed = UWFlasksUw2.Compose(textures, first, level, hatch, bubble, true);
                            UWColor32[] newColours = composed != null ? composed.GetUWColor32() : null;
                            string differs = FirstColourDifference(old, newColours);

                            if (differs == null)
                                continue;

                            wrong++;

                            if (firstWrong == null)
                                firstWrong = "first " + first + " level " + level + " hatch " + hatch + " bubble " + bubble + ": " + differs;
                        }
                    }
                }
            }

            Check.Int("flasks: keys compared (health, poison with and without the hatch, mana; levels 0-12; no bubble, 0 to 11)", keys, 4 * 13 * 13);
            Check.Str("flasks: the old layers and the composed picture agree on every pixel", wrong == 0 ? "all" : wrong + " differ, " + firstWrong, "all");
            Check.Int("flasks: no old layer reached past the empty flask's picture", spilled, 0);
        }

        /// <summary>The classic screen's layers, as colours of the empty flask's rectangle.</summary>
        private static UWColor32[] OldClassicFlask(UWTextures textures, int first, int level, bool hatch, int bubble, ref int spilled)
        {
            UWTexture empty = textures.GetTextureByType(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty);

            if (empty == null)
                return null;

            int width = empty.Width;
            int height = empty.Height;
            UWColor32[] canvas = empty.GetUWColor32();
            bool[] backdrop = FlaskBackdrop(empty);
            int clampedLevel = System.Math.Max(0, System.Math.Min(UWClassicLayoutUw2.Flasks.Levels, level));

            for (int sliceIndex = 0; sliceIndex < clampedLevel; sliceIndex++)
            {
                UWTexture slice = textures.GetTextureByType(UWTexture.TextureTypes.FLASKS, first + sliceIndex);

                if (slice == null)
                    continue;

                // The hatch (UWFlasksUw2.IsHatched, per slice at UWFlasksUw2.SliceTop) on the slice's liquid inside the glass.
                if (hatch)
                {
                    UWTexture hatched = new UWTexture(slice);
                    int top = UWFlasksUw2.SliceTop(sliceIndex);

                    for (int row = 0; row < slice.Height; row++)
                    {
                        int to = top + row;

                        if (to < 0 || to >= height)
                            continue;

                        for (int column = 0; column < slice.Width && column < width; column++)
                        {
                            int from = (row * slice.Width) + column;

                            if (hatched.PaletteIndices[from] != 0 && !backdrop[(to * width) + column] && UWFlasksUw2.IsHatched(column, to))
                                hatched.PaletteIndices[from] = UWFlasks.HatchColour;
                        }
                    }

                    slice = hatched;
                }

                Lay(canvas, width, height, slice.GetUWColor32(), null, slice.Width, slice.Height, 0, UWFlasksUw2.SliceTop(sliceIndex), ref spilled);
            }

            if (bubble > 0 && clampedLevel > 0)
            {
                int top = UWFlasksUw2.SliceTop(clampedLevel - 1);
                UWTexture bubbleTexture = textures.GetTextureByType(UWTexture.TextureTypes.FLASKS, first + UWClassicLayoutUw2.Flasks.BubbleOffset + bubble);
                UWTexture glass = textures.GetTextureByType(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.BubbleGlass);

                if (bubbleTexture != null)
                    Lay(canvas, width, height, bubbleTexture.GetUWColor32(), null, bubbleTexture.Width, bubbleTexture.Height, 0, top, ref spilled);

                // The bubble glass: the glass's rows from top, BubbleRows high and BubbleWidth wide, clear in 0.
                if (glass != null && top >= 0 && top < glass.Height)
                {
                    int partWidth = System.Math.Min(UWClassicLayoutUw2.Flasks.BubbleWidth, glass.Width);
                    int partHeight = System.Math.Min(UWClassicLayoutUw2.Flasks.BubbleRows, glass.Height - top);
                    UWColor32[] glassColours = glass.GetUWColor32();
                    UWColor32[] part = new UWColor32[partWidth * partHeight];
                    bool[] clear = new bool[part.Length];

                    for (int row = 0; row < partHeight; row++)
                    {
                        for (int column = 0; column < partWidth; column++)
                        {
                            int from = ((top + row) * glass.Width) + column;

                            part[(row * partWidth) + column] = glassColours[from];
                            clear[(row * partWidth) + column] = glass.PaletteIndices[from] == 0;
                        }
                    }

                    Lay(canvas, width, height, part, clear, partWidth, partHeight, 0, top, ref spilled);
                }
            }

            return canvas;
        }

        /// <summary>A layer onto the canvas at (x, top), its clear pixels left out; what falls outside is counted.</summary>
        private static void Lay(UWColor32[] canvas, int width, int height, UWColor32[] layer, bool[] clear, int layerWidth,
            int layerHeight, int x, int top, ref int spilled)
        {
            for (int row = 0; row < layerHeight; row++)
            {
                for (int column = 0; column < layerWidth; column++)
                {
                    int from = (row * layerWidth) + column;

                    if (clear != null && clear[from])
                        continue;

                    int canvasX = x + column;
                    int y = top + row;

                    if (canvasX < 0 || canvasX >= width || y < 0 || y >= height)
                    {
                        spilled++;

                        continue;
                    }

                    canvas[(y * width) + canvasX] = layer[from];
                }
            }
        }

        /// <summary>The black round the empty flask, flooded from its edges (UWFlasksUw2's rule restated).</summary>
        private static bool[] FlaskBackdrop(UWTexture empty)
        {
            int width = empty.Width;
            int height = empty.Height;
            byte[] indices = empty.PaletteIndices;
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

            return seen;
        }

        private static string FirstColourDifference(UWColor32[] old, UWColor32[] current)
        {
            if (old == null || current == null)
                return old == current ? null : "one side has no picture";

            if (old.Length != current.Length)
                return "sizes " + old.Length + " and " + current.Length;

            for (int at = 0; at < old.Length; at++)
            {
                if (old[at].R != current[at].R || old[at].G != current[at].G || old[at].B != current[at].B)
                    return "pixel " + at;
            }

            return null;
        }
    }
}
