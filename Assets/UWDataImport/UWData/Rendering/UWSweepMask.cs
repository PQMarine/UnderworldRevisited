#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHICH TILES THE ORIGINAL WOULD DRAW from an eye, as a 64 by 64 mask - for the palette path,
    /// whose sprites follow the original's draw order (UWPainterOrder.hlsl). That order is only
    /// sound inside the original's view cone: the original never draws a tile its sweep did not mark
    /// (seg031_115E and seg017_1FDD_DBC, see UWRenderSweep), so a thing behind a wall at the edge of
    /// the view simply is not there. Ours would draw it, and at a diagonal view the order would then put it over
    /// the nearer wall - it would flash through.
    ///
    /// THE ORIGINAL'S SWEEP, SEVERAL TIMES: the cone of one sweep is the original's, +-0x2040 around
    /// the heading. A wider picture - the modern scheme on a wide screen, a field-of-view setting -
    /// would leave its edges undecided, so the sweep runs at the heading and turned by a quarter to
    /// either side (RunOffsets), +-135 degrees together. All runs start at the same eye, so a wall
    /// hides the same in each: a tile is VISIBLE when any run marks it, HIDDEN when it lies in the
    /// cone of a run and no run marks it - also beyond the sweep's grid (17 rows, 16 columns to each
    /// side), where the original draws nothing at all (the order clamps its columns at 16 as well) - and left to
    /// the order (Visible) otherwise, which is only what lies behind the eye.
    ///
    /// THE ORDER ONLY IN THE ORIGINAL'S OWN CONE: the painter's order is the
    /// heading's, so it is sound only for the tiles the heading's own run draws. A tile only a side
    /// run draws is TRUE DEPTH - its sprites go by the real depth against the walls, as the
    /// Remastered path does (UWPainterOrder.hlsl, UWPainterSpriteVisibleTrue).
    /// </summary>
    public sealed class UWSweepMask
    {
        public const int Size = 64;

        public const byte Visible = 255;

        public const byte Hidden = 0;

        /// <summary>Drawn only by a side run: the real depth decides, not the order.</summary>
        public const byte TrueDepth = 128;

        /// <summary>Half the cone of one sweep, the original's edge rays (seg031_5B4).</summary>
        public const int ConeHalfAngle = 0x2040;

        /// <summary>The headings of the runs relative to the eye's.</summary>
        public static readonly int[] RunOffsets = { 0, -0x4000, 0x4000 };

        /// <summary>Per tile, y * 64 + x: Visible or Hidden.</summary>
        public readonly byte[] Mask = new byte[Size * Size];

        private readonly UWRenderSweep _sweep = new UWRenderSweep();

        private readonly bool[] _drawn = new bool[Size * Size];

        /// <summary>Drawn by the run at the heading itself.</summary>
        private readonly bool[] _drawnAhead = new bool[Size * Size];

        private readonly bool[] _inCone = new bool[Size * Size];

        /// <summary>The angle from the eye to every tile corner (65 by 65), once per build.</summary>
        private readonly int[] _cornerAngle = new int[(Size + 1) * (Size + 1)];

        private readonly bool[] _cornerAtEye = new bool[(Size + 1) * (Size + 1)];

        /// <summary>The mask for an eye at x/y (the original's units, tile &lt;&lt; 8 plus the fine
        /// position) looking along heading (0 north, clockwise, 16 bits).</summary>
        public void Build(UWLevel level, int x, int y, int heading)
        {
            Array.Clear(_drawn, 0, _drawn.Length);
            Array.Clear(_drawnAhead, 0, _drawnAhead.Length);
            Array.Clear(_inCone, 0, _inCone.Length);

            CornerAngles(x, y);

            foreach (int offset in RunOffsets)
                Run(level, x, y, (heading + offset) & 0xFFFF, offset == 0);

            // Every tile not drawn: in the cone of a run, the grid's reach or not.
            for (int at = 0; at < Mask.Length; at++)
            {
                if (_drawn[at] || _inCone[at])
                    continue;

                foreach (int offset in RunOffsets)
                {
                    if (TouchesCone(at % Size, at / Size, (heading + offset) & 0xFFFF))
                    {
                        _inCone[at] = true;
                        break;
                    }
                }
            }

            for (int at = 0; at < Mask.Length; at++)
            {
                Mask[at] = _drawnAhead[at] ? Visible
                    : _drawn[at] ? TrueDepth
                    : _inCone[at] ? Hidden
                    : Visible;
            }
        }

        private void Run(UWLevel level, int x, int y, int heading, bool ahead)
        {
            _sweep.Run(level, x, y, heading, null);

            int playerTile = _sweep.PlayerTileIndex;
            int playerX = playerTile % Size;
            int playerY = playerTile / Size;
            int aheadX;
            int aheadY;
            int rightX;
            int rightY;

            StepToAxes(_sweep.AheadStep, out aheadX, out aheadY);
            StepToAxes(_sweep.RightStep, out rightX, out rightY);

            for (int row = 0; row < UWRenderSweep.Rows; row++)
            {
                for (int column = -UWRenderSweep.HalfWidth; column <= UWRenderSweep.HalfWidth; column++)
                {
                    int tileX = playerX + (row * aheadX) + (column * rightX);
                    int tileY = playerY + (row * aheadY) + (column * rightY);

                    if (tileX < 0 || tileY < 0 || tileX >= Size || tileY >= Size)
                        continue;

                    int at = (tileY * Size) + tileX;

                    if (_sweep.IsDrawn(row, column))
                    {
                        _drawn[at] = true;
                        _drawnAhead[at] |= ahead;
                    }
                }
            }
        }

        /// <summary>The angle (0 north, clockwise, 16 bits) from the eye to every tile corner.</summary>
        private void CornerAngles(int eyeX, int eyeY)
        {
            for (int y = 0; y <= Size; y++)
            {
                for (int x = 0; x <= Size; x++)
                {
                    int at = (y * (Size + 1)) + x;
                    int dx = (x << 8) - eyeX;
                    int dy = (y << 8) - eyeY;

                    _cornerAtEye[at] = dx == 0 && dy == 0;
                    _cornerAngle[at] = _cornerAtEye[at] ? 0 : UWRounding.HalfToEven(Math.Atan2(dx, dy) * 0x8000 / Math.PI);
                }
            }
        }

        /// <summary>The tile index step of a sweep axis as a tile offset.</summary>
        private static void StepToAxes(int step, out int dx, out int dy)
        {
            dx = step == 1 ? 1 : step == -1 ? -1 : 0;
            dy = step == Size ? 1 : step == -Size ? -1 : 0;
        }

        /// <summary>Whether any part of the tile lies inside the cone of a run: the angles of its
        /// corners from the eye, relative to the run's heading, against +-ConeHalfAngle - a corner
        /// inside, or the corners on both sides of it with the tile in front.</summary>
        private bool TouchesCone(int tileX, int tileY, int heading)
        {
            int min = int.MaxValue;
            int max = int.MinValue;

            for (int corner = 0; corner < 4; corner++)
            {
                int cornerAt = ((tileY + (corner >> 1)) * (Size + 1)) + tileX + (corner & 1);

                if (_cornerAtEye[cornerAt])
                    return true;

                int delta = (short)(_cornerAngle[cornerAt] - heading);

                if (delta >= -ConeHalfAngle && delta <= ConeHalfAngle)
                    return true;

                min = Math.Min(min, delta);
                max = Math.Max(max, delta);
            }

            // A tile wider than the cone, straddling it in front; a spread over half a turn wraps
            // round behind the eye.
            return min < -ConeHalfAngle && max > ConeHalfAngle && max - min < 0x8000;
        }
    }
}
