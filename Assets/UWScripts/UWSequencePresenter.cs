using System;
using UWDataImport.UWData;

/// <summary>
/// THE SEQUENCE'S PICTURE (cleanup plan 2, phase G step G-f4c-1, D180 (a), 2026-12-20): the session's sequence
/// (UWSessionSequence) shown by the scene's cutscene player. The player's own end (the last frame, Escape) ends the
/// session's sequence, and the session's end (the trace's script after its frames) ends the picture through Finish, so
/// what waits for it goes on the same way either way. Without a player the sequence ends at once, as the seats did.
/// </summary>
public static class UWSequencePresenter
{
    /// <summary>The session's sequence begins with pfThen at its end and is shown; true while it plays.</summary>
    public static bool Play(int piCutscene, Action pfThen)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null)
        {
            pfThen?.Invoke();

            return false;
        }

        lOSession.Sequence.Play(piCutscene, pfThen);

        return Show(lOSession, piCutscene);
    }

    /// <summary>The session's sequence begun last is shown; true while it plays.</summary>
    public static bool Show(UWGameSession pOSession, int piCutscene)
    {
        if (pOSession == null)
            return false;

        UWSessionSequence lOSequence = pOSession.Sequence;
        int liSerial = lOSequence.Serial;
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer == null)
        {
            lOSequence.End();

            return false;
        }

        Action<int> lfEnded = null;

        lfEnded = piEnded =>
        {
            if (piEnded != liSerial)
                return;

            lOSequence.Ended -= lfEnded;

            if (lOPlayer != null && lOPlayer.IsPlaying && lOPlayer.Cutscene == piCutscene)
                lOPlayer.Finish();
        };

        lOSequence.Ended += lfEnded;

        // The player calls back at once when the sequence does not start: it ends on the session then too.
        lOPlayer.PlayCutscene(piCutscene, () =>
        {
            if (lOSequence.IsPlaying && lOSequence.Serial == liSerial)
                lOSequence.End();
        });

        return lOSequence.IsPlaying && lOSequence.Serial == liSerial;
    }
}
