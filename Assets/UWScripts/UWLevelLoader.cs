using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;
using UnderworldRevisited;
using UnderworldRevisited.Build;

/// <summary>
/// Builds a level, keeps the loaded game data ready for the other components
/// and switches between levels.
///
/// Replaces the earlier construction, which created the complete architecture face by face
/// as individual GameObjects. The static geometry now either comes from a
/// baked prefab or is computed as chunk meshes; only the movable things
/// are still created individually.
/// </summary>
public class UWLevelLoader : MonoBehaviour, IUWTickLoop, IUWTravelScene, IUWLevelBuildSeat
{
    /// <summary>a_teleport trap. Carries the target level in ZPos and the target tile in Quality/Owner.</summary>
    public const int TeleportTrapId = UWTrapRules.TeleportTrapId;

    /// <summary>The move trigger, object 6-2-0. It is also the first of the
    /// triggers - a staircase carries exactly this one, linked to a teleport trap.
    /// </summary>
    public const int MoveTriggerId = UWObjectMechanics.MoveTriggerId;

    [Header("Level")]
    [SerializeField]
    [Tooltip("Level 1 to 9 of the Abyss, zero-based.")]
    private int miLevelIndex = 0;

    // In the original the a_create object trap rolls whether it creates anything at all (see
    // UWTriggerSystem). That is annoying for testing - four of the five generators on level 1
    // only hit in 20 to 50 percent of cases.
    [SerializeField]
    [Tooltip("Create object traps (a_create object trap) ALWAYS create, instead of rolling as in the original. Testing only.")]
    private bool mbAlwaysFireCreateObjectTraps;

    /// <summary>See mbAlwaysFireCreateObjectTraps - test switch, the original
    /// rolls.</summary>
    public bool AlwaysFireCreateObjectTraps
    {
        get { return mbAlwaysFireCreateObjectTraps; }
    }

    [SerializeField]
    [Tooltip("Start position of the player on the first load.")]
    private Vector3 mOPlayerStart = new Vector3(2020f, 230f, 128f);

    // The height of the start point no longer counts - the character is placed on the floor
    // (see UWSessionStart.Place). The fixed offset mfPlayerHeightOffset is gone as well.

    [SerializeField]
    [Tooltip("Baked object atlas. Leave empty and it is built at start.")]
    private UWObjectAtlas mOObjectAtlas;

    private Material mOModelSolidMaterial;

    private Material mOModelSolidFrontMaterial;

    private Material mOPortcullisMaterial;

    /// <summary>The material of the portcullis - like that of the model faces, only with
    /// inverted culling (see fCreateObjectMaterials).</summary>
    public Material PortcullisMaterial
    {
        get { return mOPortcullisMaterial; }
    }

    /// <summary>The material of the solid-colour model faces. The palette renderer recognises
    /// them by it - they carry their index at the vertex and need their own shader
    /// (see UWPaletteRenderPath).</summary>
    public Material ModelSolidMaterial
    {
        get { return mOModelSolidMaterial; }
    }

    /// <summary>The same for the solid-colour faces the original draws from one side only (UW3DModelLayering.FaceFronts):
    /// back faces culled. The palette renderer recognises it as well.</summary>
    public Material ModelSolidFrontMaterial
    {
        get { return mOModelSolidFrontMaterial; }
    }

    /// <summary>The object atlas, so that the palette renderer can get at its index
    /// version (see UWPaletteRenderPath).</summary>
    public UWObjectAtlas ObjectAtlas
    {
        get { return mOObjectAtlas; }
    }

    /// <summary>Like mOBillboardMaterial, but with alpha blending - for sprites with
    /// translucent pixels (see UWTransparencyTables).</summary>
    private Material mOTranslucentBillboardMaterial;

    [SerializeField]
    [Tooltip("Material for the dungeon geometry. Leave empty and it is created at start.")]
    private Material mODungeonMaterial;

    /// <summary>The material of floor, ceiling and walls - for UWRemasterRenderPath, which
    /// uses it to switch the relief on and off.</summary>
    public Material DungeonMaterial
    {
        get { return mODungeonMaterial; }
    }

    private Material mOBillboardMaterial;
    private Material mODecalMaterial;

    /// <summary>The light mode of a shader's shadow pass (Material.SetShaderPassEnabled).</summary>
    public const string ShadowCasterPass = "ShadowCaster";
    private Texture2DArray mOTextureArray;

    /// <summary>3D models interpreted from uw.exe (shrine/ankh, ...), see
    /// UW3DModelImport. Stays null if no .exe is found.</summary>
    private UW3DModelImport mO3DModels;

    private GameObject mOLevelRoot;
    private GameObject mOObjectRoot;
    /// <summary>The pictures of the objects and the registry from data to picture (TryGetEntity);
    /// one per level build, attached to WorldEdit - see UWWorldView.</summary>
    private UWWorldView mOWorldView;

    /// <summary>The edit the view was last attached to (WorldEdit).</summary>
    private UWWorldEdit mOWorldEdit;

    /// <summary>The session's world, null without a session.</summary>
    private static UWSessionWorld fSessionWorld => UWGameSession.Current != null ? UWGameSession.Current.World : null;

    /// <summary>
    /// The one place where the current level's object lists change - placing, removing, moving, culling, Armageddon
    /// (UWWorldEdit). THE SESSION'S SINCE PHASE G STEP G-f3c-1 (2026-12-19, UWSessionWorld.EditOf with this loader's level
    /// and data): made there anew with the tile questions, its rows the session's; this loader made it and gave its rows
    /// until then. The view of the level build follows a new one.
    /// </summary>
    public UWWorldEdit WorldEdit
    {
        get
        {
            UWWorldEdit lOEdit = fSessionWorld != null ? fSessionWorld.EditOf(CurrentLevel, UWDataImporter) : null;

            if (lOEdit != mOWorldEdit)
            {
                mOWorldEdit = lOEdit;

                if (mOWorldView != null)
                    mOWorldView.Attach(lOEdit);
            }

            return lOEdit;
        }
    }

    /// <summary>
    /// WHERE A THING PUT INTO THE WORLD LIES (UWWorldPlacement): the session's since G-f3c-1 (UWSessionWorld.PlacementOf),
    /// its fit tests asking the seat's motion world (UWWorld.PlacementMotion, UWMotionHost.MakeFor). The spawn family
    /// below are its wrappers in world units.
    /// </summary>
    public UWWorldPlacement Placement
    {
        get
        {
            UWWorldEdit lOEdit = WorldEdit;

            return fSessionWorld != null && lOEdit != null ? fSessionWorld.PlacementOf(CurrentLevel, UWDataImporter) : null;
        }
    }

    /// <summary>The placement of the level in play: Placement once the level is built (its object root made), else null -
    /// the guard the spawn family's wrappers keep (IUWWorld's spawn members, UWWorld).</summary>
    public UWWorldPlacement LevelPlacement => CurrentLevel != null && fLevelBuilt ? Placement : null;

    /// <summary>THE LEVEL IS BUILT (UWSessionWorld.IsLevelBuilt, cleanup plan 2 phase G step G-f1d, 2026-12-18) - what
    /// LevelPlacement and the spawn family ask; the scene's root of the level's pictures (mOObjectRoot) stood for it until
    /// then. The members that make a picture still ask the root.</summary>
    private bool fLevelBuilt => UWGameSession.Current != null && UWGameSession.Current.World.IsLevelBuilt;

    /// <summary>Loaded game data. Used by Interaction, UWCharacter and UWGameUI.</summary>
    public DataImport UWDataImporter { get; private set; }

    public int CurrentLevelIndex
    {
        get { return miLevelIndex; }
        // The game's front end puts its session on its level (UWFrontEndUw2.TryStart).
        internal set { miLevelIndex = value; }
    }

    /// <summary>The engine-free tile questions for the current level (P2 of the engine separation, 2026-09-17): the
    /// session's cache since G-f3c-1 (UWSessionWorld.QueriesOf with this loader's level and data), this loader's until
    /// then. Made anew when the level or the data change.</summary>
    public UWTileQueries TileQueries => fSessionWorld != null ? fSessionWorld.QueriesOf(CurrentLevel, UWDataImporter) : null;

    public UWLevel CurrentLevel
    {
        get { return UWDataImporter != null ? UWDataImporter.Levels[miLevelIndex] : null; }
    }

    /// <summary>
    /// Counts every build and rebuild of the level's geometry (BuildCurrentLevel, RebuildGeometry), the
    /// one exit after the tiles changed (a terrain trap, a lever). The palette path's sweep mask
    /// reads the tile types, so it is built again when this moves (UWSweepMaskDriver; cleanup step
    /// 6.3, 2026-10-24 - until then a standing eye rebuilt it twice a second just in case).
    /// </summary>
    public int GeometryRevision { get; private set; }

    public int LevelCount
    {
        get { return UWDataImporter != null ? UWDataImporter.Levels.Count : 0; }
    }

    /// <summary>
    /// Loads a level directly, without setting a player position - meant for
    /// noclip exploration while debugging, not for real level transitions (see Travel).
    /// </summary>
    public void DebugLoadLevel(int piLevelIndex)
    {
        if (UWDataImporter == null)
            return;

        int liCount = UWDataImporter.Levels.Count;
        int liStep = piLevelIndex < miLevelIndex ? -1 : 1;

        piLevelIndex = ((piLevelIndex % liCount) + liCount) % liCount;

        // The second game's world has places without a level (UWSessionWorld.Levels, null): on in the
        // same direction to the next that has one.
        for (int liTried = 0; liTried < liCount && UWDataImporter.Levels[piLevelIndex] == null; liTried++)
            piLevelIndex = (((piLevelIndex + liStep) % liCount) + liCount) % liCount;

        if (UWDataImporter.Levels[piLevelIndex] == null)
            return;

        CaptureWorld();

        fChangeAutomapLevel(piLevelIndex);
        miLevelIndex = piLevelIndex;
        BuildCurrentLevel();

        // The second game's level load picks the walking theme as a teleport's does (GAMEWRAP.C:457); the first game's
        // level themes run on (IUWMusicDirector.LevelChanged).
        UWAudioService.Music.LevelChanged(UWSessionControllerUw2.Current.IsFightMode);
    }

    /// <summary>A level change as the second game's automap sees it (UWAutomapStateUw2.ChangeLevel).</summary>
    private void fChangeAutomapLevel(int piLevelIndex)
    {
        UWAutomapStateUw2.ChangeLevel(UWDataImporter.Session.PlayerState.Record.FileUw2, miLevelIndex + 1, piLevelIndex + 1);
    }

    /// <summary>All world objects of the current level with their data. Also
    /// disabled ones, so that nothing currently hidden slips through.</summary>
    public UWEntityInfo[] GetWorldEntities()
    {
        return mOWorldView != null ? mOWorldView.GetWorldEntities() : new UWEntityInfo[0];
    }

    /// <summary>
    /// Removes an object from its tile's list WITHOUT touching the display - for a
    /// creature that dies: its death animation is still running, but in the data it is already
    /// gone. A dead creature gives its slot back. UWWorldEdit.Forget.
    /// </summary>
    public bool ForgetObjectData(UWObject pOObject)
    {
        return WorldEdit.Forget(pOObject);
    }

    /// <summary>
    /// Moves an object into the list of another tile - for the world's capture, when a
    /// creature has walked on. If it stays on its tile, the order stays as well.
    /// Whatever is in no list is not re-inserted. UWWorldEdit.Move.
    /// </summary>
    public void MoveObjectData(UWObject pOObject, int piTileX, int piTileZ)
    {
        WorldEdit.Move(pOObject, piTileX, piTileZ);
    }

    /// <summary>A freshly created character (see UWCharacterCreationScreen), or null.
    /// Collected before loading, because it decides where the world comes from.</summary>
    private byte[] myNewCharacter;

    /// <summary>THE MENU'S START IN THE LOG (per user, 2026-12-05: a switch to the first game took longer than one to
    /// the second): from Start to the main menu's pieces, with the game data's share - "[Game] ... main menu prepared".</summary>
    private readonly System.Diagnostics.Stopwatch mOStartWatch = new System.Diagnostics.Stopwatch();

    private long mlDataMs;

    /// <summary>A first-game character waiting from its creation is dropped: the second game starts.</summary>
    internal void DropFirstGameCharacter()
    {
        myNewCharacter = null;
    }

    /// <summary>Whether a first-game character waits from its creation (the first game's start, UWFrontEndUw1).</summary>
    internal bool HasNewFirstGameCharacter => myNewCharacter != null;

    /// <summary>The game's data read (fLoadData), its time noted for the menu's start in the log. psSecondGameSave: the
    /// second game's save to read with the data, null for its untouched world (G-e1: one session per load; the second
    /// game read the data folder's world first and its save after it until then).</summary>
    internal bool LoadDataTimed(string psSecondGameSave = null)
    {
        bool lbLoaded = fLoadData(psSecondGameSave);

        mlDataMs = mOStartWatch.ElapsedMilliseconds;

        return lbLoaded;
    }

    internal void LogMenuStart(string psParts)
    {
        Debug.Log("[Game] " + UWSettings.Game.Title + ": main menu prepared in " + mOStartWatch.ElapsedMilliseconds + " ms (game data "
            + mlDataMs + " ms" + psParts + ").");
    }

    /// <summary>
    /// The scene's start. A COROUTINE SINCE 2026-12-06 (UWBusy, per user: an indicator where it may take long): the
    /// search for the game, its extraction and mods, the search for its saves run on a worker thread, and where they
    /// take longer than UWBusy.WaitBeforeCover the black cover shows the busy line and the frames run until they are
    /// done. A start that finds everything in place goes through in its first frame, as before.
    /// </summary>
    private System.Collections.IEnumerator Start()
    {
        // The game tick runs this loop's stages (phase E step E4-11).
        UWTickStages.Join(this, UWTickStage.NewPlayerPos, UWTickStage.Victory, UWTickStage.Doors);

        mOStartWatch.Restart();

        // BLACK FROM THE FIRST FRAME when the main menu is going to come: otherwise the game UI
        // showed until the menu or the opening took over (per user, 2026-09-22). The first logo
        // or UWMainMenu.Show takes it down; the branch without game data below as well.
        if (UWMainMenu.WillAutoShow)
            UWScreenUi.ShowLoadingCover();

        // The clock holds are static and survive every scene change. Whoever held the clock
        // before a rebuild - main menu, character creation, [MORE] - would have frozen the
        // new scene: black intro, character in mid-air, no movement (per user, 2026-09-11).
        UWGameClock.ReleaseAll();

        // The detail level from the options panel, before the palette renderer reads the render
        // mode (see UWGraphicsDetail).
        UWGraphicsDetail.EnsureApplied();

        myNewCharacter = UWGameStart.TakeNewCharacterUw1();

        // The games the installation holds - the first start looks for the game in the common folders here.
        System.Threading.Tasks.Task lOWork = UWBusy.Begin(() => UWGameSwitch.Offered());

        fCoverWhileBusy(lOWork);

        while (!lOWork.IsCompleted)
            yield return null;

        UWBusy.End();

        // THE GAME THIS START BUILDS (UW2 plan phase 0 step 5, 2026-10-28): the one chosen last when
        // the installation holds it - the first start and every switch (UWGameSwitch) come through
        // here. A game the port cannot play yet shows its main menu screen and nothing more.
        UWSettings.Game = UWGameSwitch.Chosen();

        // The mod folder's catalog to the log, and the editor's packages fixed for this start - before any data
        // is read, since they change the game's files (UWMods.PinGameFiles, UWSettings.DataPath).
        UWMods.ScanAndLog();
        UWMods.PinGameFiles(UWSettings.Game);

        // The game's files (extracted from game.gog on the first start, the mods applied to a copy) and its save folder
        // (another installation's searched for where the game has none) - read by everything below.
        UWSettings lOSettings = UWSettings.Instance;

        if ((object)lOSettings != null)
        {
            lOWork = UWBusy.Begin(lOSettings.PrepareForStart);
            fCoverWhileBusy(lOWork);

            while (!lOWork.IsCompleted)
                yield return null;

            UWBusy.End();
        }

        if (mlBusyMs >= 0L)
        {
            Debug.Log("[Game] The start waited " + (mOStartWatch.ElapsedMilliseconds - mlBusyMs) + " ms for its slow part in the background, the busy line up.");
            mlBusyMs = -1L;
        }

        // The second game (UW2 plan phase 2 step 3): its main menu with its buttons, or the session its
        // Create Character asked for (UWGameStartUw2) - the screen alone where its data cannot be read.
        bool lbStartGame = UWGameStart.TakeSecondGameSession();

        UWGameStartUw2.IsRunning = false;

        // THE GAME'S OWN START (IUWGameFrontEnd): its menu or its session - the second game's since cleanup plan 2 phase F
        // step F-f1 (UWFrontEndUw2), the first game's since G-e2 (UWFrontEndUw1; the loader's own path until then, D77).
        if (UWFrontEnd.Current.TryStart(this, lbStartGame))
            yield break;

        // A game that could not start (its data unreadable): a game the port cannot play shows its menu screen alone,
        // and where that cannot be read either fShowScreenOnly switches to the first game, whose start runs then.
        if (!UWSettings.Game.IsPlayable)
        {
            if (fShowScreenOnly())
                yield break;

            if (UWFrontEnd.Current.TryStart(this, lbStartGame))
                yield break;
        }

        // Otherwise the screen would stay black forever. No game data: the setup screen asks
        // for the GOG folder and starts the scene again (per user, 2026-09-17).
        UWScreenUi.HideLoadingCover();
        UWSetupMenu.ShowFirstRun();
    }

