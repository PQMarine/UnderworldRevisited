using UnityEngine;
using UnderworldRevisited.Build;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE PICTURE OF THE MOTION AND THE SCENE IT STILL ASKS (cleanup plan 2, phase G step G-f3b, 2026-12-19). The motion cores -
/// the mobile world, the flights' motion, the missiles, the creatures' motion, route and traverse - are the session's
/// (UWSessionMotion on UWSessionWorld.Motion, made by the level build); this component on the level object is their Unity
/// side:
///
///   IUWMotionPresentation  the flights' pictures (UWProjectileFlight) and their step time, the sounds and effects of a
///                          launch, an impact, a landing, a hit and a splash, the hit reports to the shooter;
///   IUWMotionScene         what the motion still asks of the scene until G-f3c (D147 (a)): the level's world for the
///                          missiles, taking a thing out of the world and laying a landed one down through the loader (the
///                          world edit and the placement move in G-f3c, D148 (a)), the second game's plates, the front
///                          end's shooter, the orb, the djinn, the talisman's flame;
///   the engine's modern motor (UWCharacterMotor, D3) for the session's motion to make;
///   the LateTriggers stage's loop (the frame order's "UWMotionHost.LateUpdate"; the session's step runs it).
///
/// From the motion rework (2026-10-05, UWProjectileWorld) until G-f3b this component made and owned the cores and answered
/// their four hosts itself; UWMissiles (split out in cleanup step 3.5) answered the missiles' host until then.
/// </summary>
public class UWMotionHost : MonoBehaviour, IUWMotionPresentation, IUWMotionScene, IUWTickLoop
{
    public static UWMotionHost Instance { get; private set; }

    private UWLevelLoader mOLoader;

    /// <summary>The component on the level object, made when it is missing.</summary>
    public static UWMotionHost Ensure(UWLevelLoader pOLoader)
    {
        if (Instance == null && pOLoader != null)
        {
            Instance = pOLoader.GetComponent<UWMotionHost>();

            if (Instance == null)
                Instance = pOLoader.gameObject.AddComponent<UWMotionHost>();
        }

        return Instance;
    }

    /// <summary>The session's motion (UWSessionWorld.Motion); null before the first level's build.</summary>
    public static UWSessionMotion Motion => UWGameSession.Current != null ? UWGameSession.Current.World.Motion : null;

    /// <summary>The level build's motion with this scene's picture, seat and motor (UWLevelLoader.BuildCurrentLevel).</summary>
    public static UWSessionMotion MakeFor(UWLevelLoader pOLoader)
    {
        UWGameSession lOSession = UWGameSession.Current;
        UWMotionHost lOHost = Ensure(pOLoader);

        if (lOSession == null || lOHost == null || pOLoader.UWDataImporter == null)
            return null;

        UWSessionMotion lOMotion = lOSession.World.MakeMotion(lOSession, pOLoader.UWDataImporter);

        Attach(pOLoader, lOMotion);

        return lOMotion;
    }

    /// <summary>This scene's picture, seat and motor onto the session's motion (the core's level build made it, G-f4a).</summary>
    public static void Attach(UWLevelLoader pOLoader, UWSessionMotion pOMotion)
    {
        UWMotionHost lOHost = Ensure(pOLoader);

        if (pOMotion == null || lOHost == null || ReferenceEquals(pOMotion.Presentation, lOHost))
            return;

        pOMotion.Presentation = lOHost;
        pOMotion.Scene = lOHost;
        pOMotion.ModernMotors = fNewMotor;
    }

    /// <summary>Unity's modern motor (UWCharacterMotor, decision D3) on the session's motion world.</summary>
    private static IUWModernMotor fNewMotor(IUWMotionWorld pIWorld, UWCommonObjectProperties pOProperties)
    {
        return new UWCharacterMotor(pIWorld, pOProperties);
    }

    private void Awake()
    {
        Instance = this;
        mOLoader = GetComponent<UWLevelLoader>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        // The motion outlives no scene's pictures: a later build hands it the next scene's (MakeFor).
        UWSessionMotion lOMotion = Motion;

        if (lOMotion != null && ReferenceEquals(lOMotion.Presentation, this))
        {
            lOMotion.Presentation = null;
            lOMotion.Scene = null;
        }
    }

    public UWLevelLoader Loader => mOLoader;

