#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A picture as the files hold it: rows top down, palette colours, the transparent ones with
    /// alpha 0. The modern HUD composes its frames in it (UWHudArt) and the engine turns the
    /// result into its own texture at the end (UWModernHudArt).
    /// </summary>
    public sealed class UWPicture
    {
        public readonly int Width;

        public readonly int Height;

        public readonly UWColor32[] Pixels;

        public UWPicture(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new UWColor32[width * height];
        }

        public static UWPicture From(UWTexture texture)
        {
            UWPicture picture = new UWPicture(texture.Width, texture.Height);
            UWColor32[] colours = texture.GetUWColor32();

            Array.Copy(colours, picture.Pixels, Math.Min(colours.Length, picture.Pixels.Length));

            return picture;
        }

        /// <summary>
        /// A picture with its OWN clear colour (UWTexture.ZeroIsClear, the second game's objects, spells and armour): colour
        /// 0 clear, every other pixel opaque - the first game's palette rule behind From takes the second game's near black
        /// (0, 0, 4) for clear and leaves colour 0 as it is (UW2 plan U4b step 2, the armour's outline). Any other picture
        /// as From gives it. For the crosshair's key.
        /// </summary>
        public static UWPicture FromOwnClear(UWTexture texture)
        {
            return texture.ZeroIsClear ? FromZeroClear(texture) : From(texture);
        }

        /// <summary>
        /// A picture with every pixel opaque in its colour: the second game's panel pages and the open bag's back, which
        /// its classic page draws without a clear colour (UWHudPicturesUw2.Picture's transparent false). Through From
        /// the first game's palette rule would take the second game's near black (0, 0, 4) - the pages' frames and the
        /// rune tablet's clear button - for clear.
        /// </summary>
        public static UWPicture FromOpaque(UWTexture texture)
        {
            UWPicture picture = From(texture);

            for (int at = 0; at < picture.Pixels.Length; at++)
                picture.Pixels[at].A = 255;

            return picture;
        }

        /// <summary>
        /// A picture clear in its own colour 0 alone, every other pixel opaque, whatever kind it is: the second game's
        /// buttons, which its classic page draws so (UWHudPicturesUw2.CachedPicture) - the arrows of the open bag on the
        /// modern character page. Without indices as From gives it.
        /// </summary>
        public static UWPicture FromZeroClear(UWTexture texture)
        {
            UWPicture picture = From(texture);

            if (!texture.HasPixels)
                return picture;

            int count = Math.Min(texture.PaletteIndices.Length, picture.Pixels.Length);

            for (int at = 0; at < count; at++)
                picture.Pixels[at].A = texture.PaletteIndices[at] == 0 ? (byte)0 : (byte)255;

            return picture;
        }

        public UWColor32 Get(int x, int y)
        {
            return Pixels[(y * Width) + x];
        }

        public void Set(int x, int y, UWColor32 colour)
        {
            Pixels[(y * Width) + x] = colour;
        }

        public UWPicture Crop(UWRectInt rect)
        {
            UWPicture cropped = new UWPicture(rect.Width, rect.Height);

            for (int y = 0; y < rect.Height; y++)
            {
                for (int x = 0; x < rect.Width; x++)
                    cropped.Set(x, y, Get(rect.X + x, rect.Y + y));
            }

            return cropped;
        }

        /// <summary>Copies every pixel, the transparent ones too.</summary>
        public void Paste(UWPicture source, int left, int top)
        {
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                {
                    int targetX = left + x;
                    int targetY = top + y;

                    if (targetX >= 0 && targetY >= 0 && targetX < Width && targetY < Height)
                        Set(targetX, targetY, source.Get(x, y));
                }
            }
        }

        /// <summary>Copies only the visible pixels.</summary>
        public void Overlay(UWPicture source, int left, int top)
        {
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                {
                    UWColor32 colour = source.Get(x, y);
                    int targetX = left + x;
                    int targetY = top + y;

                    if (colour.A != 0 && targetX >= 0 && targetY >= 0 && targetX < Width && targetY < Height)
                        Set(targetX, targetY, colour);
                }
            }
        }
    }
}
