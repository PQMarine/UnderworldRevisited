#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A spot in the level in the original's units: the tile, the eighth of a tile within it on each
    /// axis (0 to 7, as an object's xpos and ypos) and a height in zpos steps. IUWPlayerAvatar hands the
    /// player's position out as spots, so the rules see one shape.
    ///
    /// ZPos is not clamped here: whoever makes a spot says which height it means (the floor under
    /// a point, the feet) and whether it clamps (see IUWPlayerAvatar).
    /// </summary>
    public readonly struct UWSpot : IEquatable<UWSpot>
    {
        /// <summary>No spot: tile -1/-1, as the trap host answered for the player's tile without a
        /// camera.</summary>
        public static readonly UWSpot Nowhere = new UWSpot(new UWTilePos(-1, -1), 0, 0, 0);

        public readonly UWTilePos Tile;

        /// <summary>The eighth within the tile towards the east, 0 to 7.</summary>
        public readonly int FineX;

        /// <summary>The eighth within the tile towards the north, 0 to 7.</summary>
        public readonly int FineY;

        /// <summary>The height in zpos steps (0 to 127 inside the level).</summary>
        public readonly int ZPos;

        public UWSpot(UWTilePos tile, int fineX, int fineY, int zPos)
        {
            Tile = tile;
            FineX = fineX & 7;
            FineY = fineY & 7;
            ZPos = zPos;
        }

        /// <summary>A spot from absolute eighths (tile times eight plus the fine position), the unit
        /// the original measures reach and closeness in.</summary>
        public static UWSpot FromEighths(int eighthsX, int eighthsY, int zPos)
        {
            return new UWSpot(new UWTilePos(eighthsX >> 3, eighthsY >> 3), eighthsX & 7, eighthsY & 7, zPos);
        }

        /// <summary>Whether the spot lies on the map - false for Nowhere.</summary>
        public bool IsOnMap => Tile.IsOnMap;

        /// <summary>Tile times eight plus the fine position, towards the east.</summary>
        public int EighthsX => (Tile.X << 3) + FineX;

        /// <summary>Tile times eight plus the fine position, towards the north.</summary>
        public int EighthsY => (Tile.Y << 3) + FineY;

        /// <summary>The height as a creature record keeps it, zpos &gt;&gt; 3.</summary>
        public int FloorLevel => ZPos >> 3;

        public static bool operator ==(UWSpot a, UWSpot b)
        {
            return a.Tile == b.Tile && a.FineX == b.FineX && a.FineY == b.FineY && a.ZPos == b.ZPos;
        }

        public static bool operator !=(UWSpot a, UWSpot b)
        {
            return !(a == b);
        }

        public bool Equals(UWSpot other)
        {
            return this == other;
        }

        public override bool Equals(object other)
        {
            return other is UWSpot spot && this == spot;
        }

        public override int GetHashCode()
        {
            return (((Tile.GetHashCode() * 397) ^ (FineX << 3) ^ FineY) * 397) ^ ZPos;
        }

        public override string ToString()
        {
            return Tile + " at " + FineX + "/" + FineY + " z " + ZPos;
        }
    }
}
