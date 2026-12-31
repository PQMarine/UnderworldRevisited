using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAMEPAD'S LETTER GRID: no on-screen keyboard, but a letter grid as the
    /// streaming services have it. A to Z, the digits and a few signs in rows of ten, below them
    /// case, space, delete, cancel and done. The language's alphabet
    /// stands for A to Z and its other letters (the German umlauts and sharp s) get a row of their own
    /// above the digits - the keys and the moves are UWLetterGridLayout's (engine-free, checked); English
    /// has exactly the plain grid. A switch of language reaches the grid at once, open or not.
    ///
    /// It comes up by itself while the game asks for text -
    /// the character's name, a save game's name, a mantra, a conversation's typed answer, the
    /// a map note (UWInputLayers.TypesText) - and the gamepad was used last; a key
    /// on the real keyboard puts it away until that input ends.
    ///
    /// It TYPES REAL KEYS (UWOsKeys), so every kind of text input takes them as from the keyboard.
    /// The d-pad or the left stick moves, A types the key, B deletes, X is a space, Y switches the
    /// case, Start is done (Enter). A word begins with a capital, the rest is small, unless Y chose.
    /// The buttons are read by their place on the pad, not through the bindings.
    /// </summary>
    public class UWLetterGrid : UWSceneBehaviour
    {
        /// <summary>The grid is up and has the gamepad (UWGamepadPointer stands aside, UWGameUI's B).</summary>
        public bool IsShown { get; private set; }

        /// <summary>The pad's sticks and d-pad are the grid's alone: as long as a text is typed, also while a real key has
        /// put the grid away - the next push brings it back. Meanwhile they step no menu's entries (UWPadEntryStepper)
        /// and do not turn the view (UWPlayerLook, UWPlayerInput).</summary>
        public bool TakesDirections => _typing;

        /// <summary>The bottom row's keys, ids in the text table.</summary>
        private static readonly string[] s_bottomIds = { "grid.key.case", "grid.key.space", "grid.key.delete", "grid.key.cancel", "grid.key.done" };

        private const int Columns = UWLetterGridLayout.Columns;

        // The layout, on 720 lines (LateUpdate; OnGUI).
        private const float KeyWidth = 50f;

        private const float KeyHeight = 42f;

        private const float Gap = 4f;

        private const float Pad = 12f;

        private const float HintHeight = 32f;

        private const float BottomMargin = 16f;

        /// <summary>The grid's height on 720 lines: its rows (five in English, one more per row of the
        /// language's other letters or of a longer alphabet) and the hint line.</summary>
        private float GridHeight => (Layout.Rows * (KeyHeight + Gap)) - Gap + (2f * Pad) + HintHeight;

        /// <summary>Screen pixels at the bottom the grid takes while it is up, with a little room above
        /// it - the modern conversation lifts its answers above them, so the grid does not lie over the
        /// typed answer's field.</summary>
        public float ReservedPixels => IsShown && !IsAtTop() ? (GridHeight + BottomMargin + 8f) * UWGuiTheme.Scale : 0f;

        /// <summary>The classic conversation's answer stands on the original's scroll at the bottom,
        /// which cannot move: there the grid goes to the top.</summary>
        private bool IsAtTop()
        {
            UWControlScheme scheme = Scene.ControlScheme;

            return Scene.Screens.IsTypingAnswer
                && (scheme == null || Scene.UiScheme.Policy.AnswerTypedOnScroll);
        }

        private const float RepeatDelaySeconds = 0.35f;

        private const float RepeatSeconds = 0.09f;

        /// <summary>The direction held and when it steps again (UWRepeat): a step on the push, again
        /// after RepeatDelaySeconds, then RepeatSeconds after each step; another direction is a new
        /// push.</summary>
        private readonly UWRepeat _repeat = new UWRepeat(RepeatDelaySeconds, RepeatSeconds, UWRepeat.RuleEnum.FromNow);

        private int _row;

        private int _column;

        /// <summary>The column the cursor keeps through a short row (UWLetterGridLayout.Move).</summary>
        private int _wanted;

        /// <summary>The layout the cursor stands in; another one (a switch of language) puts it back inside.</summary>
        private UWLetterGridLayout _layout;

        private bool _upper = true;

        /// <summary>Y chose the case: no automatic capital until the next word.</summary>
        private bool _caseByHand;

        private bool _typing;

        private bool _dismissed;


        private float _ownKeysUntil;

        // The panel's, the keys' and the focused key's colours are the theme's (UWGuiTheme.Palette.LetterGridPanel,
        // LetterGridKey, LetterGridFocus; Plain's are a dark brown at 0.94, a lighter brown, UWModernPalette.Gold).

        private readonly UWOsKeys _keys = new UWOsKeys();

        private UWLetterGridLayout _inForce;

        /// <summary>The layout of the language in force.</summary>
        private UWLetterGridLayout Layout => _inForce = UWLetterGridLayout.InForce(_inForce);

        private void Update()
        {
            // A capital's Shift, held over from the last frame on Linux (UWOsKeys).
            _keys.ReleaseHeld();

            if (!Scene.InputLayers.TypesText)
            {
                _typing = false;
                _dismissed = false;
                IsShown = false;
                return;
            }

            // A new input: from the top left, a capital first.
            if (!_typing)
            {
                _typing = true;
                _row = 0;
                _column = 0;
                _wanted = 0;
                _layout = Layout;
                _upper = true;
                _caseByHand = false;
                _repeat.Reset();
            }

            Keyboard keyboard = Keyboard.current;

            // A real key puts it away - not a system shortcut (a screenshot, UWGamepad.IsSystemShortcut).
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame && Time.unscaledTime > _ownKeysUntil
                && !Input.Pad.IsSystemShortcut)
                _dismissed = true;

            // ANY PAD BUTTON BRINGS IT BACK once a key has put it away - that press types nothing.
            if (_dismissed && Input.Pad.AnyPressed(true))
            {
                _dismissed = false;
                IsShown = Input.Pad.IsActive;
                return;
            }

            IsShown = !_dismissed && Input.Pad.IsActive;

            Gamepad pad = Gamepad.current;

            if (!IsShown || pad == null)
                return;

            FollowLanguage();
            Navigate(pad);

            if (pad.buttonSouth.wasPressedThisFrame)
                Activate();
            else if (Scene.InputLayers.Takes(UWInputLayer.LetterGrid))
                SendKey(UWOsKeys.KeyEnum.Backspace);
            else if (pad.buttonWest.wasPressedThisFrame)
                Type(' ');
            else if (pad.buttonNorth.wasPressedThisFrame)
                ToggleCase();
            else if (pad.startButton.wasPressedThisFrame)
                SendKey(UWOsKeys.KeyEnum.Enter);
        }

        /// <summary>The d-pad or the left stick, a step on the push and repeating while held.</summary>
        private void Navigate(Gamepad pad)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            Vector2 dpad = pad.dpad.ReadValue();
            Vector2 push = dpad.sqrMagnitude > 0.25f ? dpad : stick;
            Vector2Int direction = Vector2Int.zero;

            if (Mathf.Abs(push.x) >= 0.5f && Mathf.Abs(push.x) >= Mathf.Abs(push.y))
                direction.x = push.x > 0f ? 1 : -1;
            else if (Mathf.Abs(push.y) >= 0.5f)
                direction.y = push.y > 0f ? -1 : 1;

            // The direction as one number for the repeat, never 0 for a push (0 lets go).
            int held = direction == Vector2Int.zero ? 0 : ((direction.x + 2) * 4) + direction.y + 2;

            if (!_repeat.Hold(held, Time.unscaledTime))
                return;

            // Sideways within the row's keys (two columns on the bottom row), up and down over the rows.
            _layout.Move(ref _row, ref _column, ref _wanted, direction.x, direction.y);
        }

        /// <summary>The language's layout (Layout); when it changed while the grid is
        /// up - a switch of language - the cursor stays where it was as far as the new rows allow.</summary>
        private void FollowLanguage()
        {
            UWLetterGridLayout layout = Layout;

            if (ReferenceEquals(layout, _layout))
                return;

            _layout = layout;
            _row = Mathf.Clamp(_row, 0, layout.BottomRow);
            _column = layout.ClampColumn(_row, _column);
            _wanted = _column;
        }

        private void Activate()
        {
            if (_row < _layout.BottomRow)
            {
                Type(_layout.KeyAt(_row, _layout.KeyOfColumn(_row, _column)).Shown(_upper));
                return;
            }

            switch (_column / 2)
            {
                case 0:
                    ToggleCase();
                    break;
                case 1:
                    Type(' ');
                    break;
                case 2:
                    SendKey(UWOsKeys.KeyEnum.Backspace);
                    break;
                case 3:
                    SendKey(UWOsKeys.KeyEnum.Escape);
                    break;
                default:
                    SendKey(UWOsKeys.KeyEnum.Enter);
                    break;
            }
        }

        /// <summary>Types a character - a key's in the grid's case (UWLetterGridLayout.Key.Shown), or the
        /// space - as a real key, the same path for every letter (UWOsKeys).</summary>
        private void Type(char letter)
        {
            _ownKeysUntil = Time.unscaledTime + 0.3f;
            _keys.Type(letter);

            // A word begins with a capital, the rest small - unless Y chose.
            if (letter == ' ')
            {
                _caseByHand = false;
                _upper = true;
            }
            else if (!_caseByHand && char.IsLetter(letter))
            {
                _upper = false;
            }
        }

        private void SendKey(UWOsKeys.KeyEnum key)
        {
            _ownKeysUntil = Time.unscaledTime + 0.3f;
            _keys.Press(key);
        }

        private void ToggleCase()
        {
            _upper = !_upper;
            _caseByHand = true;
        }

        // ------------------------------------------------- Drawing on the kit

        /// <summary>
        /// THE GRID ON THE KIT: drawn by UWKitRows in the
        /// letter grid's look (the IMGUI skin's font, LegacyRuntime) on a canvas of its own
        /// (UWUiSorting.LetterGrid) in LateUpdate: on 720 lines, scaled to the
        /// screen, at the bottom in the middle (at the top for the classic conversation, IsAtTop; above
        /// the classic message scroll otherwise, Bottom), the keys in rows of ten with the bottom row's
        /// keys two wide, the focused key gold with dark text, the hint line of glyphs and texts centred
        /// under them. It takes no input itself - the pad is read in Update - so the drawer takes no
        /// pointer.
        /// </summary>
        private UWKitRows _kit;

        private void LateUpdate()
        {
            bool shown = IsShown;

            if (_kit == null)
            {
                if (!shown)
                    return;

                _kit = new UWKitRows(Scene, transform, UWUiSorting.LetterGrid, null, UWRowLookEnum.LetterGrid);
            }

            _kit.Begin(shown, false, false, false);

            if (!shown)
                return;

            FollowLanguage();

            UWLetterGridLayout layout = _layout;
            int bottomRow = layout.BottomRow;

            float scale = UWGuiTheme.Scale;
            float width = (Columns * KeyWidth) + ((Columns - 1) * Gap) + (2f * Pad);
            float height = GridHeight;
            float left = (_kit.Width - width) * 0.5f;
            float top = IsAtTop() ? BottomMargin : Bottom(scale) - height;
            UWKitRows.HelpLook keyLook = new UWKitRows.HelpLook
            {
                Size = UWGuiTheme.LetterGridKeySize, Colour = Color.white, Anchor = TextAnchor.MiddleCenter, Bold = true
            };

            UWGuiTheme.Palette palette = UWGuiTheme.Current;

            _kit.Ground(new Rect(left, top, width, height), UWWindowGroundEnum.LetterGrid);

            // A short row's keys from the left, the cells after its last key empty (UWLetterGridLayout).
            for (int row = 0; row <= bottomRow; row++)
            {
                float y = top + Pad + (row * (KeyHeight + Gap));
                int keys = layout.KeysIn(row);
                int span = layout.SpanOf(row);

                for (int key = 0; key < keys; key++)
                {
                    float x = left + Pad + (key * span * (KeyWidth + Gap));
                    float w = (span * KeyWidth) + ((span - 1) * Gap);
                    bool focus = row == _row && key == layout.KeyOfColumn(row, _column);
                    string label = row < bottomRow ? layout.KeyAt(row, key).Shown(_upper).ToString() : UWText.T(s_bottomIds[key]);
                    Rect rect = new Rect(x, y, w, KeyHeight);

                    keyLook.Colour = focus ? Color.black : Color.white;
                    _kit.Fill(rect, focus ? palette.LetterGridFocus : palette.LetterGridKey);
                    _kit.HelpText(rect, label, keyLook);
                }
            }

            DrawKitHints(left, top + height - Pad - 26f, width);

            _kit.End();
        }

        /// <summary>
        /// The hint line below the keys: each button as its GLYPH in the chosen style (UWGlyphs) - its
        /// name where a glyph is missing - and what it does, centred. Each text is as wide as the skin's
        /// label measured it (no padding left or right), on one line: no wrapping, as the hint labels are
        /// as wide as their text and a rounding would break them in two.
        /// </summary>
        private void DrawKitHints(float left, float top, float width)
        {
            const float GlyphSize = 24f;
            const float GlyphGap = 4f;
            const float ItemGap = 18f;

            UWKitRows.HelpLook hintLook = new UWKitRows.HelpLook
            {
                Size = UWGuiTheme.LetterGridHintSize, Colour = UWGuiTheme.LetterGridHint, Anchor = TextAnchor.MiddleCenter
            };
            Texture2D[] glyphs = new Texture2D[s_hintPaths.Length];
            string[] labels = new string[s_hintPaths.Length];
            float[] widths = new float[s_hintPaths.Length];
            float total = 0f;

            for (int item = 0; item < s_hintPaths.Length; item++)
            {
                glyphs[item] = Input.Names.ButtonGlyph(s_hintPaths[item]);
                string hint = UWText.T(s_hintIds[item]);

                labels[item] = glyphs[item] != null ? hint
                    : Input.Names.ButtonName(s_hintPaths[item]) + " " + hint;
                widths[item] = _kit.HelpTextWidth(labels[item], hintLook);

                total += (glyphs[item] != null ? GlyphSize + GlyphGap : 0f) + widths[item] + (item > 0 ? ItemGap : 0f);
            }

            float x = left + ((width - total) * 0.5f);

            for (int item = 0; item < s_hintPaths.Length; item++)
            {
                if (item > 0)
                    x += ItemGap;

                if (glyphs[item] != null)
                {
                    _kit.Picture(new Rect(x, top, GlyphSize, GlyphSize), glyphs[item]);
                    x += GlyphSize + GlyphGap;
                }

                _kit.HelpText(new Rect(x, top, widths[item], GlyphSize), labels[item], hintLook);
                x += widths[item];
            }
        }

        private void OnDestroy()
        {
            if (_kit != null)
                _kit.Dispose();
        }

        /// <summary>
        /// Where the grid's bottom edge lies, on 720 lines from the top: the screen's bottom margin -
        /// IN THE CLASSIC SCHEME above the message scroll, where the mantra and the input line roll,
        /// so the grid does not lie over the active line. Not for the character's
        /// name, whose screen has no scroll.
        /// </summary>
        private float Bottom(float scale)
        {
            UWControlScheme scheme = Scene.ControlScheme;
            UWGameUI ui = Scene.GameUi;

            if (ui == null || Scene.Screens.IsTypingName
                || scheme == null || !Scene.UiScheme.Policy.AnswerTypedOnScroll)
                return UWGuiTheme.ReferenceHeight - BottomMargin;

            float scrollTop = (Screen.height - ui.ClassicScreen.MessageLogTopScreenY) / scale;

            return Mathf.Min(UWGuiTheme.ReferenceHeight - BottomMargin, scrollTop - 6f);
        }

        private static readonly string[] s_hintPaths =
        {
            "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/buttonWest", "<Gamepad>/buttonNorth", "<Gamepad>/start"
        };

        /// <summary>What each button does, ids in the text table.</summary>
        private static readonly string[] s_hintIds = { "grid.hint.type", "grid.hint.delete", "grid.hint.space", "grid.hint.case", "grid.hint.done" };
    }
}
