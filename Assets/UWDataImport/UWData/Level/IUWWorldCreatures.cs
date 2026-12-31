#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE WORLD'S CREATURES (IUWWorld.Creatures): the search for them, what a spell, a trap or the night does to a found
    /// one, the respawn and the time that passes for all of them.
    ///
    /// A CREATURE IS HANDED OVER BY ITS INDEX: its place in the level's mobile list, as the original names a creature
    /// everywhere (IndexOf for a level object from a tile list, UWCreatureRef.Index for a found one); 0 is no creature.
    /// Which creatures an area spell reaches is the rules' walk over the squares' lists (UWAreaWalk); the world only acts on
    /// the creature it is handed.
    /// </summary>
    public interface IUWWorldCreatures
    {
        /// <summary>
        /// THE CREATURE SEARCH: clears into, adds every creature of
        /// the level that passes the filter and stands in the area by the area's tile measure
        /// (UWCreatureSearch.Matches), and returns how many. The order is the level's list of active
        /// creatures, the one the creature driver walks (UWSessionWorld.Actors: the order they came into
        /// the scene); a caller that needs the original's order sorts, as the sleep does.
        /// </summary>
        int Find(UWTileArea area, UWCreatureFilter filter, List<UWCreatureRef> into);

        /// <summary>The creature's index in the world's level (UWLevel.CreatureIndexOf); 0 without a level or a
        /// place of the object in the mobile list - no creature to any member.</summary>
        int IndexOf(UWObject creature);

        /// <summary>Confusion on the creature with this index: Missed when it has no body to
        /// take it, Spent when resisted, Shown when it took.</summary>
        UWTargetSpellRules.Result Confuse(int creature);

        /// <summary>A class 7 spell on the creature with this index (UWTargetSpellRules).</summary>
        UWTargetSpellRules.Result CastTargetSpell(int creature, int minorClass);

        /// <summary>change_critter_goal and SET_ATTITUDE by a spell (the second game's target spells): the goal and its
        /// target, -1 keeps them; the attitude, -1 keeps it. False when there is no living creature.</summary>
        bool SetGoal(int creature, int goal, int gTarg, int attitude);

        /// <summary>hit_critter_goal on the creature with this index (UWCreatureSpellEffects.HitCritterGoal, both games' one
        /// routine): Missed without a body, Spent when resisted, Shown when the goal took - the caller puts the picture.</summary>
        UWTargetSpellRules.Result HitGoal(int creature, int goal, int gTarg, int attitude);

        /// <summary>The hit points now of the creature with this index (Smite Undead's liche).</summary>
        int HitPointsOf(int creature);

        /// <summary>The creature starts its conversation with the player (its own talk: nothing while
        /// a conversation is open). The golem and the nameless one talk instead of dying.</summary>
        void TalkTo(UWCreatureRef creature);

        /// <summary>Critter table byte 0x1C, upper nibble (UWObjectClassProperties.Critter.TravelRange);
        /// 0 without a table row or a creature behind the reference.</summary>
        int TravelRangeOf(UWCreatureRef creature);

        /// <summary>The creature's flood_path with range 0 from its tile and height to to at
        /// toHeight (floor levels), both ends included - the sleep ambush's path. path gets the
        /// tiles and heights, in step with them, the floor level the search left for each (the creature's
        /// height there, a bridge's where it crosses one); false without a way.</summary>
        bool TryGetPath(UWCreatureRef creature, UWTilePos to, int toHeight, List<UWTilePos> path, List<int> heights);

        /// <summary>Sets the creature down on this sub-tile spot (0..7 each) of the tile at the height zPos, if it
        /// fits there: can_place with its own index, its kind's flier bit and range (how far it may hang above what
        /// it would rest on). False when it does not fit; nothing is moved then.</summary>
        bool Place(UWCreatureRef creature, UWTilePos tile, int subX, int subY, int zPos, int range);

        /// <summary>teleport_critter's move (uw2 critter/CRITTIME.C:374, G5 part 2): the creature with this index
        /// to the sub-tile spot and zpos the caller worked out (UWConversationRulesUw2.TeleportCritter), its transient
        /// bits of byte 0x19 cleared. False without a living creature behind the index.</summary>
        bool Teleport(int creature, UWTilePos tile, int subX, int subY, int zPos);

        /// <summary>instant_kill (uw2 WORLDEV.C:1703, G6 part 1: a schedule's event 3): the creature gone at once with its
        /// corpse and what it carries, no death picture drawn. False without a living creature behind the index.</summary>
        bool Kill(int creature);

        /// <summary>One respawn pass over the level's creation traps (UWRespawnRules.Run); with
        /// anyDistance the distance test is off, as the night has it. Returns how many fired.</summary>
        int Respawn(bool anyDistance);

        /// <summary>Time passes for the level's creatures (UWLevelExit.PassTime): healing, home
        /// posts, the race moods, temporary creatures gone - the scene follows at once.</summary>
        void LetTimePass();
    }
}
