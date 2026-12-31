#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FISHING POLE (go_fish, UnderworldExhumed event/WORLDEV.C), both games: the spot 0x0B eighths
    /// ahead (UWViewerSpotRules) must lie on a tile that is not solid, whose floor is water and not above the player's
    /// feet; then a bite (the game's IUWTrapVariant.Bites; the first game one in five), the fish (0xB6, quality 0x3F) if it
    /// can be carried. The whole cast is the core's; the hosts give the fish and say
    /// the line.
    /// </summary>
    public sealed class UWFishingRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.FishingRules).</summary>
        public UWFishingRules(UWGameSession session)
        {
            _session = session;
        }

        public const int FishObjectId = 0xB6;

        /// <summary>What UseMagic writes onto the caught fish after place_new: 0x3F (USEITEMS.C).</summary>
        public const int CaughtFishQuality = UWObjectIds.MaxQuality;

        /// <summary>The cast's four ends, in go_fish's order.</summary>
        public enum CastOutcome
        {
            NotThere,
            NoLuck,
            GetsAway,
            Caught
        }

        /// <summary>
        /// go_fish's place: the tile under the eighth cell is not solid, its floor is water (TERRAIN.DAT) and low enough for
        /// the feet's zpos (WaterLowEnough with zpos &gt;&gt; 3 against the tile's height).
        /// </summary>
        public bool WaterAt(UWLevel level, UWTilePos eighth, int feetZPos)
        {
            UWTile? tile = eighth.X >= 0 && eighth.Y >= 0 ? level.GetTile(eighth.X >> 3, eighth.Y >> 3) : null;

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (_session.Data == null || !_session.Data.Terrain.IsWaterFloor(tile.TextureFloor))
                return false;

            return WaterLowEnough(feetZPos >> 3, tile.FloorHeight >> 4);
        }

        /// <summary>go_fish's place for the session's player: the water 0x0B eighths ahead of him.</summary>
        public bool CanFishAhead(UWLevel level)
        {
            return level != null && _session.PlayerState.TrySpotAhead(out UWTilePos at, out int feetZPos)
                && WaterAt(level, at, feetZPos);
        }

        /// <summary>
        /// go_fish: the place, the bite (by the Track skill where the game asks it), the fish if it can be carried; fish is
        /// the caught fish, not yet given (the hosts give it: the first game to the pointer, else the pack, else the feet;
        /// the second onto the empty pointer).
        /// </summary>
        public CastOutcome Cast(UWLevel level, UWInventoryModel? inventory, int trackSkill, out UWObject? fish)
        {
            fish = null;

            if (!CanFishAhead(level))
                return CastOutcome.NotThere;

            if (!_session.Game.Traps.Bites(_session, trackSkill))
                return CastOutcome.NoLuck;

            UWObject? caught = CreateFish();

            if (caught == null || inventory == null || !inventory.CanCarry(caught))
                return CastOutcome.GetsAway;

            fish = caught;

            return CastOutcome.Caught;
        }

        /// <summary>The caught fish, 0xB6 of quality 0x3F (both games): CreateObj's fresh object with its picture, and the
        /// catch's own quality (UseMagic sets 0x3F on the fish place_new made, USEITEMS.C).</summary>
        public UWObject? CreateFish()
        {
            if (_session.Data == null)
                return null;

            UWObject? fish = _session.Data.ObjectFactory.CreatePictured(FishObjectId, UWObjectFactory.Unset, CaughtFishQuality);

            if (fish != null)
                fish.WasSpawned = true;

            return fish;
        }

        /// <summary>The first game's line for the cast (block 1 in our export numbering, the original's 0x63 to 0x66).</summary>
        public static int GeneralLineUw1(CastOutcome outcome)
        {
            switch (outcome)
            {
                case CastOutcome.Caught: return 100;
                case CastOutcome.NoLuck: return 101;
                case CastOutcome.NotThere: return 102;
                default: return 103;
            }
        }

        /// <summary>The second game's line for the cast (block 1, UWToolRulesUw2).</summary>
        public static int LineUw2(CastOutcome outcome)
        {
            switch (outcome)
            {
                case CastOutcome.Caught: return UWToolRulesUw2.FishCaughtString;
                case CastOutcome.NoLuck: return UWToolRulesUw2.FishNoLuckString;
                case CastOutcome.NotThere: return UWToolRulesUw2.FishNotThereString;
                default: return UWToolRulesUw2.FishGetsAwayString;
            }
        }

        /// <summary>
        /// Whether the water's floor lies low enough: go_fish refuses with "You cannot fish there."
        /// when (player zpos &gt;&gt; 3) &lt;= (uint16)(water height - 1), so the player's height
        /// step must be at least the water's - the water may not lie above the player.
        ///
        /// WATER OF HEIGHT 0 REFUSES EVERY CAST: the comparison is unsigned, 0 - 1 is 0xFFFF. In the original
        /// (level 1 at 7/7 facing the channel at 6/7) "You cannot fish there." comes every time; up a slope in
        /// higher water it works, while swimming too.
        /// </summary>
        public static bool WaterLowEnough(int playerHeightSteps, int waterHeightSteps)
        {
            return playerHeightSteps > (ushort)(waterHeightSteps - 1);
        }
    }
}
