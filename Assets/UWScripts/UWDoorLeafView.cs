using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE PICTURE OF A MOVING LEAF (cleanup plan 2, phase D step W9, 2026-12-02): what DoorMover and PortcullisMover share
/// as views of the core's leaf motion (UWDoorMotion of the door's UWDoorActor). The session world's door clock steps the
/// motion on the original's grid (UWDoorActors.Advance, decision D6); the view shows how far its picture glides open
/// (UWDoorMotion.Shown; the subclass turns the leaf or lifts the grate by the change), switches the player's collisions
/// with the closed state, and plays the start and shut sounds (none while the second game's quick_time holds). Until W9
/// each mover held the motion itself, on the frame's real time.
///
/// A DOOR DOES NOT CLOSE ONTO THE PLAYER. Watched in the original (per user, 2026-09-19): while the door is closing,
/// anyone in its tile makes it spring back open, and the collision comes back only with the door COMPLETELY shut. The
/// closing leaf asks the tile blocker's box for the player and the core's check_door for anything else in the doorway
/// (UWDoorActor.ClosedLeafBlocked; per user 2026-10-13: a goblin in the doorway let it shut).
/// </summary>
public abstract class UWDoorLeafView : MonoBehaviour, IUsableDoor
{
    private UWDoorActor mOActor;

    private UWDoorMotion mOMotion;

    /// <summary>How far open the pose shows; the leaf moves by the difference to the motion's Shown.</summary>
    private float mfShown;

    private BoxCollider mOTileBlocker;

    private readonly List<Collider> mOCoupledColliders = new List<Collider>();

    private Vector3 mvSoundAt;

    private bool mbSoundAtSet;

    private int miStartOrder;

    /// <summary>The motion this view shows; null until the level build binds the door.</summary>
    public UWDoorMotion Motion => mOMotion;

    public bool IsClosed => mOMotion != null && mOMotion.IsClosed;

    /// <summary>The leaf or grate is on its way. The original has swapped the door for the moving door 0x1CF meanwhile,
    /// and looking says so.</summary>
    public bool IsMoving => mOMotion != null && mOMotion.IsMoving;

    public bool IsHeadingClosed => mOMotion != null && mOMotion.IsHeadingClosed;

    /// <summary>The level build hands the core's door in (UWObjectSpawner); its motion is begun already.</summary>
    public void Bind(UWDoorActor pOActor)
    {
        fUnbind();

        mOActor = pOActor;
        mOMotion = pOActor != null ? pOActor.Motion : null;

        if (mOMotion == null)
            return;

        mOActor.PlayerBlocks = fPlayerInTile;

        mOMotion.ClosedChanged += fOnClosedChanged;
        mOMotion.Started += fOnStarted;
        mOMotion.Shut += fOnShut;
    }

    private void fUnbind()
    {
        if (mOMotion == null)
            return;

        mOMotion.ClosedChanged -= fOnClosedChanged;
        mOMotion.Started -= fOnStarted;
        mOMotion.Shut -= fOnShut;
    }

    protected virtual void OnDestroy()
    {
        fUnbind();
    }

    /// <summary>The box that fills the door's tile while it is closed (UWObjectSpawner.fAddClosedDoorBlocker). Switched
    /// OFF while the door is open - rays and missiles pass - and the door's measure of "the player stands in my tile"
    /// when it tries to close.</summary>
    public void SetTileBlocker(BoxCollider pOBlocker)
    {
        mOTileBlocker = pOBlocker;

        if (pOBlocker != null && didStart)
            pOBlocker.enabled = IsClosed;
    }

    /// <summary>A foreign collider that blocks the player exactly when the door is closed - the door frame
    /// (UWObjectSpawner.fSpawnDoorFrames).</summary>
    public void AddCoupledCollider(Collider pOCollider)
    {
        if (pOCollider == null)
            return;

        mOCoupledColliders.Add(pOCollider);

        // Before Start, Start sets the state for all of them anyway; afterwards right here.
        if (didStart)
            UWPlayerCollision.SetIgnored(pOCollider, !IsClosed);
    }

    /// <summary>The closed pose is the one the spawner gave; a door open from the start is shown at its end at once.</summary>
    protected virtual void Start()
    {
        // Where the door's sounds come from, before the leaf moves.
        mvSoundAt = transform.position;
        mbSoundAtSet = true;

        RememberClosedPose();
        mfShown = 0f;
        fShowOpen();
        fApplyClosedState();
    }

    private void Update()
    {
        fShowOpen();
    }

    /// <summary>The player in the tile blocker's box (PhysX) - the door's measure of the player in its doorway, asked by
    /// the core's door with check_door (UWDoorActor.PlayerBlocks).</summary>
    private bool fPlayerInTile()
    {
        return UWPlayerCollision.OverlapsPlayer(mOTileBlocker);
    }

    private void fShowOpen()
    {
        if (mOMotion == null || !didStartPose)
            return;

        float lfChange = mOMotion.Shown - mfShown;

        if (lfChange != 0f)
            ShowOpenChange(lfChange);

        mfShown = mOMotion.Shown;
    }

    /// <summary>Start has run far enough to show poses (the closed pose is remembered).</summary>
    private bool didStartPose => mbSoundAtSet;

    private void fApplyClosedState()
    {
        bool lbIgnore = !IsClosed;

        foreach (Collider lOCollider in OwnColliders())
            UWPlayerCollision.SetIgnored(lOCollider, lbIgnore);

        foreach (Collider lOCoupled in mOCoupledColliders)
            UWPlayerCollision.SetIgnored(lOCoupled, lbIgnore);

        if (mOTileBlocker != null)
            mOTileBlocker.enabled = IsClosed;
    }

    private void fOnClosedChanged()
    {
        // Before Start, Start applies it (the player may not be there yet).
        if (didStart)
            fApplyClosedState();
    }

    private void fOnStarted()
    {
        miStartOrder = UWDoorShutSounds.NextStartOrder();

        if (mOActor == null || !mOActor.IsQuiet)
            UWAudioService.PlayEffectAt(StartSound, fSoundAt);
    }

    private void fOnShut()
    {
        if (didStartPose)
        {
            ShowShut();
            mfShown = 0f;
        }

        if (mOActor == null || !mOActor.IsQuiet)
            UWDoorShutSounds.Request(ShutSound, fSoundAt, miStartOrder);
    }

    private Vector3 fSoundAt => mbSoundAtSet ? mvSoundAt : transform.position;

    /// <summary>The colliders of the leaf itself the player meets while it is closed.</summary>
    protected abstract IEnumerable<Collider> OwnColliders();

    /// <summary>Remembers the closed pose (Start, before anything moves).</summary>
    protected abstract void RememberClosedPose();

    /// <summary>Moves the leaf by a change of the motion's Open (degrees for a door, lift for a portcullis).</summary>
    protected abstract void ShowOpenChange(float pfChange);

    /// <summary>The leaf at its closed pose, the moment it shuts.</summary>
    protected abstract void ShowShut();

    protected abstract int StartSound { get; }

    protected abstract int ShutSound { get; }
}
