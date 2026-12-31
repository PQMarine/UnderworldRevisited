using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Typed characters when the Input System delivers none. On Linux Keyboard.onTextInput never fires, so the name in the
    /// character creation could not be typed; the key presses themselves arrive. This reads the keys pressed in the frame
    /// and turns them into characters by the key's display name (the layout's own label), but only
    /// while no text event has come in this or the previous frame - where text events work
    /// (Windows), they alone count, else every letter would arrive twice.
    ///
    /// Letters follow Shift, digits and the punctuation keys give their unshifted label, the space
    /// bar a blank. Enough for a name, a mantra, an answer, a save name and a map note - UWTextEntry
    /// feeds the result through its one filter to the typing places' handlers.
    /// </summary>
    public sealed class UWTypedKeys
    {
        private Keyboard _hooked;
        private int _lastTextFrame = -10;
        private readonly StringBuilder _buffer = new StringBuilder();

        /// <summary>The characters typed this frame on the keys, or an empty string while the text
        /// events do their work.</summary>
        public string ReadTyped()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return string.Empty;

            Hook();

            int frame = Time.frameCount;

            // A text event in this frame or the one before: the events work, the keys stay quiet.
            if (frame - _lastTextFrame <= 1)
                return string.Empty;

            // Ctrl and Alt combinations are shortcuts, not text.
            if (keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed)
                return string.Empty;

            _buffer.Length = 0;

            bool shift = keyboard.shiftKey.isPressed;

            foreach (KeyControl key in keyboard.allKeys)
            {
                if (!key.wasPressedThisFrame)
                    continue;

                if (key.keyCode == Key.Space)
                {
                    _buffer.Append(' ');
                    continue;
                }

                string name = key.displayName;

                if (string.IsNullOrEmpty(name) || name.Length != 1)
                    continue;

                char letter = name[0];

                // Printable ASCII, a letter with a plain form (UWBaseLetters, UWTextEntry takes that), and the language's letters where the layout labels a key with one (the
                // German umlauts; UWTextLine.LanguageLetters).
                if ((letter < 0x20 || letter > 0x7E) && !UWDataImport.UWData.UWTextLine.IsLanguageLetter(char.ToLowerInvariant(letter))
                    && !UWDataImport.UWData.UWTextLine.IsLanguageLetter(letter) && UWDataImport.UWData.UWBaseLetters.Of(letter) == null)
                    continue;

                if (char.IsLetter(letter))
                    letter = shift ? char.ToUpperInvariant(letter) : char.ToLowerInvariant(letter);

                _buffer.Append(letter);
            }

            return _buffer.ToString();
        }

        /// <summary>Listens to the current keyboard's text events (again after a device change).
        /// UWTextEntry.Begin calls it, so the events are heard before the first key is read.</summary>
        public void Hook()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null || _hooked == keyboard)
                return;

            if (_hooked != null)
                _hooked.onTextInput -= OnTextInput;

            keyboard.onTextInput += OnTextInput;
            _hooked = keyboard;
        }

        private void OnTextInput(char ch)
        {
            _lastTextFrame = Time.frameCount;
        }
    }
}
