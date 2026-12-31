#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE FINISHED PIXELS OF A PICTURE, ready for an engine to upload (the interface must not hang on Unity). The
    /// game's pictures and the HUD art builders hold rows top down (UWTexture, UWPicture); a
    /// texture upload wants them bottom up as RGBA bytes. The row flip, the colour help
    /// (UWColourFilter) and the transparency rule are done here, without an engine type; the
    /// Unity side (UWTextureFactory) only creates the texture and hands it these bytes.
    ///
    /// Every method returns width * height * 4 bytes, R G B A per pixel, the bottom row first.
    ///
    /// TWO TRANSPARENCY RULES, kept pixel for pixel, because they differ
    /// where a bilinear filter blends a visible pixel with a transparent neighbour:
    ///   Keep  - a transparent pixel keeps its palette colour, and the colour help runs over it
    ///           too. The game's pictures are turned into textures this way.
    ///   Clear - a transparent pixel becomes 0,0,0,0. The modern HUD's art (UWModernHudArt)
    ///           is uploaded this way.
    /// </summary>
    public static class UWUploadPixels
    {
        public const int BytesPerPixel = 4;

        public enum TransparentEnum
        {
            Keep = 0,
            Clear = 1
        }

        /// <summary>Colours (rows top down) as upload bytes, the colour help applied (null or an
        /// inactive filter leaves them as they are).</summary>
        public static byte[] FromColours(UWColor32[] topDown, int width, int height, UWColourFilter? filter,
            TransparentEnum transparent)
        {
            byte[] pixels = new byte[width * height * BytesPerPixel];
            UWColourFilter? active = filter != null && filter.IsActive ? filter : null;
            int pixelAt = 0;

            for (int y = height - 1; y >= 0; y--)
            {
                int row = y * width;

                for (int x = 0; x < width; x++)
                {
                    UWColor32 colour = topDown[row + x];
                    byte red = colour.R;
                    byte green = colour.G;
                    byte blue = colour.B;
                    byte alpha = colour.A;

                    if (transparent == TransparentEnum.Clear && alpha == 0)
                    {
                        red = 0;
                        green = 0;
                        blue = 0;
                    }
                    else if (active != null)
                        active.Apply(ref red, ref green, ref blue);

                    pixels[pixelAt++] = red;
                    pixels[pixelAt++] = green;
                    pixels[pixelAt++] = blue;
                    pixels[pixelAt++] = alpha;
                }
            }

            return pixels;
        }

        /// <summary>A composed picture (UWHudArt, UWBackdropArt): transparent pixels cleared.</summary>
        public static byte[] FromPicture(UWPicture picture, UWColourFilter? filter)
        {
            return FromColours(picture.Pixels, picture.Width, picture.Height, filter, TransparentEnum.Clear);
        }

        /// <summary>A picture with a chosen transparency rule (the Classic Wide frame keeps its
        /// transparent pixels' colours, as MAIN.BYT itself does).</summary>
        public static byte[] FromPicture(UWPicture picture, UWColourFilter? filter, TransparentEnum transparent)
        {
            return FromColours(picture.Pixels, picture.Width, picture.Height, filter, transparent);
        }

        /// <summary>One of the game's pictures in its palette colours, transparent pixels keeping
        /// theirs (the rule of every .GR and .BYT picture shown so far). THE ONE place for it:
        /// these pictures are turned into colours right here instead of going through the palette
        /// table, so the colour help is applied here for every picture - flasks, paperdoll, panels,
        /// compass, map and conversation alike.</summary>
        public static byte[] FromTexture(UWTexture texture, UWColourFilter? filter)
        {
            return FromColours(texture.GetUWColor32(), texture.Width, texture.Height, filter, TransparentEnum.Keep);
        }

        /// <summary>
        /// One of the second game's pictures as its classic screens draw it: FromTexture's
        /// colours, every pixel opaque - show and the screen's own pictures have no clear colour - or, with zeroClear,
        /// clear where its index is 0 (GRLIBL.ASM _5467 skips colour 0), the colour kept there. Without the palette's
        /// marker, which would take the second game's near black (0, 0, 4) for clear.
        /// </summary>
        public static byte[] FromTextureWhole(UWTexture texture, UWColourFilter? filter, bool zeroClear)
        {
            byte[] rgba = FromTexture(texture, filter);
            byte[] indices = texture.PaletteIndices;
            int width = texture.Width;
            int height = texture.Height;

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int index = (row * width) + column;
                    bool clear = zeroClear && indices != null && index < indices.Length && indices[index] == 0;

                    rgba[((((height - 1 - row) * width) + column) * BytesPerPixel) + 3] = clear ? (byte)0 : (byte)255;
                }
            }

            return rgba;
        }

        /// <summary>
        /// An icon for the palette shader whose transparent pixels are index 0 (the second game's pictures: SPELLS.GR's
        /// clear background is index 0, not the first game's dark blue marker): the main palette index in red, opacity
        /// in alpha, rows bottom up as IconIndices.
        /// </summary>
        public static byte[] IconIndicesZeroClear(UWTexture texture)
        {
            byte[]? indices = texture.GetMainPaletteIndices();
            int width = texture.Width;
            int height = texture.Height;
            byte[] pixels = new byte[width * height * BytesPerPixel];
            int pixelAt = 0;

            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;
                    byte index = indices != null && at < indices.Length ? indices[at] : (byte)0;

                    if (index != 0)
                    {
                        pixels[pixelAt] = index;
                        pixels[pixelAt + 3] = 255;
                    }

                    pixelAt += BytesPerPixel;
                }
            }

            return pixels;
        }

        /// <summary>
        /// An icon for the palette shader: the main palette
        /// index in red, opacity in alpha, everything else 0. The opacity comes from the resolved
        /// colour - the palette's transparency marker is a very dark blue, which the index alone
        /// does not tell (see UWPalette); 4-bit object pictures are mapped back to the main palette
        /// first (UWTexture.GetMainPaletteIndices). No colour help here: the shader's palette table
        /// carries it.
        /// </summary>
        public static byte[] IconIndices(UWTexture texture)
        {
            UWColor32[] colours = texture.GetUWColor32();
            byte[]? indices = texture.GetMainPaletteIndices();
            // The second game's pictures: clear is the picture's OWN colour 0 (UWTexture.ZeroIsClear), not the main
            // palette's - a thing's black edge is another colour of its picture that maps to main colour 0.
            byte[]? own = texture.ZeroIsClear ? texture.PaletteIndices : null;
            int width = texture.Width;
            int height = texture.Height;
            byte[] pixels = new byte[width * height * BytesPerPixel];
            int pixelAt = 0;

            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;

                    bool opaque = own != null ? at < own.Length && own[at] != 0 : colours[at].A != 0;

                    if (opaque)
                    {
                        pixels[pixelAt] = indices != null && at < indices.Length ? indices[at] : (byte)0;
                        pixels[pixelAt + 3] = 255;
                    }

                    pixelAt += BytesPerPixel;
                }
            }

            return pixels;
        }

        /// <summary>
        /// Upload bytes with the picture moved rows rows down, the rows it leaves at the top
        /// 0,0,0,0 - the men's plate legs, which sit two rows too high in their picture
        /// (UWWearables.GetArmorDrop, UWPaperdollView). Works on a copy; 0 rows or fewer change nothing.
        /// </summary>
        public static byte[] MoveDown(byte[] bottomUp, int width, int height, int rows)
        {
            byte[] pixels = new byte[bottomUp.Length];

            if (rows <= 0)
            {
                Array.Copy(bottomUp, pixels, bottomUp.Length);

                return pixels;
            }

            int rowBytes = width * BytesPerPixel;

            // Bottom up: the row y shows what row y + rows held.
            for (int y = 0; y < height - rows; y++)
                Array.Copy(bottomUp, (y + rows) * rowBytes, pixels, y * rowBytes, rowBytes);

            return pixels;
        }

        /// <summary>Upload bytes with the pixels outside a top-down keep mask made 0,0,0,0 (the
        /// modern shelf's flasks and gem, UWModernHud). A mask of the wrong size changes nothing,
        /// as before. Works on a copy.</summary>
        public static byte[] Keep(byte[] bottomUp, int width, int height, bool[] keepTopDown)
        {
            byte[] pixels = (byte[])bottomUp.Clone();

            if (keepTopDown.Length != width * height)
                return pixels;

            for (int y = 0; y < height; y++)
            {
                int maskRow = (height - 1 - y) * width;

                for (int x = 0; x < width; x++)
                {
                    if (!keepTopDown[maskRow + x])
                        Array.Clear(pixels, ((y * width) + x) * BytesPerPixel, BytesPerPixel);
                }
            }

            return pixels;
        }
    }
}
