using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE WORDS PAINTED INTO THE PICTURES (UWPictureWords, Docs/PICTURE-WORDS-PLAN.md): English
    /// hands out every picture unchanged; the English words written anew over their own lettering give the
    /// original pictures back (where the original placed them by the rule); a translated text changes the
    /// picture and fits or is reported.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPictureWords(DataImport data)
        {
            Check.Group("Words painted into the pictures (UWPictureWords - Docs/PICTURE-WORDS-PLAN.md)");

            UWPictureWords words = data?.GameData.Textures?.Words;

            if (words == null)
            {
                Check.Fail("picture words", "no textures or no words");

                return;
            }

            UWText.UseEnglish();
            CheckPicturePack(data);

            // English: the same objects as the files hold.
            int pictures = 0;
            List<string> changed = new List<string>();

            foreach ((UWTexture.TextureTypes Type, int Index) picture in words.Pictures)
            {
                pictures++;

                if (!ReferenceEquals(data.GameData.Textures.GetTextureByType(picture.Type, picture.Index),
                        data.GameData.Textures.GetOriginalTextureByType(picture.Type, picture.Index)))
                    changed.Add(picture.Type + " " + picture.Index.ToString("X2"));
            }

            Check.Str("English: every picture with words handed out as the files hold it (" + pictures + " pictures)", string.Join(", ", changed),
                string.Empty);

            // The English written anew over its own lettering: which pictures come back pixel for pixel.
            List<string> differ = new List<string>();
            int same = 0;

            foreach ((UWTexture.TextureTypes Type, int Index) picture in words.Pictures)
            {
                UWTexture original = data.GameData.Textures.GetOriginalTextureByType(picture.Type, picture.Index);
                UWTexture written = words.Write(original, words.BoxesOf(picture.Type, picture.Index), UWText.English, id => string.Empty);
                int differing = 0;

                for (int at = 0; written != null && at < original.PaletteIndices.Length; at++)
                {
                    if (written.PaletteIndices[at] != original.PaletteIndices[at])
                        differing++;
                }

                if (differing == 0)
                    same++;
                else
                    differ.Add((picture.Type == UWTexture.TextureTypes.OPTBTNS ? string.Empty : picture.Type + "-") + picture.Index.ToString("X2") + ":"
                        + differing);
            }

            differ.Sort(System.StringComparer.Ordinal);
            Check.Str("the English written anew: " + same + " of " + pictures + " pictures pixel for pixel, the others as pinned (picture:pixels)",
                string.Join(" ", differ), PictureWordsDiffering);

            // A translated text changes the picture, broken to fit the button.
            UWPictureWords.Box[] saveBoxes = words.BoxesOf(UWTexture.TextureTypes.OPTBTNS, 0x06);
            UWTexture save = data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.OPTBTNS, 0x06);
            UWTexture german = words.Write(save, saveBoxes, id => "Spiel sichern", UWText.English);

            Check.Bool("a translated text: the picture changes", german != null && !ReferenceEquals(german, save), true);
            Check.Str("... its lines", string.Join("|", words.Lines("Spiel sichern", saveBoxes[0].Width)), "SPIEL|SICHERN");
            Check.Bool("... it fits the button", words.Fits(saveBoxes[0], "Spiel sichern", out int _, out int _), true);
            Check.Bool("... a word too wide does not (SPEICHERN, 37 pixels in 29)", words.Fits(saveBoxes[0], "Spiel speichern", out int _, out int _), false);
            Check.Bool("... nor three lines in a button", words.Fits(saveBoxes[0], "Zurueck zum Spiel", out int _, out int _), false);

            // The German file's words fit their buttons.
            string root = CheckContext.ProjectRoot;
            string germanPath = root == null ? null : System.IO.Path.Combine(root, "Languages", "de.tsv");

            if (germanPath == null || !System.IO.File.Exists(germanPath))
            {
                Check.Pass("German: the pictures' words fit", "skipped - no source tree");

                return;
            }

            UWText.UseLanguage("de", UWText.LoadLanguage("de", germanPath));

            List<string> over = new List<string>();
            int measured = 0;

            foreach (UWClassicFit.Entry entry in UWClassicFit.MeasurePictures(words))
            {
                measured++;

                if (entry.IsOver)
                    over.Add(entry.Key + " \"" + entry.Text + "\"");
            }

            UWText.UseEnglish();
            Check.Str("German: the pictures' words fit (" + measured + " boxes measured)", string.Join(", ", over), string.Empty);
            Check.Bool("... every word of the pictures has a German one", measured >= 32, true);
        }

        /// <summary>A language's pictures for the checks: named files with their pixels.</summary>
        private sealed class FakePictureFiles : IUWPictureFilesPort
        {
            public readonly Dictionary<string, (int W, int H, UWColor32[] Pixels)> Files = new Dictionary<string, (int, int, UWColor32[])>();

            public bool Has(string fileName)
            {
                return Files.ContainsKey(fileName);
            }

            public bool TryRead(string fileName, out int width, out int height, out UWColor32[] pixels)
            {
                bool found = Files.TryGetValue(fileName, out (int W, int H, UWColor32[] Pixels) file);

                width = file.W;
                height = file.H;
                pixels = file.Pixels;

                return found;
            }
        }

        /// <summary>A LANGUAGE'S OWN PICTURES (UWPicturePack): the names as uwdump exports them, the
        /// PNG size from its header, the colours taken back to the picture's palette, and a picture of the
        /// language winning over the words written anew - one of another size left out.</summary>
        private static void CheckPicturePack(DataImport data)
        {
            Check.Str("pack: names of a picture and a screen", UWPicturePack.FileName(UWTexture.TextureTypes.OPBTN, 0) + " "
                + UWPicturePack.FileName(UWTexture.TextureTypes.WIN1, 0) + " " + UWPicturePack.FileName(UWTexture.TextureTypes.OPTBTNS, 0x3C),
                "OPBTN_00.png WIN1.png OPTBTNS_3C.png");

            bool firstParsed = UWPicturePack.TryParse("optbtns_3c.png", out UWTexture.TextureTypes firstType, out int firstIndex);
            bool secondParsed = UWPicturePack.TryParse("WIN1.png", out UWTexture.TextureTypes secondType, out int secondIndex);

            Check.Str("pack: names read back; a screen with a number, a name of nothing and no PNG refused",
                firstParsed + " " + firstType + " " + firstIndex + " " + secondParsed + " " + secondType + " " + secondIndex + " " + UWPicturePack.TryParse("WIN1_00.png", out _, out _) + " "
                + UWPicturePack.TryParse("NOTHING_00.png", out _, out _) + " " + UWPicturePack.TryParse("OPBTN_00.bmp", out _, out _),
                "True OPTBTNS 60 True WIN1 0 False False False");

            byte[] header = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 1, 0x40, 0, 0, 0, 0xC8 };

            Check.Str("pack: a PNG's size from its header", UWPicturePack.TryReadPngSize(header, out int w, out int h) + " " + w + "x" + h, "True 320x200");

            UWTexture menu = data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.OPBTN, 2);
            UWColor32[] colours = menu.GetUWColor32();
            byte[] backIndices = UWPicturePack.ToIndices(menu, colours);
            UWColor32[] palette = menu.PaletteColours();
            int differing = 0;

            for (int at = 0; at < colours.Length; at++)
            {
                UWColor32 back = palette[backIndices[at]];

                if (colours[at].A >= 128 && (back.R != colours[at].R || back.G != colours[at].G || back.B != colours[at].B))
                    differing++;
            }

            Check.Int("pack: the main menu's caption taken back to its palette, every colour its own", differing, 0);

            // A picture of the language wins over the words; another size is left out.
            UWPictureWords words = data.GameData.Textures.Words;
            FakePictureFiles files = new FakePictureFiles();
            UWColor32[] red = new UWColor32[menu.Width * menu.Height];

            for (int at = 0; at < red.Length; at++)
                red[at] = new UWColor32(255, 0, 0, 255);

            files.Files["OPBTN_02.png"] = (menu.Width, menu.Height, red);
            files.Files["OPBTN_03.png"] = (menu.Width + 1, menu.Height, red);

            UWPictureWords.Files = files;

            try
            {
                UWTexture shown = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OPBTN, 2);
                UWTexture wrongSize = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OPBTN, 3);
                UWColor32[] shownColours = shown.GetUWColor32();
                bool uniform = System.Array.TrueForAll(shownColours, colour => colour.R == shownColours[0].R && colour.G == shownColours[0].G && colour.B == shownColours[0].B);

                Check.Str("pack: the language's picture shown (all red, so one palette colour); another size left as the original",
                    (!ReferenceEquals(shown, menu)) + " " + uniform + " "
                    + ReferenceEquals(wrongSize, data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.OPBTN, 3)),
                    "True True True");
                Check.Bool("... and named in the problems", UWPictureWords.FileProblems.Exists(problem => problem.StartsWith("OPBTN_03.png")), true);
            }
            finally
            {
                UWPictureWords.Files = null;
            }

            Check.Bool("pack: none in force, the original again", ReferenceEquals(data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OPBTN, 2), menu), true);
        }

        /// <summary>The pictures the English written anew does not give back pixel for pixel, with the pixels
        /// that differ - PINNED, so a change of the finding, painting or writing shows here. The
        /// original's lettering is not quite FONT4X5P: its O is three columns wide, not four, its blanks vary,
        /// some single lines sit a row higher (MUSIC) and the headings are spaced by hand; the backgrounds
        /// (01 to 05) hold several boxes. The style is the same as the originals'.</summary>
        private const string PictureWordsDiffering = "01:278 02:53 03:240 04:204 05:509 08:37 09:37 0A:72 0B:72 0C:21 0D:21 0E:82 0F:82 10:66 11:66 "
            + "14:10 15:10 16:10 17:10 1A:40 1B:40 1C:40 1D:40 26:22 27:22 2E:167 2F:146 30:153 31:127 32:95 33:147 34:167 35:152 36:100 37:164 38:164 "
            + "3B:31 3C:31 BLNKMAP-00:206 PANELS-02:170";
    }
}
