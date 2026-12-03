using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE WORLD OF THE FLYING OBJECTS (stage 1 of the motion rework, 2026-10-05): every thrown
/// thing, arrow, spell missile, trap bolt and boulder is a mobile record of the original
/// (UWMobileRecord) that the engine-free motion core steps on the world clock
/// (UWMobileObjectMotion, 16 ticks per unit, as ProcessMobileObjects does). This component is
/// the core's host: it answers for the tiles and for the objects of a tile - the lying things of
/// the level, the creatures where their records stand, the player at his feet, the other
/// flights - and carries out what a hit, a landing or a removal does in the game. Unity shows
/// the result: UWProjectileFlight moves the picture between the steps.
///
/// Lives on the level object beside UWCritterDriver, which runs the due steps right after the
/// creatures' (Ensure).
///
/// THE SPLIT (cleanup step 3.5, 2026-10-17): this was UWProjectileWorld. The motion core's host
/// stayed here - the two interfaces IUWMotionWorld and IUWMobileObjectHost, unchanged, the
/// flights' list and their clock, the transient indices of the collision scans and the probes
/// over the same bodies (the closing door, the player's blow). What the flights do in the game -
/// the launches, a damage trap's strike, the hits, the blast and the impact - went to UWMissiles
/// (Missiles), which this host calls back. The thin UWProjectileWorld facade left for the trap
/// and spell hosts went in step 3.3 (2026-10-17), when they were rerouted.
///
/// THE MOBILE WORLD IS THE CORE'S (cleanup plan 2, phase D step W6, 2026-12-02): the bodies of a tile, the transient
/// indices, the flights' list with their slots, the door and blow probes, the pass test, the player's touch at a launch and
/// the queues of what the motion met are UWMobileWorld (Mobile). This host answers it for the engine (IUWMobileWorldHost:
/// the level, the data, where the player stands), fires the queues at the same points of the frame as before, and keeps
/// what the missiles do (UWMissiles, W7).
///
/// THE MISSILES ARE THE CORE'S (phase D step W7, 2026-12-02): a flight's hit, a meeting with a mover, its own wear and the
/// detonation go to UWMissileWorld (Missiles.Core); UWMissiles is its engine side - the pictures, sounds and bodies.
/// </summary>
public class UWMotionHost : MonoBehaviour, IUWMotionWorld, IUWMobileObjectHost, IUWMobileWorldHost
{
    /// <summary>The modern motor (IUWModernMotor, phase C step 8): ours.</summary>
    public IUWModernMotor CreateModernMotor(UWCommonObjectProperties pOProperties) => new UWCharacterMotor(this, pOProperties);

    public static UWMotionHost Instance { get; private set; }

    private UWLevelLoader mOLoader;

    private UWMobileObjectMotion mOMotion;

    private UWMissiles mOMissiles;

    private UWMobileWorld mOMobile;

    /// <summary>The core's mobile world (phase D step W6): bodies, indices, flights, probes, queues. A flight whose picture
    /// is gone counts as gone, as the list of pictures had it.</summary>
    public UWMobileWorld Mobile => mOMobile ?? (mOMobile = new UWMobileWorld(this, this) { IsShown = pOFlight => fViewOf(pOFlight) != null });

    /// <summary>A flight's picture, null when it has none or it is destroyed (Unity's null).</summary>
    private static UWProjectileFlight fViewOf(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = pOFlight != null ? pOFlight.View as UWProjectileFlight : null;

        return lOView != null ? lOView : null;
    }

    /// <summary>A shown flight's picture goes (UWMobileWorld.EndFlight, EndAllFlights).</summary>
    private static void fEndView(UWFlight pOFlight)
    {
        UWProjectileFlight lOView = fViewOf(pOFlight);

        if (lOView != null)
            lOView.End();
    }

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

