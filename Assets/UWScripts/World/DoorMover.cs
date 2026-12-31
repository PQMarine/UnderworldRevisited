using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The view of a door's or a secret door's leaf: it turns round the hinge as far as the core's motion has it open
    /// (UWDoorLeafView; the motion, its pace and its turning round are UWDoorMotion's).
    ///
    /// Original: an OPEN door has no player collision, you simply walk through - but you
    /// must still be able to touch it (interaction ray) to close it again. Opening a closed door takes the collision away AT
    /// ONCE, with the first frame of the swing; closing brings it back only when the door has shut.
    /// </summary>
    public class DoorMover : UWDoorLeafView
    {
        public Vector3 RotationPoint { get; set; }

        public bool DoorDirection { get; set; }

        /// <summary>The angle by which a door swings open (UWDoorMotion.DoorOpenAngle).</summary>
        public const float OpenAngle = UWDoorMotion.DoorOpenAngle;

        private Vector3 _closedPosition;

        private Quaternion _closedRotation;

        /// <summary>The closed leaf's pose, where every closing ends (ShowShut).</summary>
        protected override void RememberClosedPose()
        {
            _closedPosition = transform.localPosition;
            _closedRotation = transform.localRotation;
        }

        /// <summary>
        /// Turns the leaf round the hinge by a change of its opening, in degrees. SIGN: the door
        /// swings open the way DoorDirection says - the other way round it would stand in the wall instead of in the passage; a
        /// door open from the start is shown at that end at once.
        /// </summary>
        protected override void ShowOpenChange(float change)
        {
            transform.RotateAround(RotationPoint, Vector3.up, DoorDirection ? change : -change);
        }

        /// <summary>A shut door stands exactly in its closed pose: the swing's sum of small rotations about the
        /// hinge keeps a little float error, which must not build up over many openings.</summary>
        protected override void ShowShut()
        {
            transform.localPosition = _closedPosition;
            transform.localRotation = _closedRotation;
        }

        /// <summary>The creak of the leaf, both games.</summary>
        protected override int StartSound => UWSoundEffectId.Door;

        /// <summary>The door has come to rest shut: UWSoundEffectId.DoorShut, both games.</summary>
        protected override int ShutSound => UWSoundEffectId.DoorShut;
    }
}
