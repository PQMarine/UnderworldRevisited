#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// TEXT THAT GOES INTO RICH TEXT: a front end that reads tags in
    /// angle brackets (Unity's Text with rich text on) must not read them in what the player typed
    /// or the game says - a typed answer "&lt;b&gt;" or a name with "&lt;" would break the markup around
    /// it, and with it the layout.
    /// The brackets become their single-guillemet lookalikes, as UWTextLabel does for the modern
    /// font (the names of save games could contain some). The one rule for both.
    /// </summary>
    public static class UWRichText
    {
        /// <summary>The text with no character a rich-text parser reads as markup.</summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text) || (text.IndexOf('<') < 0 && text.IndexOf('>') < 0))
                return text ?? string.Empty;

            return text.Replace('<', '\u2039').Replace('>', '\u203A');
        }
    }
}