    private void Awake()
    {
        Instance = this;
        mOLoader = GetComponent<UWLevelLoader>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private UWMobileObjectMotion fMotion()
    {
        if (mOMotion == null && mOLoader != null && mOLoader.UWDataImporter != null)
            mOMotion = new UWMobileObjectMotion(this, this, mOLoader.UWDataImporter.CommonObjectProperties);

        return mOMotion;
    }

    /// <summary>The flying objects' motion (UWMobileObjectMotion), made when the level's data is
    /// there; null before. UWMissiles launches on it.</summary>
    public UWMobileObjectMotion ObjectMotion => fMotion();

    /// <summary>What the flights do in the game - launches, strikes, blast, impact (cleanup step
    /// 3.5, 2026-10-17).</summary>
    public UWMissiles Missiles
    {
        get
        {
            if (mOMissiles == null)
                mOMissiles = new UWMissiles(this);

            return mOMissiles;
        }
    }

    private UWCreatureMotion mOCreatureMotion;

    private UWTileRoute mOTileRoute;

    private UWTileTraverse mOTileTraverse;

    /// <summary>The creatures' tile routes on the same world (stage 2): the straight line and
    /// the path search of UW.EXE, shared by every creature (UWCritter sets its context on the
    /// traverse before a route runs).</summary>
    public UWTileRoute TileRoute
    {
        get
        {
            if (mOTileRoute == null)
                mOTileRoute = new UWTileRoute();

            return mOTileRoute;
        }
    }

    public UWTileTraverse TileTraverse
    {
        get
        {
            if (mOTileTraverse == null && mOLoader != null && mOLoader.UWDataImporter != null)
                mOTileTraverse = new UWTileTraverse(this, mOLoader.UWDataImporter.CommonObjectProperties, TileRoute);

            return mOTileTraverse;
        }
    }

    /// <summary>The creatures' motion on the same world (stage 2 of the motion rework):
    /// UWCreatureActor's RunMotion steps its record on it.</summary>
    public UWCreatureMotion CreatureMotion
    {
        get
        {
            if (mOCreatureMotion == null && mOLoader != null && mOLoader.UWDataImporter != null)
            {
                mOCreatureMotion = new UWCreatureMotion(this, mOLoader.UWDataImporter.CommonObjectProperties);
                // A peaceful creature in the second game's castle walks through the player (UWCreaturePass).
                mOCreatureMotion.Core.PassesThrough = PassesThrough;
            }

            return mOCreatureMotion;
        }
    }

    // ------------------------------------------------- Walking through peaceful people (UWCreaturePass)

    /// <summary>The pass test for the cores that move the player (UWPlayerMovement sets it on UWPlayerMotion) and the
    /// creatures (CreatureMotion's core); never on the blow's, the doors' or the arrival's core. The core's
    /// (UWMobileWorld.PassesThrough).</summary>
    public System.Func<int, UWMotionBody, bool> PassesThrough => Mobile.PassesThrough;

    /// <summary>The COMOBJ entry of an object id, or the empty entry before the data is there.</summary>
    public UWCommonObjectProperties.Entry Entry(int piItemId) => Mobile.Entry(piItemId);

    // ------------------------------------------------- IUWMobileWorldHost

    public UWLevel Level => mOLoader != null ? mOLoader.CurrentLevel : null;

    public UWCommonObjectProperties Properties => mOLoader != null && mOLoader.UWDataImporter != null
        ? mOLoader.UWDataImporter.CommonObjectProperties : null;

    public UWTerrain Terrain => mOLoader != null && mOLoader.UWDataImporter != null ? mOLoader.UWDataImporter.Terrain : null;

    public bool IsSecondGame => UWGameRun.IsSecondGameWorld;

    /// <summary>
    /// THE PLAYER'S BODY: on the motion core (stage 3) his params block says where he is; before it, the camera's feet.
    /// </summary>
    public bool TryGetPlayerBody(out int piTileX, out int piTileY, out UWMotionBody pOBody)
    {
        UWPlayerMovement lOMovement = UWScene.PlayerMovement;

        if (lOMovement != null && lOMovement.UsesMotionCore)
        {
            piTileX = lOMovement.Motion.TileX;
            piTileY = lOMovement.Motion.TileY;
            pOBody = lOMovement.Motion.Body;

            return true;
        }

        piTileX = -1;
        piTileY = -1;
        pOBody = default;

        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return false;

        Vector3 lOFeet = UWPlayerThrow.GetFeet(lOCamera.transform);
        int liX8 = UWViewpoint.WorldToOriginalX(lOFeet.x) >> 5;
        int liY8 = UWViewpoint.WorldToOriginalY(lOFeet.z) >> 5;

        piTileX = liX8 >> 3;
        piTileY = liY8 >> 3;
        pOBody = new UWMotionBody
        {
            Index = 1,
            ItemId = UWObjectMechanics.AdventurerObjectId,
            XPos = liX8 & 7,
            YPos = liY8 & 7,
            ZPos = UWViewpoint.WorldToOriginalZ(lOFeet.y) >> 3,
            IsMobile = true,
            IsCreature = true
        };

        return true;
    }

    /// <summary>The player's eighths (his params block's X and Y &gt;&gt; 5) and feet on the motion core; false before it.</summary>
    public bool TryGetPlayerEighths(out int piX8, out int piY8, out int piFeetZ)
    {
        UWPlayerMovement lOMovement = UWScene.PlayerMovement;

        if (lOMovement == null || !lOMovement.UsesMotionCore || lOMovement.Motion == null)
        {
            piX8 = 0;
            piY8 = 0;
            piFeetZ = 0;

            return false;
        }

        UWMotionParams p = lOMovement.Motion.Params;

        piX8 = p.X >> 5;
        piY8 = p.Y >> 5;
        piFeetZ = lOMovement.Motion.FeetZPos;

        return true;
    }

    // ------------------------------------------------- The clock

    /// <summary>The due steps of every flight at this clock (ProcessMobileObjects, after the
    /// creatures; UWMobileWorld.RunDue): the picture of each one stepped glides on.</summary>
    public void RunDue(UWCritterClock pOClock)
    {
        Mobile.RunDue(fMotion(), pOClock, pOFlight =>
        {
            UWProjectileFlight lOView = fViewOf(pOFlight);

            if (lOView != null)
                lOView.OnStepped(UWCritterDriver.PlayerHasSpeed);
        });
    }

    // ------------------------------------------------- The flights' list (UWMobileWorld)

    /// <summary>The world point of a record's fine position - its bottom.</summary>
    public static Vector3 WorldPosition(UWMobileRecord pORecord)
    {
        return UWViewpoint.OriginalToWorld(pORecord.FineX, pORecord.FineY, pORecord.FineZ);
    }

    /// <summary>The next transient index of a flight (from UWMobileWorld.FirstFlightIndex up).</summary>
    public int NewFlightIndex()
    {
        return Mobile.NewFlightIndex();
    }

    /// <summary>A flight joins the list, the level's things in flight and a mobile slot (UWMobileWorld.AddFlight).</summary>
    public void AddFlight(UWProjectileFlight pOFlight)
    {
        Mobile.AddFlight(pOFlight != null ? pOFlight.Flight : null);
    }

    /// <summary>The flight of this record is over: out of the list, its picture gone.</summary>
    public void EndFlight(UWMobileRecord pORecord)
    {
        Mobile.EndFlight(pORecord, false, fEndView);
    }

    /// <summary>
    /// The level is left or built anew (UWLevelLoader.fBuildLevel): the pictures go with the old
    /// level's objects, the flights' records stay in that level's InFlight and fly on when the
    /// player comes back (UWMissiles.ResumeFlights).
    /// </summary>
    public void ForgetFlights()
    {
        Mobile.ForgetFlights();
    }

    /// <summary>The level's things in flight wiped with every object (Armageddon,
    /// UWLevel.ResetObjectStore): their pictures go too.</summary>
    public void EndAllFlights()
    {
        Mobile.EndAllFlights(fEndView);
    }

    /// <summary>The flight with this transient index, or null.</summary>
    public UWProjectileFlight FlightAt(int piIndex)
    {
        return fViewOf(Mobile.FlightAt(piIndex));
    }

    /// <summary>The creature's view behind a mobile index, or null (the player, a flight, a lying thing).</summary>
    private static UWCritter fCritter(int piIndex)
    {
        if (!UWMobileWorld.IsCreatureIndex(piIndex))
            return null;

        // The registry by index (cleanup step 4.8, 2026-10-18; a walk of UWCritter.Active until then).
        return UWCritter.AtIndex(piIndex);
    }

    /// <summary>A collision index of a lying object (UWMobileWorld.IsStaticIndex).</summary>
    public static bool IsStaticIndex(int piIndex)
    {
        return UWMobileWorld.IsStaticIndex(piIndex);
    }

    /// <summary>The lying object behind a transient static index, or null.</summary>
    public UWObject StaticObjectAt(int piIndex)
    {
        return Mobile.StaticObjectAt(piIndex);
    }

    /// <summary>check_door and toast_animobj: whether the closed door would not fit where it stands
    /// (UWMobileWorld.ClosedDoorBlocked).</summary>
    public bool ClosedDoorBlocked(UWObject pODoor)
    {
        return Mobile.ClosedDoorBlocked(pODoor);
    }

    /// <summary>
    /// WHAT THE PLAYER'S BLOW STRIKES (UWMobileWorld.FindBlowTarget): on a hit pOObject is the lying object or pOCritter
    /// the creature's view.
    /// </summary>
    public int FindBlowTarget(int piX8, int piY8, int piZ, int piRadius, int piHeight, int piAttackerX8, int piAttackerY8,
        out UWObject pOObject, out UWCritter pOCritter)
    {
        int liFound = Mobile.FindBlowTarget(piX8, piY8, piZ, piRadius, piHeight, piAttackerX8, piAttackerY8, out pOObject,
            out UWCreatureActor lOActor);
        UWCritter lOCritter = lOActor != null ? lOActor.View as UWCritter : null;

        pOCritter = lOCritter != null ? lOCritter : null;

        return liFound;
    }

    /// <summary>The player's drop from the pointer (UWMobileWorld.FindDropSpot).</summary>
    public bool FindDropSpot(int piItemId, int piPlayerRadius, int piItemRadius, int piX8, int piY8, int piZ, int piHeading,
        out int piSpotX8, out int piSpotY8, out int piRestZ)
    {
        return Mobile.FindDropSpot(piItemId, piPlayerRadius, piItemRadius, piX8, piY8, piZ, piHeading, out piSpotX8,
            out piSpotY8, out piRestZ);
    }

    /// <summary>The blow's wall spark (UWMobileWorld.FindWallImpact).</summary>
    public bool FindWallImpact(int piProbeX8, int piProbeY8, int piZ, int piWeaponSize, int piHeight, int piAttackerX8,
        int piAttackerY8, int piHeading, out int piSparkX8, out int piSparkY8, out int piSparkZ)
    {
        return Mobile.FindWallImpact(piProbeX8, piProbeY8, piZ, piWeaponSize, piHeight, piAttackerX8, piAttackerY8,
            piHeading, out piSparkX8, out piSparkY8, out piSparkZ);
    }

    // ------------------------------------------------- IUWMotionWorld

    public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
    {
        return Mobile.TryGetTile(piTileX, piTileY, out piType, out piFloorNibble, out piTerrain);
    }

    /// <summary>The bodies of a tile (UWMobileWorld.GetBodiesInTile).</summary>
    public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto)
    {
        Mobile.GetBodiesInTile(piTileX, piTileY, pOInto);
    }

