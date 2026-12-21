using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The world part of a session (UWGameSession.World; cleanup step 2.7, 2026-10-14): the nine
	/// levels with their automaps and animation lists, LEV.ARK as it was last read or written, the
	/// map notes, where the game was loaded from, and the level the player is on - which is also the
	/// level whose static slots the carried objects take (UWCarriedSlots.Level forwards here).
	///
	/// Since step 2.9 (the same day) the levels, the raw LEV.ARK and the map notes live here instead
	/// of in DataImport; UWSaveCodec fills them on loading and writes them back on saving.
	/// </summary>
	public sealed class UWSessionWorld
	{
		private readonly UWGameSession mOSession;

		/// <summary>A world without a session (a check of the bodies or the creatures alone): its edit knows no player.</summary>
		public UWSessionWorld()
		{
		}

		/// <summary>The world of a session (UWGameSession.World): its edit asks the session's player.</summary>
		public UWSessionWorld(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The game keeps map notes for this many levels (UWLevArkLayout) - the first game's 99,
		/// which hold the second game's 80 too.</summary>
		public const int MapNoteLevelCount = UWLevArkFile.Uw1MapNoteLevelCount;

		/// <summary>The creatures in the world, in the tick's order and by index (cleanup plan 2, phase D step W2) - what the
		/// scene kept as UWCritter.Active until then.</summary>
		public UWLevelActors Actors { get; } = new UWLevelActors();

		/// <summary>The bodies of the things of the level in play, by their object (cleanup plan 2, phase D step W8) - a
		/// creature's is its actor's.</summary>
		public UWBodies Bodies { get; } = new UWBodies();

		/// <summary>The doors and portcullises of the level in play, in the order the level build made them (cleanup plan
		/// 2, phase D step W9).</summary>
		public UWDoorActors Doors { get; } = new UWDoorActors();

		/// <summary>THE MOTION CORES (cleanup plan 2, phase G step G-f3b, 2026-12-19; UWMotionHost's until then): the mobile world,
		/// the flights' motion, the missiles, the creatures' motion, route and traverse. Made by the level build once the data
		/// is there (MakeMotion), kept while the scene's world is (DropMotion); null before.</summary>
		public UWSessionMotion Motion { get; private set; }

		/// <summary>The motion goes with the scene's world (the level object's motion host was the scene's until G-f3b): its
		/// flights' list, transient indices and plates' record start afresh with the next scene's build.</summary>
		public void DropMotion()
		{
			Motion = null;
		}

		/// <summary>The level build's motion (its first build, or new data): the same while the data is.</summary>
		public UWSessionMotion MakeMotion(UWGameSession pOSession, DataImport pOData)
		{
			if (pOData != null && (Motion == null || Motion.Data != pOData))
				Motion = new UWSessionMotion(pOSession, pOData);

			return Motion;
		}

		/// <summary>THE LEVEL IS BUILT (cleanup plan 2, phase G step G-f1d, 2026-12-18): set by the level build once the
		/// level's creatures, bodies and doors are made, cleared when the session ends. What places things into the world asks
		/// it (UWLevelLoader.LevelPlacement and the spawn family) - the scene's root of the level's pictures stood for it until
		/// then.</summary>
		public bool IsLevelBuilt { get; set; }

		/// <summary>Where things put into the current level lie (PlacementOf the current level). The core's own deaths
		/// leave their remains through it (UWCreatureNoView), asking IsLevelBuilt first. Set by the level build until
		/// phase G step G-f3c-1.</summary>
		public UWWorldPlacement Placement => PlacementOf(CurrentLevel, Data);

		// ------------------------------------------------- The level's data, edit and placement (G-f3c-1)

		/// <summary>THE GAME'S DATA (cleanup plan 2, phase G step G-f3c-1, 2026-12-19): set when DataImport loads the game
		/// into this session (DataImport.LoadGame) and by every level build; null in a session without data. The tile
		/// questions, the world edit and the core world read it - the level loader's until then.</summary>
		public DataImport Data { get; set; }

		/// <summary>The scene's seat of the world (IUWWorldScene: UWWorld), handed in by the level build; null without a
		/// scene.</summary>
		public IUWWorldScene Scene { get; set; }

		/// <summary>THE LINES WITHOUT A SCENE (cleanup plan 2 G-f4c-2, 2026-12-20): where the world's, the traps' and the
		/// night's lines go while no scene is seated - the facade's line list in a run without Unity (UWGameFacade); null:
		/// they are dropped, as before. A scene's presentation always wins.</summary>
		public IUWPresentation Lines { get; set; }

		private UWSessionDeathSeat mODeathSeat;

		/// <summary>THE DEATH'S SEAT WITHOUT A SCENE (G-f4c-2): the session's rows of player_is_dead without pictures
		/// (UWSessionDeathSeat), taken by the death's step when no scene is seated - until then the death waited.</summary>
		public IUWDeathSeat OwnDeathSeat => mODeathSeat ?? (mODeathSeat = new UWSessionDeathSeat(mOSession));

		private UWTileQueries mOQueries;

		private DataImport mOQueriesData;

		private UWWorldEdit mOEdit;

		private UWWorldPlacement mOPlacement;

		/// <summary>The engine-free tile questions over a level with the data (UWTileQueries), made anew when the level or
		/// the data change - the level loader's cache until G-f3c-1, whose getter now asks here with its own level.</summary>
		public UWTileQueries QueriesOf(UWLevel pOLevel, DataImport pOData)
		{
			if (mOQueries == null || mOQueries.Level != pOLevel || mOQueriesData != pOData)
			{
				mOQueries = new UWTileQueries(pOLevel, pOData);
				mOQueriesData = pOData;
			}

			return mOQueries;
		}

		/// <summary>The tile questions of the current level.</summary>
		public UWTileQueries Queries => QueriesOf(CurrentLevel, Data);

		/// <summary>
		/// THE ONE PLACE WHERE THE LEVEL'S OBJECT LISTS CHANGE (UWWorldEdit), made anew with the tile questions; the
		/// session's since G-f3c-1, the level loader's until then. Its rows are the session's: the carried objects from the
		/// player's inventory, the player's tile from his motion (off the map before he has one: decision D151 (a); the
		/// loader fell back on its eye's object), the log, the put-down into water (the second game's splash through the
		/// seat, then the djinn's oil); the bodies, the creatures and the doors are this world's. EditMade tells the scene to
		/// attach its pictures.
		/// </summary>
		public UWWorldEdit EditOf(UWLevel pOLevel, DataImport pOData)
		{
			UWTileQueries lOQueries = QueriesOf(pOLevel, pOData);

			if (mOEdit == null || mOEdit.Queries != lOQueries)
			{
				mOEdit = new UWWorldEdit(lOQueries)
				{
					CarriedObjectCount = CarriedObjectCount,
					CarriedRoots = fCarriedRoots,
					PlayerTile = PlayerTile,
					Log = UWLog.Info,
					PutInWater = fPutInWater,
					Bodies = Bodies,
					Actors = Actors,
					Doors = Doors
				};
			}

			return mOEdit;
		}

		/// <summary>The world edit of the current level.</summary>
		public UWWorldEdit Edit => EditOf(CurrentLevel, Data);

		/// <summary>Where things put into a level lie (UWWorldPlacement), made with its edit; its fit tests ask the seat's
		/// motion world (made with the scene's pictures), or this session's motion without a seat.</summary>
		public UWWorldPlacement PlacementOf(UWLevel pOLevel, DataImport pOData)
		{
			UWWorldEdit lOEdit = EditOf(pOLevel, pOData);

			if (mOPlacement == null || mOPlacement.Edit != lOEdit)
				mOPlacement = new UWWorldPlacement(lOEdit) { MotionWorld = fPlacementMotion };

			return mOPlacement;
		}

		private IUWMotionWorld fPlacementMotion()
		{
			return Scene != null ? Scene.PlacementMotion() : MakeMotion(mOSession, Data);
		}

		private UWInventoryModel fCarried => mOSession != null ? mOSession.PlayerState.Inventory : null;

		/// <summary>How many objects the player carries (UWObjectLimitRules.CountObjects over his inventory's roots), 0
		/// without one: the edit's culling and the level change's arrival.</summary>
		public int CarriedObjectCount()
		{
			return UWObjectLimitRules.CountObjects(fCarriedRoots());
		}

		private IEnumerable<UWObject> fCarriedRoots()
		{
			UWInventoryModel lOModel = fCarried;
			List<UWObject> lORoots = new List<UWObject>();

			if (lOModel == null)
				return lORoots;

			lORoots.AddRange(lOModel.EquipSlots);
			lORoots.AddRange(lOModel.Backpack);
			lORoots.Add(lOModel.CursorItem);

			return lORoots;
		}

		/// <summary>The player's tile, the centre of the culling: the motion core's (decision D21); off the map without one.</summary>
		public UWTilePos PlayerTile()
		{
			UWPlayerMotion lOMotion = mOSession != null ? mOSession.PlayerState.Motion : null;

			return lOMotion != null ? new UWTilePos(lOMotion.TileX, lOMotion.TileY) : new UWTilePos(-100, -100);
		}

		/// <summary>obj_deal's water for an object put down there: the second game's splash (UW1 has none, per user
		/// 2026-09-20 and OBJPHYS.C), then do_filanium (UWDjinnRulesUw2.OilInWater), before the water decides.</summary>
		private void fPutInWater(UWObject pOObject, int piTileX, int piTileY)
		{
			if (mOSession == null)
				return;

			if (Scene != null && mOSession.Game.Motion.PutDownSplashes)
				Scene.ShowSplash(pOObject, piTileX, piTileY);

			UWPlayerFile lOFile = mOSession.PlayerState.Record.FileUw2;

			UWDjinnRulesUw2.OilInWater(pOObject, lOFile != null && mOEdit != null ? mOEdit.Level : null, piTileX, piTileY, lOFile,
				Scene != null ? Scene.ScrollPresentation : null);
		}

		private UWLevelWorld mOLevelWorld;

		private IUWWorld mIWorldForChecks;

		/// <summary>THE CORE WORLD of this session (UWLevelWorld, G-f3c-1): IUWWorld from the session, the scene's UWWorld
		/// forwarding to it.</summary>
		public UWLevelWorld OwnWorld => mOLevelWorld ?? (mOLevelWorld = new UWLevelWorld(mOSession, this));

		private UWSessionTraps mOTraps;

		/// <summary>THE TRAPS' HOSTS of this session (UWSessionTraps, G-f4b): every firing's host made from the session, the
		/// scene adding the pictures and sounds; the scene's UWTriggerSystem made them until then.</summary>
		public UWSessionTraps Traps => mOTraps ?? (mOTraps = new UWSessionTraps(mOSession));

		private UWSessionTravelSeat mOTravelSeat;

		private IUWTravelSeat mITravelSeatForChecks;

		private UWSessionSleepSeat mOSleepSeat;

		/// <summary>THE NIGHT'S SEAT of this session (UWSessionSleepSeat, G-f4c-1): the scene's UWSleepSeat until then.</summary>
		public IUWSleepSeat SleepSeat => mOSleepSeat ?? (mOSleepSeat = new UWSessionSleepSeat(mOSession));

		/// <summary>THE TRAVEL'S SEAT of this session (UWSessionTravelSeat, G-f4b): the level loader until then; or the one a
		/// check put in its place (UseTravelSeatForChecks).</summary>
		public IUWTravelSeat TravelSeat => mITravelSeatForChecks ?? mOTravelSeat ?? (mOTravelSeat = new UWSessionTravelSeat(mOSession));

		/// <summary>A check's own travel seat in place of the session's (null: the session's again).</summary>
		public void UseTravelSeatForChecks(IUWTravelSeat pISeat)
		{
			mITravelSeatForChecks = pISeat;
		}

		private UWLevelCreatures mOCreatures;

		/// <summary>THE CORE CREATURES' WORLD of this session (UWLevelCreatures, G-f3c-2): ICreatureWorld from the session,
		/// handed to every actor at the level build; the scene's UWCreatureWorld is its seat.</summary>
		public UWLevelCreatures Creatures => mOCreatures ?? (mOCreatures = new UWLevelCreatures(mOSession, this));

		/// <summary>The world the session's rules ask (the game tick, the movement, the terrain, the motion): the core
		/// world once a level is entered (null before), or the one a check put in its place (UseWorldForChecks). The game
		/// tick's host answered it until G-f3c-1 (IUWTickHost.World: the scene's UWWorld).</summary>
		public IUWWorld LevelWorld => mIWorldForChecks ?? (CurrentLevel != null ? OwnWorld : null);

		/// <summary>A self-check's own world in place of the core world (its fakes); null gives the core world back.</summary>
		public void UseWorldForChecks(IUWWorld pIWorld)
		{
			mIWorldForChecks = pIWorld;
		}

		/// <summary>What hides the picture of an invisible thing put down (the spill's unseen things); null without pictures.</summary>
		public System.Action<UWObject> Unseen { get; set; }

		/// <summary>The level the player is on - set by the level loader whenever it builds one (EnterLevel); null before
		/// the first build (the main menu has none).</summary>
		public UWLevel CurrentLevel { get; set; }

		/// <summary>The current level's index, zero-based; -1 before the first build. THE SESSION'S SINCE G-f3a (cleanup plan 2,
		/// 2026-12-18; the game tick read the loader's until then): the Void's step, the motion's level number, the terrain's
		/// map and dungeon level read it.</summary>
		public int LevelIndex { get; set; } = -1;

		/// <summary>The level build puts the player on a level: its index and its data (EnterLevel at every build).</summary>
		public void EnterLevel(int piIndex, UWLevel pOLevel)
		{
			LevelIndex = piIndex;
			CurrentLevel = pOLevel;
		}

		/// <summary>EnterLevel with the game's data (Data), which a null leaves as it is.</summary>
		public void EnterLevel(int piIndex, UWLevel pOLevel, DataImport pOData)
		{
			EnterLevel(piIndex, pOLevel);

			if (pOData != null)
				Data = pOData;
		}

		/// <summary>THE DOORS' HOST (cleanup plan 2 G-f4a, 2026-12-20; the scene's UWDoorHost until then): the session's level,
		/// the trap and open trigger through the game's SetOff, the motion's closed-door test.</summary>
		public IUWDoorHost DoorHost => mIDoorHost ?? (mIDoorHost = new UWSessionDoorHost(mOSession));

		private IUWDoorHost mIDoorHost;

		/// <summary>THE CROWN OF MAZE NAVIGATION WORN (UWMazeNavigation; the loader's until G-f4a): set at every status pass.</summary>
		public bool MazeNavigationWanted { get; private set; }

		/// <summary>Whether the maze level's tiles are recoloured now.</summary>
		private bool mbMazeNavigationApplied;

		/// <summary>The crown worn or taken off: true when the maze level's tiles changed (its geometry is to be drawn anew).</summary>
		public bool WantMazeNavigation(bool pbOn)
		{
			if (pbOn == MazeNavigationWanted)
				return false;

			MazeNavigationWanted = pbOn;

			return FollowMazeNavigation();
		}

		/// <summary>
		/// The maze level's tiles brought into the wanted state: recoloured only while the crown is worn on that level; any
		/// other level entered resets them, so they are not wrongly recoloured on the next visit. True when they changed.
		/// </summary>
		public bool FollowMazeNavigation()
		{
			if (Data == null || Data.Levels == null || UWMazeNavigation.LevelIndex >= Data.Levels.Count)
				return false;

			bool lbWanted = MazeNavigationWanted && LevelIndex == UWMazeNavigation.LevelIndex;

			if (lbWanted == mbMazeNavigationApplied)
				return false;

			UWMazeNavigation.Apply(Data.Levels[UWMazeNavigation.LevelIndex], lbWanted);
			mbMazeNavigationApplied = lbWanted;

			return true;
		}

		/// <summary>THE FIRST GAME'S WORLD IS BUILT (G-f3a; the loader's HasWorld until then, which forwards here): set by its
		/// front end when a game starts, cleared in the main menu, at a switch to the other game and when the scene goes.
		/// The first game's victory and death wait for it.</summary>
		public bool HasWorld { get; set; }

		/// <summary>A session of the second game runs with its world (G-f3a; UWGameStartUw2.IsRunning until then, which
		/// forwards here): set by its front end, cleared at every start of a scene before the game's own start.</summary>
		public bool IsSecondGameRunning { get; set; }

		/// <summary>A world of either game runs (UWGameRun.IsWorldRunning): the terrain's band sweeps only then.</summary>
		public bool IsRunning => HasWorld || IsSecondGameRunning;

		/// <summary>The levels, tiles and objects, as the game changes them: the first game's nine; the
		/// second game's 80, null where LEV.ARK has no map block (UW2 plan phase 2 step 2).</summary>
		public List<UWLevel> Levels { get; internal set; }

		/// <summary>LEV.ARK's blocks: what the levels, automaps and notes are read from and what a save writes into,
		/// in both games (the second game's from the start, the first game's since cleanup plan 2 step W13b). A
		/// block the model does not know stays in it as read.</summary>
		public UWArk Ark { get; internal set; }

		/// <summary>LEV.ARK's bytes as last read or written.</summary>
		public byte[] RawLevelData { get; internal set; }

		/// <summary>Folder of the loaded save game, or empty for a fresh world from the data folder.</summary>
		public string SavegamePath { get; internal set; }

		/// <summary>Whether the world comes from a save game.</summary>
		public bool IsSavegame => !string.IsNullOrEmpty(SavegamePath);

		/// <summary>The second game's schedules in play (UWScheduleBookUw2.Of loads them from the save's or the data's
		/// SCD.ARK the first time they are needed; a save writes them back). Null in the first game.</summary>
		public UWScheduleBookUw2 Schedules { get; internal set; }

		private readonly List<UWLevel.MapNote>[] mOMapNotes = new List<UWLevel.MapNote>[MapNoteLevelCount];

		/// <summary>The notes of one map page (0-based), null beyond the pages the game keeps. The
		/// list itself - changes are saved with the world.</summary>
		public List<UWLevel.MapNote> GetMapNotes(int piLevelIndex)
		{
			return piLevelIndex >= 0 && piLevelIndex < MapNoteLevelCount
				? mOMapNotes[piLevelIndex]
				: null;
		}

		internal void SetMapNotes(int piLevelIndex, List<UWLevel.MapNote> pONotes)
		{
			mOMapNotes[piLevelIndex] = pONotes;
		}
	}
}
