using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// IMGUI'S HOT CONTROL IS RELEASED WHEN NO MOUSE BUTTON IS HELD. Every IMGUI button takes the
    /// mouse with GUIUtility.hotControl on its MouseDown and gives it back on the MouseUp; a press
    /// that loses its MouseUp - the window resized by Screen.SetResolution in the middle of the
    /// click, as X11 does (seen on a Linux VM after changing the resolution in the Display dialog:
    /// the menu bar outside the game and the modern in-game menu showed the hover but ignored every
    /// click) - leaves hotControl set, and from then on no other IMGUI control takes a
    /// click. hotControl set while no button is down is never a legitimate state (text fields use
    /// keyboardControl, sliders hold hotControl only while dragged), so it is cleared here and the
    /// event is logged, to confirm the cause in the Player.log.
    /// Made once by the program's start (UWProgramStart) and kept across scene loads.
    /// </summary>
    public class UWImguiHotControlGuard : UWSceneBehaviour
    {
        /// <summary>Frames a stuck hot control is tolerated before it is cleared - a click's
        /// MouseDown and MouseUp may lie a frame apart from the Input System's button state.</summary>
        private const int ToleratedFrames = 2;

        private int _stuckFrames;

        private int _lastScreenWidth;

        private int _lastScreenHeight;

        private void Update()
        {
            // The screen size as Unity reports it, logged on every change: whether it follows the
            // window after SetResolution is the second suspect of the Linux report.
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                if (_lastScreenWidth == 0)
                    Debug.Log(string.Format("UWImguiHotControlGuard: start, screen {0}x{1}, rendering {2}x{3}, system {4}x{5}, current resolution {6}, mode {7}",
                        Screen.width, Screen.height, Display.main.renderingWidth, Display.main.renderingHeight,
                        Display.main.systemWidth, Display.main.systemHeight, Screen.currentResolution, Screen.fullScreenMode));
                else
                    Debug.Log(string.Format("UWImguiHotControlGuard: screen {0}x{1} -> {2}x{3}, mode {4}",
                        _lastScreenWidth, _lastScreenHeight, Screen.width, Screen.height, Screen.fullScreenMode));

                _lastScreenWidth = Screen.width;
                _lastScreenHeight = Screen.height;
            }

            if (GUIUtility.hotControl == 0 || AnyMouseButtonHeld())
            {
                _stuckFrames = 0;
                return;
            }

            if (++_stuckFrames <= ToleratedFrames)
                return;

            Debug.Log(string.Format("UWImguiHotControlGuard: hot control {0} held without a mouse button, released",
                GUIUtility.hotControl));

            GUIUtility.hotControl = 0;
            _stuckFrames = 0;
        }

        private bool AnyMouseButtonHeld()
        {
            return Input.Pointer.HasMouse && (Input.Pointer.LeftHeld || Input.Pointer.RightHeld
                || Input.Pointer.MiddleHeld);
        }
    }
}