    /// <summary>The original's rand, 0..0x7FFF, from the session's generator (cleanup step 2.8,
    /// 2026-10-14).</summary>
    public int Random()
    {
        return Session.Random.Next(UWOriginalRandom.Range);
    }

    /// <summary>The game's session - the one UWLevelLoader made current with the data.</summary>
    public UWGameSession Session => UWGameSession.Current;

    public void UseOnMover(int piOtherIndex, int piMoverIndex, int piHitTileX, int piHitTileY)
    {
        // The glowing rock joining a carried one is the player's (UWTouchGather); a flying
        // thing passing it does nothing in the original either (the user is not the player).
        //
        // A CREATURE OR THE PLAYER WALKING INTO A FLYING MISSILE is struck by it (2026-10-19, the
        // user's decision "as the original"): do_objhit uses the usable missile on the mover, UseObj
        // runs missile_newhit with the mover as what it hit (UnderworldExhumed motion/OBJPHYS.C:
        // 141-200, obj/USEITEMS.C:90-92), charged to the missile's owner. Then the core hands the
        // mover's momentum to a missile with mass - an arrow, a bolt, a stone (bounce_obj,
        // OBJPHYS.C:69-95, speed 0xEB; PushObject below) - so it flies on ahead and does not strike
        // the same creature on every step. Until then a creature passed through it unhurt, and the
        // player's walk-in was a distance test of its own (UWMissiles.HitPlayerWalkingIn).
        // The core's since phase D step W7 (UWMissileWorld.WalkedInto); what is no flight is a rune.
        if (!Missiles.Core.WalkedInto(piOtherIndex, piMoverIndex))
            Mobile.QueueRune(piOtherIndex, piMoverIndex);
    }

