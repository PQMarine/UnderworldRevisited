using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// do_filanium's engine side (UWDjinnRulesUw2.OilInMud): both water landings call it, as the original's mob_to_static
/// and obj_deal do - UWMotionHost.Splash for a thrown object at rest in water, UWWorldEdit.PutInWater for an object
/// put down on a water tile (UWLevelLoader.fPutInWater, after its splash). Only the second game has the record it needs;
/// the message goes to its scroll.
/// </summary>
public static class UWDjinnUw2
{
    public static void OilInWater(UWLevelLoader pOLoader, UWObject pOObject, int piTileX, int piTileY)
    {
        DataImport lOData = pOLoader != null ? pOLoader.UWDataImporter : null;
        UWPlayerFile lOFile = lOData != null && lOData.Session != null ? lOData.Session.PlayerState.Record.FileUw2 : null;
        UWLevel lOLevel = lOFile != null ? pOLoader.WorldEdit.Level : null;

        UWDjinnRulesUw2.OilInWater(pOObject, lOLevel, piTileX, piTileY, lOFile, ScrollOf(UWWorld.Of(pOLoader)));
    }

    /// <summary>Where the djinn's lines go: the sleep's scroll while it shows, else the world's.</summary>
    public static IUWPresentation ScrollOf(UWWorld pOWorld)
    {
        return UWSleepUw2.Current != null && pOWorld != null ? UWSleepUw2.Current.ScrollPresentation(pOWorld)
            : pOWorld != null ? pOWorld.Presentation : null;
    }

    /// <summary>
    /// remove_object's bottle branch (UWDjinnRulesUw2.BottleBroken) for a thing destroyed on square piTileX/piTileY of the
    /// current level - the thrown thing's impact (UWMissiles.BecomeDebrisInFlight) and the blast (UWTileBlast). Before
    /// step 5 the daemon rends the player; from 5 the view flashes, and at the Sigil of Binding the daemon is absorbed.
    /// Absorbed: the bottle is gone; Rends and Wasted: the caller makes plain debris (no fire branch, no smoke);
    /// NotTheBottle: anything else, as before.
    /// </summary>
    public static UWDjinnRulesUw2.BottleOutcome BottleBroken(UWLevelLoader pOLoader, int piItemId, int piTileX, int piTileY)
    {
        if (piItemId != UWDjinnRulesUw2.BottleId || pOLoader == null)
            return UWDjinnRulesUw2.BottleOutcome.NotTheBottle;

        DataImport lOData = pOLoader.UWDataImporter;
        UWPlayerFile lOFile = lOData != null && lOData.Session != null ? lOData.Session.PlayerState.Record.FileUw2 : null;
        // The branch and its lines and damage are the core's (UWDjinnRulesUw2.Break, G-b1).
        return UWDjinnRulesUw2.Break(piItemId, lOFile, pOLoader.CurrentLevelIndex + 1, piTileX, piTileY, UWGameSession.Current.World.LevelWorld,
            ScrollOf(UWWorld.Of(pOLoader)));
    }
}
