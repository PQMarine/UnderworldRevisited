using System;
using UnityEngine;

/// <summary>
/// AskHowMany IN THE SECOND GAME (uw2 inv/INVPANEL.C:436, per user 2026-10-31: stacks could not be split): the
/// first game's prompt (UWCountPrompt) with its line where the host puts it. The count taken goes to what asked;
/// Escape takes nothing. THE QUESTION IS THE SESSION'S since cleanup plan 2 G-f3e-4b (UWSessionPrompt.AskCount,
/// D174 (b)): the game and the input stand under it, as for the first game; this kept its own hold ("uw2 count",
/// UWPromptHold) until then.
/// </summary>
public sealed class UWCountAskUw2
{
    private readonly UWCountPrompt mOPrompt;

    /// <summary>The frame the prompt ended: the click that answered it does nothing else.</summary>
    private int miEndedFrame = -1;

    public UWCountAskUw2(Action<string> pFShow, Action pFEnd)
    {
        mOPrompt = new UWCountPrompt(pFShow, pFEnd);
    }

    public bool IsAsking => mOPrompt.IsAsking;

    /// <summary>The smoke run's answer (UWCountPrompt.ScriptAnswer).</summary>
    internal void ScriptAnswer(int piCount)
    {
        mOPrompt.ScriptAnswer(piCount);
    }

    /// <summary>The prompt runs, or ended in this very frame.</summary>
    public bool IsBusy => mOPrompt.IsAsking || miEndedFrame == Time.frameCount;

    /// <summary>Asks the session's count; pFTaken gets a count taken (a cancelled line answers nothing). False when a
    /// question stands already.</summary>
    public bool Begin(int piMaximum, Action<int> pFTaken)
    {
        return mOPrompt.Begin(piMaximum, piTaken =>
        {
            if (piTaken > 0)
                pFTaken?.Invoke(piTaken);
        });
    }

    /// <summary>Once a frame.</summary>
    public void Update()
    {
        if (!mOPrompt.IsAsking)
            return;

        UWCountPrompt.Outcome leOutcome = mOPrompt.Update();

        if (leOutcome == UWCountPrompt.Outcome.Running)
            return;

        miEndedFrame = Time.frameCount;
        UWPointer.IsShown = true;
    }
}
