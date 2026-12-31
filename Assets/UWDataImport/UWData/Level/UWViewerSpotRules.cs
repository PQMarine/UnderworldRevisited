#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SPOT AHEAD OF THE PLAYER: go_fish (uw1 event/WORLDEV.C) and plant_seed
    /// (uw1 game/SKILLS.C) both take the player's eighth (PN.x &gt;&gt; 5, PN.y &gt;&gt; 5), move it 0x0B eighths along the
    /// facing (move_along(PlayerFacing &gt;&gt; 8, 0xB)) and ask the tile under it. The place and the facing are the motion
    /// core's (UWSessionPlayer.TrySpotAhead).
    /// </summary>
    public static class UWViewerSpotRules
    {
        /// <summary>move_along's distance for the fishing pole and the silver seed, in eighths.</summary>
        public const int AheadEighths = 0x0B;

        /// <summary>The eighth cell 0x0B eighths along a heading (256ths of the circle) from another.</summary>
        public static UWTilePos Ahead(UWTilePos fromEighth, int heading)
        {
            return UWAreaSpellRules.MoveAlong(fromEighth, heading & 0xFF, AheadEighths);
        }
    }
}
