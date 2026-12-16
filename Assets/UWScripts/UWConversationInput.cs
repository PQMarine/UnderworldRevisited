using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE CONVERSATION'S INPUT, BOTH GAMES' (cleanup plan 2 phase B step 11, cluster 17, 2026-11-29): what the first game's
/// UWConversationController and the second game's UWConversationScreenUw2 each carried until then -
///
///   - whether another window has the keys (IsKeyboardTaken: the help's notes, the split box, a count prompt - not the
///     conversation's own typed answer);
///   - a key that counts as "any input" for [MORE] and the holds (not F, the font toggle, nor Tab, the help);
///   - the answers on the d-pad and the stick (UWPadEntryStepper over the rows' rectangles, the modern history scrolled);
///   - an answer chosen by its digit or by a release on its row (IUWConversationChoiceRows; the modern rows take the left
///     button only, UWUiSchemePolicy.ConversationRightClickChooses);
///   - the typed answer (babl_ask, wdialog): the line begun, Enter, Escape (">-") or a release ends it, Backspace edits it,
///     the answers typed since the last menu kept for the scroll (TypedLines).
///
/// WHAT STAYS EACH GAME'S, ON PURPOSE: when a mouse release counts (the first game: not in the frame the conversation
/// opened in, for the typed answer once both buttons were up since it began; the second game: once both buttons were up
/// since the opening - the Talk's own release ended a conversation that only says something), passed in as a function;
/// the pad buttons' gates for [MORE], the holds and the end (MoreTakesPad, EndTakesPad); how many digit keys choose; the
/// rows; and the first game's typed answer waiting for a keyboard (TypingNeedsKeyboard). Drawing stays the hosts'.
/// </summary>
public sealed class UWConversationInput
{
    private readonly UWConversationView mOView;

    private readonly Func<UWFont> mFFont;

    private readonly Action mFDrawTyped;

    private readonly Action<bool> mFTypingChanged;

    private readonly bool mbTypingNeedsKeyboard;

    private UWTextEntry mOEntry;

    private readonly UWPadEntryStepper mOChoiceStepper = new UWPadEntryStepper();

    private readonly List<Rect> mOChoiceRects = new List<Rect>();

    /// <summary>The answers the stepper last saw - new ones snap the pointer onto the first.</summary>
    private string msSteppedChoices;

    /// <summary>wdialog's Escape answer as the scroll shows it.</summary>
    public const string EscapedAnswer = "-";

    /// <param name="pFDrawTyped">Draws the typed line (and the typed lines before it) where the host shows it.</param>
    /// <param name="pFTypingChanged">The host's own flag for the others (UWTextEntryState, UWBack, UWLetterGrid).</param>
    /// <param name="pbTypingNeedsKeyboard">The first game's: the typed answer's entry begins only with a keyboard, and
    /// Backspace and the keys are read only with one.</param>
    public UWConversationInput(UWConversationView pOView, Func<UWFont> pFFont, Action pFDrawTyped, Action<bool> pFTypingChanged,
        bool pbTypingNeedsKeyboard)
    {
        mOView = pOView;
        mFFont = pFFont;
        mFDrawTyped = pFDrawTyped;
        mFTypingChanged = pFTypingChanged;
        mbTypingNeedsKeyboard = pbTypingNeedsKeyboard;
    }

    /// <summary>The answer is being typed (babl_ask).</summary>
    public bool IsTyping { get; private set; }

    /// <summary>The answers typed since the last menu, ">answer" or ">-" for Escape: they stay in the scroll until the next
    /// answers (the hosts clear them there).</summary>
    public List<string> TypedLines { get; } = new List<string>();

    /// <summary>While the help has the keyboard (typing in its notes, reading the manual), or anything else takes typed
    /// keys - the modern split box, the bags' menu, a count prompt (UWControls.IsTextEntryActive) - the conversation hears
    /// no key: a digit typed there must not choose an answer (per user, 2026-10-14 and 2026-11-22). Its own typed answer
    /// is the one entry it keeps.</summary>
    public bool IsKeyboardTaken => UWHelpWindow.BlocksGameKeys || (UWControls.IsTextEntryActive && !IsTyping);

    /// <summary>A key for "any input" ([MORE], the holds, the end): not while the keys are taken, and not F (the font
    /// toggle) or Tab (the help), which would page [MORE] or end the hold along with what they do.</summary>
    public bool AnyKeyPressed
    {
        get
        {
            Keyboard lOKeyboard = UWInput.Keyboard;

            return lOKeyboard != null && !IsKeyboardTaken && UWTextEntry.AnyKeyPressed
                && !lOKeyboard.fKey.wasPressedThisFrame && !lOKeyboard.tabKey.wasPressedThisFrame;
        }
    }

    /// <summary>
    /// "ANY INPUT" ([MORE], the holds, the end), BOTH GAMES' SHELL (cleanup plan 2 phase F step F-d1): a key
    /// (AnyKeyPressed), else the host's mouse release (pFReleased: the first game's not in the opening frame, the second
    /// game's once both buttons were up since the opening), else a pad button while the host's gate is open (pbPadOpen:
    /// the first game's fPadAnyInputOpen, the second game's MoreTakesPad or EndTakesPad). In that order, as the second
    /// game asked them until then; the first game asked the pad before the mouse, both of which only read this frame's
    /// presses, so its answer is the same.
    /// </summary>
    public bool AnyInput(Func<bool> pFReleased, bool pbPadOpen)
    {
        if (AnyKeyPressed)
            return true;

        if (pFReleased != null && pFReleased())
            return true;

        return pbPadOpen && UWGamepad.AnyPressed(false);
    }

