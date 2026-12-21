using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// A YES/NO QUESTION ON A PROMPT LINE, the input side (moved out of UWPromptController for the second game's trap question,
/// G3 part H2, 2026-11-13): the keys, buttons and pad presses that mean yes or no, the asked frame and the hidden pointer.
/// THE QUESTION IS THE SESSION'S since cleanup plan 2 G-f3e-4a (UWSessionPrompt, D174 (a)): its text, what follows the
/// answer and the game's stand; this shows the one standing - asked here, or by a rule of the core, which the next update
/// picks up - and answers it there. Where the line shows is the owner's: the first game's prompt line (Interaction), the
/// second game's scroll (UWGameScreenUw2).
/// </summary>
public sealed class UWYesNoPrompt
{
    private readonly Action<string> mFShow;

    private readonly Action mFEnd;

    public UWYesNoPrompt(Action<string> pFShow, Action pFEnd)
    {
        mFShow = pFShow;
        mFEnd = pFEnd;
    }

    /// <summary>The session's question, null without a session.</summary>
    private static UWSessionPrompt fPrompt => UWGameSession.Current != null ? UWGameSession.Current.Prompt : null;

    private static UWYesNoQuestion fQuestion => fPrompt != null ? fPrompt.Question : msNone;

    /// <summary>A closed question to read while there is no session.</summary>
    private static readonly UWYesNoQuestion msNone = new UWYesNoQuestion();

    /// <summary>The standing question is on this line.</summary>
    private bool mbShowing;

    /// <summary>The frame the last question shown here was answered in, -1 for none.</summary>
    public int EndedFrame { get; private set; } = -1;

    /// <summary>The question hid the pointer (the classic scheme only), so the answer shows it again.</summary>
    private bool mbYesNoHidCursor;

    /// <summary>Frame in which the question was asked.</summary>
    private int miYesNoAskedFrame = -1;

    /// <summary>Whether the pointer was visible before the question hid it (the Modern scheme hides
    /// it anyway).</summary>
    private bool mbYesNoCursorWasVisible = true;

    /// <summary>Asks the session's question and shows it at once. False when one stands already.</summary>
    public bool Ask(string psQuestion, System.Action<bool> pOAnswered)
    {
        UWSessionPrompt lOPrompt = fPrompt;

        if (lOPrompt == null || !lOPrompt.Ask(psQuestion, pOAnswered))
            return false;

        fShow();

        return true;
    }

    /// <summary>The standing question onto this line: the pointer hidden.</summary>
    private void fShow()
    {
        mbShowing = true;
        miYesNoAskedFrame = Time.frameCount;

        // The modern scheme's box shows the pointer itself (UWModernQuestion, under a modal hold);
        // hidden here and shown again by the hold in the same moment, Windows kept it invisible
        // until it left the window (per user, 2026-10-04).
        mbYesNoHidCursor = UWControlScheme.Ui.Policy.PromptHidesPointer;

        if (mbYesNoHidCursor)
        {
            mbYesNoCursorWasVisible = UWPointer.IsShown;
            UWPointer.IsShown = false;
        }

        mFShow(fQuestion.PromptText);
    }

