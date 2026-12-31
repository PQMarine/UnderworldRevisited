#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Writes the runtime state of creatures, doors and locks back into the level data - before saving and before every
    /// level change (CaptureLevel). Engine-free: it walks the session world's own lists, the creature actors and the door
    /// actors.
    ///
    /// WHAT IT STILL DOES: almost everything is written through the moment it changes - a creature's record IS its
    /// UWNpc's bytes and every move relinks its tile list, a door actor writes on every change, a switch writes when it is
    /// toggled (so the capture writes no switch). In either game there is nearly nothing left to write at the save.
    /// The capture is the net for that, and the one place for what is only right in a save: a dying
    /// creature's 0 hit points and a moved creature kept off the walls.
    ///
    /// Only what really changed at runtime is modified. A level on which nothing happened comes out
    /// byte-identical, as in the writer's round-trip test.
    /// </summary>
    public sealed class UWWorldCapture
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.WorldCapture).</summary>
        public UWWorldCapture(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Radius of every creature in COMOBJ.DAT, in eighths of the tile.</summary>
        private const int OriginalCritterRadius = 2;

        /// <summary>
        /// The level in play into its data: every creature actor of the session world through
        /// CaptureCritter, every door actor through its own write. A creature whose picture is off (the second game's
        /// invisible bit) is out of the actors' list; its data was written through up to its last move.
        /// </summary>
        public void CaptureLevel(UWTileQueries queries)
        {
            if (queries == null)
                return;

            UWSessionWorld world = _session.World;

            foreach (UWCreatureActor actor in world.Actors.Active)
            {
                if (actor == null || actor.Npc == null)
                    continue;

                CaptureCritter(queries, actor.Npc, actor.IsDead, actor.Movement.HasMoved);
            }

            foreach (UWLevelDoor door in world.Doors.All)
            {
                if (door is UWDoorActor doorActor)
                    doorActor.WriteStateToData();
            }
        }

        /// <summary>
        /// A creature: hit points, attitude, goal and position already stand in its record, so only two things are left. A
        /// dying one stays with 0 hit points; the tile list and the wall distance follow when the creature has moved since
        /// it was set up (moved), so whoever stood still keeps its place exactly as it was loaded. Returns whether the
        /// position was captured.
        /// </summary>
        public bool CaptureCritter(UWTileQueries queries, UWNpc npc, bool destroyed, bool moved)
        {
            if (npc == null)
                return false;

            // DYING, the death animation still running: it stays in the data with 0 hit points and
            // the dying sequence its record holds, as the original keeps a dying critter in its tile
            // list until frame 3 - after loading or on re-entry the death finishes and the loot and
            // remains come (critter_ai, UnderworldExhumed AI.C). The remains take it out of
            // the data at the end of the death (UWCritterRemains, called once by the actor's death
            // machine at frame 3; destroyed is that machine's Dying, UWCreatureActor.IsDead).
            if (destroyed)
            {
                npc.HitPoints = 0;

                return false;
            }

            if (!moved)
                return false;

            // The word at 0x16 (uw-formats calls it npc_xhome/npc_yhome) is the CURRENT tile of the
            // creature: in every LEV.ARK written by the original it matches, for all creatures, the
            // tile in whose list they hang (SAVE1-4 and DATA checked). The original unlinks
            // a creature that moves on from its old tile via this word. In the list of another tile
            // the player would see the creature twice. The home is stored in quality and owner.
            UWTilePos tile = new UWTilePos(npc.RecordTileX, npc.RecordTileY);

            queries.MoveObjectData(npc, tile.X, tile.Y);

            KeepClearOfWalls(queries, npc, tile);

            return true;
        }

        /// <summary>
        /// The original checks a creature with its radius from COMOBJ.DAT (2 for all) in EIGHTHS of
        /// the tile: the four corners at sub-position plus and minus 2 must not lie in any solid tile
        /// (the reference: motion_calc, seg028_2941_449). Next to a wall only eighths 2 to 5 are thus
        /// allowed. Our wall distance allows eighth 6, and anyone already closer may move freely - so a
        /// rat could stand in the savegame at eighth 7 next to an east wall and be stuck in the
        /// original. When writing, the sub-position is therefore pulled into
        /// the allowed band; the tile stays.
        /// </summary>
        private static void KeepClearOfWalls(UWTileQueries queries, UWNpc npc, UWTilePos tile)
        {
            int x = npc.XPos;
            int y = npc.YPos;

            // The same rule as for loot, here only with walls - it applies to what the savegame holds.
            queries.KeepClearOfEdges(tile.X, tile.Y, ref x, ref y, OriginalCritterRadius, false);

            npc.XPos = (ushort)x;
            npc.YPos = (ushort)y;
        }
    }
}
