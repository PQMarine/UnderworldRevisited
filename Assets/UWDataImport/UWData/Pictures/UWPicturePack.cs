#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What reads a language's pictures (Languages/&lt;code&gt;/pictures, UWPicturePack): the Unity layer decodes a
    /// PNG; none - English, a language without pictures - hands every picture out as before.
    /// </summary>
    public interface IUWPictureFilesPort
    {
        /// <summary>Whether the language has a picture of this name ("OPBTN_00.png").</summary>
        bool Has(string fileName);

        /// <summary>The picture's pixels, rows top-down; false when it cannot be read.</summary>
        bool TryRead(string fileName, out int width, out int height, out UWColor32[] pixels);
    }

    /// <summary>
    /// A LANGUAGE'S OWN PICTURES: the main menu's captions in
    /// their decorative script, the congratulations at the end, or any picture with English painted into it
    /// that a translator paints anew - as PNGs in Languages/&lt;code&gt;/pictures, named as uwdump exports them:
    /// a .GR picture "OPBTN_00.png" (file and index in hex), a .BYT screen "WIN1.png". A picture of the
    /// language wins over the words written anew (UWPictureWords). It must have the original's size; its
    /// colours are taken to the picture's own palette, the nearest colour for each pixel (an unchanged pixel
    /// finds its own), a pixel with alpha below a half to the palette's transparent colour.
    /// </summary>
    public static class UWPicturePack
    {
        /// <summary>The folder of a language's pictures beside its texts: Languages/&lt;code&gt;/pictures.</summary>
        public const string FolderName = "pictures";

        /// <summary>The kinds read whole from a .BYT file (UWTextures' bitmap screens).</summary>
        private static readonly HashSet<UWTexture.TextureTypes> s_screens = new HashSet<UWTexture.TextureTypes>
        {
            UWTexture.TextureTypes.BLNKMAP, UWTexture.TextureTypes.CHARGEN, UWTexture.TextureTypes.CONV, UWTexture.TextureTypes.MAIN,
            UWTexture.TextureTypes.OPSCR, UWTexture.TextureTypes.PRES1, UWTexture.TextureTypes.PRES2, UWTexture.TextureTypes.WIN1,
            UWTexture.TextureTypes.WIN2
        };

        /// <summary>Whether a kind is a whole .BYT screen.</summary>
        public static bool IsScreen(UWTexture.TextureTypes type)
        {
            return s_screens.Contains(type);
        }

        /// <summary>The original file's name without its extension: the kind's name, but "3DWIN" for 3DWIN.GR.</summary>
        public static string Stem(UWTexture.TextureTypes type)
        {
            return type == UWTexture.TextureTypes.THRREDWIN ? "3DWIN" : type.ToString();
        }

        /// <summary>The name of a picture in the language's folder: "WIN1.png", "OPBTN_00.png".</summary>
        public static string FileName(UWTexture.TextureTypes type, int index)
        {
            return IsScreen(type) ? Stem(type) + ".png" : Stem(type) + "_" + index.ToString("X2") + ".png";
        }

        /// <summary>The picture a file name stands for, or false for a name of no picture.</summary>
        public static bool TryParse(string fileName, out UWTexture.TextureTypes type, out int index)
        {
            type = default;
            index = 0;

            if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return false;

            string stem = fileName.Substring(0, fileName.Length - 4).ToUpperInvariant();
            int underscore = stem.LastIndexOf('_');

            if (underscore > 0 && int.TryParse(stem.Substring(underscore + 1), System.Globalization.NumberStyles.HexNumber, null, out index))
                stem = stem.Substring(0, underscore);
            else
                index = -1;

            if (stem == "3DWIN")
                stem = UWTexture.TextureTypes.THRREDWIN.ToString();

            if (!Enum.TryParse(stem, false, out type) || stem != type.ToString())
                return false;

            if (IsScreen(type))
            {
                if (index >= 0)
                    return false;

                index = 0;

                return true;
            }

            return index >= 0;
        }

        /// <summary>
        /// The pixels of a language's picture as indices of the original picture's palette: each colour the
        /// nearest of the palette (squared distance in R, G, B), a pixel with alpha below 128 the palette's
        /// first transparent colour. An unchanged pixel finds its own colour again - where two indices share a
        /// colour, the lower one, so the original's index is not always kept (the drawn picture is the same).
        /// </summary>
        public static byte[] ToIndices(UWTexture picture, UWColor32[] pixels)
        {
            UWColor32[] palette = picture.PaletteColours();
            byte[] indices = new byte[pixels.Length];
            Dictionary<int, byte> nearest = new Dictionary<int, byte>();
            int transparent = -1;

            for (int at = 0; at < palette.Length && transparent < 0; at++)
            {
                if (palette[at].A == 0)
                    transparent = at;
            }

            for (int pixel = 0; pixel < pixels.Length; pixel++)
            {
                UWColor32 colour = pixels[pixel];

                if (colour.A < 128 && transparent >= 0)
                {
                    indices[pixel] = (byte)transparent;
                    continue;
                }

                int key = (colour.R << 16) | (colour.G << 8) | colour.B;

                if (!nearest.TryGetValue(key, out byte index))
                {
                    int best = int.MaxValue;

                    for (int at = 0; at < palette.Length; at++)
                    {
                        if (palette[at].A == 0)
                            continue;

                        int r = palette[at].R - colour.R;
                        int g = palette[at].G - colour.G;
                        int b = palette[at].B - colour.B;
                        int distance = (r * r) + (g * g) + (b * b);

                        if (distance < best)
                        {
                            best = distance;
                            index = (byte)at;
                        }
                    }

                    nearest[key] = index;
                }

                indices[pixel] = index;
            }

            return indices;
        }

        /// <summary>A PNG's size from its header (signature and IHDR), without decoding it - for the checks of
        /// a language's pictures outside the game (uwdump validate-tsv).</summary>
        public static bool TryReadPngSize(byte[] data, out int width, out int height)
        {
            width = 0;
            height = 0;

            byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

            if (data.Length < 24)
                return false;

            for (int at = 0; at < signature.Length; at++)
            {
                if (data[at] != signature[at])
                    return false;
            }

            if (data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R')
                return false;

            width = (data[16] << 24) | (data[17] << 16) | (data[18] << 8) | data[19];
            height = (data[20] << 24) | (data[21] << 16) | (data[22] << 8) | data[23];

            return width > 0 && height > 0;
        }
    }
}
