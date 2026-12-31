using UnityEngine;
using UnityEngine.InputSystem;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE [MORE] WAIT'S INPUT, ONE ROUTINE FOR BOTH GAMES. The log (UWMessageLog.UpdatePaging)
    /// and the second game's conversation's answer scroll (UWConversationScreen
    /// .UpdateLookPaging) take their press from here:
    ///   - any key, mouse button or pad button pages on, as scroll_wait;
    ///   - ONE PAGE PER FRAME, whoever asks how often;
    ///   - after a mouse press the buttons must come up before the next one pages (the original's mouse_release), so a
    ///     click's press and its release are one page;
    ///   - ConsumedThisFrame tells the others (the inventory's drag) that this frame's
    ///     press was the paging's.
    /// </summary>
    public sealed class UWPageInput
    {
        private int _consumedFrame = -1;

        private bool _waitRelease;

        private readonly UWPointer _pointer;

        private readonly UWMouseButtons _mouse;

        private readonly UWGamepad _pad;

        private readonly UWInputScript _script;

        public UWPageInput(UWPointer pointer, UWMouseButtons mouse, UWGamepad pad, UWInputScript script)
        {
            _pointer = pointer;
            _mouse = mouse;
            _pad = pad;
            _script = script;
        }

        /// <summary>The press of this frame was the paging's.</summary>
        public bool ConsumedThisFrame => _consumedFrame == Time.frameCount;

        /// <summary>
        /// Whether the text pages on now: true at most once a frame. keyboard: the keyboard counts (not while a text field
        /// or the help window has it, for the conversation).
        /// </summary>
        public bool TryConfirm(bool keyboard = true)
        {
            if (ConsumedThisFrame)
                return false;

            bool held = _mouse.LeftHeld || _mouse.RightHeld;

            // The press that paged is let go first.
            if (_waitRelease)
            {
                if (held)
                    return false;

                _waitRelease = false;
            }

            if (_script.TakePagePress())
            {
                _consumedFrame = Time.frameCount;

                return true;
            }

            Keyboard currentKeyboard = Keyboard.current;
            bool mouse = _pointer.HasMouse && (_mouse.LeftPressed || _mouse.RightPressed);
            bool confirm = mouse || (keyboard && currentKeyboard != null && currentKeyboard.anyKey.wasPressedThisFrame) || _pad.AnyPressed(false);

            if (!confirm)
                return false;

            _consumedFrame = Time.frameCount;
            _waitRelease = mouse;

            return true;
        }
    }
}
