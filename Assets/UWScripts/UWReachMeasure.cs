using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE PLAYER'S REACH TO A THING OF THE SCENE (cleanup plan 2 phase E2, E7f, 2026-12-11): the step from a scene's thing
/// to its spot on the grid, in front of the one reach service (the core's UWPlayerReach: the motion core's place, the
/// game's swimmer, Telekinesis, the terrain between). A thing with a record is measured by its record; only something
/// without one (there should be none in a use) by its node's position.
///
/// Until E7f this class was the measurement itself (2026-11-26, duplication audit G10) and its callers brought the
/// player's place: the first game's Interaction.fReach from the body's transform, the second game's use, take and target
/// mode from the feet under the camera.
/// </summary>
public static class UWReachMeasure
{
    /// <summary>The use reach (player_3duse, mous_in_3d): the hand's, the pole's with pbPole.</summary>
    public static UWPlayerReach.Result ForUse(UWEntityInfo pOTarget, bool pbPole)
    {
        if (!fGrid(pOTarget, out int liX, out int liY, out int liZ))
            return UWPlayerReach.Result.OutOfRange;

        return UWPlayerReach.ForUse(UWGameSession.Current, liX, liY, liZ, pbPole);
    }

    /// <summary>The take reach (player_3dget).</summary>
    public static UWPlayerReach.Result ForTake(UWEntityInfo pOTarget)
    {
        if (!fGrid(pOTarget, out int liX, out int liY, out int liZ))
            return UWPlayerReach.Result.OutOfRange;

        return UWPlayerReach.ForTake(UWGameSession.Current, liX, liY, liZ);
    }

    /// <summary>
    /// Why a thing cannot be taken, or -1: player_3dget's game_sprint(inrange + ...) in the game's block 1 - out of
    /// range "That is too far away to take.", in range but the terrain between blocks "You cannot reach that." (per user
    /// on the original 2026-10-17, the apple across the water channel on level 1).
    /// </summary>
    public static int TakeRefusal(UWEntityInfo pOTarget)
    {
        return UWPlayerReach.TakeRefusalString(ForTake(pOTarget), UWGameSession.Current != null ? UWGameSession.Current.Game.Objects : null);
    }

    /// <summary>Whether a thing lies within the close look's detail range (player_3dlook, 0x48, no terrain).</summary>
    public static bool IsWithinLookDetail(UWEntityInfo pOTarget)
    {
        return fGrid(pOTarget, out int liX, out int liY, out int liZ)
            && UWPlayerReach.IsWithinLookDetail(UWGameSession.Current, liX, liY, liZ);
    }

    private static bool fGrid(UWEntityInfo pOTarget, out int piX, out int piY, out int piZ)
    {
        piX = 0;
        piY = 0;
        piZ = 0;

        if (pOTarget == null)
            return false;

        if (pOTarget.ObjectData != null)
        {
            UWPlayerReach.GridOf(pOTarget.ObjectData, out piX, out piY, out piZ);

            return true;
        }

        Vector3 lOAt = pOTarget.transform.position;

        piX = UWTileQueries.WorldToEighths(lOAt.x);
        piY = UWTileQueries.WorldToEighths(lOAt.z);
        piZ = UWUnits.WorldToZPos(lOAt.y);

        return true;
    }
}