    /// <summary>When the start put the busy line up (mOStartWatch), -1 where it did not.</summary>
    private long mlBusyMs = -1L;

    /// <summary>Waits UWBusy.WaitBeforeCover for the worker; where it is not done by then, the cover with the busy line goes
    /// up and the start waits for it frame by frame.</summary>
    private void fCoverWhileBusy(System.Threading.Tasks.Task pOWork)
    {
        if (pOWork.Wait(UWBusy.WaitBeforeCover))
            return;

        UWScreenUi.ShowLoadingCover(true);

        if (mlBusyMs < 0L)
            mlBusyMs = mOStartWatch.ElapsedMilliseconds;
    }

    /// <summary>
    /// THE PLAYER'S MOVE TO ANOTHER PLACE, the one entry of both games (cleanup plan 2 phase E2, E8a; IUWWorld.Travel).
    /// The request is the session's (core UWLevelTravel.Request, do_teleport): the game's refusal, the room test on the
    /// level the player is on, the move recorded. False when it was refused - nothing happens then.
    /// THE CARRYING OUT is the session's too (core UWLevelTravel.Carry, new_player_pos, E8b), the session's seat its
    /// rows (UWSessionTravelSeat, G-f4b: the level captured and built, the player placed, the black shown), this loader
    /// the pictures' part (IUWTravelScene). WHEN it happens is the
    /// session's as well, and the same in both games (E8c, D43): at once when the target says so (the death's return,
    /// the Void launch, a conversation's end, the jail), else at the next tick's start (fNewPlayerPos,
    /// UWLevelTravel.RunPending) - a fading move between its fade out and its fade in, the world standing (D44, D45).
    /// Until E8c the second game's move was made at the call, or at the black of UWSleepUw2.Blink started there.
    /// Until E8a: TravelTo, TeleportTo and TravelAtNextFrame for the first game, Uw2Teleport with Uw2TeleportHasRoom
    /// at three of its callers for the second.
    /// </summary>
    public bool Travel(UWTravelTarget pOTarget)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null || UWDataImporter == null)
            return false;

        UWLevelTravel lOTravel = lOSession.Travel;

        if (!lOTravel.Request(lOSession, pOTarget, lOSession.World.TravelSeat))
            return false;

        if (pOTarget.AtOnce && lOTravel.TakePending(out UWTravelTarget lONow))
            lOTravel.Carry(lOSession, lONow, lOSession.World.TravelSeat);

        return true;
    }

    // ------------------------------------------------- IUWTravelScene: the scene's part of a level change (G-f4b)

    /// <summary>The travel's seat is the session's (UWSessionTravelSeat, G-f4b); this loader was it until then. The build's
    /// pictures are this loader's (IUWLevelBuildSeat).</summary>
    IUWLevelBuildSeat IUWTravelScene.BuildSeat => this;

    /// <summary>The palette renderer's material swap remembers the level number. If it stays the same - a jump within the
    /// same level - it would otherwise miss the rebuild and the fresh geometry would stay on URP.</summary>
    void IUWTravelScene.LevelBuilt()
    {
        if (mORenderPaths == null)
            mORenderPaths = GetComponent<UWRenderPathHost>();

        if (mORenderPaths != null)
            mORenderPaths.OnLevelBuilt();
    }

    /// <summary>The body drawn where the session's motion stands and faces (UWPlayerMovement.FollowMotion).</summary>
    void IUWTravelScene.PlayerMoved()
    {
        UWScene.PlayerMovement?.FollowMotion();
    }

    /// <summary>The level's load, the weapon sheathed or drawn (IUWMusicDirector.LevelChanged: the second game's walking
    /// theme, kept within a world; the first game's level themes run on).</summary>
    void IUWTravelScene.LevelMusic()
    {
        UWAudioService.Music.LevelChanged(UWSessionControllerUw2.Current.IsFightMode);
    }

    /// <summary>ChangeLevel's clear_fight_state and the use-on mode's end - each game's attack, the one use-on mode.</summary>
    void IUWTravelScene.EndFightAndUseOn()
    {
        UWFrontEnd.OfWorld.ClearFight();

        if (UWPlayerUseOn.Current != null && UWPlayerUseOn.Current.IsWaiting)
            UWPlayerUseOn.Current.Cancel();
    }

    /// <summary>The level in play into its data - before a save and before the level is left: the core's capture over the
    /// session world's creature and door actors (cleanup plan 2 E11b-1; the engine's UWWorldSync walked the scene's
    /// components until then).</summary>
    public void CaptureWorld()
    {
        if (CurrentLevel == null)
            return;

        UWWorldCapture.CaptureLevel(UWGameSession.Current != null ? UWGameSession.Current.World : null, TileQueries);
    }

    /// <summary>The motion core of the fit tests (UWWorldPlacement.ArrivalCore: its own, so no running step's records are
    /// touched; made anew when the level's world is).</summary>
    private UWMotionCore mOArrivalCore => Placement != null ? Placement.ArrivalCore : null;

    /// <summary>can_place as drop_around_place asks it (UWWorldPlacement.ObjectFitsAt): flier, range 0, index 0.</summary>
    public bool ObjectFitsAt(int piItemId, int piX8, int piY8, int piZ)
    {
        return Placement != null && Placement.ObjectFitsAt(piItemId, piX8, piY8, piZ);
    }

    /// <summary>can_place with its last two arguments (UWWorldPlacement.ObjectFitsAt).</summary>
    public bool ObjectFitsAt(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
    {
        return Placement != null && Placement.ObjectFitsAt(piItemId, piX8, piY8, piZ, pbFlier, piRange);
    }

    /// <summary>can_place with its index argument too (UWWorldPlacement.ObjectFitsAt).</summary>
    public bool ObjectFitsAt(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
    {
        return Placement != null && Placement.ObjectFitsAt(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange);
    }

    /// <summary>The core for the fit tests over the current world (arrival, scatter).</summary>
    private bool fEnsureArrivalCore()
    {
        return mOArrivalCore != null;
    }

    /// <summary>can_place for the adventurer on a tile of the current level (UWArrivalRules.AdventurerFits):
    /// the second game's Portal (UWCastSeatUw2).</summary>
    public bool AdventurerFitsAt(int piTileX, int piTileY)
    {
        return CurrentLevel != null && fEnsureArrivalCore()
            && UWArrivalRules.AdventurerFits(mOArrivalCore, CurrentLevel.GetTile(piTileX, piTileY), piTileX, piTileY);
    }

    /// <summary>
    /// Static game data and the resources built from it, kept across scene reloads. Loading a
    /// save game or starting a new character reloads the scene (see UWSavegameSlots,
    /// UWCharacterCreationScreen); without this cache every start would parse all data files
    /// and rebuild the object atlas and texture array again. They are prepared while the main
    /// menu is up and reused by the game that is started from it (per user, 2026-09-14).
    /// Objects referenced from static fields survive Resources.UnloadUnusedAssets.
    ///
    /// ONE GAME'S (UW2 plan phase 0 step 3, 2026-10-28): the data is read for the running game
    /// (UWSettings.Game) and read anew when another game runs; the atlas, the texture array and the
    /// 3D models built from it go with it (fLoadData).
    /// </summary>
    private static DataImport msOSharedData;

    /// <summary>The data loaded so far (null before the first load) - for the language switched
    /// while the game runs (UWLanguage.Switch, translation step 3R), which lays the game's texts over
    /// it in place.</summary>
    public static DataImport SharedData => msOSharedData;

    private static UWObjectAtlas msOSharedAtlas;

    private static Texture2DArray msOSharedTextureArray;

    private static UW3DModelImport msOShared3DModels;

    /// <summary>Filter mode the cached atlas and texture array were built with.</summary>
    private static FilterMode meSharedFilterMode;

    /// <summary>The xBR passes the shared colour array was built with (fTextureScalePasses).</summary>
    private static int msiSharedScalePasses;

    /// <summary>Whether the shared colour array's small textures were enlarged bilinear (fSmoothEnlarge).</summary>
    private static bool msbSharedSmoothEnlarge;

    /// <summary>The sprites' xBR passes the shared object atlas and the creature atlases are built with (fSpriteScalePasses),
    /// taken when a game is loaded.</summary>
    public static int SpriteScalePasses { get; private set; }

    /// <summary>
    /// Is a world built? False while the game has just been launched and only the main menu
    /// is shown: there is no save game to continue any more, the world is loaded from the menu
    /// only (per user, 2026-09-14).
    /// </summary>
    public bool HasWorld
    {
        get { return UWGameSession.Current.World.HasWorld; }
        internal set { UWGameSession.Current.World.HasWorld = value; }
    }

    /// <summary>The player's rules.json onto the current session (UWGameSession.ApplyRulesFile): what
    /// it changed goes to the log, every problem as a warning - a malformed file leaves the
    /// original's rules. The debug panel's Place section shows the summary (UWDebugOverlay).</summary>
    internal static void ApplyRules()
    {
        string lsRules = UWGameFolder.AdoptLegacyFile(UWUserSettings.PathBeside(string.Empty), UWGameSession.Current.Game, UWRulesJson.FileName,
            psMessage => Debug.Log("[Rules] " + psMessage), psMessage => Debug.LogWarning("[Rules] " + psMessage));
        UWRulesReport lOReport = UWGameSession.Current.ApplyRulesFile(lsRules, UWUserSettings.FixOriginalBugs, UWUserSettings.RemoveExploits);

        if (!lOReport.Found)
            return;

        if (lOReport.HasProblems)
            Debug.LogWarning("[Rules] " + lOReport.Summary);
        else
            Debug.Log("[Rules] " + lOReport.Summary);

        if (lOReport.Applied.Count > 0)
            Debug.Log("[Rules] taken from " + lOReport.Source + ": " + string.Join(", ", lOReport.Applied));

        foreach (string lsProblem in lOReport.Problems)
            Debug.LogWarning("[Rules] " + lsProblem);
    }

    private bool fLoadData(string psSecondGameSave)
    {
        UWSettings lOSettings = UWSettings.Instance;

        string lsPath = lOSettings != null ? lOSettings.DataPath : null;

        if (!UWSettings.IsValidDataPath(lsPath))
        {
            string lsDetected = UWSettings.AutoDetectDataPath();

            if (lsDetected == null)
            {
                // Not an error any more: the setup screen asks for the GOG folder (UWSetupMenu).
                Debug.Log("No game data found - showing the setup screen.");
                return false;
            }

            lsPath = lsDetected;
        }

        // A save game only when one was chosen in the menu (see UWSavegameSlots). A freshly
        // created character starts in the untouched world of the data folder, and so does the
        // data loaded for the main menu at launch (no world is built then, see Start).
        // The second game's save comes from its front end (UWFrontEndUw2.TryStart, G-e1: read with the data, one session) - until
        // phase B step 1c the first game's own holder (UWSavegameSlots.PendingPath) was the only one read here, null in the second.
        bool lbSecondGame = UWSettings.Game.Game == UWGame.Uw2;
        string lsSavegame = lbSecondGame ? psSecondGameSave : myNewCharacter != null ? null : UWGameStart.SavePath;

        // The game's texts of the language in force (UWLanguage, chosen at startup) are laid over the
        // English strings as the data is read; the shared data is read anew if they differ.
        string lsGameText = UWLanguage.GameTextFile;

        IUWGameProfile lOGame = UWSettings.Game;

        if (msOSharedData == null || msOSharedData.DataPath != lsPath || msOSharedData.GameData.GameTextFile != lsGameText
            || msOSharedData.GameData.Profile != lOGame)
        {
            // Another game's 3D models are another program's: they go with the data they came with.
            if (msOSharedData != null && msOSharedData.GameData.Profile != lOGame)
                msOShared3DModels = null;

            msOSharedData = new DataImport(lsPath, lsSavegame, lsGameText, lOGame);
            UWLanguage.LogGameText(msOSharedData.GameText, lsGameText);
            msOSharedAtlas = null;
            msOSharedTextureArray = null;
        }
        else
        {
            msOSharedData.LoadGame(lsSavegame);
        }

        UWDataImporter = msOSharedData;

        // The help's notes belong to the save game; a new character starts without any. The second game's are read by its
        // front end with its world (UWFrontEndUw2.TryStart), cleared here as before.
        bool lbFirstGameSave = UWDataImporter.IsSavegame && !lbSecondGame;

        if (lbFirstGameSave)
        {
            UWHelpNotes.LoadFrom(UWDataImporter.SavegamePath, UWDataImporter.Session);
            ReportSaveMods();
        }
        else
            UWHelpNotes.Clear(UWDataImporter.Session);

        UWHelpWindow.RestoreAfterLoad();

        if (myNewCharacter != null)
        {
            UWDataImporter.ReplaceInitialPlayer(UWPlayerData.FromPlain(myNewCharacter));

            Debug.Log(string.Format("[Creation] New character {0} on level 1.", UWDataImporter.Session.PlayerState.Record.CharacterUw1.Name));
        }

        if (lbFirstGameSave)
            Debug.Log(string.Format("[Savegame] {0} loaded: {1}, level {2}, tile {3}/{4}.",
                UWDataImporter.SavegamePath, UWDataImporter.Session.PlayerState.Record.CharacterUw1.Name,
                UWDataImporter.Session.PlayerState.Record.CharacterUw1.DungeonLevel,
                UWDataImporter.Session.PlayerState.Record.CharacterUw1.TileX, UWDataImporter.Session.PlayerState.Record.CharacterUw1.TileY));

        return true;
    }

    /// <summary>
    /// THE FIRST GAME'S CHARACTER LEAVES THE SECOND GAME'S SCENE (cleanup plan 2, phase E step E2d, 2026-12-04). The
    /// scene is one for both games, and UWCharacter stood in the second game's world idle - never initialised, its
    /// Update returning at its first line, with vitals of its own that nothing ran. Whatever reached it there got
    /// nothing or lost its effect (the blows of 2026-11-02, the easy step and Acrobat of the sweep of 2026-11-06).
    /// The second game's player is the session's (UWVitalsUw2, UWSessionPlayer).
    ///
    /// AT THE FRAME'S END, not at once (Destroy): the scene's UWGameUI may make the first game's modern host from
    /// this component in its Start, when that runs after this one and before the second game's screen is there. That
    /// host is replaced as the screen starts (UWGameScreenUw2.fInit, since 2026-12-04; until then it stayed the
    /// modern windows' session for the whole game in the classic scheme).
    /// </summary>
    internal void RemoveFirstGameCharacter()
    {
        UWCharacter lOCharacter = FindAnyObjectByType<UWCharacter>(FindObjectsInactive.Include);

        if (lOCharacter == null)
            return;

        // Off at once: no Update of it in the frame it leaves in.
        lOCharacter.enabled = false;
        Destroy(lOCharacter);
    }

    /// <summary>
    /// The main menu screen of a game the port cannot play yet (UW2 plan phase 0 step 5): no world, no
    /// data read beyond the screen, the menu bar over it to switch back. False when the screen cannot
    /// be read - the first game starts instead.
    /// </summary>
    private bool fShowScreenOnly()
    {
        UWSettings lOSettings = UWSettings.Instance;
        string lsData = lOSettings != null ? lOSettings.DataPath : null;
        UWPicture lOScreen = null;

        try
        {
            if (UWSettings.IsValidDataPath(lsData))
                lOScreen = UWScreensUw2.MainMenu(lsData);
        }
        catch (System.Exception lOError)
        {
            Debug.LogWarning("[Game] " + UWSettings.Game.Title + ": " + lOError.Message);
        }

        Camera lOCamera = Camera.main;

        if (lOScreen == null || lOCamera == null)
        {
            Debug.LogWarning("[Game] No main menu screen of " + UWSettings.Game.Title + " in " + (lsData ?? "(no data)")
                + " - starting " + UWGameProfiles.Uw1.Title + ".");
            UWSettings.Game = UWGameProfiles.Uw1;

            return false;
        }

        HasWorld = false;
        UWGameClock.Hold(UWGameClock.NoWorldHold);

        // The first game's music may still play from the menu the switch came from; the second's is
        // not read yet.
        UWAudioService.StopMusic();

        UWMainMenu lOMenu = lOCamera.GetComponent<UWMainMenu>();

        if (lOMenu == null)
            lOMenu = lOCamera.gameObject.AddComponent<UWMainMenu>();

        FilterMode leFilter = lOSettings != null ? lOSettings.TextureFilterMode : FilterMode.Point;

        lOMenu.ShowScreenOnly(UWTextureFactory.FromPicture(lOScreen, leFilter, "UW2 main menu"));

        Debug.Log("[Game] " + UWSettings.Game.Title + ": its main menu screen (the port cannot play it yet).");

        return true;
    }

    /// <summary>
    /// Texture atlas, texture array and materials apply to all levels and are only
    /// built once - otherwise every level change would cost unnecessary time.
    /// </summary>
    /// <summary>The level loader's shared pieces and components; pbWorldTextures: the object atlas, the walls' texture array
    /// and material, the object materials and the 3D models too - left out at launch, where only the main menu shows.</summary>
    internal void PrepareShared(bool pbWorldTextures = true)
    {
        if (meSharedFilterMode != fGetFilterMode())
        {
            msOSharedAtlas = null;
            msOSharedTextureArray = null;
            meSharedFilterMode = fGetFilterMode();
        }

        if (msiSharedScalePasses != fTextureScalePasses() || msbSharedSmoothEnlarge != fSmoothEnlarge())
            msOSharedTextureArray = null;

        // THE SPRITES' xBR (per user 2026-11-22): the object atlas and the creature atlases are made anew when it changed since
        // they were built; the objects carry their places in the atlas in their meshes, so it takes effect at a load.
        if (SpriteScalePasses != fSpriteScalePasses())
        {
            SpriteScalePasses = fSpriteScalePasses();
            msOSharedAtlas = null;
            UWCritterAnimator.ClearCaches();
        }

        if (pbWorldTextures && mOObjectAtlas == null)
        {
            if (msOSharedAtlas == null)
                msOSharedAtlas = UWObjectAtlasBuilder.Build(UWDataImporter, fGetFilterMode(), SpriteScalePasses);

            mOObjectAtlas = msOSharedAtlas;
        }

        if (pbWorldTextures && mODungeonMaterial == null)
        {
            if (msOSharedTextureArray == null)
            {
                msiSharedScalePasses = fTextureScalePasses();
                msbSharedSmoothEnlarge = fSmoothEnlarge();
                msOSharedTextureArray = UWTextureArrayBuilder.Build(UWDataImporter, fGetWorldFilterMode(), msiSharedScalePasses,
                    msbSharedSmoothEnlarge);
            }

            // A kept array takes the textures' look's filter of now (UWTextureLook).
            if (msOSharedTextureArray != null)
                msOSharedTextureArray.filterMode = fGetWorldFilterMode();
            mOTextureArray = msOSharedTextureArray;
            mODungeonMaterial = UWLevelAssembler.CreateMaterial(mOTextureArray, "UW Dungeon");

            if (mODungeonMaterial != null)
            {
                UWTextureArrayBuilder.AttachSwatches(mODungeonMaterial, UWDataImporter);
                mODungeonMaterial.SetFloat(UWShaderIds.AmbientFloor, fGetAmbientFloor());
                mODungeonMaterial.SetFloat(UWShaderIds.PointLightCap, fGetPointLightCap());
            }

            fStartTextureAnimation();
        }

        fCreateObjectMaterials();

        // The render paths (UWRenderPathHost): the palette path starts by itself as soon as
        // everything is in place (UWPaletteRenderPath.TryStart), Remastered as soon as the
        // dungeon material is there. Only provide the component here; otherwise
        // UWGraphicsDetail.SetLevel would add it on the first switch of the detail level.
        if (GetComponent<UWRenderPathHost>() == null)
            gameObject.AddComponent<UWRenderPathHost>();

        // The world's own components: the first game's creature driver, death at the silver tree and the Void's effects
        // (IUWGameFrontEnd.AddWorldComponents); the second game's session has its own.
        UWFrontEnd.OfWorld.AddWorldComponents(gameObject);

        // The setup menu's bar, which folds out over the in-game menus (UWSetupMenu.EnsureInGame):
        // a loaded game reloads the scene and the main menu's instance is gone with it.
        if (UWDataImporter != null)
            UWSetupMenu.EnsureInGame(UWDataImporter);

        // The Remastered render mode, its light sources and ground shadows are UWRenderPathHost's
        // (UWRemasterRenderPath) since cleanup step 6.5 (2026-10-24).

        // Monitoring of graphics resources, see UWResourceWatch.
        if (GetComponent<UWResourceWatch>() == null)
            gameObject.AddComponent<UWResourceWatch>();

        if (pbWorldTextures && mO3DModels == null)
        {
            UWSettings lOSettings = UWSettings.Instance;

            if (msOShared3DModels == null && lOSettings != null && lOSettings.IsExePathValid)
            {
                // The model import reads UW.EXE at offsets of the GOG build only - the program as extracted, before
                // an editor's package changed it (its new start square would fail the check).
                if (UWGogInstall.IsSupportedExe(lOSettings.OriginalExePath, UWSettings.Game))
                    msOShared3DModels = new UW3DModelImport(lOSettings.OriginalExePath, UWSettings.Game.Models);
                else
                    Debug.LogWarning("UWLevelLoader: " + lOSettings.ExePath + " is not the supported UW.EXE (GOG version) - 3D models fall back to sprites.");
            }

            mO3DModels = msOShared3DModels;
        }
    }

    /// <summary>
    /// Deletes all objects of the current level - items, creatures, doors, triggers, everything (Armageddon's world part,
    /// UWPlayerSpellHost.Armageddon). Every further level fares the same on entering: the record's bit, which the game's
    /// AfterArmageddon sets, both games (UWPlayerRecord.IsArmageddon; the first game's flag was this loader's until cleanup
    /// plan 2 G-f4a, and a load forgot it - the original keeps it in the record, player.h armageddon). The first game's
    /// silver tree is cleared by its Armageddon step (UWMagicVariantUw1.AfterArmageddon). The tile lists go in
    /// UWLevelBuild.WipeLevel, the pictures and the registry in the view's answer to LevelCleared.
    /// </summary>
    public void ApplyArmageddon()
    {
        UWLevelBuild.WipeLevel(UWGameSession.Current);
    }

    /// <summary>
    /// Reports whether the crown of maze navigation is worn (see UWMazeNavigation), on every status pass: the session's
    /// world keeps the wish and the tiles' state (G-f4a); a change costs a rebuild of the geometry.
    /// </summary>
    public void SetMazeNavigation(bool pbOn)
    {
        if (fSessionWorld != null && fSessionWorld.WantMazeNavigation(pbOn))
            RebuildGeometry();
    }

    /// <summary>
    /// THE MESHES OF A LEVEL LEFT (found 2026-10-21 in Player.log: some hundred more meshes after
    /// every level change, textures flat): the level's chunks, objects and creature frames are
    /// meshes made at runtime (UWChunkGeometry, UWObjectSpawner, UWCritterAnimator), assets of
    /// their own that outlive the destroyed root - only a scene load (a save game) unloaded them.
    /// One frame after the old root is gone - Destroy takes effect at the frame's end - the
    /// unused assets are unloaded, as the scene load does; what the scripts still hold (the
    /// caches) stays. Several rebuilds in one frame ask once.
    /// </summary>
    private void fUnloadUnusedSoon()
    {
        if (mbUnloadPending)
            return;

        mbUnloadPending = true;
        StartCoroutine(fUnloadUnusedNextFrame());
    }

    private bool mbUnloadPending;

    /// <summary>
    /// A SAVE MADE WITH OTHER MODS (per user, 2026-11-09): where the loaded save's record (UWHelpNotes.SavedMods) and the
    /// editor's packages applied now differ, the message window says so once the game stands - which ones are missing
    /// and which are new - and the log keeps it. Nothing for a save without a record.
    /// </summary>
    internal void ReportSaveMods()
    {
        System.Collections.Generic.List<string> lsLines = UWMods.SaveDifference(UWHelpNotes.SavedMods, UWSettings.Game);

        if (lsLines != null)
            StartCoroutine(fReportWhenReady(lsLines));
    }

    private System.Collections.IEnumerator fReportWhenReady(System.Collections.Generic.List<string> psLines)
    {
        // The message window is there a few frames after the scene starts; give up after a few seconds.
        for (int liFrame = 0; liFrame < 600 && UWScene.Interaction == null; liFrame++)
            yield return null;

        yield return null;

        if (UWScene.Interaction == null)
            yield break;

        foreach (string lsLine in psLines)
            UWScene.Interaction.AddMessage(lsLine);
    }

    private System.Collections.IEnumerator fUnloadUnusedNextFrame()
    {
        yield return null;

        mbUnloadPending = false;
        Resources.UnloadUnusedAssets();
    }

    /// <summary>The meshes of a geometry built for it alone (RebuildGeometry's chunks), destroyed
    /// with it at once - a lever or a terrain trap rebuilds in play, where the full unload would
    /// stall a frame.</summary>
    private static void fDestroyMeshes(GameObject pORoot)
    {
        foreach (MeshFilter lOFilter in pORoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (lOFilter.sharedMesh != null)
                Destroy(lOFilter.sharedMesh);
        }
    }

    /// <summary>
    /// THE LEVEL BUILD IS THE CORE'S (cleanup plan 2 G-f4a, 2026-12-20): UWLevelBuild.Build makes the level on the session in
    /// the order this method kept until then, and calls this loader as its picture (IUWLevelBuildSeat) where it drew.
    /// </summary>
    internal void BuildCurrentLevel()
    {
        UWLevelBuild.Build(UWGameSession.Current, UWDataImporter, miLevelIndex, this);
    }

    /// <summary>The level entered: the scene's world is the core world's seat (G-f3c-1), the old level's pictures go.</summary>
    void IUWLevelBuildSeat.Entered()
    {
        // A level's build: the smoke run and the sweep count them (BuildCurrentLevel counted until G-f4b, the travel's build
        // goes through the core).
        GeometryRevision++;

        // The level the core entered is this loader's too (a game's start picks it, UWSessionStart).
        miLevelIndex = UWGameSession.Current.World.LevelIndex;
        UWGameSession.Current.World.Scene = UWWorld.Of(this);
        UWGameSession.Current.World.Unseen = UWSpill.Unseen(this);

        if (mOLevelRoot != null)
        {
            // Deactivate first, then destroy: Destroy only takes effect at the end of the frame, until then
            // the old transition triggers would still fire.
            mOLevelRoot.SetActive(false);
            Destroy(mOLevelRoot);
            fUnloadUnusedSoon();
        }

        mOLevelRoot = new GameObject("Level " + (miLevelIndex + 1));
        mOLevelRoot.transform.SetParent(transform, false);
    }

    /// <summary>The session's motion cores with this scene's picture, seat and motor (G-f3b).</summary>
    void IUWLevelBuildSeat.MotionMade(UWSessionMotion pOMotion)
    {
        UWMotionHost.Attach(this, pOMotion);
    }

    /// <summary>The geometry and the pictures of what the core made; the second game's invisible things hidden.</summary>
    void IUWLevelBuildSeat.Draw()
    {
        fBuildGeometry(mOLevelRoot.transform);
        fSpawnObjects(mOLevelRoot.transform);

        // THE SECOND GAME DRAWS NO INVISIBLE THING (do_obj, 3d/DRAWOBJ.C: ID_INVIS): built, but hidden until hack 39 shows
        // it (G3 part H6) - the switches in the walls, the book and the sword a puzzle brings out.
        if (UWGameSession.Current.Game.Objects.HidesInvisibleThings)
            fHideInvisibleObjects();

        // NO TRIGGER VOLUMES (cleanup plan 2, phase D W1, 2026-12-01): the player's motion meets a move trigger on the motion
        // core (UWSessionMotion.TriggerMove), as the creatures' does; the volumes UWMoveTrigger read went with it.
    }

    /// <summary>
    /// Takes the baked prefab if one is assigned. Otherwise the geometry is
    /// computed - that takes about half a second per level.
    /// </summary>
    private void fBuildGeometry(Transform pOParent)
    {
        // The floor heights the sprite rule reads (UWOwnTile.SetFloorHeights).
        UWOwnTile.SetFloorHeights(CurrentLevel);

        // THE BAKED PREFABS (mOBakedLevels) ARE NOT USED ANY MORE (2026-09-28): the palette path
        // paints in the original's order and needs the tile and kind of every face in the mesh
        // (UV channel 1, UWChunkGeometry.TileInfo), which the prefabs baked before do not carry.
        // The geometry is built from the data at every load, as it already was after every lever
        // and for the maze navigation.
        UWChunkGeometry[] lOChunks = UWLevelMeshBuilder.Build(CurrentLevel, UWTextureArrayBuilder.GetFloorSliceOffset(UWDataImporter));

        GameObject lORoot = UWLevelAssembler.CreateLevelRoot("Geometry", lOChunks, mODungeonMaterial, miLevelIndex, true);
        lORoot.transform.SetParent(pOParent, false);

        // What the geometry was built from, for the rebuilds after a floor change (fRebuildChangedGeometry).
        mbGeometryDirty = false;
        mOTileSignatures.Take(CurrentLevel, null);
    }

    // ------------------------------------------------- The rebuild after a change of the tiles

    /// <summary>What each tile's faces were last built from, and which chunks a change touches (the core's).</summary>
    private readonly UWTileGeometrySignatures mOTileSignatures = new UWTileGeometrySignatures();

    /// <summary>A rebuild is asked for and runs once after the doors' stage or in LateUpdate (RebuildGeometry).</summary>
    private bool mbGeometryDirty;

    /// <summary>
    /// THE DOOR CLOCK (cleanup plan 2, phase D step W9b): the world's time steps the moving doors on the original's grid
    /// (UWDoorActors.Advance); a held clock (conversation, options, prompt, menu) passes none. The frame's game time in fine
    /// ticks from the session's clock (phase E step E1d). The session's doors' step since E4-1, run at the doors' stage of
    /// the game tick since E4-11, the tick's first since E4b-1 (the original's update_animobj before the player's move);
    /// the geometry follows it, and what the later stages change follows in LateUpdate.
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return true;
    }

    /// <summary>The pending move (NewPlayerPos) and the victory check with what it found (Victory) are the session's steps
    /// since cleanup plan 2 G-f3d-1 (UWGameSession.StepNewPlayerPos, StepVictoryAndAct; this loop's parts until then);
    /// the doors' geometry follows the doors' step here.</summary>
    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
        if (peStage == UWTickStage.Doors && mbGeometryDirty)
            fRebuildChangedGeometry();
    }

    /// <summary>Whether a requested move waits for the next tick's start (the session's, UWLevelTravel; the smoke run
    /// asks).</summary>
    public bool IsTeleportPending => UWGameSession.Current != null && UWGameSession.Current.Travel.HasPending;

    /// <summary>The tiles the frame's later stages changed (a lever, a plate, a lift's trigger) are rebuilt at the frame's end,
    /// after the game tick's late part, as they were while the doors' stage was late (phase E step E4b-1).</summary>
    private void LateUpdate()
    {
        if (mbGeometryDirty)
            fRebuildChangedGeometry();
    }

    /// <summary>For UWHeightLever/UWTriggerSystem (original: a lever raises its own
    /// tile, verified live per user): rebuilds the level geometry after a
    /// runtime change has mutated `UWTile.FloorHeight`. Deliberately does NOT use the
    /// baked prefab path (mOBakedLevels) like the first load (fBuildGeometry) - that
    /// would ignore the mutation and bring back the original, static
    /// state. Replaces only the "Geometry" child, not the whole level (objects/
    /// player stay untouched).</summary>
    public void RebuildGeometry()
    {
        // ONCE A FRAME, ONLY WHAT CHANGED (per user 2026-11-29, a Reddit report: UW2's lifts on level 3 hung the game
        // each time a floor moved). Every terrain change rebuilt the whole level here at once - 16 chunk meshes and their
        // colliders, the floor heights, the palette materials - and six lifts due on the same step did it six times in a
        // frame; the original only writes the tile bytes. Now the request is kept and LateUpdate rebuilds the chunks whose
        // tiles (or a neighbour's) changed since the last build, once (fRebuildChangedGeometry).
        if (mOLevelRoot == null)
            return;

        mbGeometryDirty = true;
    }

    /// <summary>The rebuild asked for this frame: the chunks of the tiles that changed (and their neighbours), else the
    /// whole geometry when there is none to mend.</summary>
    private void fRebuildChangedGeometry()
    {
        mbGeometryDirty = false;

        if (mOLevelRoot == null || CurrentLevel == null)
            return;

        Transform lOGeometry = mOLevelRoot.transform.Find("Geometry");
        int liChunksPerAxis = UWWorldScale.TilesPerAxis / UWChunkGeometry.ChunkSizeInTiles;
        bool[] lbChunks = new bool[liChunksPerAxis * liChunksPerAxis];
        bool lbHadSignatures = mOTileSignatures.HasAny;

        if (!mOTileSignatures.Take(CurrentLevel, lbChunks))
            return;

        if (lOGeometry == null || !lbHadSignatures)
        {
            fRebuildAllGeometry();

            return;
        }

        GeometryRevision++;

        UWChunkGeometry[] lOChunks = UWLevelMeshBuilder.Build(CurrentLevel, UWTextureArrayBuilder.GetFloorSliceOffset(UWDataImporter), lbChunks);

        for (int liAt = 0; liAt < lOChunks.Length; liAt++)
        {
            if (!lbChunks[liAt])
                continue;

            UWChunkGeometry lOChunk = lOChunks[liAt];
            Transform lOOld = lOGeometry.Find(UWLevelAssembler.ChunkName(lOChunk.ChunkX, lOChunk.ChunkZ));

            // Taken out at once (see fRebuildAllGeometry): a later find by name must not meet the old chunk.
            if (lOOld != null)
            {
                lOOld.gameObject.SetActive(false);
                lOOld.SetParent(null, false);
                fDestroyMeshes(lOOld.gameObject);
                Destroy(lOOld.gameObject);
            }

            if (lOChunk.IsEmpty)
                continue;

            GameObject lONew = UWLevelAssembler.CreateChunk(lOChunk, lOGeometry, mODungeonMaterial, miLevelIndex, true);

            // The render path's material on the new chunk, as on a whole rebuild.
            fApplyRenderModeTo(lONew);
        }

        UWOwnTile.SetFloorHeights(CurrentLevel);
        UWGameSession.Current?.Terrain.InvalidateBand();
    }

    /// <summary>The whole geometry anew (the first rebuild of a level without signatures, or without a "Geometry").</summary>
    private void fRebuildAllGeometry()
    {
        Transform lOExisting = mOLevelRoot.transform.Find("Geometry");

        // TAKEN OUT AT ONCE, not only destroyed: Destroy waits for the end of the frame, and a
        // second rebuild in the same frame found the OLD geometry again by name and left the
        // first rebuild standing - over the third. The lever on level 3, 52/13, fires three
        // change terrain traps in a row, and the floor showed the state after the first (per
        // user, 2026-10-01: "the floor stayed visibly at the old height").
        if (lOExisting != null)
        {
            lOExisting.gameObject.SetActive(false);
            lOExisting.SetParent(null, false);
            fDestroyMeshes(lOExisting.gameObject);
            Destroy(lOExisting.gameObject);
        }

        GeometryRevision++;

        UWChunkGeometry[] lOChunks = UWLevelMeshBuilder.Build(CurrentLevel, UWTextureArrayBuilder.GetFloorSliceOffset(UWDataImporter));
        GameObject lORebuilt = UWLevelAssembler.CreateLevelRoot("Geometry", lOChunks, mODungeonMaterial, miLevelIndex, true);
        lORebuilt.transform.SetParent(mOLevelRoot.transform, false);

        // The fresh chunks carry the URP material again. Without this follow-up the
        // WHOLE level falls back to the old render path as soon as a lever or a
        // terrain trap rebuilds the geometry - the material swap itself only runs on
        // a level change (per user, 2026-09-06).
        fApplyRenderModeTo(lORebuilt);

        // A lever or a terrain trap changed heights - the sprite rule reads them too.
        UWOwnTile.SetFloorHeights(CurrentLevel);

        // ... and the map writes what is in view anew (UWLevel.MarkTileVisited).
        UWGameSession.Current?.Terrain.InvalidateBand();
    }

    private UWObjectSpawner mORuntimeSpawner;

    /// <summary>
    /// ONE spawner per level build. Before, a new one was created for every dropped item,
    /// every blood stain, every projectile - with its own quad cache, so
    /// a new mesh per object that was never released (per user, 2026-09-13: meshes in the
    /// UWResourceWatch log growing steadily). It is rebuilt when the atlas
    /// or materials have changed.
    /// </summary>
    private UWObjectSpawner fGetRuntimeSpawner()
    {
        if (mORuntimeSpawner == null || !mORuntimeSpawner.Uses(mOObjectAtlas, mOBillboardMaterial,
                mODecalMaterial, mODungeonMaterial, mOTranslucentBillboardMaterial, mOModelSolidMaterial,
                mOPortcullisMaterial))
        {
            if (mORuntimeSpawner != null)
                mORuntimeSpawner.DestroyCachedMeshes();

            mORuntimeSpawner = new UWObjectSpawner(UWDataImporter, mOObjectAtlas, mOBillboardMaterial,
                mODecalMaterial, mODungeonMaterial, UWTextureArrayBuilder.GetFloorSliceOffset(UWDataImporter),
                mO3DModels, mOTranslucentBillboardMaterial, this, mOModelSolidMaterial, mOPortcullisMaterial);
        }

        return mORuntimeSpawner;
    }

    private void fSpawnObjects(Transform pOParent)
    {
        GameObject lOObjectRoot = new GameObject("Objects");
        lOObjectRoot.transform.SetParent(pOParent, false);
        mOObjectRoot = lOObjectRoot;

        // The spawner of this build stays for everything created later - see
        // fGetRuntimeSpawner. The quads of the previous build are released.
        if (mORuntimeSpawner != null)
            mORuntimeSpawner.DestroyCachedMeshes();

        mORuntimeSpawner = null;

        UWObjectSpawner lOSpawner = fGetRuntimeSpawner();

        // THE LEVEL IS THE CORE'S (cleanup plan 2, phase G steps G-f1 and G-f4a): the creatures, the things' bodies and the
        // doors are made by the core's build (UWLevelBuild) before this; the spawner draws the pictures and binds them to what
        // the core made.
        // The doors register their planes while they are spawned (UWOwnTile.ClearDoors).
        UWOwnTile.ClearDoors();
        lOSpawner.Spawn(CurrentLevel, lOObjectRoot.transform);
        UWOwnTile.ApplyDoors();

        if (lOSpawner.UnresolvedCount > 0)
            Debug.LogWarning(lOSpawner.UnresolvedCount + " objects without texture on level " + (miLevelIndex + 1));

        // The view of this build follows the level's data from now on (UWWorldView).
        if (mOWorldView != null)
            mOWorldView.Detach();

        mOWorldView = new UWWorldView(lOObjectRoot.transform, fGetRuntimeSpawner, fApplyRenderModeTo);
        mOWorldView.Attach(WorldEdit);
        mOWorldView.RebuildRegistry();
    }

    private UWRenderPathHost mORenderPaths;

    /// <summary>
    /// Applies the currently active render path to a freshly built node - the geometry after a
    /// rebuild, and every object picture through UWWorldView, the one exit for those.
    ///
    /// The palette renderer's material swap runs once per level over everything that
    /// exists then (see UWPaletteRenderPath.OnObjectSpawned). Without this follow-up
    /// every object created at runtime stays on the old path - visible because
    /// it is the only thing the player light falls on.
    /// </summary>
    private void fApplyRenderModeTo(GameObject pOBuilt)
    {
        if (pOBuilt == null)
            return;

        if (mORenderPaths == null)
            mORenderPaths = GetComponent<UWRenderPathHost>();

        if (mORenderPaths != null)
            mORenderPaths.OnObjectSpawned(pOBuilt);
    }

    /// <summary>An object drawn again after a change of kind: its look and body by the session's core world
    /// (UWLevelWorld.Redraw, phase G step G-f3c-1), then its picture (RedrawPicture). Both were here until then.</summary>
    public bool RedrawObject(UWObject pOObject)
    {
        UWGameSession lOSession = UWGameSession.Current;

        return lOSession != null && lOSession.World.OwnWorld.Redraw(pOObject);
    }

    /// <summary>A listed object's picture built anew (UWWorldView.Redraw); an invisible one of the second game stays hidden.
    /// The seat's part of a redraw (IUWWorldScene.RedrawPicture, through UWWorld).</summary>
    public bool RedrawPicture(UWObject pOObject)
    {
        if (mOWorldView == null || pOObject == null || !mOWorldView.Redraw(pOObject, pOObject.TileX, pOObject.TileY))
        {
            // A CARRIED THING has no picture in the world: the second game's pack redraws (per user 2026-11-16, hack 38
            // turned the red potion in the pack green and the slot kept showing it red).
            return pOObject != null && UWFrontEnd.OfWorld.RedrawCarried();
        }

        if (UWGameSession.Current.Game.Objects.HidesInvisibleThings && pOObject.IsHidden && TryGetEntity(pOObject, out UWEntityInfo lOEntity) && lOEntity != null)
            lOEntity.gameObject.SetActive(false);

        return true;
    }

    /// <summary>The level's objects with the invisible bit (IsHidden) lose their picture until it is cleared.</summary>
    private void fHideInvisibleObjects()
    {
        if (CurrentLevel == null || CurrentLevel.TileData == null)
            return;

        foreach (UWTile lOTile in CurrentLevel.TileData)
        {
            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (lOObject != null && lOObject.IsHidden && !(lOObject is UWNpc) && TryGetEntity(lOObject, out UWEntityInfo lOEntity) && lOEntity != null)
                    lOEntity.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>For UWTriggerSystem (door trap: find the door GameObject for a UWObject found
    /// via the target tile, without a player click hit) - UWWorldView's registry.</summary>
    public bool TryGetEntity(UWObject pOData, out UWEntityInfo pOEntity)
    {
        if (mOWorldView != null)
            return mOWorldView.TryGetEntity(pOData, out pOEntity);

        pOEntity = null;
        return false;
    }

    /// <summary>The picture of the object with this index in the level's list (UWWorldView.TryGetEntityAt; cleanup plan 2,
    /// phase D2 step W13e).</summary>
    public bool TryGetEntityAt(int piIndex, out UWEntityInfo pOEntity)
    {
        if (mOWorldView != null)
            return mOWorldView.TryGetEntityAt(piIndex, out pOEntity);

        pOEntity = null;
        return false;
    }

    /// <summary>The view of this build - for the smoke run's guard on its registry.</summary>
    public UWWorldView WorldViewForChecks
    {
        get { return mOWorldView; }
    }

    /// <summary>For UWInventory (original: drop/throw an item from the hand) - which
    /// tile lies under a world position (e.g. the player position itself).</summary>
    public UWTilePos WorldPositionToTile(Vector3 pOWorldPosition)
    {
        return UWTileQueries.WorldToTile(pOWorldPosition.x, pOWorldPosition.z);
    }

    /// <summary>
    /// Places a new object of this kind in the centre of a tile. Needed for things that
    /// only come into being during play and for which there is no template in the object list - the
    /// remains of a killed creature, for example.
    /// </summary>
    /// <param name="piQuantity">Count for a stack, or zero for CreateObj's own rule (a stack
    /// of one for a stackable class, else none - UWObjectFactory). A quantity field only holds
    /// what has the quantity bit set - see UWObject.HasQuantity.</param>
    /// <param name="piQuality">Condition from zero to 63, or minus one for CreateObj's 40
    /// (since 2026-10-12; before that minus one left it at 0).</param>
    /// <param name="peArrival">Where in the tile's list it goes (UWWorldEdit.Arrival).</param>
    public bool SpawnObjectById(int piObjectId, int piTileX, int piTileZ, UWWorldEdit.Arrival peArrival,
        int piQuantity = 0, int piQuality = -1)
    {
        return SpawnObjectById(piObjectId, piTileX, piTileZ, piQuantity, piQuality, null, peArrival);
    }

    /// <summary>As above, but at a specific world position within the tile - for
    /// blood and remains that lie where the creature died. Null means tile centre.
    /// </summary>
    /// <param name="peArrival">Where in the tile's list it goes (UWWorldEdit.Arrival).</param>
    /// <param name="pOPrepare">Sets fields on the fresh object before it is placed (the planted
    /// silver tree's tenacious bit, for one).</param>
    /// <param name="piInPlaceAt">The list index for UWWorldEdit.Arrival.InPlace.</param>
    public bool SpawnObjectById(int piObjectId, int piTileX, int piTileZ,
        int piQuantity, int piQuality, Vector3? pOWorldPosition, UWWorldEdit.Arrival peArrival,
        System.Action<UWObject> pOPrepare = null, int piInPlaceAt = -1)
    {
        if (CurrentLevel == null || !fLevelBuilt)
            return false;

        if (!pOWorldPosition.HasValue)
            return Placement.SpawnById(piObjectId, piTileX, piTileZ, peArrival, piQuantity, piQuality, pOPrepare);

        UWObject lOObject = Placement.PrepareNew(piObjectId, piTileX, piTileZ, piQuantity, piQuality, pOPrepare);

        return lOObject != null
            && fSpawnObjectAt(lOObject, piTileX, piTileZ, pOWorldPosition.Value, peArrival, false, piInPlaceAt: piInPlaceAt);
    }

    /// <summary>A new object of this kind with its picture, not yet in the world, or null without
    /// data - the same object SpawnObjectByIdAround puts down (a dead creature's loot, rolled into
    /// its chain before the spill since cleanup step 4.12b, 2026-10-19; UWCritterRemains).</summary>
    public UWObject BuildObject(int piObjectId, int piQuantity, int piQuality)
    {
        return UWDataImporter != null && CurrentLevel != null ? Placement.BuildObject(piObjectId, piQuantity, piQuality) : null;
    }

    /// <summary>A new object of this kind put down around a point - see
    /// SpawnScatteredAround.</summary>
    public bool SpawnObjectByIdAround(int piObjectId, int piQuantity, int piQuality, Vector3 pOCentre,
        int piRadiusEighths, UWTilePos? pOFallbackTile = null, int piOwner = -1)
    {
        UWObject lOObject = BuildObject(piObjectId, piQuantity, piQuality);

        // An owner given (the kind of a corpse, build_corpse) goes into word 3 bits 0-5.
        if (lOObject != null && piOwner >= 0)
            lOObject.Owner = (ushort)(piOwner & 0x3F);

        return lOObject != null && SpawnScatteredAround(lOObject, pOCentre, piRadiusEighths, pOFallbackTile);
    }

    /// <summary>
    /// Puts an object down AROUND a point as the original spills a creature's loot and remains
    /// (UWScatterRules): up to 24 spots within the radius in eighths, each axis rolled on its
    /// own, the first that fits - which may lie in a neighbouring tile; if none fits, the
    /// culling test either takes the object or it lies on the point itself. Returns false when
    /// the object is gone.
    ///
    /// FITS here is the tile part of the original's test: inside the level, not solid, in the
    /// open half of a diagonal, and a floor no higher than the point (a step up refuses it).
    ///
    /// pOFallbackTile: where the object goes - the middle of that tile - if even the point itself
    /// is refused. The original has no such case (put_at adds the object at the point whatever
    /// lies there); ours can meet it when a body's position stands over a wall's tile. Until
    /// 2026-10-12 a random spot of the tile was rolled there, a roll the original never makes
    /// (per user: "as in the original").
    ///
    /// pbStayCentered, pbNoCull: drop_around_place's stay_centered (the point is tried first)
    /// and put_at's nocull (the object is never culled) - place_object at the player's feet.
    ///
    /// THE ORDER IN THE LIST (2026-10-18): a spot found joins its tile's list at the tail, as
    /// drop_around_place's Obj_AddEnd; the point itself, when no spot fitted, at the head, as
    /// put_at's Obj_Add (UWWorldEdit.Arrival PutDown, PutAtPoint).
    ///
    /// pbAvoidWorldContainers: a spot must keep the two radii away from any barrel, chest or
    /// nightstand in its tile - the one piece of the original's object collision taken over
    /// (per user, 2026-09-16: nothing from a spilled barrel comes to rest on the next one).
    ///
    /// pbFitsLikeCanPlace: the whole of drop_around_place's test, can_place against every solid
    /// object (ObjectFitsAt) at piZ - for the rock hammer's pieces, where the original's test
    /// decides how many survive (per user on the original 2026-10-15: "often no piece at all,
    /// it seems to depend on the room").
    /// </summary>
    public bool SpawnScatteredAround(UWObject pOObject, Vector3 pOCentre, int piRadiusEighths,
        UWTilePos? pOFallbackTile = null, bool pbAvoidWorldContainers = false, bool pbStayCentered = false,
        bool pbNoCull = false, bool pbFitsLikeCanPlace = false, int piZ = 0)
    {
        if (pOObject == null || CurrentLevel == null || !fLevelBuilt)
            return false;

        return Placement.ScatterAround(pOObject, UWTileQueries.WorldToEighths(pOCentre.x), UWTileQueries.WorldToEighths(pOCentre.z),
            pOCentre.y, piRadiusEighths, pOFallbackTile, pbAvoidWorldContainers, pbStayCentered, pbNoCull, pbFitsLikeCanPlace, piZ);
    }

    /// <summary>
    /// The player's tile, the centre of the culling (UWWorldEdit.PlayerTile): the motion core's (decision D21 of cleanup
    /// plan 2, 2026-12-04), the session's answer (UWSessionWorld.PlayerTile). Off the map before a core is made: the eye's
    /// object as the loader placed it stood in until phase G step G-f3c-1 (decision D151 (a)).
    /// </summary>
    private static UWTilePos fPlayerTile()
    {
        return fSessionWorld != null ? fSessionWorld.PlayerTile() : new UWTilePos(-100, -100);
    }

    public int PlayerTileColumn
    {
        get
        {
            if (CurrentLevel == null)
                return -1;

            int liX = fPlayerTile().X;

            return liX >= 0 ? liX : -1;
        }
    }

    /// <summary>
    /// Pulls a sub-tile spot (eighths 0 to 7) piRadius eighths away from the edges
    /// behind which something is in the way. The ONE place for this rule - before, it was in
    /// UWWorldCapture for creatures and a second time here for loot (per user, 2026-09-13:
    /// "Didn't we already have that rule somewhere else?").
    ///
    /// In the way is always a solid tile or the edge of the map. With pbIncludeSteps also
    /// a neighbour whose floor at the shared edge lies HIGHER than its own - a
    /// stair step or a ledge. Otherwise loot lay half inside the step (per user,
    /// 2026-09-13: "otherwise the items lie in stairs or higher ground"). Slopes are measured at
    /// the edge, so a ramp that joins flush does not count.
    ///
    /// If a corner reaches into a blocked diagonal neighbour, the spot moves aside on the
    /// X axis (like the original does for creatures, see UWWorldCapture).
    /// </summary>
    public void KeepClearOfEdges(int piTileX, int piTileZ, ref int piX, ref int piY, int piRadius, bool pbIncludeSteps)
    {
        TileQueries.KeepClearOfEdges(piTileX, piTileZ, ref piX, ref piY, piRadius, pbIncludeSteps);
    }

    /// <summary>
    /// For a_create_object trap: the copy of the template keeps the template's position in the tile and HEIGHT
    /// and only moves to the new tile. That is what UW.EXE does (TriggerCreateObjectTrap,
    /// case 7: CopyArray, then MoveObjectToCoordinates with tile times 8 plus xpos/ypos of the
    /// template and its zpos). The reference rolls the spot anew (GetRandomXYZForTile)
    /// and puts everything on the floor - it deviates there. Noticed with Garamon's ghost, whose
    /// template stands at ZPos 24 and floats in the original (per user, 2026-09-13). Nothing ends up
    /// below the floor.
    ///
    /// AT THE TAIL of the tile's list (UWWorldEdit.Arrival.PutDown): the trap's copy goes through
    /// put_at with stay_centered, whose first spot is this one (drop_around_place, Obj_AddEnd), and
    /// the conversation's place_object at a square appends as well (BABLHACK.C, Obj_AddEnd).
    /// </summary>
    public bool SpawnObjectInTileAtTemplatePosition(UWObject pOObject, int piTileX, int piTileZ)
    {
        return pOObject != null && CurrentLevel != null && fLevelBuilt
            && Placement.PlaceAtTemplate(pOObject, piTileX, piTileZ);
    }

    /// <summary>
    /// PUT_AT WITH STAY_CENTERED AT THE TEMPLATE'S SPOT (reported 2026-11-05: on level 3 a
    /// switch near an ankh makes giant rats; toggled several times, all of ours stood in one spot and could not
    /// move, the original's walk off): TRAP_CREATE_OBJECT puts the copy with put_at(x, y, z, obj, 4, 0) and
    /// stay_centered (uw1 event/TRIGGER.C:316, motion/COLLIDE.C drop_around_place) - the template's own fine spot
    /// and height first, then up to 23 random spots within piRange eighths, each axis on its own; the first that
    /// can_place accepts (ObjectFitsAt: the terrain and every solid object, the player and the creatures
    /// included) takes it, at the tail of its tile's list. When none does, the culling test decides, and a copy
    /// it spares goes on the point itself at the head of the list (put_at's Obj_Add). Until then every copy went
    /// onto the template's spot (SpawnObjectInTileAtTemplatePosition), so a second creature stood inside the
    /// first.
    ///
    /// UW2's called-out castle guards stood inside each other in a corridor (hand test 353), two differences to put_at:
    /// the original asks can_place with the copy's own index (Obj_Alloc gave it a mobile slot before), so a creature
    /// copy is a creature mover and both boxes are one narrower (ObjectCheck's isnpc) - ours asked as an object without
    /// a slot, found fewer spots and put more copies on the point; and the culling test is Obj_Elem_Fate(10) over the
    /// object AND what it holds (UWObjectLimitRules.Culls), where ours asked the liquids' test of the id alone.
    /// </summary>
    public bool PutAtTemplatePosition(UWObject pOObject, int piTileX, int piTileZ, int piRange)
    {
        // The next copy of the same press sees this one: its view joined the core's actors as it was placed (ObjectPlaced),
        // so the motion world's bodies hold it (UWMobileWorld; the bridge NoteJustPlaced went in phase D step W6).
        return pOObject != null && CurrentLevel != null && fLevelBuilt
            && Placement.PutAtTemplate(pOObject, piTileX, piTileZ, piRange);
    }

    /// <summary>A thing come to rest on the motion core (UWMotionHost.PlaceAtRest): at the
    /// record's eighth and height, as a lying object - the core has already decided that the
    /// liquid did not take it, so no sinking here. peArrival: Landed for the motion core
    /// (mob_to_static's Obj_Add, the head), InPlace with piInPlaceAt for a thing that only
    /// changed its id where it lay.</summary>
    public bool PlaceRestingObject(UWObject pOObject, int piTileX, int piTileZ, UWWorldEdit.Arrival peArrival,
        int piInPlaceAt = -1)
    {
        return pOObject != null && CurrentLevel != null && fLevelBuilt
            && Placement.PlaceResting(pOObject, piTileX, piTileZ, peArrival, piInPlaceAt);
    }

    /// <summary>Places an object in the centre of a tile - for create traps that give a
    /// target tile instead of a world position (see UWTriggerSystem).
    ///
    /// Does not go through SpawnDroppedObject: its path leads through WorldPositionToTile,
    /// and the tile is known here anyway. The original reason - the conversion was off by
    /// half a tile, which is why the first spawned monster got the floor height of the
    /// neighbouring tile (user, 2026-08-29) - has since been fixed at the root,
    /// see WorldPositionToTile.</summary>
    public bool SpawnObjectInTile(UWObject pOObject, int piTileX, int piTileZ, UWWorldEdit.Arrival peArrival)
    {
        return pOObject != null && CurrentLevel != null && fLevelBuilt
            && Placement.PlaceInTile(pOObject, piTileX, piTileZ, peArrival);
    }

    /// <summary>
    /// Makes the objects of a tile visible that were skipped during the level
    /// build.
    ///
    /// The spawner skips SOLID tiles - what is inside a wall cannot be seen.
    /// If a terrain trap opens such a tile, that has to be caught up: behind the
    /// secret wall on level 3 (tile 48/54) there is a secret door that would otherwise stay
    /// invisible (see UWTriggerSystem).
    ///
    /// ONLY to be called for tiles that were solid before - otherwise the already
    /// visible objects would be created a second time. The entries of the tile list stay untouched,
    /// only the display is added.
    /// </summary>
    /// <returns>How many objects were created.</returns>
    public int SpawnPendingObjectsInTile(int piTileX, int piTileZ)
    {
        if (CurrentLevel == null || !fLevelBuilt)
            return 0;

        UWTile lOTile = CurrentLevel.GetTile(piTileX, piTileZ);

        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid
            || lOTile.ObjectsInTile == null || lOTile.ObjectsInTile.Count == 0 || mOWorldView == null)
            return 0;

        return mOWorldView.SpawnTileObjects(piTileX, piTileZ, lOTile);
    }

    /// <summary>
    /// Removes an object from the world for good - from the object list of its tile and
    /// together with its display: the a_delete object trap (see UWTriggerSystem), a pickup
    /// (UWInventory.RemoveWorldObject until G-f3e-1, folded in on 2026-10-12 - it had its own copy that left
    /// the registry stale), the culling. The session's core world (UWLevelWorld.Remove, phase G step G-f3c-1): what the
    /// tile list held decides (decision D150 (a)); true also when only the picture still held the object until then.
    /// </summary>
    public bool RemoveObjectFromWorld(UWObject pOObject)
    {
        UWGameSession lOSession = UWGameSession.Current;

        return lOSession != null && lOSession.World.OwnWorld.Remove(pOObject);
    }

    /// <summary>
    /// Like SpawnFlyingObject, but as a real 3D MODEL from uw.exe instead of a flat
    /// sprite - for arrows and crossbow bolts (model 0x08, see
    /// UW3DModelImport.ModelIndex.Arrow).
    ///
    /// The rotation comes from the caller: the model lies along its own Y axis, so a
    /// flying arrow must point this axis in the direction of flight.
    ///
    /// Returns null if there is no uw.exe or the model does not load - then the
    /// caller falls back to the sprite.
    /// </summary>
    /// <summary>
    /// EVERYTHING THAT FLIES IS PUT INTO THE WORLD HERE - the player's shot and throw, a
    /// creature's missile, a spell, an arrow trap. The original creates them all through the
    /// one routine PrepareProjectileObject_seg025_791 (callers: MissileRelease_seg025_9F for
    /// the bow, DropOrThrowByPlayer_seg025_355 for the throw, NPCMissileLaunch_seg025_262 for
    /// a creature, ProjectileSpell_seg025_2B1 for a spell), and a shot arrow looks exactly
    /// like a thrown one there. Ours had the choice in three places and the bow's was the odd
    /// one out, which is why a shot arrow flew as a flat picture with its tip to the left
    /// (per user, 2026-09-20). An arrow or a bolt takes the 3D model aimed along the flight,
    /// everything else the object's own picture.
    /// </summary>
    public GameObject SpawnProjectile(int piObjectId, Vector3 pOAt, Vector3 pODirection)
    {
        GameObject lOFlying = null;

        if ((piObjectId == UWObjectMechanics.ArrowObjectId
                || piObjectId == UWObjectMechanics.CrossbowBoltObjectId)
            && pODirection.sqrMagnitude > 0.0001f)
            lOFlying = SpawnFlyingModel(piObjectId, (int)UWDataImport.UW3DModelImport.ModelIndex.Arrow,
                pOAt, Quaternion.LookRotation(pODirection.normalized));

        return lOFlying != null ? lOFlying : SpawnFlyingObject(piObjectId, pOAt);
    }

    public GameObject SpawnFlyingModel(int piObjectId, int piModelIndex, Vector3 pOWorldPosition, Quaternion pORotation)
    {
        if (UWDataImporter == null || mOObjectRoot == null || mO3DModels == null)
            return null;

        // A view-only stand-in from the factory; it enters no list and no save.
        UWObject lOObject = UWObjectFactory.Create(piObjectId, UWDataImporter);

        if (lOObject == null)
            return null;

        int liBefore = mOObjectRoot.transform.childCount;

        UWObjectSpawner lOSpawner = fGetRuntimeSpawner();

        // THE MODEL NEEDS NO CORRECTION: its arrow points along its own +Z, so a caller's
        // LookRotation of the flight direction is already right. A quarter turn tried here on
        // 2026-09-20 made the tip point to the RIGHT; the sideways tip the user saw came from
        // the bow shot, which was a flat picture at the time (see SpawnProjectile).
        GameObject lOSpawned = lOSpawner.SpawnModelAt(lOObject, piModelIndex, pOWorldPosition,
            pORotation, mOObjectRoot.transform);

        if (lOSpawned == null)
            return null;

        UWEntityInfo lOInfo = lOSpawned.GetComponent<UWEntityInfo>();

        if (lOInfo != null)
        {
            lOInfo.CanBePickedUp = false;
            lOInfo.Description = string.Empty;
        }

        // A projectile should not intercept anything - it checks its path itself (see
        // UWProjectileFlight), and a body of its own would get in the way.
        UWPickTarget lOPick = lOSpawned.GetComponent<UWPickTarget>();

        if (lOPick != null)
            lOPick.Met = false;

        if (mOWorldView != null)
            mOWorldView.ApplyRenderModeFrom(liBefore);

        return lOSpawned;
    }

    /// <summary>
    /// Places an object at a world position and returns it, so that the caller can
    /// move it - a spell projectile, for example.
    ///
    /// Like SpawnEffectAt it does NOT belong in the tile's object list and can neither be
    /// picked up nor looked at. Unlike there it does not disappear by itself; whoever
    /// makes it fly takes care of that.
    /// </summary>
    public GameObject SpawnFlyingObject(int piObjectId, Vector3 pOWorldPosition)
    {
        if (UWDataImporter == null || mOObjectRoot == null || CurrentLevel == null)
            return null;

        // A view-only stand-in from the factory; it enters no tile list.
        UWObject lOObject = UWObjectFactory.Create(piObjectId, UWDataImporter);

        if (lOObject == null)
            return null;

        // A projectile does not fall into the lava it starts above - see UWWorldEdit.Place.
        List<GameObject> lONew = fSpawnUnlistedAt(lOObject, pOWorldPosition);

        if (lONew == null)
            return null;

        GameObject lOSpawned = null;

        foreach (GameObject lONode in lONew)
        {
            lOSpawned = lONode;

            lOSpawned.transform.position = pOWorldPosition;

            UWEntityInfo lOInfo = lOSpawned.GetComponent<UWEntityInfo>();

            if (lOInfo != null)
            {
                lOInfo.CanBePickedUp = false;
                lOInfo.Description = string.Empty;
            }
        }

        return lOSpawned;
    }

    /// <summary>
    /// Places a short-lived effect at a world position - a blood splatter on a hit,
    /// for example. The effect disappears by itself after pfSeconds and does not end up in
    /// the tile's object list; it is not an item one could pick up or look
    /// at.
    /// </summary>
    private static readonly int DepthBiasId = UWShaderIds.DepthBias;

    /// <summary>
    /// An effect picture at a world position for some seconds. pfDepthBias, when above 0,
    /// sorts the picture as if it stood that many world units nearer the camera (the billboard
    /// shaders' _DepthBias): the flash on a struck chest stands at the chest's own spot as in
    /// the original, and still draws over the model.
    ///
    /// OFF THE MODEL PATH since 2026-10-12 (decision 8 of the cleanup plan): the effect holds
    /// a static slot while it lives, as put_effect's CreateObj takes one (UWWorldEdit.
    /// TryTakeEffectSlot), and there is no effect when the level has none free - no culling for
    /// it, no tile list, no liquid swallowing it, no registry entry; UWEffectLifetime gives the
    /// slot back when the picture goes.
    /// </summary>
    public bool SpawnEffectAt(int piObjectId, Vector3 pOWorldPosition, float pfSeconds, float pfDepthBias = 0f,
        int piStartFrame = 0)
    {
        return fSpawnEffect(piObjectId, pOWorldPosition, pfSeconds, pfDepthBias, piStartFrame, NoEffectToken);
    }

    /// <summary>No slot taken before: SpawnEffectAt takes its own.</summary>
    private const int NoEffectToken = -1;

    /// <summary>
    /// THE SLOT AT THE BLOW (cleanup plan 2, G-d3, 2026-12-18): put_effect takes its object as the blow lands; a picture
    /// that comes later (the melee's blood after the swing's delay, UWHitFeedback) takes the slot now and hands the token
    /// to SpawnEffectWithSlot. False when the level has none free - there is no effect then, as in the original. Until
    /// G-d3 the slot was taken only when the delayed picture came.
    /// </summary>
    public bool TryTakeEffectSlot(out int piToken)
    {
        piToken = NoEffectToken;

        return WorldEdit != null && CurrentLevel != null && WorldEdit.TryTakeEffectSlot(out piToken);
    }

    /// <summary>SpawnEffectAt with the slot taken at the blow (TryTakeEffectSlot). A slot the level gave up meanwhile (a
    /// level change wiped it) spawns nothing; a failed spawn gives the slot back.</summary>
    public bool SpawnEffectWithSlot(int piToken, int piObjectId, Vector3 pOWorldPosition, float pfSeconds, float pfDepthBias = 0f)
    {
        if (WorldEdit == null || !WorldEdit.HoldsEffectSlot(piToken))
            return false;

        return fSpawnEffect(piObjectId, pOWorldPosition, pfSeconds, pfDepthBias, 0, piToken);
    }

    private bool fSpawnEffect(int piObjectId, Vector3 pOWorldPosition, float pfSeconds, float pfDepthBias, int piStartFrame,
        int piTakenToken)
    {
        if (UWDataImporter == null || mOObjectRoot == null || CurrentLevel == null || mOWorldView == null)
        {
            fGiveBackEffectSlot(piTakenToken);

            return false;
        }

        // A view-only stand-in from the factory, as put_effect makes one with CreateObj
        // (EFFECT.C); it enters no list and no save.
        UWObject lOObject = UWObjectFactory.Create(piObjectId, UWDataImporter);

        UWTilePos lOAt;
        UWTile lOTile;

        if (lOObject == null || !fFindUnlistedTile(pOWorldPosition, out lOAt, out lOTile))
        {
            fGiveBackEffectSlot(piTakenToken);

            return false;
        }

        int liToken = piTakenToken;

        if (liToken == NoEffectToken && !WorldEdit.TryTakeEffectSlot(out liToken))
            return false;

        fSetUnlistedRecord(lOObject, pOWorldPosition, lOAt, lOTile);

        List<GameObject> lONew = mOWorldView.SpawnUnlisted(lOObject, lOAt.X, lOAt.Y, lOTile, false);

        if (lONew.Count == 0)
            WorldEdit.ReleaseEffectSlot(liToken);

        // Everything that was built gets its expiry time.
        foreach (GameObject lOSpawned in lONew)
        {
            // Bring back to the given height: the record lies at the floor height of its
            // tile, as for a dropped item.
            // A blood splatter belongs where the hit happened, though - in the original
            // it appears on the enemy, not at its feet (per user, 2026-08-30).
            lOSpawned.transform.position = pOWorldPosition;

            UWEntityInfo lOInfo = lOSpawned.GetComponent<UWEntityInfo>();

            // No look, no pickup: a blood splatter is not an item.
            if (lOInfo != null)
            {
                lOInfo.CanBePickedUp = false;
                lOInfo.Description = string.Empty;
            }

            UWPickTarget lOPick = lOSpawned.GetComponent<UWPickTarget>();

            if (lOPick != null)
                lOPick.Met = false;

            if (pfDepthBias > 0f)
            {
                foreach (Renderer lORenderer in lOSpawned.GetComponentsInChildren<Renderer>())
                {
                    MaterialPropertyBlock lOBlock = new MaterialPropertyBlock();

                    lORenderer.GetPropertyBlock(lOBlock);
                    lOBlock.SetFloat(DepthBiasId, pfDepthBias);
                    lORenderer.SetPropertyBlock(lOBlock);
                }
            }

            // add_animobj's start picture (a flame of fireball_effect starts on 0 to 2).
            if (piStartFrame > 0)
            {
                UWAnimatedBillboard lOAnimated = lOSpawned.GetComponentInChildren<UWAnimatedBillboard>();

                if (lOAnimated != null)
                    lOAnimated.StartAt(piStartFrame);
            }

            lOSpawned.AddComponent<UWEffectLifetime>().Hold(WorldEdit, liToken);

            Destroy(lOSpawned, pfSeconds);
        }

        return true;
    }

    private void fGiveBackEffectSlot(int piToken)
    {
        if (piToken != NoEffectToken && WorldEdit != null)
            WorldEdit.ReleaseEffectSlot(piToken);
    }

    /// <summary>
    /// For UWInventory (original: drop/throw an item from the hand, see UWItemDrag) -
    /// converts a CONTINUOUS world position into its tile, adds the object there
    /// to the tile object list (so it persists across the next level change) and
    /// immediately creates the visible GameObject, just as in the normal level build
    /// (fSpawnObjects) - only for a single object. ZPos is computed back from the floor height of the
    /// target tile (see UWWorldScale.ZPosStep) - so the object lies
    /// flat on the floor, without throw physics/arc. XPos/YPos (position within the
    /// tile, 0..7) are computed back from THE SAME world position instead of being fixed to the
    /// centre.
    ///
    /// Deliberately continuous instead of "player tile + a step direction snapped to 8
    /// directions": if the player stands close to a tile boundary, "his own
    /// (roughly rounded) tile plus one direction step" deviates slightly from "where the actual
    /// view direction points from his REAL position" - confirmed by a user test on exactly
    /// such a case (player at x=31.56, looking almost south with a slight
    /// west component -> correct would be the diagonal SW neighbour tile, but the tile-step variant
    /// landed on the purely southern neighbour tile).
    ///
    /// Returns false (item stays stuck to the cursor, see UWItemDrag) if the target tile
    /// is solid - a throw into a wall does not simply fall to the floor in front of it. With
    /// pbRequireFlatFloor a sloped tile (slope_n/e/s/w) or a
    /// diagonal tile (half wall, half floor) is also invalid - confirmed from the original:
    /// dropping (not throwing) does not work there, otherwise the object could get stuck in the wall part of the
    /// tile.
    ///
    /// A THROWN item does not come through here any more: it flies on the motion core and
    /// lands via PlaceRestingObject (UWMotionHost.PlaceAtRest, since 2026-10-05).
    ///
    /// peArrival: PutDown for what the player puts down (ReturnObject's Obj_AddEnd, the tail),
    /// Created for what a spell conjures on the spot (creat_spell's Obj_Add, the head).
    ///
    /// pbPutDown: the player's own drop - the wall distance rule (fTrySnapOutOfRock). piRestZPos: the top
    /// of what the core's can_place stood it on (a bridge's planks, a table; UWMobileWorld.FindDropSpot),
    /// -1 for the floor of the spot. Until phase D2 W10b (2026-12-02) a ray down onto the drawn bridges
    /// found that height here.
    /// </summary>
    public bool SpawnDroppedObject(UWObject pOObject, Vector3 pOWorldPosition, bool pbRequireFlatFloor,
        UWWorldEdit.Arrival peArrival, int? piHeading = null, bool pbCanSinkInLiquid = true, bool pbPutDown = false,
        int piRestZPos = -1)
    {
        if (pOObject == null || CurrentLevel == null || !fLevelBuilt)
            return false;

        // A thrown item lies in the view direction - see HeadingFromDirection.
        //
        // ONLY FOR WHAT REALLY NEEDS ITS DIRECTION. For everything else the same field
        // holds what the lore check found out about the item (see
        // UWLoreCheck) - dropping would overwrite that and randomly identify a piece
        // or make it unidentified again. The reference does not set the direction on
        // dropping at all; it only does so for creatures, projectiles and bridges.
        if (piHeading.HasValue
            && !UWLoreCheck.CanBeIdentified(pOObject,
                UWDataImporter != null ? UWDataImporter.CommonObjectProperties : null))
            pOObject.Heading = (ushort)(piHeading.Value & 7);

        UWTilePos lOTargetTile = WorldPositionToTile(pOWorldPosition);

        // Put down by the player: the same wall distance rule as a thrown item - see
        // fTrySnapOutOfRock.
        if (pbPutDown && CurrentLevel != null && CurrentLevel.TileData != null
            && !fTrySnapOutOfRock(ref pOWorldPosition, lOTargetTile.X, lOTargetTile.Y, pOObject.ID))
            return false;

        return fSpawnObjectAt(pOObject, lOTargetTile.X, lOTargetTile.Y, pOWorldPosition, peArrival,
            pbRequireFlatFloor, pbCanSinkInLiquid, piRestZPos);
    }

    /// <summary>
    /// Converts a world direction into the eight headings of the original.
    ///
    /// Heading 0 is north, counted clockwise - the same count with which
    /// the object build rotates a model (UWObjectSpawner: heading times 45 degrees) and with which
    /// the arrow trap aims.
    /// </summary>
    public static int HeadingFromDirection(Vector3 pODirection)
    {
        Vector3 lOFlat = new Vector3(pODirection.x, 0f, pODirection.z);

        if (lOFlat.sqrMagnitude < 0.0001f)
            return 0;

        float lfYaw = Mathf.Atan2(lOFlat.x, lOFlat.z) * Mathf.Rad2Deg;

        return UWHeadings.DegreesToEighth(lfYaw);
    }

    /// <summary>
    /// Whether a point lies in rock: in a solid tile, in the solid half of a diagonal tile, or
    /// outside the level. Answered from the tile data, not from the collision meshes - a
    /// sweep ignores surfaces it already touches, and a thrown item that slipped through a
    /// diagonal wall that way fell out of the level (per user, 2026-09-15).
    ///
    /// pONormal: the face of the rock the point came through from pOFrom, horizontal - the
    /// diagonal itself, or the side of the solid tile that was crossed.
    /// </summary>
    public bool IsInsideRock(Vector3 pOPoint, Vector3 pOFrom, out Vector3 pONormal)
    {
        pONormal = Vector3.zero;

        if (CurrentLevel == null || CurrentLevel.TileData == null)
            return false;

        // The floor, as the original takes a tile (pos >> 8) and as WorldToTile does - NOT
        // clamped: outside the map there is no tile, and that counts as rock below. Until
        // 2026-10-12 this rounded (decision 20 of the cleanup plan).
        int liX = UWUnits.WorldAxisToTile(pOPoint.x);
        int liZ = UWUnits.WorldAxisToTile(pOPoint.z);

        UWTilePos lOFrom = WorldPositionToTile(pOFrom);

        // Outside the level (no tile) counts as rock, like a solid tile.
        UWTile lOTile = CurrentLevel.GetTile(liX, liZ);

        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
        {
            pONormal = fCrossedSide(lOFrom, liX, liZ);

            return true;
        }

        // Position in the tile from -1 to 1, centre at zero, +z is north.
        float lfX = (pOPoint.x - UWUnits.TileCentreToWorldAxis(liX)) / UWWorldScale.TileHalfSize;
        float lfZ = (pOPoint.z - UWUnits.TileCentreToWorldAxis(liZ)) / UWWorldScale.TileHalfSize;

        // The open half is named by the type - the floor triangle lies there (UWLevelMeshBuilder).
        Vector3 lOOpen;

        switch (lOTile.TileType)
        {
            case UWTile.TileTypeEnum.diagonal_ne: lOOpen = new Vector3(1f, 0f, 1f); break;
            case UWTile.TileTypeEnum.diagonal_nw: lOOpen = new Vector3(-1f, 0f, 1f); break;
            case UWTile.TileTypeEnum.diagonal_se: lOOpen = new Vector3(1f, 0f, -1f); break;
            case UWTile.TileTypeEnum.diagonal_sw: lOOpen = new Vector3(-1f, 0f, -1f); break;
            default: return false;
        }

        if ((lfX * lOOpen.x) + (lfZ * lOOpen.z) >= 0f)
            return false;

        pONormal = lOOpen.normalized;

        return true;
    }

    /// <summary>
    /// Puts a world position onto the grid point the item will be stored at (fGetSubTilePos), so
    /// that it keeps the WALL DISTANCE RULE (KeepClearOfEdges, item radius, at least one eighth,
    /// steps included - the same as scattered loot) and does not lie in rock (the solid half of a
    /// diagonal tile). If the pulled-in point is still in rock, the nearest grid point of the tile
    /// that satisfies both is taken. Returns false if the tile has none.
    /// </summary>
    private bool fTrySnapOutOfRock(ref Vector3 pOWorldPosition, int piTileX, int piTileZ, int piObjectId)
    {
        int liRadius = UWPlacement.PlacementRadius(TileQueries, piObjectId);

        int liGridX = fGetSubTilePos(pOWorldPosition.x, piTileX);
        int liGridZ = fGetSubTilePos(pOWorldPosition.z, piTileZ);

        KeepClearOfEdges(piTileX, piTileZ, ref liGridX, ref liGridZ, liRadius, true);

        Vector3 lONormal;
        Vector3 lOSnapped = fGridPointToWorld(liGridX, liGridZ, piTileX, piTileZ, pOWorldPosition.y);

        if (!IsInsideRock(lOSnapped, lOSnapped, out lONormal))
        {
            pOWorldPosition = lOSnapped;

            return true;
        }

        bool lbFound = false;
        float lfBest = float.MaxValue;
        Vector3 lOBest = pOWorldPosition;

        for (int liX = 0; liX < 8; liX++)
        {
            for (int liZ = 0; liZ < 8; liZ++)
            {
                int liClearX = liX;
                int liClearZ = liZ;

                KeepClearOfEdges(piTileX, piTileZ, ref liClearX, ref liClearZ, liRadius, true);

                if (liClearX != liX || liClearZ != liZ)
                    continue;

                Vector3 lOAt = fGridPointToWorld(liX, liZ, piTileX, piTileZ, pOWorldPosition.y);

                if (IsInsideRock(lOAt, lOAt, out lONormal))
                    continue;

                float lfDistance = (lOAt - pOWorldPosition).sqrMagnitude;

                if (lfDistance < lfBest)
                {
                    lfBest = lfDistance;
                    lOBest = lOAt;
                    lbFound = true;
                }
            }
        }

        pOWorldPosition = lOBest;

        return lbFound;
    }

    /// <summary>The world point of a sub-tile grid position - the inverse of fGetSubTilePos, on
    /// the one eighth-spot formula. Until 2026-10-12 this added the spawner's 0.1 draw offset
    /// (the +3.85 copy); fGetSubTilePos rounds to the nearest spot, so the stored position is
    /// the same without it, and the drawn body gets its offset from the spawner alone.</summary>
    private static Vector3 fGridPointToWorld(int piX, int piZ, int piTileX, int piTileZ, float pfHeight)
    {
        return new Vector3(
            UWUnits.SubTileToWorldAxis(piTileX, piX),
            pfHeight,
            UWUnits.SubTileToWorldAxis(piTileZ, piZ));
    }

    /// <summary>The side of tile (piX, piZ) that faces the tile the point came from.</summary>
    private static Vector3 fCrossedSide(UWTilePos pOFrom, int piX, int piZ)
    {
        int liDx = piX - pOFrom.X;
        int liDz = piZ - pOFrom.Y;

        if (Mathf.Abs(liDx) >= Mathf.Abs(liDz) && liDx != 0)
            return new Vector3(-Mathf.Sign(liDx), 0f, 0f);

        if (liDz != 0)
            return new Vector3(0f, 0f, -Mathf.Sign(liDz));

        return Vector3.zero;
    }

    /// <summary>
    /// Whether an item may be put down at this spot - the tile checks of
    /// SpawnDroppedObject without spawning anything, so that the caller can still change the
    /// item (put out a light) before it appears in the world.
    /// </summary>
    public bool CanDropAt(Vector3 pOWorldPosition, bool pbRequireFlatFloor)
    {
        UWTilePos lOTile = WorldPositionToTile(pOWorldPosition);

        return CurrentLevel != null && Placement.CanDropAt(lOTile.X, lOTile.Y, pbRequireFlatFloor);
    }

    /// <summary>Shared core of SpawnDroppedObject, SpawnObjectInTile and the other Spawn/Drop
    /// methods that put an object into a tile list (SpawnObjectById, SpawnScatteredAround,
    /// SpawnObjectInTileAtTemplatePosition, PlaceRestingObject). The target tile
    /// is PASSED IN instead of being determined here from the world position: whoever already
    /// knows the tile should not have to recompute it via a round trip (see
    /// SpawnObjectInTile). The fine position and the height come from the world position here;
    /// the slot, the lists and the liquid are UWWorldEdit.Place's, the picture UWWorldView's; where
    /// in the tile's list it goes is peArrival's (UWWorldEdit.Arrival, piInPlaceAt for InPlace).</summary>
    private bool fSpawnObjectAt(UWObject pOObject, int liTileX, int liTileZ, Vector3 pOWorldPosition,
        UWWorldEdit.Arrival peArrival, bool pbRequireFlatFloor, bool pbCanSinkInLiquid = true, int piMinimumZPos = -1,
        int piInPlaceAt = -1)
    {
        return Placement.PlaceAtFloor(pOObject, liTileX, liTileZ, fGetSubTilePos(pOWorldPosition.x, liTileX),
            fGetSubTilePos(pOWorldPosition.z, liTileZ), Placement.FloorZPosAtPoint(liTileX, liTileZ, pOWorldPosition.x, pOWorldPosition.z),
            peArrival, pbRequireFlatFloor, pbCanSinkInLiquid, piMinimumZPos, piInPlaceAt);
    }

    /// <summary>
    /// The picture of a flying projectile at a world position: the record's place as fSpawnObjectAt
    /// gives it, but no tile list, no animation list and so no save; the picture is drawn as if
    /// appended to its tile (UWWorldView.SpawnUnlisted) and registered. It does not sink - it
    /// does not lie there. Null when the point lies in a solid tile. No slot: the flight's room is
    /// the core's since phase G step G-a2 (UWMobileWorld.HasRoomForFlight, 2026-12-17); this
    /// picture asked UWWorldEdit.ReserveSlot for a static slot until then and culled for it.
    /// </summary>
    private List<GameObject> fSpawnUnlistedAt(UWObject pOObject, Vector3 pOWorldPosition)
    {
        UWTilePos lOAt;
        UWTile lOTile;

        if (pOObject == null || mOWorldView == null || !fFindUnlistedTile(pOWorldPosition, out lOAt, out lOTile))
            return null;

        fSetUnlistedRecord(pOObject, pOWorldPosition, lOAt, lOTile);

        return mOWorldView.SpawnUnlisted(pOObject, lOAt.X, lOAt.Y, lOTile, true);
    }

    /// <summary>The tile under a world point, unless it is solid or off the level.</summary>
    private bool fFindUnlistedTile(Vector3 pOWorldPosition, out UWTilePos pOAt, out UWTile pOTile)
    {
        pOAt = WorldPositionToTile(pOWorldPosition);
        pOTile = CurrentLevel != null ? CurrentLevel.GetTile(pOAt.X, pOAt.Y) : null;

        return pOTile != null && pOTile.TileType != UWTile.TileTypeEnum.solid;
    }

    /// <summary>A view-only stand-in's record: its tile, the nearest eighth spot and the floor
    /// height there, as fSpawnObjectAt gives a placed object.</summary>
    private void fSetUnlistedRecord(UWObject pOObject, Vector3 pOWorldPosition, UWTilePos pOAt, UWTile pOTile)
    {
        pOObject.TileX = pOAt.X;
        pOObject.TileY = pOAt.Y;
        pOObject.XPos = fGetSubTilePos(pOWorldPosition.x, pOAt.X);
        pOObject.YPos = fGetSubTilePos(pOWorldPosition.z, pOAt.Y);
        pOObject.ZPos = UWUnits.WorldToZPos(fGetFloorHeightAt(pOTile, pOWorldPosition.x, pOWorldPosition.z, pOAt.X, pOAt.Y));
    }

    /// <summary>How long the splash picture stays. The original spawns the class-7 object with
    /// an animation duration of 3 and has no seconds anywhere; the port has no frame timing
    /// for effects, so this is the length of the blow effects.</summary>
    public const float SplashEffectSeconds = 0.6f;

    /// <summary>
    /// Whether this tile holds water.
    ///
    /// The tile data only know their floor texture; which texture is water is stored in
    /// TERRAIN.DAT (uw-formats.txt 4.9, value 0x0010). In UW1 these are floor textures
    /// 16 and 17.
    /// </summary>
    public bool IsWaterTile(UWTile pOTile)
    {
        return TileQueries.IsWaterTile(pOTile);
    }

    /// <summary>Whether this tile carries lava - TERRAIN.DAT value 0x0020, in UW1 the
    /// floor textures 23 to 25 on levels 6 to 9.</summary>
    public bool IsLavaTile(UWTile pOTile)
    {
        return TileQueries.IsLavaTile(pOTile);
    }

    /// <summary>Floor that can swallow a dropped item.</summary>
    public bool IsDestructiveTile(UWTile pOTile)
    {
        return IsWaterTile(pOTile) || IsLavaTile(pOTile);
    }

    /// <summary>
    /// Floor height under a world position, correctly interpolated on a slope.
    ///
    /// Public version of fGetFloorHeightAt for everyone who only has a point and
    /// no tile: the save game writer, for example (see
    /// UWSavegameWriter.Save). If the point lies outside the level or on a
    /// solid tile, zero is returned.
    /// </summary>
    public float GetFloorHeightAt(Vector3 pOWorldPosition)
    {
        return TileQueries.FloorHeightAt(pOWorldPosition.x, pOWorldPosition.z);
    }

    /// <summary>Inverse of the object placement in UWObjectSpawner.fGetObjectPosition
    /// (UWViewpoint.SubTileToWorld plus the 0.1 draw offset), i.e. the
    /// "tile*TileSize - TileHalfSize + 0.1 + subPos*SubTileStep + SubTileOffset" formula: which of the 8
    /// fixed grid spots (0..7) within the tile is closest to a world
    /// coordinate.</summary>
    private static ushort fGetSubTilePos(float pfWorldCoordinate, int piTileIndex)
    {
        return UWTileQueries.WorldToSubTile(pfWorldCoordinate, piTileIndex);
    }

    /// <summary>
    /// Floor height at a specific world position within a tile - on a
    /// slope (slope_n/e/s/w) the real height varies between FloorHeight (low
    /// edge) and FloorHeight+Slope (high edge), linearly interpolated across the tile,
    /// just as UWLevelMeshBuilder.fCreateVertex does for the floor mesh itself. A
    /// thrown item that is simply placed at the flat FloorHeight
    /// would otherwise be stuck in the floor on a slope depending on its landing position - confirmed from the
    /// original: it must lie correctly on the slope.
    /// </summary>
    private static float fGetFloorHeightAt(UWTile pOTile, float pfWorldX, float pfWorldZ, int piTileX, int piTileZ)
    {
        return UWTileQueries.FloorHeightAt(pOTile, pfWorldX, pfWorldZ, piTileX, piTileZ);
    }

    private static bool fIsUnevenFloor(UWTile.TileTypeEnum peType)
    {
        return UWTileQueries.IsUnevenFloor(peType);
    }

    /// <summary>
    /// Places a WARD RUNE in a tile - the Rune of Warding spell (see UWSummonSpellRules): the
    /// original's cast_trap_spell, a move trigger and an a_ward trap in the tile's list
    /// (UWTrapRules.CastTrapSpell). Any tile, a wall included. False when the level had no slot.
    ///
    /// NO TRIGGER VOLUME since 2026-10-12: the trigger carries flags 8, so the creatures' motion
    /// sets it off as any move trigger (UWSessionMotion.TriggerMove), and the player never
    /// does. Until then the trigger had flags 0 and UWMoveTrigger polled the creatures around it.
    /// </summary>
    public bool SpawnWardRune(int piTileX, int piTileZ)
    {
        if (CurrentLevel == null || WorldEdit == null)
            return false;

        return UWTrapRules.CastTrapSpell(WorldEdit, UWDataImporter != null ? UWDataImporter.CommonObjectProperties : null,
            piTileX, piTileZ, UWObjectMechanics.WardTrapId);
    }

    /// <summary>The player is an object himself - number 63, checked at object slot 1
    /// of all nine levels. His radius is in comobj.dat like everyone else's.</summary>
    public const int PlayerObjectId = UWTileQueries.PlayerObjectId;

    /// <summary>
    /// How far a trigger reaches, per axis and in world units: its own radius plus
    /// that of the player. For the a_move trigger that is (2 + 2) * 8 = 32, i.e. half a
    /// tile in each direction.
    ///
    /// Without an entry it stays at half a tile - better too generous than a
    /// trigger that never fires.
    /// </summary>
    public float GetTriggerReach(int piObjectId)
    {
        return fGetTriggerReach(piObjectId);
    }

    private float fGetTriggerReach(int piObjectId)
    {
        return TileQueries.TriggerReach(piObjectId);
    }

    private int fGetObjectRadius(int piObjectId)
    {
        return TileQueries.ObjectRadius(piObjectId);
    }

    private void fCreateObjectMaterials()
    {
        if (mOObjectAtlas == null)
            return;

        float lfAmbient = fGetAmbientFloor();
        float lfPointLightCap = fGetObjectPointLightCap();

        Shader lOBillboardShader = Shader.Find("UW/Billboard");
        Shader lODecalShader = Shader.Find("UW/Decal");

        if (lOBillboardShader == null || lODecalShader == null)
        {
            Debug.LogError("UW object shaders not found.");
            return;
        }

        mOBillboardMaterial = new Material(lOBillboardShader);

        // Item sprites are not covered by their own tile either - a thrown item does not vanish
        // into the wall in the original (per user, 2026-09-22; see UWOwnTile).
        UWOwnTile.Enable(mOBillboardMaterial);
        UWOwnTile.SetGlobals();
        mOBillboardMaterial.name = "UW Objects";
        mOBillboardMaterial.mainTexture = mOObjectAtlas.Atlas;
        mOBillboardMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        mOBillboardMaterial.SetFloat(UWShaderIds.PointLightCap, lfPointLightCap);

        // Translucent sprites (mist, ghosts - see UWTransparencyTables) use
        // the same shader, only with a different blend state: alpha blending instead of a hard
        // cutoff, no depth writing, and drawn in the transparent queue, so that the
        // wall behind is already there. The cutoff stays just above zero, so that fully
        // transparent pixels are still discarded.
        mOTranslucentBillboardMaterial = new Material(lOBillboardShader);
        mOTranslucentBillboardMaterial.name = "UW Objects (translucent)";
        mOTranslucentBillboardMaterial.mainTexture = mOObjectAtlas.Atlas;
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.PointLightCap, lfPointLightCap);
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.Cutoff, 0.01f);
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.SrcBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.DstBlend, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mOTranslucentBillboardMaterial.SetFloat(UWShaderIds.ZWrite, 0f);
        mOTranslucentBillboardMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        // THE OWN TILE DOES NOT COVER THEM EITHER (2026-09-28): the solid sprites and every
        // creature, ghosts included, had the rule since 2026-09-22 - the translucent ITEMS (the
        // mist, the smoke) did not, and a cloud beside a wall lost the part that reached into it.
        // Without depth writing the depth the rule gives still decides the depth test.
        UWOwnTile.Enable(mOTranslucentBillboardMaterial);

        // The solid-colour faces of the 3D models. In the colour path a copy of the
        // decal material, only under its own name - the separation is only needed
        // in the palette renderer, where these faces have their own shader
        // (UW/ModelPalette).
        //
        // UW/DECAL AND NOT UW/BILLBOARD. The billboard shader turns towards the camera in the vertex stage
        // and reads no vertex colour; set on it the models rotated
        // like sprites and turned white, because the solid-colour faces carry their colour exactly there
        // (per user, 2026-09-05). These faces always went through the
        // decal material - see UWObjectSpawner.fResolve, where pbBillboard is false for
        // 3D models.
        mOModelSolidMaterial = new Material(lODecalShader);
        mOModelSolidMaterial.name = "UW Model Faces";
        mOModelSolidMaterial.mainTexture = mOObjectAtlas.Atlas;
        mOModelSolidMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        mOModelSolidMaterial.SetFloat(UWShaderIds.PointLightCap, lfPointLightCap);

        // A model's own tile does not hide it (UWOwnTile, per user 2026-09-22, the shrine) - only
        // on this material, not on the portcullis or any decal.
        UWOwnTile.Enable(mOModelSolidMaterial);

        // The portcullis. So far like the model faces; it only has its own
        // material because a question is still open there.
        //
        // BACK FACES ARE CULLED, unlike everything else on this shader.
        // A bar consists of two opposing faces; drawn double-sided one always saw
        // both, and the one facing away lay next to it as a second edge (per user,
        // 2026-09-05). With culling exactly one remains per view direction.
        //
        // STILL OPEN is a finer observation: in the original, for ONE of the
        // bar colours one sees the face turned away instead of the one facing the viewer, so its winding there
        // is reversed. That cannot be handled in the material, because it affects all faces
        // equally - for that the triangles of exactly this colour would have to be flipped.
        // CullMode.Front would reproduce the coarse version, in case the whole grid
        // is affected after all.
        mOPortcullisMaterial = new Material(lODecalShader);
        mOPortcullisMaterial.name = "UW Portcullis";
        mOPortcullisMaterial.mainTexture = mOObjectAtlas.Atlas;
        mOPortcullisMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        mOPortcullisMaterial.SetFloat(UWShaderIds.PointLightCap, lfPointLightCap);
        mOPortcullisMaterial.SetFloat(UWShaderIds.Cull, (float)UnityEngine.Rendering.CullMode.Back);

        mODecalMaterial = new Material(lODecalShader);
        mODecalMaterial.name = "UW Decal";

        // A picture on a wall casts no shadow; the model faces, the door leaves and the portcullis do (UW/Decal's
        // ShadowCaster pass; the copies of this material for model faces and doors switch it on again, UWObjectSpawner).
        mODecalMaterial.SetShaderPassEnabled(ShadowCasterPass, false);
        mODecalMaterial.mainTexture = mOObjectAtlas.Atlas;
        mODecalMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        mODecalMaterial.SetFloat(UWShaderIds.PointLightCap, lfPointLightCap);

        // THE PALETTE INDEX FOR REMASTERED (UWHallucination.hlsl): the hallucination's pictures and
        // the ghosts' tables need it there too - from the index atlas for sprites and decals, from
        // the vertex for the model faces and the portcullis. The palette path swaps these
        // materials and sets its own.
        foreach (Material lOMaterial in new[] { mOBillboardMaterial, mOTranslucentBillboardMaterial, mODecalMaterial })
            lOMaterial.SetTexture(UWShaderIds.IndexTex, mOObjectAtlas.IndexAtlas != null ? mOObjectAtlas.IndexAtlas : Texture2D.blackTexture);

        mOModelSolidMaterial.SetFloat(UWShaderIds.VertexIndex, 1f);
        mOPortcullisMaterial.SetFloat(UWShaderIds.VertexIndex, 1f);

        // THE FACES SEEN FROM ONE SIDE (per user 2026-11-22, the bridges of the second game's Void): a model face lying in
        // the plane of its back-face test is drawn by the original only from the side the test shows (UW3DModelLayering.
        // FaceFronts); the spawner winds it towards that side and puts it on this copy, which culls its back.
        mOModelSolidFrontMaterial = new Material(mOModelSolidMaterial);
        mOModelSolidFrontMaterial.name = "UW Model Faces (front only)";
        mOModelSolidFrontMaterial.SetFloat(UWShaderIds.Cull, (float)UnityEngine.Rendering.CullMode.Back);
    }

    private static FilterMode fGetFilterMode()
    {
        return UWSettings.Instance != null ? UWSettings.Instance.TextureFilterMode : FilterMode.Point;
    }

    /// <summary>The xBR texture scaling (per user 2026-11-22; since 2026-11-25 the textures' look, UWTextureLook): xBR twice,
    /// 4x, on the colour array of walls, floors and ceilings; 0 without. The palette path's index array is not touched.</summary>
    private static int fTextureScalePasses()
    {
        return UWTextureLook.ScalesByXbr(UWUserSettings.TextureLook) ? 2 : 0;
    }

    /// <summary>The sprites' xBR (per user 2026-11-22; since 2026-11-25 the textures' look): creatures and things scaled 4x
    /// when the look scales by xBR and Remastered is the mode at the load; the palette path reads the index atlases, which
    /// only grow, so it draws as before.</summary>
    private static int fSpriteScalePasses()
    {
        return UWTextureLook.ScalesByXbr(UWUserSettings.TextureLook) && UWGraphicsDetail.Mode == UWGraphicsDetail.ModeEnum.Remastered
            ? UWSpriteXbr.Passes : 0;
    }

    /// <summary>The walls', floors' and ceilings' colour array's filter by the textures' look (per user 2026-11-25): bilinear
    /// for Smooth, as the 2012 version's textures, else the project's mode. The palette path's index array is not
    /// touched.</summary>
    private static FilterMode fGetWorldFilterMode()
    {
        return UWTextureLook.Filter(UWUserSettings.TextureLook) == UWTextureLook.FilterEnum.Smooth ? FilterMode.Bilinear : fGetFilterMode();
    }

    /// <summary>The floors (32 square in a 64 slice) enlarged bilinear for Smooth (per user 2026-11-25 with a picture: the floor
    /// stayed pixelated while the wall was smooth - enlarged by the nearest pixel, the filter only blended the 2x2 blocks'
    /// seams), as the 2012 version filtered each floor at its own size.</summary>
    private static bool fSmoothEnlarge()
    {
        return UWTextureLook.Filter(UWUserSettings.TextureLook) == UWTextureLook.FilterEnum.Smooth;
    }

    /// <summary>The sprites' filter (UWShaderIds.SpriteFilter) while Remastered draws: at once, with no rebuild - the shaders
    /// blend the atlases' texels themselves.</summary>
    public static float SpriteFilter =>
        UWGraphicsDetail.Mode == UWGraphicsDetail.ModeEnum.Remastered ? (float)UWTextureLook.Filter(UWUserSettings.TextureLook) : 0f;

    /// <summary>The textures' look at once (per user 2026-11-25): with another xBR the shared colour array built anew at the
    /// chosen size, handed to the dungeon material, and water and lava's rotation set up again for it, the old array freed;
    /// with the same, only its filter. The sprites' filter follows in the render path's tick, their xBR at the next load.</summary>
    public void ApplyTextureLook()
    {
        if (UWDataImporter == null || mODungeonMaterial == null)
            return;

        if (msiSharedScalePasses == fTextureScalePasses() && msbSharedSmoothEnlarge == fSmoothEnlarge())
        {
            if (msOSharedTextureArray != null)
                msOSharedTextureArray.filterMode = fGetWorldFilterMode();

            return;
        }

        Texture2DArray lOOld = msOSharedTextureArray;

        msiSharedScalePasses = fTextureScalePasses();
        msbSharedSmoothEnlarge = fSmoothEnlarge();
        msOSharedTextureArray = UWTextureArrayBuilder.Build(UWDataImporter, fGetWorldFilterMode(), msiSharedScalePasses,
            msbSharedSmoothEnlarge);
        mOTextureArray = msOSharedTextureArray;
        mODungeonMaterial.SetTexture(UWShaderIds.TexArray, mOTextureArray);
        fStartTextureAnimation();

        if (lOOld != null && lOOld != msOSharedTextureArray)
            Destroy(lOOld);
    }

    private static float fGetAmbientFloor()
    {
        return (UWSettings.Instance != null ? UWSettings.Instance.AmbientFloor : 0.08f) * Mathf.Max(0f, UWUserSettings.AmbientLight);
    }

    /// <summary>The materials' base brightness anew, after the viewer's ambient light changed
    /// (UWLighting).</summary>
    public void RefreshAmbientFloor()
    {
        float lfAmbient = fGetAmbientFloor();

        foreach (Material lOMaterial in new[] { mODungeonMaterial, mOBillboardMaterial, mOTranslucentBillboardMaterial,
            mOModelSolidMaterial, mOModelSolidFrontMaterial, mOPortcullisMaterial, mODecalMaterial })
        {
            if (lOMaterial != null)
                lOMaterial.SetFloat(UWShaderIds.AmbientFloor, lfAmbient);
        }
    }

    private static float fGetPointLightCap()
    {
        return UWSettings.Instance != null ? UWSettings.Instance.PointLightCap : 1f;
    }

    private static float fGetObjectPointLightCap()
    {
        return UWSettings.Instance != null ? UWSettings.Instance.ObjectPointLightCap : 0.6f;
    }

    /// <summary>
    /// Starts the palette rotation for lava and water (see UWAnimatedTextures). Runs
    /// once, as soon as the texture array exists - the texture set applies to all levels.
    /// </summary>
    private void fStartTextureAnimation()
    {
        if (mOTextureArray == null)
            return;

        List<UWTextureArrayBuilder.AnimatedSlice> lOSlices =
            UWTextureArrayBuilder.BuildAnimatedSlices(UWDataImporter, fGetWorldFilterMode(), msiSharedScalePasses, msbSharedSmoothEnlarge);

        if (lOSlices.Count == 0)
            return;

        UWAnimatedTextures lOAnimator = GetComponent<UWAnimatedTextures>();

        if (lOAnimator == null)
            lOAnimator = gameObject.AddComponent<UWAnimatedTextures>();

        lOAnimator.Initialise(mOTextureArray, lOSlices, fGetPaletteRotationSteps());
    }

    private static float fGetPaletteRotationSteps()
    {
        return UWSettings.Instance != null ? UWSettings.Instance.PaletteRotationStepsPerSecond : 4f;
    }

    /// <summary>The player at the Inspector's start point on its floor (the first game's start without a save or a new
    /// character, UWFrontEndUw1): placed in the core (UWSessionStart.Place), the body drawn by the front end after it.</summary>
    internal void PlacePlayerAtStartPoint()
    {
        UWGameSession lOSession = UWGameSession.Current;
        int liStartX = UWUnits.WorldAxisToOriginal(mOPlayerStart.x);
        int liStartY = UWUnits.WorldAxisToOriginal(mOPlayerStart.z);

        UWSessionStart.Place(lOSession, liStartX, liStartY, UWSessionStart.FloorFineZ(lOSession, liStartX, liStartY));
    }

    /// <summary>
    /// THE SCENE GOES, AND ITS PLAYER WITH IT (phase E step E2a, 2026-12-04): the session stays current until the
    /// next scene's loader has loaded its own (Start), and in between nothing of this scene answers as the player -
    /// the vitals, the inventory, the motion and the light were this scene's components'.
    /// </summary>
    private void OnDestroy()
    {
        UWGameSession.Current.PlayerState.Clear();

        // The view's black ends with the scene (G-f3a; the second game's sleep host dropped its own until then): its input
        // and night holds go, a blink's end runs.
        UWGameSession.Current.Black.Drop();

        // The scene's world goes with it (G-f3a): the next scene's loader started without one, as its own HasWorld did. Its
        // motion too (G-f3b): the level object's motion host made its cores afresh in every scene.
        UWGameSession.Current.World.HasWorld = false;
        UWGameSession.Current.World.DropMotion();

        // Its seat too (G-f3c-1): the core world shows nothing in a scene that is gone.
        if (ReferenceEquals(UWGameSession.Current.World.Scene, UWWorld.Of(this)))
            UWGameSession.Current.World.Scene = null;
    }

    /// <summary>
    /// The lighting hangs on the level object and persists across level
    /// changes - in UW1 the light comes from the player, not from the level.
    /// </summary>
    internal void InitialiseLighting()
    {
        UWLighting lOLighting = GetComponent<UWLighting>();

        if (lOLighting == null)
            lOLighting = gameObject.AddComponent<UWLighting>();

        lOLighting.Init(UWDataImporter);
    }

    /// <summary>
    /// Overlay with location and view target, so that places from screenshots
    /// can be found again.
    /// </summary>
    internal void InitialiseDebugOverlay()
    {
        UWDebugOverlay lOOverlay = GetComponent<UWDebugOverlay>();

        if (lOOverlay == null)
            lOOverlay = gameObject.AddComponent<UWDebugOverlay>();

        lOOverlay.Init(this);

        // Jump box and the display of invisible objects - see UWDebugTools.
        UWDebugTools lOTools = GetComponent<UWDebugTools>();

        if (lOTools == null)
            lOTools = gameObject.AddComponent<UWDebugTools>();

        lOTools.Init(this);
    }

    /// <summary>Water and lava under the player's feet. Hangs on the body (the object
    /// UWPlayerMovement moves), not on the camera.</summary>
    internal void InitialisePlayerTerrain(Camera pOCamera)
    {
        UWPlayerMovement lOBody = pOCamera.GetComponentInParent<UWPlayerMovement>();

        if (lOBody == null)
            return;

        UWPlayerTerrain lOTerrain = lOBody.GetComponent<UWPlayerTerrain>();

        if (lOTerrain == null)
            lOTerrain = lOBody.gameObject.AddComponent<UWPlayerTerrain>();

        lOTerrain.Init(this, pOCamera.transform);
    }
}
