using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE TEXTURES' xBR SCALER (UWXbrScaler): twice the size per pass; a flat image stays
        /// flat; a hard diagonal edge gets half-blended corners on the edge and nowhere else; the textures repeat, so
        /// the right edge reads the left.
        /// </summary>
        private static void CheckXbrScaler()
        {
            Check.Group("The textures' xBR scaler (level 1)");

            const uint Black = 0xFF000000u;
            const uint White = 0xFFFFFFFFu;
            const uint Grey = 0xFF808080u;

            uint[] flatImage = new uint[16];

            for (int i = 0; i < flatImage.Length; i++)
                flatImage[i] = Grey;

            uint[] flat4 = UWXbrScaler.Scale(flatImage, 4, 4, 2);
            bool flat = flat4.Length == 256;

            foreach (uint pixel in flat4)
                flat &= pixel == Grey;

            Check.Bool("xbr: two passes give 4x and a flat image stays flat", flat, true);

            // An 8x8 image, white below the diagonal x + y >= 8, black above it.
            uint[] diagonal = new uint[64];

            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    diagonal[y * 8 + x] = x + y >= 8 ? White : Black;

            uint[] scaled = UWXbrScaler.Scale2x(diagonal, 8, 8);
            int blended = 0;
            int offEdge = 0;

            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    uint pixel = scaled[y * 16 + x];

                    if (pixel != Black && pixel != White)
                    {
                        blended++;

                        // A blended quarter lies at a source pixel next to the edge; the border rows and columns
                        // are left out, as the image repeats and meets itself there.
                        int sum = (x / 2) + (y / 2);
                        bool inside = x / 2 > 0 && x / 2 < 7 && y / 2 > 0 && y / 2 < 7;

                        if (inside && (sum < 6 || sum > 9))
                            offEdge++;
                    }
                }

            Check.Bool("xbr: a diagonal edge is blended along it and nowhere else (" + blended + " blended, " + offEdge + " off the edge)",
                blended > 0 && offEdge == 0, true);

            // THE SPRITES (UWXbrScaler.ScaleSprite, the hard edge): a diamond of opaque grey on clear,
            // 9x9. Scaled 4x every pixel is shown or clear (no half opacity), the shown ones keep their colour or a mix of
            // greys only (no seam towards black), the middle stays shown, the corners of the picture stay clear, and the
            // steps of the outline are rounded: more shown pixels than the plain 4x, within one source pixel of it.
            const int Size = 9;
            uint[] diamond = new uint[Size * Size];

            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    diamond[y * Size + x] = System.Math.Abs(x - 4) + System.Math.Abs(y - 4) <= 3 ? Grey : 0u;

            uint[] sprite = UWXbrScaler.ScaleSprite(diamond, Size, Size, 2);
            int shown = 0;
            bool hard = sprite.Length == Size * Size * 16;
            bool noSeam = true;

            foreach (uint pixel in sprite)
            {
                uint alpha = pixel >> 24;

                hard &= alpha == 0 || alpha == 255;

                if (alpha == 255)
                {
                    shown++;
                    noSeam &= pixel == Grey;
                }
            }

            int plain = 0;

            foreach (uint pixel in diamond)
                if (pixel != 0)
                    plain += 16;

            int wide = Size * 4;

            Check.Bool("xbr sprite: 4x, every pixel shown or clear", hard, true);
            Check.Bool("xbr sprite: no darker seam against the clear", noSeam, true);
            Check.Bool("xbr sprite: the middle shown, the picture's corners clear",
                sprite[(wide / 2) * wide + wide / 2] == Grey && sprite[0] == 0u && sprite[wide * wide - 1] == 0u, true);
            Check.Bool("xbr sprite: the outline's steps rounded (" + shown + " shown against " + plain + " plain)",
                shown != plain && System.Math.Abs(shown - plain) < plain / 4, true);

            // A picture without clear pixels (a door) with its edges clamped: no corner rounds off into a hole.
            uint[] solid = new uint[36];

            for (int i = 0; i < solid.Length; i++)
                solid[i] = (i % 6) < 3 ? Grey : White;

            bool whole = true;

            foreach (uint pixel in UWXbrScaler.ScaleSprite(solid, 6, 6, 2, true))
                whole &= pixel >> 24 == 255;

            Check.Bool("xbr sprite: a picture without clear pixels, edges clamped, stays whole", whole, true);

            // A figure with a translucent shadow under it (the second game's people): the diamond as above, its bottom row
            // replaced by a half-clear shadow. The figure is rounded as without the shadow, the shadow's pixels are there,
            // enlarged, where the figure leaves them.
            const uint Shadow = 0x80202020u;
            uint[] figure = (uint[])diamond.Clone();

            for (int x = 0; x < Size; x++)
                figure[(Size - 1) * Size + x] = Shadow;

            uint[] withShadow = UWXbrScaler.ScaleSpriteKeepingTranslucent(figure, Size, Size, 2);
            int shadowPixels = 0;
            bool figureKept = true;

            for (int i = 0; i < withShadow.Length; i++)
            {
                if (withShadow[i] == Shadow)
                    shadowPixels++;
                else if (i < (Size - 1) * 4 * wide)
                    figureKept &= withShadow[i] == sprite[i];
            }

            Check.Bool("xbr sprite: a translucent shadow enlarged beside the rounded figure (" + shadowPixels + " shadow pixels)",
                figureKept && shadowPixels > 0 && shadowPixels <= Size * 16, true);
        }
    }
}
