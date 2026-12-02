using UnityEngine;
using UnderworldRevisited.Build;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE MISSILES' ENGINE SIDE (cleanup plan 2, phase D step W7, 2026-12-02). What the flying objects do in the game - the
/// launches, a damage trap's strike, the debris, the hits, the blast, the walk-in - is the core's UWMissileWorld (Core). This
/// is its host (IUWMissileWorldHost): the flight's picture (UWProjectileFlight), the sounds and pictures of a hit and the
/// bodies a hit lands on, found through the creature's and the object's views. The launches stay here for their callers with
/// the engine's types - the player's launch spot is measured here, at his feet, and handed to the core with the aim.
/// UWMissiles split out of UWProjectileWorld in cleanup step 3.5 (2026-10-17); the rules were here until W7.
/// </summary>
public sealed class UWMissiles : IUWMissileWorldHost
{
    /// <summary>The boulder of the quake (UWMissileWorld.BoulderSpawnZPos).</summary>
    public const int BoulderSpawnZPos = UWMissileWorld.BoulderSpawnZPos;

    public const int BoulderSubTile = UWMissileWorld.BoulderSubTile;

    private readonly UWMotionHost mOHost;

    private readonly UWMissileWorld mOCore;

    public UWMissiles(UWMotionHost pOHost)
    {
        mOHost = pOHost;
        mOCore = new UWMissileWorld(this);
    }

    /// <summary>The missiles' rules, the core's.</summary>
    public UWMissileWorld Core => mOCore;

    /// <summary>The missiles of the level object's motion host, made when it is missing.</summary>
    public static UWMissiles Ensure(UWLevelLoader pOLoader)
    {
        UWMotionHost lOHost = UWMotionHost.Ensure(pOLoader);

        return lOHost != null ? lOHost.Missiles : null;
    }

    private UWLevelLoader fLoader => mOHost != null ? mOHost.Loader : null;

    /// <summary>A flight's picture, null when it has none or it is destroyed (Unity's null).</summary>
    private static UWProjectileFlight fViewOf(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = pOFlight != null ? pOFlight.View as UWProjectileFlight : null;

        return lOView != null ? lOView : null;
    }

    // ------------------------------------------------- The launches

    /// <summary>The heading (1/256 of a turn, 0 north) and the pitch of a missile flying along a direction at this speed
    /// byte: the pitch is the vertical part in units of 64 against the horizontal speed byte * 0x2F
    /// (UWPlayerThrow.GetMissileDirection the other way round). The heading ROUNDS and is not
    /// UWHeadings.DegreesToHeadingByte on purpose: that one truncates the player's yaw as the original shifts its facing,
    /// while the original derives these headings from its arctangent table, not from the player (decision 23 of the
    /// cleanup plan, 2026-10-12).</summary>
    public static void AimFromDirection(Vector3 pODirection, int piSpeedByte, out int piHeading, out int piPitch)
    {
        float lfHorizontal = Mathf.Sqrt((pODirection.x * pODirection.x) + (pODirection.z * pODirection.z));

        piHeading = lfHorizontal > 0.0001f
            ? Mathf.RoundToInt(Mathf.Atan2(pODirection.x, pODirection.z) * Mathf.Rad2Deg * 256f / 360f) & 0xFF
            : 0;

        if (lfHorizontal > 0.0001f)
            piPitch = Mathf.RoundToInt(pODirection.y / lfHorizontal * piSpeedByte * 0x2F / 64f);
        else
            piPitch = pODirection.y > 0f ? 15 : -16;

        piPitch = Mathf.Clamp(piPitch, -16, 15);
    }

    /// <summary>
    /// The player's missile (UWMissileWorld.LaunchFromPlayer): a shot, a throw (pOItem is the thrown thing itself) or a
    /// spell projectile, at an absolute heading and a pitch (UWPlayerThrow.GetMissileAim). Its start is his feet - the
    /// bottom of his body under the main camera, in eighths and zpos as the launch has always measured them - and his swim
    /// counter. Null when there is no room in front of the player.
    /// </summary>
    public UWProjectileFlight LaunchFromPlayer(UWObject pOItem, int piItemId, int piHeading, int piPitch, int piSpeedByte,
        int piBaseDamage, int piDamageType, int piImpactId, IUWMissileHost pIShooter, int piHp, int piLaunchSound = UWSoundEffectId.Miss)
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return null;

        Vector3 lOFeet = UWPlayerThrow.GetFeet(lOCamera.transform);
        UWSpot lOSpot = UWSpot.FromEighths(UWViewpoint.WorldToOriginalX(lOFeet.x) >> 5, UWViewpoint.WorldToOriginalY(lOFeet.z) >> 5,
            UWViewpoint.WorldToOriginalZ(lOFeet.y) >> 3);
        UWPlayerTerrain lOTerrain = UWScene.PlayerTerrain;

