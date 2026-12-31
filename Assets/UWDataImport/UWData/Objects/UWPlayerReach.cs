#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S REACH, ONE SERVICE FOR BOTH GAMES:
    /// InPickRange and BlockingTerrain (uw1 and uw2 ui/INTERACT.C; the rules are UWReachRules) for the use, the take,
    /// the target mode, a target spell and the close look, answered from the session alone.
    ///
    /// WHERE THE PLAYER REACHES FROM is the motion core's place and feet (the player object's x, y and zpos, as the
    /// rules see the player).
    ///
    /// WHERE THE THING IS: its record - tile, fine place and height. A wall decal stands on the wall in the world, a
    /// door's node at its hinge, but the original reckons with the spot the thing is stored on; a creature's record is
    /// written as it walks (UWMobileObjectMotion, UWCreatureActor), so it is the measure too.
    ///
    /// WHAT DIFFERS BY GAME: the second game's swimmer reaches lower (SwimLowering); the first game has no such term.
    /// Telekinesis lifts the distance in both (the vitals'), the pole doubles distance and height window.
    ///
    /// The Unity side's UWReachMeasure reads the
    /// session's level; it keeps only the step from a scene's thing to its record.
    /// </summary>
    public sealed class UWPlayerReach
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PlayerReach).</summary>
        public UWPlayerReach(UWGameSession session)
        {
            _session = session;
        }

        public enum Result
        {
            Reached,
            OutOfRange,
            Blocked
        }

        /// <summary>Telekinesis is on the session's player.</summary>
        public bool HasTelekinesis()
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            return vitals != null && vitals.Spells.HasTelekinesis;
        }

        /// <summary>player_3duse's and mous_in_3d's test: the hand's reach (the pole's with pole), Telekinesis and
        /// the terrain between.</summary>
        public Result ForUse(UWObject obj, bool pole)
        {
            GridOf(obj, out int x, out int y, out int z);

            return ForUse(x, y, z, pole);
        }

        /// <summary>The use reach to a spot on the grid (eighths of a tile, zpos).</summary>
        public Result ForUse(int x, int y, int z, bool pole)
        {
            return Measure(x, y, z, _session.ReachRules.GetDistanceSquared(pole, HasTelekinesis()), pole, true);
        }

        /// <summary>player_3dget's test: the bare hand's reach, which the pole does not help and Telekinesis lifts,
        /// and the terrain between. OutOfRange is "That is too far away to take.", Blocked "You cannot reach
        /// that.".</summary>
        public Result ForTake(UWObject obj)
        {
            GridOf(obj, out int x, out int y, out int z);

            return ForTake(x, y, z);
        }

        /// <summary>The take reach to a spot on the grid.</summary>
        public Result ForTake(int x, int y, int z)
        {
            return Measure(x, y, z, _session.ReachRules.GetPickupDistanceSquared(HasTelekinesis()), false, true);
        }

        /// <summary>player_3dget's game_sprint(inrange + ...) for a measured take: -1 when reached, else the game's
        /// "That is too far away to take." out of range and "You cannot reach that." past the terrain.</summary>
        public static int TakeRefusalString(Result reach, UWObjectFacts game)
        {
            switch (reach)
            {
                case Result.Reached:
                    return -1;

                case Result.Blocked:
                    return game.CannotReachToTakeString;

                default:
                    return game.TooFarToTakeString;
            }
        }

        /// <summary>player_3dlook's close look: within 0x48 (UWReachRules.LookDetailDistanceSquared), the range
        /// alone, no terrain.</summary>
        public bool IsWithinLookDetail(int x, int y, int z)
        {
            return Measure(x, y, z, _session.Rules.Inventory.Reach.LookDetailDistanceSquared, false, false) == Result.Reached;
        }

        /// <summary>
        /// The measurement from the session's player to a spot on the grid: InPickRange with the game's swimmer, then
        /// with terrain set BlockingTerrain over the session's level. Out of range without a motion core or
        /// a level's player.
        /// </summary>
        public Result Measure(int targetX, int targetY, int targetZ,
            int distanceSquared, bool usingPole, bool terrain)
        {
            if (!TryGetPlayerGrid(out int x, out int y, out int z))
                return Result.OutOfRange;

            return Measure(_session.World.CurrentLevel, _session.Data != null ? _session.Data.Terrain : null,
                x, y, z, targetX, targetY, targetZ, distanceSquared, usingPole, SwimLowering(), terrain);
        }

        /// <summary>Positions in eighths of a tile, heights in zpos steps. swimLowering: what the swimmer's height
        /// window goes down by (0 in the first game).</summary>
        public Result Measure(UWLevel? level, UWTerrain? terrain, int playerX, int playerY, int playerZ,
            int targetX, int targetY, int targetZ, int distanceSquared, bool usingPole, int swimLowering, bool checkTerrain)
        {
            // The swimmer's lowering moves the height window only (dz -= swim_count >> 3), not the line the terrain is
            // walked on.
            if (!_session.ReachRules.CanReach(playerX, playerY, playerZ - swimLowering, targetX, targetY, targetZ,
                distanceSquared, usingPole))
                return Result.OutOfRange;

            if (!checkTerrain)
                return Result.Reached;

            return IsBlockedByTerrain(level, terrain, playerX, playerY, playerZ, targetX, targetY, targetZ,
                distanceSquared, usingPole) ? Result.Blocked : Result.Reached;
        }

        /// <summary>The player on the grid: the motion core's place in eighths of a tile and its feet in zpos steps
        /// (UWSessionAvatar.FeetSpotOf). False without a motion core.</summary>
        public bool TryGetPlayerGrid(out int x, out int y, out int z)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion == null)
            {
                x = 0;
                y = 0;
                z = 0;

                return false;
            }

            UWSpot feet = UWSessionAvatar.FeetSpotOf(motion);

            x = feet.EighthsX;
            y = feet.EighthsY;
            z = feet.ZPos;

            return true;
        }

        /// <summary>A thing by its record: tile, fine place and height.</summary>
        public static void GridOf(UWObject obj, out int x, out int y, out int z)
        {
            x = UWReachRules.ToEighths(obj.TileX, obj.XPos);
            y = UWReachRules.ToEighths(obj.TileY, obj.YPos);
            z = obj.ZPos;
        }

        /// <summary>What the swimmer's reach goes down by in the session's game: the second game's swim counter's
        /// eighth once it passes 0x50 (InPickRange, uw2 ui/INTERACT.C:154-155), nothing in the first.</summary>
        public int SwimLowering()
        {
            return SwimLoweringOf(_session.Game.Facts.Player, _session.Terrain.SwimCounter);
        }

        /// <summary>The game's swimming term of InPickRange for a swim counter.</summary>
        public static int SwimLoweringOf(UWPlayerFacts player, int swimCount)
        {
            return player.SwimLowersReach ? UWReachRules.SwimLowering(swimCount) : 0;
        }

        /// <summary>BlockingTerrain over a level (UWReachRules.IsBlockedByTerrain): a tile's floor height, its terrain
        /// class and the highest bridge's z are read here. False without a level.</summary>
        public bool IsBlockedByTerrain(UWLevel? level, UWTerrain? terrain, int playerX, int playerY, int playerZ,
            int targetX, int targetY, int targetZ, int distanceSquared, bool usingPole)
        {
            if (level == null)
                return false;

            return _session.ReachRules.IsBlockedByTerrain(playerX >> 3, playerY >> 3, playerZ,
                targetX >> 3, targetY >> 3, targetZ, distanceSquared, usingPole,
                (x, y) =>
                {
                    UWTile? tile = level.GetTile(x, y);

                    return tile != null ? (tile.FloorHeight >> 4) & 0xF : 0;
                },
                (x, y) => TerrainClassAt(terrain, level.GetTile(x, y)),
                (x, y) =>
                {
                    UWTile? tile = level.GetTile(x, y);
                    int bridge = -1;

                    if (tile != null)
                    {
                        foreach (UWObject tileObject in tile.ObjectsInTile)
                        {
                            if (tileObject != null && tileObject.ID == UWObjectIds.Bridge && tileObject.ZPos > bridge)
                                bridge = tileObject.ZPos;
                        }
                    }

                    return bridge;
                });
        }

        /// <summary>A tile's terrain class for the reach: 0 normal, 1 water, 2 lava (3 ice in the second game) - the
        /// second game's floor texture class in TERRAIN.DAT (TERRAIN(t), uw2 ui/INTERACT.C:46), the first game's floor
        /// terrain's high nibble.</summary>
        public static int TerrainClassAt(UWTerrain? terrain, UWTile? tile)
        {
            if (tile == null || terrain == null)
                return 0;

            if (terrain.Uw2 != null)
                return terrain.Uw2.Class(tile.TextureFloor);

            return ((int)terrain.GetFloorTerrain(tile.TextureFloor) & 0xFF) >> 4;
        }
    }
}
