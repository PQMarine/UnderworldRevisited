#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LEAF'S MOTION OF A DOOR OR A PORTCULLIS: the original's moving door - its frames, its direction, the frames
    /// left, when it is shut - stepped on the door clock of the session world (UWDoorActors), and the gliding picture of
    /// it for the views (Shown).
    ///
    /// THE CLOCK: the original steps every moving door once per 0x40 units of GAME_TIME, the 256 Hz timer -
    /// update_animobj from check_physics (UnderworldExhumed uw1 motion/PLAYMOVE.C:324-357), four steps a second on one
    /// grid for all doors. moveDoor (obj/USEITEMS.C:1102-1111) swaps the door for the moving door 0x1CF with 5 frames
    /// for a door, 4 for a portcullis; each step moves its state one frame (do_animobj, obj/EFFECT.C:209-246; a
    /// portcullis rises 6 a frame, 24 in all); the step after the last frame ends it (toast_animobj, EFFECT.C:91-148;
    /// update_animobj, EFFECT.C:250-277): a door takes 6 ticks (1.5 s), a portcullis 5 (1.25 s), the first of them 0 to
    /// 0.25 s after the use, wherever the grid stands. The picture glides one frame per step behind the state, so it
    /// arrives as the door comes to rest.
    ///
    /// A CLOSING LEAF TURNS ROUND when the doorway is blocked: check_door (EFFECT.C:441-474) on every closing step, the
    /// first included, turns it round where it stands with as many frames to go as it has closed; the end of a closing
    /// (toast_animobj) asks once more and turns it round with all its frames (changeDoor, USEITEMS.C:1114-1129). A use
    /// while it moves turns it round with the frames it has done (changeDoor). The collision goes at once when it opens
    /// (OpenDoor raises the door, the moving door has no height) and comes back only at rest shut (IsClosed).
    /// </summary>
    public sealed class UWDoorMotion
    {
        /// <summary>How far a door's leaf swings, in degrees (the picture's measure).</summary>
        public const float DoorOpenAngle = 110f;

        /// <summary>moveDoor: a door's moving door runs 5 frames.</summary>
        public const int DoorFrames = 5;

        /// <summary>moveDoor: a portcullis' (inclass 6) runs 4.</summary>
        public const int PortcullisFrames = 4;

        /// <summary>update_animobj steps once per this many units of GAME_TIME (check_physics: GAME_TIME >> 6).</summary>
        public const int StepPitTicks = 0x40;

        private readonly float _full;

        private readonly int _frames;

        /// <summary>The moving door's frame, 0 shut to _frames open (its flags' low three bits).</summary>
        private int _state;

        /// <summary>The animation's frames left (animlist len); -1 at rest.</summary>
        private int _left = -1;

        private bool _closing;

        private bool _closed;

        private float _shown;

        public UWDoorMotion(float full, int frames)
        {
            _full = full;
            _frames = Math.Max(1, frames);
        }

        /// <summary>A door's leaf, in degrees.</summary>
        public static UWDoorMotion Door() => new UWDoorMotion(DoorOpenAngle, DoorFrames);

        /// <summary>A portcullis, in parts of its lift: 0 down to 1 up - its picture scales that by the height its grate
        /// rises (PortcullisMover.LiftHeight).</summary>
        public static UWDoorMotion Portcullis() => new UWDoorMotion(1f, PortcullisFrames);

        /// <summary>Fully open, in the motion's measure (degrees or lift).</summary>
        public float Full => _full;

        /// <summary>The frames from shut to open.</summary>
        public int Frames => _frames;

        /// <summary>The moving door's frame, 0 shut to Frames open.</summary>
        public int State => _state;

        /// <summary>How far it is open by its frame, 0 shut to Full - what the original draws.</summary>
        public float Open => _state * _full / _frames;

        /// <summary>How far the picture shows it open: gliding towards Open, one frame per step (Glide).</summary>
        public float Shown => _shown;

        /// <summary>The animation's frames left; -1 at rest.</summary>
        public int FramesLeft => _left;

        /// <summary>Begun (Begin): its state is known; before, the level data's is the only one.</summary>
        public bool HasBegun { get; private set; }

        /// <summary>At rest and shut. False while the leaf moves, either way.</summary>
        public bool IsClosed
        {
            get => _closed;
            private set
            {
                _closed = value;
                ClosedChanged?.Invoke();
            }
        }

        /// <summary>A moving door (0x1CF in the original) until its animation ends.</summary>
        public bool IsMoving => _left >= 0;

        /// <summary>Shut, or on its way to shut - what OpenDoor and CloseDoor of the original decide on.</summary>
        public bool IsHeadingClosed => IsMoving ? _closing : IsClosed;

        /// <summary>On every setting of IsClosed (the begin included): the door writes its state into the data at once.</summary>
        public event Action? ClosedChanged;

        /// <summary>The leaf is set in motion (Use) - the view's door or portcullis sound.</summary>
        public event Action? Started;

        /// <summary>The leaf has come to rest shut, after IsClosed - the view's pose and shut sound.</summary>
        public event Action? Shut;

        /// <summary>Where it stands at the start: fully open or shut, not moving.</summary>
        public void Begin(bool open)
        {
            _state = open ? _frames : 0;
            _shown = Open;
            _left = -1;
            _closing = false;
            IsClosed = !open;
            HasBegun = true;
        }

        /// <summary>
        /// Sets the leaf in motion: a moving one turns round with the frames it has done (changeDoor), a shut one opens
        /// (the collision goes at once), an open one closes (moveDoor). The first frame comes with the door clock's next step.
        /// </summary>
        public void Use()
        {
            Started?.Invoke();

            if (IsMoving)
            {
                _closing = !_closing;
                _left = _frames - _left;

                return;
            }

            _closing = !IsClosed;
            _left = _frames;

            if (IsClosed)
                IsClosed = false;
        }

        /// <summary>
        /// One step of the door clock (update_animobj(1) for this door): a frame on, or, with none left, the end
        /// (toast_animobj). A closing one asks blocked after every frame and at its end, and turns round when it says so.
        /// </summary>
        public void Step(Func<bool> blocked)
        {
            if (!IsMoving)
                return;

            int left = _left - 1;

            if (left < 0)
            {
                Toast(blocked);

                return;
            }

            int lenBefore = _left;

            _left = left;
            _state = Math.Clamp(_state + (_closing ? -1 : 1), 0, _frames);

            // check_door: the frame stays, the leaf turns round, with as many frames to go as it has closed.
            if (_closing && blocked())
            {
                _closing = false;
                _left = _frames - lenBefore + 1;
            }
        }

        /// <summary>toast_animobj: a closing door shuts unless something stands in the doorway, when it turns round with all
        /// its frames (changeDoor); an opening one rests open.</summary>
        private void Toast(Func<bool> blocked)
        {
            if (_closing && blocked())
            {
                _closing = false;
                _left = _frames;

                return;
            }

            _left = -1;

            if (!_closing)
            {
                _state = _frames;

                return;
            }

            _closing = false;
            _state = 0;
            _shown = 0f;
            IsClosed = true;
            Shut?.Invoke();
        }

        /// <summary>The picture glides towards the frame by pitTicks of the door clock: one frame's measure per step.</summary>
        public void Glide(double pitTicks)
        {
            float target = Open;
            float move = (float)(_full / _frames * pitTicks / StepPitTicks);

            if (Math.Abs(target - _shown) <= move)
                _shown = target;
            else
                _shown += target > _shown ? move : -move;
        }

        /// <summary>The picture where the frame is - after steps that ran at once (the night, a conversation's end).</summary>
        public void ShowAtFrame()
        {
            _shown = Open;
        }
    }
}
