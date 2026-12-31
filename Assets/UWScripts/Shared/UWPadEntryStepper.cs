using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAMEPAD STEPPING THROUGH A MENU'S ENTRIES (the d-pad and the left stick
    /// move through buttons and options, in the context menu and the game menu alike): up and down on
    /// the d-pad, or a push of the walk stick, put the pointer onto the next entry - A then chooses it
    /// with the pad's click, the hover follows as with the mouse. Opened with the pad in use, the
    /// pointer goes onto the first entry. While a stepper runs the stick neither walks nor scrolls
    /// (IsActive, UWGamepadPointer).
    /// </summary>
    public sealed class UWPadEntryStepper
    {
        /// <summary>Put the pointer onto the first entry once the entries are there.</summary>
        public bool SnapPending;

        private bool _stickHeld;

        /// <summary>Asks for the snap when the gamepad was used last (a menu opening).</summary>
        public void Opened(UWInput input)
        {
            SnapPending = input.Pad.IsActive;
            _stickHeld = true;
        }

        /// <summary>
        /// Once a frame while the menu is open, with its entries' screen rectangles (pixels,
        /// bottom-left origin) in their order. wheelArea (screen pixels, empty for none): WITH THE
        /// POINTER ON IT THE WALK STICK SCROLLS instead of stepping, the d-pad still steps (a long speech in the modern
        /// conversation must be scrollable with the pad - the stick over the history scrolls it, over the answers it
        /// steps them).
        /// </summary>
        public void Update(UWInput input, IReadOnlyList<Rect> entries, Rect wheelArea = default)
        {
            input.PadPointer.NoteMenuStepped();

            Gamepad pad = Gamepad.current;

            if (pad == null || !input.Pointer.HasMouse || entries == null || entries.Count == 0)
                return;

            if (SnapPending)
            {
                SnapPending = false;
                Put(input, entries[0].center);
                return;
            }

            // The letter grid over the menu has the d-pad and the sticks: they move its cursor, not the pointer
            // under it. A stick still pushed when the grid closes counts as held, so it does not step at once.
            if (input.Letters.TakesDirections)
            {
                _stickHeld = true;
                return;
            }

            int step = pad.dpad.down.wasPressedThisFrame ? 1 : pad.dpad.up.wasPressedThisFrame ? -1 : 0;
            Vector2 pointer = input.Pointer.Position;
            bool wheel = wheelArea.width > 0f && wheelArea.Contains(pointer);

            // On the wheel's area the stick counts as held, so that leaving it with the stick still
            // pushed does not step at once.
            if (wheel)
            {
                input.PadPointer.NoteStickYields();
                _stickHeld = true;
            }

            // THE WALK STICK READ ON THE PAD ITSELF: the context menu holds the keys (UWInput.
            // SetTextEntryActive), and Move, having keys, is switched off with them - the stick would step
            // nothing there. Swapped sticks swap it.
            float stick = (input.Pad.SwapsSticks ? pad.rightStick : pad.leftStick).ReadValue().y;

            if (Mathf.Abs(stick) < 0.3f)
                _stickHeld = false;
            else if (!_stickHeld && Mathf.Abs(stick) >= 0.6f)
            {
                _stickHeld = true;

                if (step == 0)
                    step = stick < 0f ? 1 : -1;
            }

            if (step == 0)
                return;

            int at = -1;

            for (int entry = 0; entry < entries.Count; entry++)
            {
                if (entries[entry].Contains(pointer))
                    at = entry;
            }

            // Off the entries: down starts at the first, up at the last.
            at = at < 0 ? (step > 0 ? 0 : entries.Count - 1) : (at + step + entries.Count) % entries.Count;

            Put(input, entries[at].center);
        }

        /// <summary>The pointer onto an entry (UWPointer.MoveTo: ours in the game, the system's by a warp in
        /// the menus).</summary>
        private static void Put(UWInput input, Vector2 at)
        {
            input.Pointer.MoveTo(at, UWPointer.SourceEnum.Pad);
        }
    }
}
