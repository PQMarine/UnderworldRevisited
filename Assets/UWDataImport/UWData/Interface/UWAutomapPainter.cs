#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Paints the discovered tiles onto the blank map the way UW.EXE does it (the automap overlay,
    /// ovr092).
    ///
    /// THE PICTURE IS PALETTE INDICES, not colours: the screen starts as BLNKMAP.BYT (palette 1)
    /// and almost every pixel is "the parchment under it plus a small random step"
    /// (ovr092_41F: pixel + base + RNG / (0x7FFF / range)). Where the parchment is lighter or
    /// darker, so is the map. Only water, lava and bridges take fixed palette entries.
    ///
    /// ovr092_1E5, per tile from 1 to 62 on both axes (the outer ring is never drawn), rows from
    /// the south: only discovered tiles that are not rock (type 1 to 9) are painted.
    ///   1. ovr092_48B fills the 3x3 cell from a pattern per type (table ACA): 1 floor, 2 the
    ///      diagonal's wall pixel, 0 nothing - so the solid half of a diagonal stays parchment.
    ///      Slopes count as open floor. Floor is parchment +2..4, the wall pixel +6..7, water
    ///      0xB1 + RNG % 2, lava 0xB5 + RNG % 2. Then the display: a door (ovr092_66F), a bridge
    ///      (0xE9 + 0..2 over the whole cell), the third kind (display 0xC, our stairs: +6..8 over
    ///      the whole cell).
    ///   2. ovr092_327 draws a 3 pixel border just OUTSIDE each side whose neighbour is NOT a
    ///      discovered non-rock tile: +0..3 towards undiscovered open floor (marker 0xB), +6..7
    ///      towards anything else. A discovered neighbour of any kind 1 to 9 - a diagonal
    ///      included - gets no border, whatever half faces it. A diagonal is bordered on the two
    ///      sides of its open half only (table AF9).
    ///   3. Where two bordered sides meet, one corner pixel +3..4 - but only at the north-east
    ///      corner (north+east and east+south) and the south-west corner (south+west and
    ///      west+north); the original's offset (side & 2) * 2 never reaches the other two.
    ///
    /// Coordinates here are the original's: x from the left, y from the BOTTOM of the 320x200
    /// screen; a tile's cell starts at (3x + 7, 3y + 4).
    /// </summary>
    public static class UWAutomapPainter
    {
        public const int ScreenWidth = UWClassicLayout.Screen.Width;

        public const int ScreenHeight = UWClassicLayout.Screen.Height;

        public const int TilesPerAxis = UWWorldScale.TilesPerAxis;

        /// <summary>The cell's size and origin: UWClassicLayout.Map (ovr092_48B).</summary>
        public const int TileSize = UWClassicLayout.Map.TileSize;

        public const int CellLeft = UWClassicLayout.Map.CellLeft;

        public const int CellBottom = UWClassicLayout.Map.CellBottom;

        /// <summary>Where a random value is drawn, so that a caller can keep each one stable
        /// (the port rolls once per pixel instead of on every drawing).</summary>
        public enum RandomUse
        {
            Floor,
            Wall,
            Water,
            Lava,
            Bridge,
            Stairs,
            Door,
            Border,
            Corner
        }

        /// <summary>Table ACA: 3x3 per type (open, then the diagonals SE, SW, NE, NW), rows from
        /// the bottom, columns from the left.</summary>
        private static readonly byte[] s_patterns =
        {
            1, 1, 1, 1, 1, 1, 1, 1, 1,
            2, 1, 1, 0, 2, 1, 0, 0, 2,
            1, 1, 2, 1, 2, 0, 2, 0, 0,
            0, 0, 2, 0, 2, 1, 2, 1, 1,
            2, 0, 0, 1, 2, 0, 1, 1, 2
        };

        /// <summary>Table AF9: the first of the two bordered sides of a diagonal (types 2 to 5);
        /// the second is the next one clockwise. Sides: 0 north, 1 east, 2 south, 3 west.</summary>
        private static readonly int[] s_diagonalFirstSide = { 1, 2, 0, 3 };

        /// <summary>Tables AFD / B01: the neighbours ovr092_66F looks at for a door's
        /// direction, in this order.</summary>
        private static readonly int[] s_doorDy = { -1, 0, -1, 1 };

        private static readonly int[] s_doorDx = { 0, -1, -1, -1 };

        private const int WaterIndex = 0xB1;

        private const int LavaIndex = 0xB5;

        private const int BridgeIndex = 0xE9;

        /// <summary>The second game's ice (DoTile, shade 3).</summary>
        private const int IceIndex = 0xB9;

        /// <summary>
        /// Paints automap (64x64 bytes, row 0 south) into screen (320x200 palette indices,
        /// row 0 at the TOP, as BLNKMAP.BYT is stored). random(x, y, use) returns 0..0x7FFF like
        /// UW.EXE's random generator.
        ///
        /// THE SECOND GAME (Underworld Exhumed uw2 ui/AUTOMAP.C, DoTile): the same
        /// drawing with the byte's other order (UWAutomapCode): the terrain in bits 6 and 7 with ice as a
        /// third, water, lava and ice from three colours, not two, and no terrain under a bridge or the
        /// dark kind.
        /// </summary>
        public static void Paint(byte[] screen, byte[] automap, Func<int, int, RandomUse, int> random, UWGame game)
        {
            if (screen.Length < ScreenWidth * ScreenHeight
                || automap == null || automap.Length < TilesPerAxis * TilesPerAxis)
                return;

            bool[] bordered = new bool[4];

            for (int y = 1; y < TilesPerAxis - 1; y++)
            {
                for (int x = 1; x < TilesPerAxis - 1; x++)
                {
                    int type = automap[(y * TilesPerAxis) + x] & 0xF;

                    if (type <= 0 || type >= 0xA)
                        continue;

                    FillCell(screen, automap, random, type, x, y, game);

                    Array.Clear(bordered, 0, bordered.Length);

                    if (type >= 2 && type <= 5)
                    {
                        int side = s_diagonalFirstSide[type - 2];

                        bordered[side] = Border(screen, automap, random, side, x, y);
                        side = (side + 1) & 3;
                        bordered[side] = Border(screen, automap, random, side, x, y);
                    }
                    else
                    {
                        for (int side = 0; side < 4; side++)
                            bordered[side] = Border(screen, automap, random, side, x, y);
                    }

                    int cornerX = (x * TileSize) + CellLeft + TileSize;
                    int cornerY = (y * TileSize) + CellBottom + TileSize;

                    for (int side = 0; side < 4; side++)
                    {
                        if (!bordered[side] || !bordered[(side + 1) & 3])
                            continue;

                        int back = (side & 2) << 1;

                        Step(screen, random, RandomUse.Corner, cornerX - back, cornerY - back, 3, 2);
                    }
                }
            }
        }

        /// <summary>ovr092_48B: the cell's pattern, then what the display adds.</summary>
        private static void FillCell(byte[] screen, byte[] automap, Func<int, int, RandomUse, int> random,
            int type, int x, int y, UWGame game)
        {
            int cellCode = automap[(y * TilesPerAxis) + x];
            int kind = UWAutomapCode.Kind(cellCode, game) << 2;
            int liquid = UWAutomapCode.Terrain(cellCode, game);
            int colours = game == UWGame.Uw1 ? 2 : 3;

            if (game != UWGame.Uw1 && kind >= 8)
                liquid = 0;

            int left = (x * TileSize) + CellLeft;
            int bottom = (y * TileSize) + CellBottom;
            int pattern = (type >= 6 ? 1 : type) - 1;

            for (int column = 0; column < TileSize; column++)
            {
                for (int row = 0; row < TileSize; row++)
                {
                    int pixelX = left + column;
                    int pixelY = bottom + row;

                    switch (s_patterns[(pattern * 9) + (row * 3) + column])
                    {
                        case 1:
                            if (liquid == 0)
                                Step(screen, random, RandomUse.Floor, pixelX, pixelY, 2, 3);
                            else if (liquid == 1)
                                Set(screen, pixelX, pixelY, WaterIndex + (random(pixelX, pixelY, RandomUse.Water) % colours));
                            else if (liquid == 2)
                                Set(screen, pixelX, pixelY, LavaIndex + (random(pixelX, pixelY, RandomUse.Lava) % colours));
                            else if (liquid == 3 && game != UWGame.Uw1)
                                Set(screen, pixelX, pixelY, IceIndex + (random(pixelX, pixelY, RandomUse.Water) % colours));
                            break;

                        case 2:
                            Step(screen, random, RandomUse.Wall, pixelX, pixelY, 6, 2);
                            break;
                    }
                }
            }

            switch (kind)
            {
                case 4:
                    Door(screen, automap, random, x, y, left + 1, bottom + 1);
                    break;

                case 8:
                    for (int column = 0; column < TileSize; column++)
                    {
                        for (int row = 0; row < TileSize; row++)
                        {
                            int pixelX = left + column;
                            int pixelY = bottom + row;

                            Set(screen, pixelX, pixelY, BridgeIndex + ((random(pixelX, pixelY, RandomUse.Bridge) * 3) >> 15));
                        }
                    }

                    break;

                case 0xC:
                    for (int column = 0; column < TileSize; column++)
                    {
                        for (int row = 0; row < TileSize; row++)
                            Step(screen, random, RandomUse.Stairs, left + column, bottom + row, 6, 3);
                    }

                    break;
            }
        }

        /// <summary>ovr092_66F: the middle pixel dark, and two more across the passage - the
        /// first of four neighbour pairs with open floor (type 1 exactly) on either side
        /// decides the direction.</summary>
        private static void Door(byte[] screen, byte[] automap, Func<int, int, RandomUse, int> random,
            int x, int y, int centreX, int centreY)
        {
            Step(screen, random, RandomUse.Door, centreX, centreY, 6, 3);

            for (int pair = 0; pair < s_doorDy.Length; pair++)
            {
                int dy = s_doorDy[pair];
                int dx = s_doorDx[pair];

                if (TypeAt(automap, x + dx, y + dy) != 1 && TypeAt(automap, x - dx, y - dy) != 1)
                    continue;

                // Across the passage: the step along y moves x and the other way round.
                Step(screen, random, RandomUse.Door, centreX + dy, centreY + dx, 6, 3);
                Step(screen, random, RandomUse.Door, centreX - dy, centreY - dx, 6, 3);

                return;
            }
        }

        /// <summary>ovr092_327: the border outside one side, unless the neighbour is a
        /// discovered tile of type 1 to 9. True when it was drawn.</summary>
        private static bool Border(byte[] screen, byte[] automap, Func<int, int, RandomUse, int> random,
            int side, int x, int y)
        {
            int neighbourX = x + (side == 1 ? 1 : side == 3 ? -1 : 0);
            int neighbourY = y + (side == 0 ? 1 : side == 2 ? -1 : 0);
            int type = TypeAt(automap, neighbourX, neighbourY);

            if (type > 0 && type < 0xA)
                return false;

            int colourBase = type == 0xB ? 0 : 6;
            int range = type == 0xB ? 4 : 2;
            int left = (x * TileSize) + CellLeft;
            int bottom = (y * TileSize) + CellBottom;

            for (int at = 0; at < TileSize; at++)
            {
                switch (side)
                {
                    case 0: Step(screen, random, RandomUse.Border, left + at, bottom + TileSize, colourBase, range); break;
                    case 1: Step(screen, random, RandomUse.Border, left + TileSize, bottom + at, colourBase, range); break;
                    case 2: Step(screen, random, RandomUse.Border, left + at, bottom - 1, colourBase, range); break;
                    default: Step(screen, random, RandomUse.Border, left - 1, bottom + at, colourBase, range); break;
                }
            }

            return true;
        }

        private static int TypeAt(byte[] automap, int x, int y)
        {
            if (x < 0 || y < 0 || x >= TilesPerAxis || y >= TilesPerAxis)
                return 0;

            return automap[(y * TilesPerAxis) + x] & 0xF;
        }

        /// <summary>ovr092_41F: the pixel as it is plus colourBase plus RNG / (0x7FFF / range).</summary>
        private static void Step(byte[] screen, Func<int, int, RandomUse, int> random, RandomUse use,
            int x, int y, int colourBase, int range)
        {
            int at = Index(x, y);

            if (at < 0)
                return;

            int divisor = 0x7FFF / range;

            screen[at] = (byte)(screen[at] + colourBase + (random(x, y, use) / divisor));
        }

        private static void Set(byte[] screen, int x, int y, int index)
        {
            int at = Index(x, y);

            if (at >= 0)
                screen[at] = (byte)index;
        }

        /// <summary>The byte of a bottom-up screen point in a top-down buffer, or -1 off screen.</summary>
        private static int Index(int x, int y)
        {
            if (x < 0 || y < 0 || x >= ScreenWidth || y >= ScreenHeight)
                return -1;

            return ((ScreenHeight - 1 - y) * ScreenWidth) + x;
        }
    }
}
