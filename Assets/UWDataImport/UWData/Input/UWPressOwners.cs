#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>The gamepad presses of a frame the owners of the pad's press tell apart.</summary>
    [System.Flags]
    public enum UWPadPress
    {
        None = 0,

        /// <summary>Any button of the pad (UWGamepad.AnyPressed without the sticks) - what the places
        /// that wait for "any key" read.</summary>
        Button = 1,

        /// <summary>The button of the PadClick act's first binding (A by default), read on the pad
        /// (UWInput.PadPressed) - the prompts' "take" and "yes".</summary>
        Click = 2,

        /// <summary>The button of the PadContext act's first binding (X by default) - the count prompt's
        /// "all".</summary>
        Context = 4,

        /// <summary>The button of the PadClick or PadContext act's second binding (RT or LT by default) -
        /// the count prompt's "one" and "all" as the mouse's buttons there.</summary>
        Triggers = 8
    }

    /// <summary>
    /// WHO OWNS A PRESS: owners decided in one place for the latches
    /// that say "this press is somebody else's". The windows that take the pad's press are UWInputLayers'.
    ///
    ///   - THE PAD'S POINTER'S BUTTONS (UWGamepadPointer.Takes): the PadPointer context
    ///     (UWInputContexts.PadPointerTakes), put by PadPointerContext once a frame.
    ///   - THE PRESS THAT SWITCHED THE MODERN POINTER (UWInput.HoldPress): a press hold
    ///     (UWPressHold) the context change puts, which the readers of that press ask (UWInput.PressedUnheld).
    /// </summary>
    public static class UWPressOwners
    {
        /// <summary>
        /// THE PAD'S POINTER DRIVES (UWGamepadPointer): not while the modern look holds the pointer (lookLocked), the letter grid is up, the
        /// count prompt asks or the classic yes/no is answered with the pad's buttons (yesNoOnPad);
        /// otherwise when R3 switched it on (on), the modern pointer is free (modernFree) or a window
        /// holds the world - a menu, the options, a conversation, or no scheme at all (heldByWindow).
        /// free: nothing else has the pad's buttons.
        /// </summary>
        public static bool PadPointerDrives(bool lookLocked, bool letterGrid, bool askingCount, bool yesNoOnPad,
            bool on, bool modernFree, bool heldByWindow, out bool free)
        {
            free = false;

            if (lookLocked || letterGrid || askingCount || yesNoOnPad)
                return false;

            free = true;

            return on || modernFree || heldByWindow;
        }

        /// <summary>
        /// THE PADPOINTER CONTEXT (UWGamepadPointer.ClicksActive): the pad's mouse buttons work while the
        /// pointer drives, and in the classic scheme whenever nothing else has them (its pointer is free
        /// anyway).
        /// </summary>
        public static UWInputContext PadPointerContext(bool drives, bool free, bool scheme, bool modern)
        {
            return drives || (free && scheme && !modern) ? UWInputContext.PadPointer : UWInputContext.None;
        }
    }

    /// <summary>
    /// THE PRESS A CONTEXT CHANGE TOOK: the right button that freed or locked the modern pointer uses nothing else in that frame. The
    /// change holds its press for the frame it came in; the readers of that press ask Holds. The frame
    /// number is passed in (Time.frameCount on the Unity side, UWInput).
    /// </summary>
    public sealed class UWPressHold
    {
        private int _frame = -1;

        private readonly List<UWAct> _acts = new List<UWAct>();

        /// <summary>The press of act changed the context in frame frame: held for that frame.</summary>
        public void Hold(UWAct act, int frame)
        {
            if (_frame != frame)
            {
                _frame = frame;
                _acts.Clear();
            }

            if (!_acts.Contains(act))
                _acts.Add(act);
        }

        /// <summary>Whether the press of act is held in frame frame.</summary>
        public bool Holds(UWAct act, int frame)
        {
            return _frame == frame && _acts.Contains(act);
        }
    }
}
