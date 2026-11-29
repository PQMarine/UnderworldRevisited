using UnityEngine;

/// <summary>
/// A PROMPT HOLDING THE GAME (cleanup plan 2 phase B step 11, cluster 16, 2026-11-29): the second game's count prompt
/// (UWCountAskUw2) and yes/no question (UWGameScreenUw2.AskYesNo) stand the game clock and the scheme's input while they
/// run, as wdialog and wyorn do, and let both go a frame after they end, with the press that answered them. Until then
/// each carried the same hold. The first game's prompts hold the clock through Interaction instead (one hold polled each
/// frame, no input hold); that stays its own.
/// </summary>
public sealed class UWPromptHold
{
    private readonly string msName;

    private bool mbHeld;

    public UWPromptHold(string psName)
    {
        msName = psName;
    }

    /// <summary>The prompt begins: the clock and the input stand under this hold's name.</summary>
    public void Begin()
    {
        mbHeld = true;
        UWGameClock.Hold(msName);

        if (UWControlScheme.Shared != null)
            UWControlScheme.Shared.HoldInput(msName);
    }

    /// <summary>Once a frame, before the prompt's own update: once it is over and its last frame passed, both go.</summary>
    public void ReleaseAfter(bool pbStillOpen, int piEndedFrame)
    {
        if (!mbHeld || pbStillOpen || Time.frameCount <= piEndedFrame)
            return;

        mbHeld = false;
        UWGameClock.Release(msName);

        if (UWControlScheme.Shared != null)
            UWControlScheme.Shared.ReleaseInput(msName);
    }
}