    /// <summary>Returns true while the question is running; the rest of the flow is paused
    /// then.</summary>
    public bool Update()
    {
        if (!fQuestion.IsOpen)
        {
            mbShowing = false;
            return false;
        }

        // A rule of the core asked (the look's trap search, the repair): the question comes onto the line now.
        if (!mbShowing)
            fShow();

        Keyboard lOKeyboard = UWInput.Keyboard;

        if (lOKeyboard == null)
            return true;

        if (lOKeyboard.yKey.wasPressedThisFrame || lOKeyboard.jKey.wasPressedThisFrame)
            fShowYesNoAnswer(true);
        else if (lOKeyboard.nKey.wasPressedThisFrame)
            fShowYesNoAnswer(false);

        bool lbYes = false;
        bool lbNo = UWBack.Takes(UWBackOwner.YesNo, UWBackKey.Escape);

        // THE GAMEPAD in the classic scheme (per user, 2026-10-07): A yes, B no - the pad's pointer
        // stands aside meanwhile (UWGamepadPointer). The modern box is clicked with the pointer.
        Gamepad lOPad = UWInput.Pad;

        if (lOPad != null && Time.frameCount != miYesNoAskedFrame && UWControlScheme.Ui.Policy.PadButtonsAnswerYesNo)
        {
            // A and B as they are bound (PadClick, PadBack: their first binding, cleanup step 7.6 -
            // by their place until then).
            bool lbPadYes = UWInput.PadPressed(UWAct.PadClick, 0, "<Gamepad>/buttonSouth");
            bool lbPadNo = UWBack.Takes(UWBackOwner.YesNo, UWBackKey.PadButton);

            // The answering press clicks nothing more: A is the classic scheme's left button too,
            // and the pad's pointer runs after the question has closed (as the count prompt,
            // 2026-10-22) - it leaves A and the question's B alone while the question was open when
            // the frame began (UWPadOwners; UWGamepad.ConsumePress here until cleanup step 7.8).
            lbYes |= lbPadYes;
            lbNo |= lbPadNo;
        }

        if (lOKeyboard.enterKey.wasPressedThisFrame || lOKeyboard.numpadEnterKey.wasPressedThisFrame)
        {
            lbYes = fQuestion.ShownAnswer;
            lbNo = !fQuestion.ShownAnswer;
        }

        // THE MODERN SCHEME answers with the mouse in its own box (UWModernQuestion, per user
        // 2026-10-04: OK and Cancel, every question there alike; a right click both answered and
        // switched the pointer).
        bool lbByMouse = false;

        if (UWPointer.HasMouse && Time.frameCount != miYesNoAskedFrame && UWControlScheme.Ui.Policy.MouseButtonsAnswerYesNo)
        {
            lbByMouse = UWMouseButtons.RightPressed || UWMouseButtons.LeftPressed;
            lbYes |= UWMouseButtons.RightPressed;
            lbNo |= UWMouseButtons.LeftPressed;
        }

        // Both in one frame answer no (UWYesNoQuestion.DecideAnswer); the line and the pointer
        // come before the asker runs.
        if (!UWYesNoQuestion.DecideAnswer(lbYes, lbNo, out bool lbAnswer))
            return true;

        fFinishYesNo(lbAnswer, lbByMouse);

        return true;
    }

    /// <summary>For the modern scheme's question box (UWModernQuestion): a question is open, and
    /// its text.</summary>
    public bool IsOpen => fQuestion.IsOpen;

    public string Question => fQuestion.Question;

    /// <summary>The modern question box's OK (true) or Cancel (false), clicked with a mouse button; pbByMouse false answers
    /// as a key does (the smoke run, cleanup plan 2 G-f5 D185: a real button down then kept the question's hold).</summary>
    public void AnswerNow(bool pbYes, bool pbByMouse = true)
    {
        if (fQuestion.IsOpen)
            fFinishYesNo(pbYes, pbByMouse);
    }

    /// <summary>pbByMouse: a mouse button answered - the session keeps the input until the buttons are up.</summary>
    private void fFinishYesNo(bool lbYes, bool pbByMouse)
    {
        mbShowing = false;
        EndedFrame = Time.frameCount;

        if (mbYesNoHidCursor)
            UWPointer.IsShown = mbYesNoCursorWasVisible;

        // The answer stays in the log: a cancel shows "No".
        mFShow(fQuestion.PromptTextFor(lbYes));
        mFEnd();

        // Closes the session's question, then hands the answer to the asker.
        fPrompt?.Answer(lbYes, pbByMouse);
    }

    private void fShowYesNoAnswer(bool pbYes)
    {
        fQuestion.ShowAnswer(pbYes);
        mFShow(fQuestion.PromptText);
    }
}
