using System;
using UnityEngine.InputSystem;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ONE TEXT INPUT for the five places that take typed text: the map note (UWHudMap), the save game's name
    /// (UWHudOptions), the conversation's typed answer (UWConversationScreen), the shrine's mantra (UWPromptController) and
    /// the character's name (UWCharacterCreationScreen).
    ///
    /// Here: the text events while the entry is open, plus the keys themselves where no text event comes (UWTypedKeys,
    /// ReadKeys once a frame, as onTextInput stays silent on Linux), both through ONE filter (printable ASCII, 0x20 to
    /// 0x7E, and the language's letters - IsTypeableInLanguage) to the owner's handler. Backspace and Enter are read in
    /// one place as well, Escape by the input layers (UWInputLayers.Takes with the place's layer); the order in which a place
    /// looks at them and what it does with them stays its own (a save name confirms by mouse too, the map closes on Escape,
    /// the conversation answers empty), as do its length and width limits - most of them are widths in the original's
    /// font, measured by the place.
    ///
    /// THE COUNTS: the classic "Move how many?" prompt (UWCountPrompt) and the modern split box (UWModernBagSplit) read
    /// their digits here too, from Digits: by the KEY'S PLACE, the digit row and the keypad - not from the text events,
    /// which would want Shift for a digit on a French keyboard, give a numpad digit only with Num Lock on, and turn Shift
    /// and a digit into a sign. So no text events are hooked for them; Backspace and Enter they read here as the others
    /// do, Escape through the chain.
    ///
    /// Other places that type through this entry: the save name in both schemes (the modern one and the folder path and
    /// the debug panel's search and jump fields through the kit's text field, UWKitRows.TextField), the help's notes
    /// (UWKitRows.TextArea, its own wider filter). The pad's letter grid (UWLetterGrid) types real keys (UWOsKeys), so it
    /// reaches whichever is open.
    /// </summary>
    public sealed class UWTextEntry
    {
        private readonly UWTypedKeys _typed;

        private readonly Action<char> _onCharacter;

        /// <summary>The filter of this entry: the one filter with the language's letters
        /// (IsTypeableInLanguage), the character name's (IsTypeableAndStorable - the
        /// name goes into PLAYER.DAT), or the help notes' own wider one (UWTextArea.IsTypeable,
        /// since IMGUI's TextArea took umlauts and accents).</summary>
        private readonly Func<char, bool> _filter;

        private Keyboard _hooked;

        /// <summary>The digits by the key's place, no text events (Digits).</summary>
        private readonly bool _byKeyPlace;

        private bool _keyPlaceOpen;

        /// <summary>onCharacter receives every typed character that passes the filter.</summary>
        public UWTextEntry(UWInput input, Action<char> onCharacter)
            : this(input, onCharacter, IsTypeableInLanguage)
        {
        }

        /// <summary>onCharacter receives every typed character that passes filter.</summary>
        public UWTextEntry(UWInput input, Action<char> onCharacter, Func<char, bool> filter)
            : this(input.TypedKeys, onCharacter, filter, false)
        {
        }

        private UWTextEntry(UWTypedKeys typed, Action<char> onCharacter, Func<char, bool> filter, bool byKeyPlace)
        {
            _typed = typed;
            _onCharacter = onCharacter;
            _filter = filter ?? IsTypeableInLanguage;
            _byKeyPlace = byKeyPlace;
        }

        /// <summary>An entry of digits, '0' to '9' to onDigit, read by the key's place - the digit row
        /// and the keypad, whatever the layout and Num Lock say (the counts, see the class comment).</summary>
        public static UWTextEntry Digits(Action<char> onDigit)
        {
            return new UWTextEntry(null, onDigit, IsDigit, true);
        }

        /// <summary>The counts' filter.</summary>
        public static bool IsDigit(char ch)
        {
            return ch >= '0' && ch <= '9';
        }

        /// <summary>Whether the text events are hooked (between Begin and End); for Digits, between
        /// Begin and End.</summary>
        public bool IsOpen => _byKeyPlace ? _keyPlaceOpen : _hooked != null;

        /// <summary>Starts listening to the text events; a second call changes nothing. The key
        /// fallback hooks its own listener here too, so that a text event in the very next frame
        /// already tells it that the events work.</summary>
        public void Begin()
        {
            if (_byKeyPlace)
            {
                _keyPlaceOpen = true;
                return;
            }

            _typed.Hook();

            if (_hooked != null)
                return;

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            keyboard.onTextInput += OnTextInput;
            _hooked = keyboard;

            // THE SYSTEM'S INPUT METHOD: a language that wants it
            // (grammar.rule.ime yes, UWTextLine.ImeOn) gets it while the entry is open - the Input System's
            // Keyboard.SetIMEEnabled, its form of Input.imeCompositionMode. What the input method commits
            // arrives through onTextInput like any typed character; the filter takes it (IsImeCharacter).
            // The composition itself is shown by the system's own window.
            if (UWDataImport.UWData.UWTextLine.ImeOn)
            {
                keyboard.SetIMEEnabled(true);
                _imeOn = true;
            }
        }

        /// <summary>Whether Begin turned the input method on (End turns it off again).</summary>
        private bool _imeOn;

        /// <summary>Stops listening.</summary>
        public void End()
        {
            _keyPlaceOpen = false;

            if (_hooked == null)
                return;

            _hooked.onTextInput -= OnTextInput;

            if (_imeOn)
            {
                _hooked.SetIMEEnabled(false);
                _imeOn = false;
            }

            _hooked = null;
        }

        /// <summary>Where no text events arrive (Linux), the keys themselves (UWTypedKeys): call once a
        /// frame while the entry is open, after Backspace. For Digits the only source: each digit whose key
        /// went down this frame, on the digit row or the keypad, once, from 0 to 9.</summary>
        public void ReadKeys()
        {
            if (_byKeyPlace)
            {
                ReadDigitKeys();
                return;
            }

            foreach (char ch in _typed.ReadTyped())
                OnTextInput(ch);
        }

        private static readonly Key[] s_digitKeys =
        {
            Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
            Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        private static readonly Key[] s_numpadKeys =
        {
            Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4,
            Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9
        };

        private void ReadDigitKeys()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            for (int digit = 0; digit <= 9; digit++)
            {
                if (keyboard[s_digitKeys[digit]].wasPressedThisFrame || keyboard[s_numpadKeys[digit]].wasPressedThisFrame)
                    OnTextInput((char)('0' + digit));
            }
        }

        /// <summary>The one filter: printable ASCII only, no control codes (also UWTextLine's, so the kit's
        /// engine-free text line keeps the same one).</summary>
        public static bool IsTypeable(char ch)
        {
            return UWDataImport.UWData.UWTextLine.IsTypeable(ch);
        }

        /// <summary>The one filter and the language's letters beyond ASCII (UWTextLine.LanguageLetters,
        /// for example the German umlauts and sharp s) - the default: the answer, the
        /// mantra, the map note, the save name. In English the same as IsTypeable.</summary>
        public static bool IsTypeableInLanguage(char ch)
        {
            return UWDataImport.UWData.UWTextLine.IsTypeableInLanguage(ch);
        }

        /// <summary>The language's filter as far as a save keeps it (UWTextLine.IsTypeableAndStorable):
        /// the character's name, which goes into PLAYER.DAT. In English the same as IsTypeable.</summary>
        public static bool IsTypeableAndStorable(char ch)
        {
            return UWDataImport.UWData.UWTextLine.IsTypeableAndStorable(ch);
        }

        /// <summary>A key that counts as "any key" for [MORE] and the end of a conversation: the modifiers alone do
        /// not, as in the originals, where they come as no key code.</summary>
        public static bool AnyKeyPressed
        {
            get
            {
                Keyboard keyboard = Keyboard.current;

                if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame)
                    return false;

                foreach (UnityEngine.InputSystem.Controls.KeyControl key in keyboard.allKeys)
                {
                    if (key == null || !key.wasPressedThisFrame)
                        continue;

                    switch (key.keyCode)
                    {
                        case Key.LeftShift:
                        case Key.RightShift:
                        case Key.LeftCtrl:
                        case Key.RightCtrl:
                        case Key.LeftAlt:
                        case Key.RightAlt:
                        case Key.LeftMeta:
                        case Key.RightMeta:
                            continue;
                    }

                    return true;
                }

                return false;
            }
        }

        /// <summary>Backspace went down this frame.</summary>
        public static bool BackspacePressed => Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame;

        /// <summary>Enter or the keypad's Enter went down this frame.</summary>
        public static bool EnterPressed => Keyboard.current != null
            && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);

        // Escape: each text entry asks the input layers (UWInputLayers.Takes with its layer), so that one press has one taker.

        private void OnTextInput(char ch)
        {
            string typed = UWDataImport.UWData.UWBaseLetters.Typed(ch, _filter);

            if (typed == null)
                return;

            foreach (char typedChar in typed)
                _onCharacter(typedChar);
        }
    }
}
