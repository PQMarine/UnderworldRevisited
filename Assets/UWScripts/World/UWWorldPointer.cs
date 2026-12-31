using UnderworldRevisited.Shared;
using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The right button in the 3D view, recognised once for everybody.
    ///
    /// UWClassicWorldGesture measures the aim once on the press,
    /// this class turns the button's movement into ONE gesture, and UWClassicWorldGesture resolves the gesture
    /// into an action (look, use, drag a pickable thing) - the same actions the command icons of the
    /// original (Talk, Get, Look, Use) stand for.
    ///
    /// THE ORIGINAL: in the view window the look comes on the press
    /// of the right button; then the threshold decides - within it one may jitter, nothing starts.
    /// A pickable thing follows the pointer from the sixth pixel on; anything else is USED ON THE
    /// RELEASE after the threshold was crossed. Outside the view window, on the inventory, all
    /// actions come on the release, and the drag starts from the sixth pixel there too.
    /// </summary>
    public sealed class UWWorldPointer
    {
        /// <summary>The modern scheme's click-or-drag distance in screen pixels; the classic screen measures in the
        /// original's pixels (UWDragDistance, mouse_dragged).</summary>
        public const float DragThreshold = 6f;

        public enum EventKind
        {
            None,

            /// <summary>The button is still held and has moved past the threshold - reported once.</summary>
            DragStarted,

            /// <summary>Released without ever passing the threshold.</summary>
            ReleasedAsClick,

            /// <summary>Released after the threshold was passed (in this frame or earlier).</summary>
            ReleasedAfterDrag
        }

        /// <summary>What lay under the pointer when the button went down.</summary>
        public struct Aim
        {
            /// <summary>The frontmost thing with entity info - null for wall, floor or nothing.</summary>
            public UWEntityInfo Frontmost;

            /// <summary>The frontmost PICKABLE thing along the same ray, behind a blood pool or bone
            /// pile if need be (UWWorldPicker's pickable rule) - null if there is none.</summary>
            public UWEntityInfo Pickable;

            /// <summary>The wall or floor texture name when nothing with entity info was hit.</summary>
            public string ChunkDescription;

            public Vector2 PressPosition;
        }

        private readonly UWSceneObjects _scene;

        public UWWorldPointer(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private Aim _aim;

        private bool _pressed;

        private bool _dragStarted;

        public bool IsPressed
        {
            get { return _pressed; }
        }

        public Aim Current
        {
            get { return _aim; }
        }

        /// <summary>A world drag took the thing onto the pointer: the release does nothing more.</summary>
        public bool DragConsumed { get; set; }

        public void Begin(Aim aim)
        {
            _aim = aim;
            _pressed = true;
            _dragStarted = false;
            DragConsumed = false;
        }

        /// <summary>The press turned out to be something else (an attack) - forget it.</summary>
        public void Cancel()
        {
            _pressed = false;
            _dragStarted = false;
            DragConsumed = false;
        }

        /// <summary>Once per frame while pressed. released is the button's release in this frame.
        /// Crossing the threshold is reported even in the frame of the release - the original acts
        /// on the crossing, not on the release.</summary>
        public EventKind Poll(Vector2 position, bool released)
        {
            if (!_pressed)
                return EventKind.None;

            if (released)
                _pressed = false;

            if (!_dragStarted && UWDragDistance.Crossed(_aim.PressPosition, position, _scene.IsModernScheme))
            {
                _dragStarted = true;

                return EventKind.DragStarted;
            }

            if (!released)
                return EventKind.None;

            return _dragStarted ? EventKind.ReleasedAfterDrag : EventKind.ReleasedAsClick;
        }
    }
}