    /// <summary>The world point of a record's fine position - its bottom.</summary>
    public static Vector3 WorldPosition(UWMobileRecord pORecord)
    {
        return UWViewpoint.OriginalToWorld(pORecord.FineX, pORecord.FineY, pORecord.FineZ);
    }

    /// <summary>A collision index of a lying object (UWMobileWorld.IsStaticIndex).</summary>
    public static bool IsStaticIndex(int piIndex)
    {
        return UWMobileWorld.IsStaticIndex(piIndex);
    }

    /// <summary>A flight's picture, null when it has none or it is destroyed (Unity's null).</summary>
    private static UWProjectileFlight fViewOf(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = pOFlight != null ? pOFlight.View as UWProjectileFlight : null;

        return lOView != null ? lOView : null;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.LateTriggers);
    }

    /// <summary>The late triggers' stage of the game tick (phase E step E4-11): the session's step (E4-8).</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    // ------------------------------------------------- IUWMotionPresentation: the flights

    public void FlightStepped(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        if (lOView != null)
            lOView.OnStepped(UWCritterDriver.PlayerHasSpeed);
    }

    public void EndView(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        if (lOView != null)
            lOView.End();
    }

    /// <summary>The flight's picture (G-a2, 2026-12-17: a notice; the flight exists in the core without one).</summary>
    public void ShowFlight(UWFlight pOFlight)
    {
        if (mOLoader == null)
            return;

        GameObject lOSpawned = mOLoader.SpawnProjectile(pOFlight.Record.ItemId, WorldPosition(pOFlight.Record),
            UWViewpoint.HeadingByteToDirection(pOFlight.Record.HeadingByte));

        if (lOSpawned != null)
            lOSpawned.AddComponent<UWProjectileFlight>().Begin(pOFlight);
    }

    public void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        UWAudioService.PlayEffectAt(piSound, WorldPosition(pOFlight.Record), piVolume,
            pbFollows && lOView != null ? lOView.transform : null);
    }

    /// <summary>The flight's place: its record's, or where its picture is (gliding between the steps).</summary>
    private static Vector3 fPlaceOf(UWFlight pOFlight, bool pbAtRecord)
    {
        UWProjectileFlight lOView = pbAtRecord ? null : fViewOf(pOFlight);

        return lOView != null ? lOView.transform.position : WorldPosition(pOFlight.Record);
    }

    public void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord)
    {
        if (mOLoader != null)
            mOLoader.SpawnEffectAt(piEffectObjectId, fPlaceOf(pOFlight, pbAtRecord) + (Vector3.up * 2f), pfSeconds);
    }

    public void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord)
    {
        UWAudioService.PlayEffectAt(piSound, fPlaceOf(pOFlight, pbAtRecord));
    }

    public void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds)
    {
        if (mOLoader != null)
            mOLoader.SpawnEffectAt(piEffectObjectId, WorldPosition(pORecord) + new Vector3(0f, UWObjectSpawner.AnimatedHeightOffset, 0f),
                pfSeconds);
    }

    // ------------------------------------------------- IUWMotionPresentation: a creature or an object struck

    private static UWCritter fCritterOf(UWCreatureActor pOActor)
    {
        UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;

        return lOCritter != null ? lOCritter : null;
    }

    public void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume)
    {
        UWCritter lOCritter = fCritterOf(pOActor);

        if (lOCritter != null)
            UWAudioService.PlayEffectAt(piSound, lOCritter.BodyPosition, piVolume);
    }

    public void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ)
    {
        UWCritter lOCritter = fCritterOf(pOActor);

        if (lOCritter != null)
            lOCritter.ShowMissileHitEffect(piPart, piDamage, piMissileZ);
    }

    public void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor)
    {
        UWCritter lOCritter = fCritterOf(pOActor);

        if (lOCritter != null && pOFlight.Shooter is IUWMissileHost lIShooter)
            lIShooter.ReportSpellHit(lOCritter.GetComponentInParent<UWEntityInfo>(), lOCritter.GetComponent<UWDamageable>(),
                lOCritter.BodyPosition);
    }

    private UWEntityInfo fEntityOf(UWObject pOObject)
    {
        UWEntityInfo lOEntity = null;

        if (mOLoader != null && pOObject != null)
            mOLoader.TryGetEntity(pOObject, out lOEntity);

        return lOEntity != null ? lOEntity : null;
    }

    public void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ)
    {
        UWEntityInfo lOEntity = fEntityOf(pOObject);

        if (lOEntity == null || !(pOFlight.Shooter is IUWMissileHost lIShooter))
            return;

        Vector3 lOPoint = lOEntity.transform.position;

        lIShooter.ReportSpellHit(lOEntity, null, new Vector3(lOPoint.x, UWUnits.ZPosToWorld(piHitZ), lOPoint.z));
    }

    public void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume)
    {
        UWEntityInfo lOEntity = fEntityOf(pOObject);

        UWAudioService.PlayEffectAt(piSound, lOEntity != null ? lOEntity.transform.position : fPlaceOf(pOFlight, false), piVolume);
    }

    // ------------------------------------------------- IUWMotionPresentation: the motion's sounds and effects

    public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
    {
        Vector3 lOAt = UWViewpoint.OriginalToWorld((piX8 << 5) + 16, (piY8 << 5) + 16, 0);

        if (mOLoader != null)
            lOAt.y = mOLoader.GetFloorHeightAt(lOAt);

        // The volume argument is the original's offset on the effect's loudness (a landing is louder for a heavier thing,
        // see UWMobileObjectMotion).
        UWAudioService.PlayEffectAt(piSound, lOAt, piVolume);
    }

    public void PlaySoundAtRecord(int piSound, UWMobileRecord pORecord, int piVolume)
    {
        UWAudioService.PlayEffectAt(piSound, WorldPosition(pORecord), piVolume);
    }

    /// <summary>The homing dart's trail (UWHomingDartRules): the picture at the record's place for its length.</summary>
    public void ShowEffectAtRecord(int piEffectObjectId, UWMobileRecord pORecord, int piFrames)
    {
        if (mOLoader != null)
            mOLoader.SpawnEffectAt(piEffectObjectId, WorldPosition(pORecord), UWExplosionRules.LengthToSeconds(piFrames));
    }

    /// <summary>The splash's picture AT THE SPOT OF THIS STEP (a deviation, per user 2026-11-14): the record's fine position is
    /// still the step before when the object comes to rest, and after a bounce off a wall that step is higher, so the splash
    /// hung in the air - in the original too, a little lower. The tile, eighth and height written for this step are the
    /// water's surface, as for an object put down there (UWLevelLoader.fPutInWater).</summary>
    public void ShowSplash(UWMobileRecord pORecord)
    {
        if (mOLoader != null)
            mOLoader.SpawnEffectAt(UWObjectMechanics.SplashEffectObjectId, UWViewpoint.OriginalToWorld(
                (pORecord.TileX << 8) + (pORecord.XPos << 5) + 0xF, (pORecord.TileY << 8) + (pORecord.YPos << 5) + 0xF,
                pORecord.ZPos << 3), UWLevelLoader.SplashEffectSeconds);
    }

    // ------------------------------------------------- IUWMotionScene (until G-f3c, D147 (a))

    /// <summary>Who the player is here: his flights report to it (Interaction stands idle in the second game).</summary>
    private static IUWMissileHost fPlayersHost => UWFrontEnd.OfSession.PlayersMissileHost;

    public object PlayersShooter => fPlayersHost;

    public UWPlayerVitals PlayersVitals
    {
        get
        {
            IUWMissileHost lIPlayer = fPlayersHost;

            return lIPlayer != null ? lIPlayer.MeleeVitals : null;
        }
    }

    /// <summary>The thrown orb rock on the orb: the core's (UWTybalOrbRules.SmashOrb, G-b2); the first game's player
    /// (Interaction) as the shooter, the rock not used up.</summary>
    public bool SmashOrb(UWFlight pOFlight, UWObject pOOrb)
    {
        if (pOOrb == null || !(pOFlight.Shooter is Interaction lOInteraction))
            return false;

        if (lOInteraction.LevelLoader != null)
            UWTybalOrbRules.SmashOrb(UWGameSession.Current.World.LevelWorld, pOOrb, new UWItemActionHostUw1(lOInteraction));

        return true;
    }

    public UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY)
    {
        return UWDjinnUw2.BottleBroken(mOLoader, piItemId, piTileX, piTileY);
    }

    public void OilInWater(UWObject pOObject, int piTileX, int piTileY)
    {
        UWDjinnUw2.OilInWater(mOLoader, pOObject, piTileX, piTileY);
    }

    public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY)
    {
        return mOLoader != null && UWEndgame.TryDestroyTalismanInLava(mOLoader, pORecord.Object, piTileX, piTileY,
            WorldPosition(pORecord));
    }
}
