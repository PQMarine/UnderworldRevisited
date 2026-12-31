#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S FULL SCREENS: BYT.ARK holds them as
    /// 320 x 200 screens of palette indices, 64000 bytes each, compressed (Underworld Exhumed,
    /// docs/FORMATS.md, "Pictures"). The main menu is block 5 with palette 2 of
    /// PALS.DAT (MAINMENU.C:150-160 reads the block and the palette, then draws the OPBTN buttons over
    /// it).
    ///
    /// EVERY SCREEN: the blocks as their callers name them, each with the
    /// palette it is shown with (FORMATS.md's table: the automap 1, character creation 3, the main menu
    /// 2, the Origin logo 5, the Looking Glass logo 6, the first end screen 7; the conversation screen,
    /// the game screen and the second end screen in the palette of the moment - the game's own, 0).
    /// Blocks 3 and 10 are empty.
    /// </summary>
    public static class UWScreensUw2
    {
        public const string ArchiveName = "BYT.ARK";

        public const int ScreenWidth = 320;

        public const int ScreenHeight = 200;

        public const int MainMenuBlock = 5;

        public const int MainMenuPalette = 2;

        /// <summary>The palette of the moment: the game's own.</summary>
        public const int CurrentPalette = 0;

        public enum ScreenEnum
        {
            Automap = 0,
            CharacterCreation = 1,
            Conversation = 2,
            GameScreen = 4,
            MainMenu = 5,
            OriginLogo = 6,
            LookingGlassLogo = 7,
            EndOfGame = 8,
            EndOfGameSecond = 9
        }

        /// <summary>The palette a screen is shown with.</summary>
        public static int PaletteOf(ScreenEnum screen)
        {
            switch (screen)
            {
                case ScreenEnum.Automap: return 1;
                case ScreenEnum.CharacterCreation: return 3;
                case ScreenEnum.MainMenu: return MainMenuPalette;
                case ScreenEnum.OriginLogo: return 5;
                case ScreenEnum.LookingGlassLogo: return 6;
                case ScreenEnum.EndOfGame: return 7;
                default: return CurrentPalette;
            }
        }

        /// <summary>A screen of the data folder dataPath in its palette, opaque; null when a file is
        /// missing or the block is not a full screen.</summary>
        public static UWPicture? Screen(string dataPath, ScreenEnum screen)
        {
            string folder = dataPath ?? string.Empty;
            string archive = Path.Combine(folder, ArchiveName);

            if (!File.Exists(archive))
                return null;

            byte[] indices = UWArk.Read(archive, UWArk.LayoutEnum.Uw2).ReadBlock((int)screen);

            if (indices.Length < ScreenWidth * ScreenHeight)
                return null;

            return FromIndices(indices, new UWPalettes(folder).GetPalette(PaletteOf(screen)));
        }

        /// <summary>The main menu screen of the data folder dataPath, opaque; null when a file is
        /// missing or the block is not a full screen.</summary>
        public static UWPicture? MainMenu(string dataPath)
        {
            return Screen(dataPath, ScreenEnum.MainMenu);
        }

        /// <summary>A screen of palette indices in colours, every pixel opaque: a full screen has no
        /// transparent colour.</summary>
        public static UWPicture FromIndices(byte[] indices, UWPalette palette)
        {
            UWPicture picture = new UWPicture(ScreenWidth, ScreenHeight);

            for (int at = 0; at < ScreenWidth * ScreenHeight; at++)
            {
                UWColor32 colour = palette.GetUWColor(indices[at]);

                picture.Pixels[at] = new UWColor32(colour.R, colour.G, colour.B, 255);
            }

            return picture;
        }
    }
}
