using UWDataImport.UWData;

/// <summary>
/// THE QUICK SAVE AND LOAD (decided 2026-12-15 per user, D85 to D88 (a); an exception to "classic stays faithful", both
/// schemes and both games): two keys without a key of their own (UWAct.QuickSave, QuickLoad, a key and a pad button the
/// player gives them in the Controls window), routed by UWHotkeys group 16 on the scheme's site, which runs in both games.
///
/// THE SLOT is SAVE5 beside the original's four (UWSavegameSlots.QuickSlot), in no save list. Nothing is copied here:
/// the save and the load are the game menu's own, through the game's IUWModernWorld (the first game UWSaveFlow and
/// UWSavegameWriter, the second UWSessionControllerUw2 and UWWorldViewUw2):
///   - the quick save refuses as the options' save does (RefusesToSave: partway through an action and the Void on the
///     first game, another input mode on the second; the game says why), writes the slot under the name "Quick save"
///     in the language of the moment, and reports as the save does ("Save Game Succeeded." / "Save Game Failed.");
///   - the quick load never asks and never refuses: an empty slot says "No save game there.", a full one loads at once;
///   - in the main menu (its buttons or its save list) the quick load loads as its save list does; an empty slot does
///     nothing there.
/// </summary>
public static class UWQuickSlot
{
    /// <summary>The name written when the language's own has letters a save name cannot hold
    /// (UWSavegameStore.EncodeDescription: ASCII and the Latin-1 letters).</summary>
    private const string FallbackName = "Quick save";

    /// <summary>The quick save; false when no game runs (the press is not taken).</summary>
    public static bool Save()
    {
        IUWModernWorld lOWorld = UWModernUi.Session != null ? UWModernUi.Session.World : null;

        if (lOWorld == null)
            return false;

        if (lOWorld.RefusesToSave())
            return true;

        lOWorld.ReportSave(lOWorld.WriteSave(UWSavegameSlots.QuickSlot, Name));

        return true;
    }

    /// <summary>The quick load in the game; false when no game runs.</summary>
    public static bool Load()
    {
        IUWModernWorld lOWorld = UWModernUi.Session != null ? UWModernUi.Session.World : null;

        if (lOWorld == null)
            return false;

        if (!lOWorld.HasSave(UWSavegameSlots.QuickSlot))
        {
            lOWorld.ReportNoSave();

            return true;
        }

        lOWorld.LoadSave(UWSavegameSlots.QuickSlot);

        return true;
    }

    /// <summary>The quick load from the main menu's buttons or save list, as its save list loads (UWMainMenu,
    /// UWMainMenuUw2): time runs again, the menu lets go, the scene starts from the slot. False when the menu shows
    /// something else, the menu bar has the input, or the slot is empty.</summary>
    public static bool LoadFromMainMenu()
    {
        UWMainMenu lOMenu = UWScene.MainMenu;

        if (lOMenu == null || !UWMainMenu.AcceptsMenuBar || UWMainMenu.IsScreenOnly || UWSetupMenu.IsCapturingInput)
            return false;

        string lsRoot = UWSaveFlow.SavegameRoot;

        if (!UWSavegameSlots.Exists(lsRoot, UWSavegameSlots.QuickSlot))
            return false;

        UWGameClock.ReleaseAll();
        lOMenu.CloseForSession();

        if (!UWGameStart.LoadSave(UWSavegameSlots.GetSlotPath(lsRoot, UWSavegameSlots.QuickSlot)))
        {
            UWGameClock.Hold(UWGameClock.MainMenuHold);
            lOMenu.Show();
        }

        return true;
    }

    /// <summary>The quick save's name: the language's, or the English where a save name cannot hold its letters.</summary>
    public static string Name
    {
        get
        {
            string lsName = UWText.T("msg.save.quick_name");

            return !string.IsNullOrEmpty(lsName) && UWSavegameStore.EncodeDescription(lsName).Length == lsName.Length ? lsName : FallbackName;
        }
    }
}
