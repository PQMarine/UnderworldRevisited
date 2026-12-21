using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE CREATURES' SEAT IN THE SCENE (cleanup step 4.11, 2026-10-18; the seat since phase G step G-f3c-2, 2026-12-19, D153
/// (a)): what the core creatures' world (UWLevelCreatures on the session) cannot answer itself - the pictures and sounds of
/// a blow, the eye of a remote camera, the talk and the music. One per level, owned by the level's UWWorld
/// (UWWorld.Creatures) and reached through the world's seat (IUWWorldScene.CreatureScene). Until G-f3c-2 this class was
/// the whole ICreatureWorld; its rules (the motion engines, the actors, the player's snapshot and defender, the melee probe
/// and the bodies, the missile launch) went to the core.
/// </summary>
public sealed class UWCreatureWorld : IUWCreatureScene
{
    // ------------------------------------------------- Constants (from UWCritter)

    /// <summary>An open door object stands this much above its floor, in zpos (UWWorldCapture,
    /// the original's data).</summary>
    private const int OpenDoorRaiseZ = 24;

    /// <summary>The impact on a door sits this much above the door object, in zpos.</summary>
    private const int DoorImpactAboveZ = 2;

    /// <summary>World units the impact on an object is moved towards the viewer - 2 per user,
    /// 2026-09-29 (4, the setback on the world, was tried first).</summary>
    private const float ObjectImpactSetback = 2f;

    private readonly UWWorld mOWorld;

    public UWCreatureWorld(UWWorld pOWorld)
    {
        mOWorld = pOWorld;
    }

    private UWLevelLoader fLoader => mOWorld != null ? mOWorld.Loader : null;

    // ------------------------------------------------- The remote eye

    public bool TryGetRemoteEyeTile(out UWTilePos pOTile)
    {
        UWRemoteCamera lORemote = UWRemoteCamera.Current;

        if (lORemote != null && lORemote.IsActive && lORemote.ViewCamera != null)
        {
            Vector3 lOEye = lORemote.ViewCamera.transform.position;

            pOTile = UWTileQueries.WorldToTile(lOEye.x, lOEye.z);

            return true;
        }

        pOTile = default;

        return false;
    }

    // ------------------------------------------------- The blows' pictures

    /// <summary>
    /// The point of a contact in world units: the data's (UWContactPoint, D154 (a)), and for a struck thing the point
    /// nearest the attacker on its drawn bounds - the picture's only part since phase G step G-a1, 2026-12-17.
    /// </summary>
    private Vector3 fPointOf(UWContactPoint pOPoint, UWCritter pOAttacker)
    {
        Vector3 lOAt = new Vector3(UWUnits.EighthsToWorldAxis(pOPoint.X8), UWUnits.ZPosToWorld(pOPoint.ZPos),
            UWUnits.EighthsToWorldAxis(pOPoint.Y8));
        UWLevelLoader lOLoader = fLoader;

        if (pOPoint.Object == null || lOLoader == null || !lOLoader.TryGetEntity(pOPoint.Object, out UWEntityInfo lOEntity)
            || lOEntity == null)
            return lOAt;

        UWPickTarget lOShape = UWPickTarget.ShapeOf(lOEntity);

        return lOShape != null && pOAttacker != null ? lOShape.WorldBounds.ClosestPoint(pOAttacker.BodyPosition) : lOAt;
    }

    public void ShowBlowOnPlayer(in UWAttackOutcome pOOutcome)
    {
        if (pOOutcome.Hit)
        {
            UWAudioService.PlayEffect(UWSoundEffectId.HitPlayer, pOOutcome.HitVolume);

            return;
        }

        UWSessionPlayer lOPlayer = UWSessionPlayer.Current;
        UWPlayerMotion lOMotion = lOPlayer != null && lOPlayer.Vitals != null ? lOPlayer.Motion : null;

        if (lOMotion != null)
            UWAudioService.PlayEffectAt(pOOutcome.BlockedSound, UWPlayerMovement.FeetPointOf(lOMotion));
    }

