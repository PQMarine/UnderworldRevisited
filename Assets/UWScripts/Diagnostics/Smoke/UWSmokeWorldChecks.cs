using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE SCENE AGAINST THE CORE'S LISTS: the pictures, the bodies and the creatures the scene shows are those the core keeps, each
    /// under its own slot and index. Every check answers null when it holds, else the first thing that differs.
    /// </summary>
    internal sealed class UWSmokeWorldChecks
    {
        private readonly UWSceneObjects _scene;

        public UWSmokeWorldChecks(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWLevelWorld Core => _scene.Session.World.OwnWorld;

        /// <summary>
        /// THE GUARD FOR THE SLOT TABLES: the pictures' registry and the things' bodies are kept by the slot
        /// of their object in the level's list. For every object in the level's tile lists that has a picture: the picture is
        /// that object's own, it is kept under the slot the object holds (a lying object always has one), and the slot's
        /// number finds the same picture - the way IUWWorld's presentation members go. A lying thing's body likewise. Null
        /// when so, else the first that differs; the counts say how many are kept and how many of them by reference for want
        /// of a slot (what flies, an effect).
        /// </summary>
        public string SlotTables(out int pictures, out int picturesWithoutSlot, out int bodies, out int bodiesWithoutSlot)
        {
            UWWorldView view = _scene.Pictures;
            UWBodies bodyTable = _scene.Session.World.Bodies;

            pictures = view != null ? view.BySlotCount + view.WithoutSlotCount : 0;
            picturesWithoutSlot = view != null ? view.WithoutSlotCount : 0;
            bodies = bodyTable != null ? bodyTable.Count : 0;
            bodiesWithoutSlot = bodyTable != null ? bodyTable.WithoutSlot : 0;

            if (view == null || bodyTable == null)
                return "no view or no bodies";

            UWLevel level = Core.Level;

            if (level == null || level.TileData == null)
                return "no level";

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj == null)
                        continue;

                    string which = "0x" + obj.ID.ToString("X") + " on " + obj.TileX + "/" + obj.TileY;
                    int index = level.ObjectIndexOf(obj);

                    if (view.TryGetEntity(obj, out UWEntityInfo entity) && entity != null)
                    {
                        if (!ReferenceEquals(entity.ObjectData, obj))
                            return "the object " + which + " finds another object's picture";

                        if (!view.IsKeptBySlot(obj))
                            return "the picture of the object " + which + " is not kept under its slot (index " + index + ")";

                        if (!view.TryGetEntityAt(index, out UWEntityInfo byIndex) || !ReferenceEquals(byIndex, entity))
                            return "the index " + index + " of the object " + which + " does not find its picture";
                    }

                    if (!(obj is UWNpc) && bodyTable.Of(obj, null, level) != null && !bodyTable.IsKeptBySlot(obj, level))
                        return "the body of the thing " + which + " is not kept under its slot (index " + index + ")";
                }
            }

            return null;
        }

        /// <summary>
        /// THE LIST HOLDS THE SCENE: every creature of the scene showing a living actor - a hidden one
        /// too - is in the core's list once, every entry's view is a creature showing that actor or the core's own (no
        /// picture), and every index answers its own. Null when so, else what differs.
        /// </summary>
        public string CoreActors()
        {
            UWLevelActors core = _scene.Session.World.Actors;

            if (core == null)
                return "no session";

            int scene = 0;

            foreach (UWCritter critter in UnityEngine.Object.FindObjectsByType<UWCritter>())
            {
                if (critter == null || critter.Actor == null || critter.Actor.View != critter
                    || critter.Actor.IsRemoved && critter.Actor.Joined == null)
                    continue;

                scene++;

                if (!core.Contains(critter.Actor))
                    return "index " + critter.Index + " is in the scene but not in the core's list";
            }

            int pictured = 0;

            for (int at = 0; at < core.Count; at++)
                if (core.Active[at].HasPicture)
                    pictured++;

            if (scene != pictured)
                return "the scene has " + scene + " creatures with an actor, the core list " + pictured + " with a picture";

            for (int at = 0; at < core.Count; at++)
            {
                UWCreatureActor actor = core.Active[at];
                UWCritter view = actor.View as UWCritter;

                if (actor.HasPicture && (view == null || view.Actor != actor))
                    return "place " + at + " (index " + actor.Index + ") has no live view showing it";

                if (actor.Index > UWCritter.PlayerIndex && core.AtIndex(actor.Index) == null)
                    return "index " + actor.Index + " answers nothing";

                // Its index is its object's place in the level's master list (made once, when the actor is made).
                UWLevel level = _scene.Session.World.CurrentLevel;

                if (actor.HasOwnData && level != null && level.Masterlist.IndexOf(actor.Npc) != actor.Index)
                    return "index " + actor.Index + " (0x" + actor.Npc.ID.ToString("X") + ") is at " + level.Masterlist.IndexOf(actor.Npc)
                        + " in the master list";
            }

            return null;
        }

        /// <summary>
        /// THE INDEX FINDS THE CREATURE ITS PICTURE FOUND: for every creature object in the level's
        /// tile lists, the actor behind its index (UWWorldCreatures.ActorAt - what the creature members act on) is the one behind
        /// its picture (object -> entity -> UWCritter -> actor), none where there was none. Null when so, else the first that
        /// differs; creatures counts the creature objects looked at.
        /// </summary>
        public string CreaturesByIndex(out int creatures)
        {
            UWLevel level = Core.Level;

            creatures = 0;

            if (level == null || level.TileData == null)
                return "no level";

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (!(obj is UWNpc))
                        continue;

                    UWEntityInfo entity = _scene.PictureOf(obj);
                    UWCritter critter = entity != null ? entity.GetComponentInParent<UWCritter>() : null;
                    UWCreatureActor byPicture = critter != null ? critter.Actor : null;
                    int index = level.CreatureIndexOf(obj);

                    creatures++;

                    if (Core.Creatures.ActorAt(index) != byPicture)
                        return "the creature 0x" + obj.ID.ToString("X") + " on " + obj.TileX + "/" + obj.TileY + " (index " + index
                            + ") has " + (byPicture != null ? "an actor" : "no actor") + " by its picture and "
                            + (Core.Creatures.ActorAt(index) != null ? "another" : "none") + " by its index";
                }
            }

            return null;
        }
    }
}
