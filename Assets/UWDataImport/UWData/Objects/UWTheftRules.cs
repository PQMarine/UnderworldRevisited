#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE THEFT, ONCE FOR BOTH GAMES: the original's player_grabbed
    /// (critter/CRITTIME.C in both games) - every creature of the owner's race around the stolen thing that minds it and
    /// sees it loses one step of goodwill and says so by its new attitude (critter_get_told); afterwards the thing belongs
    /// to nobody while owner &amp; 0x1F is within the game's limit, and the second game clears a container's contents too
    /// (clear_owner). player_did_bad and the trespass hand it the PLAYER as the stolen thing: seen at his spot, nothing
    /// cleared.
    ///
    /// WHERE THEY LOOK: at the thing itself - its eighth on its tile and its zpos plus COMOBJ height plus 12
    /// (UWCritterRules.GetTheftSightZ); the player at his floor spot with the adventurer's height. WHO MINDS IT:
    /// UWCritterRules.MindsTheft (the race, bit 5 and the locked attitude, the first game's knights). THE AREA: seven
    /// tiles back and eight forward (UWCritterRules.TheftAreaBack/Forward), the first game's trespass its own lopsided one.
    ///
    /// The search is over the session's actors (UWLevelActors.FindActors).
    /// </summary>
    public sealed class UWTheftRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TheftRules).</summary>
        public UWTheftRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// player_grabbed(thing, 0): a thing that can have an owner and has one, taken by the player. Returns how many were
        /// angered. say takes the lines (the first game's message scroll, the second game's).
        /// </summary>
        public int ThingGrabbed(UWObject obj, Action<string> say)
        {
            IUWWorld? world = _session.World.LevelWorld;
            DataImport? data = world != null ? world.Data : null;

            if (obj.Owner == 0 || !CanOwn(obj.ID))
                return 0;

            int owner = obj.Owner;
            UWCritterFacts game = _session.Game.Facts.Critter;
            int angered = Told(data, owner, new UWTilePos(obj.TileX, obj.TileY),
                UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward,
                (obj.TileX << 3) + obj.XPos, (obj.TileY << 3) + obj.YPos,
                UWCritterRules.GetTheftSightZ(obj.ZPos, Height(obj.ID)), say);

            // Whether anyone saw it or not; the top bits of the byte stay with the owner.
            if (UWCritterRules.ClearsOwnerAfterTheft(owner, game.TheftClearOwnerLimit))
                obj.Owner = 0;

            if (game.TheftClearsContents && obj.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                foreach (UWObject contained in obj.Contents)
                    if (CanOwn(contained.ID))
                        contained.Owner = 0;

            return angered;
        }

        /// <summary>player_did_bad(owner): the player is the stolen thing, seen at his spot within the theft's area (the
        /// second game's dump of a bag, the guarded book, an emptied barrel or chest, the trap's hack 5). Returns how many were
        /// angered.</summary>
        public int PlayerDidBad(int owner, Action<string> say)
        {
            return PlayerSeen(_session.World.LevelWorld, owner, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward, say);
        }

        /// <summary>
        /// player_grabbed with the player as the thing, in an area of the caller's: the first game's trespass trap hands its
        /// own lopsided area (UWTrapRules.FireTrespassTrap), the second game's did-bad the theft's. The player's spot is
        /// the cell the motion core stands in (the avatar's FloorSpot: (pos >> 5) &amp; 7 and the floor's zpos under it), the
        /// height the adventurer's while playing (127, height 23; slot 1 on disk holds 63 with height 0). Nowhere: nobody.
        /// The lines go to the world's presentation - a trap firing's world carries the firing's channel (the trespass, the
        /// second game's hack 5 and special deaths).
        /// </summary>
        public int PlayerSeen(IUWWorld world, int owner, int tilesBack, int tilesForward)
        {
            return world.Presentation != null
                ? PlayerSeen(world, owner, tilesBack, tilesForward, world.Presentation.AddMessage) : 0;
        }

        /// <summary>PlayerSeen with the lines to say.</summary>
        public int PlayerSeen(IUWWorld? world, int owner, int tilesBack, int tilesForward, Action<string> say)
        {
            UWSpot player = world != null ? world.Player.FloorSpot : UWSpot.Nowhere;

            if (owner == 0 || !player.IsOnMap)
                return 0;

            return Told(world != null ? world.Data : null, owner, player.Tile, tilesBack, tilesForward, player.EighthsX, player.EighthsY,
                UWCritterRules.GetTheftSightZ(player.ZPos, Height(UWObjectMechanics.AdventurerObjectId)), say);
        }

        /// <summary>critter_get_told over the area: every creature whose body's tile lies within tilesBack below and
        /// tilesForward above the centre on both axes, that minds the owner and sees the point, loses goodwill and says so
        /// by its new attitude (UWItemMessages.Angered with the game's line base). The order is the actors' list.</summary>
        private int Told(DataImport? data, int owner, UWTilePos centre, int tilesBack, int tilesForward,
            int seenX8, int seenY8, int seenZ, Action<string> say)
        {
            UWLevelActors actors = _session.World.Actors;

            if (owner == 0 || data == null)
                return 0;

            int knightQuest = _session.Game.Facts.Critter.KnightsForgiveTheft ? _session.Quests.Get(UWCritterRules.TheftKnightQuest) : 0;
            List<UWCreatureActor> found = new List<UWCreatureActor>();

            actors.FindActors(UWTileArea.Around(centre, tilesBack, tilesForward, UWCreatureTile.Body), UWCreatureFilter.HasObject, found);

            int angered = 0;

            foreach (UWCreatureActor actor in found)
            {
                int id = actor.Npc.ID;

                if (!UWCritterRules.MindsTheft(owner, Race(id), actor.IsAttitudeLocked, knightQuest))
                    continue;

                // Only whoever actually SEES it: the area is the coarse pre-selection, as in the original.
                if (!actor.CanSeeTheftAt(seenX8, seenY8, seenZ))
                    continue;

                int attitude = actor.Anger();

                if (attitude < 0)
                    continue;

                angered++;

                // "a goblin is angered by your action." - the name as the scroll prints it.
                say(_session.Texts.Items.Angered(id, attitude, data.GameData.Profile.Facts.Texts.TheftMessageBase));
            }

            return angered;
        }

        /// <summary>COMOBJ's can_own.</summary>
        private bool CanOwn(int objectId)
        {
            return _session.Data != null
                && _session.Data.CommonObjectProperties.TryGet(objectId, out UWCommonObjectProperties.Entry entry) && entry.CanHaveOwner;
        }

        /// <summary>An object's height from COMOBJ.DAT, 0 if unknown.</summary>
        private int Height(int objectId)
        {
            return _session.Data != null
                && _session.Data.CommonObjectProperties.TryGet(objectId, out UWCommonObjectProperties.Entry entry) ? entry.Height : 0;
        }

        /// <summary>A creature's race, the critter table's general type (byte 9); -1 unknown.</summary>
        private int Race(int objectId)
        {
            return _session.Data?.ObjectClassProperties != null && _session.Data.ObjectClassProperties.TryGetCritter(objectId, out UWObjectClassProperties.Critter critter)
                ? critter.GenericNameIndex
                : -1;
        }
    }
}
