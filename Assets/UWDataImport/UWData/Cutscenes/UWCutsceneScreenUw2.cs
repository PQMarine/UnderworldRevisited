#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CUTSCENE SCREEN, engine-free (UW2 plan phase 5 part C): what the VGA held while uw2 gfx/CUTS.C
    /// played, as palette indices, and the palette the DAC showed.
    ///
    /// THE VIRTUAL SCREEN (virtual_screen, VIDMODE's _2977): a picture w by h larger than the screen, of which the part
    /// above the split shows, from the focus on (vscreen_focus). Below the split the VGA's line compare shows memory of
    /// its own, which does not scroll: the subtitle bar. Without a split the whole screen is the virtual one. The plain
    /// screen is the virtual screen 320 by 200 with the focus at 0, 199.
    ///
    /// COORDINATES as the scripts give them: x from the left, y counted UP from the bottom (199 is the top row of a
    /// 200-row screen); focus(x, y) puts the virtual screen's point (x, y) at the top left of the view, so its row
    /// (h - 1 - y) is the view's first. Everything is kept top-down inside.
    ///
    /// WHAT DRAWS WHERE: an LBACK picture into the virtual screen at its own place (lback_vscreen); an LPF record and the
    /// subtitles at the screen's place (show and draw_rsd at st-&gt;x + (focus_x &amp; 3), st-&gt;y: the view's first pixel), so
    /// above the split into the virtual screen where the view is, below it into the bar.
    /// </summary>
    public sealed class UWCutsceneScreenUw2
    {
        public const int ScreenWidth = 320;

        public const int ScreenHeight = 200;

        /// <summary>The palette, 256 entries of red, green and blue, 6 bits each as the DAC took them.</summary>
        public const int PaletteBytes = 0x300;

        /// <summary>No split (999 in the scripts, -1 in the original's globals).</summary>
        public const int NoSplit = -1;

        public int VirtualWidth { get; private set; } = ScreenWidth;

        public int VirtualHeight { get; private set; } = ScreenHeight;

        /// <summary>The virtual screen's pixels, top-down.</summary>
        private byte[] _virtual = new byte[ScreenWidth * ScreenHeight];

        /// <summary>The split the VGA was given (virtual_screen's third argument): NoSplit, or the bottom-up row the bar
        /// ends at - the bar is the bottom Split + 1 rows.</summary>
        public int VgaSplit { get; private set; } = NoSplit;

        /// <summary>The bar below a VGA split, 320 by VgaSplit + 1, top-down.</summary>
        private byte[] _bar = new byte[0];

        /// <summary>splity: the row the picture stops at, NoSplit for none (cutsop_splity, virtual_screen).</summary>
        public int SplitY { get; set; } = NoSplit;

        /// <summary>focus_x and focus_y, bottom-up.</summary>
        public int FocusX { get; private set; }

        public int FocusY { get; private set; } = ScreenHeight - 1;

        /// <summary>The palette shown (the DAC's), 6-bit.</summary>
        public byte[] Shown { get; } = new byte[PaletteBytes];

        /// <summary>
        /// THE PORT'S SUBTITLES WITH SPEECH on a layer of their own, so that a line spoken while the picture fades in
        /// can be seen ("Greetings, Avatar."; drawn into the faded palette it could not): while TextOverlay
        /// is set, Put writes into this layer, 320 by 200 palette indices, 0 for none, which the host shows through the
        /// working palette (Unfaded) instead of the faded one. A new subtitle and the fade-out clear it, not the bar's fill
        /// (cuts_do_fadein fills the bar as the fade-in begins, and would take the first line with it).
        /// </summary>
        public byte[] Overlay { get; } = new byte[ScreenWidth * ScreenHeight];

        public bool TextOverlay { get; set; }

        /// <summary>The palette the overlay shows through: the working one, before any fade (st-&gt;palette).</summary>
        public byte[] Unfaded { get; } = new byte[PaletteBytes];

        /// <summary>The rows above a VGA split, all 200 without one.</summary>
        public int ViewRows => VgaSplit == NoSplit ? ScreenHeight : ScreenHeight - (VgaSplit + 1);

        /// <summary>The rows an LPF record draws: 200 - (splity + 1) (cuts_process_lp).</summary>
        public int PictureRows => ScreenHeight - (SplitY + 1);

        /// <summary>The view's first pixel in the virtual screen, top-down.</summary>
        public int ViewLeft => Math.Max(0, Math.Min(FocusX, VirtualWidth - ScreenWidth));

        public int ViewTop => Math.Max(0, Math.Min(VirtualHeight - 1 - FocusY, VirtualHeight - ViewRows));

        /// <summary>virtual_screen(w, h, split): a new virtual screen (its memory as it was: ours starts black), the
        /// split given to the VGA and as splity.</summary>
        public void SetVirtualScreen(int width, int height, int split)
        {
            VirtualWidth = Math.Max(ScreenWidth, width);
            VirtualHeight = Math.Max(1, height);

            if (_virtual.Length != VirtualWidth * VirtualHeight)
                _virtual = new byte[VirtualWidth * VirtualHeight];

            VgaSplit = split < 0 ? NoSplit : split;
            SplitY = VgaSplit;

            int bar = VgaSplit == NoSplit ? 0 : ScreenWidth * (VgaSplit + 1);

            if (_bar.Length != bar)
                _bar = new byte[bar];
        }

        /// <summary>vscreen_focus(x, y).</summary>
        public void Focus(int x, int y)
        {
            FocusX = x;
            FocusY = y;
        }

        /// <summary>grfx_clear: the screen black (index 0), the virtual screen and the bar.</summary>
        public void Clear()
        {
            Array.Clear(_virtual, 0, _virtual.Length);
            Array.Clear(_bar, 0, _bar.Length);
            ClearOverlay();
        }

        /// <summary>lback_vscreen: a 320 by 200 picture into the virtual screen with its top left at x, y (bottom-up),
        /// clipped to it.</summary>
        public void DrawBack(int x, int y, byte[] picture)
        {
            if (picture == null)
                return;

            int top = VirtualHeight - 1 - y;

            for (int row = 0; row < ScreenHeight; row++)
            {
                int virtualY = top + row;

                if (virtualY < 0 || virtualY >= VirtualHeight)
                    continue;

                for (int column = 0; column < ScreenWidth; column++)
                {
                    int virtualX = x + column;
                    int from = (row * ScreenWidth) + column;

                    if (virtualX >= 0 && virtualX < VirtualWidth && from < picture.Length)
                        _virtual[(virtualY * VirtualWidth) + virtualX] = picture[from];
                }
            }
        }

        /// <summary>A pixel at the screen's place (x from the left, y from the top): above the VGA split into the virtual
        /// screen at the view, below it into the bar.</summary>
        public void Put(int x, int y, byte pixel)
        {
            if (x < 0 || x >= ScreenWidth || y < 0 || y >= ScreenHeight)
                return;

            if (TextOverlay)
            {
                Overlay[(y * ScreenWidth) + x] = pixel;

                return;
            }

            if (y >= ViewRows)
            {
                int barAt = ((y - ViewRows) * ScreenWidth) + x;

                if (barAt < _bar.Length)
                    _bar[barAt] = pixel;

                return;
            }

            int virtualX = ViewLeft + x;
            int virtualY = ViewTop + y;

            if (virtualX < VirtualWidth && virtualY < VirtualHeight)
                _virtual[(virtualY * VirtualWidth) + virtualX] = pixel;
        }

        /// <summary>The pixel the screen shows at x, y (top-down).</summary>
        public byte Get(int x, int y)
        {
            if (y >= ViewRows)
            {
                int barAt = ((y - ViewRows) * ScreenWidth) + x;

                return barAt < _bar.Length ? _bar[barAt] : (byte)0;
            }

            int virtualX = ViewLeft + x;
            int virtualY = ViewTop + y;

            return virtualX < VirtualWidth && virtualY < VirtualHeight ? _virtual[(virtualY * VirtualWidth) + virtualX] : (byte)0;
        }

        /// <summary>A rectangle of the screen in one colour (rectangle, urectangle): rows top to bottom (top-down,
        /// inclusive).</summary>
        public void Fill(int top, int bottom, byte colour)
        {
            for (int y = Math.Max(0, top); y <= Math.Min(ScreenHeight - 1, bottom); y++)
            {
                for (int x = 0; x < ScreenWidth; x++)
                    Put(x, y, colour);
            }
        }

        /// <summary>The subtitle bar, splity's bottom rows (rectangle(0, splity, 0x13F, 0)), in one colour; nothing
        /// without a splity.</summary>
        public void FillBar(byte colour)
        {
            if (SplitY == NoSplit)
                return;

            bool overlay = TextOverlay;

            TextOverlay = false;
            Fill(ScreenHeight - 1 - SplitY, ScreenHeight - 1, colour);
            TextOverlay = overlay;
        }

        /// <summary>The subtitle layer empty.</summary>
        public void ClearOverlay()
        {
            Array.Clear(Overlay, 0, Overlay.Length);
        }

        /// <summary>The screen as shown, 320 by 200 indices top-down, into target.</summary>
        public void Compose(byte[] target)
        {
            for (int y = 0; y < ScreenHeight; y++)
            {
                for (int x = 0; x < ScreenWidth; x++)
                    target[(y * ScreenWidth) + x] = Get(x, y);
            }
        }

        /// <summary>grfx_setpal: the whole palette shown.</summary>
        public void SetPalette(byte[] palette)
        {
            Array.Copy(palette, Shown, PaletteBytes);
        }

        /// <summary>grfx_palrange: entries first to first + count - 1 shown from palette.</summary>
        public void SetPaletteRange(byte[] palette, int first, int count)
        {
            int from = Math.Max(0, first) * 3;
            int to = Math.Min(PaletteBytes, (first + count) * 3);

            for (int at = from; at < to; at++)
                Shown[at] = palette[at];
        }

        /// <summary>rotate_bank(first, count, 0) on the shown palette: every entry takes the next one's colour, the last
        /// the first's (COLCYCLE.C).</summary>
        public void RotateDown(int first, int count)
        {
            if (count < 2 || first < 0 || (first + count) * 3 > PaletteBytes)
                return;

            int at = first * 3;
            byte r = Shown[at], g = Shown[at + 1], b = Shown[at + 2];

            for (int entry = 0; entry < count - 1; entry++, at += 3)
            {
                Shown[at] = Shown[at + 3];
                Shown[at + 1] = Shown[at + 4];
                Shown[at + 2] = Shown[at + 5];
            }

            Shown[at] = r;
            Shown[at + 1] = g;
            Shown[at + 2] = b;
        }
    }
}
