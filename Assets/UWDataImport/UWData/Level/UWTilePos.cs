#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A tile on the map: X to the east, Y to the north, as the original counts them. Stands in
    /// for Unity's Vector2Int for tile coordinates, so the
    /// rules can pass tiles around without an engine type. Pixel sizes keep their engine types.
    /// </summary>
    public readonly struct UWTilePos : IEquatable<UWTilePos>
    {
        public readonly int X;

        public readonly int Y;

        public UWTilePos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Whether the tile lies on the map.</summary>
        public bool IsOnMap
        {
            get
            {
                return X >= 0 && Y >= 0 && X < UWWorldScale.TilesPerAxis && Y < UWWorldScale.TilesPerAxis;
            }
        }

        /// <summary>Index into a level's tile array (row by row, Y then X).</summary>
        public int Index
        {
            get { return (Y * UWWorldScale.TilesPerAxis) + X; }
        }

        public static UWTilePos operator +(UWTilePos a, UWTilePos b)
        {
            return new UWTilePos(a.X + b.X, a.Y + b.Y);
        }

        public static UWTilePos operator -(UWTilePos a, UWTilePos b)
        {
            return new UWTilePos(a.X - b.X, a.Y - b.Y);
        }

        public static UWTilePos operator *(UWTilePos a, int factor)
        {
            return new UWTilePos(a.X * factor, a.Y * factor);
        }

        public static bool operator ==(UWTilePos a, UWTilePos b)
        {
            return a.X == b.X && a.Y == b.Y;
        }

        public static bool operator !=(UWTilePos a, UWTilePos b)
        {
            return !(a == b);
        }

        public bool Equals(UWTilePos other)
        {
            return this == other;
        }

        public override bool Equals(object other)
        {
            return other is UWTilePos tile && this == tile;
        }

        public override int GetHashCode()
        {
            return (X * 397) ^ Y;
        }

        public override string ToString()
        {
            return X + "/" + Y;
        }
    }
}
