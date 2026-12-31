namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The 4:3 switch: the classic 320x200 screen shown at the proportion of the CRT the game was made
    /// for, every original pixel 1.2 times taller than wide, as DOSBox shows it (see
    /// UWClassicScreen.HorizontalPixelFactor).
    ///
    /// ALWAYS ON: the checkbox in its place switches the classic frame's widescreen (UWClassicWide). The
    /// lasting copy of the old switch in UWUserSettings (settings.json) stays for the file's sake only and
    /// is not read. Everything that asks for the switch still asks here, so the place where
    /// a choice would be read is kept.
    /// </summary>
    public static class UWDisplayAspect
    {
        public static bool Enabled
        {
            get { return true; }
        }
    }
}
