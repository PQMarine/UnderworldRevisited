using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE MODERN INTERFACE'S FONT, chosen in one place (the original font as an option, and other fonts for the
    /// translations). The texts of the modern scheme's parts register here when they are made (Register); just before the
    /// canvases are drawn each gets the font chosen (UWUserSettings.InterfaceFont):
    ///   - MODERN: the font its part gave it (Lexend Exa), untouched.
    ///   - ORIGINAL: the game's FONT5X6P, built as a Unity font from the player's own FONT*.SYS, its
    ///     capitals (5 rows) as high as the modern font's at the text's fontSize (about 0.7 of it) -
    ///     at the size of the original's other pictures it was far too big for the parts -, 1/1.2 as wide like them
    ///     (UWModernHudArt.PixelAspectX). A text with a character the original lacks keeps the modern font (the
    ///     original's fonts are ASCII, plus the German letters UWFontGlyphBuilder draws in their style).
    /// The menu bar, the layout editor and the help window are the port's tools and keep the modern
    /// font. A language's own font (grammar.rule.font) is not chosen here:
    /// the modern fonts fall back to its installed fonts themselves (UWFallbackFont.Follow), and a text
    /// with a character the original lacks keeps the modern font in the original face too.
    ///
    /// A font built at run time has no line height (Unity keeps it in the asset only), so each is a
    /// copy of an empty template with the right one (Resources/UWFontTemplates, Editor/UWFontTemplates),
    /// filled with the glyphs; one per size, cached.
    /// </summary>
    public static class UWUiFonts
    {
        public enum FaceEnum
        {
            Modern = 0,
            Original = 1
        }

        /// <summary>How many of the template's line heights exist (Editor/UWFontTemplates).</summary>
        private const int MaxLineHeight = 96;

        private sealed class Entry
        {
            public Text Text;

            /// <summary>The font the part gave the text - what it shows in the modern face.</summary>
            public Font Modern;

            /// <summary>A lone sign in a disc (UWCentredGlyph): its size rounded down, so it keeps clear
            /// of the ring (the bags' slot numbers would touch it).</summary>
            public bool Centred;

            /// <summary>Puts the text on the modern font's line whatever its font (UWFontBaseline).</summary>
            public UWFontBaseline Baseline;
        }

        private static readonly List<Entry> s_texts = new List<Entry>();

        /// <summary>Typographic characters the original lacks, drawn with its ASCII ones (for example
        /// the minimap's "−").</summary>
        private static readonly Dictionary<char, char> s_aliases = new Dictionary<char, char>
        {
            { '−', '-' }, { '–', '-' }, { '—', '-' }, { '‘', '\'' }, { '’', '\'' }, { '“', '"' },
            { '”', '"' }, { '×', 'x' }
        };

        private static readonly Dictionary<int, Font> s_originalFonts = new Dictionary<int, Font>();

        private static readonly HashSet<Font> s_ownFonts = new HashSet<Font>();

        private static UWFont s_glyphs;

        private static Texture2D s_atlas;

        private static int s_atlasColumns;

        private static int s_cellWidth;

        private static int s_cellHeight;

        /// <summary>The atlas cell of each character: the font's own at their code, the added ones
        /// (UWFontGlyphBuilder's German letters) behind them in the order of their codes.</summary>
        private static readonly List<int> s_cellCodes = new List<int>();

        /// <summary>A text of the modern interface: it follows the font chosen from now on.</summary>
        public static void Register(Text text)
        {
            if (text == null)
                return;

            s_texts.Add(new Entry { Text = text, Modern = text.font, Baseline = text.gameObject.AddComponent<UWFontBaseline>() });
        }

        /// <summary>
        /// Gives a registered text at once the font it gets at its current fontSize and text, for a
        /// part that MEASURES it in the same frame (preferredHeight). Else it measures with last
        /// frame's font: the original font's sizes are steps and ignore fontSize, so a part fitting
        /// its text by making it smaller would see no change, shrink to the end, get the small font, then
        /// fit at full size, get the large one again - every frame (the conversation's answers).
        /// </summary>
        public static void ApplyNow(Text text, FaceEnum face, UWFont font)
        {
            if (text == null)
                return;

            foreach (Entry entry in s_texts)
            {
                if (entry.Text != text)
                    continue;

                if (text.font != null && !s_ownFonts.Contains(text.font))
                    entry.Modern = text.font;

                bool original = face == FaceEnum.Original && EnsureGlyphs(font);
                Font wanted = original && Covers(text.text, text.supportRichText)
                    ? OriginalFont(text.fontSize, entry.Centred) : entry.Modern;

                if (wanted != null && text.font != wanted)
                    text.font = wanted;

                return;
            }
        }

        /// <summary>Gives every registered text its font, before the canvases are drawn (UWModernUi): the face in force and the
        /// running game's small font, null without data.</summary>
        public static void Apply(FaceEnum face, UWFont font)
        {
            bool original = face == FaceEnum.Original && EnsureGlyphs(font);

            for (int at = s_texts.Count - 1; at >= 0; at--)
            {
                Entry entry = s_texts[at];
                Text text = entry.Text;

                if (text == null)
                {
                    s_texts.RemoveAt(at);
                    continue;
                }

                entry.Centred = text.GetComponent<UWCentredGlyph>() != null;

                if (entry.Baseline != null)
                {
                    bool on = !entry.Centred;

                    if (entry.Baseline.Reference != entry.Modern || entry.Baseline.enabled != on)
                    {
                        entry.Baseline.Reference = entry.Modern;
                        entry.Baseline.enabled = on;
                        text.SetVerticesDirty();
                    }
                }

                // A part may change its text's font itself; that is the modern one from then on.
                if (text.font != null && !s_ownFonts.Contains(text.font))
                    entry.Modern = text.font;

                Font wanted = original && Covers(text.text, text.supportRichText)
                    ? OriginalFont(text.fontSize, entry.Centred) : entry.Modern;

                if (wanted != null && text.font != wanted)
                    text.font = wanted;
            }
        }

        /// <summary>Whether the original font has every character of the text - the rich text's tags
        /// (the message colours' &lt;color&gt;) not counted, they are not drawn.</summary>
        private static bool Covers(string text, bool richText)
        {
            if (string.IsNullOrEmpty(text))
                return true;

            bool inTag = false;

            foreach (char ch in text)
            {
                if (richText && ch == '<')
                    inTag = true;

                if (inTag)
                {
                    if (ch == '>')
                        inTag = false;

                    continue;
                }

                if (ch == ' ' || ch == '\n' || ch == '\r')
                    continue;

                char drawn = s_aliases.TryGetValue(ch, out char alias) ? alias : ch;

                // The font's own and added glyphs only: the atlas holds those, not the language's font's
                // (UWFont.Fallback) - a text with such a character keeps the modern font,
                // which falls back to the language's installed fonts (UWFallbackFont).
                if (!s_glyphs.TryGetOwnGlyph(drawn, out UWFont.Glyph glyph) || glyph.Width <= 0)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// The running game's FONT5X6P and its glyphs in one texture, once the data is loaded. THE RUNNING GAME'S DATA
        /// (UWModernUi.Data, both games): the font comes from the data of the game that runs, so the second game's modern
        /// interface gets the original face too when "Original" is chosen. Built anew when another game's font comes.
        /// </summary>
        private static bool EnsureGlyphs(UWFont font)
        {
            if (font == null || !font.IsLoaded || font.GlyphCount == 0)
                return s_atlas != null;

            if (s_atlas != null && font == s_glyphs)
                return true;

            // Another game's font: the fonts built on the last atlas go with it.
            s_originalFonts.Clear();

            int maxWidth = 1;

            s_cellCodes.Clear();

            for (int code = 0; code < font.GlyphCount; code++)
                s_cellCodes.Add(code);

            s_cellCodes.AddRange(font.AddedCodes);

            foreach (int code in s_cellCodes)
            {
                if (font.TryGetGlyph(code, out UWFont.Glyph glyph))
                    maxWidth = Mathf.Max(maxWidth, glyph.Width);
            }

            s_cellWidth = maxWidth + 1;
            s_cellHeight = font.Height + 1;
            s_atlasColumns = 16;

            int rows = (s_cellCodes.Count + s_atlasColumns - 1) / s_atlasColumns;
            Color32[] pixels = new Color32[s_atlasColumns * s_cellWidth * rows * s_cellHeight];
            int atlasWidth = s_atlasColumns * s_cellWidth;
            int atlasHeight = rows * s_cellHeight;

            for (int cell = 0; cell < s_cellCodes.Count; cell++)
            {
                if (!font.TryGetGlyph(s_cellCodes[cell], out UWFont.Glyph glyph))
                    continue;

                int cellX = (cell % s_atlasColumns) * s_cellWidth;
                int cellY = (cell / s_atlasColumns) * s_cellHeight;

                for (int y = 0; y < font.Height; y++)
                {
                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (glyph.Pixels[(y * glyph.Width) + x] == 0)
                            continue;

                        // The texture's rows run bottom-up, the glyph's top-down.
                        int textureY = cellY + (font.Height - 1 - y);

                        pixels[(textureY * atlasWidth) + cellX + x] = new Color32(255, 255, 255, 255);
                    }
                }
            }

            s_atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false);
            s_atlas.name = "UWUiFonts original atlas";
            s_atlas.filterMode = FilterMode.Point;
            s_atlas.wrapMode = TextureWrapMode.Clamp;
            s_atlas.SetPixels32(pixels);
            s_atlas.Apply(false, false);
            s_glyphs = font;

            return true;
        }

        /// <summary>The original font for a text of this fontSize: its five capital rows as high as a
        /// modern capital (0.7 of the fontSize), in whole screen pixels per font pixel - rounded up from
        /// a quarter, so the small texts (counts, weights, the bar's numbers) get two pixels, not one
        /// (at one they are tiny), and two at least: at one the character panel's
        /// labels were hard to read, and at two the original is still narrower than Lexend Exa.</summary>
        private static Font OriginalFont(int fontSize, bool centred = false)
        {
            float exactScale = fontSize * 0.7f / 5f;
            int scale = Mathf.Max(2, centred ? Mathf.FloorToInt(exactScale) : Mathf.RoundToInt(exactScale + 0.25f));

            if (s_originalFonts.TryGetValue(scale, out Font font) && font != null)
                return font;

            int lineHeight = Mathf.Clamp((s_glyphs.Height + 1) * scale, 1, MaxLineHeight);
            Font template = Resources.Load<Font>("UWFontTemplates/LineHeight" + lineHeight);

            if (template == null)
                return null;

            font = Object.Instantiate(template);
            font.name = "UWUiFonts original x" + scale;

            Material material = new Material(Graphic.defaultGraphicMaterial);

            material.mainTexture = s_atlas;
            font.material = material;

            float across = scale * UWModernHudArt.PixelAspectX;
            List<CharacterInfo> infos = new List<CharacterInfo>();

            for (int cell = 0; cell < s_cellCodes.Count; cell++)
            {
                int code = s_cellCodes[cell];

                if (code == ' ')
                {
                    infos.Add(new CharacterInfo { index = ' ', advance = Mathf.Max(1, Mathf.RoundToInt(s_glyphs.SpaceWidth * across)) });
                    continue;
                }

                if (!s_glyphs.TryGetGlyph(code, out UWFont.Glyph glyph) || glyph.Width <= 0)
                    continue;

                int width = Mathf.Max(1, Mathf.RoundToInt(glyph.Width * across));
                // Above the baseline, the line's top at the ascent (the template's line height), the
                // capitals (all rows but the last, the descenders' row) in the line's middle - with
                // the whole glyph centred a "+" sits high.
                int top = lineHeight - ((lineHeight - ((s_glyphs.Height - 1) * scale)) / 2);

                // The quad on the glyph's lit pixels only, not its whole cell with the spacing column
                // and the empty rows (the advance keeps the cell): a sign centred by its ink
                // (UWCentredGlyph) then sits in the middle exactly.
                int left = int.MaxValue, right = -1, rowTop = int.MaxValue, rowBottom = -1;

                for (int y = 0; y < s_glyphs.Height; y++)
                {
                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (glyph.Pixels[(y * glyph.Width) + x] == 0)
                            continue;

                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x);
                        rowTop = Mathf.Min(rowTop, y);
                        rowBottom = Mathf.Max(rowBottom, y);
                    }
                }

                if (right < 0)
                {
                    infos.Add(new CharacterInfo { index = code, advance = width });
                    continue;
                }

                int cellX = (cell % s_atlasColumns) * s_cellWidth;
                int cellY = (cell / s_atlasColumns) * s_cellHeight;
                // The atlas's rows run bottom-up: glyph row y is texture row cell + Height - 1 - y.
                float u0 = (cellX + left) / (float)s_atlas.width;
                float u1 = (cellX + right + 1) / (float)s_atlas.width;
                float v0 = (cellY + s_glyphs.Height - 1 - rowBottom) / (float)s_atlas.height;
                float v1 = (cellY + s_glyphs.Height - rowTop) / (float)s_atlas.height;

                infos.Add(new CharacterInfo
                {
                    index = code,
                    uvBottomLeft = new Vector2(u0, v0),
                    uvBottomRight = new Vector2(u1, v0),
                    uvTopLeft = new Vector2(u0, v1),
                    uvTopRight = new Vector2(u1, v1),
                    minX = Mathf.RoundToInt(left * across),
                    maxX = Mathf.RoundToInt((right + 1) * across),
                    minY = top - ((rowBottom + 1) * scale),
                    maxY = top - (rowTop * scale),
                    advance = width
                });
            }

            // The typographic characters as their ASCII ones.
            foreach (KeyValuePair<char, char> alias in s_aliases)
            {
                CharacterInfo same = infos.Find(info => info.index == alias.Value);

                if (same.advance > 0)
                {
                    same.index = alias.Key;
                    infos.Add(same);
                }
            }

            font.characterInfo = infos.ToArray();
            s_originalFonts[scale] = font;
            s_ownFonts.Add(font);

            return font;
        }
    }
}
