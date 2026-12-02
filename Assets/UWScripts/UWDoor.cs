using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE VIEW OF A DOOR (cleanup plan 2, phase D step W9, 2026-12-02): the door, portcullis or secret door's component, by
/// which a ray, a look or a use finds the door behind the picture. The door itself - its object, the leaf's motion, the
/// lock, the body, Toggle/Open/Close, the write into the data - is the core's UWDoorActor, which the level build makes
/// with this view (UWObjectSpawner, Bind) and the session world keeps (UWDoorActors); this component forwards to it.
/// Until W9 the door was here (since cleanup step 3.6, 2026-10-17, as IUWDoor).
/// </summary>
public class UWDoor : MonoBehaviour
{
    private static readonly List<UWDoor> msAll = new List<UWDoor>();

    /// <summary>Every door view that woke, in that order (a destroyed one leaves it in OnDestroy) - for the searches that
    /// measure in the scene (the creatures' door in reach, the smoke run). The rules ask the core's doors
    /// (IUWWorld.Doors).</summary>
    public static IReadOnlyList<UWDoor> All => msAll;

    /// <summary>Where the door stood when it woke - the leaf moves, this does not.</summary>
    public Vector3 Centre { get; private set; }

    private UWDamageable mODamageable;

    /// <summary>The door this view shows; null until the level build binds it.</summary>
    public UWDoorActor Actor { get; private set; }

    private void Awake()
    {
        Centre = transform.position;
        msAll.Add(this);
    }

    private void OnDestroy()
    {
        msAll.Remove(this);
    }

    /// <summary>The level build hands the core's door in.</summary>
    public void Bind(UWDoorActor pOActor)
    {
        Actor = pOActor;
    }

    public UWObject Data => Actor != null ? Actor.Data : null;

    public UWDamageable Damageable
    {
        get
        {
            if (mODamageable == null)
                mODamageable = GetComponent<UWDamageable>();

            return mODamageable;
        }
    }

    public UWLockState LockState => Actor != null ? Actor.LockState : null;

    public bool HasLock => Actor != null && Actor.HasLock;

    public bool IsLocked => Actor != null && Actor.IsLocked;

    public int LockId => Actor != null ? Actor.LockId : 0;

    public bool IsClosed => Actor != null && Actor.IsClosed;

    public bool IsMoving => Actor != null && Actor.IsMoving;

    public bool IsHeadingClosed => Actor != null && Actor.IsHeadingClosed;

    public bool IsSpiked => Actor != null && Actor.IsSpiked;

    public void Toggle(UWTrapRules.Setter peOpener)
    {
        if (Actor != null)
            Actor.Toggle(peOpener);
    }

    public void Open(UWTrapRules.Setter peOpener)
    {
        if (Actor != null)
            Actor.Open(peOpener);
    }

    public void Close()
    {
        if (Actor != null)
            Actor.Close();
    }

    public void Unlock()
    {
        if (Actor != null)
            Actor.Unlock();
    }

    public void RemoveLock()
    {
        if (Actor != null)
            Actor.RemoveLock();
    }

    public void ReplaceLock(UWObject pOTemplate)
    {
        if (Actor != null)
            Actor.ReplaceLock(pOTemplate);
    }

    public void BurstOpen()
    {
        if (Actor != null)
            Actor.BurstOpen();
    }

    public bool TryDamageSpike(int piDamage)
    {
        return Actor != null && Actor.TryDamageSpike(piDamage);
    }

    /// <summary>The door's state into the level data (UWDoorActor.WriteStateToData) - UWWorldSync before a save.</summary>
    public void WriteStateToData()
    {
        if (Actor != null)
            Actor.WriteStateToData();
    }

    /// <summary>
    /// The lock a lock-related use (lockpick, key, Open spell) acts on: the door's own lock state for a door, the lock
    /// object linked into a container's contents otherwise. Sets exactly one of the outs, or neither.
    /// </summary>
    public static void ResolveLockTarget(UWEntityInfo pOTarget, UWLevel pOLevel,
        out UWLockState pODoorLock, out UWObject pOContainerLock)
    {
        pODoorLock = null;
        pOContainerLock = null;

        if (pOTarget == null)
            return;

        UWDoor lODoor = pOTarget.GetComponentInParent<UWDoor>();

        if (lODoor != null)
            pODoorLock = lODoor.LockState;
        else if (pOLevel != null)
            pOContainerLock = UWLockRules.FindContainerLock(pOTarget.ObjectData, pOLevel.Masterlist);
    }
}

/// <summary>The engine's side of the doors (IUWDoorHost, phase D step W9): the loader's level, the trap system and the
/// motion host's doorway test - what UWDoor reached for itself until then.</summary>
public sealed class UWDoorHost : IUWDoorHost
{
    public static readonly UWDoorHost Instance = new UWDoorHost();

    public UWLevel Level => UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null;

    public UWGameSession Session => UWGameSession.Current;

    public bool IsSecondGame => UWGameRun.IsSecondGame;

    public void CheckDoorTrap(UWObject pODoor, int piMode, UWTrapRules.Setter peSetter)
    {
        UWTriggerSystem.CheckTrapUw2(pODoor, piMode, pODoor.TileX, pODoor.TileY, UWScene.LevelLoader, peSetter);
    }

    public void FireOpenTrigger(UWObject pODoor, UWTrapRules.Setter peOpener)
    {
        UWTriggerSystem.TryFireOpenTrigger(pODoor, UWScene.LevelLoader, UWScene.Interaction, peOpener);
    }

    public bool ClosedDoorBlocked(UWObject pODoor)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (pODoor == null || lOLoader == null)
            return false;

        UWMotionHost lOWorld = UWMotionHost.Ensure(lOLoader);

        return lOWorld != null && lOWorld.ClosedDoorBlocked(pODoor);
    }
}
