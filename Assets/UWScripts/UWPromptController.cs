using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE PROMPTS OF THE MESSAGE SCROLL (cleanup step 5.13, 2026-10-22: out of Interaction, which keeps
/// the public surface and forwards): the yes/no question on the engine-free UWYesNoQuestion - the
/// anvil's repair, the trap found on a look - and the shrine's mantra on UWTextEntry, with the
/// modal hold of a typed input. Both read their
/// keys, mouse and pad here; Interaction ticks them in its Update's order (both before every modal
/// gate: the session's question holds the input, G-f3e-4b). The modern scheme's box (UWModernQuestion)
/// answers both through Interaction. Both questions are the session's (UWSessionPrompt): this shows them.
/// </summary>
public sealed class UWPromptController
{
    private readonly Interaction mOInteraction;

    public UWPromptController(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    // ------------------------------------------------- Shrine

    /// <summary>The session's question, null without a session.</summary>
    private static UWSessionPrompt fPrompt => UWGameSession.Current != null ? UWGameSession.Current.Prompt : null;

    /// <summary>Whether a mantra is currently being typed - then the letters belong to the
    /// shrine, not to the key commands (see UWGameUI, key F). The session's text question
    /// (UWSessionPrompt.AskText, asked by UWSessionUse.AskMantra; G-f3e-4b).</summary>
    public bool IsChanting => fPrompt != null && fPrompt.IsTyping;

    /// <summary>The session's text is on this line (its typing begun, its hold set).</summary>
    private bool mbShowing;

    /// <summary>
    /// THE SHRINE ASKS FOR THE MANTRA (the session's text question since G-f3e-4b: its text, the
    /// ten letters, the chant after the answer and the game's stand). Typing works as for a map
    /// note - the characters come via onTextInput, backspace and enter are handled here.
    ///
    /// AS THE ORIGINAL'S INPUT LINE (ProcessTypedInput_seg043_37F0_A5E, read 2026-09-26; per
    /// user on the original the same day: the pointer is gone and a mouse button ends it):
    /// the input holds everything - the pointer is hidden, the world stands still and no
    /// click reaches the game - and it ends on Enter, Escape or any mouse button. A mouse
    /// button takes the typed text as Enter does (the shrine does not look at how it ended);
    /// Escape puts "-" behind the prompt and chants the empty text, which is "That is not a
    /// mantra.". The session keeps the input until a button that ended it is up.
    /// </summary>
    private void fShow()
    {
        mbShowing = true;

        fMantraEntry().Begin();

        fHoldForTypedInput(true);
        fSetMantraLine(fPrompt.TextPrompt);
    }

    /// <summary>
    /// The running line "Chant the mantra: ..." in the message scroll - the CLASSIC scheme's only:
    /// the modern scheme shows the prompt and the typed text in its box (UWModernQuestion), and
    /// the line stood in its message log as well, up to 0.8.4 (per user, 2026-10-22: only the box).
    /// With no line written, nothing is left to drop or end there.
    /// </summary>
    private void fSetMantraLine(string psLine)
    {
        if (UWControlScheme.Ui.Policy.MantraLineInScroll)
            mOInteraction.SetPromptMessage(psLine);
    }

    /// <summary>The modal hold of a typed input (UWControlScheme.HoldUiModal): the scheme's
    /// pointer and the world while the text is typed.</summary>
    private const string TypedInputHold = "typed input";

    private void fHoldForTypedInput(bool pbHold)
    {
        UWControlScheme lOScheme = UWScene.ControlScheme;

        if (lOScheme != null)
            lOScheme.SetUiModal(TypedInputHold, pbHold);

        // The modern scheme's box shows the pointer (UWModernQuestion) - hidden here it stayed
        // invisible under it (as with the yes/no questions).
        if (UWControlScheme.Ui.Policy.PromptHidesPointer)
            UWPointer.IsShown = !pbHold;
    }

    /// <summary>For the modern scheme's mantra box (UWModernQuestion): the typed text so far.</summary>
    public string MantraText => fPrompt != null ? fPrompt.Text : string.Empty;

    /// <summary>The mantra box's OK (as Enter) or Cancel (as Escape), clicked with a mouse button.</summary>
    public void FinishMantra(bool pbCancel)
    {
        if (IsChanting)
            fFinishMantra(pbCancel, true);
    }

    /// <summary>The mantra's typing (UWTextEntry since 2026-10-19: the text events, the keys
    /// where none arrive, one filter).</summary>
    private UWTextEntry mOMantraEntry;

    private UWTextEntry fMantraEntry()
    {
        if (mOMantraEntry == null)
            mOMantraEntry = new UWTextEntry(fOnMantraInput);

        return mOMantraEntry;
    }

    private void fOnMantraInput(char pcCharacter)
    {
        if (!IsChanting)
            return;

        fPrompt.Type(pcCharacter);
        fSetMantraLine(fPrompt.TextPrompt + fPrompt.Text);
    }

    /// <summary>The mantra's keys and mouse, once a frame: true while the mantra is typed - then
    /// nothing else of the world's input runs (Interaction.Update).</summary>
    public bool UpdateMantra()
    {
        if (!IsChanting)
        {
            // Answered elsewhere, or the session went: the line's typing ends here.
            if (mbShowing)
                fEndShowing();

            return false;
        }

        // The shrine asked (UWSessionUse.AskMantra): the question comes onto the line now.
        if (!mbShowing)
            fShow();

        Keyboard lOKeyboard = UWInput.Keyboard;

        if (lOKeyboard == null)
            return true;

        if (UWTextEntry.BackspacePressed && fPrompt.Text.Length > 0)
        {
            fPrompt.Backspace();

            fSetMantraLine(fPrompt.TextPrompt + fPrompt.Text);
        }

        // Where no text events arrive (Linux), the keys themselves (UWTypedKeys).
        fMantraEntry().ReadKeys();

        // Read straight from the mouse: UWMouseButtons is blocked for the game meanwhile.
        // The modern scheme's box takes the mouse: OK and Cancel (UWModernQuestion).
        bool lbByMouse = UWControlScheme.Ui.Policy.MouseButtonEndsMantra && UWPointer.HasMouse && (UWPointer.LeftPressed
            || UWPointer.RightPressed || UWPointer.MiddlePressed);

        bool lbDone = UWTextEntry.EnterPressed || lbByMouse;

        bool lbCancel = !lbDone && UWBack.Takes(UWBackOwner.Mantra);

        if (!lbDone && !lbCancel)
            return true;

        fFinishMantra(lbCancel, lbByMouse);

        return true;
    }

    private void fEndShowing()
    {
        mbShowing = false;
        fMantraEntry().End();
        fHoldForTypedInput(false);
    }

    private void fFinishMantra(bool lbCancel, bool lbByMouse)
    {
        UWSessionPrompt lOPrompt = fPrompt;

        // THE MODERN SCHEME: cancelling (Cancel, the right button, Escape) leaves no trace -
        // nothing is chanted (per user, 2026-10-04; since 2026-10-22 its messages never held
        // the line, fSetMantraLine); the classic scheme keeps the original's dash and "That is
        // not a mantra."
        if (lbCancel && !UWControlScheme.Ui.Policy.CancelledMantraChantsDash)
        {
            fEndShowing();
            lOPrompt.DropText(lbByMouse);

            return;
        }

        // Escape: the original writes a dash for the answer and chants the empty text.
        if (lbCancel)
            fSetMantraLine(lOPrompt.TextPrompt + "-");

        mOInteraction.EndPromptMessage();
        fEndShowing();

        // The chant follows the answer (the session hands the text to the shrine's seat, UWUseSceneUw1.Chant).
        lOPrompt.AnswerText(lbCancel, lbByMouse);
    }

    // ------------------------------------------------- Yes/no questions

    /// <summary>
    /// A YES/NO QUESTION IN THE MESSAGE SCROLL - repairing and the trap found on a look ask the
    /// same way (per user from the original, 2026-09-17 on repairing, 2026-09-30: "it must work
    /// exactly like there" for the trap): the pointer disappears while the question stands;
    /// "Yes" is preset; Y (and J) and N only switch the shown answer, Enter confirms it, Escape
    /// answers no; a RIGHT click confirms "Yes", a LEFT click turns it into "No" and cancels -
    /// in the modern scheme a box with OK and Cancel takes the mouse (UWModernQuestion).
    /// Not in the frame the question was asked, whose click chose the item.
    ///
    /// The question, the shown answer, the both-in-one-frame rule, the asker's callback and the
    /// game's stand are the session's (UWSessionPrompt, G-f3e-4a); the keys, buttons and pad
    /// presses that mean yes or no, the asked frame and the hidden pointer are read and kept here.
    /// </summary>
    private UWYesNoPrompt mOYesNo;

    /// <summary>The scroll's prompt line of the first game (Interaction.SetPromptMessage, EndPromptMessage).</summary>
    private UWYesNoPrompt fYesNo => mOYesNo ?? (mOYesNo = new UWYesNoPrompt(mOInteraction.SetPromptMessage, mOInteraction.EndPromptMessage));

    public void AskYesNo(string psQuestion, System.Action<bool> pOAnswered)
    {
        fYesNo.Ask(psQuestion, pOAnswered);
    }

    /// <summary>Returns true while the question is running; the rest of the flow is paused
    /// then.</summary>
    public bool UpdateYesNo()
    {
        return fYesNo.Update();
    }

    /// <summary>For the modern scheme's question box (UWModernQuestion): a question is open, and
    /// its text.</summary>
    public bool IsAskingYesNo => fYesNo.IsOpen;

    public string YesNoQuestion => fYesNo.Question;

    /// <summary>The modern question box's OK (true) or Cancel (false).</summary>
    public void AnswerYesNo(bool pbYes, bool pbByMouse = true)
    {
        fYesNo.AnswerNow(pbYes, pbByMouse);
    }
}
