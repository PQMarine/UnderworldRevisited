#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>All six original fonts, loaded on demand. See UWFont.</summary>
    public class UWFonts
    {
        public enum FontType
        {
            /// <summary>font4x5p.sys - small font.</summary>
            Small,

            /// <summary>font5x6i.sys - italic, character stats.</summary>
            Italic,

            /// <summary>font5x6p.sys - normal font for messages and scrolls.</summary>
            Normal,

            /// <summary>fontbig.sys - large font of the cutscenes.</summary>
            Big,

            /// <summary>fontbutn.sys - buttons.</summary>
            Button,

            /// <summary>fontchar.sys - character creation.</summary>
            CharacterGeneration
        }

        private static readonly Dictionary<FontType, string> s_fileNames = new Dictionary<FontType, string>
        {
            { FontType.Small, "FONT4X5P.SYS" },
            { FontType.Italic, "FONT5X6I.SYS" },
            { FontType.Normal, "FONT5X6P.SYS" },
            { FontType.Big, "FONTBIG.SYS" },
            { FontType.Button, "FONTBUTN.SYS" },
            { FontType.CharacterGeneration, "FONTCHAR.SYS" }
        };

        private readonly string _dataPath;

        private readonly Dictionary<FontType, UWFont> _fonts = new Dictionary<FontType, UWFont>();

        public UWFonts(string dataPath)
        {
            _dataPath = dataPath;
        }

        /// <summary>The file name of a font (FONT5X6P.SYS, ...).</summary>
        public static string FileName(FontType type)
        {
            return s_fileNames[type];
        }

        public UWFont Get(FontType type)
        {
            if (_fonts.TryGetValue(type, out UWFont cached))
                return cached;

            UWFont font = new UWFont(Path.Combine(_dataPath, s_fileNames[type]));

            // The German letters the fonts lack, drawn in their style.
            UWFontGlyphBuilder.AddGerman(font, type);

            _fonts[type] = font;

            return font;
        }
    }
}
