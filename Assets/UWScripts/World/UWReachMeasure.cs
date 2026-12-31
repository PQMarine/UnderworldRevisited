using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PLAYER'S REACH TO A THING OF THE SCENE: the step from a scene's thing
    /// to its spot on the grid, in front of the one reach service (the core's UWPlayerReach: the motion core's place, the
    /// game's swimmer, Telekinesis, the terrain between). A thing with a record is measured by its record; only something
    /// without one (there should be none in a use) by its node's position. The callers do not bring the
    /// player's place: the reach service has it.
    /// </summary>
    public static class UWReachMeasure
    {
        /// <summary>The use reach (player_3duse, mous_in_3d): the hand's, the pole's with pole.</summary>
        public static UWPlayerReach.Result ForUse(UWGameSession session, UWEntityInfo target, bool pole)
        {
            if (!Grid(target, out int x, out int y, out int z))
                return UWPlayerReach.Result.OutOfRange;

            return session.PlayerReach.ForUse(x, y, z, pole);
        }

        /// <summary>The take reach (player_3dget).</summary>
        public static UWPlayerReach.Result ForTake(UWGameSession session, UWEntityInfo target)
        {
            if (!Grid(target, out int x, out int y, out int z))
                return UWPlayerReach.Result.OutOfRange;

            return session.PlayerReach.ForTake(x, y, z);
        }

        /// <summary>
        /// Why a thing cannot be taken, or -1: player_3dget's game_sprint(inrange + ...) in the game's block 1 - out of
        /// range "That is too far away to take.", in range but the terrain between blocks "You cannot reach that." (as in
        /// the original: the apple across the water channel on level 1).
        /// </summary>
        public static int TakeRefusal(UWGameSession session, UWEntityInfo target)
        {
            return UWPlayerReach.TakeRefusalString(ForTake(session, target), session.Game.Facts.Objects);
        }

        /// <summary>Whether a thing lies within the close look's detail range (player_3dlook, 0x48, no terrain).</summary>
        public static bool IsWithinLookDetail(UWGameSession session, UWEntityInfo target)
        {
            return Grid(target, out int x, out int y, out int z)
                && session.PlayerReach.IsWithinLookDetail(x, y, z);
        }

        private static bool Grid(UWEntityInfo target, out int x, out int y, out int z)
        {
            x = 0;
            y = 0;
            z = 0;

            if (target == null)
                return false;

            if (target.ObjectData != null)
            {
                UWPlayerReach.GridOf(target.ObjectData, out x, out y, out z);

                return true;
            }

            Vector3 at = target.transform.position;

            x = UWTileQueries.WorldToEighths(at.x);
            y = UWTileQueries.WorldToEighths(at.z);
            z = UWUnits.WorldToZPos(at.y);

            return true;
        }
    }
}
