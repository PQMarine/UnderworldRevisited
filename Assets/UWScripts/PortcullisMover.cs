using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// Portcullis (326, 0x0146) does not open like a normal door by swinging, according to game knowledge (not docs), but
/// is pulled vertically up into the ceiling. The view of the grate: it rises as far as the core's motion has it open
/// (UWDoorLeafView; UWDoorMotion.Portcullis measures in this lift since phase D step W9, 2026-12-02).
///
/// A raised grate has no player collision. With the portcullis this matters especially - even fully raised it still
/// reaches into the player capsule (lift is 90% of its own height, see UWObjectSpawner.fSpawnPortcullis), so with
/// collision you could not get through at all (reported per user, 2026-08-28: "But I can't get through portcullises").
/// Opening takes the collision away at once, closing brings it back only when the grate is down (per user on the
/// original, 2026-09-19); a grate does not come down onto the player (CONFIRMED by the user in game for the bounce
/// itself, 2026-09-19).
/// </summary>
public class PortcullisMover : UWDoorLeafView
{
    /// <summary>Distance the grate travels upwards when opening (90% of the grate's own height, see
    /// UWObjectSpawner.fSpawnPortcullis) - set on creation, the measure of its motion.</summary>
    public float LiftHeight { get; set; }

    /// <summary>All colliders of the grate - the collision mesh for rays and the blocking box for the player (see
    /// UWObjectSpawner.fSpawnPortcullis).</summary>
    private Collider[] mOColliders;

    private Vector3 mvClosedPosition;

    private void Awake()
    {
        // The children too: the blocking box hangs below the grate.
        mOColliders = GetComponentsInChildren<Collider>(true);
    }

    protected override IEnumerable<Collider> OwnColliders()
    {
        return mOColliders ?? new Collider[0];
    }

    protected override void RememberClosedPose()
    {
        mvClosedPosition = transform.position;
    }

    protected override void ShowOpenChange(float pfChange)
    {
        transform.Translate(0f, pfChange, 0f, Space.World);
    }

    /// <summary>A grate that is down stands exactly where it started, as a shut door does (DoorMover.ShowShut).</summary>
    protected override void ShowShut()
    {
        transform.position = mvClosedPosition;
    }

    protected override int StartSound => UWSoundEffectId.Portcullis;

    /// <summary>The grate has come to rest down: the second game's own sound for a portcullis, the first game's door
    /// sound (UWSoundEffectId.DoorShut).</summary>
    protected override int ShutSound => UWGameRun.IsSecondGame ? UWSoundEffectId.PortcullisShutUw2 : UWSoundEffectId.DoorShut;
}
