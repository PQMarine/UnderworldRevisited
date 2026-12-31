using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Text in an original font (see UWFont), so that subtitles and screen texts look like in the
    /// original, instead of being imitated with a Unity font.
    ///
    /// The fonts are 1-bit bitmaps: a pixel is set or not. The colour therefore comes
    /// from outside - in the original from the palette, with the cutscene scripts supplying the
    /// colour index per text line themselves.
    ///
    /// Only the layout forwards are left here: the lines are drawn engine-free (UWTextRaster) and uploaded by
    /// UWTextTextures, which the labels ask (UWTextLabel.SetText).
    /// </summary>
    public static class UWFontRenderer
    {
        /// <summary>See UWTextLayout.CharacterSpacing.</summary>
        public const int CharacterSpacing = UWTextLayout.CharacterSpacing;

        /// <summary>See UWTextLayout.LineSpacing.</summary>
        public const int LineSpacing = UWTextLayout.LineSpacing;

        /// <summary>See UWTextLayout.CleanText.</summary>
        public static string CleanText(string text)
        {
            return UWTextLayout.CleanText(text);
        }

        /// <summary>See UWTextLayout.WrapText.</summary>
        public static List<string> WrapText(UWFont font, string text, int maxWidth)
        {
            return UWTextLayout.WrapText(font, text, maxWidth);
        }
    }
}
