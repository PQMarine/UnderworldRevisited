#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The world part of a session (UWGameSession.World): the nine
    /// levels with their automaps and animation lists, LEV.ARK as it was last read or written, the
    /// map notes, where the game was loaded from, and the level the player is on - which is also the
    /// level whose static slots the carried objects take (UWCarriedSlots).
    /// UWSaveCodec fills the levels, the raw LEV.ARK and the map notes on loading and writes them back on saving.
    /// </summary>
    public sealed class UWSessionWorld
    {
        private readonly UWGameSession _session;

        /// <summary>The world of a session (UWGameSession.World): its edit asks the session's player.</summary>
        public UWSessionWorld(UWGameSession session)
        {
            _session = session;
            Bodies = new UWBodies(session);
        }

        /// <summary>The game keeps map notes for this many levels (UWLevArkLayout) - the first game's 99,
        /// which hold the second game's 80 too.</summary>
        public const int MapNoteLevelCount = UWLevArkFile.Uw1MapNoteLevelCount;

        /// <summary>The creatures in the world, in the tick's order and by index.</summary>
        public UWLevelActors Actors { get; } = new UWLevelActors();

        /// <summary>The bodies of the things of the level in play, by their object - a
        /// creature's is its actor's.</summary>
        public UWBodies Bodies { get; }

        /// <summary>The doors and portcullises of the level in play, in the order the level build made them.</summary>
        public UWDoorActors Doors { get; } = new UWDoorActors();

        /// <summary>THE MOTION CORES: the mobile world,
        /// the flights' motion, the missiles, the creatures' motion, route and traverse. Made by the level build once the data
        /// is there (MakeMotion), kept while the scene's world is (DropMotion); null before.</summary>
        public UWSessionMotion? Motion { get; private set; }

        /// <summary>The motion goes with the scene's world: its
        /// flights' list, transient indices and plates' record start afresh with the next scene's build.</summary>
        public void DropMotion()
        {
            Motion = null;
        }

        /// <summary>The level build's motion (its first build, or new data): the same while the data is.</summary>
        [return: NotNullIfNotNull("data")]
        public UWSessionMotion? MakeMotion(DataImport? data)
        {
            if (data != null && (Motion == null || Motion.Data != data))
                Motion = new UWSessionMotion(_session, data);

            return Motion;
        }

        /// <summary>THE LEVEL IS BUILT: set by the level build once the
        /// level's creatures, bodies and doors are made, cleared when the session ends. What places things into the world asks
        /// it (BuiltPlacement).</summary>
        public bool IsLevelBuilt { get; set; }

        /// <summary>Where things put into the current level lie (PlacementOf the current level). The core's own deaths
        /// leave their remains through it (UWCreatureNoView), asking IsLevelBuilt first.</summary>
        public UWWorldPlacement Placement => PlacementOf(CurrentLevel, Data);

        /// <summary>Placement once the level is built, null before: nothing is put down into a level still being made.</summary>
        public UWWorldPlacement? BuiltPlacement => _placementForChecks
            ?? (CurrentLevel != null && IsLevelBuilt ? Placement : null);

        private UWWorldPlacement? _placementForChecks;

        /// <summary>A check's own placement in place of the built level's; null gives it back.</summary>
        public void UsePlacementForChecks(UWWorldPlacement? placement)
        {
            _placementForChecks = placement;
        }

        // ------------------------------------------------- The level's data, edit and placement

        /// <summary>THE GAME'S DATA: set when DataImport loads the game
        /// into this session (DataImport.LoadGame) and by every level build; null in a session without data. The tile
        /// questions, the world edit and the core world read it.</summary>
        public DataImport? Data { get; set; }

        private UWSessionDeathSeat? _deathSeat;

        /// <summary>THE DEATH'S SEAT of this session (UWSessionDeathSeat): what player_is_dead's flow asks of the game.</summary>
        public IUWDeathSeat DeathSeat => _deathSeat ?? (_deathSeat = new UWSessionDeathSeat(_session));

        private UWTileQueries? _queries;

        private DataImport? _queriesData;

        private UWWorldEdit? _edit;

        private UWWorldPlacement? _placement;

        /// <summary>The engine-free tile questions over a level with the data (UWTileQueries), made anew when the level or
        /// the data change.</summary>
        public UWTileQueries QueriesOf(UWLevel? level, DataImport? data)
        {
            if (_queries == null || _queries.Level != level || _queriesData != data)
            {
                _queries = new UWTileQueries(level, data, _session);
                _queriesData = data;
            }

            return _queries;
        }

        /// <summary>The tile questions of the current level.</summary>
        public UWTileQueries Queries => QueriesOf(CurrentLevel, Data);

        /// <summary>
        /// THE ONE PLACE WHERE THE LEVEL'S OBJECT LISTS CHANGE (UWWorldEdit), made anew with the tile questions.
        /// Its rows are the session's: the carried objects from the
        /// player's inventory, the player's tile from his motion (off the map before he has one), the log, the put-down into
        /// water (the second game's splash through the port, then the djinn's oil); the bodies, the creatures and the doors
        /// are this world's. EditMade tells the scene to attach its pictures.
        /// </summary>
        public UWWorldEdit EditOf(UWLevel? level, DataImport? data)
        {
            UWTileQueries queries = QueriesOf(level, data);

            if (_edit == null || _edit.Queries != queries)
            {
                _edit = new UWWorldEdit(queries)
                {
                    CarriedObjectCount = CarriedObjectCount,
                    CarriedRoots = CarriedRoots,
                    PlayerTile = PlayerTile,
                    Log = UWLog.Info,
                    PutInWater = PutInWater,
                    Bodies = Bodies,
                    Actors = Actors,
                    Doors = Doors
                };
            }

            return _edit;
        }

        /// <summary>The world edit of the current level.</summary>
        public UWWorldEdit Edit => EditOf(CurrentLevel, Data);

        /// <summary>Where things put into a level lie (UWWorldPlacement), made with its edit; its fit tests ask this session's
        /// motion.</summary>
        public UWWorldPlacement PlacementOf(UWLevel? level, DataImport? data)
        {
            UWWorldEdit edit = EditOf(level, data);

            if (_placement == null || _placement.Edit != edit)
                _placement = new UWWorldPlacement(edit) { MotionWorld = () => MakeMotion(Data) };

            return _placement;
        }

        private UWInventoryModel? Carried => _session.PlayerState.Inventory;

        /// <summary>How many objects the player carries (UWObjectLimitRules.CountObjects over his inventory's roots), 0
        /// without one: the edit's culling and the level change's arrival.</summary>
        public int CarriedObjectCount()
        {
            return UWObjectLimitRules.CountObjects(CarriedRoots());
        }

        private IEnumerable<UWObject?> CarriedRoots()
        {
            UWInventoryModel? model = Carried;
            List<UWObject?> roots = new List<UWObject?>();

            if (model == null)
                return roots;

            roots.AddRange(model.EquipSlots);
            roots.AddRange(model.Backpack);
            roots.Add(model.CursorItem);

            return roots;
        }

        /// <summary>The player's tile, the centre of the culling: the motion core's; off the map without one.</summary>
        public UWTilePos PlayerTile()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            return motion != null ? new UWTilePos(motion.TileX, motion.TileY) : new UWTilePos(-100, -100);
        }

        /// <summary>obj_deal's water for an object put down there: the second game's splash (UW1 has none, see OBJPHYS.C),
        /// then do_filanium (UWDjinnRulesUw2.OilInWater), before the water decides.</summary>
        private void PutInWater(UWObject item, int tileX, int tileY)
        {
            if (_session.Game.Facts.Motion.PutDownSplashes)
                _session.Ports.World?.ShowSplash(item, tileX, tileY);

            UWPlayerRecordUw2? file = _session.PlayerState.Record.FileUw2;

            _session.DjinnRulesUw2.OilInWater(item, file != null && _edit != null ? _edit.Level : null, tileX, tileY, file,
                _session.Presentation);
        }

        private UWLevelWorld? _levelWorld;

        private IUWWorld? _worldForChecks;

        /// <summary>THE CORE WORLD of this session (UWLevelWorld): IUWWorld from the session.</summary>
        public UWLevelWorld OwnWorld => _levelWorld ?? (_levelWorld = new UWLevelWorld(_session, this));

        private UWSessionTraps? _traps;

        /// <summary>THE TRAPS' HOSTS of this session (UWSessionTraps): every firing's host made from the session, the
        /// port adding the pictures and sounds.</summary>
        public UWSessionTraps Traps => _traps ?? (_traps = new UWSessionTraps(_session));

        private UWSessionTravelSeat? _travelSeat;

        private IUWTravelSeat? _travelSeatForChecks;

        private UWSessionSleepSeat? _sleepSeat;

        /// <summary>THE NIGHT'S SEAT of this session (UWSessionSleepSeat).</summary>
        public IUWSleepSeat SleepSeat => _sleepSeat ?? (_sleepSeat = new UWSessionSleepSeat(_session));

        /// <summary>THE TRAVEL'S SEAT of this session (UWSessionTravelSeat), or the one a
        /// check put in its place (UseTravelSeatForChecks).</summary>
        public IUWTravelSeat TravelSeat => _travelSeatForChecks ?? _travelSeat ?? (_travelSeat = new UWSessionTravelSeat(_session));

        /// <summary>A check's own travel seat in place of the session's (null: the session's again).</summary>
        public void UseTravelSeatForChecks(IUWTravelSeat seat)
        {
            _travelSeatForChecks = seat;
        }

        private UWLevelCreatures? _creatures;

        /// <summary>THE CORE CREATURES' WORLD of this session (UWLevelCreatures): ICreatureWorld from the session,
        /// handed to every actor at the level build.</summary>
        public UWLevelCreatures Creatures => _creatures ?? (_creatures = new UWLevelCreatures(_session, this));

        /// <summary>The world the session's rules ask (the game tick, the movement, the terrain, the motion): the core
        /// world once a level is entered (null before), or the one a check put in its place (UseWorldForChecks).</summary>
        public IUWWorld? LevelWorld => _worldForChecks ?? (CurrentLevel != null ? OwnWorld : null);

        /// <summary>A self-check's own world in place of the core world (its fakes); null gives the core world back.</summary>
        public void UseWorldForChecks(IUWWorld world)
        {
            _worldForChecks = world;
        }

        /// <summary>An invisible thing was put down (the spill's unseen things): its picture goes (do_obj skips ID_INVIS).</summary>
        public void HideUnseen(UWObject item)
        {
            _session.Ports.World?.ShowHidden(item, true);
        }

        /// <summary>The level the player is on - set whenever one is built (UWLevelBuild, EnterLevel); null before
        /// the first build (the main menu has none).</summary>
        public UWLevel? CurrentLevel { get; set; }

        /// <summary>The current level's index, zero-based; -1 before the first build. The Void's step, the motion's level
        /// number, the terrain's map and dungeon level read it.</summary>
        public int LevelIndex { get; set; } = -1;

        /// <summary>The level build puts the player on a level: its index and its data (EnterLevel at every build).</summary>
        public void EnterLevel(int index, UWLevel level)
        {
            LevelIndex = index;
            CurrentLevel = level;
        }

        /// <summary>EnterLevel with the game's data (Data), which a null leaves as it is.</summary>
        public void EnterLevel(int index, UWLevel level, DataImport data)
        {
            EnterLevel(index, level);

            if (data != null)
                Data = data;
        }

        /// <summary>THE DOORS' HOST: the session's level,
        /// the trap and open trigger through the game's SetOff, the motion's closed-door test.</summary>
        public IUWDoorHost DoorHost => _doorHost ?? (_doorHost = new UWSessionDoorHost(_session));

        private IUWDoorHost? _doorHost;

        /// <summary>THE CROWN OF MAZE NAVIGATION WORN (UWMazeNavigation): set at every status pass.</summary>
        public bool MazeNavigationWanted { get; private set; }

        /// <summary>Whether the maze level's tiles are recoloured now.</summary>
        private bool _mazeNavigationApplied;

        /// <summary>The crown worn or taken off: true when the maze level's tiles changed (its geometry is to be drawn anew).</summary>
        public bool WantMazeNavigation(bool on)
        {
            if (on == MazeNavigationWanted)
                return false;

            MazeNavigationWanted = on;

            return FollowMazeNavigation();
        }

        /// <summary>
        /// The maze level's tiles brought into the wanted state: recoloured only while the crown is worn on that level; any
        /// other level entered resets them, so they are not wrongly recoloured on the next visit. True when they changed.
        /// </summary>
        public bool FollowMazeNavigation()
        {
            if (Data == null || Data.Session.World.Levels == null || UWMazeNavigation.LevelIndex >= Data.Session.World.Levels.Count)
                return false;

            bool wanted = MazeNavigationWanted && LevelIndex == UWMazeNavigation.LevelIndex;

            if (wanted == _mazeNavigationApplied)
                return false;

            UWMazeNavigation.Apply(Data.Session.World.Levels[UWMazeNavigation.LevelIndex], wanted);
            _mazeNavigationApplied = wanted;

            return true;
        }

        /// <summary>THE FIRST GAME'S WORLD IS BUILT: set by its
        /// front end when a game starts, cleared in the main menu, at a switch to the other game and when the scene goes.
        /// The first game's victory and death wait for it.</summary>
        public bool HasWorld { get; set; }

        /// <summary>A session of the second game runs with its world: set by its front end, cleared at every start of a
        /// scene before the game's own start.</summary>
        public bool IsSecondGameRunning { get; set; }

        /// <summary>A world of either game runs (UWRunningGame.IsWorldRunning): the terrain's band sweeps only then.</summary>
        public bool IsRunning => HasWorld || IsSecondGameRunning;

        /// <summary>The levels, tiles and objects, as the game changes them: the first game's nine; the
        /// second game's 80, null where LEV.ARK has no map block (UW2 plan phase 2 step 2).</summary>
        public List<UWLevel?>? Levels { get; internal set; }

        /// <summary>LEV.ARK's blocks: what the levels, automaps and notes are read from and what a save writes into,
        /// in both games. A block the model does not know stays in it as read.</summary>
        public UWArk? Ark { get; internal set; }

        /// <summary>LEV.ARK's bytes as last read or written.</summary>
        public byte[]? RawLevelData { get; internal set; }

        /// <summary>Folder of the loaded save game, or empty for a fresh world from the data folder.</summary>
        public string? SavegamePath { get; internal set; }

        /// <summary>Whether the world comes from a save game.</summary>
        public bool IsSavegame => !string.IsNullOrEmpty(SavegamePath);

        /// <summary>
        /// From now on this folder counts as the loaded save game, e.g. after the first save of a newly
        /// created character that ran from the data folder. Afterwards everything saves
        /// and loads as if the game had been started from there.
        /// </summary>
        internal void AdoptSavegame(string savegamePath)
        {
            if (!string.IsNullOrEmpty(savegamePath) && System.IO.Directory.Exists(savegamePath))
                SavegamePath = savegamePath;
        }

        /// <summary>The second game's schedules in play (UWSessionSchedulesUw2.Book loads them from the save's or the data's
        /// SCD.ARK the first time they are needed; a save writes them back). Null in the first game.</summary>
        public UWScheduleBookUw2? Schedules { get; internal set; }

        private readonly List<UWLevel.MapNote>[] _mapNotes = new List<UWLevel.MapNote>[MapNoteLevelCount];

        /// <summary>The notes of one map page (0-based), null beyond the pages the game keeps. The
        /// list itself - changes are saved with the world.</summary>
        public List<UWLevel.MapNote>? GetMapNotes(int levelIndex)
        {
            return levelIndex >= 0 && levelIndex < MapNoteLevelCount
                ? _mapNotes[levelIndex]
                : null;
        }

        internal void SetMapNotes(int levelIndex, List<UWLevel.MapNote> notes)
        {
            _mapNotes[levelIndex] = notes;
        }
    }
}
