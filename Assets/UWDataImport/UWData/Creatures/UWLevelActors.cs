#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CREATURES IN THE GAME, THE CORE'S LIST: every creature actor
    /// that takes part in the world, in the order the creatures' tick walks them, and by master-list index.
    ///
    /// THE ORDER IS THE DATA'S: the level build joins every creature in the
    /// build's walk (BuildFrom), a creature placed later joins at the end (Arrive), and an actor leaves when its death is
    /// complete, its object leaves the lists or the level goes - never with its picture (a hidden creature stays).
    /// The creatures' tick walks the level's ActiveMobiles order and this list only for a creature without a place
    /// there; other readers walk this order. The index table keeps the
    /// newest actor of an index: when a slot is taken again while its former creature is still being destroyed, the new one
    /// answers, and the former's leaving does not take the new one out.
    ///
    /// One list per session (UWSessionWorld.Actors); who joins keeps the
    /// list it joined, so a leaving actor finds it after the session changed.
    /// </summary>
    public sealed class UWLevelActors
    {
        /// <summary>The player's master-list index - never a creature of this list.</summary>
        public const int PlayerIndex = 1;

        private readonly List<UWCreatureActor> _active = new List<UWCreatureActor>();

        /// <summary>The same actors for the walk's question (IsInWorld), without a search of the list.</summary>
        private readonly HashSet<UWCreatureActor> _inWorld = new HashSet<UWCreatureActor>();

        private readonly Dictionary<int, UWCreatureActor> _byIndex = new Dictionary<int, UWCreatureActor>();

        /// <summary>The creatures in the world, in the tick's order.</summary>
        public IReadOnlyList<UWCreatureActor> Active => _active;

        /// <summary>How many there are.</summary>
        public int Count => _active.Count;

        /// <summary>Is this actor in the list?</summary>
        public bool Contains(UWCreatureActor actor)
        {
            return _inWorld.Contains(actor);
        }

        /// <summary>Still in the world (the creatures' walk asks it of its copy: a creature may leave in an earlier one's
        /// update).</summary>
        public bool IsInWorld(UWCreatureActor actor)
        {
            return actor != null && _inWorld.Contains(actor);
        }

        /// <summary>The actor comes into the world: at the end of the list (once), and the newest of its index.</summary>
        public void Join(UWCreatureActor actor)
        {
            if (actor == null)
                return;

            if (_inWorld.Add(actor))
                _active.Add(actor);

            actor.Joined = this;

            if (actor.Index > PlayerIndex)
                _byIndex[actor.Index] = actor;
        }

        /// <summary>The actor leaves the world: out of the list, and out of the index table only while it is that index's.</summary>
        public void Leave(UWCreatureActor? actor)
        {
            if (actor == null)
                return;

            if (_inWorld.Remove(actor))
                _active.Remove(actor);

            if (actor.Joined == this)
                actor.Joined = null;

            if (actor.HasOwnData && _ofObject.TryGetValue(actor.Npc, out UWCreatureActor ofObject) && ofObject == actor)
                _ofObject.Remove(actor.Npc);

            UWCreatureActor atIndex;

            if (actor.Index > PlayerIndex && _byIndex.TryGetValue(actor.Index, out atIndex) && atIndex == actor)
                _byIndex.Remove(actor.Index);
        }

        /// <summary>
        /// The creatures in the area that pass the filter (UWCreatureSearch.Matches on each one's SearchRef), in the list's
        /// order, into into (cleared first); how many. Serves IUWWorldCreatures.Find.
        /// </summary>
        public int FindCreatures(UWTileArea area, UWCreatureFilter filter, List<UWCreatureRef> into)
        {
            into.Clear();

            for (int at = 0; at < _active.Count; at++)
            {
                UWCreatureRef creature = _active[at].SearchRef;

                if (UWCreatureSearch.Matches(creature, area, filter))
                    into.Add(creature);
            }

            return into.Count;
        }

        /// <summary>The actors in the area that pass the filter, in the list's order, into into (cleared first) - for the
        /// hosts that act on the creature itself; a snapshot, so a caller may remove one while it walks the result.</summary>
        public int FindActors(UWTileArea area, UWCreatureFilter filter, List<UWCreatureActor> into)
        {
            into.Clear();

            for (int at = 0; at < _active.Count; at++)
                if (UWCreatureSearch.Matches(_active[at].SearchRef, area, filter))
                    into.Add(_active[at]);

            return into.Count;
        }

        /// <summary>The actor in the world whose object this is, or null (an object that is no creature in the world): the first
        /// in the list's order. Serves ICreatureWorld.ActorOf.</summary>
        public UWCreatureActor? ActorOf(UWObject creature)
        {
            if (creature == null)
                return null;

            for (int at = 0; at < _active.Count; at++)
                if (_active[at].HasOwnData && _active[at].Npc == creature)
                    return _active[at];

            return null;
        }

        // ------------------------------------------------- Made from the level data

        /// <summary>The actor made from each creature object of the level in the list (the views find theirs here).</summary>
        private readonly Dictionary<UWObject, UWCreatureActor> _ofObject = new Dictionary<UWObject, UWCreatureActor>();

        private UWObjectClassProperties? _classes;
        private UWCommonObjectProperties? _common;
        private UWGame _game;
        private ICreatureWorld? _world;
        private UWGameSession? _session;

        /// <summary>
        /// THE LEVEL BUILD MAKES THE ACTORS AND THEY JOIN: the list is emptied
        /// and every creature of the level that gets a body and a brain (UWCreatureMaking.TryGetRow) is made and joins, in the
        /// build's order - the tiles row by row, the solid ones left out, each tile's list in order. Before any picture, and
        /// whether a picture comes or not: a creature without one keeps the core's view (UWCreatureNoView). A creature whose
        /// making fails is left out (the view's side makes it, JoinMade). The making's world and session are kept for the
        /// creatures placed later (Arrive). Returns how many joined.
        /// </summary>
        public int BuildFrom(UWLevel level, UWObjectClassProperties classes, UWCommonObjectProperties? common, UWGame game,
            ICreatureWorld? world, UWGameSession session)
        {
            Clear();

            _classes = classes;
            _common = common;
            _game = game;
            _world = world;
            _session = session;

            if (level == null)
                return 0;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                        Arrive(obj);
                }
            }

            return _active.Count;
        }

        /// <summary>
        /// A creature object came into the level (the build, UWWorldEdit's placing - a creation trap, a summoning): its actor
        /// is made and joins at the end of the list, before its picture (UWWorldEdit.ObjectPlaced). Null for an object that is
        /// no creature with a table row, one that has its actor already, or one whose making fails.
        /// </summary>
        public UWCreatureActor? Arrive(UWObject creature)
        {
            if (_session == null || creature == null || !UWObjectIds.IsCreature(creature.ID) || _ofObject.ContainsKey(creature)
                || !UWCreatureMaking.TryGetRow(_classes, creature.ID, out UWObjectClassProperties.Critter row))
                return null;

            UWCreatureActor actor;

            try
            {
                actor = _session.CreatureMaking.Make(creature.ID, creature as UWNpc, row, _common, _game, _world);
            }
            catch (Exception)
            {
                // Left to the view's side, which makes it under its own guard (the second game's spawner) and joins it (JoinMade).
                return null;
            }

            JoinMade(creature, actor);

            return actor;
        }

        /// <summary>An actor made for this object outside the list (the view's side, when the core's making failed) joins.</summary>
        public void JoinMade(UWObject creature, UWCreatureActor actor)
        {
            _ofObject[creature] = actor;
            Join(actor);
        }

        /// <summary>The actor made for this creature object and still in the list - the one its picture shows; null when none.</summary>
        public UWCreatureActor? MadeFor(UWObject creature)
        {
            return _ofObject.TryGetValue(creature, out UWCreatureActor actor) ? actor : null;
        }

        /// <summary>The creature object left the level's lists (UWWorldEdit.Remove): its actor leaves.</summary>
        public void LeaveObject(UWObject creature)
        {
            Leave(MadeFor(creature));
        }

        /// <summary>Every actor leaves (every object wiped, Armageddon; a new level built).</summary>
        public void Clear()
        {
            foreach (UWCreatureActor actor in _active)
                if (actor.Joined == this)
                    actor.Joined = null;

            _active.Clear();
            _inWorld.Clear();
            _byIndex.Clear();
            _ofObject.Clear();
        }

        /// <summary>The actor in the world with this master-list index, or null (0 and the player's 1 included).</summary>
        public UWCreatureActor? AtIndex(int index)
        {
            UWCreatureActor actor;

            return index > PlayerIndex && _byIndex.TryGetValue(index, out actor) ? actor : null;
        }
    }
}
