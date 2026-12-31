using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE WORLD IN THE SCENE: on the level object beside UWSceneStart. The rules' world itself (IUWWorld) is the session's core
    /// world (UWLevelWorld, UWSessionWorld.OwnWorld and LevelWorld), which callers take from the session; what its things show is
    /// the ports' (UWWorldPort, UWCreaturePort, UWMotionPort, UWTrapPort, UWLevelPort). Here is what only Unity has:
    /// FindCritters, RefOf, TargetOf and PointOf.
    ///
    /// LONG-LIVED: one per level object, for the whole game. What belongs to one firing, one cast or one conversation stays
    /// on the per-call hosts.
    /// </summary>
    public sealed class UWWorld : UWSceneBehaviour
    {
        /// <summary>The world on the level object, made when it is missing (as
        /// UWMotionHost.Ensure does); null without a level object.</summary>
        public static UWWorld Of(UWSceneObjects scene)
        {
            GameObject level = scene.LevelObject;

            if (level == null)
                return null;

            UWWorld world = level.GetComponent<UWWorld>();

            return world != null ? world : scene.Add<UWWorld>(level);
        }

        // ------------------------------------------------- Creatures

        /// <summary>The session's creature list (UWSessionWorld.Actors), null without a session.</summary>
        private UWLevelActors Actors => Scene.Session.World.Actors;

        /// <summary>The creatures in the world as their views: the core's list read through each actor's view - the ones a
        /// picture shows (a creature without one is in the core's list, not here).</summary>
        public IEnumerable<UWCritter> Critters
        {
            get
            {
                UWLevelActors actors = Actors;

                if (actors == null)
                    yield break;

                for (int at = 0; at < actors.Count; at++)
                    if (actors.Active[at].View is UWCritter critter)
                        yield return critter;
            }
        }

        private readonly List<UWCreatureActor> _foundActors = new List<UWCreatureActor>();

        /// <summary>
        /// The creature search for the Unity hosts that act on the creature's component (its sight, its
        /// anger, its path, its place): the same walk and the same test, handing out the UWCritter.
        /// Clears into and returns how many.
        ///
        /// THE WALK IS THE CORE'S CREATURE LIST (UWLevelActors.FindActors) - the creatures in the world in
        /// the order they came into it, each handed out as its view. into is a snapshot: a caller may remove a creature while
        /// it walks the result, as the special deaths do.
        /// </summary>
        public int FindCritters(UWTileArea area, UWCreatureFilter filter, List<UWCritter> into)
        {
            into.Clear();

            UWLevelActors actors = Actors;

            if (actors == null)
                return 0;

            actors.FindActors(area, filter, _foundActors);

            foreach (UWCreatureActor actor in _foundActors)
            {
                UWCritter critter = actor.View as UWCritter;

                if (critter != null)
                    into.Add(critter);
            }

            _foundActors.Clear();

            return into.Count;
        }

        /// <summary>A creature as the engine-free search sees it. The object is its entity's
        /// (UWEntityInfo on the creature's own object, UWObjectSpawner - the theft search's
        /// GetComponentInChildren finds that same one first).
        ///
        /// THE TILE IS THE RECORD'S: the tile the motion core moved it to, the tile whose list holds it in the original. The
        /// transform's tile would show the picture gliding behind the record over the interval after each step (deviation
        /// 17), so a search measured by the body (UWCreatureTile.Body: a creation trap's crowding test in both games, the
        /// theft's anger of the race) would find the creature on the tile it had left. A creature without data keeps the
        /// transform's tile.</summary>
        public static UWCreatureRef RefOf(UWCritter critter)
        {
            UWEntityInfo entity = critter.GetComponent<UWEntityInfo>();
            UWNpc npc = critter.Npc;
            UWTilePos tile;

            // The record is the creature's own data (not the scratch record of a creature without any).
            if (npc != null && entity != null && entity.ObjectData != null && entity.ObjectData == npc)
                tile = new UWTilePos(npc.RecordTileX, npc.RecordTileY);
            else
            {
                Vector3 body = critter.transform.position;

                tile = UWTileQueries.WorldToTile(body.x, body.z);
            }

            return new UWCreatureRef(entity != null ? entity.ObjectData : null, npc, tile, critter.IsDead, critter.Index);
        }

        // ------------------------------------------------- Damage targets

        /// <summary>A creature as the target of a blow, with the body the site holds (the core's behind its UWDamageable);
        /// none held is UWLevelWorld.NoBody, on which the blow falls on nothing.</summary>
        public static UWDamageTarget TargetOf(UWCritter critter, UWDamageable body)
        {
            return UWDamageTarget.Creature(critter != null ? critter.Index : 0, body != null ? (object)body.Body : UWLevelWorld.NoBody);
        }

        /// <summary>A door, a chest or another object with hit points as the target of a blow, with the
        /// body the site holds (the core's behind its UWDamageable).</summary>
        public static UWDamageTarget TargetOf(UWDamageable body)
        {
            return UWDamageTarget.ObjectOf(null, body != null ? (object)body.Body : UWLevelWorld.NoBody);
        }

        // ------------------------------------------------- Spots and world points (Unity only)

        /// <summary>A spot as a world point: its eighth on each axis (UWUnits.SubTileToWorldAxis) at
        /// its zpos.</summary>
        public static Vector3 PointOf(UWSpot spot)
        {
            return new Vector3(UWUnits.SubTileToWorldAxis(spot.Tile.X, spot.FineX), UWUnits.ZPosToWorld(spot.ZPos),
                UWUnits.SubTileToWorldAxis(spot.Tile.Y, spot.FineY));
        }
    }
}
