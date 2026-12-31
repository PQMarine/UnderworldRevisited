using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MODS' EXTENDED PICTURES (Docs/WIDESCREEN-WEAPONS-PLAN.md) on a made-up pack around the
    /// player's own weapon pictures: the PNG reader (every row filter, four-bit indexed with tRNS, grAb, what it
    /// refuses), the shift's precedence (extend.json's entry, grAb, the default), the original winning where both
    /// have a pixel, the left hand mirrored from the right, a later mod winning, broken files reported, the
    /// originals untouched.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPictureExtension(DataImport data)
        {
            Check.Group("Mods: extended pictures (UWPictureExtensions, UWPictureExtension, UWPngReader)");

            UWTextures textures = data?.GameData.Textures;

            if (textures == null || textures.Game != UWGame.Uw1)
            {
                Check.Fail("extended pictures", "no textures of the first game");

                return;
            }

            UWTexture.TextureTypes weapons = UWTexture.TextureTypes.WEAPONS;
            UWTexture texture0 = textures.GetOriginalTextureByType(weapons, 0);
            UWTexture texture1 = textures.GetOriginalTextureByType(weapons, 1);
            UWTexture texture2 = textures.GetOriginalTextureByType(weapons, 2);
            UWTexture texture70 = textures.GetOriginalTextureByType(weapons, 0x70);
            string before = IndicesHash(texture0) + " " + IndicesHash(texture70);
            UWColor32[] palette = texture0.PaletteColours();
            int clear = UWPictureExtension.TransparentIndex(texture0);

            Check.Bool("the weapon pictures' palette has a transparent colour", clear >= 0, true);

            // A colour of the palette no lower index shares, so it maps back to itself.
            int colour = -1;

            for (int at = 1; at < palette.Length && colour < 0; at++)
            {
                if (palette[at].A == 0)
                    continue;

                bool unique = true;

                for (int lower = 0; lower < at && unique; lower++)
                    unique = !(palette[lower].R == palette[at].R && palette[lower].G == palette[at].G && palette[lower].B == palette[at].B);

                if (unique)
                    colour = at;
            }

            UWColor32 c = palette[colour];
            string root = Path.Combine(Path.GetTempPath(), "uwselfcheck-pictures-" + Guid.NewGuid().ToString("N"));

            try
            {
                string wide = Path.Combine(root, "wide");
                string gr = Path.Combine(wide, "pictures", "UW1", "WEAPONS.GR");

                Directory.CreateDirectory(gr);
                Directory.CreateDirectory(Path.Combine(wide, "pictures", "UW1", "NOPE.GR"));
                File.WriteAllText(Path.Combine(wide, UWModManifest.FileName),
                    "{ \"id\": \"t.wide\", \"version\": \"1.0\", \"games\": [\"uw1\"], \"credit\": \"Wide test\" }", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(gr, "extend.json"),
                    "{ \"default\": { \"left\": 2, \"top\": 1 }, \"pictures\": { \"002\": { \"left\": 1, \"top\": 0 } } }", new UTF8Encoding(false));

                // 000: RGBA, every row filter, all one colour; the default shift.
                int w0 = texture0.Width + 5, h0 = texture0.Height + 1;
                byte[] bytes000 = TestPng(w0, h0, 6, 8, Fill(w0 * h0, c), null, null, false, 0, 0, false);

                File.WriteAllBytes(Path.Combine(gr, "000.png"), bytes000);

                // 001: four-bit indexed, index 0 clear by tRNS, a grAb of 3, 0 - over the default.
                int w1 = texture1.Width + 3, h1 = texture1.Height;
                byte[] packed = new byte[((w1 + 1) / 2) * h1];

                for (int y = 0; y < h1; y++)
                {
                    for (int x = 0; x < 3; x++)
                        packed[(y * ((w1 + 1) / 2)) + (x / 2)] |= (byte)(1 << (x % 2 == 0 ? 4 : 0));
                }

                File.WriteAllBytes(Path.Combine(gr, "001.png"), TestPng(w1, h1, 3, 4, null, packed,
                    new byte[] { 0, 0, 0, c.R, c.G, c.B }, true, 3, 0, false));

                // 002: a grAb of 5, 5, but its own entry in extend.json (1, 0) wins.
                int w2 = texture2.Width + 1, h2 = texture2.Height;

                File.WriteAllBytes(Path.Combine(gr, "002.png"), TestPng(w2, h2, 6, 8, Fill(w2 * h2, c), null, null, true, 5, 5, false));
                File.WriteAllBytes(Path.Combine(gr, "003.png"), Encoding.ASCII.GetBytes("no picture at all"));
                File.WriteAllBytes(Path.Combine(wide, "pictures", "UW1", "NOPE.GR", "000.png"), bytes000);

                // A later mod (zip) with 001 of its own, clear but for one pixel, no shift.
                using (ZipArchive zip = ZipFile.Open(Path.Combine(root, "later.zip"), ZipArchiveMode.Create))
                {
                    ZipText(zip, UWModManifest.FileName, "{ \"id\": \"u.later\", \"games\": [\"uw1\"] }");

                    UWColor32[] one = Fill(texture1.Width * texture1.Height, new UWColor32(0, 0, 0, 0));

                    one[0] = c;

                    using (Stream entry = zip.CreateEntry("pictures/UW1/WEAPONS.GR/001.png").Open())
                    {
                        byte[] bytes = TestPng(texture1.Width, texture1.Height, 6, 8, one, null, null, false, 0, 0, false);

                        entry.Write(bytes, 0, bytes.Length);
                    }
                }

                // The reader.
                UWPngReader.Image image = UWPngReader.Read(bytes000, out string error);

                Check.Str("png: RGBA with every row filter read back", image == null ? error
                    : image.Width + "x" + image.Height + " " + Same(image.Pixels, Fill(w0 * h0, c)), w0 + "x" + h0 + " True");

                UWPngReader.Image image001 = UWPngReader.Read(File.ReadAllBytes(Path.Combine(gr, "001.png")), out error);

                Check.Str("png: four-bit indexed with tRNS and grAb", image001 == null ? error
                    : image001.Pixels[0].A + " " + image001.Pixels[2].R + " " + image001.Pixels[3].A + " grAb " + image001.HasGrab + " " + image001.GrabX + "," + image001.GrabY,
                    "255 " + c.R + " 0 grAb True 3,0");
                UWPngReader.Read(TestPng(4, 4, 6, 8, Fill(16, c), null, null, false, 0, 0, true), out error);
                Check.Str("png: interlaced refused with a hint", error, "interlaced - save it without interlacing");
                UWPngReader.Read(Encoding.ASCII.GetBytes("no picture at all, not even close"), out error);
                Check.Str("png: not a PNG", error, "not a PNG");

                // The set.
                UWModCatalog catalog = UWModCatalog.Scan(root);
                UWPictureExtensions set = textures.MakeExtensions(catalog.SetFor("uw1"));

                Check.Str("set: pictures counted, credits in order", set.Count + " " + string.Join("|", set.Credits), "4 Wide test|u.later");

                UWExtendedPicture x0 = set.Get(weapons, 0);

                Check.Str("000: the default shift, the size covering both",
                    x0 == null ? string.Join(" | ", set.Problems) : x0.Picture.Width + "x" + x0.Picture.Height + " at " + x0.Left + "," + x0.Top + " " + x0.ModId,
                    w0 + "x" + h0 + " at 2,1 t.wide");
                Check.Str("000: the original's pixels win, the pack fills the rest", ComposeErrors(x0, texture0, c, true), "0 errors");

                UWExtendedPicture x1 = set.Get(weapons, 1);

                Check.Str("001: the later mod wins, with its own shift",
                    x1 == null ? string.Join(" | ", set.Problems) : x1.ModId + " at " + x1.Left + "," + x1.Top, "u.later at 0,0");

                UWExtendedPicture x2 = set.Get(weapons, 2);

                Check.Str("002: extend.json's entry over the PNG's grAb", x2 == null ? string.Join(" | ", set.Problems) : x2.Left + "," + x2.Top, "1,0");

                UWExtendedPicture x70 = set.Get(weapons, 0x70);

                Check.Str("left hand: 070 is 000's extension mirrored around the left-hand original",
                    x70 == null ? string.Join(" | ", set.Problems)
                    : x70.Mirrored + " " + x70.ModId + " " + x70.Picture.Width + "x" + x70.Picture.Height + " at " + x70.Left + "," + x70.Top,
                    "True t.wide " + w0 + "x" + h0 + " at " + (w0 - 2 - texture0.Width) + "," + 1);
                Check.Str("left hand: the original's pixels win there too", ComposeErrors(x70, texture70, c, true), "0 errors");
                Check.Str("left hand: 071 mirrors the later mod's 001, a picture the pack lacks entirely has none",
                    (set.Get(weapons, 0x71)?.ModId ?? "none") + " " + set.Has(weapons, 0x74) + " " + (set.Get(weapons, 4) == null), "u.later False True");

                bool no003 = set.Get(weapons, 3) == null;
                string problems = string.Join(" | ", set.Problems);

                Check.Str("broken: 003 not used and reported, a file of no picture reported",
                    no003 + " " + problems.Contains("WEAPONS.GR/003.png - not a PNG") + " "
                    + problems.Contains("NOPE.GR/000.png is no picture"), "True True True");
                Check.Str("all at once: three painted, three mirrored, 003 and its twin not; a folder mod read anew at each load",
                    set.ComposeAll() + " " + set.FromFolder, "6 True");
                Check.Str("the weapon frames carry their kind and number (the view asks by them)",
                    texture0.TextureType + " " + texture0.Index + " " + texture70.TextureType + " " + texture70.Index.ToString("X2"), "WEAPONS 0 WEAPONS 70");
                // pack-strip and pack-check: the extended 000 as a whole painted picture, found, stripped, composed again.
                UWColor32[] painted = x0.Picture.GetUWColor32();
                int pw = x0.Picture.Width, ph = x0.Picture.Height;
                bool found = UWPictureExtension.TryFindOriginal(texture0, painted, pw, ph, out int foundLeft, out int foundTop, out int changed);
                UWColor32[] stripped = UWPictureExtension.Strip(texture0, painted, pw, ph, foundLeft, foundTop,
                    out int sw, out int sh, out int sl, out int st, out int newPixels);
                UWExtendedPicture again = UWPictureExtension.Compose(texture0, stripped, sw, sh, sl, st, out _);
                int opaque = 0;

                foreach (byte index in texture0.PaletteIndices)
                {
                    if (palette[index].A != 0)
                        opaque++;
                }

                Check.Str("strip: the original found where it lies, unchanged", found + " " + foundLeft + "," + foundTop + " " + changed, "True 2,1 0");
                Check.Str("strip: only the new pixels kept, composed again the same picture",
                    newPixels + " " + (again != null && IndicesEqual(again.Picture, x0.Picture) && again.Left == x0.Left && again.Top == x0.Top),
                    (pw * ph - opaque) + " True");

                for (int at = 0, done = 0; at < texture0.PaletteIndices.Length && done < 3; at++)
                {
                    if (palette[texture0.PaletteIndices[at]].A == 0)
                        continue;

                    painted[((at / texture0.Width + 1) * pw) + (at % texture0.Width) + 2] = new UWColor32(1, 2, 3, 255);
                    done++;
                }

                UWPictureExtension.TryFindOriginal(texture0, painted, pw, ph, out foundLeft, out foundTop, out changed);
                Check.Str("strip: three of the original's pixels painted over are counted", foundLeft + "," + foundTop + " " + changed, "2,1 3");

                UWColor32[] full = Fill(w0 * h0, c);

                Check.Str("check: the palette's colour is none outside, another is; the pixels over the original counted; half-clear",
                    UWPictureExtension.CountOutsidePalette(texture0, full) + " " + (UWPictureExtension.CountOutsidePalette(texture0, new[] { new UWColor32(1, 2, 3, 255) }) == 1)
                    + " " + (UWPictureExtension.CountOverlap(texture0, full, w0, h0, 2, 1) == opaque)
                    + " " + UWPictureExtension.CountHalfClear(new[] { new UWColor32(1, 1, 1, 0), new UWColor32(1, 1, 1, 90), new UWColor32(1, 1, 1, 255) }),
                    "0 True True 1");
                Check.Str("the originals untouched", IndicesHash(texture0) + " " + IndicesHash(texture70), before);
                Check.Bool("the textures hand out none while no set is given", textures.Extensions == null && textures.GetExtendedByType(weapons, 0) == null, true);
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>Pixels of the extended picture that break the rule: where the original has a pixel it must be the
        /// original's index, elsewhere the pack's colour (filled: the pack is filled with it wherever it is clear).</summary>
        private static string ComposeErrors(UWExtendedPicture made, UWTexture original, UWColor32 colour, bool filled)
        {
            if (made == null)
                return "none made";

            UWColor32[] palette = original.PaletteColours();
            int errors = 0;

            for (int y = 0; y < made.Picture.Height; y++)
            {
                for (int x = 0; x < made.Picture.Width; x++)
                {
                    byte gotIndex = made.Picture.PaletteIndices[(y * made.Picture.Width) + x];
                    int ox = x - made.Left, oy = y - made.Top;
                    bool inside = ox >= 0 && oy >= 0 && ox < original.Width && oy < original.Height;
                    byte originalIndex = inside ? original.PaletteIndices[(oy * original.Width) + ox] : (byte)0;

                    if (inside && palette[originalIndex].A != 0)
                    {
                        if (gotIndex != originalIndex)
                            errors++;
                    }
                    else if (filled)
                    {
                        UWColor32 got = palette[gotIndex];

                        if (got.A == 0 || got.R != colour.R || got.G != colour.G || got.B != colour.B)
                            errors++;
                    }
                }
            }

            return errors + " errors";
        }

        private static bool IndicesEqual(UWTexture a, UWTexture b)
        {
            if (a.Width != b.Width || a.Height != b.Height || a.PaletteIndices.Length != b.PaletteIndices.Length)
                return false;

            for (int at = 0; at < a.PaletteIndices.Length; at++)
            {
                if (a.PaletteIndices[at] != b.PaletteIndices[at])
                    return false;
            }

            return true;
        }

        private static string IndicesHash(UWTexture picture)
        {
            uint hash = 2166136261u;

            foreach (byte paletteIndex in picture.PaletteIndices)
                hash = (hash ^ paletteIndex) * 16777619u;

            return picture.Width + "x" + picture.Height + ":" + hash.ToString("X8");
        }

        private static UWColor32[] Fill(int count, UWColor32 colour)
        {
            UWColor32[] pixels = new UWColor32[count];

            for (int at = 0; at < count; at++)
                pixels[at] = colour;

            return pixels;
        }

        private static bool Same(UWColor32[] a, UWColor32[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (int at = 0; at < a.Length; at++)
            {
                if (a[at].R != b[at].R || a[at].G != b[at].G || a[at].B != b[at].B || a[at].A != b[at].A)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// A PNG for the checks: RGBA (colour type 6, from pixels) or packed rows as given (rows, e.g. four-bit
        /// indexed), each row with filter (row number mod 5) so every filter is read back; PLTE, tRNS (index 0 clear)
        /// and grAb where asked. The CRCs are left 0 - the reader does not check them.
        /// </summary>
        private static byte[] TestPng(int width, int height, int colourType, int depth, UWColor32[] pixels, byte[] rows,
            byte[] palette, bool grab, int grabX, int grabY, bool interlaced)
        {
            int step;
            int stride;
            byte[] rowData;

            if (pixels != null)
            {
                step = 4;
                stride = width * 4;
                rowData = new byte[stride * height];

                for (int at = 0; at < pixels.Length; at++)
                {
                    rowData[(at * 4) + 0] = pixels[at].R;
                    rowData[(at * 4) + 1] = pixels[at].G;
                    rowData[(at * 4) + 2] = pixels[at].B;
                    rowData[(at * 4) + 3] = pixels[at].A;
                }
            }
            else
            {
                step = 1;
                stride = rows.Length / height;
                rowData = rows;
            }

            byte[] compressed;

            using (MemoryStream buffer = new MemoryStream())
            {
                using (ZLibStream zlib = new ZLibStream(buffer, CompressionLevel.Optimal, true))
                {
                    for (int y = 0; y < height; y++)
                    {
                        int filter = y % 5;

                        zlib.WriteByte((byte)filter);

                        for (int x = 0; x < stride; x++)
                        {
                            int raw = rowData[(y * stride) + x];
                            int left = x >= step ? rowData[(y * stride) + x - step] : 0;
                            int up = y > 0 ? rowData[((y - 1) * stride) + x] : 0;
                            int corner = y > 0 && x >= step ? rowData[((y - 1) * stride) + x - step] : 0;
                            int predicted = filter == 1 ? left : filter == 2 ? up : filter == 3 ? (left + up) >> 1
                                : filter == 4 ? UWPngReader.Paeth(left, up, corner) : 0;

                            zlib.WriteByte((byte)(raw - predicted));
                        }
                    }
                }

                compressed = buffer.ToArray();
            }

            using (MemoryStream png = new MemoryStream())
            {
                png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);

                byte[] header = new byte[13];

                BigEndian(header, 0, width);
                BigEndian(header, 4, height);
                header[8] = (byte)depth;
                header[9] = (byte)colourType;
                header[12] = (byte)(interlaced ? 1 : 0);
                Chunk(png, "IHDR", header);

                if (palette != null)
                {
                    Chunk(png, "PLTE", palette);
                    Chunk(png, "tRNS", new byte[] { 0 });
                }

                if (grab)
                {
                    byte[] grabChunk = new byte[8];

                    BigEndian(grabChunk, 0, grabX);
                    BigEndian(grabChunk, 4, grabY);
                    Chunk(png, "grAb", grabChunk);
                }

                Chunk(png, "IDAT", compressed);
                Chunk(png, "IEND", new byte[0]);

                return png.ToArray();
            }
        }

        private static void Chunk(Stream stream, string type, byte[] data)
        {
            byte[] length = new byte[4];

            BigEndian(length, 0, data.Length);
            stream.Write(length, 0, 4);
            stream.Write(Encoding.ASCII.GetBytes(type), 0, 4);
            stream.Write(data, 0, data.Length);
            stream.Write(new byte[4], 0, 4);
        }

        private static void BigEndian(byte[] data, int at, int value)
        {
            data[at] = (byte)(value >> 24);
            data[at + 1] = (byte)(value >> 16);
            data[at + 2] = (byte)(value >> 8);
            data[at + 3] = (byte)value;
        }
    }
}
