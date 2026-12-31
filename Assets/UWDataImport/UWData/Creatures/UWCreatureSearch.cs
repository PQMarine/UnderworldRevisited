#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What a creature search asks of a creature besides its tile.
    /// Flags: several together must all hold.
    /// </summary>
    [Flags]
    public enum UWCreatureFilter
    {
        /// <summary>Every creature, dead or alive, with or without its object.</summary>
        Any = 0,

        /// <summary>Has a record and is not dead (the body not destroyed) - the sleep's and Detect
        /// Monsters' test.</summary>
        Living = 1,

        /// <summary>Carries its level object - the theft and trespass search skipped one
        /// without.</summary>
        HasObject = 2,

        /// <summary>Created during play (UWObject.IsSpawned, which a save keeps for a creature) - the
        /// creation trap's crowding count. Implies HasObject.</summary>
        Spawned = 4
    }

    /// <summary>
    /// A creature as a search hands it out, engine-free: its level
    /// object, its record, the tile its body stands on and whether it is dead. A snapshot taken at
    /// the search; the object and the record are the live ones.
    /// </summary>
    public readonly struct UWCreatureRef
    {
        /// <summary>The creature's object in the level (the entity's ObjectData); null without.</summary>
        public readonly UWObject Object;

        /// <summary>The record the brain and the motion core work on; null before the creature is
        /// set up.</summary>
        public readonly UWNpc Npc;

        /// <summary>The body's tile (UWCreatureTile.Body): the record's for a creature with its own data, the
        /// transform's for one without.</summary>
        public readonly UWTilePos BodyTile;

        /// <summary>The body is destroyed: dying or dead.</summary>
        public readonly bool IsDead;

        /// <summary>The creature's index in the level's mobile list (its masterlist slot, taken when
        /// it was set up) - who it is to the damage attribution and the level's order of active
        /// mobiles (UWLevel.GetActiveMobileOrder). 0 when not known. The special deaths' removal of Tybal's allies uses it.</summary>
        public readonly int Index;

        public UWCreatureRef(UWObject creature, UWNpc npc, UWTilePos bodyTile, bool isDead,
            int index = 0)
        {
            Object = creature;
            Npc = npc;
            BodyTile = bodyTile;
            IsDead = isDead;
            Index = index;
        }

        /// <summary>The record's tile (UWCreatureTile.Record); Nowhere's tile without a record.</summary>
        public UWTilePos RecordTile => Npc != null ? new UWTilePos(Npc.RecordTileX, Npc.RecordTileY) : UWSpot.Nowhere.Tile;

        /// <summary>The creature's object id, 0 without an object (Detect Monsters' old answer).</summary>
        public int ObjectId => Object != null ? Object.ID : 0;
    }

    /// <summary>
    /// THE ONE TEST of a creature search: IUWWorldCreatures.Find
    /// (UWWorld over the scene's active creatures, the self-check's FakeWorld over its list) asks
    /// it for every creature, so the area and the filter mean the same everywhere (the theft and
    /// trespass witnesses, the creation trap's crowding, the sleep, Detect Monsters).
    /// </summary>
    public static class UWCreatureSearch
    {
        /// <summary>Whether the creature passes the filter and stands in the area by the area's
        /// measure. A creature without a record never lies in an area measured by the record,
        /// but the whole level holds it.</summary>
        public static bool Matches(in UWCreatureRef creature, UWTileArea area, UWCreatureFilter filter)
        {
            if ((filter & UWCreatureFilter.Living) != 0 && (creature.Npc == null || creature.IsDead))
                return false;

            if ((filter & (UWCreatureFilter.HasObject | UWCreatureFilter.Spawned)) != 0 && creature.Object == null)
                return false;

            if ((filter & UWCreatureFilter.Spawned) != 0 && !creature.Object.IsSpawned)
                return false;

            if (area.IsWholeLevel)
                return true;

            if (area.Measure == UWCreatureTile.Record)
                return creature.Npc != null && area.Contains(creature.RecordTile);

            return area.Contains(creature.BodyTile);
        }

        /// <summary>Clears into and adds every creature of all that matches, in all's order;
        /// returns how many.</summary>
        public static int Collect(IReadOnlyList<UWCreatureRef> all, UWTileArea area, UWCreatureFilter filter,
            List<UWCreatureRef> into)
        {
            into.Clear();

            for (int at = 0; at < all.Count; at++)
            {
                UWCreatureRef creature = all[at];

                if (Matches(creature, area, filter))
                    into.Add(creature);
            }

            return into.Count;
        }
    }
}
