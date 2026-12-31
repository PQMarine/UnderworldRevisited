using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class Program
    {
        /// <summary>
        /// palette (GitHub issue 16): the palettes of PALS.DAT from the player's own game folder as a GIMP palette
        /// (.gpl, also read by Krita, Aseprite and others) and an Adobe Color Table (.act, 768 bytes, 256 times
        /// R G B). The colours are the ones the pictures command writes into its PNGs (UWPalette: the file's six
        /// bits shifted up by two), so a colour picked from a PNG is in the palette exactly. Index 0 is the
        /// pictures' transparent colour. Palette 0 unless a number or "all" is given; the files are named
        /// after the game and the palette's number.
        /// </summary>
        private static int DumpPalette(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");

            if (outputPath == null)
            {
                Console.Error.WriteLine("palette [n|all] --out dir");

                return 1;
            }

            UWPalettes palettes = new UWPalettes(context.DataPath);
            int count = PaletteCount(context.DataPath);
            List<int> wanted = new List<int>();

            if (args.Count == 0)
                wanted.Add(0);
            else if (args[0].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                for (int at = 0; at < count; at++)
                    wanted.Add(at);
            }
            else if (int.TryParse(args[0], out int one) && one >= 0 && one < count)
                wanted.Add(one);
            else
            {
                Console.Error.WriteLine("No palette " + args[0] + " - 0 to " + (count - 1) + " or all.");

                return 1;
            }

            Directory.CreateDirectory(outputPath);

            string game = context.Game.Game == UWGame.Uw2 ? "UW2" : "UW1";

            foreach (int palette in wanted)
            {
                string basePath = Path.Combine(outputPath, game + "_palette_" + palette);
                byte[] act = new byte[256 * 3];
                StringBuilder gpl = new StringBuilder();

                gpl.Append("GIMP Palette\n");
                gpl.Append("Name: Ultima Underworld " + (game == "UW2" ? "II " : string.Empty) + "palette " + palette + "\n");
                gpl.Append("Columns: 16\n");
                gpl.Append("# From PALS.DAT by uwdump (Underworld Revisited); index 0 is the pictures' transparent colour.\n");

                for (int index = 0; index < 256; index++)
                {
                    byte[] rgb = palettes.GetMainPaletteRGB(palette, index);

                    act[(index * 3) + 0] = rgb[0];
                    act[(index * 3) + 1] = rgb[1];
                    act[(index * 3) + 2] = rgb[2];
                    gpl.AppendFormat("{0,3} {1,3} {2,3}\tIndex {3}\n", rgb[0], rgb[1], rgb[2], index);
                }

                File.WriteAllText(basePath + ".gpl", gpl.ToString(), new UTF8Encoding(false));
                File.WriteAllBytes(basePath + ".act", act);
                Console.WriteLine(basePath + ".gpl, .act");
            }

            return 0;
        }

        /// <summary>How many palettes PALS.DAT holds, 768 bytes each.</summary>
        private static int PaletteCount(string dataPath)
        {
            return (int)(new FileInfo(Path.Combine(dataPath, "PALS.DAT")).Length / 768);
        }
    }
}
