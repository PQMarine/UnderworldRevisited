#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE RUNE BAG'S PAGE PER GAME: where each rune's picture lies on PANELS.GR 1, which rune or strip a point of the page
    /// takes. Both games' page is PANELS.GR 1, 79 x 112, and both games' mous_in_rune is the same arithmetic
    /// (UnderworldExhumed uw1 and uw2 RUNES.C): in the panel's mouse region, cells of 18 columns by 15 rows, the
    /// rune 20 - 4 * row + column with the rows counted up from 0x12 above the region's bottom, below that the
    /// clear strip. What differs is the picture, the runes' places on it, the mouse region and where the columns
    /// begin in it (the first game's from x 3, the second game's from 0). The classic frame (UWHudPanel,
    /// UWHudRunes) and the modern rune panel (UWModernRunePanel) read it from here.
    ///
    /// Coordinates are the page's pixels, x from its left, rows from its top.
    ///
    /// THE FIRST GAME's numbers are UWClassicLayout.RuneShelf (the region from BeginInventory). THE SECOND GAME's come
    /// from ShowRune and the panel's mouse region (UWClassicLayoutUw2.Runes, Statistics, Panel), the same numbers the
    /// classic page of UWGameScreenUw2 draws and clicks with.
    /// </summary>
    public sealed class UWRuneTabletGeometry
    {
        /// <summary>Runes to a row, for both games (ShowRune's rune &amp; 3, mous_in_rune's &lt;&lt; 2).</summary>
        public const int Columns = 4;

        /// <summary>The cells' and the pictures' pitch, for both games (mous_in_rune's 0x12 and 0xF).</summary>
        public const int PitchX = 0x12;

        public const int PitchY = 0xF;

        /// <summary>mous_in_rune's rows count from here above the region's bottom; below it lies the clear strip.</summary>
        public const int CellOriginY = 0x12;

        /// <summary>The tablet's picture is drawn with every pixel opaque (the second game's classic page: its clear button's dark
        /// frame would show through otherwise); the first game's keeps its clear pixels.</summary>
        public bool TabletOpaque { get; private set; }

        /// <summary>The page's picture, PANELS.GR 1 (UWTextures' panel sizes).</summary>
        public int PageWidth { get; private set; }

        public int PageHeight { get; private set; }

        /// <summary>Rune 0's picture, its top-left corner.</summary>
        public int FirstSlotLeft { get; private set; }

        public int FirstSlotTop { get; private set; }

        /// <summary>The panel's mouse region on the page, both ends included.</summary>
        public int HitLeft { get; private set; }

        public int HitRight { get; private set; }

        public int HitTop { get; private set; }

        public int HitBottom { get; private set; }

        /// <summary>Where mous_in_rune's columns begin in the region.</summary>
        public int CellOriginX { get; private set; }

        /// <summary>The strip under the cells that clears the shelf, all of it clickable as in the first game's original, both
        /// edge rows included.</summary>
        public int ClearTop { get; private set; }

        public int ClearBottom { get; private set; }

        /// <summary>A rune's picture on the page, its top-left corner - where both schemes draw it.</summary>
        public int SlotLeft(int rune)
        {
            return FirstSlotLeft + ((rune % Columns) * PitchX);
        }

        public int SlotTop(int rune)
        {
            return FirstSlotTop + ((rune / Columns) * PitchY);
        }

        /// <summary>
        /// WHICH RUNE A CLICK ON THE PAGE TAKES, in both schemes: x and row in the page's
        /// pixels; the rune when shown says it lies in the bag, else -1 - also off the region and on the clear
        /// strip (IsClearStrip, asked first by the callers).
        ///
        /// As mous_in_rune computes it: x and y from the region's bottom-left corner, column (x - CellOriginX) / 18,
        /// row from the bottom (y - 0x12) / 15, the rune 20 - 4 * row + column. So the cells are gapless, 18 x 15
        /// each, and every point of the region above the clear strip has its rune. What follows from the original's
        /// integer arithmetic is kept: the division rounds towards zero (C, as C#), so in the first game the first
        /// column also takes x 0 to 2 of the region (21 pixels wide); the region's last columns give column 4,
        /// which is the first rune of the row below, and below the bottom row "rune 24", whose bag bit the original
        /// reads past the bag (never set), so nothing.
        /// </summary>
        public int RuneCellAt(float x, float row, Func<int, bool> shown)
        {
            int flooredX = (int)Math.Floor(x);
            int flooredRow = (int)Math.Floor(row);

            if (flooredX < HitLeft || flooredX > HitRight || flooredRow < HitTop || flooredRow > HitBottom)
                return -1;

            // The region's own coordinates, y upwards from its bottom as the original's mouse.
            int regionX = flooredX - HitLeft;
            int regionY = HitBottom - flooredRow;

            if (regionY < CellOriginY)
                return -1;

            int column = (regionX - CellOriginX) / PitchX;
            int rowFromBottom = (regionY - CellOriginY) / PitchY;
            int bottomRowFirst = UWPlayerFile.RuneCount - Columns;
            int rune = bottomRowFirst - (rowFromBottom * Columns) + column;

            if (rune < 0 || rune >= UWPlayerFile.RuneCount)
                return -1;

            return shown(rune) ? rune : -1;
        }

        /// <summary>The clear strip at the page's bottom, both edge rows in.</summary>
        public bool IsClearStrip(float row)
        {
            return row >= ClearTop && row <= ClearBottom;
        }

        /// <summary>The measures for the data's game.</summary>
        public static UWRuneTabletGeometry Of(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).RuneTablet;
        }

        /// <summary>mous_in_rune's columns in the first game: (x - 3) / 18 (uw1 RUNES.C:127).</summary>
        private const int Uw1CellOriginX = 3;

        public static readonly UWRuneTabletGeometry Uw1 = new UWRuneTabletGeometry
        {
            TabletOpaque = false,
            PageWidth = UWTextures.PanelWidth,
            PageHeight = UWTextures.PanelHeight,
            FirstSlotLeft = UWClassicLayout.RuneShelf.SlotLeft,
            FirstSlotTop = UWClassicLayout.RuneShelf.SlotTop,
            HitLeft = UWClassicLayout.RuneShelf.HitLeft,
            HitRight = UWClassicLayout.RuneShelf.HitRight,
            HitTop = UWClassicLayout.RuneShelf.HitTop,
            HitBottom = UWClassicLayout.RuneShelf.HitBottom,
            CellOriginX = Uw1CellOriginX,
            ClearTop = UWClassicLayout.RuneShelf.ClearTop,
            ClearBottom = UWClassicLayout.RuneShelf.ClearBottom
        };

        /// <summary>The page's top row on the second game's screen, rows from the top (show at y 0xC0).</summary>
        private const int Uw2PageTop = UWClassicLayoutUw2.Panel.Top;

        /// <summary>
        /// The second game: rune 0 where ShowRune draws it (x 0xF1, top y 0xBC, uw2 RUNES.C:65), the region
        /// input_addmouse(0xF0, 0x51, 0x13B, 0xBE) of BeginInventory (uw2 INVPANEL.C:138), the columns from the
        /// region's left (x / 0x12, uw2 RUNES.C:104), the clear strip its rows y &lt; 0x12 (RUNES.C:101).
        /// </summary>
        public static readonly UWRuneTabletGeometry Uw2 = new UWRuneTabletGeometry
        {
            TabletOpaque = true,
            PageWidth = UWTextures.Uw2PanelWidth,
            PageHeight = UWTextures.Uw2PanelHeight,
            FirstSlotLeft = UWClassicLayoutUw2.Runes.Left - UWClassicLayoutUw2.Panel.Left,
            FirstSlotTop = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Runes.TopY) - Uw2PageTop,
            HitLeft = UWClassicLayoutUw2.Statistics.Left - UWClassicLayoutUw2.Panel.Left,
            HitRight = UWClassicLayoutUw2.Statistics.AreaRight - UWClassicLayoutUw2.Panel.Left,
            HitTop = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Statistics.AreaTopY) - Uw2PageTop,
            HitBottom = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Statistics.AreaBottomY) - Uw2PageTop,
            CellOriginX = 0,
            ClearTop = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Statistics.AreaBottomY) - Uw2PageTop - UWClassicLayoutUw2.Runes.ClearStrip + 1,
            ClearBottom = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Statistics.AreaBottomY) - Uw2PageTop
        };
    }
}
