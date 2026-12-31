using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CLASSIC "Move how many?" PROMPT, on the engine-free UWCountInput the modern split box reads as well: the line in
    /// the message scroll, the keys, the mouse and the gamepad that answer it. UWItemDrag opens it on a stack (Begin) and
    /// acts on how it ended (Update's Outcome: the count taken, or nothing).
    ///
    /// The quantity prompt, as in the original.
    ///
    /// When a drag starts on a stack, "Move how many? 1" appears with a blinking
    /// square after it. Enter accepts the shown number, typing replaces it, a
    /// left click takes one immediately, a right click takes all.
    ///
    /// Whether the drag was started with left or right does not matter.
    ///
    /// THE QUESTION IS THE SESSION'S (UWSessionPrompt.AskCount): its number, what follows the answer, the game's stand and the
    /// input held until the press that answered is let go, in both games. This shows it and reads the keys, the mouse and the
    /// pad.
    /// </summary>
    public sealed class UWCountPrompt
    {
        private UWInput Input => _scene.Input;

        /// <summary>The question in the scroll; the typed number follows it (msg.count.question).</summary>
        public static string Question => UWText.T("msg.count.question");

        /// <summary>How an Update ended: the prompt still runs, a count was taken, or nothing.</summary>
        public enum Outcome
        {
            Running,
            Taken,
            Cancelled
        }

        /// <summary>The scene's objects: the question is the running game's.</summary>
        private readonly UWSceneObjects _scene;

        /// <summary>The session's question, null without a session.</summary>
        private UWSessionPrompt Prompt => _scene.Session.Prompt;

        /// <summary>The session's count (a closed one while there is no session).</summary>
        private UWCountInput Count => Prompt != null ? Prompt.Count : s_none;

        private static readonly UWCountInput s_none = new UWCountInput(UWCountInput.ClassicPrompt);

        /// <summary>The digits typed, by the key's place (UWTextEntry.Digits).</summary>
        private readonly UWTextEntry _digits;

        public UWCountPrompt(UWSceneObjects scene)
        {
            _scene = scene;
            _digits = UWTextEntry.Digits(digit => Count.TypeDigit(digit - '0'));
        }

        /// <summary>The prompt is running here (the gamepad's pointer and letter grid stand aside,
        /// UWGamepadPointer, UWInputLayers.TypesText).</summary>
        public bool IsAsking => _asking && Count.IsOpen;

        /// <summary>This prompt asked the session's count.</summary>
        private bool _asking;

        /// <summary>The count the prompt took, between 1 and the stack - read after Outcome.Taken.</summary>
        public int TakenCount => Count.TakenCount;

        /// <summary>Opens the session's count on a stack of maximum: "Move how many? 1"; counted gets the count taken,
        /// 0 for nothing (the session's AskCount). False when a question stands already.</summary>
        public bool Begin(int maximum, Action<int> counted = null)
        {
            UWSessionPrompt prompt = Prompt;

            if (prompt == null || !prompt.AskCount(maximum, counted))
                return false;

            _asking = true;
            _digits.Begin();

            // During the prompt the pointer is hidden.
            Input.Pointer.IsShown = false;

            Refresh();

            return true;
        }

        private void Refresh()
        {
            // Without the cursor - the scroll's picture appends it to the last line while the prompt is running.
            _scene.Scroll.SetPromptMessage(Question + Count.Text);
        }

        /// <summary>
        /// Ends the prompt and picks up the quantity - the line keeps the number as it was answered,
        /// the count taken is clamped to the stack (UWCountInput.Commit).
        ///
        /// AFTERWARDS THE ITEM STICKS TO THE POINTER, it does not depend on a held button.
        /// Otherwise releasing the button just used to answer would already count as
        /// placing: a right click for "all" would pick up the stack and throw it away again
        /// in the same move. UWItemDrag lets the held drag go on Taken.
        ///
        /// When answering via the keyboard there would be the same problem from the other side:
        /// if the button is released during the prompt, that release falls into a frame
        /// in which the drag flow does not run at all - the held drag would then wait for a
        /// release that never comes.
        /// </summary>
        private Outcome End(int count, bool byMouse = false)
        {
            _scene.Scroll.SetPromptMessage(Question + count);
            _scene.Scroll.EndPromptMessage();

            _asking = false;
            _digits.End();
            Prompt?.AnswerCount(Math.Max(1, count), byMouse);

            return Outcome.Taken;
        }

        /// <summary>
        /// Cancel without picking up. On Esc the original writes a dash as the chosen number,
        /// on Enter with an empty field, however, nothing at all - the line simply stays.
        /// The pointer the prompt hid comes back.
        /// </summary>
        private Outcome Cancel(bool showDash, string typed = "")
        {
            _scene.Scroll.SetPromptMessage(Question + (showDash ? "-" : typed ?? string.Empty));
            _scene.Scroll.EndPromptMessage();

            _asking = false;
            _digits.End();
            Input.Pointer.IsShown = true;
            Prompt?.AnswerCount(0);

            return Outcome.Cancelled;
        }

        /// <summary>Keyboard, mouse and gamepad during the prompt, once a frame while IsAsking: Running
        /// while it goes on - then the rest of the drag flow must not run - else how it ended.</summary>
        public Outcome Update()
        {
            if (!IsAsking)
            {
                _asking = false;

                return Outcome.Cancelled;
            }

            Refresh();

            if (Input.Script.TakeCountAnswer() is int answer)
                return answer < 0 ? Cancel(true) : End(answer);

            if (Input.Pointer.HasMouse && Input.Mouse.LeftPressed)
                return End(1, true);

            if (Input.Pointer.HasMouse && Input.Mouse.RightPressed)
                return End(Count.Maximum, true);

            Outcome byPad = UpdatePad();

            if (byPad != Outcome.Running)
                return byPad;

            Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return Outcome.Running;

            if (UWTextEntry.EnterPressed)
            {
                // Enter with an empty field cancels, but leaves no dash - unlike
                // Esc. The line shows the number as typed, the count
                // taken is clamped (End).
                // A TYPED 0 MOVES NOTHING (both originals' AskHowMany: atoi of the answer, 0 moves nothing; End's commit takes
                // at least 1, so this case is handled here). The line keeps the 0.
                if (!Count.HasTypedNumber || Count.Value <= 0)
                    return Cancel(false, Count.Text);

                return End(Count.Value);
            }

            if (_scene.InputLayers.Takes(UWInputLayer.CountPrompt, UWBackKey.Escape))
                return Cancel(true);

            // The preset 1 disappears on the FIRST key press, whichever key. If it was
            // not a digit, the field stays empty and the cursor keeps blinking. This is
            // also why the first digit replaces the 1 instead of
            // appending to it - it is the same rule, not two.
            if (keyboard.anyKey.wasPressedThisFrame)
                Count.FirstKeyPressed();

            if (UWTextEntry.BackspacePressed)
                Count.Backspace();

            _digits.ReadKeys();

            return Outcome.Running;
        }

        /// <summary>
        /// THE GAMEPAD ON THE COUNT (no letter grid, the d-pad turns the number):
        /// up and down step it, round from the maximum to 1 and back, held faster and after two
        /// seconds by ten (the repeat and the round are UWCountInput's); A takes that many, X all,
        /// B cancels. Running while the prompt goes on.
        /// </summary>
        private Outcome UpdatePad()
        {
            Gamepad pad = Input.PadDevice;

            if (pad == null)
                return Outcome.Running;

            // THE PRESS IS THE PROMPT'S: A and X are the classic scheme's mouse buttons as well, and
            // the pad's pointer runs later in the frame, when the prompt is already over - it would click
            // with the same press and put the count straight back into its slot.
            // The pointer leaves A, X and the prompt's B alone while the prompt was open when the frame
            // began (UWInputLayers.PointerClicks). The split box does the same. A, X and B ARE THE POINTER'S
            // CLICK, ITS RIGHT BUTTON AND BACK as they are bound (PadClick, PadContext, PadBack, their first
            // binding); the d-pad by its place.
            if (Input.PadPressed(UWAct.PadClick, 0, "<Gamepad>/buttonSouth"))
                return End(Count.Value > 0 ? Count.Value : 1);

            if (Input.PadPressed(UWAct.PadContext, 0, "<Gamepad>/buttonWest"))
                return End(Count.Maximum);

            // RT AND LT ARE THE MOUSE'S BUTTONS HERE: the classic scheme's pad
            // clicks with them, but the pointer has no buttons while the prompt runs - so they answer as
            // the left and the right button above do, one and all (PadClick, PadContext, their second
            // binding).
            if (Input.PadPressed(UWAct.PadClick, 1, "<Gamepad>/rightTrigger"))
                return End(1);

            if (Input.PadPressed(UWAct.PadContext, 1, "<Gamepad>/leftTrigger"))
                return End(Count.Maximum);

            if (_scene.InputLayers.Takes(UWInputLayer.CountPrompt, UWBackKey.PadButton))
                return Cancel(true);

            int direction = (pad.dpad.up.isPressed ? 1 : 0) - (pad.dpad.down.isPressed ? 1 : 0);

            if (Count.HoldDirection(direction, Time.unscaledTime))
                Refresh();

            return Outcome.Running;
        }
    }
}
