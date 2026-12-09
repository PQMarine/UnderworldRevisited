using UnityEngine;

/// <summary>
/// The one place that knows where the scene's services are. Until 2026-09-18 every class
/// searched for them itself - GameObject.Find("Level") in ten files, FindAnyObjectByType in
/// twenty, UWItemDrag alone thirteen times, some of them on every call - which hid who
/// depends on whom and cost a scene search each time.
///
/// The lookups are cached and repeated only when the cached object is gone or inactive, so
/// they answer exactly what FindAnyObjectByType and GameObject.Find answered: the active
/// instance, or null. A scene reload therefore needs no reset - the old objects are
/// destroyed, the next read finds the new ones.
/// </summary>
public static class UWScene
{
    /// <summary>The object carrying UWLevelLoader, UWLighting and the palette renderer.</summary>
    public const string LevelObjectName = "Level";

    /// <summary>The player body, which UWPlayerMovement moves.</summary>
    public const string PlayerObjectName = "First Person Controller";

    /// <summary>The free camera of the debug tools.</summary>
    public const string SpectatorCameraTag = "SpectatorCam";

    private static GameObject msLevelObject;
    private static GameObject msPlayer;
    private static GameObject msSpectatorCamera;

    private static UWLevelLoader msLevelLoader;
    private static UWCharacter msCharacter;
    private static UWInventory msInventory;
    private static UWGameUI msGameUi;
    private static Interaction msInteraction;
    private static UWItemDrag msItemDrag;
    private static UWIntroPlayer msIntroPlayer;
    private static UWControlScheme msControlScheme;
    private static UWLighting msLighting;
    private static UWPlayerTerrain msPlayerTerrain;
    private static UWPlayerMovement msPlayerMovement;
    private static UWMainMenu msMainMenu;
    private static UWConversationController msConversationController;

    public static GameObject LevelObject
    {
        get
        {
            if (!fIsLive(msLevelObject))
                msLevelObject = GameObject.Find(LevelObjectName);

            return msLevelObject;
        }
    }

    public static GameObject Player
    {
        get
        {
            if (!fIsLive(msPlayer))
                msPlayer = GameObject.Find(PlayerObjectName);

            return msPlayer;
        }
    }

    public static GameObject SpectatorCamera
    {
        get
        {
            if (!fIsLive(msSpectatorCamera))
                msSpectatorCamera = GameObject.FindGameObjectWithTag(SpectatorCameraTag);

            return msSpectatorCamera;
        }
    }

    /// <summary>The camera that shows the world: the main camera, else the spectator camera,
    /// else null.</summary>
    public static Camera ActiveCamera
    {
        get
        {
            if (Camera.main != null)
                return Camera.main;

            GameObject lOSpectator = SpectatorCamera;

            return lOSpectator != null ? lOSpectator.GetComponent<Camera>() : null;
        }
    }

    public static UWLevelLoader LevelLoader => fGet(ref msLevelLoader);

    /// <summary>
    /// The first game's character, on the player's camera. NULL IN THE SECOND GAME'S WORLD since cleanup plan 2, phase
    /// E step E2d (2026-12-04): the loader takes the component out of that scene (UWLevelLoader.fRemoveFirstGameCharacter),
    /// where it stood idle with vitals nothing ran. Whoever needs the place of the eye in both games asks PlayerEye.
    /// </summary>
    public static UWCharacter Character => fGet(ref msCharacter);

    /// <summary>
    /// THE PLAYER'S CAMERA OBJECT, the eye: where Interaction sits in both games, and in the first game UWCharacter on
    /// the same object - what its readers took from UWScene.Character.transform until step E2d. The drawn eye, not the
    /// rules' place (the world's Player answers that from the motion core); null without the object. No rule reads it
    /// since 2026-12-04 but the culling's centre before a motion core is made (UWLevelLoader.fPlayerTile).
    /// </summary>
    public static Transform PlayerEye
    {
        get
        {
            Interaction lOEye = Interaction;

            return lOEye != null ? lOEye.transform : null;
        }
    }

    public static UWInventory Inventory => fGet(ref msInventory);

    public static UWGameUI GameUi => fGet(ref msGameUi);

    public static Interaction Interaction => fGet(ref msInteraction);

    public static UWItemDrag ItemDrag => fGet(ref msItemDrag);

    public static UWIntroPlayer IntroPlayer => fGet(ref msIntroPlayer);

    public static UWControlScheme ControlScheme => fGet(ref msControlScheme);

    public static UWLighting Lighting => fGet(ref msLighting);

    public static UWPlayerTerrain PlayerTerrain => fGet(ref msPlayerTerrain);

    public static UWPlayerMovement PlayerMovement => fGet(ref msPlayerMovement);

    public static UWMainMenu MainMenu => fGet(ref msMainMenu);

    public static UWConversationController ConversationController => fGet(ref msConversationController);

    /// <summary>The world on the level object (UWWorld, cleanup step 3.1, 2026-10-17), made when
    /// missing; null without a level loader.</summary>
    public static UWWorld World => UWWorld.Of(LevelLoader);

    /// <summary>The 16-slot clock of the level's creatures (Docs/AI/brain-and-host.md
    /// section 1). UWCritterDriver advances it once per frame; every UWCritter asks it
    /// whether it is due. One per level: ResetCritterServices replaces it when a level is
    /// built. The session's since 2026-10-14 (UWGameSession.CritterClock, cleanup step 2.7).</summary>
    public static UWDataImport.UWData.UWCritterClock CritterClock => UWDataImport.UWData.UWGameSession.Current.CritterClock;

    /// <summary>The kin alarm of the level (UWCritterBrain.OnDamaged writes it, every hostile
    /// creature reads it). Fresh with every level build; the original saves it with the game
    /// (PLAYER.DAT 0xBA-0xC1) and so do we since 2026-10-17. The session's since 2026-10-14.</summary>
    public static UWDataImport.UWData.UWCritterAlarm CritterAlarm => UWDataImport.UWData.UWGameSession.Current.CritterAlarm;

    /// <summary>A fresh clock and alarm for a newly built level (UWGameSession.ResetCritterServices);
    /// a loaded save brings its alarm back afterwards.</summary>
    public static void ResetCritterServices()
    {
        UWDataImport.UWData.UWGameSession.Current.ResetCritterServices();
    }

    private static T fGet<T>(ref T poCache) where T : Component
    {
        if (poCache == null || !poCache.gameObject.activeInHierarchy)
            poCache = Object.FindAnyObjectByType<T>();

        return poCache;
    }

    private static bool fIsLive(GameObject pOObject)
    {
        return pOObject != null && pOObject.activeInHierarchy;
    }
}
