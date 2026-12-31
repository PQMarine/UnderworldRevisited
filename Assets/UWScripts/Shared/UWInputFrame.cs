using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE INPUT'S FRAME, once a frame before every other script (UWPointerDriver): the keys are locked while something types,
    /// then the frame's back press and pad press go to the topmost window that takes them (UWInputLayers). Fixed before anybody
    /// acts on the press, so a window that closes with it hands it to nobody.
    /// </summary>
    public sealed class UWInputFrame
    {
        private UWInput Input => _scene.Input;

        private readonly UWSceneObjects _scene;

        public UWInputFrame(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>
        /// Whose the click and the wheel are this frame: the topmost window under the pointer (UWPointerLayers). First of all, the
        /// pad's pointer asks it. None while the pointer is locked for the look: it lies nowhere then.
        /// </summary>
        public void BeginPointer()
        {
            bool isThere = _scene.Modern.WindowTakesPointer(out UnityEngine.Vector2 at);

            _scene.PointerLayers.Begin(isThere, at.x, at.y, Input.Pointer.HasMouse && Input.Pointer.AnyPressed, Input.Pointer.HasMouse && Input.Pointer.AnyHeld);
        }

        public void Begin()
        {
            UWInputLayers layers = _scene.InputLayers;

            // The lock first: the Menu act is silent under it, and Escape is then a text's or a window's alone.
            Input.SetTextEntryActive(layers.LocksKeys);
            layers.Begin(BackKeys(), PadPresses());
        }

        private UWBackKey BackKeys()
        {
            UWBackKey keys = UWBackKey.None;
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                keys |= UWBackKey.Escape;

            // Performed, not pressed: the pad's menu button opens it when tapped, held it hides the interface
            // (UWControls); Escape has no interaction and performs on its press.
            if (Input.Performed(UWAct.Menu))
                keys |= UWBackKey.Menu;

            if (Input.Pressed(UWAct.PadBack))
                keys |= UWBackKey.PadBack;

            if (pad != null && pad.buttonEast.wasPressedThisFrame)
                keys |= UWBackKey.PadEast;

            // Looked up only in a frame with a pad press.
            if (pad != null && Input.Pad.AnyPressed(false) && Input.PadPressed(UWAct.PadBack, 0, "<Gamepad>/buttonEast"))
                keys |= UWBackKey.PadButton;

            return keys;
        }

        /// <summary>The prompts' A and X as they are bound (PadClick, PadContext, their first binding), and RT and LT (their second
        /// binding, the count prompt's mouse buttons).</summary>
        private UWPadPress PadPresses()
        {
            if (!Input.Pad.AnyPressed(false))
                return UWPadPress.None;

            UWPadPress presses = UWPadPress.Button;

            if (Input.PadPressed(UWAct.PadClick, 0, "<Gamepad>/buttonSouth"))
                presses |= UWPadPress.Click;

            if (Input.PadPressed(UWAct.PadContext, 0, "<Gamepad>/buttonWest"))
                presses |= UWPadPress.Context;

            if (Input.PadPressed(UWAct.PadClick, 1, "<Gamepad>/rightTrigger") || Input.PadPressed(UWAct.PadContext, 1, "<Gamepad>/leftTrigger"))
                presses |= UWPadPress.Triggers;

            return presses;
        }
    }
}
