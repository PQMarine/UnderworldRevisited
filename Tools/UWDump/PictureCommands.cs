using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class Program
    {
        /// <summary>
        /// pictures: a picture file of the data folder as PNGs,
        /// one per picture, to measure the interface against - a .GR file by name (COMPASS.GR, OPTB.GR)
        /// in palette 0 or the one given with --palette, or with BYT the second game's BYT.ARK screens
        /// in their own palettes. Each PNG is named after the file and the picture's number in hex.
        /// </summary>
        private static int DumpPictures(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            string paletteOption = TakeOption(args, "--palette");

            if (args.Count == 0 || outputPath == null)
            {
                Console.Error.WriteLine("pictures <NAME.GR|BYT> --out dir [--palette n]");

                return 1;
            }

            string name = args[0].ToUpperInvariant();
            UWPalettes palettes = new UWPalettes(context.DataPath);
            int palette = paletteOption != null ? int.Parse(paletteOption) : 0;
            List<KeyValuePair<string, UWTexture>> pictures = new List<KeyValuePair<string, UWTexture>>();

            Directory.CreateDirectory(outputPath);

            // The first game's panels (PANELS.GR has no picture header) and its .BYT screens: as the game reads
            // them, in their own palettes (for a language's own pictures - see picture-template).
            UWTexture.TextureTypes gameType = default;
            bool fromGame = context.Game.Game == UWGame.Uw1 && paletteOption == null
                && UWPicturePack.TryParse(Path.GetFileNameWithoutExtension(name) + (name.EndsWith(".BYT") ? ".png" : "_00.png"), out gameType, out int _)
                && (gameType == UWTexture.TextureTypes.PANELS || UWPicturePack.IsScreen(gameType));

            if (fromGame)
            {
                List<UWTexture> list = context.Data.GameData.Textures.GetTexturesByType(gameType);

                for (int at = 0; list != null && at < list.Count; at++)
                {
                    UWTexture picture = context.Data.GameData.Textures.GetOriginalTextureByType(gameType, at);

                    pictures.Add(new KeyValuePair<string, UWTexture>(Path.GetFileNameWithoutExtension(UWPicturePack.FileName(gameType, at)), picture));
                }
            }
            else if (name == "BYT")
            {
                UWTextures textures = new UWTextures(context.DataPath, palettes, context.Game.Game);

                foreach (KeyValuePair<UWScreensUw2.ScreenEnum, UWTexture.TextureTypes> pair in UWTextures.Uw2ScreenTypes)
                {
                    UWTexture screen = textures.GetTextureByType(pair.Value, 0);

                    if (screen != null)
                        pictures.Add(new KeyValuePair<string, UWTexture>(string.Format("BYT_{0:X2}_{1}", (int)pair.Key, pair.Key), screen));
                }
            }
            else
            {
                string file = Path.Combine(context.DataPath, name);

                if (!File.Exists(file))
                {
                    Console.Error.WriteLine("No " + file + ".");

                    return 2;
                }

                List<UWTexture> list = UWTextures.ReadImageFile(File.ReadAllBytes(file), name, palettes, palette, UWTexture.TextureTypes.OBJECTS);

                for (int at = 0; at < list.Count; at++)
                    pictures.Add(new KeyValuePair<string, UWTexture>(string.Format("{0}_{1:X2}", Path.GetFileNameWithoutExtension(name), at), list[at]));
            }

            foreach (KeyValuePair<string, UWTexture> pair in pictures)
            {
                UWTexture picture = pair.Value;

                if (picture == null || picture.Width <= 0 || picture.Height <= 0 || !picture.HasPixels)
                {
                    Console.WriteLine(pair.Key + ": empty");

                    continue;
                }

                UWColor32[] colours = picture.GetUWColor32();
                byte[] rgba = new byte[picture.Width * picture.Height * 4];

                for (int pixel = 0; pixel < colours.Length && pixel < picture.Width * picture.Height; pixel++)
                {
                    rgba[(pixel * 4) + 0] = colours[pixel].R;
                    rgba[(pixel * 4) + 1] = colours[pixel].G;
                    rgba[(pixel * 4) + 2] = colours[pixel].B;
                    rgba[(pixel * 4) + 3] = colours[pixel].A;
                }

                PngWriter.Write(Path.Combine(outputPath, pair.Key + ".png"), picture.Width, picture.Height, rgba, false);
                Console.WriteLine(pair.Key + ": " + picture.Width + " x " + picture.Height);
            }

            return 0;
        }

        /// <summary>
        /// uwdump weapon-frames [path] --out dir [--both-hands] (GitHub issue 16): the first game's WEAPONS.GR sorted as the game reads it
        /// (UWWeaponAnimations, UWWeaponAnimation) - a folder per weapon, the files numbered in the order of
        /// the moves (01 to 28: three attacks of 4 wind-up and 5 swing pictures, then the ready pose), each
        /// still named after its picture (WEAPONS_xx), which is what a pack names. The hex names would sort out of order
        /// in a file manager (WEAPONS_0A before WEAPONS_01), hence the numbering.
        /// Only the right hand: the
        /// left mirrors it (--both-hands writes it too). The 1x1 placeholders are left out.
        /// </summary>
        private static int WeaponFrames(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            bool both = args.Remove("--both-hands");

            if (outputPath == null)
            {
                Console.Error.WriteLine("weapon-frames --out dir [--both-hands]");

                return 1;
            }

            if (context.Game.Game != UWGame.Uw1)
            {
                Console.Error.WriteLine("weapon-frames knows the first game's WEAPONS.GR only.");

                return 2;
            }

            string file = Path.Combine(context.DataPath, "WEAPONS.GR");
            List<UWTexture> list = UWTextures.ReadImageFile(File.ReadAllBytes(file), "WEAPONS.GR", new UWPalettes(context.DataPath), 0,
                UWTexture.TextureTypes.WEAPONS);
            string[] weapons = { "1 Sword", "2 Axe", "3 Mace", "4 Fist" };
            string[] attacks = { "slash", "bash", "thrust" };
            int written = 0;
            int empty = 0;

            for (int record = 0; record < (both ? 8 : 4); record++)
            {
                string hand = record < 4 ? "Right hand" : "Left hand (mirrors the right)";
                string folder = Path.Combine(outputPath, hand, weapons[record % 4]);

                Directory.CreateDirectory(folder);

                for (int at = 0; at < 28; at++)
                {
                    int index = (record * 28) + at;
                    UWTexture picture = index < list.Count ? list[index] : null;

                    if (picture == null || picture.Width <= 1 || picture.Height <= 1 || !picture.HasPixels)
                    {
                        empty++;
                        continue;
                    }

                    string move = at == 27 ? "ready"
                        : attacks[at / 9] + (at % 9 < 4 ? " wind-up " + ((at % 9) + 1) : " swing " + ((at % 9) - 3));
                    string name = string.Format("{0:00} {1} - WEAPONS_{2:X2}.png", at + 1, move, index);

                    WriteRgbaPng(Path.Combine(folder, name), picture);
                    written++;
                }
            }

            Console.WriteLine(written + " pictures written to " + outputPath + ", " + empty + " empty placeholders left out.");

            return 0;
        }

        private static void WriteRgbaPng(string path, UWTexture picture)
        {
            UWColor32[] colours = picture.GetUWColor32();
            byte[] rgba = new byte[picture.Width * picture.Height * 4];

            for (int pixel = 0; pixel < colours.Length && pixel < picture.Width * picture.Height; pixel++)
            {
                rgba[(pixel * 4) + 0] = colours[pixel].R;
                rgba[(pixel * 4) + 1] = colours[pixel].G;
                rgba[(pixel * 4) + 2] = colours[pixel].B;
                rgba[(pixel * 4) + 3] = colours[pixel].A;
            }

            PngWriter.Write(path, picture.Width, picture.Height, rgba, false);
        }

        /// <summary>
        /// uwdump picture-template [path] --out dir: the pictures with English painted into them, as a language's
        /// own pictures are named (Languages/&lt;code&gt;/pictures, UWPicturePack): the options panel's buttons and
        /// headings, the stats page, the map, the main menu's captions and the congratulations at the end - from
        /// the player's own game, in the game's palettes. Paint over them, keep the size, and put those you
        /// changed into the language's pictures folder; the game takes the nearest palette colour for each
        /// pixel. The words the game writes anew from the texts (picture.*) need no picture.
        /// </summary>
        private static int PictureTemplate(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");

            if (outputPath == null)
            {
                Console.Error.WriteLine("picture-template --out dir");

                return 1;
            }

            UWPictureWords words = context.Data.GameData.Textures.Words;

            if (words == null)
            {
                Console.Error.WriteLine("No pictures to translate for this game.");

                return 2;
            }

            Directory.CreateDirectory(outputPath);

            int count = 0;

            foreach ((UWTexture.TextureTypes Type, int Index) translatable in words.TranslatablePictures)
            {
                UWTexture picture = context.Data.GameData.Textures.GetOriginalTextureByType(translatable.Type, translatable.Index);

                if (picture == null || picture.Width <= 0 || picture.Height <= 0)
                    continue;

                UWColor32[] colours = picture.GetUWColor32();
                byte[] rgba = new byte[picture.Width * picture.Height * 4];

                for (int pixel = 0; pixel < colours.Length && pixel < picture.Width * picture.Height; pixel++)
                {
                    rgba[(pixel * 4) + 0] = colours[pixel].R;
                    rgba[(pixel * 4) + 1] = colours[pixel].G;
                    rgba[(pixel * 4) + 2] = colours[pixel].B;
                    rgba[(pixel * 4) + 3] = colours[pixel].A;
                }

                PngWriter.Write(Path.Combine(outputPath, UWPicturePack.FileName(translatable.Type, translatable.Index)), picture.Width, picture.Height, rgba, false);
                count++;
            }

            Console.WriteLine(count + " pictures written to " + outputPath + " - from your own game, not to be published as they are; put the ones"
                + " you painted into Languages/<code>/" + UWPicturePack.FolderName);

            return 0;
        }

        /// <summary>The checks of a language's own pictures (validate-tsv): every file names a picture of the game,
        /// in its size. Warnings and errors counted into the caller's.</summary>
        private static void CheckPictureFolder(DumpContext context, string folder, ref int errors, ref int warnings)
        {
            if (folder == null || !Directory.Exists(folder))
                return;

            int checkedCount = 0;

            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                string name = Path.GetFileName(file);

                if (!UWPicturePack.TryParse(name, out UWTexture.TextureTypes type, out int index))
                {
                    Console.WriteLine("warning: picture " + name + ": names no picture of the game (NAME_NN.png for a .GR picture, NAME.png for a .BYT screen) - not used");
                    warnings++;
                    continue;
                }

                UWTexture picture = null;

                try
                {
                    picture = context.Data.GameData.Textures.GetOriginalTextureByType(type, index);
                }
                catch
                {
                    picture = null;
                }

                if (picture == null)
                {
                    Console.WriteLine("warning: picture " + name + ": the game has no such picture - not used");
                    warnings++;
                    continue;
                }

                if (!UWPicturePack.TryReadPngSize(File.ReadAllBytes(file), out int width, out int height))
                {
                    Console.WriteLine("error: picture " + name + ": no PNG");
                    errors++;
                    continue;
                }

                checkedCount++;

                if (width != picture.Width || height != picture.Height)
                {
                    Console.WriteLine("error: picture " + name + ": " + width + " x " + height + ", the original is " + picture.Width + " x "
                        + picture.Height + " - the game keeps the original");
                    errors++;
                }
            }

            Console.WriteLine("pictures of " + folder + ": " + checkedCount + " checked");
        }
    }
}
