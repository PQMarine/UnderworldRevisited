#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE WORLD'S THINGS: what of a thing in the world is a picture's or a sound's - hidden and shown, drawn
    /// again, an effect at it, the splash, what a blast shows. Each game's front end is
    /// one. Without a port the rules run on and nothing is shown.
    /// </summary>
    public interface IUWWorldPort
    {
        /// <summary>The picture of a thing or a creature shown or hidden; the invisible bit is the core's
        /// (IUWWorldObjects.SetHidden).</summary>
        void ShowHidden(UWObject obj, bool hidden);

        /// <summary>The object's picture built again from its look; for a thing without a picture in the world the
        /// pack drawn again. False when neither was there to draw.</summary>
        bool Redraw(UWObject obj);

        /// <summary>An effect's picture at the centre of an object's picture: put_effect on an object whose kind has no
        /// numbers in COMOBJ.</summary>
        void ShowEffectAtPicture(UWObject obj, int effectObjectId, float seconds);

        /// <summary>The water's splash where a thing was put down (the second game's; UWMotionFacts.PutDownSplashes decides
        /// before).</summary>
        void ShowSplash(UWObject obj, int tileX, int tileY);

        /// <summary>OpenDoor's sound where a bodiless door a blast broke stands (0x14 a portcullis, 0xB any other).</summary>
        void PlayDoorBurst(UWObject door, UWTilePos tile);

        /// <summary>The smoke over a burnt thing where it lay, for seconds (drawn by the rule).</summary>
        void ShowSmoke(UWObject obj, UWTilePos tile, float seconds);

        /// <summary>A thing the world could not remove from its lists: its data forgotten and its picture gone.</summary>
        void DropPicture(UWObject obj);
    }

    /// <summary>
    /// THE CORE WORLD: IUWWorld from the session alone - its level, its data, its tile questions, its player and his
    /// travel, its doors; the objects, the creatures and the blows are parts of their own (UWWorldObjects,
    /// UWWorldCreatures, UWWorldBlows). What a member shows goes through the port (IUWWorldPort), nothing without one.
    ///
    /// THE LEVEL IS THE SESSION'S: the one the build entered (UWSessionWorld.EnterLevel).
    /// </summary>
    public sealed class UWLevelWorld : IUWWorld
    {
        private readonly UWGameSession _session;

        private readonly UWSessionWorld _world;

        private UWSessionAvatar? _player;

        private DoorList? _doors;

        /// <summary>A site's body that is missing (TargetOf in the scene): the site found none, so nothing is looked up for
        /// it either - the blow falls on nothing, as the site's own call on a null body did.</summary>
        public static readonly object NoBody = new object();

        public UWLevelWorld(UWGameSession session, UWSessionWorld world)
        {
            _session = session;
            _world = world;
            Objects = new UWWorldObjects(session, world, this);
            Creatures = new UWWorldCreatures(session, world, this);
            Blows = new UWWorldBlows(session, world, this);
        }

        public DataImport? Data => _world.Data;

        public UWGameSession Session => _session;

        public UWLevel? Level => _world.CurrentLevel;

        /// <summary>The level entered, 0 before the first.</summary>
        public int LevelIndex => _world.LevelIndex < 0 ? 0 : _world.LevelIndex;

        public int LevelCount => Data != null && Data.Session.World.Levels != null ? Data.Session.World.Levels.Count : 0;

        public UWTileQueries Tiles => _world.Queries;

        /// <summary>The session's (UWSessionPresentation).</summary>
        public IUWPresentation Presentation => _session.Presentation;

        /// <summary>The player as the rules see him: the session's avatar (UWSessionAvatar), leaving the fight.</summary>
        public IUWPlayerAvatar Player => _player ?? (_player = new UWSessionAvatar(_session, LeaveFight));

        /// <summary>The avatar's LeaveCombatMode (the golem's stand-down): with the weapon drawn the command goes back to
        /// none; the second game's walking music comes back whatever plays, the first game's only for the armed
        /// theme.</summary>
        private void LeaveFight()
        {
            _session.Command.LeaveFight(_session.Game.Facts.Combat.StepAttack ? UWFightChange.PutAway : UWFightChange.Sheathed);
        }

        /// <summary>The player's move to another place: the session's travel with the seat carrying it out. False without the
        /// data.</summary>
        public bool Travel(UWTravelTarget target)
        {
            IUWTravelSeat seat = _world.TravelSeat;

            if (Data == null)
                return false;

            UWLevelTravel travel = _session.Travel;

            if (!travel.Request(target, seat))
                return false;

            if (target.AtOnce && travel.TakePending(out UWTravelTarget now))
                travel.Carry(now, seat);

            return true;
        }

        public IUWDoors Doors => _doors ?? (_doors = new DoorList(_world));

        private sealed class DoorList : IUWDoors
        {
            private readonly UWSessionWorld _world;

            public DoorList(UWSessionWorld world)
            {
                _world = world;
            }

            public IReadOnlyList<UWLevelDoor> All => _world.Doors.All;

            public UWLevelDoor? Find(UWObject doorData)
            {
                return _world.Doors.Find(doorData);
            }

            public void RunFrames(int frames)
            {
                _world.Doors.RunFrames(frames);
            }

            public bool Quiet
            {
                get => _world.Doors.Quiet;
                set => _world.Doors.Quiet = value;
            }
        }

        /// <summary>The level's objects.</summary>
        public UWWorldObjects Objects { get; }

        IUWWorldObjects IUWWorld.Objects => Objects;

        /// <summary>The level's creatures.</summary>
        public UWWorldCreatures Creatures { get; }

        IUWWorldCreatures IUWWorld.Creatures => Creatures;

        /// <summary>Where blows land in this world.</summary>
        public UWWorldBlows Blows { get; }

        IUWWorldBlows IUWWorld.Blows => Blows;

        /// <summary>
        /// THE SECOND GAME'S PRESSURE PLATES on a square (check_pplate): a thing coming to rest, picked up
        /// or put down at this height asks UWTrapRulesUw2.CheckPlates in this mode, through a trap host of the setter
        /// (UWSessionTraps). The callers decide the game.
        /// </summary>
        public bool CheckPlates(int tileX, int tileY, int zPos, int plateMode, UWTrapRules.Setter setter)
        {
            UWTile? tile = Level != null ? Level.GetTile(tileX, tileY) : null;
            IUWTrapHost? host = tile != null ? _world.Traps.IntoScroll(setter) : null;

            return host != null && _session.TrapRulesUw2.CheckPlates(tile, zPos, plateMode, host);
        }
    }
}
