#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    public class UWTexture
    {
        public enum TextureTypes
        {
            THRREDWIN,
            ANIMO,
            ARMOR_F,
            ARMOR_M,
            BODIES,
            BUTTONS,
            CHAINS,
            CHARHEAD,
            CHRBTNS,
            COMPASS,
            CONVERSE,
            CURSORS,
            DOORS,
            DRAGONS,
            EYES,
            FLASKS,
            GENHEAD,
            HEADS,
            INV,
            LFTI,
            OBJECTS,
            OPBTN,
            OPTB,
            OPTBTNS,
            PANELS,
            POWER,
            QUESTION,
            SCRLEDGE,
            SPELLS,
            TMFLAT,
            TMOBJ,
            VIEWS,
            WEAPONS,
            WALL,
            FLOOR,
            BLNKMAP,
            CHARGEN,
            CONV,
            MAIN,
            OPSCR,
            PRES1,
            PRES2,
            WIN1,
            WIN2,
            /// <summary>The second game's GEMPT.GR (UW2 plan phase 2 step 1): loaded at start-up after
            /// the cursors (Underworld Exhumed uw2 gfx/LOADGR.C:439); appended so the first game's values
            /// stay.</summary>
            GEMPT,
            /// <summary>The second game's GHED.GR: the generic conversation heads, by creature class
            /// (uw2 conv/CONVERSE.C:198).</summary>
            GHED
        }

        public enum UWImageFileFormatEnum
        {
            GR = 1,
            TR,
            CR,
            SR,
            AR
        }

        public enum UWImageFileEncodingEnum
        {
            Invalid = 0,
            EightBitUncompressed = 4,
            FourBitCompressed = 8,
            FourBitUncompressed = 10
        }

        public readonly UWPalettes Palettes;

        public byte[] PaletteIndices = Array.Empty<byte>();

        /// <summary>Whether the entry was read: an entry past the file's end or in an unknown encoding has no pixels.</summary>
        public bool HasPixels => PaletteIndices.Length > 0;

        public TextureTypes TextureType { get; set; }

        public int Index { get; set; }

        public string TextureFileName { get; set; }

        public UWImageFileFormatEnum ImageFileFormat { get; set; }

        public UWImageFileEncodingEnum ImageFileEncoding { get; set; }

        public int Width { get; set; }

        public int Height { get; set; }

        public int AuxPaletteIndex { get; set; }

        public int MainPaletteIndex { get; set; }

        /// <summary>A .GR entry without bytes: its offset equals the next one, the picture read is the next
        /// entry's. The original's load of it fails (uw2 CONVERSE.C move_convpic gets size 0), so a head falls
        /// back.</summary>
        public bool IsEmptyEntry { get; set; }

        /// <summary>
        /// The picture's own colour 0 is its clear colour (the second game's pictures drawn by pic_to_screen: objects,
        /// spell icons, armour). The first game marks a clear pixel by the palette's dark blue instead (no red, no
        /// green, some blue - UWPalette), which the resolved colour's alpha carries; the second game's palette has
        /// such a colour too, its near black (0, 0, 4) of outlines and hair, which is no marker there.
        /// Set by UWTextures for the second game; an icon made for the first game's
        /// windows goes by it (UWUploadPixels.IconIndices), so a thing does not stand in a black box there.
        /// </summary>
        public bool ZeroIsClear { get; set; }

        public UWTexture(string fileName, int index, int resolution, byte[] data, UWPalettes palettes, TextureTypes textureType)
        {
            TextureFileName = fileName;
            Palettes = palettes;
            Index = index;
            Width = resolution;
            Height = resolution;
            PaletteIndices = data;
            TextureType = textureType;
            AuxPaletteIndex = 255;
            ImageFileEncoding = UWImageFileEncodingEnum.EightBitUncompressed;
        }

        public UWTexture(string fileName, byte[] paletteIndices, TextureTypes textureType, UWPalettes palettes, int mainPaletteIndex)
        {
            TextureFileName = fileName;
            PaletteIndices = paletteIndices;
            TextureType = textureType;
            Palettes = palettes;
            MainPaletteIndex = mainPaletteIndex;
            AuxPaletteIndex = 255;
            ImageFileEncoding = UWImageFileEncodingEnum.EightBitUncompressed;
            Width = 320;
            Height = 200;
        }

        /// <summary>
        /// For images with a fixed size that is NOT stored in the file - PANELS.GR is the
        /// only such case: images of 83x114 pixels each plus a last one of 3x120 (the narrow
        /// side of the panel), raw and uncompressed one after another (see
        /// UWTextures.ImportPanels). uw-formats.txt considers the file faulty ("some invalid type,
        /// 0x0 and 1x1 resolution images") - it simply has no image header.
        /// </summary>
        public UWTexture(string fileName, byte[] paletteIndices, TextureTypes textureType, UWPalettes palettes, int mainPaletteIndex, int width, int height)
            : this(fileName, paletteIndices, textureType, palettes, mainPaletteIndex)
        {
            Width = width;
            Height = height;
        }

        public UWTexture(UWImageFileFormatEnum imageFileFormat, ref byte[] imagefileData, int indexInFile, UWPalettes palettes, int mainPaletteIndex, TextureTypes textureType, int textureIndex, string textureFileName)
        {
            Palettes = palettes;
            ImageFileFormat = imageFileFormat;
            ImageFileEncoding = UWImageFileEncodingEnum.Invalid;
            TextureType = textureType;
            Index = textureIndex;
            TextureFileName = textureFileName;
            MainPaletteIndex = mainPaletteIndex;
            int num = indexInFile;
            if (indexInFile >= imagefileData.Length)
            {
                return;
            }
            ImageFileEncoding = (UWImageFileEncodingEnum)imagefileData[num];
            if (ImageFileEncoding == UWImageFileEncodingEnum.EightBitUncompressed || ImageFileEncoding == UWImageFileEncodingEnum.FourBitCompressed || ImageFileEncoding != UWImageFileEncodingEnum.FourBitUncompressed)
            {
            }
            Width = imagefileData[num + 1];
            Height = imagefileData[num + 2];
            num += 3;
            byte auxPaletteIndex = byte.MaxValue;
            if (ImageFileEncoding != UWImageFileEncodingEnum.EightBitUncompressed)
            {
                auxPaletteIndex = imagefileData[num];
                num++;
            }
            AuxPaletteIndex = auxPaletteIndex;
            if (MainPaletteIndex != 0)
            {
                AuxPaletteIndex = 255;
            }
            int num2 = BitConverter.ToInt16(imagefileData, num);
            num += 2;
            if (ImageFileEncoding == UWImageFileEncodingEnum.EightBitUncompressed)
            {
                PaletteIndices = new byte[num2];
                Array.Copy(imagefileData, num, PaletteIndices, 0, num2);
            }
            else if (ImageFileEncoding == UWImageFileEncodingEnum.FourBitUncompressed)
            {
                if (Height != 15 || Width == 16)
                {
                }
                num2 = (int)Math.Ceiling((float)num2 / 2f);
                if (ImageFileEncoding == UWImageFileEncodingEnum.FourBitUncompressed && num2 != Width * Height)
                {
                    num2 = ((Width * Height % 2 == 0) ? (Width * Height / 2) : (Width * Height + 0));
                }
                byte[] array = new byte[num2];
                Array.Copy(imagefileData, num, array, 0, num2);
                List<byte> list = new List<byte>();
                if (ImageFileEncoding != UWImageFileEncodingEnum.FourBitUncompressed)
                {
                    return;
                }
                byte[] array2 = array;
                foreach (byte b in array2)
                {
                    byte item = (byte)((b & 0xF0) >> 4);
                    byte item2 = (byte)(b & 0xF);
                    list.Add(item);
                    list.Add(item2);
                }
                if (list.Count < Width * Height)
                {
                    while (list.Count < Width * Height)
                    {
                        list.Add(0);
                    }
                }
                PaletteIndices = list.ToArray();
            }
            else if (ImageFileEncoding == UWImageFileEncodingEnum.FourBitCompressed)
            {
                num2 = (int)Math.Ceiling((float)num2 / 2f);
                byte[] array = new byte[num2];
                Array.Copy(imagefileData, num, array, 0, num2);
                Decompress(array, Width * Height);
            }
        }

        /// <summary>A picture one can draw: there, with its indices and a size. Callers that need more say so beside it (every pixel there, no
        /// empty entry).</summary>
        public static bool IsUsable([NotNullWhen(true)] UWTexture? picture)
        {
            return picture != null && picture.HasPixels && picture.Width > 0 && picture.Height > 0;
        }

        public UWTexture(UWTexture other)
        {
            TextureType = other.TextureType;
            Index = other.Index;
            TextureFileName = other.TextureFileName;
            ImageFileFormat = other.ImageFileFormat;
            ImageFileEncoding = other.ImageFileEncoding;
            Width = other.Width;
            Height = other.Height;
            AuxPaletteIndex = other.AuxPaletteIndex;
            MainPaletteIndex = other.MainPaletteIndex;
            ZeroIsClear = other.ZeroIsClear;
            Palettes = other.Palettes;
            _ownAuxPalette = other._ownAuxPalette;
            PaletteIndices = new byte[other.PaletteIndices.Length];
            Array.Copy(other.PaletteIndices, PaletteIndices, other.PaletteIndices.Length);
        }

        public byte[] GetBGRA()
        {
            List<byte> list = new List<byte>();
            for (int i = 0; i < PaletteIndices.Length; i++)
            {
                list.AddRange(GetPalette().GetBGRA(PaletteIndices[i]));
            }
            return list.ToArray();
        }

        public byte[] GetRGB()
        {
            List<byte> list = new List<byte>();
            for (int i = 0; i < PaletteIndices.Length; i++)
            {
                list.AddRange(GetPalette().GetRGB(PaletteIndices[i]));
            }
            return list.ToArray();
        }

        /// <summary>A copy of the picture with other pixels in its palette space (UWPictureWords): the same
        /// size, palettes and kind, the pixels given.</summary>
        public UWTexture WithPixels(byte[] paletteIndices)
        {
            UWTexture copy = (UWTexture)MemberwiseClone();

            copy.PaletteIndices = paletteIndices;

            return copy;
        }

        /// <summary>The auxiliary palette this picture has for itself, null for the one its number names.</summary>
        private UWAuxPalette? _ownAuxPalette;

        private UWAuxPalette AuxPalette => _ownAuxPalette ?? Palettes.GetAuxPalette(AuxPaletteIndex);

        /// <summary>The same picture in another auxiliary palette's colours (UWWeaponColours); one without an auxiliary
        /// palette is given back as it is.</summary>
        public UWTexture WithAuxPalette(UWAuxPalette palette)
        {
            if (AuxPaletteIndex == 255)
                return this;

            UWTexture copy = (UWTexture)MemberwiseClone();

            copy._ownAuxPalette = palette;

            return copy;
        }

        /// <summary>The colours of the picture's palette by index: the main palette's 256, or the auxiliary
        /// palette's 16 of a four-bit picture (UWPicturePack.ToIndices).</summary>
        public UWColor32[] PaletteColours()
        {
            IPalette palette = GetPalette();
            UWColor32[] colours = new UWColor32[AuxPaletteIndex == 255 ? 256 : 16];

            for (int at = 0; at < colours.Length; at++)
                colours[at] = palette.GetUWColor(at);

            return colours;
        }

        public UWColor32[] GetUWColor32()
        {
            List<UWColor32> list = new List<UWColor32>();
            for (int i = 0; i < PaletteIndices.Length; i++)
            {
                list.Add(GetPalette().GetUWColor(PaletteIndices[i]));
            }
            if (list.Count > Width * Height)
            {
                list.RemoveRange(Width * Height, list.Count - Width * Height);
            }
            return list.ToArray();
        }

        /// <summary>
        /// The pixels as indices of the MAIN palette.
        ///
        /// PaletteIndices does not always contain main palette indices: object and
        /// critter sprites are 4-bit and go through an auxiliary palette, so they hold
        /// values from 0 to 15. Where not the COLOUR matters but the index itself - for
        /// palette rotation and the palette renderer - it has to be converted back first.
        ///
        /// Returns null if that is not possible.
        /// </summary>
        public byte[]? GetMainPaletteIndices()
        {
            if (!HasPixels)
                return null;

            if (AuxPaletteIndex == 255)
                return PaletteIndices;

            UWAuxPalette aux = AuxPalette;

            if (aux == null)
                return null;

            byte[] main = new byte[PaletteIndices.Length];

            for (int at = 0; at < PaletteIndices.Length; at++)
                main[at] = aux.GetMainPaletteIndex(PaletteIndices[at]);

            return main;
        }

        public void ReplaceIndices(int startIndex, byte[] indices)
        {
            Array.Copy(indices, 0, PaletteIndices, startIndex, indices.Length);
        }

        private IPalette GetPalette()
        {
            if (AuxPaletteIndex == 255)
            {
                return Palettes.GetPalette(MainPaletteIndex);
            }
            return AuxPalette;
        }

        private void Decompress(byte[] imageData, int numMaxPaletteIndices)
        {
            byte[] nibbles = new byte[imageData.Length * 2];
            for (int i = 0; i < imageData.Length; i++)
            {
                nibbles[i * 2] = (byte)((imageData[i] & 0xF0) >> 4);
                nibbles[i * 2 + 1] = (byte)(imageData[i] & 0xF);
            }
            bool flag = false;
            List<byte> list = new List<byte>();
            int nibbleCursor = 0;
            int count = 0;
            int count2 = 0;
            while (list.Count < numMaxPaletteIndices && nibbleCursor < nibbles.Length)
            {
                if (flag)
                {
                    if (!TryGetCount(ref nibbles, ref nibbleCursor, out count))
                    {
                        break;
                    }
                    for (int j = 0; j < count; j++)
                    {
                        if (nibbleCursor >= nibbles.Length)
                        {
                            break;
                        }
                        list.Add(nibbles[nibbleCursor]);
                        nibbleCursor++;
                    }
                    flag = !flag;
                    continue;
                }
                if (!TryGetCount(ref nibbles, ref nibbleCursor, out count))
                {
                    break;
                }
                switch (count)
                {
                case 1:
                    flag = true;
                    continue;
                case 2:
                {
                    if (!TryGetCount(ref nibbles, ref nibbleCursor, out count2))
                    {
                        break;
                    }
                    bool flag2 = false;
                    for (int k = 0; k < count2; k++)
                    {
                        if (!TryGetCount(ref nibbles, ref nibbleCursor, out count))
                        {
                            break;
                        }
                        if (!DoRepeat(ref count, ref nibbles, ref nibbleCursor, list))
                        {
                            flag2 = true;
                            break;
                        }
                    }
                    if (flag2)
                    {
                        break;
                    }
                    flag = true;
                    continue;
                }
                default:
                    if (DoRepeat(ref count, ref nibbles, ref nibbleCursor, list))
                    {
                        flag = true;
                        continue;
                    }
                    break;
                }
                break;
            }
            while (list.Count < numMaxPaletteIndices)
            {
                list.Add(0);
            }
            if (list.Count > numMaxPaletteIndices)
            {
                list.RemoveRange(numMaxPaletteIndices - 1, list.Count - numMaxPaletteIndices);
            }
            PaletteIndices = list.ToArray();
        }

        private bool DoRepeat(ref int count, ref byte[] nibbles, ref int nibbleCursor, List<byte> paletteIndices)
        {
            if (nibbleCursor >= nibbles.Length)
            {
                return false;
            }
            byte item = nibbles[nibbleCursor];
            nibbleCursor++;
            for (int i = 0; i < count; i++)
            {
                paletteIndices.Add(item);
            }
            return true;
        }

        private bool TryGetCount(ref byte[] nibbles, ref int nibbleCursor, out int count)
        {
            count = 0;
            if (nibbleCursor >= nibbles.Length)
            {
                return false;
            }
            count = nibbles[nibbleCursor];
            nibbleCursor++;
            if (count == 0)
            {
                if (nibbleCursor >= nibbles.Length - 1)
                {
                    return false;
                }
                count = (nibbles[nibbleCursor] << 4) | nibbles[nibbleCursor + 1];
                nibbleCursor += 2;
                if (count == 0)
                {
                    if (nibbleCursor >= nibbles.Length - 2)
                    {
                        return false;
                    }
                    count = (((nibbles[nibbleCursor] << 4) | nibbles[nibbleCursor + 1]) << 4) | nibbles[nibbleCursor + 2];
                    nibbleCursor += 3;
                }
            }
            return true;
        }
    }
}