    /// <summary>A mover's box met a move trigger: queued for after the motion (UWMobileWorld.TriggerMove, who sets it off
    /// and why it waits).</summary>
    public int TriggerMove(int piMoverIndex, int piOtherIndex, int piHitTileX, int piHitTileY)
    {
        return Mobile.TriggerMove(piMoverIndex, piOtherIndex);
    }

    /// <summary>The queued runes' UseRune (UWMobileWorld.FireRunes), through the second game's spell host (its world,
    /// vitals and record); without it the queue is only emptied.</summary>
    private void fFireRunes()
    {
        if (Mobile.PendingRunes == 0 || mOLoader == null)
            return;

        UWWorld lOWorld = UWWorld.Of(mOLoader);

        if (lOWorld == null || UWVitalsUw2.Current == null)
        {
            Mobile.FireRunes(null);

            return;
        }

        UWSpellHostUw2 lOHost = new UWSpellHostUw2(UWVitalsUw2.Current, mOLoader, UWSleepUw2.ScrollOf(lOWorld));

        Mobile.FireRunes((pORune, pOActor, pbCreature) =>
        {
            UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;
            UWEntityInfo lOEntity = lOCritter != null ? lOCritter.GetComponentInParent<UWEntityInfo>() : null;
            UWObject lOCreature = lOEntity != null ? lOEntity.ObjectData : null;

            if (pbCreature && lOCreature == null)
                return;

            UWRuneRulesUw2.Touch(pORune, lOCreature, lOHost);
        });
    }

