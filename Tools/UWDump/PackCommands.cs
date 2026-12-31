using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PICTURE PACK TOOLS (Docs/WIDESCREEN-WEAPONS-PLAN.md section 5): weapon-guide shows
    /// where each weapon picture lies on a wide screen, pack-strip turns whole painted pictures into a pack of
    /// only the new pixels, pack-check reports what the game would make of a pack. All from the player's own
    /// installation; nothing of the original goes into a pack.
    /// </summary>
    public static partial class Program
    {
        /// <summary>The modern scheme's weapon view (UWModernWeaponView): the original's 172 x 112 view, its height
        /// 0.8 of the screen's, its pixels 1/1.2 as wide as high.</summary>
        private const int GuideViewWidth = 172;

        private const int GuideViewHeight = 112;

        private const double GuideWeaponScale = 0.8;

        private const double GuidePixelAspect = 1.0 / 1.2;

        private static readonly string[] s_guideWeapons = { "1 Sword", "2 Axe", "3 Mace", "4 Fist" };

        private static readonly string[] s_guideAttacks = { "slash", "bash", "thrust" };

        /// <summary>A picture's move as weapon-frames names it: "05 slash swing 1".</summary>
        private static string MoveName(int at)
        {
            return string.Format("{0:00} {1}", at + 1, at == 27 ? "ready"
                : s_guideAttacks[at / 9] + (at % 9 < 4 ? " wind-up " + ((at % 9) + 1) : " swing " + ((at % 9) - 3)));
        }

        /// <summary>Half a screen's width in the pictures' pixels, for an aspect ratio, at the modern scheme's scale.</summary>
        private static int HalfScreen(double aspect)
        {
            return (int)Math.Round(aspect * (GuideViewHeight / GuideWeaponScale) / GuidePixelAspect / 2.0);
        }

        /// <summary>How close to the view's border a picture's edge counts as cut: one pixel - the sword's raised blade
        /// (WEAPONS_0E, 112 rows) starts one row below the view's top and ends flat there.</summary>
        private const int GuideCutReach = 1;

        /// <summary>
        /// A CUT EDGE (weapon-guide, pack-check): the picture's border on the original view's border with opaque pixels
        /// on it - there the original ends where the weapon or the arm goes on. A border inside the view is only the
        /// picture's tight crop, and the view's bottom is the screen's own in the modern scheme. x, y: the picture's
        /// place in the view (WEAPONS.DAT: X from the view's left, Y its top above the view's bottom).
        /// </summary>
        private static (bool Left, bool Right, bool Top) CutEdges(UWTexture picture, WeaponCoordinate place)
        {
            UWColor32[] pixels = picture.GetUWColor32();
            int topY = GuideViewHeight - place.Y;
            bool left = false, right = false, top = false;

            for (int y = 0; y < picture.Height; y++)
            {
                left |= place.X <= GuideCutReach && pixels[y * picture.Width].A != 0;
                right |= place.X + picture.Width >= GuideViewWidth - GuideCutReach && pixels[(y * picture.Width) + picture.Width - 1].A != 0;
            }

            for (int x = 0; x < picture.Width; x++)
                top |= topY <= GuideCutReach && pixels[x].A != 0;

            return (left, right, top);
        }

        // ------------------------------------------------- weapon-guide

        /// <summary>The guides' labels: a tiny pixel font of its own (five rows, the letters the labels need).</summary>
        private static readonly Dictionary<char, string[]> s_guideGlyphs = new Dictionary<char, string[]>
        {
            ['1'] = new[] { ".#.", "##.", ".#.", ".#.", "###" },
            ['2'] = new[] { "##.", "..#", ".#.", "#..", "###" },
            ['3'] = new[] { "##.", "..#", ".#.", "..#", "##." },
            ['4'] = new[] { "#.#", "#.#", "###", "..#", "..#" },
            ['6'] = new[] { ".##", "#..", "###", "#.#", "###" },
            ['9'] = new[] { "###", "#.#", "###", "..#", "##." },
            [':'] = new[] { ".", "#", ".", "#", "." },
            [' '] = new[] { ".", ".", ".", ".", "." },
            ['C'] = new[] { ".##", "#..", "#..", "#..", ".##" },
            ['E'] = new[] { "###", "#..", "##.", "#..", "###" },
            ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" },
            ['T'] = new[] { "###", ".#.", ".#.", ".#.", ".#." },
            ['U'] = new[] { "#.#", "#.#", "#.#", "#.#", "###" },
            ['V'] = new[] { "#.#", "#.#", "#.#", "#.#", ".#." },
            ['W'] = new[] { "#...#", "#...#", "#.#.#", "#.#.#", ".#.#." },
        };

        /// <summary>
        /// uwdump weapon-guide [path] --out dir [--scale n]: every right-hand weapon picture at its place on a 21:9
        /// screen as the modern scheme draws it (raised, no sway), one PNG each in weapon-frames' folders and names,
        /// with the original's view (white), a 4:3 screen (grey), a 16:9 screen (yellow) and the canvas as 21:9 (red), each
        /// named in its colour at the top;
        /// a picture's cut edges - opaque pixels where it meets the view's edge, where the weapon or the arm goes on -
        /// in magenta.
        /// edges.txt lists each picture's place, its cut edges and how many pixels reach each screen's edge.
        /// </summary>
        private static int WeaponGuide(DumpContext context, List<string> args)
        {
            string outputFolder = TakeOption(args, "--out");
            string scaleOption = TakeOption(args, "--scale");
            int scale = 2;

            if (outputFolder == null || (scaleOption != null && (!int.TryParse(scaleOption, out scale) || scale < 1 || scale > 8)))
            {
                Console.Error.WriteLine("weapon-guide --out dir [--scale 1-8]");

                return 1;
            }

            if (context.Game.Game != UWGame.Uw1)
            {
                Console.Error.WriteLine("weapon-guide knows the first game's weapons only.");

                return 2;
            }

            List<WeaponCoordinate> places = UWWeaponAnimations.ReadUw1Coordinates(context.DataPath);
            int half43 = HalfScreen(4.0 / 3.0), half169 = HalfScreen(16.0 / 9.0), half219 = HalfScreen(21.0 / 9.0);
            int width = half219 * 2;
            int height = (int)Math.Round(GuideViewHeight / GuideWeaponScale);
            int centre = half219;
            int viewLeft = centre - (GuideViewWidth / 2);
            int viewTop = height - GuideViewHeight;
            StringBuilder report = new StringBuilder();

            report.AppendLine("WEAPON PICTURES ON A WIDE SCREEN (uwdump weapon-guide)");
            report.AppendLine();
            report.AppendLine("The modern scheme draws the original's 172 x 112 view at 0.8 of the screen's height, its pixels 1/1.2 as wide");
            report.AppendLine("as high. In the pictures' own pixels a screen is " + height + " rows high and, from its middle to its edge,");
            report.AppendLine("  4:3   " + half43 + " pixels");
            report.AppendLine("  16:9  " + half169 + " pixels");
            report.AppendLine("  21:9  " + half219 + " pixels");
            report.AppendLine("The original's view reaches " + (GuideViewWidth / 2) + " to each side; its top is " + viewTop + " rows below the screen's top.");
            report.AppendLine();
            report.AppendLine("Per picture: its place on the screen (x from the left edge of a 21:9 screen, y from the top), its cut edges");
            report.AppendLine("(opaque pixels where it meets the view's edge: there the original ends and the weapon or the arm goes on),");
            report.AppendLine("and for a cut edge how many pixels it needs to reach the edge of a 16:9 and a 21:9 screen. The view's bottom");
            report.AppendLine("is the screen's bottom, so nothing is cut there. Pictures without a cut edge need no extension.");
            report.AppendLine();

            Directory.CreateDirectory(outputFolder);

            int written = 0, cut = 0;

            for (int record = 0; record < 4; record++)
            {
                string folder = Path.Combine(outputFolder, "Right hand", s_guideWeapons[record]);

                Directory.CreateDirectory(folder);
                report.AppendLine(s_guideWeapons[record].Substring(2).ToUpperInvariant());

                for (int at = 0; at < 28; at++)
                {
                    int index = (record * 28) + at;
                    UWTexture picture = context.Data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.WEAPONS, index);

                    if (picture == null || picture.Width <= 1 || picture.Height <= 1)
                        continue;

                    WeaponCoordinate place = places[index];
                    int pictureX = viewLeft + place.X;
                    int pictureY = viewTop + (GuideViewHeight - place.Y);
                    UWColor32[] pixels = picture.GetUWColor32();
                    (bool left, bool right, bool top) = CutEdges(picture, place);

                    // The canvas: dark, the lines, the picture over them, its cut edges beside it.
                    byte[] rgba = new byte[width * height * 4];

                    void Put(int x, int y, byte r, byte g, byte b)
                    {
                        if (x < 0 || y < 0 || x >= width || y >= height)
                            return;

                        int at4 = ((y * width) + x) * 4;

                        rgba[at4] = r;
                        rgba[at4 + 1] = g;
                        rgba[at4 + 2] = b;
                        rgba[at4 + 3] = 255;
                    }

                    // A label in the pixel font, its top left at x, y.
                    void Text(int x, int y, string text, byte r, byte g, byte b)
                    {
                        foreach (char letter in text)
                        {
                            string[] rows = s_guideGlyphs[letter];

                            for (int row = 0; row < rows.Length; row++)
                            {
                                for (int column = 0; column < rows[row].Length; column++)
                                {
                                    if (rows[row][column] == '#')
                                        Put(x + column, y + row, r, g, b);
                                }
                            }

                            x += rows[0].Length + 1;
                        }
                    }

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                            Put(x, y, 28, 28, 32);
                    }

                    // The legend: each line's name in its colour, beside its left line, above the view.
                    Text(3, 3, "21:9", 200, 60, 60);
                    Text(centre - half169 + 3, 3, "16:9", 220, 200, 40);
                    Text(centre - half43 + 3, 3, "4:3", 150, 150, 150);
                    Text(viewLeft + 3, viewTop - 7, "VIEW", 240, 240, 240);

                    for (int y = 0; y < height; y++)
                    {
                        Put(centre - half43, y, 110, 110, 110);
                        Put(centre + half43 - 1, y, 110, 110, 110);
                        Put(centre - half169, y, 220, 200, 40);
                        Put(centre + half169 - 1, y, 220, 200, 40);
                        Put(0, y, 200, 60, 60);
                        Put(width - 1, y, 200, 60, 60);
                    }

                    for (int y = viewTop; y < height; y++)
                    {
                        Put(viewLeft, y, 240, 240, 240);
                        Put(viewLeft + GuideViewWidth - 1, y, 240, 240, 240);
                    }

                    for (int x = viewLeft; x < viewLeft + GuideViewWidth; x++)
                        Put(x, viewTop, 240, 240, 240);

                    // "CUT" beside the cut edge it names: inside the view at its bottom where the picture leaves room,
                    // else just outside the view's edge (a top edge: at the view's top over the picture).
                    // Free: no pixel of the weapon under the label's eleven by five.
                    bool Free(int x, int y)
                    {
                        for (int row = y; row < y + 5; row++)
                        {
                            for (int column = x - 1; column < x + 12; column++)
                            {
                                int px = column - pictureX, py = row - pictureY;

                                if (px >= 0 && py >= 0 && px < picture.Width && py < picture.Height
                                    && pixels[(py * picture.Width) + px].A != 0)
                                    return false;
                            }
                        }

                        return true;
                    }

                    if (left)
                        Text(Free(viewLeft + 3, height - 8) ? viewLeft + 3 : viewLeft - 14, height - 8, "CUT", 255, 0, 255);

                    if (right)
                        Text(Free(viewLeft + GuideViewWidth - 14, height - 8) ? viewLeft + GuideViewWidth - 14 : viewLeft + GuideViewWidth + 3,
                            height - 8, "CUT", 255, 0, 255);

                    // A top edge: just below the view's top, right beside the weapon's top pixels (left of them where
                    // the weapon is in the way or the view ends).
                    if (top)
                    {
                        int first = picture.Width, last = -1;

                        for (int x = 0; x < picture.Width; x++)
                        {
                            if (pixels[x].A != 0)
                            {
                                first = Math.Min(first, x);
                                last = x;
                            }
                        }

                        int rightOf = pictureX + last + 3, leftOf = pictureX + first - 14;

                        Text(rightOf + 11 <= viewLeft + GuideViewWidth && Free(rightOf, viewTop + 3) ? rightOf : leftOf, viewTop + 3, "CUT", 255, 0, 255);
                    }

                    for (int y = 0; y < picture.Height; y++)
                    {
                        for (int x = 0; x < picture.Width; x++)
                        {
                            UWColor32 colour = pixels[(y * picture.Width) + x];

                            if (colour.A != 0)
                                Put(pictureX + x, pictureY + y, colour.R, colour.G, colour.B);
                        }
                    }

                    for (int y = 0; y < picture.Height; y++)
                    {
                        if (left && pixels[y * picture.Width].A != 0)
                            Put(pictureX - 1, pictureY + y, 255, 0, 255);

                        if (right && pixels[(y * picture.Width) + picture.Width - 1].A != 0)
                            Put(pictureX + picture.Width, pictureY + y, 255, 0, 255);
                    }

                    for (int x = 0; x < picture.Width; x++)
                    {
                        if (top && pixels[x].A != 0)
                            Put(pictureX + x, pictureY - 1, 255, 0, 255);
                    }

                    string move = MoveName(at);

                    PngWriter.Write(Path.Combine(folder, string.Format("{0} - WEAPONS_{1:X2}.png", move, index)), width * scale, height * scale,
                        ScaleUp(rgba, width, height, scale), false);
                    written++;

                    List<string> cuts = new List<string>();

                    if (left)
                        cuts.Add("left (16:9 " + Math.Max(0, pictureX - (centre - half169)) + ", 21:9 " + pictureX + ")");

                    if (right)
                        cuts.Add("right (16:9 " + Math.Max(0, centre + half169 - (pictureX + picture.Width)) + ", 21:9 " + (width - (pictureX + picture.Width)) + ")");

                    if (top)
                        cuts.Add("top (" + pictureY + " to the screen's top)");

                    if (cuts.Count > 0)
                        cut++;

                    report.AppendLine(string.Format("  WEAPONS_{0:X2}  {1,-20} {2,3} x {3,3} at {4,3},{5,3}  {6}", index, move.Substring(3), picture.Width,
                        picture.Height, pictureX, pictureY, cuts.Count > 0 ? "cut: " + string.Join(", ", cuts) : "whole"));
                }

                report.AppendLine();
            }

            report.AppendLine("The left hand (WEAPONS_70 to DF) mirrors the right; a pack that does not paint it gets the right hand's");
            report.AppendLine("extension mirrored.");
            File.WriteAllText(Path.Combine(outputFolder, "edges.txt"), report.ToString().Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
            Console.WriteLine(written + " guides written to " + outputFolder + " (" + cut + " pictures with a cut edge), the list in edges.txt.");

            return 0;
        }

        private static byte[] ScaleUp(byte[] rgba, int width, int height, int scale)
        {
            if (scale == 1)
                return rgba;

            int scaledWidth = width * scale;
            byte[] scaled = new byte[scaledWidth * height * scale * 4];

            for (int y = 0; y < height * scale; y++)
            {
                for (int x = 0; x < scaledWidth; x++)
                    Array.Copy(rgba, (((y / scale) * width) + (x / scale)) * 4, scaled, ((y * scaledWidth) + x) * 4, 4);
            }

            return scaled;
        }

        // ------------------------------------------------- pack-strip

        private static readonly Regex s_pictureName = new Regex(@"(?:^|[^0-9A-Za-z])WEAPONS_([0-9A-Fa-f]{1,3})\.png$|^([0-9A-Fa-f]{1,3})\.png$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// uwdump pack-strip [path] --from painted-dir --out pack-dir: whole painted weapon pictures in, a pack of only
        /// the new pixels out (decision 3). Each PNG under --from named with its picture (weapon-frames' "05 slash swing
        /// 1 - WEAPONS_04.png", pictures' "WEAPONS_04.png", or a pack's "004.png"); the original is found in it by its
        /// pixels, every pixel where the original has one is taken out, the rest cut to size and written to
        /// pictures/UW1/WEAPONS.GR/ with its place in extend.json (merged with one already there). A mod.json to fill
        /// in is written where none is. Warns where the original is not found or was painted over.
        /// </summary>
        private static int PackStrip(DumpContext context, List<string> args)
        {
            string from = TakeOption(args, "--from");
            string outputFolder = TakeOption(args, "--out");

            if (from == null || outputFolder == null)
            {
                Console.Error.WriteLine("pack-strip [game folder] --from painted-dir --out pack-dir");

                return 1;
            }

            if (context.Game.Game != UWGame.Uw1)
            {
                Console.Error.WriteLine("pack-strip knows the first game's weapons only.");

                return 2;
            }

            if (!Directory.Exists(from))
            {
                Console.Error.WriteLine("No folder " + from);

                return 2;
            }

            string pictures = Path.Combine(outputFolder, UWPictureExtensions.PicturesFolder, "UW1", "WEAPONS.GR");
            string extend = Path.Combine(pictures, "extend.json");
            SortedDictionary<int, (int Left, int Top)> shifts = new SortedDictionary<int, (int Left, int Top)>();
            Dictionary<int, string> seen = new Dictionary<int, string>();
            int written = 0, warnings = 0, unchanged = 0;

            Directory.CreateDirectory(pictures);

            if (File.Exists(extend))
            {
                UWPictureExtension.Shifts old = UWPictureExtension.ParseShifts(File.ReadAllText(extend), out string error);

                if (old == null)
                {
                    Console.Error.WriteLine(extend + ": " + error + " - fix or remove it first.");

                    return 2;
                }

                foreach (KeyValuePair<int, (int Left, int Top)> pair in old.Pictures)
                    shifts[pair.Key] = pair.Value;
            }

            foreach (string pngFile in Directory.GetFiles(from, "*.png", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(pngFile);
                Match match = s_pictureName.Match(name);

                if (!match.Success)
                {
                    Console.WriteLine("  skipped " + name + ": no picture number in its name (WEAPONS_xx)");
                    continue;
                }

                int index = int.Parse(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                string shown = string.Format("WEAPONS_{0:X2} ({1})", index, name);

                if (index >= UWPictureExtensions.Uw1WeaponPictures)
                {
                    Console.WriteLine("  skipped " + shown + ": WEAPONS.GR has no such picture");
                    continue;
                }

                if (seen.TryGetValue(index, out string before))
                {
                    Console.WriteLine("  WARNING " + shown + " replaces " + before + " - two paintings of one picture");
                    warnings++;
                }

                seen[index] = name;

                UWTexture original = context.Data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.WEAPONS, index);
                UWPngReader.Image image = UWPngReader.Read(File.ReadAllBytes(pngFile), out string readError);

                if (image == null)
                {
                    Console.WriteLine("  WARNING " + shown + ": " + readError);
                    warnings++;
                    continue;
                }

                if (!UWPictureExtension.TryFindOriginal(original, image.Pixels, image.Width, image.Height, out int left, out int top, out int changed))
                {
                    Console.WriteLine("  WARNING " + shown + ": the original picture is not in it - is it the right number?");
                    warnings++;
                    continue;
                }

                if (changed > 0)
                {
                    Console.WriteLine("  WARNING " + shown + ": " + changed + " of the original's pixels painted over - the game keeps the original's there");
                    warnings++;
                }

                UWColor32[] stripped = UWPictureExtension.Strip(original, image.Pixels, image.Width, image.Height, left, top,
                    out int newWidth, out int newHeight, out int newLeft, out int newTop, out int newPixels);
                string target = Path.Combine(pictures, index.ToString("X3") + ".png");

                // Nothing painted on it (most of weapon-frames' pictures need nothing): counted, not listed - but a
                // picture of an earlier run is taken out of the pack, with a line.
                if (stripped == null)
                {
                    unchanged++;

                    if (File.Exists(target))
                    {
                        File.Delete(target);
                        Console.WriteLine("  " + shown + ": nothing new painted any more - taken out of the pack");
                    }

                    shifts.Remove(index);
                    continue;
                }

                byte[] rgba = new byte[stripped.Length * 4];

                for (int at = 0; at < stripped.Length; at++)
                {
                    rgba[(at * 4) + 0] = stripped[at].R;
                    rgba[(at * 4) + 1] = stripped[at].G;
                    rgba[(at * 4) + 2] = stripped[at].B;
                    rgba[(at * 4) + 3] = stripped[at].A;
                }

                PngWriter.Write(target, newWidth, newHeight, rgba, false);
                shifts[index] = (newLeft, newTop);
                written++;
                Console.WriteLine(string.Format("  {0}: {1} new pixels, {2} x {3}, the original at {4},{5}", shown, newPixels, newWidth, newHeight,
                    newLeft, newTop));
            }

            StringBuilder json = new StringBuilder();

            json.Append("{\n  \"pictures\": {");

            int entry = 0;

            foreach (KeyValuePair<int, (int Left, int Top)> pair in shifts)
                json.Append(entry++ == 0 ? "\n" : ",\n").Append("    \"").Append(pair.Key.ToString("X3")).Append("\": { \"left\": ")
                    .Append(pair.Value.Left).Append(", \"top\": ").Append(pair.Value.Top).Append(" }");

            json.Append(entry > 0 ? "\n  }\n}\n" : "}\n}\n");
            File.WriteAllText(extend, json.ToString(), new UTF8Encoding(false));

            string manifest = Path.Combine(outputFolder, UWModManifest.FileName);

            if (!File.Exists(manifest))
            {
                File.WriteAllText(manifest,
                    "{\n  \"id\": \"yourname.widescreen-weapons\",\n  \"name\": \"Widescreen Weapons\",\n  \"version\": \"1.0\",\n  \"author\": \"yourname\",\n"
                    + "  \"kind\": \"pictures\",\n  \"games\": [\"uw1\"],\n  \"credit\": \"Widescreen weapons by yourname\"\n}\n", new UTF8Encoding(false));
                Console.WriteLine("  wrote " + manifest + " - put your name and the mod's id in it");
            }

            Console.WriteLine(written + " pictures written to " + pictures + (unchanged > 0 ? ", " + unchanged + " without anything new left out" : string.Empty)
                + ", " + warnings + " warnings. Check the pack with pack-check.");

            return 0;
        }

        // ------------------------------------------------- uwmod-check

        /// <summary>
        /// uwdump uwmod-check [path] --pack file.uwmod: whether an editor's package (the Underworld Editor's mod format 2)
        /// applies to this game as the port applies it (UWModGameFiles, into a temporary copy deleted afterwards):
        /// the files it changes, or why it is refused, and the start square of the result.
        /// </summary>
        private static int UwmodCheck(DumpContext context, List<string> args)
        {
            string pack = TakeOption(args, "--pack");

            if (pack == null || !File.Exists(pack))
            {
                Console.Error.WriteLine("uwmod-check [game folder] --pack file.uwmod");

                return 1;
            }

            UWModSource source = UWModSource.Zip(pack);
            string json = source?.ReadAllText(UWModManifest.FileName);
            UWModManifest manifest = json != null ? UWModManifest.Parse(json, out _) : null;

            if (manifest == null || !manifest.IsEditorPackage)
            {
                Console.Error.WriteLine(pack + " is no package of mod format 2 (a zip with a mod.json of \"format\": 2).");

                return 2;
            }

            string game = context.Game.Game == UWGame.Uw2 ? "uw2" : "uw1";
            string extraction = Path.GetDirectoryName(context.DataPath.TrimEnd('\\', '/'));
            string copy = Path.Combine(Path.GetTempPath(), "uwdump-uwmod-" + Guid.NewGuid().ToString("N"));

            Console.WriteLine(manifest.Id + " " + (manifest.Version ?? "?") + " - " + manifest.Name + " (" + string.Join(", ", manifest.Games) + ")");

            try
            {
                UWModGameFiles files = UWModGameFiles.Build(extraction, copy,
                    new List<UWModCatalog.Entry> { new UWModCatalog.Entry(source, manifest) }, game);

                foreach (string refused in files.Refused)
                    Console.WriteLine("  NOT APPLIED " + refused);

                if (files.Problem != null)
                    Console.WriteLine("  PROBLEM " + files.Problem);

                if (files.Applied.Count == 0)
                    return 1;

                Console.WriteLine("  applies to this game; it changes " + string.Join(", ", files.Changed));

                string program = UWModGameFiles.FindFile(files.Root, context.Game.Executable);

                if (program != null && UWStartSquare.TryRead(File.ReadAllBytes(program), out int x, out int y))
                    Console.WriteLine("  a new character starts at " + x + "," + y + " (the original's is " + UWStartSquare.OriginalX + "," + UWStartSquare.OriginalY + ")");

                return 0;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(copy))
                        Directory.Delete(copy, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // ------------------------------------------------- pack-check

        /// <summary>
        /// uwdump pack-check [path] --pack dir-or-zip: what the game makes of a picture pack - its mod.json, the file
        /// names, each picture as the game composes it, colours outside the palette, pixels over the original's,
        /// half-clear pixels, a grAb that disagrees with extend.json, and which weapon pictures are painted. A report;
        /// nothing is changed. Exit code 1 where something keeps a picture or the pack from being used.
        /// </summary>
        private static int PackCheck(DumpContext context, List<string> args)
        {
            string pack = TakeOption(args, "--pack");

            if (pack == null)
            {
                Console.Error.WriteLine("pack-check [game folder] --pack pack-dir-or-zip");

                return 1;
            }

            UWModSource source = Directory.Exists(pack) ? UWModSource.Folder(pack) : File.Exists(pack) ? UWModSource.Zip(pack) : null;

            if (source == null)
            {
                Console.Error.WriteLine("No pack folder or zip " + pack);

                return 2;
            }

            int errors = 0, warnings = 0;

            void Error(string text)
            {
                Console.WriteLine("  ERROR   " + text);
                errors++;
            }

            void Warn(string text)
            {
                Console.WriteLine("  WARNING " + text);
                warnings++;
            }

            Console.WriteLine("mod.json");

            string json = source.ReadAllText(UWModManifest.FileName);
            string manifestError = null;
            UWModManifest manifest = json != null ? UWModManifest.Parse(json, out manifestError) : null;

            if (json == null)
                Error("no mod.json - the game does not load the pack");
            else if (manifest == null)
                Error("mod.json: " + manifestError);
            else
            {
                if (!UWModManifest.IsValidId(manifest.Id))
                    Error("id \"" + manifest.Id + "\" is not valid: lower case letters, digits, - and ., like author.widescreen-weapons");

                if (!manifest.IsFor("uw1"))
                    Error("games does not name uw1 - the first game does not load it");

                if (manifest.Id != null && manifest.Id.StartsWith("yourname.", StringComparison.Ordinal))
                    Warn("the id still starts with yourname. - put your own name in mod.json");

                if (string.IsNullOrEmpty(manifest.Credit))
                    Warn("no credit - the line the game shows for the pack");

                if (!string.IsNullOrEmpty(manifest.Licence) && !source.Has(manifest.Licence))
                    Warn("licence names " + manifest.Licence + ", which is not in the pack");

                if (string.IsNullOrEmpty(manifest.Licence))
                    Warn("no licence - say in mod.json's licence which file holds the terms players may use it under");

                Console.WriteLine("  " + manifest.Id + " " + (manifest.Version ?? "?") + " - " + (manifest.Name ?? "(no name)"));
            }

            if (manifest == null)
            {
                Console.WriteLine(errors + " errors, " + warnings + " warnings.");

                return 1;
            }

            UWModSet set = new UWModSet(new List<UWModCatalog.Entry> { new UWModCatalog.Entry(source, manifest) });
            UWPictureExtensions pictures = context.Data.GameData.Textures.MakeExtensions(set);
            string prefix = UWPictureExtensions.PicturesFolder + "/UW1/";
            Dictionary<string, UWPictureExtension.Shifts> shiftsByFolder = new Dictionary<string, UWPictureExtension.Shifts>(StringComparer.OrdinalIgnoreCase);
            HashSet<int> painted = new HashSet<int>();

            Console.WriteLine("pictures");

            foreach (string pngPath in source.ListFiles().OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                if (!pngPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !pngPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;

                string[] parts = pngPath.Substring(prefix.Length).Split('/');

                if (parts.Length != 2 || !UWPictureExtensions.TryParseFile(parts[0], out UWTexture.TextureTypes type)
                    || !UWPictureExtension.TryParseIndex(parts[1].Substring(0, parts[1].Length - 4), out int index))
                    continue;

                string folder = prefix + parts[0];

                if (!shiftsByFolder.TryGetValue(folder, out UWPictureExtension.Shifts shifts))
                {
                    string extend = source.ReadAllText(folder + "/extend.json");

                    shifts = extend == null ? UWPictureExtension.NoShifts : UWPictureExtension.ParseShifts(extend, out _);
                    shiftsByFolder[folder] = shifts;
                }

                UWPngReader.Image image = UWPngReader.Read(source.ReadAllBytes(pngPath), out string readError);
                UWTexture original = null;

                try
                {
                    original = context.Data.GameData.Textures.GetOriginalTextureByType(type, index);
                }
                catch (ArgumentOutOfRangeException)
                {
                }

                if (image == null || original == null || shifts == null)
                    continue;

                if (type == UWTexture.TextureTypes.WEAPONS)
                    painted.Add(index);

                (int Left, int Top) shift = shifts.For(index, image);
                string shown = parts[0] + "/" + parts[1];
                List<string> notes = new List<string>();
                int outside = UWPictureExtension.CountOutsidePalette(original, image.Pixels);
                int overlap = UWPictureExtension.CountOverlap(original, image.Pixels, image.Width, image.Height, shift.Left, shift.Top);
                int half = UWPictureExtension.CountHalfClear(image.Pixels);

                if (outside > 0)
                    Warn(shown + ": " + outside + " pixels in colours outside the palette - the game takes the nearest (uwdump palette)");

                if (overlap > 0)
                    Warn(shown + ": " + overlap + " pixels over the original's - the game keeps the original's (pack-strip takes them out)");

                if (half > 0)
                    Warn(shown + ": " + half + " half-clear pixels - below half drawn as none, the rest as whole");

                if (image.HasGrab && shifts.Pictures.TryGetValue(index, out (int Left, int Top) entry)
                    && (entry.Left != image.GrabX || entry.Top != image.GrabY))
                    Warn(shown + ": its grAb says " + image.GrabX + "," + image.GrabY + ", extend.json " + entry.Left + "," + entry.Top
                        + " - extend.json wins");

                if (type == UWTexture.TextureTypes.WEAPONS && index >= UWPictureExtensions.Uw1LeftHand)
                    notes.Add("left hand, painted itself");

                UWExtendedPicture made = pictures.Get(type, index);

                if (made != null)
                    Console.WriteLine(string.Format("  {0}: {1} x {2}, the original at {3},{4} - drawn {5} x {6}{7}", shown, image.Width, image.Height,
                        shift.Left, shift.Top, made.Picture.Width, made.Picture.Height, notes.Count > 0 ? " (" + string.Join(", ", notes) + ")" : string.Empty));
            }

            pictures.ComposeAll();

            foreach (string problem in pictures.Problems)
                Error(problem);

            foreach (KeyValuePair<string, UWPictureExtension.Shifts> pair in shiftsByFolder)
            {
                if (pair.Value == null)
                    Error(pair.Key + "/extend.json cannot be read - every picture of the folder is left out");
            }

            // How much of the right hand is painted (the left mirrors it): the pictures with a cut edge need it, the
            // whole ones may have it (a shield, a sleeve).
            List<WeaponCoordinate> places = UWWeaponAnimations.ReadUw1Coordinates(context.DataPath);
            List<string> missing = new List<string>();
            int cut = 0, wholePainted = 0;

            for (int index = 0; index < UWPictureExtensions.Uw1LeftHand; index++)
            {
                UWTexture original = context.Data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.WEAPONS, index);

                if (original == null || original.Width <= 1 || original.Height <= 1)
                    continue;

                (bool Left, bool Right, bool Top) cuts = CutEdges(original, places[index]);

                if (!cuts.Left && !cuts.Right && !cuts.Top)
                {
                    if (painted.Contains(index))
                        wholePainted++;

                    continue;
                }

                cut++;

                if (!painted.Contains(index))
                    missing.Add(index.ToString("X2"));
            }

            Console.WriteLine("weapons (right hand; weapon-guide's edges.txt shows the cut edges)");
            Console.WriteLine("  " + (cut - missing.Count) + " of the " + cut + " pictures with a cut edge painted"
                + (missing.Count > 0 ? "; not yet: " + string.Join(" ", missing) : string.Empty));

            if (wholePainted > 0)
                Console.WriteLine("  and " + wholePainted + " pictures without one");
            Console.WriteLine(errors + " errors, " + warnings + " warnings.");

            return errors > 0 ? 1 : 0;
        }
    }
}
