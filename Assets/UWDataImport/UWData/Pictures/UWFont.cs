#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// An original font from "font*.sys" (uw-formats.txt 3.5). The characters are
    /// 1-bit bitmaps, each with its own width - i.e. non-monospaced in the sense of "every
    /// character as wide as it needs to be".
    ///
    /// A Unity font cannot rebuild the original lettering
    /// pixel-exactly. This class provides the real character bitmaps, which
    /// UWTextRaster draws.
    ///
    /// The six fonts of the game:
    ///   font4x5p.sys  small font
    ///   font5x6i.sys  italic, character stats screen
    ///   font5x6p.sys  normal font, scrolls and messages
    ///   fontbig.sys   large font, cutscenes
    ///   fontbutn.sys  buttons
    ///   fontchar.sys  character creation
    ///
    /// The files hold ASCII only. Characters beyond them can be added at run time (AddGlyph):
    /// UWFonts adds the German letters UWFontGlyphBuilder draws in each font's style;
    /// TryGetGlyph, MeasureText and everything drawing through them count
    /// those like the font's own. What is still missing beyond ASCII comes from the language's font
    /// where it names one (Fallback), else from its plain letters (UWBaseLetters).
    /// </summary>
    public class UWFont
    {
        public struct Glyph
        {
            /// <summary>Width in pixels - differs per character.</summary>
            public int Width;

            /// <summary>Width*Height values, 1 where colour should go.</summary>
            public byte[] Pixels;
        }

        private const int HeaderSize = 12;

        private readonly Glyph[] _glyphs;

        public int Height { get; private set; }

        /// <summary>Width of the space character in pixels.</summary>
        public int SpaceWidth { get; private set; }

        public int MaxWidth { get; private set; }

        public int GlyphCount => _glyphs.Length;

        public bool IsLoaded { get; private set; }

        /// <summary>The characters added at run time beyond the font's own (AddGlyph), by their
        /// Unicode code; null while there are none.</summary>
        private SortedDictionary<int, Glyph>? _addedGlyphs;

        public UWFont(string fileName)
            : this(File.Exists(fileName) ? File.ReadAllBytes(fileName) : null)
        {
        }

        /// <summary>The font from the bytes of a font*.sys (null or too short: an empty font that is
        /// not loaded).</summary>
        public UWFont(byte[]? data)
        {
            byte[]? bytes = data;

            if (bytes == null || bytes.Length < HeaderSize)
            {
                _glyphs = new Glyph[0];
                return;
            }

            // 0x0000 is always 1 according to the docs and is not needed.
            int charSize = UWBinary.Read16(bytes, 2);
            SpaceWidth = UWBinary.Read16(bytes, 4);
            Height = UWBinary.Read16(bytes, 6);
            int rowBytes = UWBinary.Read16(bytes, 8);
            MaxWidth = UWBinary.Read16(bytes, 10);

            if (charSize <= 0 || Height <= 0 || rowBytes <= 0)
            {
                _glyphs = new Glyph[0];
                return;
            }

            // Each character occupies charsize bytes of bitmap plus one byte of width.
            int count = (bytes.Length - HeaderSize) / (charSize + 1);
            _glyphs = new Glyph[count];

            for (int index = 0; index < count; index++)
            {
                int offset = HeaderSize + (index * (charSize + 1));
                int width = bytes[offset + charSize];

                // According to the docs, fontbig.sys and font5x6p.sys contain characters wider
                // than the maxwidth field states - so the actual width of the character
                // is used here and not clamped to maxwidth.
                byte[] pixels = new byte[width * Height];

                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        // Each image row starts at a byte boundary; the remaining bits
                        // of a row stay unused.
                        int byteIndex = offset + (y * rowBytes) + (x >> 3);

                        if (byteIndex >= bytes.Length)
                            continue;

                        int bit = 7 - (x & 7);
                        pixels[(y * width) + x] = (byte)((bytes[byteIndex] >> bit) & 1);
                    }
                }

                _glyphs[index] = new Glyph
                {
                    Width = width,
                    Pixels = pixels
                };
            }

            IsLoaded = true;
        }

        /// <summary>The glyph of a character: the font's own below GlyphCount, an added one (AddGlyph)
        /// beyond it, beyond ASCII one of the language's font (Fallback) where the
        /// language names one, and last its plain letters (UWBaseLetters).</summary>
        public bool TryGetGlyph(int index, out Glyph glyph)
        {
            if (TryGetOwnGlyph(index, out glyph))
                return true;

            return TryFallback(index, out glyph) || TryBaseLetters(index, out glyph);
        }

        /// <summary>The font's own glyph or an added one (AddGlyph), never the language's font - for whoever
        /// copies the font's glyphs elsewhere (UWUiFonts' atlas) or builds on them (UWFontGlyphBuilder).</summary>
        public bool TryGetOwnGlyph(int index, out Glyph glyph)
        {
            if (index < 0 || index >= _glyphs.Length)
            {
                if (_addedGlyphs != null && _addedGlyphs.TryGetValue(index, out glyph))
                    return true;

                glyph = default;
                return false;
            }

            glyph = _glyphs[index];
            return true;
        }

        // ------------------------------------------------- The language's font

        private static IUWGlyphPort? s_fallback;

        /// <summary>
        /// THE LANGUAGE'S FONT for the characters the original fonts lack (IUWGlyphPort; the Unity layer
        /// sets it with the language - UWFallbackFont, from grammar.rule.font). Asked only beyond ASCII,
        /// for a character neither the font's own nor added: ASCII and the German letters draw exactly as
        /// before, with or without it. Null: none (English, German).
        /// </summary>
        public static IUWGlyphPort? Fallback
        {
            get { return s_fallback; }
            set
            {
                if (ReferenceEquals(s_fallback, value))
                    return;

                s_fallback = value;
                FallbackVersion++;
            }
        }

        /// <summary>Counts the changes of Fallback - every font forgets the glyphs it had from the one
        /// before, and whoever keeps pictures of text (UWTextTextures) draws them anew.</summary>
        public static int FallbackVersion { get; private set; }

        /// <summary>The glyphs this font had from Fallback (null: the source has no such character), as of
        /// _fallbackVersion.</summary>
        private Dictionary<int, Glyph?>? _fallbackGlyphs;

        private int _fallbackVersion = -1;

        private bool TryFallback(int code, out Glyph glyph)
        {
            glyph = default;

            IUWGlyphPort? source = s_fallback;

            if (source == null || code <= 0x7E || !IsLoaded)
                return false;

            if (_fallbackGlyphs == null || _fallbackVersion != FallbackVersion)
            {
                _fallbackGlyphs = new Dictionary<int, Glyph?>();
                _fallbackVersion = FallbackVersion;
            }

            if (!_fallbackGlyphs.TryGetValue(code, out Glyph? known))
            {
                known = null;

                if (source.TryGetGlyph(this, code, out Glyph made) && made.Width > 0 && made.Pixels != null
                    && made.Pixels.Length == made.Width * Height)
                    known = made;

                _fallbackGlyphs[code] = known;
            }

            if (known == null)
                return false;

            glyph = known.Value;
            return true;
        }

        /// <summary>The glyphs made from plain letters (null: the character has none, or the font lacks them).</summary>
        private Dictionary<int, Glyph?>? _baseLetterGlyphs;

        /// <summary>The character's plain letters side by side, each as this font draws it: an accent goes, a
        /// ligature becomes its two letters. Added glyphs count, so a later AddGlyph is not hidden: the own
        /// lookup comes first in TryGetGlyph.</summary>
        private bool TryBaseLetters(int code, out Glyph glyph)
        {
            glyph = default;

            if (code <= 0x7E || !IsLoaded)
                return false;

            if (_baseLetterGlyphs == null)
                _baseLetterGlyphs = new Dictionary<int, Glyph?>();

            if (!_baseLetterGlyphs.TryGetValue(code, out Glyph? known))
            {
                known = BuildBaseLetters(UWBaseLetters.Of(code));
                _baseLetterGlyphs[code] = known;
            }

            if (known == null)
                return false;

            glyph = known.Value;
            return true;
        }

        private Glyph? BuildBaseLetters(string? letters)
        {
            if (string.IsNullOrEmpty(letters))
                return null;

            List<Glyph> parts = new List<Glyph>();
            int width = 0;

            foreach (char letter in letters)
            {
                Glyph part;

                // The space has no ink of its own here: MeasureText and the drawing take SpaceWidth for ' '.
                if (letter == ' ')
                    part = new Glyph { Width = SpaceWidth, Pixels = new byte[SpaceWidth * Height] };
                else if (!TryGetOwnGlyph(letter, out part) || part.Width <= 0 || part.Pixels == null)
                    return null;

                parts.Add(part);
                width += part.Width;
            }

            if (parts.Count == 1)
                return parts[0];

            byte[] pixels = new byte[width * Height];
            int left = 0;

            foreach (Glyph part in parts)
            {
                for (int y = 0; y < Height; y++)
                    System.Array.Copy(part.Pixels, y * part.Width, pixels, (y * width) + left, part.Width);

                left += part.Width;
            }

            return new Glyph { Width = width, Pixels = pixels };
        }

        /// <summary>
        /// A character added at run time (UWFontGlyphBuilder: the German letters), under its Unicode code. Only beyond the
        /// font's own glyphs - a character the
        /// font has keeps its own, so the English texts draw exactly as the original - and only a glyph of
        /// the font's height; false otherwise.
        /// </summary>
        public bool AddGlyph(int code, Glyph glyph)
        {
            if (!IsLoaded || code < GlyphCount || glyph.Width <= 0 || glyph.Pixels == null
                || glyph.Pixels.Length != glyph.Width * Height)
                return false;

            if (_addedGlyphs == null)
                _addedGlyphs = new SortedDictionary<int, Glyph>();

            _addedGlyphs[code] = glyph;
            return true;
        }

        /// <summary>The codes of the added characters, in ascending order.</summary>
        public IEnumerable<int> AddedCodes
        {
            get { return _addedGlyphs != null ? _addedGlyphs.Keys : (IEnumerable<int>)new int[0]; }
        }

        /// <summary>Width of a string in pixels, with spacing pixels added after every
        /// character (see UWFontRenderer.CharacterSpacing).</summary>
        public int MeasureText(string text, int firstCharacter, int spacing)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            int width = 0;

            for (int at = 0; at < text.Length; at++)
            {
                char letter = text[at];

                // A colour code (backslash and digit, see UWFontRenderer) has no width.
                if (IsColourCode(text, at))
                {
                    at++;
                    continue;
                }

                if (letter == ' ')
                {
                    width += SpaceWidth + spacing;
                    continue;
                }

                if (TryGetGlyph(letter - firstCharacter, out Glyph glyph))
                    width += glyph.Width + spacing;
            }

            return width;
        }

        /// <summary>Whether a colour code of the game texts stands at this position: a backslash
        /// and a digit, e.g. "\\4Save Game Failed." (block 1). The digit selects the
        /// text colour, 0 is the ordinary one; the code itself is never drawn.</summary>
        public static bool IsColourCode(string text, int at)
        {
            return at >= 0 && at + 1 < text.Length
                && text[at] == '\\' && text[at + 1] >= '0' && text[at + 1] <= '9';
        }
    }
}
