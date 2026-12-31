#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE WORDS PAINTED INTO THE ORIGINAL'S PICTURES, IN THE LANGUAGE: the options panel's buttons and headings carry English as pixels, not as strings. Where
    /// the language's text for a picture's box differs from the English one, the box's lettering is painted
    /// over with the button's own grain and the text written anew as the original wrote it - FONT4X5P's
    /// capitals in the picture's own ink, its shadow one pixel left and one down. English (and a language
    /// that leaves the text as it is) gets the picture handed out unchanged, the same object.
    ///
    ///   - THE INK: in the box, the bright and nearly grey colour (204,204,220 idle, 252,252,252 lit,
    ///     220,220,220 on YES and NO - the picture's most frequent such palette index); THE SHADOW: the
    ///     palette index most often found one pixel left and one down of an ink pixel. Both measured on
    ///     OPTBTNS.GR: "SAVE", "GAME", "RESTORE" in FONT4X5P match the pictures pixel for pixel.
    ///   - PAINTING OVER: every ink pixel and its shadow take the nearest other pixel of the same row
    ///     inside the box (then of the rows above and below), so the button's grain stays.
    ///   - WRITING: the text in upper case, broken at blanks (or "\n") into lines that fit the box's width;
    ///     lines six rows apart, the block centred in the box with the extra row below, each line centred
    ///     with its shadow column counted - the English words come back where they were. A box may name the
    ///     rows of its lines (Tops) where the original spaced them otherwise.
    ///
    /// Engine-free: the game's pictures pass through Localize where UWTextures hands them out, so every look
    /// of a picture (icon, colours, the modern pages) follows. A copy is kept per picture until the language
    /// changes (UWText.LanguageVersion). Only the first game's table exists.
    /// </summary>
    public sealed class UWPictureWords
    {
        /// <summary>One box of lettering in a picture and the text id that replaces it.</summary>
        public sealed class Box
        {
            public int X;

            public int Y;

            public int Width;

            public int Height;

            public string TextId;

            /// <summary>The rows of the lines' tops where the original placed them otherwise than the rule -
            /// used when the text has as many lines; null: the rule.</summary>
            public int[]? Tops;

            /// <summary>The font the words are written in: FONT4X5P on the options panel, FONT5X6I on the stats
            /// page and the map, FONTCHAR for the map's "Level".</summary>
            public UWFonts.FontType Font = UWFonts.FontType.Small;

            /// <summary>Dark ink on a light ground without a shadow (the stats page, the map): the ink is what
            /// is clearly darker than the box's middle brightness. Else bright ink with its shadow.</summary>
            public bool Dark;

            /// <summary>The dark ink's limit, a part of the box's median brightness: 0.7 on the stats page, whose
            /// brown has dark grain of its own; 0.85 on the map, whose words are pressed in with a lighter rim
            /// too (at 0.7 the rims of ERASE and CLOSE would show beside the new words).</summary>
            public float DarkLimit = 0.7f;

            /// <summary>Lines from the box's left edge (the stats page's labels); else centred.</summary>
            public bool Left;

            /// <summary>Columns added between glyphs (negative: closer): the map's "Level" is set a column closer
            /// than FONTCHAR's own spacing - 29 pixels in the picture, 33 in the font (in the font's spacing "Ebene"
            /// would reach the level number).</summary>
            public int Spacing;

            /// <summary>The text in upper case, as the original's lettering (all but the map's "Level").</summary>
            public bool Upper = true;

            public Box(int x, int y, int width, int height, string textId, params int[] tops)
            {
                X = x;
                Y = y;
                Width = width;
                Height = height;
                TextId = textId;
                Tops = tops.Length > 0 ? tops : null;
            }
        }

        /// <summary>A line's pitch: four rows of glyph, the shadow's row, one free.</summary>
        public const int LinePitch = 6;

        /// <summary>The rows of a line with its shadow.</summary>
        public const int LineRows = 5;

        private readonly UWFonts _fonts;

        /// <summary>The small font (FONT4X5P), the options panel's.</summary>
        private readonly UWFont? _font;

        private readonly Dictionary<(UWTexture.TextureTypes, int), Box[]> _table;

        private readonly Dictionary<(UWTexture.TextureTypes, int), UWTexture?> _made = new Dictionary<(UWTexture.TextureTypes, int), UWTexture?>();

        private int _version = -1;

        private int _filesVersion = -1;

        private readonly bool _firstGame;

        /// <summary>The language's own pictures (UWPicturePack): set with the language by the Unity layer
        /// (UWPictureFiles), null for none. One for every game's words, as the language is.</summary>
        public static IUWPictureFilesPort? Files
        {
            get { return s_files; }
            set
            {
                s_files = value;
                s_filesVersion++;
            }
        }

        private static IUWPictureFilesPort? s_files;

        private static int s_filesVersion;

        /// <summary>Why a language's picture was not taken (a wrong size, unreadable), each once - for the log.</summary>
        public static readonly List<string> FileProblems = new List<string>();

        /// <summary>The words of a game's pictures, written in its own fonts.</summary>
        public UWPictureWords(UWFonts fonts, UWGame game)
        {
            _fonts = fonts;
            _firstGame = game == UWGame.Uw1;
            _font = fonts.Get(UWFonts.FontType.Small);
            _table = game == UWGame.Uw1 ? FirstGameTable() : new Dictionary<(UWTexture.TextureTypes, int), Box[]>();
        }

        /// <summary>The boxes of a picture, or null where it carries no words.</summary>
        public Box[]? BoxesOf(UWTexture.TextureTypes type, int index)
        {
            return _table.TryGetValue((type, index), out Box[] boxes) ? boxes : null;
        }

        /// <summary>Whether a kind of picture has any with words or of the language's own (UWTextures.GetTexturesByType).</summary>
        public bool HasType(UWTexture.TextureTypes type)
        {
            if (s_files != null)
                return true;

            foreach ((UWTexture.TextureTypes Type, int Index) key in _table.Keys)
            {
                if (key.Type == type)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The pictures with English in them a translation may replace with its own (uwdump picture-template):
        /// those with words written anew, and the first game's main menu captions (OPBTN.GR 0 to 7, idle and lit,
        /// in a decorative script) and its congratulations at the end (WIN1.BYT), which only a painter can
        /// translate.
        /// </summary>
        public IEnumerable<(UWTexture.TextureTypes Type, int Index)> TranslatablePictures
        {
            get
            {
                foreach ((UWTexture.TextureTypes Type, int Index) key in _table.Keys)
                    yield return key;

                if (!_firstGame)
                    yield break;

                for (int at = 0; at < 8; at++)
                    yield return (UWTexture.TextureTypes.OPBTN, at);

                yield return (UWTexture.TextureTypes.WIN1, 0);
            }
        }

        /// <summary>Every picture with words, for the checks.</summary>
        public IEnumerable<(UWTexture.TextureTypes Type, int Index)> Pictures => _table.Keys;

        /// <summary>
        /// The picture as the language shows it: the same object where nothing is to change (English, a
        /// text left as it is, a picture without words), else a copy with its words written anew - kept
        /// until the language changes.
        /// </summary>
        [return: NotNullIfNotNull("picture")]
        public UWTexture? Localize(UWTexture? picture, UWTexture.TextureTypes type, int index)
        {
            if (picture == null)
                return picture;

            IUWPictureFilesPort? files = s_files;
            bool boxes = _table.ContainsKey((type, index));

            // Most pictures carry no words and the language has no picture of theirs: as they are, at once.
            if (!boxes && (files == null || !files.Has(UWPicturePack.FileName(type, index))))
                return picture;

            if (_version != UWText.LanguageVersion || _filesVersion != s_filesVersion)
            {
                _made.Clear();
                _version = UWText.LanguageVersion;
                _filesVersion = s_filesVersion;
            }

            if (_made.TryGetValue((type, index), out UWTexture? made))
                return made ?? picture;

            made = FromFile(files, picture, type, index);

            if (made == null && boxes)
                made = Write(picture, _table[(type, index)], id => UWText.T(id), id => UWText.English(id));

            _made[(type, index)] = made;

            return made ?? picture;
        }

        /// <summary>The language's own picture in the original's palette, or null (none, unreadable, another size -
        /// FileProblems says which).</summary>
        private static UWTexture? FromFile(IUWPictureFilesPort? files, UWTexture picture, UWTexture.TextureTypes type, int index)
        {
            string name = UWPicturePack.FileName(type, index);

            if (files == null || !files.Has(name))
                return null;

            if (!files.TryRead(name, out int width, out int height, out UWColor32[] pixels))
            {
                Problem(name + ": cannot be read - left as the original");

                return null;
            }

            if (width != picture.Width || height != picture.Height || pixels.Length != width * height)
            {
                Problem(name + ": " + width + " x " + height + ", the original is " + picture.Width + " x " + picture.Height
                    + " - left as the original");

                return null;
            }

            return picture.WithPixels(UWPicturePack.ToIndices(picture, pixels));
        }

        private static void Problem(string problem)
        {
            lock (FileProblems)
            {
                if (!FileProblems.Contains(problem))
                    FileProblems.Add(problem);
            }
        }

        /// <summary>
        /// The picture with the boxes whose text differs from the English written anew; null when none
        /// differs. text and english give a box's text in the language and in English.
        /// </summary>
        public UWTexture? Write(UWTexture picture, Box[] boxes, Func<string, string> text, Func<string, string?> english)
        {
            byte[]? pixels = null;
            UWColor32[]? colours = null;

            foreach (Box box in boxes)
            {
                string boxText = text(box.TextId) ?? string.Empty;

                if (boxText == (english(box.TextId) ?? string.Empty))
                    continue;

                UWFont? font = FontOf(box);

                if (font == null || !font.IsLoaded)
                    continue;

                colours = colours ?? picture.GetUWColor32();
                pixels = pixels ?? (byte[])picture.PaletteIndices.Clone();

                WriteBox(pixels, colours, picture.Width, picture.Height, box, boxText, font);
            }

            return pixels == null ? null : picture.WithPixels(pixels);
        }

        /// <summary>A box's font.</summary>
        public UWFont? FontOf(Box box)
        {
            return _fonts.Get(box.Font);
        }

        /// <summary>
        /// The picture with the lettering of its boxes painted over and nothing written: for words the game
        /// draws as text of its own instead (the stats page's labels in the modern font, UWHudPanel). Null
        /// where the picture has no boxes.
        /// </summary>
        public UWTexture? Erase(UWTexture picture, Box[] boxes)
        {
            if (picture == null || boxes == null)
                return null;

            UWColor32[] colours = picture.GetUWColor32();
            byte[] pixels = (byte[])picture.PaletteIndices.Clone();

            foreach (Box box in boxes)
                WriteBox(pixels, colours, picture.Width, picture.Height, box, null, FontOf(box));

            return picture.WithPixels(pixels);
        }

        /// <summary>The lines a text takes in a box of the small font, upper case (the options panel).</summary>
        public List<string> Lines(string text, int width)
        {
            return Lines(text, width, _font, true, 0);
        }

        /// <summary>The lines a text takes in a box: upper case where the box writes so, broken at "\n" and at
        /// blanks where a line would be wider than the box (a single word wider than it stays whole - uwdump fit
        /// reports it).</summary>
        public List<string> Lines(string? text, int width, UWFont? font, bool upper, int spacing)
        {
            List<string> lines = new List<string>();
            string fullText = text ?? string.Empty;

            foreach (string part in (upper ? UWText.AllCaps(fullText) : fullText).Replace("\\n", "\n").Split('\n'))
            {
                string line = string.Empty;

                foreach (string word in part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;

                    if (line.Length > 0 && LineWidth(font, candidate, spacing) + 1 > width)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else
                        line = candidate;
                }

                lines.Add(line);
            }

            return lines;
        }

        /// <summary>A line's ink width in pixels in the small font, without the free column after its last glyph.</summary>
        public int LineWidth(string line)
        {
            return LineWidth(_font, line, 0);
        }

        /// <summary>A line's ink width in pixels with spacing more columns between glyphs, without the free
        /// column after its last glyph.</summary>
        public static int LineWidth(UWFont? font, string line, int spacing)
        {
            int width = font == null ? 0 : font.MeasureText(line, 0, spacing);

            return width > 0 ? width - spacing - 1 : 0;
        }

        /// <summary>Whether a text fits its box: as many lines as the box holds, none wider than it. The
        /// widest line and the line count for the report.</summary>
        public bool Fits(Box box, string text, out int widest, out int lines)
        {
            UWFont? font = FontOf(box);
            List<string> wrappedLines = Lines(text, box.Width, font, box.Upper, box.Spacing);

            lines = wrappedLines.Count;
            widest = 0;

            foreach (string line in wrappedLines)
                widest = Math.Max(widest, LineWidth(font, line, box.Spacing) + (box.Dark ? 0 : 1));

            // The small font's lines six rows apart; another font's lines only where the box names them.
            bool rows = box.Tops != null ? wrappedLines.Count <= box.Tops.Length
                : box.Font == UWFonts.FontType.Small && wrappedLines.Count * LinePitch - 1 <= box.Height;

            return widest <= box.Width && rows;
        }

        private void WriteBox(byte[] pixels, UWColor32[] colours, int width, int height, Box box, string? text, UWFont? font)
        {
            // The ink and its shadow, as the picture has them.
            Dictionary<int, int> inkCounts = new Dictionary<int, int>();
            Func<UWColor32, bool> isInk = box.Dark ? DarkInk(colours, width, height, box) : (Func<UWColor32, bool>)IsBrightInk;

            for (int y = box.Y; y < box.Y + box.Height && y < height; y++)
            {
                for (int x = box.X; x < box.X + box.Width && x < width; x++)
                {
                    if (isInk(colours[(y * width) + x]))
                        inkCounts[pixels[(y * width) + x]] = inkCounts.TryGetValue(pixels[(y * width) + x], out int count) ? count + 1 : 1;
                }
            }

            if (inkCounts.Count == 0)
                return;

            int ink = Most(inkCounts);
            Dictionary<int, int> shadowCounts = new Dictionary<int, int>();
            bool[] erase = new bool[pixels.Length];

            for (int y = box.Y; y < box.Y + box.Height && y < height; y++)
            {
                for (int x = box.X; x < box.X + box.Width && x < width; x++)
                {
                    if (!isInk(colours[(y * width) + x]))
                        continue;

                    erase[(y * width) + x] = true;

                    if (!box.Dark && x > 0 && y + 1 < height && !isInk(colours[((y + 1) * width) + x - 1]))
                    {
                        int shadow = pixels[((y + 1) * width) + x - 1];

                        shadowCounts[shadow] = shadowCounts.TryGetValue(shadow, out int count) ? count + 1 : 1;
                        erase[((y + 1) * width) + x - 1] = true;
                    }
                }
            }

            int shadowIndex = shadowCounts.Count > 0 ? Most(shadowCounts) : ink;

            // The shadow's colour touching ink inside the box is lettering too: the original's art has dark
            // pixels between glyphs that are no glyph's shadow ("TURN", OPTBTNS.GR 0x33) - left, the painting
            // over would copy them along the row.
            for (int y = box.Y; y < box.Y + box.Height && y < height && !box.Dark; y++)
            {
                for (int x = box.X; x < box.X + box.Width && x < width; x++)
                {
                    if (pixels[(y * width) + x] == shadowIndex && TouchesInk(colours, width, height, x, y))
                        erase[(y * width) + x] = true;
                }
            }

            PaintOver(pixels, erase, width, height, box);

            // Erase only (Erase): nothing written.
            if (text == null || font == null)
                return;

            // The text anew.
            List<string> lines = Lines(text, box.Width, font, box.Upper, box.Spacing);
            int[] tops = new int[lines.Count];

            if (box.Tops != null && box.Tops.Length == lines.Count)
                Array.Copy(box.Tops, tops, tops.Length);
            else
            {
                int pitch = lines.Count * LinePitch - 1 <= box.Height ? LinePitch : LineRows;
                int block = (lines.Count * pitch) - (pitch - LineRows);
                int top = box.Y + (int)Math.Ceiling((box.Height - block) / 2.0);

                for (int line = 0; line < tops.Length; line++)
                    tops[line] = top + (line * pitch);
            }

            for (int pass = box.Dark ? 1 : 0; pass < 2; pass++)
            {
                for (int line = 0; line < lines.Count; line++)
                {
                    int lineWidth = LineWidth(font, lines[line], box.Spacing);
                    int left = box.Left ? box.X
                        : box.Dark ? box.X + ((box.Width - lineWidth) / 2)
                        : box.X + ((box.Width - (lineWidth + 1)) / 2) + 1;

                    DrawLine(pixels, width, height, font, lines[line], left, tops[line], pass == 0 ? shadowIndex : ink,
                        pass == 0, box.Spacing);
                }
            }
        }

        /// <summary>A line of glyphs: the shadow pass one pixel left and one down, the ink pass in place.</summary>
        private static void DrawLine(byte[] pixels, int width, int height, UWFont font, string line, int left, int top, int index,
            bool shadow, int spacing)
        {
            int penX = left;

            foreach (char letter in line)
            {
                if (letter == ' ')
                {
                    penX += font.SpaceWidth + spacing;
                    continue;
                }

                if (!font.TryGetGlyph(letter, out UWFont.Glyph glyph) || glyph.Pixels == null)
                    continue;

                for (int y = 0; y < font.Height; y++)
                {
                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (glyph.Pixels[(y * glyph.Width) + x] == 0)
                            continue;

                        int px = penX + x - (shadow ? 1 : 0);
                        int py = top + y + (shadow ? 1 : 0);

                        if (px >= 0 && py >= 0 && px < width && py < height)
                            pixels[(py * width) + px] = (byte)index;
                    }
                }

                penX += glyph.Width + spacing;
            }
        }

        /// <summary>Every pixel to erase inside the box takes the nearest kept pixel of its row inside the box,
        /// else of the nearest row - never one of the frame around it (the button's black border: copied, it
        /// would leave a dark pixel before "SPIEL LADEN"), and the frame itself is
        /// never painted over (a shadow falling on it is the border's own black).</summary>
        private static void PaintOver(byte[] pixels, bool[] erase, int width, int height, Box box)
        {
            int left = Math.Max(0, box.X);
            int right = Math.Min(width - 1, box.X + box.Width - 1);
            int top = Math.Max(0, box.Y);
            int bottom = Math.Min(height - 1, box.Y + box.Height - 1);
            byte[] source = (byte[])pixels.Clone();

            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    if (!erase[(y * width) + x])
                        continue;

                    int found = -1;

                    for (int row = 0; row <= bottom - top && found < 0; row++)
                    {
                        foreach (int dy in row == 0 ? new[] { 0 } : new[] { -row, row })
                        {
                            int nearY = y + dy;

                            if (nearY < top || nearY > bottom)
                                continue;

                            for (int d = 1; d <= right - left && found < 0; d++)
                            {
                                foreach (int nearX in new[] { x - d, x + d })
                                {
                                    if (nearX >= left && nearX <= right && !erase[(nearY * width) + nearX])
                                    {
                                        found = source[(nearY * width) + nearX];
                                        break;
                                    }
                                }
                            }

                            if (found >= 0)
                                break;
                        }
                    }

                    if (found >= 0)
                        pixels[(y * width) + x] = (byte)found;
                }
            }
        }

        /// <summary>The lettering's ink: bright and nearly grey (measured: 184 to 252, a blue tint of 16 at
        /// most); the buttons' grain is brown or red.</summary>
        private static bool IsBrightInk(UWColor32 colour)
        {
            int min = Math.Min(colour.R, Math.Min(colour.G, colour.B));
            int max = Math.Max(colour.R, Math.Max(colour.G, colour.B));

            return colour.A > 0 && min >= 170 && max - min <= 40;
        }

        private static bool TouchesInk(UWColor32[] colours, int width, int height, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nearX = x + dx;
                    int nearY = y + dy;

                    if ((dx != 0 || dy != 0) && nearX >= 0 && nearY >= 0 && nearX < width && nearY < height && IsBrightInk(colours[(nearY * width) + nearX]))
                        return true;
                }
            }

            return false;
        }

        /// <summary>Dark ink: clearly darker than the box's middle brightness (below the box's DarkLimit of the
        /// median) - the black labels of the stats page on its brown, the map's words pressed into the
        /// parchment.</summary>
        private static Func<UWColor32, bool> DarkInk(UWColor32[] colours, int width, int height, Box box)
        {
            List<int> lights = new List<int>();

            for (int y = box.Y; y < box.Y + box.Height && y < height; y++)
            {
                for (int x = box.X; x < box.X + box.Width && x < width; x++)
                    lights.Add(Light(colours[(y * width) + x]));
            }

            lights.Sort();

            int limit = lights.Count == 0 ? 0 : (int)(lights[lights.Count / 2] * box.DarkLimit);

            return colour => colour.A > 0 && Light(colour) < limit;
        }

        private static int Light(UWColor32 colour)
        {
            return ((colour.R * 3) + (colour.G * 6) + colour.B) / 10;
        }

        private static int Most(Dictionary<int, int> counts)
        {
            int best = -1;
            int bestCount = -1;

            foreach (KeyValuePair<int, int> pair in counts)
            {
                if (pair.Value > bestCount || (pair.Value == bestCount && pair.Key < best))
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }

            return best;
        }

        // ------------------------------------------------- The first game's table

        /// <summary>A button picture (31 x 14 and the detail labels' 34 x 18): its box is the picture
        /// without its one-pixel border.</summary>
        private static Box[] Button(int width, int height, string id, params int[] tops)
        {
            return new[] { new Box(1, 1, width - 2, height - 2, id, tops) };
        }

        /// <summary>A heading (OPTBTNS.GR 0x2E to 0x38): lettering on the stone without a button's border,
        /// its shadow reaching the picture's first column ("RESTORE GAME:")
        /// - its box is the whole picture.</summary>
        private static Box[] Heading(int width, int height, string id, params int[] tops)
        {
            return new[] { new Box(0, 0, width, height, id, tops) };
        }

        /// <summary>The options panel's slot pitch, UWClassicLayout.Options.EntryPitch, kept here so the picture words need no
        /// screen layout; the self-check holds the two equal.</summary>
        public const int OptionsEntryPitch = 15;

        /// <summary>A slot of the options backgrounds (35 x 108): the button picture's box placed at the
        /// slot (UWClassicLayout.Options: the slots one pixel right of the panel, from row 2, 15 apart).</summary>
        private static Box Slot(int slot, string id, params int[] tops)
        {
            return new Box(2, 3 + (slot * OptionsEntryPitch), 29, 12, id, tops);
        }

        /// <summary>The ids of the options panel's words (UWTextEnglish.Pictures).</summary>
        public const string SaveGame = "picture.options.save_game";

        public const string RestoreGame = "picture.options.restore_game";

        public const string Music = "picture.options.music";

        public const string Sound = "picture.options.sound";

        public const string Detail = "picture.options.detail";

        public const string ReturnToGame = "picture.options.return_to_game";

        public const string QuitGame = "picture.options.quit_game";

        private static Dictionary<(UWTexture.TextureTypes, int), Box[]> FirstGameTable()
        {
            UWTexture.TextureTypes o = UWTexture.TextureTypes.OPTBTNS;
            Dictionary<(UWTexture.TextureTypes, int), Box[]> table = new Dictionary<(UWTexture.TextureTypes, int), Box[]>();

            void Pair(int idle, string id, params int[] tops)
            {
                table[(o, idle)] = Button(31, 14, id, tops);
                table[(o, idle + 1)] = Button(31, 14, id, tops);
            }

            // The buttons, idle and lit (UWOptionsMenuModel's picture numbers).
            Pair(0x06, SaveGame);
            Pair(0x08, RestoreGame);
            Pair(0x0A, Music);
            Pair(0x0C, Sound);
            Pair(0x0E, Detail);
            Pair(0x10, ReturnToGame);
            Pair(0x12, QuitGame);
            Pair(0x14, "picture.options.on");
            Pair(0x16, "picture.options.off");
            Pair(0x18, "picture.options.cancel");
            Pair(0x1A, "picture.options.done");
            Pair(0x1C, "picture.options.done");
            Pair(0x26, "picture.options.low");
            Pair(0x28, "picture.options.medium");
            Pair(0x2A, "picture.options.high");
            Pair(0x2C, "picture.options.very_high");
            Pair(0x39, "picture.options.yes");
            Pair(0x3B, "picture.options.no");

            // The headings: one picture each.
            table[(o, 0x2E)] = Heading(31, 14, "picture.options.restore_title");
            table[(o, 0x2F)] = Heading(31, 14, "picture.options.music_is_on");
            table[(o, 0x30)] = Heading(31, 14, "picture.options.music_is_off");
            table[(o, 0x31)] = Heading(31, 14, "picture.options.sound_is_on");
            table[(o, 0x32)] = Heading(31, 14, "picture.options.sound_is_off");
            table[(o, 0x33)] = Heading(31, 14, "picture.options.turn_music", 1, 7);
            table[(o, 0x34)] = Heading(31, 14, "picture.options.turn_sound", 1, 7);
            table[(o, 0x35)] = Heading(34, 18, "picture.options.detail_is_low", 1, 6, 12);
            table[(o, 0x36)] = Heading(34, 18, "picture.options.detail_is_medium", 1, 6, 12);
            table[(o, 0x37)] = Heading(34, 18, "picture.options.detail_is_high", 1, 6, 12);
            table[(o, 0x38)] = Heading(34, 18, "picture.options.detail_is_very_high", 1, 6, 12);

            // The backgrounds: their painted buttons (covered by the button pictures in the game) and the
            // headings they show themselves.
            table[(o, 0x01)] = new[]
            {
                Slot(0, SaveGame), Slot(1, RestoreGame), Slot(2, Music), Slot(3, Sound), Slot(4, Detail), Slot(5, ReturnToGame),
                Slot(6, QuitGame)
            };
            table[(o, 0x02)] = new[] { Slot(0, "picture.options.save_title"), Slot(5, "picture.options.cancel") };
            table[(o, 0x03)] = new[]
            {
                Slot(0, "picture.options.quit_title"), Slot(1, "picture.options.are_you_sure", 19, 24), Slot(2, "picture.options.yes"),
                Slot(3, "picture.options.no")
            };
            table[(o, 0x04)] = new[]
            {
                Slot(0, "picture.options.music_is_on"), Slot(1, "picture.options.turn_music", 18, 24), Slot(2, "picture.options.on"),
                Slot(3, "picture.options.off"), Slot(4, "picture.options.done")
            };
            table[(o, 0x05)] = new[]
            {
                new Box(1, 2, 32, 16, "picture.options.detail_is_low", 2, 7, 13), new Box(1, 19, 33, 13, "picture.options.set_new_level", 21, 27),
                Slot(2, "picture.options.low"), Slot(3, "picture.options.medium"), Slot(4, "picture.options.high"),
                Slot(5, "picture.options.very_high"), Slot(6, "picture.options.done")
            };

            // THE STATS PAGE (PANELS.GR 2, 83 x 114): STR to EXP in FONT5X6I, black without a shadow, each from
            // column 7, seven rows apart from row 21 (the glyphs match the picture); the
            // values beside them are drawn by the game (UWHudPanel.RefreshStats).
            string[] statIds =
            {
                "picture.stats.str", "picture.stats.dex", "picture.stats.int", "picture.stats.vit", "picture.stats.mana", "picture.stats.exp"
            };
            Box[] stats = new Box[statIds.Length];

            for (int row = 0; row < statIds.Length; row++)
            {
                stats[row] = new Box(7, 20 + (row * 7), 34, 7, statIds[row], 21 + (row * 7))
                {
                    Font = UWFonts.FontType.Italic, Dark = true, Left = true
                };
            }

            table[(UWTexture.TextureTypes.PANELS, 2)] = stats;

            // THE MAP (BLNKMAP.BYT, 320 x 200): "Level" at the top in FONTCHAR from column 253 (the level's number
            // is drawn beside it by the game, UWHudMap, and moves right after a wider word - the box reaches to just
            // before the folded corner), ERASE under the eraser and CLOSE in its scroll in
            // FONT5X6I, pressed dark into the parchment, centred.
            table[(UWTexture.TextureTypes.BLNKMAP, 0)] = new[]
            {
                new Box(253, 8, 40, 9, "picture.map.level", 8) { Font = UWFonts.FontType.CharacterGeneration, Dark = true, Left = true, Upper = false, Spacing = -1 },
                new Box(267, 138, 35, 7, "picture.map.erase", 139) { Font = UWFonts.FontType.Italic, Dark = true, DarkLimit = 0.85f },
                new Box(274, 160, 25, 7, "picture.map.close", 161) { Font = UWFonts.FontType.Italic, Dark = true, DarkLimit = 0.85f }
            };

            return table;
        }
    }
}