    /// <summary>At the frame's end, after every step: the runes, the second game's plates and timers, then the move triggers
    /// creatures and things met (UWMobileWorld.FireOtherTriggers), with the mover as the one struck.</summary>
    private void LateUpdate()
    {
        fFireRunes();

        if (UWGameRun.IsSecondGameWorld)
        {
            fFollowPlatesUw2();
            fTickTimersUw2();
        }

        if (Mobile.PendingOtherTriggers == 0 || mOLoader == null)
            return;

        Interaction lOInteraction = UWScene.Interaction;

        Mobile.FireOtherTriggers((pOTrigger, pOActor, piThing) =>
        {
            UWCritter lOCritter = pOActor != null ? pOActor.View as UWCritter : null;

            // The second game's chain on its own rules (G3 part H1).
            if (UWGameRun.IsSecondGameWorld)
                UWTriggerSystem.TryFireMoveTriggerUw2(pOTrigger, mOLoader, lOCritter, piThing);
            else
                UWTriggerSystem.TryFireMoveTriggerBy(pOTrigger, mOLoader, lOInteraction, lOCritter, piThing);
        });
    }

    // ------------------------------------------------- The second game's plates and timers (G3 part H4)

    /// <summary>
    /// change_GrSq, set_phys_data and hgt_change for the second game (UWMobileWorld.FollowPlates): a mover's change of square
    /// or height runs the exit and enter plates (UWTrapRulesUw2.MoverMoved), the player's square after a set-up only the exit
    /// plates of the one he left.
    /// </summary>
    private void fFollowPlatesUw2()
    {
        UWWorld lOWorld = UWWorld.Of(mOLoader);

        if (mOLoader == null || mOLoader.CurrentLevel == null || lOWorld == null)
            return;

        Mobile.FollowPlates(lOWorld.Player.FeetSpot,
            (pOWas, pONow, pOActor) => UWTriggerSystem.MoverMovedUw2(pOWas.Tile, pOWas.ZPos, pONow.Tile, pONow.ZPos, mOLoader,
                pOActor != null ? pOActor.View as UWCritter : null),
            pOWas => UWTriggerSystem.PlayerSetUpUw2(pOWas.Tile, pOWas.ZPos, mOLoader));
    }

    /// <summary>player_setup (uw2 PHYSICS.C:497, after every teleport): UWMobileWorld.PlayerSetUp.</summary>
    public void PlayerSetUp()
    {
        Mobile.PlayerSetUp();
    }

