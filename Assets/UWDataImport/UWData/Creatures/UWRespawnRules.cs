#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The periodic respawning of monsters. Engine-free; UWWorldCreatures.Respawn runs the pass on the level,
    /// and the roll comes from the player's five-minute block (RollOpportunity).
    ///
    /// In the original there are two kinds of creation traps (a_create object trap, 0x0187), and
    /// the trap's FLAGS FIELD separates them. Cross-checked against all 72 creation traps in the game that
    /// lie in a tile - the pattern has no exception:
    ///
    ///   Flags non-zero        quality always 0, and a trigger ALWAYS points at it (usually an
    ///                         a_move trigger on a neighbouring tile, sometimes a pickup,
    ///                         use or look trigger). These are one-time ambushes,
    ///                         and they run through UWTrapRules.
    ///   Flags zero            quality 18 to 60, and a trigger NEVER points at it. Exactly
    ///                         these are what the respawn handles.
    ///
    /// THE PROCEDURE OF THE ORIGINAL:
    ///
    ///   PlayerUpdates_seg028_2985_13D, in the five-minute block (24 player ticks), rolls
    ///   RNG &amp; 3 == 0 - one in four - and calls TriggerCreateObjectTrap_ovr153_1517 with 1;
    ///   Sleep_ovr143_D1F calls it with 0, right after resetting the mobile objects.
    ///
    ///   TriggerCreateObjectTrap walks the WHOLE map for creation traps with a zero flags field,
    ///   marks the template creature (bit 8 of word 0x0D - UWObject.MarkSpawned on the
    ///   copy, kept by the save) and fires the trap unless CheckIfWithin8TilesFromObject_ovr153_14C4 says the
    ///   player is NEAR: fewer than eight tiles away on BOTH axes. So a creature comes only
    ///   OUT OF SIGHT - at least eight tiles away on one axis - and when sleeping, where the
    ///   argument 0 switches the test off, every such trap fires.
    ///
    /// The reference fires the traps INSIDE the square instead, which is the wrong way round, and holds
    /// the whole pass back while a respawned creature walks within four tiles of the player.
    /// That second check belongs to the trap itself in the original and looks at the trap's
    /// template, not at the player - see UWTrapRules.FireCreateObjectTrap.
    /// </summary>
    public sealed class UWRespawnRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.RespawnRules).</summary>
        public UWRespawnRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>One out of this many opportunities is taken - the default of the rule set's
        /// respawn.chanceInN.</summary>
        internal const int Chance = 4;

        /// <summary>A trap fires only this far from the player on at least one axis - fewer
        /// tiles on both is "near" (CheckIfWithin8TilesFromObject_ovr153_14C4).</summary>
        public const int PlayerNearTiles = 8;

        /// <summary>
        /// The roll of the five-minute block: one in four ((rand() &amp; 3) == 0 in duration_check,
        /// UnderworldExhumed PLAYTIME.C). It sits in the player's own block
        /// (the vitals host's five-minute block), the same 24 ticks as hunger, drunkenness and the
        /// creatures' checkup, which run on across levels. So the first chance after entering a level comes
        /// somewhere in the running block, not a full interval after the level's start.
        /// </summary>
        public bool RollOpportunity()
        {
            return _session.Random.Next(_session.Rules.Respawn.ChanceInN) == 0;
        }

        /// <summary>
        /// One pass of TriggerCreateObjectTrap_ovr153_1517: fires every respawning creation trap
        /// on the level that is not near the player - or every one at all, when sleeping.
        /// </summary>
        /// <param name="anyDistance">The sleeping call, the original's argument 0: no
        /// distance test.</param>
        /// <param name="fireTrap">Fires a creation trap on its tile; true when it ran.</param>
        /// <returns>How many traps were fired.</returns>
        public int Run(UWLevel level, UWTilePos playerTile, bool anyDistance,
            Func<UWObject, int, int, bool> fireTrap)
        {
            int count = 0;

            for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
            {
                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    if (!anyDistance && IsNearPlayer(playerTile, x, y))
                        continue;

                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null)
                        continue;

                    // Over a copy: firing puts a creature into the tile list.
                    UWObject[] objects = tile.ObjectsInTile.ToArray();

                    foreach (UWObject trap in objects)
                    {
                        if (trap == null || trap.ID != UWObjectMechanics.CreateObjectTrapId)
                            continue;

                        // With the flags field set, the trap hangs off a trigger and is not
                        // respawned.
                        if (trap.Flags != 0)
                            continue;

                        if (fireTrap(trap, x, y))
                            count++;
                    }
                }
            }

            return count;
        }

        /// <summary>CheckIfWithin8TilesFromObject_ovr153_14C4: near is fewer than
        /// PlayerNearTiles on BOTH axes - the rule set's (respawn.playerNearTiles).</summary>
        public bool IsNearPlayer(UWTilePos playerTile, int tileX, int tileY)
        {
            int near = _session.Rules.Respawn.PlayerNearTiles;

            return Math.Abs(playerTile.X - tileX) < near
                && Math.Abs(playerTile.Y - tileY) < near;
        }

    }
}
