#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE PIXEL CANVAS' TOOLS beside UWPicture's Crop, Paste and Overlay: filling, clearing by a mask, forcing opaque - the frame pictures' black is
    /// palette index 0 and comes transparent, so most pieces make it opaque again -, the mirrored
    /// tiling, padding and the outline every freed piece may get.
    /// </summary>
    public static class UWPixelOps
    {
        /// <summary>Transparent (all channels 0).</summary>
        public static readonly UWColor32 Transparent = new UWColor32(0, 0, 0, 0);

        /// <summary>Opaque black, the outlines' colour.</summary>
        public static readonly UWColor32 Black = new UWColor32(0, 0, 0, 255);

        /// <summary>The colour fully opaque.</summary>
        public static UWColor32 Opaque(UWColor32 colour)
        {
            return new UWColor32(colour.R, colour.G, colour.B, 255);
        }

        /// <summary>A copy of the whole picture.</summary>
        public static UWPicture Copy(UWPicture picture)
        {
            return picture.Crop(new UWRectInt(0, 0, picture.Width, picture.Height));
        }

        /// <summary>Every pixel the colour.</summary>
        public static void Fill(UWPicture picture, UWColor32 colour)
        {
            for (int at = 0; at < picture.Pixels.Length; at++)
                picture.Pixels[at] = colour;
        }

        /// <summary>The pixels of a rectangle the colour (it must lie inside the picture).</summary>
        public static void Fill(UWPicture picture, UWRectInt rect, UWColor32 colour)
        {
            for (int y = rect.Y; y < rect.Y + rect.Height; y++)
            {
                for (int x = rect.X; x < rect.X + rect.Width; x++)
                    picture.Set(x, y, colour);
            }
        }

        /// <summary>The mask's pixels transparent.</summary>
        public static void Clear(UWPicture picture, UWMask mask)
        {
            for (int at = 0; at < picture.Pixels.Length; at++)
            {
                if (mask.Bits[at])
                    picture.Pixels[at] = Transparent;
            }
        }

        /// <summary>Every pixel opaque.</summary>
        public static void MakeOpaque(UWPicture picture)
        {
            for (int at = 0; at < picture.Pixels.Length; at++)
                picture.Pixels[at] = Opaque(picture.Pixels[at]);
        }

        /// <summary>Every pixel opaque but the mask's.</summary>
        public static void MakeOpaque(UWPicture picture, UWMask except)
        {
            for (int at = 0; at < picture.Pixels.Length; at++)
            {
                if (!except.Bits[at])
                    picture.Pixels[at] = Opaque(picture.Pixels[at]);
            }
        }

        /// <summary>Tiles a piece with every second copy flipped, so no seam repeats.</summary>
        public static UWPicture MirrorTile(UWPicture source, int width, int height, bool flipX, bool flipY)
        {
            UWPicture mirrored = new UWPicture(Math.Max(0, width), Math.Max(0, height));

            for (int y = 0; y < mirrored.Height; y++)
            {
                int tileY = y / source.Height;
                int inY = y % source.Height;

                if (flipY && (tileY & 1) != 0)
                    inY = source.Height - 1 - inY;

                for (int x = 0; x < mirrored.Width; x++)
                {
                    int tileX = x / source.Width;
                    int inX = x % source.Width;

                    if (flipX && (tileX & 1) != 0)
                        inX = source.Width - 1 - inX;

                    mirrored.Set(x, y, source.Get(inX, inY));
                }
            }

            return mirrored;
        }

        /// <summary>A picture with room around it: left to bottom pixels more on each side,
        /// transparent there; its own visible pixels laid in (UWPicture.Overlay), so a transparent
        /// pixel comes as all channels 0.</summary>
        public static UWPicture Pad(UWPicture picture, int left, int top, int right, int bottom)
        {
            UWPicture padded = new UWPicture(picture.Width + left + right, picture.Height + top + bottom);

            padded.Overlay(picture, left, top);

            return padded;
        }

        /// <summary>
        /// AN OUTLINE: every pixel target holds for and one of whose eight neighbours touches
        /// holds for takes colour. Both rules look at the picture as it was before (they read a
        /// copy, or a mask), so what is set here does not spread; they say themselves what lies
        /// outside the picture.
        /// </summary>
        public static void Outline(UWPicture picture, Func<int, int, bool> target, Func<int, int, bool> touches, UWColor32 colour)
        {
            for (int y = 0; y < picture.Height; y++)
            {
                for (int x = 0; x < picture.Width; x++)
                {
                    if (target(x, y) && TouchesAround(x, y, touches))
                        picture.Set(x, y, colour);
                }
            }
        }

        /// <summary>Whether the rule holds for one of the eight neighbours of a pixel.</summary>
        public static bool TouchesAround(int x, int y, Func<int, int, bool> rule)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dy != 0) && rule(x + dx, y + dy))
                        return true;
                }
            }

            return false;
        }
    }
}
