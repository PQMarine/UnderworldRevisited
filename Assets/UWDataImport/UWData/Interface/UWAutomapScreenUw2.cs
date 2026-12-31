#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S MAP SCREEN, WITHOUT THE ENGINE (UW2 plan phase 3 step 6): what a click on it does
    /// and which level it shows, as Underworld Exhumed's uw2 ui/AUTOMAP.C has them. The level is the
    /// original's number, 1 to 80: eight levels a world, the world (level - 1) / 8, Britannia the first.
    /// Coordinates are the screen's, x from the left and y from the BOTTOM, as ManageDungeonMap's mx
    /// and my (it takes 0x13 and 7 off the pointer's place for the pen's point, which ours has not).
    /// </summary>
    public static class UWAutomapScreenUw2
    {
        public const int LevelsAWorld = 8;

        public const int WorldCount = 9;

        /// <summary>NUM_LEVELS: a level at or past it has no map.</summary>
        public const int LevelCount = 80;

        /// <summary>The first of the map scraps' slots, never loaded (ChangeAutoMapLevel).</summary>
        public const int FirstScrapLevel = 0x47;

        public enum ClickEnum
        {
            None,
            Close,
            Erase,
            Note,
            PreviousLevel,
            NextLevel,
            Gem
        }

        /// <summary>What a click at (x, y) means; gem the world of a click on the gem, by the
        /// swap of the two facets that lie the other way round (6 and 7).</summary>
        public static ClickEnum ClickAt(int x, int y, out int gem)
        {
            gem = -1;

            if (x > UWClassicLayoutUw2.Map.RightColumnLeft && x < UWClassicLayoutUw2.Map.Right
                && y > UWClassicLayoutUw2.Map.CloseBottom && y < UWClassicLayoutUw2.Map.CloseTop)
                return ClickEnum.Close;

            if (x > UWClassicLayoutUw2.Map.RightColumnLeft && x < UWClassicLayoutUw2.Map.Right
                && y > UWClassicLayoutUw2.Map.CloseTop && y < UWClassicLayoutUw2.Map.EraserTop)
                return ClickEnum.Erase;

            if (x > UWClassicLayoutUw2.Map.CornerLeft && x < UWClassicLayoutUw2.Map.Right
                && y > UWClassicLayoutUw2.Map.PreviousBottom && y < UWClassicLayoutUw2.Map.PreviousTop)
                return ClickEnum.PreviousLevel;

            if (x > UWClassicLayoutUw2.Map.CornerLeft && x < UWClassicLayoutUw2.Map.Right
                && y > 0 && y < UWClassicLayoutUw2.Map.CloseBottom)
                return ClickEnum.NextLevel;

            if (x > UWClassicLayoutUw2.Map.RightColumnLeft && x < UWClassicLayoutUw2.Map.GemRight
                && y > UWClassicLayoutUw2.Map.GemBottom && y < UWClassicLayoutUw2.Map.GemTop)
            {
                int gemRegion = GemRegion(x, y);

                gem = (gemRegion & 6) == 6 ? 0xD - gemRegion : gemRegion;

                return ClickEnum.Gem;
            }

            return x < 0 || y > UWClassicLayoutUw2.Map.TopRow ? ClickEnum.None : ClickEnum.Note;
        }

        /// <summary>true_gem_region: 0 the gem's middle, 1 to 8 round its edge.</summary>
        public static int GemRegion(int x, int y)
        {
            int offsetX = x - UWClassicLayoutUw2.Map.GemCentreX + 3;
            int offsetY = y - UWClassicLayoutUw2.Map.GemCentreY + 1;
            int region;

            if (Math.Abs(offsetY) > Math.Abs(offsetX) * 2)
                region = offsetY > 0 ? 1 : 5;
            else if (Math.Abs(offsetX) > Math.Abs(offsetY) + 9)
                region = offsetX > 0 ? 3 : 7;
            else
                region = (((4 - (Octant(offsetX, offsetY) >> 1)) & 3) * 2) + 2;

            if ((region & 1) != 0)
            {
                if (Math.Abs(offsetX) <= 0xF && Math.Abs(offsetY) <= 0xF)
                    region = 0;
            }
            else if (Math.Abs(offsetX) + Math.Abs(offsetY) <= 0x15)
            {
                region = 0;
            }

            return region;
        }

        /// <summary>octant (sys/MISCUTIL.C): 0 to 7, split at the axes and the diagonals.</summary>
        private static int Octant(int x, int y)
        {
            if (y > 0)
            {
                if (Math.Abs(x) < y)
                    return (x < 0 ? 1 : 0) + 1;

                return (x < 0 ? 1 : 0) * 3;
            }

            if (Math.Abs(x) < -y)
                return (x > 0 ? 1 : 0) + 5;

            return ((x > 0 ? 1 : 0) * 3) + 4;
        }

        /// <summary>The level a click on the upper corner leads to, or the level itself where the
        /// world ends: the arrows stay in the world.</summary>
        public static int Previous(int level)
        {
            return (level & 7) != 1 ? level - 1 : level;
        }

        public static int Next(int level)
        {
            return (level & 7) != 0 ? level + 1 : level;
        }

        /// <summary>The same depth in another world.</summary>
        public static int InWorld(int level, int world)
        {
            return ((level - 1) & 7) + (world << 3) + 1;
        }

        public static bool HasMap(int level)
        {
            return level >= 1 && level < LevelCount && level != FirstScrapLevel;
        }

        /// <summary>show_gem_parts: the facet of a world: the gem's middle for Britannia, else the
        /// world's number less one.</summary>
        public static int FacetOf(int level)
        {
            int world = (level - 1) / LevelsAWorld;

            return world == 0 ? UWClassicLayoutUw2.Map.MiddleFacet : world - 1;
        }

        /// <summary>The number shown beside "Level", 1 to 8 within the world.</summary>
        public static int NumberInWorld(int level)
        {
            return ((level - 1) & 7) + 1;
        }
    }
}
