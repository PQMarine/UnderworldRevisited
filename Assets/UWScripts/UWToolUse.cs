using System;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE ROCK HAMMER IN THE WORLD, FOR BOTH GAMES (twins Z4, 2026-12-16; until then UWItemTargetUse.fTryBreakRock and
/// UWToolUseUw2.fRockHammer). The rolls are UWToolRules.BreakRock's, the game's ways UWToolRows'. The oil flask needs
/// nothing of the engine and is UWToolRules.ApplyOil.
/// </summary>
public static class UWToolUse
{
    /// <summary>
    /// UseRockHammerOn's pieces of a broken boulder put down 6 eighths around its spot (the rolls and the lines are the
    /// core's since G-f3e-3b, UWUseOn.fBreakRock over UWToolRules.BreakRock).
    ///
    /// THE FIRST GAME'S PIECES ARE THE BOULDER'S COPIES (uw1 obj/USEITEMS.C, read 2026-10-12 and 2026-10-15): CreateObj,
    /// then the boulder's whole record copied over it before the smaller id is set, so they carry its quality, owner and
    /// flags, and the boulder goes only after the loop (Obj_Punt). EACH PIECE MUST FIT AS put_at TESTS IT, with the boulder
    /// still lying there: drop_around_place asks can_place against every solid object, and a piece that finds no spot in
    /// 24 tries goes to the boulder's spot unless the culling test takes it. Per user on the original 2026-10-15: often no
    /// piece at all, depending on the room (A35 of audit round 2). THE SECOND GAME (uw2 obj/USEITEMS.C) puts the boulder
    /// away first and makes new things. Until twins Z4 the first game's line came after the pieces; both originals say it
    /// first (the core says it before it hands the pieces here).
    /// </summary>
    public static void PlacePieces(UWObject pOTarget, UWEntityInfo pOEntity, System.Collections.Generic.List<UWToolRules.RockPiece> pOPieces,
        UWToolRows pORows, DataImport pOData, UWLevelLoader pOLoader)
    {
        if (pOTarget == null || pOEntity == null || pOLoader == null || pOPieces == null)
            return;

        UWTilePos lOTile = new UWTilePos(pOTarget.TileX, pOTarget.TileY);
        Vector3 lOSpot = pOEntity.transform.position;
        int liZ = pOTarget.ZPos;

        if (!pORows.PiecesCopyBoulder)
            pOLoader.RemoveObjectFromWorld(pOTarget);

        foreach (UWToolRules.RockPiece lOPiece in pOPieces)
        {
            UWObject lORock;

            if (pORows.PiecesCopyBoulder)
            {
                lORock = UWObject.Clone(pOTarget);
                lORock.Link = 0;
                UWObjectMechanics.SetObjectId(lORock, lOPiece.ObjectId, pOData?.Textures);

                if (lOPiece.Quantity > 0)
                {
                    lORock.HasQuantity = true;
                    lORock.Quantity = (ushort)lOPiece.Quantity;
                }
            }
            else
            {
                lORock = UWObjectFactory.Create(lOPiece.ObjectId, pOData, lOPiece.Quantity > 0 ? lOPiece.Quantity : UWObjectFactory.Unset);

                if (lORock == null)
                    break;

                lORock.WasSpawned = true;
            }

            pOLoader.SpawnScatteredAround(lORock, lOSpot, UWToolRules.PieceScatter, lOTile, pbFitsLikeCanPlace: true, piZ: liZ);
        }

        if (pORows.PiecesCopyBoulder)
            pOLoader.RemoveObjectFromWorld(pOTarget);
    }
}
