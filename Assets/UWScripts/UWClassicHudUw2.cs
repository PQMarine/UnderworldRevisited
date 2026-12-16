/// <summary>
/// THE SECOND GAME'S CLASSIC HUD IN PARTS (cleanup plan 2 phase F step F-e; UW1's UWClassicHud): one class per section of
/// the original's screen, each made here on first use and handed the screen (UWGameScreenUw2), whose data, frame and
/// picture helpers it reads as UW1's parts read UWGameUI. THE ORDER IS LOAD-BEARING and stays the screen's: it builds the
/// parts in the order of the drawing (fBuildCanvas) and updates them in the order of its late frame (fRunLateLoop).
/// </summary>
internal sealed class UWClassicHudUw2
{
    internal UWClassicHudUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private UWHudMessageLogUw2 mOMessageLog;

    /// <summary>The scroll (F-e1).</summary>
    internal UWHudMessageLogUw2 MessageLog => mOMessageLog ?? (mOMessageLog = new UWHudMessageLogUw2(mOScreen));

    private UWHudCompassUw2 mOCompass;

    /// <summary>The compass (F-e2).</summary>
    internal UWHudCompassUw2 Compass => mOCompass ?? (mOCompass = new UWHudCompassUw2(mOScreen));

    private UWHudCommandsUw2 mOCommands;

    /// <summary>The command bar (F-e3).</summary>
    internal UWHudCommandsUw2 Commands => mOCommands ?? (mOCommands = new UWHudCommandsUw2(mOScreen));

    private UWHudFlasksUw2 mOFlasks;

    /// <summary>The flasks (F-e4).</summary>
    internal UWHudFlasksUw2 Flasks => mOFlasks ?? (mOFlasks = new UWHudFlasksUw2(mOScreen));

    private UWHudInventoryUw2 mOInventory;

    /// <summary>The inventory page (F-e5).</summary>
    internal UWHudInventoryUw2 Inventory => mOInventory ?? (mOInventory = new UWHudInventoryUw2(mOScreen));

    private UWHudStatisticsUw2 mOStatistics;

    /// <summary>The statistics page (F-e5b).</summary>
    internal UWHudStatisticsUw2 Statistics => mOStatistics ?? (mOStatistics = new UWHudStatisticsUw2(mOScreen));

    private UWHudRunesUw2 mORunes;

    /// <summary>The runes, the shelf and the active spells (F-e6).</summary>
    internal UWHudRunesUw2 Runes => mORunes ?? (mORunes = new UWHudRunesUw2(mOScreen));

    private UWHudOptionsUw2 mOOptions;

    /// <summary>The options panel's drawing (F-e7).</summary>
    internal UWHudOptionsUw2 Options => mOOptions ?? (mOOptions = new UWHudOptionsUw2(mOScreen));
}