        return fViewOf(mOCore.LaunchFromPlayer(pOItem, piItemId, lOSpot, lOTerrain != null ? lOTerrain.SwimCounter : 0, piHeading,
            piPitch, piSpeedByte, piBaseDamage, piDamageType, piImpactId, pIShooter, piHp, piLaunchSound));
    }

    /// <summary>A creature's missile (UWMissileWorld.LaunchFromCreature).</summary>
    public UWProjectileFlight LaunchFromCreature(UWCritter pOCritter, int piItemId, int piPitch, int piBaseDamage,
        int piDamageType, int piImpactId, int piLaunchSound = UWSoundEffectId.Miss)
    {
        return pOCritter != null
            ? fViewOf(mOCore.LaunchFromCreature(pOCritter.Actor, piItemId, piPitch, piBaseDamage, piDamageType, piImpactId, piLaunchSound))
            : null;
    }

    /// <summary>A trap's missile from a spot (UWMissileWorld.LaunchFromSpot).</summary>
    public UWProjectileFlight LaunchFromSpot(int piItemId, int piTileX, int piTileY, int piXPos, int piYPos, int piZPos,
        int piHeading, int piPitch, int piSpeedByte, int piBaseDamage, int piDamageType, int piImpactId)
    {
        return fViewOf(mOCore.LaunchFromSpot(piItemId, piTileX, piTileY, piXPos, piYPos, piZPos, piHeading, piPitch, piSpeedByte,
            piBaseDamage, piDamageType, piImpactId));
    }

    /// <summary>The magic satellite (UWMissileWorld.LaunchSatellite).</summary>
    public UWProjectileFlight LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner,
        IUWMissileHost pIShooter)
    {
        return fViewOf(mOCore.LaunchSatellite(piX8, piY8, piZ, piHeading, piSpeedByte, piOwner, pIShooter));
    }

    /// <summary>The quake's boulder (UWMissileWorld.DropBoulder).</summary>
    public UWProjectileFlight DropBoulder(int piItemId, int piTileX, int piTileY)
    {
        return fViewOf(mOCore.DropBoulder(piItemId, piTileX, piTileY));
    }

    /// <summary>obj_deal of a thing put high in a square (UWMissileWorld.DropThing).</summary>
    public UWProjectileFlight DropThing(UWObject pOObject, int piTileX, int piTileY)
    {
        return fViewOf(mOCore.DropThing(pOObject, piTileX, piTileY));
    }

    /// <summary>A lying object knocked loose (UWMissileWorld.KnockLoose).</summary>
    public UWProjectileFlight KnockLoose(UWMobileRecord pORecord)
    {
        return fViewOf(mOCore.KnockLoose(pORecord));
    }

    /// <summary>The things in flight of the level data fly on (UWMissileWorld.ResumeFlights).</summary>
    public void ResumeFlights(UWLevel pOLevel)
    {
        if (fLoader != null)
            mOCore.ResumeFlights(pOLevel);
    }

    /// <summary>A damage trap struck a thing in flight (UWMissileWorld.StrikeThing).</summary>
    public void StrikeThing(int piIndex, int piDamage, int piDamageType)
    {
        mOCore.StrikeThing(piIndex, piDamage, piDamageType);
    }

    /// <summary>From the flight's Update: the contact at the launch ends when the player is out of its reach
    /// (UWMobileWorld.UpdatePlayerTouch, the core's since phase D step W6) - from then on every meeting strikes. Still every
    /// frame: in the flight's step a missile held by Freeze Time would keep the contact.</summary>
    public void UpdatePlayerTouch(UWProjectileFlight pOFlight)
    {
        mOHost.Mobile.UpdatePlayerTouch(pOFlight.Flight);
    }

    /// <summary>Who the player is here: his flights report to it (Interaction stands idle in the second game).</summary>
    private static IUWMissileHost fPlayersHost => UWGameRun.IsSecondGame ? UWAttackUw2.Current : (IUWMissileHost)UWScene.Interaction;

    // ------------------------------------------------- IUWMissileWorldHost: the world

    public IUWWorld World => UWWorld.Of(fLoader);

    public UWGameSession Session => UWGameSession.Current;

    public DataImport Data => fLoader != null ? fLoader.UWDataImporter : null;

    public UWMobileWorld Mobile => mOHost.Mobile;

    public UWMobileObjectMotion ObjectMotion => mOHost.ObjectMotion;

    public int Random() => mOHost.Random();

    public int ClockPhase => UWScene.CritterClock != null ? UWScene.CritterClock.Phase : 0;

    public bool IsSecondGame => UWGameRun.IsSecondGameWorld;

    public object PlayersShooter => fPlayersHost;

    public UWPlayerVitals PlayersVitals
    {
        get
        {
            IUWMissileHost lIPlayer = fPlayersHost;

            return lIPlayer != null ? lIPlayer.MeleeVitals : null;
        }
    }

    /// <summary>The second game's player is UWVitalsUw2: UWCharacter stands idle there, without armour.</summary>
    public bool TryGetPlayerDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
    {
        UWVitalsUw2 lOSecond = UWGameRun.IsSecondGame ? UWVitalsUw2.Current : null;
        UWCharacter lOPlayer = lOSecond == null ? UWScene.Character : null;

        pIDefender = null;
        piFeetZ = 0;
        piBodyHeightZ = 0;

        if ((lOSecond == null || lOSecond.Vitals == null) && lOPlayer == null)
            return false;

        pIDefender = lOSecond != null ? lOSecond.Combatant : lOPlayer.Combatant;
        piFeetZ = lOSecond != null ? lOSecond.FeetZPos : lOPlayer.GetFeetZPos();
        piBodyHeightZ = lOSecond != null ? lOSecond.BodyHeightZ : lOPlayer.GetBodyHeightZ();

        return true;
    }

    // ------------------------------------------------- IUWMissileWorldHost: the flight's picture

    public bool ShowFlight(UWFlight pOFlight)
    {
        UWLevelLoader lOLoader = fLoader;

        if (lOLoader == null)
            return false;

        GameObject lOSpawned = lOLoader.SpawnProjectile(pOFlight.Record.ItemId, UWMotionHost.WorldPosition(pOFlight.Record),
            UWViewpoint.HeadingByteToDirection(pOFlight.Record.HeadingByte));

        if (lOSpawned == null)
            return false;

        lOSpawned.AddComponent<UWProjectileFlight>().Begin(this, pOFlight);

        return true;
    }

    public void EndView(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        if (lOView != null)
            lOView.End();
    }

    public void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        UWAudioService.PlayEffectAt(piSound, UWMotionHost.WorldPosition(pOFlight.Record), piVolume,
            pbFollows && lOView != null ? lOView.transform : null);
    }

    /// <summary>The flight's place: its record's, or where its picture is (gliding between the steps).</summary>
    private static Vector3 fPlaceOf(UWFlight pOFlight, bool pbAtRecord)
    {
        UWProjectileFlight lOView = pbAtRecord ? null : fViewOf(pOFlight);

        return lOView != null ? lOView.transform.position : UWMotionHost.WorldPosition(pOFlight.Record);
    }

    public void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord)
    {
        UWLevelLoader lOLoader = fLoader;

        if (lOLoader != null)
            lOLoader.SpawnEffectAt(piEffectObjectId, fPlaceOf(pOFlight, pbAtRecord) + (Vector3.up * 2f), pfSeconds);
    }

    public void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord)
    {
        UWAudioService.PlayEffectAt(piSound, fPlaceOf(pOFlight, pbAtRecord));
    }

    public void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds)
    {
        UWLevelLoader lOLoader = fLoader;

        if (lOLoader != null)
            lOLoader.SpawnEffectAt(piEffectObjectId,
                UWMotionHost.WorldPosition(pORecord) + new Vector3(0f, UWObjectSpawner.AnimatedHeightOffset, 0f), pfSeconds);
    }

    // ------------------------------------------------- IUWMissileWorldHost: a creature struck

    private static UWCritter fCritterOf(UWCreatureActor pOActor)
    {
        UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;

        return lOCritter != null ? lOCritter : null;
    }

    private static UWDamageable fBodyOf(UWCritter pOCritter)
    {
        return pOCritter != null ? pOCritter.GetComponent<UWDamageable>() : null;
    }

    public bool CreatureTakesBlows(UWCreatureActor pOActor)
    {
        UWDamageable lOBody = fBodyOf(fCritterOf(pOActor));

        return lOBody != null && lOBody.TakesBlows;
    }

    public UWDamageTarget CreatureTarget(UWCreatureActor pOActor)
    {
        UWCritter lOCritter = fCritterOf(pOActor);

        return UWWorld.TargetOf(lOCritter, fBodyOf(lOCritter));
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
            lIShooter.ReportSpellHit(lOCritter.GetComponentInParent<UWEntityInfo>(), fBodyOf(lOCritter), lOCritter.BodyPosition);
    }

    // ------------------------------------------------- IUWMissileWorldHost: an object struck

    private UWEntityInfo fEntityOf(UWObject pOObject)
    {
        UWLevelLoader lOLoader = fLoader;
        UWEntityInfo lOEntity = null;

        if (lOLoader != null && pOObject != null)
            lOLoader.TryGetEntity(pOObject, out lOEntity);

        return lOEntity != null ? lOEntity : null;
    }

    public bool TryGetObjectTarget(UWObject pOObject, out UWDamageTarget pOTarget)
    {
        UWEntityInfo lOEntity = fEntityOf(pOObject);
        UWDamageable lOBody = lOEntity != null ? lOEntity.GetComponentInParent<UWDamageable>() : null;

        pOTarget = lOBody != null ? UWWorld.TargetOf(lOBody) : default;

        return lOBody != null;
    }

    public bool IsShownDoor(UWObject pOObject)
    {
        UWEntityInfo lOEntity = fEntityOf(pOObject);

        return lOEntity != null && lOEntity.IsDoor;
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

    public bool SmashOrb(UWFlight pOFlight, UWObject pOOrb)
    {
        UWEntityInfo lOEntity = fEntityOf(pOOrb);

        if (lOEntity == null || !(pOFlight.Shooter is Interaction lOInteraction))
            return false;

        UWItemTargetUse.SmashOrb(lOInteraction, lOEntity);

        return true;
    }

    public UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY)
    {
        return UWDjinnUw2.BottleBroken(fLoader, piItemId, piTileX, piTileY);
    }
}