    /// <summary>update_animobj's timers on the game clock; none while time is frozen. The eye of Roaming Sight counts as a
    /// second place to be near (lastXeye, lastYeye).</summary>
    private void fTickTimersUw2()
    {
        if (UWGameSession.Current == null || mOLoader == null || mOLoader.CurrentLevel == null)
            return;

        int liFrames = Mobile.TimerStepsDue(UWGameSession.Current.Schedule.Now);

        if (liFrames <= 0)
            return;

        if (UWVitalsUw2.Current != null && UWVitalsUw2.Current.Vitals != null && UWVitalsUw2.Current.Vitals.TimeIsFrozen)
            return;

        UWWorld lOWorld = UWWorld.Of(mOLoader);
        UWTilePos lOPlayer = lOWorld != null ? lOWorld.Player.FloorSpot.Tile : UWSpot.Nowhere.Tile;
        Camera lOEye = UWRoamingSight.IsAnyRunning ? UWViewpoint.Current : null;
        UWTilePos lOEyeTile = lOEye != null ? UWTileQueries.WorldToTile(lOEye.transform.position.x, lOEye.transform.position.z) : UWSpot.Nowhere.Tile;

        Mobile.TimerTick = UWTriggerSystem.TickTimersUw2(Mobile.TimerTick, System.Math.Min(liFrames, 8), lOPlayer, lOEyeTile, mOLoader);
    }

    /// <summary>Whether the player's steps queued a move trigger that FirePendingPlayerTriggers has not fired yet.</summary>
    public bool HasPendingPlayerTriggers => Mobile.HasPendingPlayerTriggers;

    /// <summary>The player's index as a mover.</summary>
    private const int PlayerMover = UWMobileWorld.PlayerIndex;

    /// <summary>The move triggers the player's motion met since the last call (UWMobileWorld.FirePlayerTriggers), each fired
    /// once - unless it fired in the same clock unit. One batch for both games since cleanup plan 2 phase B step 11 (cluster
    /// 15); only the firing is each game's - the second game's on its own rules (UWTrapRulesUw2, G3 part H1, 2026-11-13; its
    /// teleports alone since phase 2 step 5), whose teleport is carried out after the blink, so the rest of the batch runs on
    /// this level, as the original's chain does before its main loop moves the player.</summary>
    public void FirePendingPlayerTriggers()
    {
        if (!Mobile.HasPendingPlayerTriggers || mOLoader == null)
            return;

        bool lbSecondGame = UWGameRun.IsSecondGameWorld;
        Interaction lOInteraction = UWScene.Interaction;

        Mobile.FirePlayerTriggers(pOTrigger =>
        {
            if (lbSecondGame)
                UWTriggerSystem.TryFireMoveTriggerUw2(pOTrigger, mOLoader, null, 0);
            else
                UWTriggerSystem.TryFireMoveTrigger(pOTrigger, mOLoader, lOInteraction);
        });
    }

    /// <summary>A flight struck the player, a creature or a lying object (UWMissileWorld.MissileHits, the core's since phase
    /// D step W7).</summary>
    public bool MissileHits(int piMoverIndex, int piOtherIndex, int piMoverTileX, int piMoverTileY)
    {
        return Missiles.Core.MissileHits(piMoverIndex, piOtherIndex);
    }

