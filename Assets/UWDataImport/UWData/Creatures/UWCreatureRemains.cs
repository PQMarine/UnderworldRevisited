#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT IS LEFT OF A SLAIN CREATURE, in the original's order; the Unity component UWCritterRemains hands in the
    /// creature and destroys its picture.
    ///
    /// critter_ai's dying branch at frame 3 of the death (UnderworldExhumed critter/AI.C:1140-1144):
    /// 1. the creature leaves its tile list (Obj_Rem), its slot back - THE DATA STAYS WHILE IT FALLS, so a save in between
    ///    keeps it dying with its loot;
    /// 2. generate_inventory (obj/TREASURE.C:202-216) rolls the loot INTO its chain, each piece at the head
    ///    (UWCritterLoot.AddToChain) - unless trading already rolled it (LootSpawned);
    /// 3. build_corpse (critter/PATHFIND.C:146-167): the blood 0xD8 + n at the head of the tile's list on the creature's own
    ///    spot when its table says so, then the corpse roll (always drawn, before the level's corpse-always rule) and the
    ///    corpse 0xC0 + n put down within 4 eighths, its owner the kind (UWCritterCombat.GetCorpseOwner);
    /// 4. drop_some_objects (TREASURE.C:83-86): ONE pass over the whole chain, loot first, within 6 eighths (UWSpillRules.Spill).
    ///
    /// WHERE: the creature's record - its eighth and its height (DropAtCreature) -, its tile or the nearest open one. The
    /// original knows only the record's height, so a creature in water does not get the swimmer's offset of the settings.
    ///
    /// A DROWNED creature takes this path like any other (deviation 43): what lands in deep water sinks there, the water's
    /// doing, not the death's. The death sound is the brain's.
    /// </summary>
    public sealed class UWCreatureRemains
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CreatureRemains).</summary>
        public UWCreatureRemains(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// The creature's death completed (frame 3): out of the level data, the loot, the blood and the corpse, the spill.
        /// stats null: only out of the data. unseen hears of every invisible thing the spill put down (its picture is hidden; UWSpillRules.Spill).
        /// </summary>
        public void Leave(UWWorldPlacement placement, DataImport? data, UWNpc npc,
            UWObjectClassProperties.Critter? stats, Action<UWObject>? unseen)
        {
            if (npc == null)
                return;

            placement.Edit.Forget(npc);

            UWLevel? level = placement.Level;

            if (!stats.HasValue || level == null)
                return;

            int x8 = npc.EighthsX;
            int y8 = npc.EighthsY;
            int z = npc.ZPos;
            UWTilePos tile = RemainsTile(level, new UWTilePos(x8 >> 3, y8 >> 3));

            if (data != null)
                GenerateInventory(placement, data, level, npc, stats.Value);

            BuildCorpse(placement, level, npc, stats.Value, x8, y8, z, tile);

            if (data != null)
                _session.SpillRules.Spill(placement, npc, x8, y8, UWUnits.ZPosToWorld(z), tile, false, unseen);
        }

        /// <summary>
        /// WHERE THE REMAINS GO: the tile of a creature dying on tile - its
        /// record's - when it is open, else the first open one of the two rings around
        /// it (row by row), else that one after all.
        /// </summary>
        public static UWTilePos RemainsTile(UWLevel level, UWTilePos tile)
        {
            if (IsOpenTile(level, tile.X, tile.Y))
                return tile;

            for (int ring = 1; ring <= 2; ring++)
                for (int dy = -ring; dy <= ring; dy++)
                    for (int dx = -ring; dx <= ring; dx++)
                        if (IsOpenTile(level, tile.X + dx, tile.Y + dy))
                            return new UWTilePos(tile.X + dx, tile.Y + dy);

            return tile;
        }

        private static bool IsOpenTile(UWLevel level, int tileX, int tileY)
        {
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            return tile != null && tile.TileType != UWTile.TileTypeEnum.solid;
        }

        /// <summary>generate_inventory: the loot rolled into the chain, once (trading rolls it earlier and marks it).</summary>
        private void GenerateInventory(UWWorldPlacement placement, DataImport data, UWLevel level, UWNpc npc,
            UWObjectClassProperties.Critter stats)
        {
            if (npc.LootSpawned)
                return;

            npc.LootSpawned = true;

            List<UWCritterLoot.Drop> drops = _session.CritterLoot.Generate(stats, data.GameData.CommonObjectProperties, level.LevelNumber,
                data.GameData.ObjectProperties);
            List<UWObject?> loot = new List<UWObject?>();

            foreach (UWCritterLoot.Drop drop in drops)
                loot.Add(placement.BuildObject(drop.ObjectId, drop.Quantity, drop.Quality));

            UWCritterLoot.AddToChain(npc.Contents, loot);
        }

        /// <summary>build_corpse: the blood Obj_Added at the head of the tile's list on the creature's spot (the floor at that
        /// point), then the corpse roll and, kept, the corpse around the spot (near_mob_put_at).</summary>
        private void BuildCorpse(UWWorldPlacement placement, UWLevel level, UWNpc npc, UWObjectClassProperties.Critter stats,
            int x8, int y8, int z, UWTilePos tile)
        {
            int bloodId = _session.Game.Critter.BloodObject(stats.BloodIndex);
            float worldX = UWUnits.EighthsToWorldAxis(x8);
            float worldZ = UWUnits.EighthsToWorldAxis(y8);

            if (bloodId >= 0)
            {
                UWObject? blood = placement.PrepareNew(bloodId, tile.X, tile.Y, 0, -1, null);

                if (blood != null)
                    placement.PlaceAtFloor(blood, tile.X, tile.Y, UWTileQueries.WorldToSubTile(worldX, tile.X),
                        UWTileQueries.WorldToSubTile(worldZ, tile.Y), placement.FloorZPosAtPoint(tile.X, tile.Y, worldX, worldZ),
                        UWWorldEdit.Arrival.Created);
            }

            bool rolled = _session.CritterCombat.ShouldDropCorpse(stats.CorpseIndex, _session.Random.Next(_session.Rules.Critter.Corpse.Roll));

            if (!rolled && !(stats.CorpseIndex > 0 && _session.Game.Critter.CorpseAlways(level.LevelNumber)))
                return;

            placement.ScatterNewAround(UWCritterCombat.GetCorpseObjectId(stats.CorpseIndex), 0, -1, x8, y8,
                UWUnits.ZPosToWorld(z), UWScatterRules.RemainsRadius, tile, UWCritterCombat.GetCorpseOwner(npc.ID));
        }
    }
}
