#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The silver seed and the silver tree of Ultima Underworld 1, after UW.EXE. The rules - where the seed takes root,
    /// the stored level, the tree taken back as a seed.
    ///
    ///   Planting (Class_4_2_ObjectUsage, case 0x122, PlantSilverSeed_ovr143_12FB): on level 9
    ///   "The seed vanishes." and the seed is gone. Otherwise the spot 11/8 tile ahead in the view
    ///   direction must be an open tile with a dirt or rough floor (floor textures 5-11, 18-22,
    ///   27-31, 35-40) and room for the tree; then the tree (0x1CA) grows there, the level is
    ///   stored in PLAYER.DAT 0x5E (upper nibble), "You plant the seed, and a small silver tree
    ///   quickly grows." and the seed is used up. Otherwise "The seed does not seem to find space
    ///   for roots, and remains inert." and the seed stays.
    ///   Taking the tree (seg040 SilverTree): the tree withers, "As you reach for the tree, it
    ///   withers away, revealing a silver seed.", a seed goes to the hand and the stored level is
    ///   cleared.
    ///   Death uses the stored level - see UWDeathRules.
    /// </summary>
    public sealed class UWSilverTreeRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SilverTreeRules).</summary>
        public UWSilverTreeRules(UWGameSession session)
        {
            _session = session;
        }

        public const int SeedObjectId = UWObjectIds.SilverSeed;

        public const int TreeObjectId = UWObjectIds.SilverTree;

        /// <summary>Block 1 messages; the game numbers them 9 to 12, our export is one higher.</summary>
        public const int WithersMessage = 9 + 1;

        public const int NoRootsMessage = 10 + 1;

        public const int VanishesMessage = 11 + 1;

        public const int PlantedMessage = 12 + 1;

        /// <summary>Floor textures the seed takes root in (PlantSilverSeed: terrain 5-11, 18-22,
        /// 27-31, 35-40 - all dirt and rough floors).</summary>
        public static bool IsSoil(int floorTexture)
        {
            return (floorTexture >= 5 && floorTexture <= 11)
                || (floorTexture >= 18 && floorTexture <= 22)
                || (floorTexture >= 27 && floorTexture <= 31)
                || (floorTexture >= 35 && floorTexture <= 40);
        }

        /// <summary>
        /// The tile half of plant_seed (SKILLS.C): an open tile with soil. The other half is
        /// can_place for the tree at the exact spot (the host's fit test, not a tile scan): in the
        /// original the seed aimed at a barrel (level 1, 56/60) "does not seem to find space for roots", a step aside it grows
        /// beside it. So a tile with a creature or tree is not refused as a whole.
        /// </summary>
        public static bool CanTakeRoot([NotNullWhen(true)] UWLevel? level, UWTilePos tile)
        {
            UWTile? levelTile = level?.GetTile(tile.X, tile.Y);

            return levelTile != null && levelTile.TileType == UWTile.TileTypeEnum.open && IsSoil(levelTile.TextureFloor);
        }

        /// <summary>plant_seed's three ends: on the Void's level the seed vanishes, else it takes root or stays inert.</summary>
        public enum PlantOutcome
        {
            Vanishes,
            NoRoots,
            Planted
        }

        /// <summary>The line for the outcome (block 1).</summary>
        public static int MessageOf(PlantOutcome outcome)
        {
            return outcome == PlantOutcome.Vanishes ? VanishesMessage : outcome == PlantOutcome.Planted ? PlantedMessage : NoRootsMessage;
        }

        /// <summary>Whether the seed is used up (vanished or planted).</summary>
        public static bool UsesUp(PlantOutcome outcome)
        {
            return outcome != PlantOutcome.NoRoots;
        }

        /// <summary>
        /// PLANT_SEED IN THE CORE (uw1 game/SKILLS.C): on the Void's level the
        /// seed vanishes; else the spot 0x0B eighths ahead of the player (UWViewerSpotRules, the motion core's eighth and
        /// facing) on an open tile with soil, can_place for the tree there at the tile's floor (height &lt;&lt; 3), not a
        /// flier, range 0; then CreateObj's tree (UWWorldPlacement: its animation frame in the owner field) with the
        /// tenacious bit, at that eighth and z, into the tile's list, and the level stored.
        /// </summary>
        public PlantOutcome Plant(IUWWorld world, UWWorldPlacement? placement)
        {
            int levelIndex = world.LevelIndex;

            if (levelIndex == _session.Rules.Levels.Void)
                return PlantOutcome.Vanishes;

            if (placement == null || !_session.PlayerState.TrySpotAhead(out UWTilePos at, out _))
                return PlantOutcome.NoRoots;

            return PlantAt(world.Level, placement, at, levelIndex + 1);
        }

        /// <summary>plant_seed from the spot on: the tile, can_place, the tree; dungeonLevel (1-based) is stored.</summary>
        public PlantOutcome PlantAt(UWLevel? level, UWWorldPlacement placement, UWTilePos eighth, int dungeonLevel)
        {
            UWTilePos tile = new UWTilePos(eighth.X >> 3, eighth.Y >> 3);

            if (eighth.X < 0 || eighth.Y < 0 || !CanTakeRoot(level, tile))
                return PlantOutcome.NoRoots;

            int z = PlantZ(level.GetTile(tile.X, tile.Y));

            if (!placement.ObjectFitsAt(TreeObjectId, eighth.X, eighth.Y, z, false, 0))
                return PlantOutcome.NoRoots;

            UWObject? newTree = placement.PrepareNew(TreeObjectId, tile.X, tile.Y, 1, UWObjectFactory.DefaultQuality,
                tree => { tree.DoorDirection = true; });

            if (newTree == null || !placement.PlaceAtFloor(newTree, tile.X, tile.Y, eighth.X & 7, eighth.Y & 7, z,
                UWWorldEdit.Arrival.Created))
                return PlantOutcome.NoRoots;

            _session.Story.SilverTreeLevel = dungeonLevel;

            return PlantOutcome.Planted;
        }

        /// <summary>
        /// The player reaches for the tree (UseObj's silver tree, USEITEMS.C): it withers, a seed goes to the hand - into the
        /// bags first with intoBags, as the modern scheme picks up -, and the stored level is cleared. THE SEED IS TENACIOUS,
        /// as the planted tree is: word 0 bit 13 (SET_DOORDIR) on the new seed, so no culling and no water or lava takes it
        /// when it is dropped (UWObjectLimitRules.IsTenacious). False when the tree stays.
        /// </summary>
        public bool Take(UWObject tree, bool intoBags)
        {
            IUWWorld? world = _session.World.LevelWorld;

            if (world == null || !world.Objects.Remove(tree))
                return false;

            _session.Presentation.AddGeneralMessage(WithersMessage);
            _session.Story.SilverTreeLevel = 0;

            UWObject? seed = _session.Data?.ObjectFactory.CreatePictured(SeedObjectId);

            if (seed == null)
                return true;

            seed.WasSpawned = true;
            seed.DoorDirection = true;
            world.Objects.GiveToHand(seed, intoBags);

            return true;
        }

        /// <summary>The height plant_seed places the tree at and asks can_place with: the tile's
        /// floor (height &lt;&lt; 3).</summary>
        public static int PlantZ(UWTile? tile)
        {
            return tile != null ? (tile.FloorHeight >> 4) << 3 : 0;
        }
    }
}
