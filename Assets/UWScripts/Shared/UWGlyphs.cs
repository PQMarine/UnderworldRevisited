using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// INPUT GLYPHS: Kenney's "Input Prompts Pixel" (CC0, ThirdParty/Kenney), 16 by 16 pixel art that
    /// suits the game. The whole sheet is kept as PNG bytes in Resources/UWGlyphs
    /// and cut here, so no texture import can blur or compress it; a glyph is drawn enlarged by whole
    /// pixels. THE PLAYSTATION SHAPES come in two halves on two tiles each (likely for Sony's mark) and
    /// are laid over each other here, as the sheet means them.
    /// </summary>
    public static class UWGlyphs
    {
        private const string SheetName = "UWGlyphs/KenneyInputPromptsPixel";

        private const int TileSize = 16;

        /// <summary>The sheet's tiles per row (34 by 24, no spacing in the packed sheet).</summary>
        private const int SheetColumns = 34;

        /// <summary>The mouse with its right button lit.</summary>
        public const int MouseRightTile = 78;

        /// <summary>The sticks with all four directions, and pressed (the L and R on them suit every style).</summary>
        public const int LeftStickTile = 219;

        public const int RightStickTile = 287;

        /// <summary>The sticks with up and down only (a list's scrolling).</summary>
        public const int LeftStickVerticalTile = 218;

        public const int RightStickVerticalTile = 286;

        /// <summary>The d-pad up and down, left and right together.</summary>
        public const int DpadVerticalTile = 40;

        public const int DpadHorizontalTile = 39;

        /// <summary>The orange double arrows: left-right, up-down and four ways (the layout editor's
        /// pointers; up-down for the message box's lines).</summary>
        public const int ArrowLeftRightTile = 611;

        public const int ArrowUpDownTile = 645;

        public const int ArrowFourWaysTile = 679;

        /// <summary>The tiles of the gamepad's controls per style (UWGamepad.ButtonStyleEnum), in the order
        /// of the controls by place (UWBindingInfo.PadControlIndex, the one list); several tiles are laid
        /// over each other. Nintendo's face buttons are swapped against the place.</summary>
        private static readonly int[][][] s_tiles =
        {
            // Xbox: the coloured A B X Y, LB RB LT RT, the stick presses, Menu and View, the d-pad.
            new[]
            {
                new[] { 4 }, new[] { 5 }, new[] { 6 }, new[] { 7 }, new[] { 553 }, new[] { 554 },
                new[] { 555 }, new[] { 556 }, new[] { 220 }, new[] { 288 }, new[] { 617 }, new[] { 616 },
                new[] { 35 }, new[] { 37 }, new[] { 38 }, new[] { 36 }
            },
            // PlayStation: cross, circle, square, triangle in halves; L1 R1 L2 R2; Options, Share.
            new[]
            {
                new[] { 567, 568 }, new[] { 563, 564 }, new[] { 565, 566 }, new[] { 561, 562 }, new[] { 631 }, new[] { 632 },
                new[] { 629 }, new[] { 630 }, new[] { 220 }, new[] { 288 }, new[] { 617 }, new[] { 618 },
                new[] { 35 }, new[] { 37 }, new[] { 38 }, new[] { 36 }
            },
            // Nintendo: B A Y X by place; L R ZL ZR; + and -.
            new[]
            {
                new[] { 14 }, new[] { 13 }, new[] { 16 }, new[] { 15 }, new[] { 627 }, new[] { 628 },
                new[] { 625 }, new[] { 626 }, new[] { 220 }, new[] { 288 }, new[] { 685 }, new[] { 684 },
                new[] { 35 }, new[] { 37 }, new[] { 38 }, new[] { 36 }
            },
            // Steam Deck: the one-coloured A B X Y at Xbox's places; the rounded L1 R1 and L2 R2 of the
            // second set (the first is PlayStation's); Menu and View as Xbox's, the Deck prints the same.
            new[]
            {
                new[] { 13 }, new[] { 14 }, new[] { 15 }, new[] { 16 }, new[] { 635 }, new[] { 636 },
                new[] { 633 }, new[] { 634 }, new[] { 220 }, new[] { 288 }, new[] { 617 }, new[] { 616 },
                new[] { 35 }, new[] { 37 }, new[] { 38 }, new[] { 36 }
            }
        };

        private static Texture2D s_sheet;

        private static bool s_sheetTried;

        private static readonly Dictionary<string, Texture2D> s_cache = new Dictionary<string, Texture2D>();

        /// <summary>The mouse's right button (the game menu's pointer option).</summary>
        public static Texture2D MouseRight => Tiles(MouseRightTile);

        /// <summary>A binding path's glyph in a button style ("&lt;Gamepad&gt;/buttonSouth" is
        /// A, the cross or B), null for a control without one.</summary>
        public static Texture2D ForPath(string path, UWGamepad.ButtonStyleEnum style)
        {
            int at = UWBindingInfo.PadControlIndex(path);

            return at < 0 ? null : Tiles(s_tiles[(int)style][at]);
        }

        /// <summary>Tiles laid over each other, twice their size with sharp pixels; null if the sheet
        /// is missing.</summary>
        public static Texture2D Tiles(params int[] tiles)
        {
            if (tiles == null || tiles.Length == 0)
                return null;

            string key = string.Join(",", tiles);

            if (s_cache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            Texture2D glyph = Build(tiles, key, false, 2);

            if (glyph != null)
                s_cache[key] = glyph;

            return glyph;
        }

        /// <summary>A tile as a mouse pointer at scale times its size (as the game's own pointers,
        /// UWGameUI), readable as Cursor.SetCursor needs it; null if the sheet is missing.</summary>
        public static Texture2D Pointer(int tile, int scale)
        {
            string key = "pointer " + tile + " x" + scale;

            if (s_cache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            Texture2D pointer = Build(new[] { tile }, key, true, Mathf.Max(1, scale));

            if (pointer != null)
                s_cache[key] = pointer;

            return pointer;
        }

        private static Texture2D Build(int[] tiles, string key, bool readable, int scale)
        {
            Texture2D sheet = Sheet();

            if (sheet == null)
                return null;

            int size = TileSize * scale;
            Color32[] sheetPixels = sheet.GetPixels32();
            Color32[] glyphPixels = new Color32[size * size];

            foreach (int tile in tiles)
            {
                // The sheet is read bottom up; its tiles are numbered from the top left.
                int left = (tile % SheetColumns) * TileSize;
                int bottom = sheet.height - ((tile / SheetColumns) + 1) * TileSize;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color32 pixel = sheetPixels[((bottom + (y / scale)) * sheet.width) + left + (x / scale)];

                        if (pixel.a > 0)
                            glyphPixels[(y * size) + x] = pixel;
                    }
                }
            }

            Texture2D glyph = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UWGlyphs " + key,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            glyph.SetPixels32(glyphPixels);
            glyph.Apply(false, !readable);

            return glyph;
        }

        private static Texture2D Sheet()
        {
            if (s_sheet != null || s_sheetTried)
                return s_sheet;

            s_sheetTried = true;

            TextAsset bytes = Resources.Load<TextAsset>(SheetName);

            if (bytes == null)
                return null;

            Texture2D sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!sheet.LoadImage(bytes.bytes))
            {
                Object.Destroy(sheet);
                return null;
            }

            s_sheet = sheet;

            return s_sheet;
        }
    }
}
