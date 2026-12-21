using UWDataImport.UWData;

/// <summary>
/// USING A CARRIED THING - the one entry behind the classic panel's use click (UWClassicPanelClick), the modern bags' E
/// and their menu's Use (UWModernBags) and the action bar's slots (UWModernActionBar) (cleanup step 2.4, 2026-10-12).
///
/// THE USE IS THE SESSION'S since cleanup plan 2 G-f3e-3a (2026-12-20, D167 (a)): UseObj with how 1 (UWSessionUse.
/// UseCarried through the first game's seat, UWUseSceneUw1) - the dispatch over the thing's class, the bodies, the tail.
/// Until then this chain carried its own order: the map, the read, UWItemUse's row table, then UWItemTargetRules for the
/// use-on mode. What precedes it stays with each caller, as it differs by screen: the classic trade and the weapon hand's
/// fight mode, the modern bags' own bag windows, rune panel and things to wear.
///
/// WHAT IS LEFT WHEN THE THING HAS NO USE differs by context: the bags' menu says "You cannot use that." (general message
/// 153); everywhere else nothing happens, as in the original.
/// </summary>
public static class UWCarriedItemUse
{
    /// <summary>Where the use comes from.</summary>
    public enum Context
    {
        /// <summary>The classic panel's use click (backpack, open container, paperdoll).</summary>
        ClassicPanel,

        /// <summary>E over a slot of the modern bags or the character panel.</summary>
        ModernBags,

        /// <summary>The Use entry of the bags' context menu.</summary>
        ModernMenu,

        /// <summary>A slot of the modern action bar.</summary>
        ActionBar
    }

    /// <summary>
    /// Uses pOItem from peContext through the item drag pODrag, the host of the first game's bodies. True when something
    /// happened.
    /// </summary>
    public static bool Use(UWItemDrag pODrag, UWObject pOItem, Context peContext)
    {
        if (pODrag == null || pOItem == null)
            return false;

        bool lbModern = peContext != Context.ClassicPanel;

        // THE ACTION BAR'S TOOLS act on the crosshair's target at once (per user, 2026-10-03):
        // there is no pointer to choose a target with.
        if (peContext == Context.ActionBar
            && UWItemTargetRules.Classify(pOItem, pODrag.GameData) == UWItemTargetRules.TargetKind.World)
        {
            UWPlayerUseOn.Current.Begin(pOItem, UWPlayerUseOn.FromEnum.Crosshair);
            return true;
        }

        // The action bar's tool for a carried thing opens the bags and frees the pointer for its click, as the second
        // game's bar (UWModernSessionUw2.Use). No thing reaches this today: the one tool of this game with a carried
        // target is the oil flask, which the bar takes in neither game (UWModernActionBar.CanBind, per user 2026-10-03).
        UWUseOutcome leOutcome = UWUseSceneUw1.UseCarried(pOItem, peContext == Context.ActionBar
            ? UWPlayerUseOn.FromEnum.World : UWPlayerUseOn.FromEnum.Carried, lbModern);

        if (leOutcome == UWUseOutcome.Plain && peContext == Context.ModernMenu && UWScene.Interaction != null)
            UWScene.Interaction.AddGeneralMessage(UWClickRules.CannotUseThatMessage);

        return leOutcome == UWUseOutcome.Used;
    }
}
