using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The Unity side of UWSpillRules.Spill (the rule is the core's since cleanup plan 2 phase G step G-b3, 2026-12-17): the
/// point from world units, and an invisible thing's picture hidden.
/// </summary>
public static class UWSpill
{
    /// <summary>UWSpillRules.Spill around a world point (its eighths and its height); 0 before the level is built.</summary>
    public static int Apply(UWLevelLoader pOLoader, UWObject pOContainer, List<UWObject> pOSpilled,
        Vector3 pOCentre, UWTilePos pOFallbackTile, bool pbAvoidWorldContainers)
    {
        UWWorldPlacement lOPlacement = pOLoader != null ? pOLoader.LevelPlacement : null;

        return UWSpillRules.Spill(lOPlacement, pOContainer, pOSpilled, UWTileQueries.WorldToEighths(pOCentre.x),
            UWTileQueries.WorldToEighths(pOCentre.z), pOCentre.y, pOFallbackTile, pbAvoidWorldContainers, Unseen(pOLoader));
    }

    /// <summary>What hides the picture of an invisible thing the spill put down (do_obj skips ID_INVIS).</summary>
    public static System.Action<UWObject> Unseen(UWLevelLoader pOLoader)
    {
        return pOItem =>
        {
            if (pOLoader != null && pOLoader.TryGetEntity(pOItem, out UWEntityInfo lOEntity) && lOEntity != null)
                lOEntity.gameObject.SetActive(false);
        };
    }
}