    /// <summary>A conversation begins: the typed lines go.</summary>
    public void Opened()
    {
        TypedLines.Clear();
    }

    // ------------------------------------------------- The answers

    /// <summary>
    /// THE ANSWERS ON THE D-PAD AND THE LEFT STICK (per user, 2026-10-08; the second game 2026-11-25): they put the pointer
    /// onto the next answer, A (the pad's click) chooses it; a new set of answers snaps it onto the first while the pad is
    /// in use. pORows null: nothing (the modern rows not up); pOHistory the modern history the stick scrolls, else empty.
    /// </summary>
    public void StepChoicesByPad(UWConversationSession pOSession, IUWConversationChoiceRows pORows, Rect pOHistory)
    {
        // A thing's menu in the bags beside the conversation has the d-pad for its entries (per user 2026-11-26).
        if (UWModernBags.IsMenuOpen || UWModernBags.IsSplitting)
            return;

        if (pOSession == null || pOSession.Choices.Count == 0)
        {
            msSteppedChoices = null;
            return;
        }

        if (pORows == null)
            return;

        pORows.GetChoiceRects(mOChoiceRects);

        if (mOChoiceRects.Count == 0)
            return;

        string lsChoices = pOSession.Choices.Count + "|" + pOSession.Choices[0];

        if (lsChoices != msSteppedChoices)
        {
            msSteppedChoices = lsChoices;
            mOChoiceStepper.Opened();
        }

        mOChoiceStepper.Update(mOChoiceRects, pOHistory);
    }

    /// <summary>The answer chosen this frame, 1 for the first, 0 for none: its digit key (the first piKeys answers), or a
    /// release (pfReleased, the host's rule, asked only when no digit chose) on its row - the modern rows take the left
    /// button only.</summary>
    public int ReadChoice(UWConversationSession pOSession, int piKeys, Func<bool> pfReleased, IUWConversationChoiceRows pORows)
    {
        Keyboard lOKeyboard = UWInput.Keyboard;

        if (lOKeyboard != null && !IsKeyboardTaken)
        {
            for (int liAt = 0; liAt < pOSession.Choices.Count && liAt < piKeys; liAt++)
            {
                if (lOKeyboard[Key.Digit1 + liAt].wasPressedThisFrame)
                    return liAt + 1;
            }
        }

        if (!pfReleased())
            return 0;

        if (!UWControlScheme.Ui.Policy.ConversationRightClickChooses && !UWMouseButtons.LeftReleased)
            return 0;

        return pORows != null ? pORows.ChoiceAt(UWPointer.Position) : 0;
    }

    // ------------------------------------------------- The typed answer (babl_ask)

    /// <summary>The typed line begins when it has not: true in the frame it began (the first game starts its release rule
    /// over then).</summary>
    public bool BeginTyping()
    {
        if (IsTyping)
            return false;

        IsTyping = true;
        mFTypingChanged?.Invoke(true);
        mOView.BeginTyping();

        if (!mbTypingNeedsKeyboard || UWInput.HasKeyboard)
            fEntry().Begin();

        mFDrawTyped?.Invoke();

        return true;
    }

    /// <summary>
    /// The typed line's frame (after BeginTyping): Enter, Escape (through the back chain, so the pad's B ends it too) or a
    /// release (pfReleased, the host's rule) ends it - the line stays in TypedLines, Escape's as ">-" - and the answer comes
    /// back (empty on Escape); null while it goes on. Backspace edits it; where no text events arrive (Linux), the keys
    /// themselves are read (UWTypedKeys). Nothing while another window has the keys.
    /// </summary>
    public string UpdateTyping(Func<bool> pfReleased)
    {
        if (IsKeyboardTaken)
            return null;

        bool lbEscape = UWBack.Takes(UWBackOwner.ConversationAnswer);

        if (UWTextEntry.EnterPressed || lbEscape || pfReleased())
        {
            string lsAnswer = lbEscape ? string.Empty : mOView.TypedAnswer;

            TypedLines.Add(UWConversationLayout.TypedAnswerPrompt + (lbEscape ? EscapedAnswer : lsAnswer));
            EndTyping();

            return lsAnswer;
        }

        if (mbTypingNeedsKeyboard && !UWInput.HasKeyboard)
            return null;

        if (UWTextEntry.BackspacePressed && mOView.Backspace())
            mFDrawTyped?.Invoke();

        fEntry().ReadKeys();

        return null;
    }

    /// <summary>The typed line ends without an answer (the conversation closes, the answers came back).</summary>
    public void EndTyping()
    {
        IsTyping = false;
        mFTypingChanged?.Invoke(false);
        mOView.EndTyping();
        fEntry().End();
    }

    private UWTextEntry fEntry()
    {
        if (mOEntry == null)
            mOEntry = new UWTextEntry(fOnTyped);

        return mOEntry;
    }

    private void fOnTyped(char pcChar)
    {
        if (IsTyping && !IsKeyboardTaken && mOView.TryType(pcChar, mFFont()))
            mFDrawTyped?.Invoke();
    }
}