    /// <summary>The momentum transfer (seg029_29EE_3): a creature's record takes the heading,
    /// the speed byte 5 and the vertical speed (UWCritter.Push); the player's record is written
    /// but never read by his motion in the original; a lying object is KNOCKED LOOSE (stage 2,
    /// 2026-10-05): it becomes a flight again - MakeMobile with the transferred heading, speed
    /// and vertical speed and no gravity bit - and slides, drops off its ledge or bounces as a
    /// thrown thing does, to lie where it stops. A THING IN FLIGHT takes them into its record
    /// (2026-10-19, the user's decision "as the original"; nothing moved it until then):
    /// bounce_obj -> set_phys_data on a mobile object (UWMobileObjectMotion.Push), so an arrow a
    /// creature or the player walks into flies on ahead of him, from its next step on.</summary>
    public void PushObject(int piOtherIndex, int piHeading, int piSpeed, int piVz, int piHitTileX, int piHitTileY)
    {
        UWCritter lOCritter = fCritter(piOtherIndex);

        if (lOCritter != null)
        {
            lOCritter.Push(piHeading, piSpeed, piVz);

            return;
        }

        UWProjectileFlight lOFlight = FlightAt(piOtherIndex);

        if (lOFlight != null)
        {
            // The record turns; the picture follows at the flight's next step - while Freeze Time
            // holds it the arrow stays as it is (per user on the original, 2026-10-19).
            UWMobileObjectMotion.Push(lOFlight.Record, piHeading, piSpeed, piVz);

            return;
        }

        UWObject lOObject = UWMobileWorld.IsStaticIndex(piOtherIndex) ? Mobile.StaticObjectAt(piOtherIndex) : null;

        if (lOObject == null || fMotion() == null || mOLoader == null)
            return;

        UWMobileRecord lORecord = new UWMobileRecord
        {
            Object = lOObject,
            Index = NewFlightIndex(),
            XPos = lOObject.XPos & 7,
            YPos = lOObject.YPos & 7,
            ZPos = lOObject.ZPos & 0x7F,
            Octant = lOObject.Heading & 7,
            Hp = lOObject.Quality & 0x3F
        };

        fMotion().MakeMobile(lORecord, lOObject.TileX, lOObject.TileY);

        // The write-back of the transferred params (ApplyProjectileMotion on the struck
        // record): heading, speed byte, vertical speed field; a static object's gravity is 0.
        UWMobileObjectMotion.Push(lORecord, piHeading, piSpeed, piVz);
        lORecord.GravityBit = false;
        lORecord.StaticHeading = lOObject.Heading & 7;

        if (!mOLoader.RemoveObjectFromWorld(lOObject))
            return;

        // The thing comes back to rest as the same object and gets a fresh index then.
        Mobile.ForgetStatic(piOtherIndex);
        Missiles.KnockLoose(lORecord);
    }

    public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
    {
        Vector3 lOAt = UWViewpoint.OriginalToWorld((piX8 << 5) + 16, (piY8 << 5) + 16, 0);

        if (mOLoader != null)
            lOAt.y = mOLoader.GetFloorHeightAt(lOAt);

        // The volume argument is the original's offset on the effect's loudness (a landing is
        // louder for a heavier thing, see UWMobileObjectMotion); dropped until 2026-10-11.
        UWAudioService.PlayEffectAt(piSound, lOAt, piVolume);
    }

    // ------------------------------------------------- IUWMobileObjectHost

    /// <summary>The player's body on the motion core (index 1), or a creature's record by its index (part E3).</summary>
    public bool TryGetSourceSpot(int piIndex, out int piX8, out int piY8, out int piZ)
    {
        piX8 = 0;
        piY8 = 0;
        piZ = 0;

        if (piIndex == PlayerMover)
        {
            UWPlayerMovement lOMovement = UWScene.PlayerMovement;

            if (lOMovement == null || !lOMovement.UsesMotionCore)
                return false;

            piX8 = (lOMovement.Motion.TileX << 3) + (lOMovement.Motion.Body.XPos & 7);
            piY8 = (lOMovement.Motion.TileY << 3) + (lOMovement.Motion.Body.YPos & 7);
            piZ = lOMovement.Motion.Body.ZPos;

            return true;
        }

        UWCritter lOCritter = fCritter(piIndex);
        UWEntityInfo lOEntity = lOCritter != null ? lOCritter.GetComponentInParent<UWEntityInfo>() : null;
        UWObject lONpc = lOEntity != null ? lOEntity.ObjectData : null;

        if (lONpc == null)
            return false;

        piX8 = (lONpc.TileX << 3) + (lONpc.XPos & 7);
        piY8 = (lONpc.TileY << 3) + (lONpc.YPos & 7);
        piZ = lONpc.ZPos;

        return true;
    }

    public int DungeonLevel => mOLoader != null ? mOLoader.CurrentLevelIndex + 1 : 0;

    public int ClockPhase => UWScene.CritterClock != null ? UWScene.CritterClock.Phase : 0;

    public void MoveToTile(UWMobileRecord pORecord, int piOldTileX, int piOldTileY, int piNewTileX, int piNewTileY)
    {
        // A flight is in no tile list; the scans ask the flights themselves.
    }

    /// <summary>The impact or the lava hurts the thing in flight (UWMissileWorld.DamageSelf, the core's since phase D step
    /// W7): worn, destroyed into debris that flies on, or gone.</summary>
    public bool DamageSelf(UWMobileRecord pORecord, int piDamage, int piType)
    {
        return Missiles.Core.DamageSelf(pORecord, piDamage, piType);
    }

