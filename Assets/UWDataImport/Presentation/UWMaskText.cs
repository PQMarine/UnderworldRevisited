#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// A MASK WRITTEN AS TEXT: rows of characters, top
    /// down, one per pixel, each from a LEGEND (for example ".X" or ".XF") - the gargoyle's head, the
    /// gem's stand and the compass disc were painted or worked out by hand this way (only the masks
    /// are in the project, not the pictures). A mask is checked once, when it
    /// is made: every row as long, every character in the legend, and the size of its place.
    /// </summary>
    public sealed class UWMaskText
    {
        public readonly int Width;

        public readonly int Height;

        /// <summary>Where the mask lies in its source picture (rows from the top).</summary>
        public readonly UWRectInt Place;

        private readonly string[] _rows;

        /// <summary>The mask over rows at place; throws when a row's length, a character or the
        /// size does not fit.</summary>
        public UWMaskText(string[] rows, string legend, UWRectInt place)
        {
            if (rows == null || rows.Length == 0)
                throw new ArgumentException("a text mask needs rows");

            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != rows[0].Length)
                    throw new ArgumentException(string.Format("text mask row {0} is {1} long, not {2}", y, rows[y].Length, rows[0].Length));

                foreach (char at in rows[y])
                {
                    if (legend.IndexOf(at) < 0)
                        throw new ArgumentException(string.Format("text mask row {0} has '{1}', not in \"{2}\"", y, at, legend));
                }
            }

            if (place.Width != rows[0].Length || place.Height != rows.Length)
                throw new ArgumentException(string.Format("text mask is {0} x {1}, its place {2} x {3}", rows[0].Length, rows.Length,
                    place.Width, place.Height));

            Width = rows[0].Length;
            Height = rows.Length;
            Place = place;
            _rows = rows;
        }

        /// <summary>The character at a pixel.</summary>
        public char At(int x, int y)
        {
            return _rows[y][x];
        }

        /// <summary>Whether a pixel has the given character.</summary>
        public bool Is(int x, int y, char what)
        {
            return _rows[y][x] == what;
        }

        /// <summary>The pixels with the given character, as a mask.</summary>
        public UWMask Where(char what)
        {
            UWMask mask = new UWMask(Width, Height);

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    mask[x, y] = _rows[y][x] == what;
            }

            return mask;
        }
    }
}
