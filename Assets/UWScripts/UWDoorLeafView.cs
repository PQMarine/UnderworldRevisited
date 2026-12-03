using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE PICTURE OF A MOVING LEAF (cleanup plan 2, phase D step W9, 2026-12-02): what DoorMover and PortcullisMover share
/// as views of the core's leaf motion (UWDoorMotion of the door's UWDoorActor). The session world's door clock steps the
/// motion on the original's grid (UWDoorActors.Advance, decision D6); the view shows how far its picture glides open
/// (UWDoorMotion.Shown; the subclass turns the leaf or lifts the grate by the change) and plays the start and shut sounds (none while the second game's quick_time holds). Until W9
/// each mover held the motion itself, on the frame's real time.
///
/// A DOOR DOES NOT CLOSE ONTO THE PLAYER. Watched in the original (per user, 2026-09-19): while the door is closing,
/// anyone in its doorway makes it spring back open, and the collision comes back only with the door COMPLETELY shut.
/// The closing leaf asks the core's check_door for anything in the doorway, the player included
/// (UWDoorActor.ClosedLeafBlocked; per user 2026-10-13: a goblin in the doorway let it shut). Until phase D2 W11a
/// (2026-12-02) a box round the door's spot (the tile blocker) asked PhysX for the player's capsule as well.
/// </summary>
public abstract class UWDoorLeafView : MonoBehaviour, IUsableDoor
{
    private UWDoorActor mOActor;

    private UWDoorMotion mOMotion;

    /// <summary>How far open the pose shows; the leaf moves by the difference to the motion's Shown.</summary>
    private float mfShown;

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

        mOMotion.Started += fOnStarted;
        mOMotion.Shut += fOnShut;
    }

    private void fUnbind()
    {
        if (mOMotion == null)
            return;

        mOMotion.Started -= fOnStarted;
        mOMotion.Shut -= fOnShut;
    }

    protected virtual void OnDestroy()
    {
        fUnbind();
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
    }

    private void Update()
    {
        fShowOpen();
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

    /// <summary>Remembers the closed pose (Start, before anything moves).</summary>
    protected abstract void RememberClosedPose();

    /// <summary>Moves the leaf by a change of the motion's Open (degrees for a door, lift for a portcullis).</summary>
    protected abstract void ShowOpenChange(float pfChange);

    /// <summary>The leaf at its closed pose, the moment it shuts.</summary>
    protected abstract void ShowShut();

    protected abstract int StartSound { get; }

    protected abstract int ShutSound { get; }
}
