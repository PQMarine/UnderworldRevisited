using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A billboard whose image cycles - fountains, fire, the silver tree and the
    /// other moving objects (id 0x01C0 to 0x01CF).
    ///
    /// The individual frames are in ANIMO.GR; which of them belong to which object is given in the
    /// animation table of OBJECTS.DAT (UWObjectClassProperties.AnimationObject: start frame and
    /// count). They are built when the object is placed (UWObjectSpawner.SpawnBillboard); here they
    /// are only advanced.
    ///
    /// The frame rate is NOT in the data - none of the tables for these objects contains
    /// a time value. FramesPerSecond is therefore a chosen value, deliberately public
    /// for fine-tuning, like the project's other calibration values.
    /// </summary>
    public class UWAnimatedBillboard : MonoBehaviour
    {
        /// <summary>Invented, not from the data - see class comment. The value is set
        /// on placement from UWSettings.AnimatedObjectFramesPerSecond.</summary>
        public float FramesPerSecond = 4f;

        private MeshFilter _filter;
        private Mesh[] _frames;
        private float _phase;
        private int _frame;

        /// <summary>Sets the frame sequence. The first frame is then applied to the mesh immediately.</summary>
        public void Initialise(MeshFilter filter, Mesh[] frames, float startOffset)
        {
            _filter = filter;
            _frames = frames;
            _phase = startOffset;
            _frame = 0;

            if (_filter != null && _frames != null && _frames.Length > 0)
                _filter.sharedMesh = _frames[0];
        }

        /// <summary>
        /// The sequence starts on this frame and runs on from it (add_animobj's start picture,
        /// the flames of a fireball's explosion) - the beat stays the shared one, only
        /// this object's place in it moves.
        /// </summary>
        public void StartAt(int frame)
        {
            if (_frames == null || _frames.Length == 0 || FramesPerSecond <= 0f)
                return;

            int wrapped = ((frame % _frames.Length) + _frames.Length) % _frames.Length;

            _phase = (wrapped / FramesPerSecond) - Time.time + (0.5f / FramesPerSecond);
            _frame = wrapped;

            if (_filter != null)
                _filter.sharedMesh = _frames[wrapped];
        }

        /// <summary>Stops the sequence on a picture of it (an object off the animation list, see
        /// UWAnimationOverlay.Fate).</summary>
        public void Freeze(int frame)
        {
            if (_frames != null && _frames.Length > 0 && _filter != null)
            {
                _frame = Mathf.Clamp(frame, 0, _frames.Length - 1);
                _filter.sharedMesh = _frames[_frame];
            }

            enabled = false;
        }

        private void Update()
        {
            if (_filter == null || _frames == null || _frames.Length < 2 || FramesPerSecond <= 0f)
                return;

            // Absolute game time instead of accumulated frame times: this way all animated
            // objects and the palette rotation of walls and floors run at the same beat, no matter when
            // an object was created (in the original, fountains and water share the same beat).
            int wanted = Mathf.FloorToInt((Time.time + _phase) * FramesPerSecond) % _frames.Length;

            if (wanted == _frame)
                return;

            _frame = wanted;
            _filter.sharedMesh = _frames[wanted];
        }
    }
}
