using UWDataImport.UWData;

/// <summary>
/// A THING IN THE WORLD BY ITS RECORD (cleanup plan 2 step F-g, D82 (b), 2026-12-14): the modern windows hold the
/// thing's UWObject and hand it to IUWModernWorld; the hosts of both games find its picture here, through the level
/// view's registry (UWLevelLoader.TryGetEntity, kept per slot and by the object itself, phase D2 W13e). A thing that
/// left the world has no picture there any more (UWWorldView drops it with the object), so the lookup fails - what
/// Unity's null of the destroyed picture told the windows until then.
/// </summary>
public static class UWWorldThings
{
    /// <summary>The picture of the thing while it lies in the world, else null.</summary>
    public static UWEntityInfo PictureOf(UWObject pOThing)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        return pOThing != null && lOLoader != null && lOLoader.TryGetEntity(pOThing, out UWEntityInfo lOEntity) && lOEntity != null
            ? lOEntity
            : null;
    }

    /// <summary>Whether the thing still lies in the world.</summary>
    public static bool IsInWorld(UWObject pOThing)
    {
        return PictureOf(pOThing) != null;
    }
}
