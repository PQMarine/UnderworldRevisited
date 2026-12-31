using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UWDataImport.UWData;
using Object = UnityEngine.Object;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE LANGUAGE'S FONT: the fonts a language names in its header
    /// (grammar.rule.font, UWLanguageFont) draw what the port's own fonts lack - Chinese, Japanese, Korean,
    /// Cyrillic, Greek. No font is shipped with the game; a translator puts one beside the texts
    /// (Languages/zh-TW.otf) or names one the system has (os:Microsoft JhengHei). Put in force with the
    /// language (UWLanguage.Apply calls Apply), so the switch of language takes it at once.
    ///
    /// THE CLASSIC INTERFACE (the original's FONT*.SYS, drawn engine-free by UWTextRaster): this class is
    /// the fonts' fallback (UWFont.Fallback, IUWGlyphPort). A character beyond ASCII that a font neither
    /// has nor got added is rasterised by the first entry of the list that has it, MONOCHROME (TextCore's
    /// RASTER_HINTED: every pixel ink or not, no grey to threshold), at the size where the entry's capitals
    /// are as tall as the original font's, and fitted into its rows by the engine-free rule
    /// (UWFallbackGlyphs) - in the original's colour, as UWTextRaster draws every glyph. The rasteriser is
    /// TextCore's FontAsset, made at run time from the file (FontAsset.CreateFontAsset(path, face, size,
    /// padding, mode, width, height)) or from an installed family (CreateFontAsset(family, style, size,
    /// padding, mode) - the family as FontEngine.GetSystemFontNames lists it, "Microsoft JhengHei - Regular";
    /// "Regular" is asked first, then the family's first style); its atlas is readable (a texture made at
    /// run time), the glyph is read from it and the atlas is only a scratch pad - when it is full a fresh
    /// one is made. The FontAsset makes itself a material with Unity's built-in
    /// Hidden/Internal-GUITextureClipText (measured in the editor); nothing here draws with it. A file or a
    /// family that is not there, or a FontAsset that cannot be made, is skipped (logged once); ASCII and
    /// the German letters never come here, so English and German draw byte for byte as before.
    ///
    /// THE MODERN INTERFACE (uGUI's Text with Lexend Exa, Liberation Sans and Unity's LegacyRuntime): these
    /// are Unity's DYNAMIC fonts, which draw a character they lack with another font: first the names in
    /// Font.fontNames (the import's own name), then fonts of the system Unity finds itself (measured
    /// on Windows 11: Lexend Exa drew an ideograph with Microsoft YaHei). The os: entries are put
    /// after the font's own names (Follow, Apply), so the language's choice comes first; setting
    /// fontNames at run time takes effect for the characters drawn after it (measured in the editor: a
    /// character not drawn before came from the newly named font, one drawn before kept its earlier
    /// font - Unity keeps a drawn character in the font's texture; a restart clears that). A FONT FILE
    /// CANNOT BE A DYNAMIC FONT'S FALLBACK: Unity makes a dynamic font only from an imported asset or an
    /// installed font (Font.CreateDynamicFontFromOSFont) - a file in Languages reaches the classic
    /// interface only; the modern one takes what the system has. Fonts the port made itself (UWUiFonts'
    /// original face) are not dynamic: a text with a character they lack keeps the modern font.
    ///
    /// HOW UNITY FINDS AN INSTALLED FONT: by the family name in the system's font folders - on Windows the
    /// fonts under C:\Windows\Fonts (Font.GetPathsToOSFonts listed 155 files there on the machine measured,
    /// none from the per-user font folder %LOCALAPPDATA%\Microsoft\Windows\Fonts, which holds one), on Linux
    /// the folders of the system's font configuration
    /// (/usr/share/fonts, ~/.local/share/fonts; not tested here). Font.GetOSInstalledFontNames and
    /// FontEngine.GetSystemFontNames list what it sees.
    /// </summary>
    public sealed class UWFallbackFont : IUWGlyphPort
    {
        private const GlyphRenderMode RenderMode = GlyphRenderMode.RASTER_HINTED;

        /// <summary>The atlas of a file's font per size; a fresh one when it is full.</summary>
        private const int AtlasSize = 512;

        private const int AtlasPadding = 1;

        /// <summary>The spec in force (UWLanguageFont.Sources joined), "" for none.</summary>
        private static string s_spec = string.Empty;

        private static UWFallbackFont s_current;

        /// <summary>The port's dynamic fonts and their own fallback names, as they came (Follow).</summary>
        private static readonly Dictionary<Font, string[]> s_followed = new Dictionary<Font, string[]>();

        /// <summary>The os: families of the language in force, in order.</summary>
        private static readonly List<string> s_osFamilies = new List<string>();

        private static bool s_quitHooked;

        // ------------------------------------------------- Choosing

        /// <summary>
        /// The language's fonts in force (UWLanguage.Apply, after the language's texts): the classic fonts'
        /// fallback (UWFont.Fallback) and the modern fonts' fallback names. Nothing changes while the list
        /// stays the same; none (English, German) leaves everything as it was before this wave.
        /// </summary>
        public static void Apply()
        {
            List<UWLanguageFont.Source> sources = UWLanguageFont.Sources;
            string spec = string.Join(", ", sources);

            if (spec == s_spec)
                return;

            s_spec = spec;

            if (s_current != null)
                s_current.Release();

            s_current = sources.Count > 0 ? new UWFallbackFont(sources) : null;
            UWFont.Fallback = s_current;

            s_osFamilies.Clear();

            foreach (UWLanguageFont.Source source in sources)
            {
                if (source.IsOs)
                    s_osFamilies.Add(source.Name);
            }

            foreach (KeyValuePair<Font, string[]> pair in s_followed)
                SetNames(pair.Key, pair.Value);

            if (sources.Count > 0)
                Debug.Log("UWFallbackFont: the language's fonts " + spec + " (classic: in this order; modern: the installed ones "
                    + (s_osFamilies.Count == 0 ? "- none named" : string.Join(", ", s_osFamilies)) + ")");
        }

        /// <summary>A dynamic font of the port's (UWInterfaceFont, the letter grid's): it gets the language's
        /// installed fonts behind its own names from now on. Its own names are kept and come back with a
        /// language without a font, and when the game ends (in the editor the fonts are assets).</summary>
        public static void Follow(Font font)
        {
            if (font == null || !font.dynamic || s_followed.ContainsKey(font))
                return;

            string[] own = font.fontNames ?? new string[0];

            s_followed[font] = own;

            if (s_osFamilies.Count > 0)
                SetNames(font, own);

            if (!s_quitHooked)
            {
                Application.quitting += RestoreNames;
                s_quitHooked = true;
            }
        }

        private static void SetNames(Font font, string[] own)
        {
            if (font == null)
                return;

            if (s_osFamilies.Count == 0)
            {
                font.fontNames = own;

                return;
            }

            List<string> names = new List<string>(own);

            foreach (string family in s_osFamilies)
            {
                if (!names.Contains(family))
                    names.Add(family);
            }

            font.fontNames = names.ToArray();
        }

        private static void RestoreNames()
        {
            foreach (KeyValuePair<Font, string[]> pair in s_followed)
            {
                if (pair.Key != null)
                    pair.Key.fontNames = pair.Value;
            }
        }

        /// <summary>The font file a language names, in Languages beside the game.</summary>
        public static string FileOf(string name)
        {
            return Path.Combine(UWLanguage.GameFolder, UWLanguage.FolderName, name);
        }

        // ------------------------------------------------- The classic fonts' fallback

        /// <summary>One entry of the list: its rasterisers per size, made when first asked.</summary>
        private sealed class Entry
        {
            public UWLanguageFont.Source Source;

            /// <summary>False once it was not found (the file missing, the family not installed).</summary>
            public bool Usable = true;

            /// <summary>The capital height per size (FaceInfo.capLine / pointSize), once known.</summary>
            public float CapRatio = -1f;

            /// <summary>The style of an installed family that loads ("Regular", or its first).</summary>
            public string Style;

            public readonly Dictionary<int, FontAsset> Sizes = new Dictionary<int, FontAsset>();
        }

        private readonly List<Entry> _entries = new List<Entry>();

        private UWFallbackFont(List<UWLanguageFont.Source> sources)
        {
            foreach (UWLanguageFont.Source source in sources)
                _entries.Add(new Entry { Source = source });
        }

        public bool TryGetGlyph(UWFont font, int code, out UWFont.Glyph glyph)
        {
            glyph = default;

            if (font == null || code <= 0x7E || code > 0xFFFF)
                return false;

            foreach (Entry entry in _entries)
            {
                if (!entry.Usable)
                    continue;

                float ratio = CapRatio(entry);

                if (!entry.Usable)
                    continue;

                if (UWFallbackGlyphs.Build(font, ratio, size => Raster(entry, (char)code, size), out glyph, code))
                    return true;
            }

            return false;
        }

        /// <summary>The entry's capital height per size, asked of its rasteriser at the original's size of
        /// font5x6p's capitals - a plain number, the same at every size.</summary>
        private float CapRatio(Entry entry)
        {
            if (entry.CapRatio > 0f)
                return entry.CapRatio;

            FontAsset asset = Asset(entry, 32);

            if (asset == null)
                return UWFallbackGlyphs.DefaultCapRatio;

            FaceInfo face = asset.faceInfo;

            entry.CapRatio = face.pointSize > 0f && face.capLine > 0f ? face.capLine / face.pointSize : UWFallbackGlyphs.DefaultCapRatio;

            return entry.CapRatio;
        }

        /// <summary>The entry's rasteriser at a size, made when first asked; null (and the entry unusable)
        /// when its file or family is not there.</summary>
        private static FontAsset Asset(Entry entry, int size)
        {
            if (entry.Sizes.TryGetValue(size, out FontAsset asset) && asset != null)
                return asset;

            asset = null;

            try
            {
                if (entry.Source.IsOs)
                {
                    if (entry.Style == null)
                        entry.Style = StyleOf(entry.Source.Name);

                    if (entry.Style != null)
                        asset = FontAsset.CreateFontAsset(entry.Source.Name, entry.Style, size, AtlasPadding, RenderMode);
                }
                else
                {
                    string path = FileOf(entry.Source.Name);

                    if (File.Exists(path))
                        asset = FontAsset.CreateFontAsset(path, 0, size, AtlasPadding, RenderMode, AtlasSize, AtlasSize);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("UWFallbackFont: " + entry.Source + " could not be loaded: " + error.Message);
                asset = null;
            }

            if (asset == null)
            {
                if (entry.Usable)
                    Debug.LogWarning("UWFallbackFont: " + entry.Source + (entry.Source.IsOs ? " is not installed" : " is not in " + FileOf(string.Empty))
                        + " - left out");

                entry.Usable = false;

                return null;
            }

            asset.name = "UWFallbackFont " + entry.Source + " " + size;
            entry.Sizes[size] = asset;

            return asset;
        }

        /// <summary>The style an installed family is loaded with: "Regular" where the system lists it, else
        /// the family's first; null when the system lists no such family.</summary>
        private static string StyleOf(string family)
        {
            string[] fonts = FontEngine.GetSystemFontNames();
            string first = null;

            if (fonts == null)
                return null;

            foreach (string font in fonts)
            {
                // "Microsoft JhengHei - Regular"
                int dash = font.LastIndexOf(" - ", StringComparison.Ordinal);

                if (dash <= 0 || !string.Equals(font.Substring(0, dash), family, StringComparison.OrdinalIgnoreCase))
                    continue;

                string style = font.Substring(dash + 3);

                if (string.Equals(style, "Regular", StringComparison.OrdinalIgnoreCase))
                    return style;

                first = first ?? style;
            }

            return first;
        }

        /// <summary>A character of the entry at a size, monochrome, rows top-down (UWRasterGlyph); not Found
        /// when the font has no such character.
        ///
        /// FontAsset.characterLookupTable is marked obsolete in Unity 6.6 ("the Advanced Text Generator no
        /// longer requires character data") but is the only public way to a glyph's rectangle in the atlas:
        /// FontEngine's own rendering is internal, TextMeshPro's font asset wants its shaders from the TMP
        /// Essential Resources (not in the project), and the legacy dynamic Font only renders anti-aliased
        /// (thresholded at 7 pixels an ideograph broke apart - measured). Should the table go, the
        /// classic fallback goes with it and this is where to look; nothing else depends on it.</summary>
    #pragma warning disable CS0618
        private static UWRasterGlyph Raster(Entry entry, char letter, int size)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                FontAsset asset = Asset(entry, size);

                if (asset == null)
                    return default;

                bool had = asset.characterLookupTable.ContainsKey(letter);

                if (!had)
                    asset.TryAddCharacters(letter.ToString(), out string _, false);

                if (asset.characterLookupTable.TryGetValue(letter, out Character character) && character != null && character.glyph != null)
                    return Read(asset, character.glyph);

                // Not added: the font lacks it - or the atlas is full. A fresh atlas tells which.
                if (attempt > 0 || asset.characterLookupTable.Count == 0)
                    break;

                entry.Sizes.Remove(size);
                Destroy(asset);
            }

            return default;
        }
    #pragma warning restore CS0618

        /// <summary>A glyph's ink out of its atlas: TextCore's rectangle (rows bottom-up) and metrics.</summary>
        private static UWRasterGlyph Read(FontAsset asset, Glyph glyph)
        {
            GlyphRect rect = glyph.glyphRect;
            GlyphMetrics metrics = glyph.metrics;
            UWRasterGlyph raster = new UWRasterGlyph
            {
                Found = true,
                BearingX = Mathf.RoundToInt(metrics.horizontalBearingX),
                BearingY = Mathf.RoundToInt(metrics.horizontalBearingY),
                Advance = Mathf.RoundToInt(metrics.horizontalAdvance)
            };

            Texture2D atlas = asset.atlasTexture;

            if (rect.width <= 0 || rect.height <= 0 || atlas == null || !atlas.isReadable)
                return raster;

            Color[] colours = atlas.GetPixels(rect.x, rect.y, rect.width, rect.height);
            byte[] pixels = new byte[rect.width * rect.height];

            for (int y = 0; y < rect.height; y++)
            {
                int source = (rect.height - 1 - y) * rect.width;

                for (int x = 0; x < rect.width; x++)
                    pixels[(y * rect.width) + x] = (byte)(colours[source + x].a >= 0.5f ? 1 : 0);
            }

            raster.Width = rect.width;
            raster.Height = rect.height;
            raster.Pixels = pixels;

            return raster;
        }

        private void Release()
        {
            foreach (Entry entry in _entries)
            {
                foreach (FontAsset asset in entry.Sizes.Values)
                    Destroy(asset);

                entry.Sizes.Clear();
            }
        }

        private static void Destroy(FontAsset asset)
        {
            if (asset == null)
                return;

            foreach (Texture2D atlas in asset.atlasTextures ?? new Texture2D[0])
            {
                if (atlas != null)
                    DestroyObject(atlas);
            }

            DestroyObject(asset);
        }

        private static void DestroyObject(Object unityObject)
        {
            if (Application.isPlaying)
                Object.Destroy(unityObject);
            else
                Object.DestroyImmediate(unityObject);
        }

        // ------------------------------------------------- For the editor check

        /// <summary>A character as the first entry that has it rasterises it at a size: its bitmap's size,
        /// bearings, advance and ink, the rows drawn - for UWFontFallbackCheck.</summary>
        public static string DescribeRaster(char letter, int size)
        {
            if (s_current == null)
                return "no language font";

            foreach (Entry entry in s_current._entries)
            {
                if (!entry.Usable)
                    continue;

                UWRasterGlyph glyph = Raster(entry, letter, size);

                if (!glyph.Found)
                    continue;

                StringBuilder text = new StringBuilder();
                int inkCount = 0;

                text.Append(entry.Source).Append(" at ").Append(size).Append(": ").Append(glyph.Width).Append('x').Append(glyph.Height)
                    .Append(", bearing ").Append(glyph.BearingX).Append('/').Append(glyph.BearingY).Append(", advance ").Append(glyph.Advance);

                for (int y = 0; y < glyph.Height && glyph.Pixels != null; y++)
                {
                    text.Append('\n');

                    for (int x = 0; x < glyph.Width; x++)
                    {
                        bool ink = glyph.Pixels[(y * glyph.Width) + x] != 0;

                        inkCount += ink ? 1 : 0;
                        text.Append(ink ? '#' : '.');
                    }
                }

                return text.Insert(0, inkCount + " ink, ").ToString();
            }

            return "in none of the language's fonts";
        }

        /// <summary>The entries of the language in force that load, in order ("os:Microsoft JhengHei"), and
        /// those that do not - for UWFontFallbackCheck and the log.</summary>
        public static string Describe()
        {
            if (s_current == null)
                return "none";

            List<string> parts = new List<string>();

            foreach (Entry entry in s_current._entries)
            {
                s_current.CapRatio(entry);
                parts.Add(entry.Source + (entry.Usable ? string.Empty : " (not found)"));
            }

            return string.Join(", ", parts);
        }
    }
}
