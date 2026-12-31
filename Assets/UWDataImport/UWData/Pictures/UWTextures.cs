#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UWDataImport.UWData
{
    public class UWTextures
    {
        public enum TextureFile
        {
            Floor16,
            Floor32,
            Wall16,
            Wall64
        }

        private readonly string _uwDataPath;

        private byte[] _rawData = Array.Empty<byte>();

        private readonly UWPalettes _palettes;

        private readonly Dictionary<TextureFile, List<UWTexture>> _textures = new Dictionary<TextureFile, List<UWTexture>>();

        private readonly Dictionary<UWTexture.TextureTypes, List<UWTexture>> _imageFiles = new Dictionary<UWTexture.TextureTypes, List<UWTexture>>();

        private readonly Dictionary<UWTexture.TextureTypes, UWTexture> _bitmapFiles = new Dictionary<UWTexture.TextureTypes, UWTexture>();

        public Dictionary<TextureFile, List<UWTexture>> Textures => _textures;

        public Dictionary<UWTexture.TextureTypes, List<UWTexture>> ImageFiles => _imageFiles;

        public Dictionary<UWTexture.TextureTypes, UWTexture> BitmapFiles => _bitmapFiles;

        /// <summary>The game whose data this is (UW2 plan phase 2 step 1).</summary>
        public UWGame Game { get; }

        /// <summary>
        /// THE PICTURES OF EITHER GAME. The first game's: F16, F32, W16 and W64.TR, its .GR files, its .BYT screens. The
        /// second game's: one
        /// T64.TR for walls and floors alike (Underworld Exhumed, docs/FORMATS.md "TERRAIN.DAT": a word
        /// per T64.TR texture, the level's texture map naming both from it), served under Wall64 and
        /// Floor32 so the lookups by type stay; its .GR files with three names the first game has not
        /// (WEAP.GR for the weapon pictures, GEMPT.GR, GHED.GR); its screens from BYT.ARK under the
        /// first game's screen types, each in its palette (UWScreensUw2).
        /// </summary>
        public UWTextures(string uwDataPath, UWPalettes palettes, UWGame game)
        {
            _palettes = palettes;
            _uwDataPath = uwDataPath;
            Game = game;

            if (game == UWGame.Uw2)
                ImportTexturesUw2();
            else
                ImportTextures();

            ImportImages();

            if (game == UWGame.Uw2)
                MarkZeroClearUw2();

            if (game == UWGame.Uw2)
                ImportScreensUw2();
            else
                ImportBitmaps();
        }

        /// <summary>The second game's pictures whose own colour 0 is clear (UWTexture.ZeroIsClear): what
        /// pic_to_screen draws over the screen - the objects, the spell icons and the armour.</summary>
        private static readonly UWTexture.TextureTypes[] s_zeroClearTypesUw2 =
        {
            UWTexture.TextureTypes.OBJECTS, UWTexture.TextureTypes.SPELLS, UWTexture.TextureTypes.ARMOR_F, UWTexture.TextureTypes.ARMOR_M
        };

        private void MarkZeroClearUw2()
        {
            foreach (UWTexture.TextureTypes type in s_zeroClearTypesUw2)
            {
                if (!_imageFiles.TryGetValue(type, out List<UWTexture> pictures))
                    continue;

                foreach (UWTexture picture in pictures)
                {
                    if (picture != null)
                        picture.ZeroIsClear = true;
                }
            }
        }

        /// <summary>The second game's wall and floor textures, T64.TR.</summary>
        public const string Uw2TextureFile = "T64.TR";

        /// <summary>
        /// T64.TR: the .TR header (type 2, the edge, the count) and an offset per texture, as the first
        /// game's files. Its 264 offsets name 256 textures; the last eight point to the file's end,
        /// so a texture whose pixels would run past the end is absent and left
        /// out - they are the last, so every texture keeps its number.
        /// </summary>
        private void ImportTexturesUw2()
        {
            string file = Path.Combine(_uwDataPath, Uw2TextureFile);

            _rawData = File.ReadAllBytes(file);

            int edge = _rawData[1];
            int count = BitConverter.ToUInt16(_rawData, 2);
            List<UWTexture> list = new List<UWTexture>();

            for (int index = 0; index < count; index++)
            {
                long offset = BitConverter.ToUInt32(_rawData, 4 + (index * 4));

                if (offset + (edge * edge) > _rawData.Length)
                    continue;

                byte[] pixels = new byte[edge * edge];
                Array.Copy(_rawData, offset, pixels, 0L, pixels.Length);
                list.Add(new UWTexture(Uw2TextureFile, index, edge, pixels, _palettes, UWTexture.TextureTypes.WALL));
            }

            _textures.Add(TextureFile.Wall64, list);
            _textures.Add(TextureFile.Floor32, list);
        }

        /// <summary>The second game's screens from BYT.ARK under the first game's screen types: the
        /// automap BLNKMAP, character creation CHARGEN, the conversation CONV, the game screen MAIN, the
        /// main menu OPSCR, the two logos PRES1 and PRES2, the two end screens WIN1 and WIN2.</summary>
        private void ImportScreensUw2()
        {
            string archive = Path.Combine(_uwDataPath, UWScreensUw2.ArchiveName);

            if (!File.Exists(archive))
                return;

            UWArk ark = UWArk.Read(archive, UWArk.LayoutEnum.Uw2);

            foreach (KeyValuePair<UWScreensUw2.ScreenEnum, UWTexture.TextureTypes> pair in Uw2ScreenTypes)
            {
                byte[] indices = ark.ReadBlock((int)pair.Key);

                if (indices.Length < UWScreensUw2.ScreenWidth * UWScreensUw2.ScreenHeight)
                    continue;

                _bitmapFiles.Add(pair.Value, new UWTexture(UWScreensUw2.ArchiveName, indices, pair.Value, _palettes,
                    UWScreensUw2.PaletteOf(pair.Key)));
            }
        }

        /// <summary>Which first-game screen type each BYT.ARK screen is served as.</summary>
        public static readonly Dictionary<UWScreensUw2.ScreenEnum, UWTexture.TextureTypes> Uw2ScreenTypes =
            new Dictionary<UWScreensUw2.ScreenEnum, UWTexture.TextureTypes>
        {
            { UWScreensUw2.ScreenEnum.Automap, UWTexture.TextureTypes.BLNKMAP },
            { UWScreensUw2.ScreenEnum.CharacterCreation, UWTexture.TextureTypes.CHARGEN },
            { UWScreensUw2.ScreenEnum.Conversation, UWTexture.TextureTypes.CONV },
            { UWScreensUw2.ScreenEnum.GameScreen, UWTexture.TextureTypes.MAIN },
            { UWScreensUw2.ScreenEnum.MainMenu, UWTexture.TextureTypes.OPSCR },
            { UWScreensUw2.ScreenEnum.OriginLogo, UWTexture.TextureTypes.PRES1 },
            { UWScreensUw2.ScreenEnum.LookingGlassLogo, UWTexture.TextureTypes.PRES2 },
            { UWScreensUw2.ScreenEnum.EndOfGame, UWTexture.TextureTypes.WIN1 },
            { UWScreensUw2.ScreenEnum.EndOfGameSecond, UWTexture.TextureTypes.WIN2 }
        };

        /// <summary>The data files carry the image's upper-case names; on a case-sensitive file
        /// system (Linux) a lower-case pattern finds nothing, so the search ignores case.</summary>
        private static readonly EnumerationOptions s_caseInsensitive = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };

        private void ImportTextures()
        {
            DirectoryInfo directoryInfo = new DirectoryInfo(_uwDataPath);
            FileInfo[] files = directoryInfo.GetFiles("*.TR", s_caseInsensitive);
            files = files.OrderBy((FileInfo n) => n.Name).ToArray();
            for (int num = 0; num < files.Length; num++)
            {
                _rawData = File.ReadAllBytes(files[num].FullName);
                UWTexture.TextureTypes textureType = UWTexture.TextureTypes.WALL;
                if (files[num].Name.StartsWith("F", StringComparison.InvariantCultureIgnoreCase))
                {
                    textureType = UWTexture.TextureTypes.FLOOR;
                }
                byte b = _rawData[1];
                byte[] array = new byte[2];
                Array.Copy(_rawData, 2, array, 0, 2);
                ushort num2 = BitConverter.ToUInt16(array, 0);
                uint[] array2 = new uint[num2];
                for (int num3 = 0; num3 < num2; num3++)
                {
                    array = new byte[4];
                    Array.Copy(_rawData, num3 * 4 + 4, array, 0, 4);
                    array2[num3] = BitConverter.ToUInt32(array, 0);
                }
                List<UWTexture> list = new List<UWTexture>();
                for (int num4 = 0; num4 < num2; num4++)
                {
                    byte[] array3 = new byte[b * b];
                    Array.Copy(_rawData, array2[num4], array3, 0L, b * b);
                    list.Add(new UWTexture(files[num].Name, num4, b, array3, _palettes, textureType));
                }
                _textures.Add((TextureFile)num, list);
            }
        }

        private void ImportImages()
        {
            DirectoryInfo directoryInfo = new DirectoryInfo(_uwDataPath);
            FileInfo[] files = directoryInfo.GetFiles("*.GR", s_caseInsensitive);
            files = files.OrderBy((FileInfo n) => n.Name).ToArray();
            for (int num = 0; num < files.Length; num++)
            {
                if (files[num].Name.Equals("PANELS.GR", StringComparison.InvariantCultureIgnoreCase))
                {
                    ImportPanels(files[num].FullName);
                    continue;
                }

                {
                    byte[] imagefileData = File.ReadAllBytes(files[num].FullName);
                    int mainPaletteIndex = 0;
                    UWTexture.TextureTypes textureTypes;
                    switch (files[num].Name.ToUpper())
                    {
                    case "3DWIN.GR":
                        textureTypes = UWTexture.TextureTypes.THRREDWIN;
                        break;
                    case "ANIMO.GR":
                        textureTypes = UWTexture.TextureTypes.ANIMO;
                        break;
                    case "ARMOR_F.GR":
                        textureTypes = UWTexture.TextureTypes.ARMOR_F;
                        break;
                    case "ARMOR_M.GR":
                        textureTypes = UWTexture.TextureTypes.ARMOR_M;
                        break;
                    case "BODIES.GR":
                        textureTypes = UWTexture.TextureTypes.BODIES;
                        break;
                    case "BUTTONS.GR":
                        textureTypes = UWTexture.TextureTypes.BUTTONS;
                        break;
                    case "CHAINS.GR":
                        textureTypes = UWTexture.TextureTypes.CHAINS;
                        break;
                    case "CHARHEAD.GR":
                        textureTypes = UWTexture.TextureTypes.CHARHEAD;
                        break;
                    case "CHRBTNS.GR":
                        textureTypes = UWTexture.TextureTypes.CHRBTNS;
                        mainPaletteIndex = 3;
                        break;
                    case "COMPASS.GR":
                        textureTypes = UWTexture.TextureTypes.COMPASS;
                        break;
                    case "CONVERSE.GR":
                        textureTypes = UWTexture.TextureTypes.CONVERSE;
                        break;
                    case "CURSORS.GR":
                        textureTypes = UWTexture.TextureTypes.CURSORS;
                        break;
                    case "DOORS.GR":
                        textureTypes = UWTexture.TextureTypes.DOORS;
                        break;
                    case "DRAGONS.GR":
                        textureTypes = UWTexture.TextureTypes.DRAGONS;
                        break;
                    case "EYES.GR":
                        textureTypes = UWTexture.TextureTypes.EYES;
                        break;
                    case "FLASKS.GR":
                        textureTypes = UWTexture.TextureTypes.FLASKS;
                        break;
                    case "GENHEAD.GR":
                        textureTypes = UWTexture.TextureTypes.GENHEAD;
                        break;
                    case "HEADS.GR":
                        textureTypes = UWTexture.TextureTypes.HEADS;
                        break;
                    case "INV.GR":
                        textureTypes = UWTexture.TextureTypes.INV;
                        break;
                    case "LFTI.GR":
                        textureTypes = UWTexture.TextureTypes.LFTI;
                        break;
                    case "OBJECTS.GR":
                        textureTypes = UWTexture.TextureTypes.OBJECTS;
                        break;
                    case "OPBTN.GR":
                        textureTypes = UWTexture.TextureTypes.OPBTN;
                        mainPaletteIndex = 2;
                        break;
                    case "OPTB.GR":
                        textureTypes = UWTexture.TextureTypes.OPTB;
                        break;
                    case "OPTBTNS.GR":
                        textureTypes = UWTexture.TextureTypes.OPTBTNS;
                        break;
                    case "PANELS.GR":
                        textureTypes = UWTexture.TextureTypes.PANELS;
                        break;
                    case "POWER.GR":
                        textureTypes = UWTexture.TextureTypes.POWER;
                        break;
                    case "QUESTION.GR":
                        textureTypes = UWTexture.TextureTypes.QUESTION;
                        break;
                    case "SCRLEDGE.GR":
                        textureTypes = UWTexture.TextureTypes.SCRLEDGE;
                        break;
                    case "SPELLS.GR":
                        textureTypes = UWTexture.TextureTypes.SPELLS;
                        break;
                    case "TMFLAT.GR":
                        textureTypes = UWTexture.TextureTypes.TMFLAT;
                        break;
                    case "TMOBJ.GR":
                        textureTypes = UWTexture.TextureTypes.TMOBJ;
                        break;
                    case "VIEWS.GR":
                        textureTypes = UWTexture.TextureTypes.VIEWS;
                        break;
                    case "WEAPONS.GR":
                        textureTypes = UWTexture.TextureTypes.WEAPONS;
                        break;
                    // The second game's (UW2 plan phase 2 step 1): its weapon pictures under the first
                    // game's type, and two files of its own.
                    case "WEAP.GR":
                        textureTypes = UWTexture.TextureTypes.WEAPONS;
                        break;
                    case "GEMPT.GR":
                        textureTypes = UWTexture.TextureTypes.GEMPT;
                        break;
                    case "GHED.GR":
                        textureTypes = UWTexture.TextureTypes.GHED;
                        break;
                    default:
                        throw new Exception($"Unknown image file. {files[num].Name}");
                    }
                    List<UWTexture> list = ReadImageFile(imagefileData, files[num].Name, _palettes, mainPaletteIndex, textureTypes);
                    if (_imageFiles.ContainsKey(textureTypes))
                    {
                        _imageFiles[textureTypes].AddRange(list);
                    }
                    else
                    {
                        _imageFiles.Add(textureTypes, list);
                    }
                }
            }
        }

        /// <summary>
        /// THE PICTURES OF ONE .GR FILE: the format byte, the
        /// count at 1 and the offsets from 3. It works for any file, the second game's .GR files sharing the format
        /// (Underworld Exhumed, docs/FORMATS.md "Pictures") but not the names this class knows.
        /// </summary>
        public static List<UWTexture> ReadImageFile(byte[] data, string name, UWPalettes palettes, int mainPaletteIndex,
            UWTexture.TextureTypes type)
        {
            UWTexture.UWImageFileFormatEnum imageFileFormat = (UWTexture.UWImageFileFormatEnum)data[0];
            short num2 = BitConverter.ToInt16(data, 1);
            List<UWTexture> list = new List<UWTexture>();
            int num3 = 3;
            for (int num4 = 0; num4 < num2; num4++)
            {
                int offset = BitConverter.ToInt32(data, num3);
                UWTexture picture = new UWTexture(imageFileFormat, ref data, offset, palettes, mainPaletteIndex, type, num4, name);

                picture.IsEmptyEntry = num3 + 8 <= data.Length && BitConverter.ToInt32(data, num3 + 4) == offset;
                list.Add(picture);
                num3 += 4;
            }
            return list;
        }

        private void ImportBitmaps()
        {
            DirectoryInfo directoryInfo = new DirectoryInfo(_uwDataPath);
            FileInfo[] files = directoryInfo.GetFiles("*.BYT", s_caseInsensitive);
            files = files.OrderBy((FileInfo n) => n.Name).ToArray();
            for (int num = 0; num < files.Length; num++)
            {
                int mainPaletteIndex;
                UWTexture.TextureTypes textureTypes;
                switch (files[num].Name.ToUpper())
                {
                case "BLNKMAP.BYT":
                    mainPaletteIndex = 1;
                    textureTypes = UWTexture.TextureTypes.BLNKMAP;
                    break;
                case "CHARGEN.BYT":
                    mainPaletteIndex = 3;
                    textureTypes = UWTexture.TextureTypes.CHARGEN;
                    break;
                case "CONV.BYT":
                    mainPaletteIndex = 0;
                    textureTypes = UWTexture.TextureTypes.CONV;
                    break;
                case "MAIN.BYT":
                    mainPaletteIndex = 0;
                    textureTypes = UWTexture.TextureTypes.MAIN;
                    break;
                case "OPSCR.BYT":
                    mainPaletteIndex = 2;
                    textureTypes = UWTexture.TextureTypes.OPSCR;
                    break;
                case "PRES1.BYT":
                    mainPaletteIndex = 5;
                    textureTypes = UWTexture.TextureTypes.PRES1;
                    break;
                // Palette 6, as the original loads it (UWEDIT.C, LoadBitMap(6, pres2.byt)); 5 and 6
                // of PALS.DAT are byte-identical (Exhumed audit row 33).
                case "PRES2.BYT":
                    mainPaletteIndex = 6;
                    textureTypes = UWTexture.TextureTypes.PRES2;
                    break;
                case "WIN1.BYT":
                    mainPaletteIndex = 7;
                    textureTypes = UWTexture.TextureTypes.WIN1;
                    break;
                case "WIN2.BYT":
                    mainPaletteIndex = 7;
                    textureTypes = UWTexture.TextureTypes.WIN2;
                    break;
                default:
                    throw new Exception($"Unknown image file. {files[num].Name}");
                }
                _bitmapFiles.Add(textureTypes, new UWTexture(files[num].Name, File.ReadAllBytes(files[num].FullName), textureTypes, _palettes, mainPaletteIndex));
            }
        }

        public byte[] GetWallTextureRGB(int index)
        {
            return _textures[TextureFile.Wall64][index].GetRGB();
        }

        public UWColor32[] GetWallTextureUWColor32(int index)
        {
            return _textures[TextureFile.Wall64][index].GetUWColor32();
        }

        public UWColor32[] GetFloorTextureUWColor32(int index)
        {
            return _textures[TextureFile.Floor32][index].GetUWColor32();
        }

        /// <summary>
        /// PANELS.GR: four images of 83x114 each, without an image header (the second game's 79x112 and
        /// a narrow side of 3x112, from the distances between its offsets: 8848 bytes, 336 for the last;
        /// UW2 plan phase 2 step 1).
        /// The size is stored nowhere in
        /// the file - that it is correct is shown by the distance between image starts: 9462 bytes, exactly
        /// 83 times 114. The last image is shorter: it is read as the narrow side of the panel,
        /// PanelEdgeWidth by PanelEdgeHeight (see below). Offsets outside the file are skipped.
        /// </summary>
        private void ImportPanels(string file)
        {
            byte[] data = File.ReadAllBytes(file);

            if (data.Length < 3)
                return;

            int count = BitConverter.ToInt16(data, 1);
            List<UWTexture> panels = new List<UWTexture>();

            for (int index = 0; index < count; index++)
            {
                int offset = BitConverter.ToInt32(data, 3 + (index * 4));

                if (offset < 0 || offset >= data.Length)
                    continue;

                // The last image is the NARROW SIDE of the panel - three pixels wide,
                // 120 high, i.e. six more than the front: the piece of chain hangs
                // from the bottom. It is visible in the middle step of the rotation, when the
                // panel is seen from the side.
                int panelWidth = Game == UWGame.Uw2 ? Uw2PanelWidth : PanelWidth;
                int panelHeight = Game == UWGame.Uw2 ? Uw2PanelHeight : PanelHeight;
                bool isEdge = offset + (panelWidth * panelHeight) > data.Length;

                int width = isEdge ? PanelEdgeWidth : panelWidth;
                int height = isEdge ? (Game == UWGame.Uw2 ? Uw2PanelEdgeHeight : PanelEdgeHeight) : panelHeight;

                if (offset + (width * height) > data.Length)
                    continue;

                byte[] pixels = new byte[width * height];
                Array.Copy(data, offset, pixels, 0, pixels.Length);

                panels.Add(new UWTexture("PANELS.GR", pixels, UWTexture.TextureTypes.PANELS,
                    _palettes, 0, width, height));
            }

            _imageFiles[UWTexture.TextureTypes.PANELS] = panels;
        }

        public const int PanelWidth = 83;

        public const int PanelHeight = 114;

        public const int PanelEdgeWidth = 3;

        public const int PanelEdgeHeight = 120;

        public const int Uw2PanelWidth = 79;

        public const int Uw2PanelHeight = 112;

        public const int Uw2PanelEdgeHeight = 112;

        /// <summary>The words painted into the pictures, in the language (Docs/PICTURE-WORDS-PLAN.md): set by
        /// UWGameData once the fonts are read; null hands every picture out as the files hold it.</summary>
        public UWPictureWords? Words { get; set; }

        /// <summary>A picture as the language shows it (Words): the files' own, or a copy with its painted
        /// words written in the language.</summary>
        public UWTexture GetTextureByType(UWTexture.TextureTypes textureType, int index)
        {
            UWTexture picture = StoredTextureByType(textureType, index);

            return Words == null ? picture : Words.Localize(picture, textureType, index);
        }

        /// <summary>A picture as the files hold it, whatever the language.</summary>
        public UWTexture GetOriginalTextureByType(UWTexture.TextureTypes textureType, int index)
        {
            return StoredTextureByType(textureType, index);
        }

        /// <summary>
        /// A picture as GetTextureByType hands it out, or null where it has none: an index off its file's list, or a kind
        /// this game's files do not have. Whether a picture found is
        /// usable stays the caller's rule: the conversation skips an empty entry, which the second game's CHARHEAD fills
        /// with a whole picture; others ask for pixels or only for a size.
        /// </summary>
        public UWTexture? Find(UWTexture.TextureTypes textureType, int index)
        {
            try
            {
                return GetTextureByType(textureType, index);
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
            catch (KeyNotFoundException)
            {
                return null;
            }
        }

        /// <summary>The mods' extended pictures (UWPictureExtensions, Docs/WIDESCREEN-WEAPONS-PLAN.md): set by the
        /// Unity layer from the mods in force; null for none.</summary>
        public UWPictureExtensions? Extensions { get; set; }

        /// <summary>The mods in force as this game's extended pictures, the originals from these files.</summary>
        public UWPictureExtensions MakeExtensions(UWModSet set)
        {
            return new UWPictureExtensions(set, Game, StoredTextureByType);
        }

        /// <summary>A picture as a mod extends it, or null where no mod does (the original is then the one to draw).</summary>
        public UWExtendedPicture? GetExtendedByType(UWTexture.TextureTypes textureType, int index)
        {
            return Extensions?.Get(textureType, index);
        }

        private UWTexture StoredTextureByType(UWTexture.TextureTypes textureType, int index)
        {
            switch (textureType)
            {
            case UWTexture.TextureTypes.WALL:
                return _textures[TextureFile.Wall64][index];
            case UWTexture.TextureTypes.FLOOR:
                return _textures[TextureFile.Floor32][index];
            case UWTexture.TextureTypes.BLNKMAP:
            case UWTexture.TextureTypes.CHARGEN:
            case UWTexture.TextureTypes.CONV:
            case UWTexture.TextureTypes.MAIN:
            case UWTexture.TextureTypes.OPSCR:
            case UWTexture.TextureTypes.PRES1:
            case UWTexture.TextureTypes.PRES2:
            case UWTexture.TextureTypes.WIN1:
            case UWTexture.TextureTypes.WIN2:
                return _bitmapFiles[textureType];
            default:
                return _imageFiles[textureType][index];
            }
        }

        /// <summary>The pictures of a kind as the language shows them (Words): the files' own list, or a new list
        /// with the pictures that carry words written in the language.</summary>
        public List<UWTexture> GetTexturesByType(UWTexture.TextureTypes textureType)
        {
            List<UWTexture> pictures = StoredTexturesByType(textureType);

            if (Words == null || !Words.HasType(textureType))
                return pictures;

            List<UWTexture> shown = new List<UWTexture>(pictures.Count);

            for (int at = 0; at < pictures.Count; at++)
                shown.Add(Words.Localize(pictures[at], textureType, at));

            return shown;
        }

        private List<UWTexture> StoredTexturesByType(UWTexture.TextureTypes textureType)
        {
            switch (textureType)
            {
            case UWTexture.TextureTypes.WALL:
                return _textures[TextureFile.Wall64];
            case UWTexture.TextureTypes.FLOOR:
                return _textures[TextureFile.Floor32];
            case UWTexture.TextureTypes.BLNKMAP:
            case UWTexture.TextureTypes.CHARGEN:
            case UWTexture.TextureTypes.CONV:
            case UWTexture.TextureTypes.MAIN:
            case UWTexture.TextureTypes.OPSCR:
            case UWTexture.TextureTypes.PRES1:
            case UWTexture.TextureTypes.PRES2:
            case UWTexture.TextureTypes.WIN1:
            case UWTexture.TextureTypes.WIN2:
                return new List<UWTexture> { _bitmapFiles[textureType] };
            default:
                return _imageFiles[textureType];
            }
        }
    }
}
