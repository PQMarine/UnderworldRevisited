using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A YES/NO QUESTION ON A PROMPT LINE, the input side: the keys, buttons and pad presses that mean yes or no, the asked
    /// frame and the hidden pointer.
    /// THE QUESTION IS THE SESSION'S (UWSessionPrompt): its text, what follows the
    /// answer and the game's stand; this shows the one standing - asked here, or by a rule of the core, which the next update
    /// picks up - and answers it there. The line is the message scroll's running one.
    /// </summary>
    public sealed class UWYesNoPrompt
    {
        private UWInput Input => _scene.Input;

        /// <summary>The scene's objects: the question is the running game's.</summary>
        private readonly UWSceneObjects _scene;

        public UWYesNoPrompt(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The session's question, null without a session.</summary>
        private UWSessionPrompt Prompt => _scene.Session.Prompt;

        private UWYesNoQuestion CurrentQuestion => Prompt != null ? Prompt.Question : s_none;

        /// <summary>A closed question to read while there is no session.</summary>
        private static readonly UWYesNoQuestion s_none = new UWYesNoQuestion();

        /// <summary>The standing question is on this line.</summary>
        private bool _showing;

        /// <summary>The frame the last question shown here was answered in, -1 for none.</summary>
        public int EndedFrame { get; private set; } = -1;

        /// <summary>The question hid the pointer (the classic scheme only), so the answer shows it again.</summary>
        private bool _yesNoHidCursor;

        /// <summary>Frame in which the question was asked.</summary>
        private int _yesNoAskedFrame = -1;

        /// <summary>Whether the pointer was visible before the question hid it (the Modern scheme hides
        /// it anyway).</summary>
        private bool _yesNoCursorWasVisible = true;

        /// <summary>The standing question onto this line: the pointer hidden.</summary>
        private void Show()
        {
            _showing = true;
            _yesNoAskedFrame = Time.frameCount;

            // The modern scheme's box shows the pointer itself (UWModernQuestion, under a modal hold);
            // hidden here and shown again by the hold in the same moment, Windows kept it invisible
            // until it left the window.
            _yesNoHidCursor = _scene.UiScheme.Policy.PromptHidesPointer;

            if (_yesNoHidCursor)
            {
                _yesNoCursorWasVisible = Input.Pointer.IsShown;
                Input.Pointer.IsShown = false;
            }

            _scene.Scroll.SetPromptMessage(CurrentQuestion.PromptText);
        }

        /// <summary>Returns true while the question is running; the rest of the flow is paused
        /// then.</summary>
        public bool Update()
        {
            if (!CurrentQuestion.IsOpen)
            {
                _showing = false;
                return false;
            }

            // A rule of the core asked (the look's trap search, the repair): the question comes onto the line now.
            if (!_showing)
                Show();

            Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return true;

            if (keyboard.yKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame)
                ShowYesNoAnswer(true);
            else if (keyboard.nKey.wasPressedThisFrame)
                ShowYesNoAnswer(false);

            bool yes = false;
            bool no = _scene.InputLayers.Takes(UWInputLayer.YesNo, UWBackKey.Escape);

            // THE GAMEPAD in the classic scheme: A yes, B no - the pad's pointer
            // stands aside meanwhile (UWGamepadPointer). The modern box is clicked with the pointer.
            Gamepad pad = Input.PadDevice;

            if (pad != null && Time.frameCount != _yesNoAskedFrame && _scene.UiScheme.Policy.PadButtonsAnswerYesNo)
            {
                // A and B as they are bound (PadClick, PadBack: their first binding).
                bool padYes = Input.PadPressed(UWAct.PadClick, 0, "<Gamepad>/buttonSouth");
                bool padNo = _scene.InputLayers.Takes(UWInputLayer.YesNo, UWBackKey.PadButton);

                // The answering press clicks nothing more: A is the classic scheme's left button too,
                // and the pad's pointer runs after the question has closed (as the count prompt does) - it leaves A and the
                // question's B alone while the question was open when
                // the frame began (UWInputLayers).
                yes |= padYes;
                no |= padNo;
            }

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                yes = CurrentQuestion.ShownAnswer;
                no = !CurrentQuestion.ShownAnswer;
            }

            // THE MODERN SCHEME answers with the mouse in its own box (UWModernQuestion:
            // OK and Cancel, every question there alike).
            bool byMouse = false;

            if (Input.Pointer.HasMouse && Time.frameCount != _yesNoAskedFrame && _scene.UiScheme.Policy.MouseButtonsAnswerYesNo)
            {
                byMouse = Input.Mouse.RightPressed || Input.Mouse.LeftPressed;
                yes |= Input.Mouse.RightPressed;
                no |= Input.Mouse.LeftPressed;
            }

            // Both in one frame answer no (UWYesNoQuestion.DecideAnswer); the line and the pointer
            // come before the asker runs.
            if (!UWYesNoQuestion.DecideAnswer(yes, no, out bool answer))
                return true;

            FinishYesNo(answer, byMouse);

            return true;
        }

        /// <summary>For the modern scheme's question box (UWModernQuestion): a question is open, and
        /// its text.</summary>
        public bool IsOpen => CurrentQuestion.IsOpen;

        public string Question => CurrentQuestion.Question;

        /// <summary>The modern question box's OK (true) or Cancel (false), clicked with a mouse button; byMouse false answers
        /// as a key does (the smoke run: a real button down would keep the question's hold).</summary>
        public void AnswerNow(bool yes, bool byMouse = true)
        {
            if (CurrentQuestion.IsOpen)
                FinishYesNo(yes, byMouse);
        }

        /// <summary>byMouse: a mouse button answered - the session keeps the input until the buttons are up.</summary>
        private void FinishYesNo(bool yes, bool byMouse)
        {
            _showing = false;
            EndedFrame = Time.frameCount;

            if (_yesNoHidCursor)
                Input.Pointer.IsShown = _yesNoCursorWasVisible;

            // The answer stays in the log: a cancel shows "No".
            _scene.Scroll.SetPromptMessage(CurrentQuestion.PromptTextFor(yes));
            _scene.Scroll.EndPromptMessage();

            // Closes the session's question, then hands the answer to the asker.
            Prompt?.Answer(yes, byMouse);
        }

        private void ShowYesNoAnswer(bool yes)
        {
            CurrentQuestion.ShowAnswer(yes);
            _scene.Scroll.SetPromptMessage(CurrentQuestion.PromptText);
        }
    }
}
