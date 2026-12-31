using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ARROW KEYS ON THE KIT: the fallback for a mouse that cannot click, for the windows
    /// drawn on the kit (UWKitRows). The entries count themselves in drawing order; once
    /// the navigation is on (Activate, or the first arrow where the host allows that) Up or Left steps
    /// back, Down or Right on, both round the end; Enter, the keypad's Enter or Space presses the entry
    /// with the focus, which wears a gold frame; a press that makes new entries appear (a window
    /// opening) puts the focus on the first of them. Nothing here goes through the pointer.
    ///
    /// THE KEYS come from the Input System - the kit sees no IMGUI events - and REPEAT while held:
    /// once on the press, again after RepeatDelay, then every
    /// RepeatEvery (ours: the system's own rate is not readable from here). The repeat is UWRepeat's,
    /// with this class's numbers and rule (AccumulateOrNow).
    ///
    /// SLIDERS BY THE KEYS: a slider is an entry of its own (SliderEntry), and with
    /// the focus on it Left and Right move its value by its row's step (UWKeyNavRules) with the same repeat,
    /// while Up and Down step as usual. Whether a held Left or Right moves the slider or the focus is
    /// decided on its press - on a slider it slides, elsewhere it steps and goes on stepping past
    /// a slider it reaches while held, so a held key never starts changing a value it was not pressed on.
    /// Left and Right on any other entry step the focus (the choices of a row are
    /// entries of their own in drawing order, so they step from choice to choice).
    /// </summary>
    public sealed class UWKitKeyNav
    {
        /// <summary>The focus's frame, its width; its colour is the theme's (UWGuiTheme.Palette.Focus).</summary>
        public const float FocusFrame = 2f;

        /// <summary>A held arrow steps again after this (seconds)...</summary>
        private const float RepeatDelay = 0.4f;

        /// <summary>...and then every this.</summary>
        private const float RepeatEvery = 0.06f;

        private int _focus = -1;

        /// <summary>The kit's entries counted in this frame so far.</summary>
        private int _count;

        /// <summary>The entries of the last finished frame: the steps go round it.</summary>
        private int _lastTotal;

        private bool _press;

        /// <summary>A press happened: the next frame that has more entries puts the focus on the first
        /// new one.</summary>
        private bool _followNew;

        private int _countAtPress;

        /// <summary>The arrow held (one of the Key values below, 0 none) and when it acts again: the next
        /// repeat RepeatEvery after the last one's due time, from now where that is already past.</summary>
        private readonly UWRepeat _repeat = new UWRepeat(RepeatDelay, RepeatEvery, UWRepeat.RuleEnum.AccumulateOrNow);

        // The arrows as the repeat holds them: each its own, since Left and Right may slide
        // where Up and Down step.
        private const int KeyUp = 1;

        private const int KeyDown = 2;

        private const int KeyLeft = 3;

        private const int KeyRight = 4;

        /// <summary>Left (-1) or Right (1) moves the slider with the focus this frame; its SliderEntry
        /// takes it.</summary>
        private int _slide;

        /// <summary>The held Left or Right moves the slider with the focus, not the focus (decided on its
        /// press: the focus was on a slider).</summary>
        private bool _heldSlides;

        /// <summary>The entry with the focus is a slider: in the last finished frame, and in this one so far.</summary>
        private bool _focusOnSlider;

        private bool _focusOnSliderNow;

        public bool IsActive => _focus >= 0;

        /// <summary>The entry with the focus in drawing order, -1 while the navigation is off (the kit
        /// shows it whole in a scrolled area when it changes).</summary>
        public int Focus => _focus;

        /// <summary>Left or Right moves the slider with the focus this frame (read before the entries).</summary>
        public bool Slides => _slide != 0;

        /// <summary>Puts the focus on the first entry.</summary>
        public void Activate()
        {
            _focus = 0;
            _press = false;
            _followNew = false;
            _focusOnSlider = false;
        }

        public void Reset()
        {
            _focus = -1;
            _press = false;
            _followNew = false;
            _focusOnSlider = false;
        }

        /// <summary>At the start of the host's frame. takesKeys: the host may react to keys now (not
        /// while text is typed); arrowActivates: the first arrow switches the navigation on.</summary>
        public void Begin(bool takesKeys, bool arrowActivates)
        {
            _count = 0;
            _press = false;
            _slide = 0;
            _focusOnSliderNow = false;

            Keyboard keyboard = Keyboard.current;

            if (!takesKeys || keyboard == null)
            {
                _repeat.Reset();
                return;
            }

            int key = Arrow(keyboard, out bool pressed);

            if (key != 0)
            {
                bool across = key == KeyLeft || key == KeyRight;
                int step = key == KeyUp || key == KeyLeft ? -1 : 1;

                if (pressed)
                    _heldSlides = across && _focus >= 0 && _focusOnSlider;

                if (across && _heldSlides)
                    _slide = step;
                else
                {
                    if (_focus < 0)
                    {
                        if (arrowActivates)
                            _focus = step > 0 ? 0 : Mathf.Max(0, _lastTotal - 1);
                    }
                    else if (_lastTotal > 0)
                        _focus = (_focus + step + _lastTotal) % _lastTotal;

                    _followNew = false;
                }
            }

            if (_focus >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                || keyboard.spaceKey.wasPressedThisFrame))
                _press = true;
        }

        /// <summary>The arrow that acts this frame (a Key value, 0 for none), with the repeat of a held
        /// one; pressed when it went down now. Pressed together, Down wins, then Right, Up and Left (Down
        /// or Right won, when the arrows had two directions between them).</summary>
        private int Arrow(Keyboard keyboard, out bool pressed)
        {
            float now = Time.unscaledTime;
            int pressedKey = keyboard.downArrowKey.wasPressedThisFrame ? KeyDown
                : keyboard.rightArrowKey.wasPressedThisFrame ? KeyRight
                : keyboard.upArrowKey.wasPressedThisFrame ? KeyUp
                : keyboard.leftArrowKey.wasPressedThisFrame ? KeyLeft
                : 0;

            pressed = pressedKey != 0;

            if (pressed)
            {
                _repeat.Tick(pressedKey, true, true, now);

                return pressedKey;
            }

            int held = _repeat.Held;

            if (held == 0)
                return 0;

            return _repeat.Tick(held, false, IsDown(keyboard, held), now) ? held : 0;
        }

        private static bool IsDown(Keyboard keyboard, int key)
        {
            switch (key)
            {
                case KeyUp: return keyboard.upArrowKey.isPressed;
                case KeyDown: return keyboard.downArrowKey.isPressed;
                case KeyLeft: return keyboard.leftArrowKey.isPressed;
                default: return keyboard.rightArrowKey.isPressed;
            }
        }

        /// <summary>A kit entry in drawing order: focused when it has the focus (the host frames it);
        /// true when a key pressed it.</summary>
        public bool Entry(out bool focused)
        {
            int index = _count++;

            focused = index == _focus;

            if (!focused || !_press)
                return false;

            _press = false;
            _followNew = true;
            _countAtPress = _lastTotal;

            return true;
        }

        /// <summary>
        /// A slider in drawing order: an entry like the others, focused when it has the
        /// focus (the host frames it); returns -1 or 1 when Left or Right moves it this frame, else 0 (the
        /// host moves the value by its step, UWKeyNavRules.SliderKeyValue). Enter or Space on it press
        /// nothing.
        /// </summary>
        public int SliderEntry(out bool focused)
        {
            int index = _count++;

            focused = index == _focus;

            if (!focused)
                return 0;

            _focusOnSliderNow = true;
            _press = false;

            int slide = _slide;

            _slide = 0;

            return slide;
        }

        /// <summary>At the end of the host's frame.</summary>
        public void End()
        {
            int total = _count;
            int focusDrawn = _focus;

            // A press with the focus beyond this frame's entries (they became fewer): the next frame that
            // has more puts the focus on the first new one, as a press that opened something (this was
            // the hand-over to the IMGUI entries; kept as it acted).
            if (_press && _focus >= _count)
            {
                _followNew = true;
                _countAtPress = _lastTotal;
            }

            _press = false;

            if (_followNew && total > _countAtPress)
            {
                _followNew = false;
                _focus = _countAtPress;
            }

            if (_focus >= total && total > 0)
                _focus = total - 1;

            // The next frame's Left and Right slide only where the focus stays on the slider drawn now.
            _focusOnSlider = _focusOnSliderNow && _focus == focusDrawn;
            _lastTotal = total;
        }
    }
}
