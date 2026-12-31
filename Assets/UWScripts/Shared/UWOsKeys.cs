using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE OPERATING SYSTEM'S KEYS, pressed by the gamepad's letter grid (UWLetterGrid). Real key presses: the text inputs
    /// take typing in several ways - the Input System's text events (UWTypedKeys, UWTextEntry), the keys read
    /// directly (Backspace, Enter, Escape) - and a real key reaches them all. The pad's pointer presses a mouse of its own
    /// (UWPointer.PadButton), so this is the one place where the pad makes a real system event.
    ///
    /// Windows: SendInput, a character as a Unicode packet, Backspace, Enter and Escape as keys with
    /// their scan code. Linux: XTest with the keysym's keycode, Shift for capitals - UNTESTED, and
    /// nothing under a native Wayland window.
    /// </summary>
    public sealed class UWOsKeys
    {
        public enum KeyEnum
        {
            Backspace,
            Enter,
            Escape
        }

        private bool _failed;

        /// <summary>Types one printable character.</summary>
        public void Type(char ch)
        {
            if (_failed)
                return;

            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                Send(new[]
                {
                    Key(0, ch, Unicode),
                    Key(0, ch, Unicode | KeyUp)
                });
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
                // Latin-1 is its own keysym, beyond it X's Unicode keysyms (0x01000000 + the code,
                // another alphabet); a letter the keyboard layout lacks types nothing.
                XType(ch <= 0xFF ? ch : 0x01000000UL | ch, char.IsUpper(ch));
#endif
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        /// <summary>Presses and lets go of one of the editing keys.</summary>
        public void Press(KeyEnum key)
        {
            if (_failed)
                return;

            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                ushort vk = key == KeyEnum.Backspace ? (ushort)0x08 : key == KeyEnum.Enter ? (ushort)0x0D : (ushort)0x1B;
                ushort scan = (ushort)MapVirtualKey(vk, 0);

                Send(new[]
                {
                    Key(vk, scan, 0),
                    Key(vk, scan, KeyUp)
                });
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
                XType(key == KeyEnum.Backspace ? 0xFF08UL : key == KeyEnum.Enter ? 0xFF0DUL : 0xFF1BUL, false);
#endif
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        /// <summary>
        /// Lets go of what was held over into this frame - on Linux the Shift of a capital: pressed and
        /// let go in one batch, the game would read the key after Shift was up again and type a small letter.
        /// Called once a frame (UWLetterGrid).
        /// </summary>
        public void ReleaseHeld()
        {
            // The same order of the platforms as everywhere here: the Windows editor building for
            // Linux has both.
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
            if (_heldShift == 0 || _failed)
                return;

            try
            {
                XTestFakeKeyEvent(_display, _heldShift, 0, 0);
                XFlush(_display);
            }
            catch (Exception error)
            {
                Fail(error);
            }

            _heldShift = 0;
#endif
        }

        private void Fail(Exception error)
        {
            _failed = true;
            Debug.LogWarning("UWOsKeys: no system keys for the gamepad's letter grid (" + error.GetType().Name + ": " + error.Message + ").");
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint InputKeyboard = 1;

        private const uint KeyUp = 0x0002;

        private const uint Unicode = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyInput
        {
            public ushort Vk;
            public ushort Scan;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        /// <summary>INPUT on 64 bits (the only player built): the union at 8, as large as its largest
        /// member MOUSEINPUT (32), 40 in all.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct SystemInput
        {
            [FieldOffset(0)]
            public uint Type;

            [FieldOffset(8)]
            public KeyInput Key;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, SystemInput[] inputs, int size);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);

        private static SystemInput Key(ushort vk, ushort scan, uint flags)
        {
            return new SystemInput { Type = InputKeyboard, Key = new KeyInput { Vk = vk, Scan = scan, Flags = flags } };
        }

        private static void Send(SystemInput[] inputs)
        {
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<SystemInput>());
        }
#elif UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
        private IntPtr _display = IntPtr.Zero;

        private const ulong ShiftLeft = 0xFFE1;

        /// <summary>The Shift held over to the next frame (ReleaseHeld), 0 for none.</summary>
        private uint _heldShift;

        [DllImport("libX11.so.6")]
        private static extern IntPtr XOpenDisplay(IntPtr pName);

        [DllImport("libX11.so.6")]
        private static extern int XFlush(IntPtr pDisplay);

        [DllImport("libX11.so.6")]
        private static extern byte XKeysymToKeycode(IntPtr pDisplay, ulong keysym);

        [DllImport("libXtst.so.6")]
        private static extern int XTestFakeKeyEvent(IntPtr pDisplay, uint keycode, int isPress, ulong delay);

        /// <summary>A keysym pressed and let go - the printable ASCII ones are their own code.</summary>
        private void XType(ulong keysym, bool shift)
        {
            if (_display == IntPtr.Zero)
            {
                _display = XOpenDisplay(IntPtr.Zero);

                if (_display == IntPtr.Zero)
                    throw new InvalidOperationException("no X display");
            }

            uint key = XKeysymToKeycode(_display, keysym);

            if (key == 0)
                return;

            uint shiftKey = shift ? XKeysymToKeycode(_display, ShiftLeft) : 0u;

            // A Shift still held from the last capital goes first, unless this one needs it too.
            if (_heldShift != 0 && shiftKey == 0)
            {
                XTestFakeKeyEvent(_display, _heldShift, 0, 0);
                _heldShift = 0;
            }

            if (shiftKey != 0 && _heldShift == 0)
                XTestFakeKeyEvent(_display, shiftKey, 1, 0);

            XTestFakeKeyEvent(_display, key, 1, 0);
            XTestFakeKeyEvent(_display, key, 0, 0);

            // SHIFT IS LET GO ONE FRAME LATER (ReleaseHeld): the game reads the key with Shift down.
            if (shiftKey != 0)
                _heldShift = shiftKey;

            XFlush(_display);
        }
#endif
    }
}
