using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Portcullis (326, 0x0146) does not open like a normal door by swinging, but
    /// is pulled vertically up into the ceiling. The view of the grate: it rises as far as the core's motion has it open
    /// (UWDoorLeafView; UWDoorMotion.Portcullis measures in this lift).
    ///
    /// A raised grate has no player collision. With the portcullis this matters especially - even fully raised it still
    /// reaches into the player capsule (lift is 90% of its own height, see UWObjectSpawner.SpawnPortcullis), so with
    /// collision you could not get through at all.
    /// Opening takes the collision away at once, closing brings it back only when the grate is down, as in the
    /// original; a grate does not come down onto the player (the bounce).
    /// </summary>
    public class PortcullisMover : UWDoorLeafView
    {
        /// <summary>Distance the grate travels upwards when opening (90% of the grate's own height, see
        /// UWObjectSpawner.SpawnPortcullis) - set on creation; the core's motion counts in parts of it.</summary>
        public float LiftHeight { get; set; }

        /// <summary>The game's sound of the shut grate (the level build gives it).</summary>
        public int ShutSoundId { get; set; }

        private Vector3 _closedPosition;

        protected override void RememberClosedPose()
        {
            _closedPosition = transform.position;
        }

        /// <summary>The core's motion counts the grate's lift in parts of it (UWDoorMotion.Portcullis); the
        /// picture rises by its own height's part.</summary>
        protected override void ShowOpenChange(float change)
        {
            transform.Translate(0f, change * LiftHeight, 0f, Space.World);
        }

        /// <summary>A grate that is down stands exactly where it started, as a shut door does (DoorMover.ShowShut).</summary>
        protected override void ShowShut()
        {
            transform.position = _closedPosition;
        }

        protected override int StartSound => UWSoundEffectId.Portcullis;

        /// <summary>The grate has come to rest down: the second game's own sound for a portcullis, the first game's door
        /// sound (UWSoundEffectId.DoorShut).</summary>
        protected override int ShutSound => ShutSoundId;
    }
}