    public void ShowBlowOnObject(UWCreatureActor pOAttacker, UWContactPoint pOPoint, int piVolume)
    {
        UWCritter lOAttacker = pOAttacker != null ? pOAttacker.View as UWCritter : null;

        if (pOPoint == null || lOAttacker == null)
            return;

        UWLevelLoader lOLoader = fLoader;
        Vector3 lOPlace = fPointOf(pOPoint, lOAttacker);
        Vector3 lOEye = lOAttacker.EyePosition;
        Vector3 lOAt = new Vector3(lOPlace.x, lOEye.y, lOPlace.z);

        // A DOOR lifts the impact to its own height + 2 (AttackerAppliesFinalDamage, door
        // branch before the impact): an open door object stands 24 above its floor, so the flash
        // shows at the underside of the lintel (per user, 2026-09-29, in the original).
        UWEntityInfo lOEntity = null;
        UWDoor lODoor = pOPoint.Object != null && lOLoader != null && lOLoader.TryGetEntity(pOPoint.Object, out lOEntity) && lOEntity != null
            ? lOEntity.GetComponentInParent<UWDoor>() : null;

        if (lODoor != null && lOLoader != null)
        {
            int liDoorZ = (!lODoor.IsClosed ? OpenDoorRaiseZ : 0) + DoorImpactAboveZ;

            lOAt.y = Mathf.Max(lOAt.y, lOLoader.GetFloorHeightAt(lOPlace) + (liDoorZ * UWWorldScale.ZPosStep));
        }

        // TOWARDS THE VIEWER, not the attacker (per user, 2026-09-29: in the original the
        // impact on a door is always seen, even with the goblin on the far side of the lintel -
        // as if the player had struck the door himself). Moved to the attacker's side it hid
        // behind the leaf and the lintel.
        Camera lOCamera = Camera.main;
        Vector3 lOViewer = lOCamera != null ? lOCamera.transform.position : lOEye;
        Vector3 lOTowards = new Vector3(lOViewer.x - lOAt.x, 0f, lOViewer.z - lOAt.z);

        if (lOTowards.sqrMagnitude > 0.01f)
            lOAt += lOTowards.normalized * Mathf.Min(ObjectImpactSetback, lOTowards.magnitude);

        if (lOLoader != null)
            lOLoader.SpawnEffectAt(UWObjectMechanics.FlashEffectObjectId, lOAt, UWCritter.BlowEffectSeconds);

        // do_damage on a thing: the second game asks the player's last swing (OtherHitSound).
        UWAudioService.PlayEffectAt(UWGameSession.Current.Game.Combat.OtherHitSound(UWGameSession.Current.PlayerState.LastWeaponKind), lOAt, piVolume);
    }

    public void ShowBlowOnWorld(UWCreatureActor pOAttacker, UWContactPoint pOPoint)
    {
        UWLevelLoader lOLoader = fLoader;
        UWCritter lOAttacker = pOAttacker != null ? pOAttacker.View as UWCritter : null;

        // The spark's eighth and z from find_wall_coll, or the point on a struck object without hit points.
        if (lOLoader == null || lOAttacker == null || pOPoint == null)
            return;

        lOLoader.SpawnEffectAt(UWObjectMechanics.FlashEffectObjectId, fPointOf(pOPoint, lOAttacker), UWCritter.BlowEffectSeconds);

        // NO SOUND OF ITS OWN (sound audit 2026-11-17, built 2026-11-18): attack_hit plays the wall's sound only for the
        // player's blow (fromwho == 1; uw1 combat/COMBAT.C:213, uw2 :206) - a creature's blow on a wall is the miss alone,
        // which the attacker plays. Ours played effect 4 here as well.
    }

    // ------------------------------------------------- Talk and music

    public bool CanTalk => UWFrontEnd.OfSession.CanTalk;

    public void Talk(UWNpc pONpc)
    {
        UWFrontEnd.OfSession.TalkTo(fLoader, pONpc, UWScene.Interaction);
    }

    public int MusicTheme => UWAudioService.CurrentTheme;

    public void MarkCombatMusic()
    {
        UWAudioService.Music.MarkCombat();
    }
}
