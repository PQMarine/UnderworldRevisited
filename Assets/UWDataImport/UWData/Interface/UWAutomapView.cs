#nullable enable

using System;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE MAP SHOWS: the discovered tiles of a level as
    /// UW.EXE paints them (UWAutomapPainter) in the parchment's palette, the player's mark, and
    /// where the tiles and the character sit on the 320x200 map screen. ONE source for the
    /// classic map (UWHudMap, also the modern scheme's big map), the help window's map tab and
    /// the modern minimap. The picture is made here, without an engine
    /// type; the Unity side (UWAutomapPictures) only uploads the bytes.
    ///
    /// The buffer is RGBA bytes, BlockSize by BlockSize, the BOTTOM row first - as a texture
    /// upload wants it and as the tiles' rows count (row 0 is the south edge) - and 0,0,0,0 where
    /// the parchment stays as it is.
    /// </summary>
    public static class UWAutomapView
    {
        /// <summary>Three pixels a tile (UWClassicLayout.Map, ovr092_48B).</summary>
        public const int TileSize = UWClassicLayout.Map.TileSize;

        public const int TilesPerAxis = UWWorldScale.TilesPerAxis;

        /// <summary>The side of the tiles' block in pixels.</summary>
        public const int BlockSize = TilesPerAxis * TileSize;

        /// <summary>The block's top-left corner on the 320x200 map screen, y from the top.</summary>
        public const int BlockLeft = UWClassicLayout.Map.CellLeft;

        public const int BlockTop = UWClassicLayout.Map.TilesTop;

        public const int BufferLength = BlockSize * BlockSize * UWUploadPixels.BytesPerPixel;

        /// <summary>
        /// ROLLED ONCE: the original rolls each pixel's small colour step anew
        /// on every drawing, but the help window's map tab redraws the tiles every half second, and a
        /// fresh roll each time made the parchment shimmer. So each random value is a hash of the
        /// pixel, the level, what it is drawn for and a seed taken once per run: random-looking, but
        /// the same on every redraw and every opening of the map. The drawing itself is
        /// UWAutomapPainter's, after UW.EXE.
        /// </summary>
        public static int Random(uint seed, int levelIndex, int x, int y, UWAutomapPainter.RandomUse use)
        {
            unchecked
            {
                uint hash = seed ^ ((uint)(levelIndex + 1) * 83492791u) ^ ((uint)x * 73856093u)
                    ^ ((uint)y * 19349663u) ^ ((uint)((int)use + 1) * 2246822519u);

                hash ^= hash >> 13;
                hash *= 0x5BD1E995u;
                hash ^= hash >> 15;

                return (int)(hash & 0x7FFF);
            }
        }

        /// <summary>
        /// The level's map into rgba (cleared first): the discovered tiles of level (null draws none) and - when
        /// mark - the character's mark on tile markX/markY. The caller decides mark: only on
        /// the level the character really stands on, and the modern minimap leaves it out, its arrow
        /// says it. Levels 10 to 99 have no automap, only notes - the
        /// parchment then stays empty (the mark is still drawn when asked for).
        /// </summary>
        public static void Compose(byte[] rgba, UWGameData data, UWLevel level, int levelIndex, uint seed, UWColourFilter? filter,
            bool mark, int markX, int markY)
        {
            Array.Clear(rgba, 0, rgba.Length);

            UWTexture parchment;

            if (data != null && level != null && level.AutomapTiles != null
                && data.Textures.BitmapFiles.TryGetValue(UWTexture.TextureTypes.BLNKMAP, out parchment) && parchment.HasPixels
                && parchment.PaletteIndices.Length >= UWAutomapPainter.ScreenWidth * UWAutomapPainter.ScreenHeight)
            {
                PaintTiles(rgba, parchment.PaletteIndices, parchment.Palettes.GetPalette(parchment.MainPaletteIndex),
                    level.AutomapTiles, (x, y, use) => Random(seed, levelIndex, x, y, use), filter,
                    data.Profile.Game);
            }

            if (!mark)
                return;

            if (!DrawPlayerMark(rgba, markX, markY, data))
                DrawHandMadeMark(rgba, markX, markY);
        }

        /// <summary>
        /// The discovered tiles as pixels, painted as UW.EXE paints them (UWAutomapPainter, after ovr092):
        /// on the parchment's palette indices, each pixel the parchment plus a small random step, borders
        /// only outside the sides whose neighbour is not a discovered tile, a diagonal bordered on its
        /// open half's two sides only.
        ///
        /// A pixel the painting left at the parchment's own index stays clear, so the parchment
        /// shows through; every other one takes its palette colour through the colour help, opaque.
        /// </summary>
        public static void PaintTiles(byte[] rgba, byte[] parchment, UWPalette palette, byte[] automap,
            Func<int, int, UWAutomapPainter.RandomUse, int> random, UWColourFilter? filter, UWGame game)
        {
            byte[] screen = (byte[])parchment.Clone();

            UWAutomapPainter.Paint(screen, automap, random, game);

            UWColourFilter? active = filter != null && filter.IsActive ? filter : null;

            for (int y = 0; y < BlockSize; y++)
            {
                // The painter's screen is stored from the top, its y counts from the bottom.
                int row = (UWAutomapPainter.ScreenHeight - 1 - (y + UWAutomapPainter.CellBottom)) * UWAutomapPainter.ScreenWidth;

                for (int x = 0; x < BlockSize; x++)
                {
                    int at = row + x + UWAutomapPainter.CellLeft;
                    byte index = screen[at];

                    if (index == parchment[at])
                        continue;

                    UWColor32 colour = palette.GetUWColor(index);
                    byte red = colour.R;
                    byte green = colour.G;
                    byte blue = colour.B;

                    if (active != null)
                        active.Apply(ref red, ref green, ref blue);

                    SetPixel(rgba, x, y, red, green, blue);
                }
            }
        }

        /// <summary>
        /// THE ORIGINAL'S OWN PICTURE: ovr092_F66 draws the mark through seg009_265 with graphic 0x103F, which is
        /// BUTTONS.GR image 0x3F (0x1000 + n counts from the file after ANIMO.GR, loaded at
        /// ovr115_8B3). It is 8 by 5: a small gold dagger in the first three columns - point
        /// at the top, a guard of three shades of gold, grey blade below - and its dark blue
        /// shadow falling to the right. Index 0 is clear. The dagger's column sits on the tile's
        /// middle column and its lowest pixel on the tile's lowest row, where the hand-drawn mark
        /// has them; the picture replaces its colours and shadow.
        ///
        /// False when the picture or the palette is missing (then DrawHandMadeMark).
        /// </summary>
        public static bool DrawPlayerMark(byte[] rgba, int tileX, int tileY, UWGameData? data)
        {
            UWTexture? mark = data != null
                ? data.Textures.GetTextureByType(UWTexture.TextureTypes.BUTTONS, UWClassicLayout.Map.PlayerMarkImage)
                : null;

            if (data == null || mark == null || mark.Width <= 0 || mark.Height <= 0)
                return false;

            byte[]? indices = mark.GetMainPaletteIndices();

            if (indices == null || indices.Length < mark.Width * mark.Height)
                return false;

            // IN THE MAP'S PALETTE, not the game's: ovr092_F66 switches to palette 1 for the whole map
            // screen, the parchment's palette, and the same indices are brown and dull gold there.
            UWPalette palette = data.Palettes.GetPalette(UWClassicLayout.Map.Palette);

            if (palette == null)
                return false;

            DrawMarkPicture(rgba, tileX, tileY, indices, mark.Width, mark.Height, palette);

            return true;
        }

        /// <summary>The mark's picture (palette indices, rows top down, 0 clear) on the tile, in
        /// the palette's colours as they are - the colour help is not applied to it.</summary>
        public static void DrawMarkPicture(byte[] rgba, int tileX, int tileY, byte[] indices, int width, int height,
            UWPalette palette)
        {
            int left = (tileX * TileSize) + (TileSize / 2) - UWClassicLayout.Map.PlayerMarkDaggerColumn;
            int bottom = tileY * TileSize;

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int at = (row * width) + column;

                    if (indices[at] == 0)
                        continue;

                    byte[] rgb = palette.GetRGB(indices[at]);

                    // The picture's first row is its top; the map counts from the bottom.
                    SetPixel(rgba, left + column, bottom + (height - 1 - row), rgb[0], rgb[1], rgb[2]);
                }
            }
        }

        /// <summary>
        /// The marker on the own tile when BUTTONS.GR does not hold the original's picture.
        ///
        /// A small gold cross with a dark shadow and two grey pixels below it (a small dagger),
        /// drawn by hand after the original. The original's picture is the one in DrawPlayerMark.
        /// </summary>
        public static void DrawHandMadeMark(byte[] rgba, int tileX, int tileY)
        {
            // Gold with a dark shadow offset by one pixel - that is how it looks in the original.
            UWColor32 mark = new UWColor32(230, 180, 60, 255);
            UWColor32 shadow = new UWColor32(40, 25, 15, 255);

            // Below the golden part sit two grey pixels, light and a bit darker - which gives the
            // impression of a small dagger.
            UWColor32 lightGrey = new UWColor32(200, 200, 205, 255);
            UWColor32 darkGrey = new UWColor32(140, 140, 145, 255);

            int left = tileX * TileSize;
            int middle = TileSize / 2;

            // The two grey pixels attach at the bottom - so that the marker still sits on its
            // tile, the golden part and its shadow move up by two pixels.
            int bottom = (tileY * TileSize) + 2;

            // The shadow lies offset one pixel to the right and down and reaches as far
            // as the marker itself, so down below the grey pixels.
            for (int at = 0; at < TileSize; at++)
            {
                SetPixel(rgba, left + at + 1, bottom + middle - 1, shadow);
                SetPixel(rgba, left + middle + 1, bottom + at - 1, shadow);
            }

            SetPixel(rgba, left + middle + 1, bottom - 2, shadow);
            SetPixel(rgba, left + middle + 1, bottom - 3, shadow);

            for (int at = 0; at < TileSize; at++)
            {
                SetPixel(rgba, left + at, bottom + middle, mark);
                SetPixel(rgba, left + middle, bottom + at, mark);
            }

            SetPixel(rgba, left + middle, bottom - 1, lightGrey);
            SetPixel(rgba, left + middle, bottom - 2, darkGrey);
        }

        /// <summary>The middle of tile tileX/tileY on the 320x200 map screen, y from the TOP
        /// (the tiles' rows count from the bottom, row 0 is the south edge).</summary>
        public static void PlayerPixel(int tileX, int tileY, out float x, out float y)
        {
            x = BlockLeft + (tileX * TileSize) + (TileSize / 2f);
            y = BlockTop + ((TilesPerAxis - tileY) * TileSize) - (TileSize / 2f);
        }

        /// <summary>Sets a pixel, provided it lies on the block. The player mark can reach
        /// beyond the tile edge and fall out at the map edge.</summary>
        private static void SetPixel(byte[] rgba, int x, int y, byte red, byte green, byte blue)
        {
            if (x < 0 || y < 0 || x >= BlockSize || y >= BlockSize)
                return;

            int at = ((y * BlockSize) + x) * UWUploadPixels.BytesPerPixel;

            rgba[at] = red;
            rgba[at + 1] = green;
            rgba[at + 2] = blue;
            rgba[at + 3] = 255;
        }

        private static void SetPixel(byte[] rgba, int x, int y, UWColor32 colour)
        {
            SetPixel(rgba, x, y, colour.R, colour.G, colour.B);
        }
    }
}
