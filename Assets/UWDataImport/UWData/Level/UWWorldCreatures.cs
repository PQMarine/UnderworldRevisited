#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CREATURES OF THE CORE WORLD (UWLevelWorld.Creatures): the level's actors (UWSessionWorld.Actors), each act handed
    /// to the actor behind the index or the reference; the respawn and the night's time pass.
    /// </summary>
    public sealed class UWWorldCreatures : IUWWorldCreatures
    {
        private readonly UWGameSession _session;

        private readonly UWSessionWorld _world;

        private readonly UWLevelWorld _owner;

        /// <summary>The creatures of a session's core world (UWLevelWorld.Creatures).</summary>
        internal UWWorldCreatures(UWGameSession session, UWSessionWorld world, UWLevelWorld owner)
        {
            _session = session;
            _world = world;
            _owner = owner;
        }

        private UWLevel? Level => _owner.Level;

        public int Find(UWTileArea area, UWCreatureFilter filter, List<UWCreatureRef> into)
        {
            return _world.Actors.FindCreatures(area, filter, into);
        }

        public int IndexOf(UWObject creature)
        {
            UWLevel? level = Level;

            return level != null ? level.CreatureIndexOf(creature) : 0;
        }

        /// <summary>The creature at that place of the level's mobile list, while its object holds the slot. Null for 0, the
        /// player's 1 and a slot no creature in the world holds. The smoke run holds it against the creature behind the
        /// picture.</summary>
        public UWCreatureActor? ActorAt(int creature)
        {
            UWCreatureActor? actor = _world.Actors.AtIndex(creature);
            UWLevel? level = actor != null ? Level : null;

            if (actor != null && level != null && creature < level.Masterlist.Count
                && level.Masterlist[creature] != actor.Npc)
                return null;

            return actor;
        }

        /// <summary>The creature behind a reference: by its index first, else the actor carrying its record.</summary>
        private UWCreatureActor? ActorOf(UWCreatureRef creature)
        {
            UWLevelActors actors = _world.Actors;

            if (creature.Npc == null)
                return null;

            UWCreatureActor? byIndex = actors.AtIndex(creature.Index);

            if (byIndex != null && byIndex.Npc == creature.Npc)
                return byIndex;

            IReadOnlyList<UWCreatureActor> active = actors.Active;

            for (int at = 0; at < active.Count; at++)
            {
                if (active[at] != null && active[at].Npc == creature.Npc)
                    return active[at];
            }

            return null;
        }

        public UWTargetSpellRules.Result Confuse(int creature)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null ? actor.SpellEffects.Confuse() : UWTargetSpellRules.Result.Missed;
        }

        public UWTargetSpellRules.Result CastTargetSpell(int creature, int minorClass)
        {
            return _session.TargetSpellRules.Cast(minorClass, ActorAt(creature), _owner.Blows);
        }

        public UWTargetSpellRules.Result HitGoal(int creature, int goal, int gTarg, int attitude)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null ? actor.SpellEffects.HitCritterGoal(goal, gTarg, attitude, "mind") : UWTargetSpellRules.Result.Missed;
        }

        public bool SetGoal(int creature, int goal, int gTarg, int attitude)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null && actor.SpellEffects.SetGoalBySpell(goal, gTarg, attitude);
        }

        public int HitPointsOf(int creature)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null ? actor.CurrentHitPoints : 0;
        }

        public void TalkTo(UWCreatureRef creature)
        {
            UWCreatureActor? actor = ActorOf(creature);

            if (actor != null)
                actor.Talk();
        }

        public int TravelRangeOf(UWCreatureRef creature)
        {
            UWCreatureActor? actor = ActorOf(creature);

            return actor != null ? actor.TravelRange : 0;
        }

        public bool TryGetPath(UWCreatureRef creature, UWTilePos to, int toHeight, List<UWTilePos> path, List<int> heights)
        {
            UWCreatureActor? actor = ActorOf(creature);

            return actor != null && actor.Movement.TryGetPathTo(to, toHeight, path, heights);
        }

        public bool Place(UWCreatureRef creature, UWTilePos tile, int subX, int subY, int zPos, int range)
        {
            UWCreatureActor? actor = ActorOf(creature);

            return actor != null && actor.Movement.PlaceAtSpot(tile, subX, subY, zPos, range);
        }

        public bool Teleport(int creature, UWTilePos tile, int subX, int subY, int zPos)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null && actor.Movement.TeleportTo(tile, subX, subY, zPos);
        }

        public bool Kill(int creature)
        {
            UWCreatureActor? actor = ActorAt(creature);

            return actor != null && actor.Death.KillOutright();
        }

        /// <summary>
        /// THE RESPAWN PASS (UWRespawnRules: which creation traps respawn, only those out of the player's way, the
        /// one-in-four roll) from the player's floor tile, each trap fired through the seat's trap host. From the player's
        /// five-minute block when its roll came up, with the distance test, and from the night with 0, which switches the
        /// distance test off (Sleep_ovr143_D1F).
        /// </summary>
        public int Respawn(bool anyDistance)
        {
            UWLevel? level = Level;

            if (level == null)
                return 0;

            return _session.RespawnRules.Run(level, _owner.Player.FloorSpot.Tile, anyDistance,
                (trap, tileX, tileY) => _world.Traps.FireRespawnTrap(trap, tileX, tileY));
        }

        /// <summary>The level-exit pass on the living level (UWLevelExit.PassTime): the creatures stay in the world, so a
        /// changed one follows its record.</summary>
        public void LetTimePass()
        {
            if (Level == null)
                return;

            int sentHome = _session.LevelExit.PassTime(_world.Edit, new NightCreatureHost(this), out int removed, _session.Game);

            if (sentHome > 0 || removed > 0)
                UWLog.Info(string.Format("The night passed: {0} creatures sent home, {1} removed.", sentHome, removed));
        }

        /// <summary>What the night's time pass asks: a temporary creature vanishes at once (its picture hidden
        /// before the respawner looks for crowding), and a changed creature follows its record.</summary>
        private sealed class NightCreatureHost : IUWCreatureTimeHost
        {
            private readonly UWWorldCreatures _creatures;

            public NightCreatureHost(UWWorldCreatures creatures)
            {
                _creatures = creatures;
            }

            public UWSpot PlayerSpot => _creatures._owner.Player.FeetSpot;

            public void RemoveCreature(UWNpc npc)
            {
                _creatures._session.Ports.World?.ShowHidden(npc, true);
                _creatures._world.Edit?.RemoveCreature(npc);
            }

            public void CreatureChanged(UWNpc npc)
            {
                UWCreatureActor? actor = _creatures._world.Actors.ActorOf(npc);

                if (actor != null)
                    actor.Movement.FollowRecord();
            }
        }
    }
}
