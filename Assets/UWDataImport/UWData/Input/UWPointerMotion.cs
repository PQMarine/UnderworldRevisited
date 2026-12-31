#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S OWN POINTER, ENGINE-FREE: in the running game the system pointer is locked and hidden and
    /// the pointer is ours - kept from the mouse's counts as the DOS mouse driver kept it, drawn by us
    /// (UWPointer). This is its arithmetic, in screen pixels with y up:
    ///
    ///   - CAPTURED, it moves by the mouse's counts times the speed (UWUserData.PointerSpeed: 1 is one
    ///     count per screen pixel, what Windows gives at its default speed without acceleration; no
    ///     acceleration here either), held inside the window (0 to width - 1, as the pad's pointer was);
    ///     the pad, the slot of the modern bags and the classic walk's clamp put it somewhere (Place,
    ///     Clamp).
    ///   - THE CAPTURE BEGINS where the system pointer stands (Capture).
    ///   - THE CAPTURE ENDS with the system pointer put once where ours was (Release with a warp). Until
    ///     the system reports it there, ours stays; where the platform refuses the warp (Wayland,
    ///     XWayland) the system's position wins after WarpFrames frames (FollowSystem). A capture lost
    ///     with the focus warps nothing: the pointer is the system's at once.
    ///
    /// Nothing here reads the engine; the caller passes the window's size, the counts and the
    /// system's position.
    /// </summary>
    public sealed class UWPointerMotion
    {
        /// <summary>The system pointer counts as arrived where it was warped within this many pixels.</summary>
        public const float ArrivedWithin = 2f;

        /// <summary>Frames the own position waits for the warped system pointer before the system's
        /// position is taken (the warp refused).</summary>
        public const int WarpFrames = 5;

        /// <summary>The position, screen pixels from the left.</summary>
        public float X { get; private set; }

        /// <summary>The position, screen pixels from the bottom.</summary>
        public float Y { get; private set; }

        /// <summary>The system pointer is locked and hidden; this one is the pointer.</summary>
        public bool IsCaptured { get; private set; }

        private int _warpFramesLeft;

        /// <summary>The capture has ended with a warp and the system pointer has not reported it yet.</summary>
        public bool IsWarpPending => _warpFramesLeft > 0;

        /// <summary>The capture begins: the pointer starts where the system's stands.</summary>
        public void Capture(float systemX, float systemY, float width, float height)
        {
            IsCaptured = true;
            _warpFramesLeft = 0;
            Set(systemX, systemY, width, height);
        }

        /// <summary>The capture ends. warp: the caller puts the system pointer at X, Y, and the
        /// position stays until it arrives; false (the focus lost) takes the system's at once.</summary>
        public void Release(bool warp)
        {
            IsCaptured = false;
            _warpFramesLeft = warp ? WarpFrames : 0;
        }

        /// <summary>Once a frame while free: the system pointer's position - taken, unless a warp is on
        /// its way and this is not yet where it went.</summary>
        public void FollowSystem(float systemX, float systemY)
        {
            if (_warpFramesLeft > 0)
            {
                if (Near(systemX, X) && Near(systemY, Y))
                    _warpFramesLeft = 0;
                else if (--_warpFramesLeft > 0)
                    return;
            }

            X = systemX;
            Y = systemY;
        }

        /// <summary>Once a frame while captured: the mouse's counts times the speed, inside the window.</summary>
        public void Move(float countsX, float countsY, float speed, float width, float height)
        {
            Set(X + (countsX * speed), Y + (countsY * speed), width, height);
        }

        /// <summary>Put somewhere - by the pad, onto a slot, into the middle - inside the window.</summary>
        public void Place(float x, float y, float width, float height)
        {
            Set(x, y, width, height);
        }

        /// <summary>Held inside a rectangle, its borders included (the classic walk's view window);
        /// whether it had to move.</summary>
        public bool Clamp(float minX, float minY, float maxX, float maxY)
        {
            float x = ClampValue(X, minX, maxX);
            float y = ClampValue(Y, minY, maxY);
            bool moved = x != X || y != Y;

            X = x;
            Y = y;

            return moved;
        }

        private void Set(float x, float y, float width, float height)
        {
            X = ClampValue(x, 0f, width - 1f);
            Y = ClampValue(y, 0f, height - 1f);
        }

        private static bool Near(float a, float b)
        {
            float difference = a - b;

            return difference <= ArrivedWithin && difference >= -ArrivedWithin;
        }

        /// <summary>Within the bounds; a range turned over (a window narrower than one pixel) gives the
        /// lower bound.</summary>
        private static float ClampValue(float value, float min, float max)
        {
            if (value > max)
                value = max;

            return value < min ? min : value;
        }
    }

    /// <summary>
    /// THE CLICK THAT GIVES THE FOCUS BACK does not click in the game:
    /// after the focus comes back - the capture is taken up again, the pointer where it was -
    /// a mouse button that goes down at once is the click on the window, not one for the game. Its
    /// buttons are taken out of the mouse's events (UWPointer) until an event with every button up
    /// comes; so neither its press nor its release reaches anyone, the actions included.
    ///
    /// "At once": from the focus coming back to WindowSeconds after the first frame that followed it
    /// (Tick) - the first frame after an Alt+Tab into fullscreen can take long, and the click's events
    /// arrive in it. Time is the caller's clock in seconds.
    /// </summary>
    public sealed class UWFocusClick
    {
        /// <summary>How long after the first frame back a pressed button still counts as the focus's click.</summary>
        public const double WindowSeconds = 0.25;

        private bool _armed;

        private double _openUntil = double.MinValue;

        private bool _eating;

        /// <summary>The focus came back.</summary>
        public void FocusGained()
        {
            _armed = true;
            _eating = false;
        }

        /// <summary>The focus went: nothing pending.</summary>
        public void FocusLost()
        {
            _armed = false;
            _eating = false;
            _openUntil = double.MinValue;
        }

        /// <summary>Once a frame: the first frame after the focus came back opens the window, a later one
        /// past its end closes it.</summary>
        public void Tick(double now)
        {
            if (_armed)
            {
                _armed = false;
                _openUntil = now + WindowSeconds;
            }
            else if (!_eating && _openUntil != double.MinValue && now > _openUntil)
            {
                _openUntil = double.MinValue;
            }
        }

        /// <summary>A button of the focus's click is being taken out.</summary>
        public bool IsEating => _eating;

        /// <summary>Whether the mouse's events need to be looked at at all (the focus came back lately).</summary>
        public bool IsWatching => _armed || _eating || _openUntil != double.MinValue;

        /// <summary>A mouse event with a button down or not (anyDown) at now: whether its buttons
        /// are taken out.</summary>
        public bool Swallows(bool anyDown, double now)
        {
            if (_eating)
            {
                if (anyDown)
                    return true;

                // Every button up: the click is over, and so is the window.
                _eating = false;
                _armed = false;
                _openUntil = double.MinValue;

                return false;
            }

            if (anyDown && (_armed || now <= _openUntil))
            {
                _eating = true;
                return true;
            }

            return false;
        }
    }
}
