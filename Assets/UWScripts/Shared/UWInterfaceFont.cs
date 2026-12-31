using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE INTERFACE FONT of the port's own windows - the menu bar and its dialogs, the help window,
    /// the effects screen, the message log - and the fallback where Lexend Exa is missing. (UWFonts is the original's pixel fonts.)
    ///
    /// It is Liberation Sans (SIL OFL, ThirdParty/Liberation), shipped with the game. Unity's built-in
    /// LegacyRuntime.ttf is "Arial": on Windows Arial itself, but Linux has no Arial and takes a substitute
    /// (DejaVu Sans in the WSL Ubuntu), noticeably wider, so text ran over the buttons. Liberation Sans has
    /// Arial's metrics by design, so every layout made against Arial stays as it is, on every system.
    ///
    /// A language that names installed fonts of its own (grammar.rule.font) gets them
    /// behind both fonts as Unity's fallback for the characters they lack (UWFallbackFont.Follow).
    /// </summary>
    public static class UWInterfaceFont
    {
        private const string InterfaceResource = "Fonts/LiberationSans-Regular";

        /// <summary>The modern scheme's font (Lexend Exa, SIL OFL) under Resources.</summary>
        private const string ModernResource = "Fonts/LexendExa";

        private static Font s_interface;

        private static Font s_modern;

        public static Font Font
        {
            get
            {
                if (s_interface == null)
                {
                    s_interface = Resources.Load<Font>(InterfaceResource);

                    if (s_interface == null)
                        s_interface = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                    // The language's installed fonts behind it.
                    UWFallbackFont.Follow(s_interface);
                }

                return s_interface;
            }
        }

        /// <summary>
        /// THE MODERN FONT, loaded in one place: the modern parts, the layout editor, the pad hint strip and
        /// UWTextLabel's font toggle all take it from here. Null when the file is missing: every caller keeps
        /// its own fallback (UWTextLabel takes the interface font, the modern parts their own).
        /// </summary>
        public static Font Modern
        {
            get
            {
                if (s_modern == null)
                {
                    s_modern = Resources.Load<Font>(ModernResource);

                    // The language's installed fonts behind Lexend Exa.
                    UWFallbackFont.Follow(s_modern);
                }

                return s_modern;
            }
        }

        /// <summary>
        /// THE FONT A MODERN TEXT STARTS WITH: the modern font, the interface font where its file is
        /// missing. The modern parts, the pad hint strip, the game menu's styles and UWTextLabel all ask
        /// here, and the texts of the parts get it through UWUiKit.
        /// </summary>
        public static Font ModernOrInterface => Modern != null ? Modern : Font;
    }
}
