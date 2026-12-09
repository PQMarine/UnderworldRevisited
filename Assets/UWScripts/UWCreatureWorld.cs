using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE CREATURES' SIDE OF THE WORLD (cleanup step 4.11, 2026-10-18): the Unity implementation of
/// ICreatureWorld, one per level, owned by the level's UWWorld (UWWorld.Creatures) like its
/// presentation and avatar. It answers what the engine-free UWCreatureActor cannot take from the
/// data: the level's motion engines (UWMotionHost), the actor of a level object, the player's body
/// as the mind sees it and as a blow's defender, the melee defender search (physics probes), the
/// pictures and sounds of a blow, the missile launch (UWMissiles), the talk and the music.
///
/// The members moved here from UWCritter with their comments; they read the scene on every call
/// and keep no state, so the one object serves every creature of the level.
/// </summary>
public sealed class UWCreatureWorld : ICreatureWorld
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

    public IUWWorld World => mOWorld;

    private UWLevelLoader fLoader => mOWorld != null ? mOWorld.Loader : null;

    // ------------------------------------------------- The motion engines

    private UWMotionHost fMotionHost()
    {
        UWLevelLoader lOLoader = fLoader;

        return lOLoader != null ? UWMotionHost.Ensure(lOLoader) : null;
    }

    public UWCreatureMotion Motion
    {
        get
        {
            UWMotionHost lOHost = fMotionHost();

            return lOHost != null ? lOHost.CreatureMotion : null;
        }
    }

    public UWTileRoute Route
    {
        get
        {
            UWMotionHost lOHost = fMotionHost();

            return lOHost != null ? lOHost.TileRoute : null;
        }
    }

    public UWTileTraverse Traverse
    {
        get
        {
            UWMotionHost lOHost = fMotionHost();

            return lOHost != null ? lOHost.TileTraverse : null;
        }
    }

    public bool TryGetStaticObject(int piIndex, out UWObject pOObject)
    {
        pOObject = null;

        if (!UWMotionHost.IsStaticIndex(piIndex))
            return false;

        UWMotionHost lOHost = fMotionHost();

        pOObject = lOHost != null ? lOHost.StaticObjectAt(piIndex) : null;

        return true;
    }

    public void MoveObjectData(UWNpc pONpc, int piTileX, int piTileY)
    {
        UWLevelLoader lOLoader = fLoader;

        if (lOLoader != null && pONpc != null)
            lOLoader.MoveObjectData(pONpc, piTileX, piTileY);
    }

    // ------------------------------------------------- The other creatures

    /// <summary>The actor in the world whose object this is: the core's creature list (UWLevelActors.ActorOf, cleanup plan
    /// 2 phase D step W3). Until then the creature component on the object's entity or above it - the lookup UWCritter
    /// made for a snapshot (fCritterOf) until cleanup step 4.11.</summary>
    public UWCreatureActor ActorOf(UWObject pOObject)
    {
        return UWGameSession.Current != null ? UWGameSession.Current.World.Actors.ActorOf(pOObject) : null;
    }

    // ------------------------------------------------- The player

    public bool HasPlayer => fPlayerMotion != null;

    /// <summary>
    /// THE PLAYER AS THE CREATURES SEE HIM: the session's player (UWSessionPlayer) - the motion core's place, heading
    /// and feet, the vitals, the defender - as the rules' avatar has him (IUWWorld.Player, decision D21: the rules see
    /// the player object's place, the core's, and not the view beside it). Since 2026-12-05 (hand test 337): until
    /// then the first game's character's camera and the second game's current view (UWViewpoint.Current), so in noclip
    /// the second game's creatures followed the flying camera and the first game's lost the player altogether (the
    /// character's object is off there), while every other rule saw the body where it was left. In play the place
    /// moves from the eye to the core, 8 units beside it (the D21 measure), as the original's creatures take the
    /// player object's x and y.
    /// </summary>
    private static UWSessionPlayer fSessionPlayer => UWSessionPlayer.Current;

    /// <summary>The body: the session's player's motion core with his vitals, from the first frame of a world on; null
    /// before (the main menu, the second game before its vitals run).</summary>
    private static UWPlayerMotion fPlayerMotion
    {
        get
        {
            UWSessionPlayer lOPlayer = fSessionPlayer;

            return lOPlayer != null && lOPlayer.Vitals != null ? lOPlayer.Motion : null;
        }
    }

    /// <summary>The adventurer's height in zpos steps, from COMOBJ.DAT (23) - what the original adds to the feet for the
    /// top of the body; 23 when the table is not at hand. One for both games.</summary>
    public static int PlayerBodyHeightZ
    {
        get
        {
            UWLevelLoader lOLoader = UWScene.LevelLoader;
            UWCommonObjectProperties lOCommon = lOLoader != null && lOLoader.UWDataImporter != null
                ? lOLoader.UWDataImporter.CommonObjectProperties : null;

            return lOCommon != null && lOCommon.TryGet(UWObjectMechanics.AdventurerObjectId, out UWCommonObjectProperties.Entry lOEntry)
                ? lOEntry.Height : FallbackBodyHeightZ;
        }
    }

    private const int FallbackBodyHeightZ = 23;

    /// <summary>The player as the brain sees him: position in eighths, tile, feet in zpos and the facing eighth from
    /// the motion core (the heading byte's top three bits, as the core's body has it), loudness and visibility nibbles
    /// as UWPlayerVitals keeps them (deviation 24), the drawn weapon from the interaction's combat mode (PlayerData
    /// 0x5F bit 1 in the original).</summary>
    public CritterTarget SnapshotPlayer()
    {
        CritterTarget lOTarget = new CritterTarget();
        UWPlayerMotion lOMotion = fPlayerMotion;

        if (lOMotion == null)
            return lOTarget;

        UWPlayerVitals lOVitals = fSessionPlayer.Vitals;

        lOTarget.Exists = true;
        lOTarget.Index = UWCritterBrain.PlayerIndex;
        lOTarget.IsPlayer = true;
        lOTarget.IsCreature = true;
        lOTarget.ItemId = UWCritterBrain.PlayerItemId;
        lOTarget.X = (lOMotion.TileX << 3) | ((lOMotion.Params.X >> 5) & 7);
        lOTarget.Y = (lOMotion.TileY << 3) | ((lOMotion.Params.Y >> 5) & 7);
        lOTarget.ZPos = lOMotion.FeetZPos;
        lOTarget.TileX = lOMotion.TileX;
        lOTarget.TileY = lOMotion.TileY;
        lOTarget.ObjectHeight = PlayerBodyHeightZ;
        lOTarget.FacingEighth = lOMotion.Body.Direction;
        lOTarget.Loudness = lOVitals.Quietness;
        lOTarget.Visibility = lOVitals.Visibility;
        lOTarget.HitPoints = lOVitals.CurrentHP;
        lOTarget.Goal = 0;
        lOTarget.IsAlly = false;
        lOTarget.Kind = 0;

        Interaction lOInteraction = UWScene.Interaction;

        // The second game's fight command (G0 of the 2026-11-06 sweep: the idle Interaction always said no, so no
        // creature turned to an armed player, UWCritterBrain).
        lOTarget.WeaponDrawn = UWGameRun.IsSecondGame ? UWGameScreenUw2.Command == UWGameScreenUw2.CommandEnum.Fight
            : lOInteraction != null && lOInteraction.IsCombatModeActive;

        return lOTarget;
    }

    /// <summary>The remote camera's tile while it shows (camera trap, Roaming Sight), else the
    /// player's - see ICritterHost.ViewTile.</summary>
    public UWTilePos ViewTile
    {
        get
        {
            UWRemoteCamera lORemote = UWRemoteCamera.Current;

            if (lORemote != null && lORemote.IsActive && lORemote.ViewCamera != null)
            {
                Vector3 lOEye = lORemote.ViewCamera.transform.position;

                return UWTileQueries.WorldToTile(lOEye.x, lOEye.z);
            }

            UWPlayerMotion lOMotion = fPlayerMotion;

            return lOMotion != null ? new UWTilePos(lOMotion.TileX, lOMotion.TileY) : new UWTilePos(-100, -100);
        }
    }

    /// <summary>The player's status refreshed (his defence and protection of the part are the
    /// status pass's), then his combatant (UWCharacter.Combatant), his feet and his body's
    /// height in zpos - what the creature's blow on him reads.</summary>
    public bool TryGetPlayerAsDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
    {
        return TryGetSessionPlayerAsDefender(out pIDefender, out piFeetZ, out piBodyHeightZ);
    }

    /// <summary>The same for a missile (UWMissiles): one answer for the creature's blow and the flight's hit. The status
    /// refreshed by the game's player component where it runs (in noclip the first game's is off: the status of the
    /// last frame), the defender, the feet and the height the session's player's.</summary>
    public static bool TryGetSessionPlayerAsDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
    {
        UWPlayerMotion lOMotion = fPlayerMotion;

        pIDefender = null;
        piFeetZ = 0;
        piBodyHeightZ = 0;

        if (lOMotion == null)
            return false;

        // The status fresh before a blow, both games' host (phase E step E3f; nothing without vitals).
        fSessionPlayer.Host?.RefreshStatus();

        pIDefender = fSessionPlayer.Defender;
        piFeetZ = lOMotion.FeetZPos;
        piBodyHeightZ = PlayerBodyHeightZ;

        return true;
    }

    // ------------------------------------------------- Melee

    /// <summary>Where a blow met an object: its body and the point (for the impact).</summary>
    private sealed class ObjectPlace
    {
        public readonly UWDamageable Body;

        public readonly Vector3 At;

        public ObjectPlace(UWDamageable pOBody, Vector3 pOAt)
        {
            Body = pOBody;
            At = pOAt;
        }
    }

    private static UWMeleeContact fObjectContact(UWDamageable pOBody, Vector3 pOAt)
    {
        return UWMeleeContact.OfObject(UWWorld.TargetOf(pOBody), pOBody != null && pOBody.TakesBlows,
            pOBody != null ? pOBody.name : null, new ObjectPlace(pOBody, pOAt));
    }

    /// <summary>
    /// The defender of a creature's blow (the front of UWCritter.OnBlow until cleanup step 4.11): resolve_attack on the core
    /// (UWMobileWorld.FindCreatureBlowTarget) - the probe of critter_attack's weapon size 2 at the third of the body the
    /// ninth picks, five eighths along the full facing, the nearest body in its height from the level data's boxes: the
    /// player, a creature, or a lying object. A DOOR is such an object, its box radius 3 around its position, open or
    /// closed (per user, 2026-09-29, SAVE3 of the original: a goblin in the frame of an open door strikes the door, not the
    /// player behind it). With no object in the probe the wall walk and its spark (find_wall_coll). Phase D2 W10c, a fix on
    /// main 2026-12-02 per user (D1, the original's rule): until then a PhysX capsule over the whole body, a door test in
    /// the plane beside it and a ray's point on the drawn walls.
    /// </summary>
    public UWMeleeContact FindMeleeDefender(UWCreatureActor pOAttacker, int piNinth)
    {
        UWCritter lOAttacker = pOAttacker != null ? pOAttacker.View as UWCritter : null;
        UWLevelLoader lOLoader = fLoader;
        UWMotionHost lOHost = lOLoader != null ? UWMotionHost.Ensure(lOLoader) : null;

        if (lOAttacker == null || lOHost == null)
            return UWMeleeContact.Nothing;

        lOHost.Mobile.FindCreatureBlowTarget(pOAttacker, piNinth, out UWObject lOObject, out UWCreatureActor lODefender,
            out bool lbPlayer, out bool lbWall, out int liSparkX8, out int liSparkY8, out int liSparkZ);

        if (lbPlayer)
            return UWMeleeContact.Player();

        if (lODefender != null)
            return UWMeleeContact.OfCreature(lODefender);

        if (lbWall)
            return UWMeleeContact.OfWorld(string.Format("the wall at eighths {0}/{1}", liSparkX8, liSparkY8),
                new Vector3(UWUnits.EighthsToWorldAxis(liSparkX8), UWUnits.ZPosToWorld(liSparkZ), UWUnits.EighthsToWorldAxis(liSparkY8)));

        if (lOObject == null)
            return UWMeleeContact.Nothing;

        // AN OBJECT IN THE WAY IS THE DEFENDER (per user, 2026-09-29: a goblin striking at the
        // player through an open door knocked the door from quality 40 to 33 in the original,
        // ours never touched it). CalculateAttackResults_seg022_230E_6B9 rolls no check against an
        // object that is not a creature, and AttackerAppliesFinalDamage_seg022_8A5 subtracts armour
        // only for creatures - the rolled damage, charge and flank go into DamageObject with type 4.
        // One without hit points shows the impact on it and the miss, as the world does.
        UWDamageable lOBody = fObjectBody(lOLoader, lOObject, lOAttacker.BodyPosition, out Vector3 lOAt);

        if (lOBody != null && lOBody.TakesBlows && lOBody.GetComponentInParent<UWCritter>() == null)
            return fObjectContact(lOBody, lOAt);

        return UWMeleeContact.OfWorld(string.Format("object 0x{0:X3} at {1}/{2}", lOObject.ID, lOObject.TileX, lOObject.TileY), lOAt);
    }

    /// <summary>The picture of a lying object the blow struck: its body with hit points (a door's own, a chest's) and the
    /// point of its drawn bounds nearest the attacker - or, without a picture, its position in the level data.</summary>
    private static UWDamageable fObjectBody(UWLevelLoader pOLoader, UWObject pOObject, Vector3 pOFrom, out Vector3 pOAt)
    {
        pOAt = new Vector3(UWUnits.EighthsToWorldAxis((pOObject.TileX << 3) + pOObject.XPos), UWUnits.ZPosToWorld(pOObject.ZPos),
            UWUnits.EighthsToWorldAxis((pOObject.TileY << 3) + pOObject.YPos));

        if (!pOLoader.TryGetEntity(pOObject, out UWEntityInfo lOEntity) || lOEntity == null)
            return null;

        UWPickTarget lOShape = UWPickTarget.ShapeOf(lOEntity);

        if (lOShape != null)
            pOAt = lOShape.WorldBounds.ClosestPoint(pOFrom);

        return lOEntity.GetComponentInParent<UWDamageable>();
    }

    public UWMeleeContact DoorContact(UWObject pODoorData)
    {
        UWLevelLoader lOLoader = fLoader;
        UWEntityInfo lOEntity;

        if (pODoorData == null || lOLoader == null || !lOLoader.TryGetEntity(pODoorData, out lOEntity) || lOEntity == null)
            return UWMeleeContact.Nothing;

        UWDoor lODoor = lOEntity.GetComponentInParent<UWDoor>();
        UWDamageable lODamageable = lODoor != null ? lODoor.Damageable : null;

        if (lODamageable == null)
            return UWMeleeContact.Nothing;

        return UWMeleeContact.OfObject(UWWorld.TargetOf(lODamageable), lODamageable.TakesBlows, lODamageable.name,
            lOEntity.transform.position);
    }

    /// <summary>Sound 3 at the avatar with the volume of the damage before the armour, or the
    /// blocked sound (7 or 8) at the player's body.</summary>
    public void ShowBlowOnPlayer(in UWAttackOutcome pOOutcome)
    {
        if (pOOutcome.Hit)
        {
            UWAudioService.PlayEffect(UWSoundEffectId.HitPlayer, pOOutcome.HitVolume);

            return;
        }

        UWPlayerMotion lOMotion = fPlayerMotion;

        if (lOMotion != null)
            UWAudioService.PlayEffectAt(pOOutcome.BlockedSound, UWPlayerMovement.FeetPointOf(lOMotion));
    }

    /// <summary>
    /// THE IMPACT AND THE SOUND AT THE HEIGHT OF THE BLOW (per user, 2026-09-29: the door was
    /// hit without either). The original plays sound 4 at the object with volume damage * 4
    /// and puts the impact animation 0x1CB where the blow met it, at the blow's height and at
    /// least 2 above the door's own base. A door object stands at height 0 - its mesh carries
    /// the floor - so the point takes the creature's eye height and moves a little towards it
    /// to be seen in front of the leaf.
    /// </summary>
    public void ShowBlowOnObject(UWCreatureActor pOAttacker, in UWMeleeContact pOContact, int piVolume)
    {
        ObjectPlace lOPlace = pOContact.Place as ObjectPlace;
        UWCritter lOAttacker = pOAttacker != null ? pOAttacker.View as UWCritter : null;

        if (lOPlace == null || lOAttacker == null)
            return;

        UWLevelLoader lOLoader = fLoader;
        Vector3 lOEye = lOAttacker.EyePosition;
        Vector3 lOAt = new Vector3(lOPlace.At.x, lOEye.y, lOPlace.At.z);

        // A DOOR lifts the impact to its own height + 2 (AttackerAppliesFinalDamage, door
        // branch before the impact): an open door object stands 24 above its floor, so the flash
        // shows at the underside of the lintel (per user, 2026-09-29, in the original).
        UWDoor lODoor = lOPlace.Body != null ? lOPlace.Body.GetComponent<UWDoor>() : null;

        if (lODoor != null && lOLoader != null)
        {
            int liDoorZ = (!lODoor.IsClosed ? OpenDoorRaiseZ : 0) + DoorImpactAboveZ;

            lOAt.y = Mathf.Max(lOAt.y, lOLoader.GetFloorHeightAt(lOPlace.At) + (liDoorZ * UWWorldScale.ZPosStep));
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
        UWAudioService.PlayEffectAt(UWGameSession.Current.Game.Combat.OtherHitSound(UWAttackUw2.LastPlayerWeaponKind), lOAt, piVolume);
    }

    /// <summary>The impact flash and hit sound where the blow met the world. A collider that
    /// overlapped the capsule's start has no point (Unity reports zero); the impact then sits
    /// one radius ahead of the creature.</summary>
    public void ShowBlowOnWorld(UWCreatureActor pOAttacker, in UWMeleeContact pOContact)
    {
        UWLevelLoader lOLoader = fLoader;
        UWCritter lOAttacker = pOAttacker != null ? pOAttacker.View as UWCritter : null;

        // The spark's eighth and z from find_wall_coll, or the point on a struck object without hit points.
        if (lOLoader == null || lOAttacker == null || !(pOContact.Place is Vector3 lOAt))
            return;

        lOLoader.SpawnEffectAt(UWObjectMechanics.FlashEffectObjectId, lOAt, UWCritter.BlowEffectSeconds);

        // NO SOUND OF ITS OWN (sound audit 2026-11-17, built 2026-11-18): attack_hit plays the wall's sound only for the
        // player's blow (fromwho == 1; uw1 combat/COMBAT.C:213, uw2 :206) - a creature's blow on a wall is the miss alone,
        // which the attacker plays. Ours played effect 4 here as well.
    }

    public void ShowDoorBashed(in UWMeleeContact pOContact, int piVolume)
    {
        if (pOContact.Place is Vector3 lOAt)
            UWAudioService.PlayEffectAt(UWGameSession.Current.Game.Combat.OtherHitSound(UWAttackUw2.LastPlayerWeaponKind), lOAt, piVolume);
    }

    // ------------------------------------------------- Missiles

    public bool LaunchMissile(UWCreatureActor pOLauncher, int piObjectId, int piPitch, int piBaseDamage, int piDamageType,
        int piImpactId, int piLaunchSound = UWSoundEffectId.Miss)
    {
        UWLevelLoader lOLoader = fLoader;
        UWCritter lOCritter = pOLauncher != null ? pOLauncher.View as UWCritter : null;

        if (lOLoader == null || lOCritter == null)
            return false;

        return UWMissiles.Ensure(lOLoader).LaunchFromCreature(lOCritter, piObjectId, piPitch, piBaseDamage, piDamageType,
            piImpactId, piLaunchSound) != null;
    }

    // ------------------------------------------------- Talk and music

    /// <summary>
    /// A CREATURE'S OWN TALK GOES TO ITS GAME'S CONVERSATION (per user 2026-11-14: Lord British's goal 10 never opened
    /// a talk in the second game, and he stood at goal 12 afterwards). The second game's session talks through
    /// UWGameScreenUw2.TalkTo, the first game's through the Interaction; until then both took the first game's, whose
    /// talk does not show in the second game's session.
    /// </summary>
    public bool CanTalk => UWGameRun.IsSecondGame
        ? !UWConversationScreenUw2.IsOpen && UWGameScreenUw2.Current != null
        : !UWConversationController.IsAnyOpen && UWScene.Interaction != null;

    public void Talk(UWNpc pONpc)
    {
        if (UWGameRun.IsSecondGame)
        {
            UWLevelLoader lOLoader = fLoader;

            if (UWGameScreenUw2.Current != null && lOLoader != null && lOLoader.TryGetEntity(pONpc, out UWEntityInfo lOEntity))
                UWGameScreenUw2.Current.TalkTo(lOEntity);

            return;
        }

        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null)
            lOInteraction.TryTalkToNpcData(pONpc);
    }

    public int MusicTheme => UWAudioService.CurrentTheme;

    public void MarkCombatMusic()
    {
        UWAudioService.Music.MarkCombat();
    }
}
