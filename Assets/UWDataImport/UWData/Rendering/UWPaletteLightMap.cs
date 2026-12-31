#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PALETTE RENDERER'S LIGHT SOURCES as a map of shade levels. Not the original's: in UW1 all light comes from
    /// the player, a wall torch or a campfire lights nothing. Off unless the player turns it on.
    ///
    /// A SOURCE IS LIT LIKE THE PLAYER: it has a light level (0 to 7) and its light falls off by
    /// the same SHADES.DAT table as the player's own (UWShades.GetShadeTable), measured in tiles
    /// from the source - a campfire behaves as if someone stood there with a lantern. The level
    /// of a light level between two rows (a flickering fire) is interpolated between them, as the
    /// distance between two whole tiles is.
    ///
    /// WALLS CAST SHADOWS: a point only takes a source's light when the straight line from the
    /// source to it crosses no solid tile (diagonal tiles count as open).
    ///
    /// THE MAP: TexelsPerTile texels a tile, 64 tiles a side; a texel holds the lowest (brightest)
    /// level any source gives it, times 16 (255 = no light). Tile i spans i - 0.5 to i + 0.5 in
    /// tile coordinates, as the world's tile centres lie at tile * TileSize.
    ///
    /// The view distance is not touched here: the shader takes these levels only within the
    /// player's own view distance, so a source does not show more than the original allows.
    /// </summary>
    public sealed class UWPaletteLightMap
    {
        public const int TexelsPerTile = 4;

        public const int Size = UWWorldScale.TilesPerAxis * TexelsPerTile;

        /// <summary>A texel's value for "no light from a source".</summary>
        public const byte Dark = 255;

        /// <summary>The highest shade level; a source's light ends where its table reaches it.
        /// </summary>
        public const int MaxLevel = 15;

        /// <summary>A light source: where (tile coordinates, the tile centre at whole numbers),
        /// its light level, and whether it changes from frame to frame (flicker, a moving
        /// creature) - those are not kept in the static part.</summary>
        public struct Source
        {
            public float X;

            public float Y;

            public float LightLevel;

            /// <summary>Levels added to the table's at every distance - a dull light with the same
            /// fall-off (lava makes only a dull light).</summary>
            public float Dim;

            public bool Changing;
        }

        /// <summary>The map, Size * Size, row y * Size + x.</summary>
        public readonly byte[] Map = new byte[Size * Size];

        private readonly byte[] _static = new byte[Size * Size];

        private readonly bool[] _solid = new bool[UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis];

        private readonly byte[][] _tables = new byte[UWShades.EntryCount][];

        private bool _ready;

        /// <summary>Takes the level's walls and the shade tables; the map starts dark.</summary>
        public void SetLevel(UWLevel? level, UWShades? shades)
        {
            _ready = level != null && shades != null && shades.IsLoaded;

            for (int at = 0; at < _solid.Length; at++)
            {
                UWTile? tile = _ready && level != null ? level.TileData[at] : null;

                _solid[at] = tile == null || tile.TileType == UWTile.TileTypeEnum.solid;
            }

            for (int shadeLevel = 0; shadeLevel < _tables.Length; shadeLevel++)
                _tables[shadeLevel] = (_ready ? shades?.GetShadeTable(shadeLevel) : null) ?? Array.Empty<byte>();

            for (int at = 0; at < _static.Length; at++)
                _static[at] = Dark;

            Array.Copy(_static, Map, Map.Length);
        }

        /// <summary>The steady sources (lava, a torch on the wall): drawn once into the static
        /// part.</summary>
        public void BuildStatic(IList<Source> sources)
        {
            for (int at = 0; at < _static.Length; at++)
                _static[at] = Dark;

            if (!_ready)
                return;

            foreach (Source source in sources)
            {
                if (!source.Changing)
                    Draw(_static, source);
            }
        }

        /// <summary>The map for this frame: the static part and the changing sources on top.
        /// </summary>
        public void Compose(IList<Source> sources)
        {
            Array.Copy(_static, Map, Map.Length);

            if (!_ready)
                return;

            foreach (Source source in sources)
            {
                if (source.Changing)
                    Draw(Map, source);
            }
        }

        /// <summary>The shade level a source of this light level gives at this tile distance,
        /// interpolated between the table's whole distances and its two neighbouring rows.
        /// </summary>
        public float LevelAt(float lightLevel, float distance)
        {
            if (!_ready)
                return MaxLevel;

            float light = Math.Max(0f, Math.Min(UWShades.EntryCount - 1, lightLevel));
            int low = (int)Math.Floor(light);
            int high = Math.Min(low + 1, UWShades.EntryCount - 1);
            float mix = light - low;

            return RowLevel(_tables[low], distance) * (1f - mix) + (RowLevel(_tables[high], distance) * mix);
        }

        private static float RowLevel(byte[] table, float distance)
        {
            if (table == null)
                return MaxLevel;

            float clamped = Math.Max(0f, Math.Min(UWShades.ShadeTableLength - 1, distance));
            int low = (int)Math.Floor(clamped);
            int high = Math.Min(low + 1, UWShades.ShadeTableLength - 1);
            float mix = clamped - low;

            return (table[low] * (1f - mix)) + (table[high] * mix);
        }

        /// <summary>How far a source of this light level reaches, in tiles: where its table
        /// first reaches the highest level.</summary>
        public float Reach(float lightLevel, float dim = 0f)
        {
            for (int distance = 0; distance < UWShades.ShadeTableLength; distance++)
            {
                if (LevelAt(lightLevel, distance) + dim >= MaxLevel - 0.01f)
                    return distance;
            }

            return UWShades.ShadeTableLength;
        }

        private void Draw(byte[] map, Source source)
        {
            float reach = Reach(source.LightLevel, source.Dim);

            if (reach <= 0f)
                return;

            // The texels whose centres lie within the reach.
            int fromX = Math.Max(0, (int)Math.Floor((source.X - reach + 0.5f) * TexelsPerTile));
            int toX = Math.Min(Size - 1, (int)Math.Ceiling((source.X + reach + 0.5f) * TexelsPerTile));
            int fromY = Math.Max(0, (int)Math.Floor((source.Y - reach + 0.5f) * TexelsPerTile));
            int toY = Math.Min(Size - 1, (int)Math.Ceiling((source.Y + reach + 0.5f) * TexelsPerTile));

            for (int y = fromY; y <= toY; y++)
            {
                float centreY = ((y + 0.5f) / TexelsPerTile) - 0.5f;

                for (int x = fromX; x <= toX; x++)
                {
                    float centreX = ((x + 0.5f) / TexelsPerTile) - 0.5f;
                    float dx = centreX - source.X;
                    float dy = centreY - source.Y;
                    float distance = (float)Math.Sqrt((dx * dx) + (dy * dy));

                    if (distance >= reach)
                        continue;

                    int at = (y * Size) + x;
                    float level = LevelAt(source.LightLevel, distance) + source.Dim;
                    int value = UWRounding.HalfToEven(level * 16f);

                    if (value >= map[at] || !Seen(source.X, source.Y, centreX, centreY))
                        continue;

                    map[at] = (byte)Math.Max(0, Math.Min(Dark, value));
                }
            }
        }

        /// <summary>Whether the straight line between two points in tile coordinates crosses
        /// no solid tile - a walk through the tiles it passes (the end tile itself included, so a
        /// texel inside a wall stays dark).</summary>
        private bool Seen(float fromX, float fromY, float toX, float toY)
        {
            // In grid coordinates a tile spans whole numbers: tile i from i to i + 1.
            float x = fromX + 0.5f;
            float y = fromY + 0.5f;
            float endX = toX + 0.5f;
            float endY = toY + 0.5f;
            int tileX = (int)Math.Floor(x);
            int tileY = (int)Math.Floor(y);
            int endTileX = (int)Math.Floor(endX);
            int endTileY = (int)Math.Floor(endY);
            float dx = endX - x;
            float dy = endY - y;
            int stepX = dx > 0f ? 1 : -1;
            int stepY = dy > 0f ? 1 : -1;
            float deltaX = dx != 0f ? Math.Abs(1f / dx) : float.MaxValue;
            float deltaY = dy != 0f ? Math.Abs(1f / dy) : float.MaxValue;
            float nextX = dx != 0f ? (stepX > 0 ? (tileX + 1 - x) : (x - tileX)) * deltaX : float.MaxValue;
            float nextY = dy != 0f ? (stepY > 0 ? (tileY + 1 - y) : (y - tileY)) * deltaY : float.MaxValue;

            for (int guard = 0; guard < 64; guard++)
            {
                if (IsSolid(tileX, tileY) && !(tileX == (int)Math.Floor(x) && tileY == (int)Math.Floor(y)))
                    return false;

                if (tileX == endTileX && tileY == endTileY)
                    return true;

                if (nextX < nextY)
                {
                    nextX += deltaX;
                    tileX += stepX;
                }
                else
                {
                    nextY += deltaY;
                    tileY += stepY;
                }
            }

            return true;
        }

        private bool IsSolid(int x, int y)
        {
            UWTilePos tile = new UWTilePos(x, y);

            return !tile.IsOnMap || _solid[tile.Index];
        }
    }
}
