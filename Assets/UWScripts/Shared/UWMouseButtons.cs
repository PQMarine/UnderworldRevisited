using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The two world buttons, wherever they currently sit.
    ///
    /// WHY: whoever cannot press a right button - a one-button mouse, a trackpad, the mouse driven
    /// from the keyboard - puts "Look and use" onto a key in the menu bar (UWKeyBindings). That only
    /// helps if the interface follows as well, and the panels read the mouse directly (inventory
    /// slots, paper doll, options panel, map, conversation). They ask here instead.
    ///
    /// The control is looked up from the binding in force - by default that is the left or right
    /// mouse button, so nothing changes until the player moves it. The lookup is cached and thrown
    /// away when a binding changes (UWKeyBindings.Set and ResetAll).
    /// </summary>
    public sealed class UWMouseButtons
    {
        private readonly UWSceneObjects _scene;

        private readonly UWPointer _pointer;

        public UWMouseButtons(UWSceneObjects scene, UWPointer pointer)
        {
            _scene = scene;
            _pointer = pointer;
        }

        private const string LeftAction = "CursorDrag";

        private const string RightAction = "Interact";

        private ButtonControl _left;

        private ButtonControl _right;

        private string _leftPath;

        private string _rightPath;

        // WHILE THE RIGHT BUTTON IS HELD A LEFT CLICK IS IGNORED - everywhere, over the UI as well,
        // in every mode except the combat mode, as in the original. The right-button
        // gesture keeps the mouse to itself. A press that fell into that window is forgotten for
        // good: neither its hold nor its release counts, otherwise a drop or a cursor walk could
        // start from a click that never happened. Read here, once, by everyone who asks for the
        // left button in the classic scheme - the movement, the inventory, the HUD.
        public bool LeftPressed => !IsLeftIgnored() && Pressed(GetLeft());

        public bool LeftReleased => !IsLeftIgnored() && Released(GetLeft());

        public bool LeftHeld => !IsLeftIgnored() && Held(GetLeft());

        private int _leftIgnoredFrame = -1;

        private bool _leftIgnored;

        /// <summary>Latched per frame: a press under a held right button marks the whole press as
        /// ignored until the left button is up again.</summary>
        private bool IsLeftIgnored()
        {
            if (_leftIgnoredFrame != UnityEngine.Time.frameCount)
            {
                _leftIgnoredFrame = UnityEngine.Time.frameCount;

                ButtonControl left = GetLeft();

                // EXCEPT IN COMBAT MODE, as in the original: there the right button
                // is the weapon, and a left click beside it still counts.
                if (Pressed(left))
                    _leftIgnored = Held(GetRight()) && !InCombatMode();
                else if (!Held(left) && !Released(left))
                    _leftIgnored = false;
            }

            return _leftIgnored;
        }

        private bool InCombatMode()
        {
            return _scene.Controller.IsFightMode;
        }

        public bool RightPressed => Pressed(GetRight());

        public bool RightReleased => Released(GetRight());

        public bool RightHeld => Held(GetRight());

        /// <summary>Either of the two, plus the middle mouse button - for "any click" cases.</summary>
        public bool AnyPressed
        {
            get
            {
                return LeftPressed || RightPressed || (_pointer.HasMouse && _pointer.MiddlePressed);
            }
        }

        /// <summary>After a change in the menu bar the controls are looked up again.</summary>
        public void Forget()
        {
            _left = null;
            _right = null;
            _leftPath = null;
            _rightPath = null;
        }

        private ButtonControl GetLeft()
        {
            string path = GetPath(LeftAction, "<Mouse>/leftButton");

            if (_left == null || path != _leftPath)
            {
                _leftPath = path;
                _left = InputSystem.FindControl(path) as ButtonControl;
            }

            return _left;
        }

        private ButtonControl GetRight()
        {
            string path = GetPath(RightAction, "<Mouse>/rightButton");

            if (_right == null || path != _rightPath)
            {
                _rightPath = path;
                _right = InputSystem.FindControl(path) as ButtonControl;
            }

            return _right;
        }

        /// <summary>The action's key or button in force (UWBindingInfo.PathOr).</summary>
        private string GetPath(string action, string fallback)
        {
            return _scene.Input.Names.PathOr(action, fallback);
        }

        /// <summary>No button reaches the game: a window lies under the pointer or keeps the press that began on it
        /// (UWPointerLayers.ShutsGame), or a question has the mouse.</summary>
        public bool IsBlocked => _scene.PointerLayers.ShutsGame || IsBlockedByPrompt;

        /// <summary>The session's question: a text being typed (its letters and buttons are the prompt's, which reads the
        /// mouse straight), or the buttons that answered a question not yet up (UWSessionPrompt).</summary>
        public bool IsBlockedByPrompt => _scene.Session.Prompt.IsTyping || _scene.Session.Prompt.WaitsForButtons;

        /// <summary>The mouse's left button went down and no window has it: the menus, which take the mouse itself whatever the
        /// buttons are set to.</summary>
        public bool MouseLeftPressedFree => !IsBlocked && _pointer.LeftPressed;

        /// <summary>A press of a button read through its action (the right button's Interact, which also takes a
        /// key): it stops here as the buttons above do, or it would reach what lies under the help.</summary>
        public bool PressedFree(InputAction action)
        {
            return !IsBlocked && action.WasPressedThisFrame();
        }

        /// <summary>The button stands down, whoever has the mouse now: a press under way ends with its button, not with a
        /// window that comes over it.</summary>
        public bool IsDown(bool right)
        {
            ButtonControl control = right ? GetRight() : GetLeft();

            return control != null && _pointer.Held(control);
        }

        // THE PAD'S CLICKS COUNT AS THE MOUSE'S: the pad presses a mouse of
        // its own (UWPointer.PadButton), and the binding's path finds the system mouse's control - so a mouse
        // button is asked on both (UWPointer.Pressed/Held/Released).

        private bool Pressed(ButtonControl control)
        {
            return !IsBlocked && control != null && _pointer.Pressed(control);
        }

        private bool Released(ButtonControl control)
        {
            return !IsBlocked && control != null && _pointer.Released(control);
        }

        private bool Held(ButtonControl control)
        {
            return !IsBlocked && control != null && _pointer.Held(control);
        }
    }
}