    public void PlaySoundAtObject(int piSound, UWMobileRecord pORecord, int piVolume)
    {
        UWAudioService.PlayEffectAt(piSound, WorldPosition(pORecord), piVolume);
    }

    /// <summary>The homing dart's trail (UWHomingDartRules): the picture at the record's place for its length.</summary>
    public void ShowEffectAtObject(int piEffectObjectId, UWMobileRecord pORecord, int piFrames)
    {
        if (mOLoader == null)
            return;

        mOLoader.SpawnEffectAt(piEffectObjectId, WorldPosition(pORecord), UWExplosionRules.LengthToSeconds(piFrames));
    }

    public void Splash(UWMobileRecord pORecord)
    {
        // The picture alone: the core has played the water sound at the impact (DoCollision). AT THE SPOT OF THIS STEP
        // (a deviation, per user 2026-11-14): the record's fine position is still the step before when the object comes
        // to rest, and after a bounce off a wall that step is higher, so the splash hung in the air - in the original
        // too, a little lower. The tile, eighth and height written for this step are the water's surface, as for an
        // object put down there (UWLevelLoader.fPutInWater).
        if (mOLoader != null && pORecord != null)
            mOLoader.SpawnEffectAt(UWObjectMechanics.SplashEffectObjectId, UWViewpoint.OriginalToWorld((pORecord.TileX << 8) + (pORecord.XPos << 5) + 0xF,
                (pORecord.TileY << 8) + (pORecord.YPos << 5) + 0xF, pORecord.ZPos << 3), UWLevelLoader.SplashEffectSeconds);

        // mob_to_static: do_filanium right after the splash (the djinn quest's oil in the mud, the second game only).
        if (pORecord != null)
            UWDjinnUw2.OilInWater(mOLoader, pORecord.Object, pORecord.TileX, pORecord.TileY);
    }

    public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY)
    {
        return mOLoader != null && UWEndgame.TryDestroyTalismanInLava(mOLoader, pORecord.Object, piTileX, piTileY,
            WorldPosition(pORecord));
    }

    public void OnDemoted(UWMobileRecord pORecord)
    {
        if (mOLoader != null && mOLoader.UWDataImporter != null)
            UWObjectMechanics.ExtinguishInWorld(pORecord.Object, mOLoader.UWDataImporter.Textures);
    }

    /// <summary>DetonateProjectile at rest: the blast on the tile and the explosion's picture (UWMissileWorld.Detonate).</summary>
    public int Detonate(UWMobileRecord pORecord, int piTileX, int piTileY, int piOwner)
    {
        return Missiles.Core.Detonate(pORecord, piTileX, piTileY, piOwner);
    }

    public void Remove(UWMobileRecord pORecord)
    {
        EndFlight(pORecord);
    }

    public void PlaceAtRest(UWMobileRecord pORecord, int piOctant, int piQuality)
    {
        Mobile.EndFlight(pORecord, true, fEndView);

        UWObject lOObject = pORecord.Object;

        if (lOObject == null || mOLoader == null)
            return;

        lOObject.Quality = (ushort)(piQuality & 0x3F);
        lOObject.Heading = (ushort)(piOctant & 7);
        lOObject.TileX = pORecord.TileX;
        lOObject.TileY = pORecord.TileY;
        lOObject.XPos = (ushort)pORecord.XPos;
        lOObject.YPos = (ushort)pORecord.YPos;
        lOObject.ZPos = pORecord.ZPos;

        // mob_to_static's Obj_Add: at the head of the tile's list (2026-10-18).
        mOLoader.PlaceRestingObject(lOObject, pORecord.TileX, pORecord.TileY, UWWorldEdit.Arrival.Landed);

        // The second game: a thing coming to rest on a square is an arrival there (set_phys_data's enter, then the plates;
        // IUWTrapVariant.RestingThingPlateMode, none in the first game).
        int liPlateMode = UWGameSession.Current.Game.Traps.RestingThingPlateMode;

        if (liPlateMode >= 0)
            UWTriggerSystem.CheckPlatesUw2(pORecord.TileX, pORecord.TileY, pORecord.ZPos, liPlateMode, mOLoader, UWTrapRules.Setter.Thing);
    }

    public UWLevelLoader Loader => mOLoader;
}
