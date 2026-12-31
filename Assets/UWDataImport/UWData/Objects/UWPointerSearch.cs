#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SEARCH ROUND THE POINTER (check_around, uw2 ui/INTERACT.C): where the pointer lands on a wall or the floor, the
    /// second game takes the first thing found on a square spiral round it, so a click beside a small thing on the floor
    /// means the thing. The walk goes one step down from the pointer, then turns, r steps on the r-th leg. A step is one of
    /// the original's pixels. How many legs a game walks is its fact (UWObjectFacts.PointerSearchLegs); the first game has
    /// no such search.
    /// </summary>
    public static class UWPointerSearch
    {
        /// <summary>The places of the walk in its order, in the original's pixels from the pointer: x to the right, y down
        /// the screen. Empty for no legs.</summary>
        public static IEnumerable<(int X, int Y)> Places(int legs)
        {
            int x = 0;
            int y = 0;
            int stepX = 0;
            int stepY = 1;

            for (int leg = 1; leg <= legs; leg++)
            {
                for (int step = 0; step < leg; step++)
                {
                    x += stepX;
                    y += stepY;

                    yield return (x, y);
                }

                // Turn: a step along x becomes one up the other way, one along y becomes one along x.
                if (stepX != 0)
                {
                    stepY = -stepX;
                    stepX = 0;
                }
                else
                {
                    stepX = stepY;
                    stepY = 0;
                }
            }
        }
    }
}
