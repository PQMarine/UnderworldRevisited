using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The view of a door's or a secret door's leaf: it turns round the hinge as far as the core's motion has it open
/// (UWDoorLeafView; the motion, its pace and its turning round are UWDoorMotion's since phase D step W9, 2026-12-02).
///
/// Original (CONFIRMED per user, 2026-08-28): an OPEN door has no player collision, you simply walk through - but you
/// must still be able to touch it (interaction ray) to close it again. Opening a closed door takes the collision away AT
/// ONCE, with the first frame of the swing; closing brings it back only when the door has shut (per user on the
/// original, 2026-09-19).
/// </summary>
public class DoorMover : UWDoorLeafView
{
    public Vector3 RotationPoint { get; set; }

    public bool DoorDirection { get; set; }

    /// <summary>The angle by which a door swings open (UWDoorMotion.DoorOpenAngle).</summary>
    public const float OpenAngle = UWDoorMotion.DoorOpenAngle;

    private Collider mOCollider;

    private Vector3 mvClosedPosition;

    private Quaternion mqClosedRotation;

    private void Awake()
    {
        // The MeshCollider is added BEFORE this component on creation (see
        // UWObjectSpawner.fSpawnDoor/fSpawnSecretDoor), so it is already available here.
        mOCollider = GetComponent<Collider>();
    }

    protected override IEnumerable<Collider> OwnColliders()
    {
        if (mOCollider != null)
            yield return mOCollider;
    }

    /// <summary>The closed leaf's pose, where every closing ends (ShowShut).</summary>
    protected override void RememberClosedPose()
    {
        mvClosedPosition = transform.localPosition;
        mqClosedRotation = transform.localRotation;
    }

    /// <summary>
    /// Turns the leaf round the hinge by a change of its opening, in degrees. SIGN (per user, 2026-09-03): the door
    /// swings open the way DoorDirection says - the other way round it stands in the wall instead of in the passage; a
    /// door open from the start is shown at that end at once.
    /// </summary>
    protected override void ShowOpenChange(float pfChange)
    {
        transform.RotateAround(RotationPoint, Vector3.up, DoorDirection ? pfChange : -pfChange);
    }

    /// <summary>A shut door stands exactly in its closed pose (2026-11-26): the swing's sum of small rotations about the
    /// hinge keeps a little float error, which must not build up over many openings.</summary>
    protected override void ShowShut()
    {
        transform.localPosition = mvClosedPosition;
        transform.localRotation = mqClosedRotation;
    }

    /// <summary>The creak of the leaf, both games.</summary>
    protected override int StartSound => UWSoundEffectId.Door;

    /// <summary>The door has come to rest shut: UWSoundEffectId.DoorShut, both games.</summary>
    protected override int ShutSound => UWSoundEffectId.DoorShut;
}
