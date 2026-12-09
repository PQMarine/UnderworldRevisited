using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// THE ORDER THE RULE LOOPS RUN IN, RECORDED (cleanup plan 2, phase E step E0, 2026-12-04): the loops that run rules
/// are spread over some twenty Update and LateUpdate methods, and those without an execution order run in whatever
/// order the engine gives them. Phase E step E4 gathers them into one game tick in exactly this order first
/// (decision D19), so the smoke run records it: each rule loop marks itself at its first line, and over the run
/// every pair of loops seen in one frame is counted - which came first, how often. If no pair was ever seen both ways
/// round, the frames agree on ONE order and it is reported; else the pairs that disagree are.
///
/// Outside a recording a mark is one test of a flag. Since step E4-11 (2026-12-07) the session's tick marks its stages
/// (UWGameSession.MarkStage through UWProgramRun.StageMarked, in the recorded order), the presentation's late loops their
/// own.
/// </summary>
public static class UWFrameOrder
{
    public static bool Recording { get; private set; }

    private static readonly List<string> msNames = new List<string>();

    private static readonly Dictionary<string, int> msIds = new Dictionary<string, int>();

    /// <summary>The loops of the frame being recorded, each once, in the order of their first mark.</summary>
    private static readonly List<int> msFrame = new List<int>();

    /// <summary>[a, b]: the frames in which a ran before b.</summary>
    private static int[,] msBefore = new int[0, 0];

    /// <summary>The frames a loop ran in.</summary>
    private static readonly List<int> msSeen = new List<int>();

    private static int miFrame = -1;

    private static int miFrames;

    public static void Begin()
    {
        msNames.Clear();
        msIds.Clear();
        msFrame.Clear();
        msSeen.Clear();
        msBefore = new int[0, 0];
        miFrame = -1;
        miFrames = 0;
        Recording = true;
    }

    /// <summary>A rule loop's first line: "Class.Method".</summary>
    public static void Mark(string psLoop)
    {
        if (!Recording)
            return;

        int liNow = Time.frameCount;

        if (liNow != miFrame)
        {
            fCloseFrame();
            miFrame = liNow;
        }

        if (!msIds.TryGetValue(psLoop, out int liId))
        {
            liId = msNames.Count;
            msNames.Add(psLoop);
            msIds[psLoop] = liId;
            msSeen.Add(0);

            int[,] lOGrown = new int[msNames.Count, msNames.Count];

            for (int liA = 0; liA < liId; liA++)
                for (int liB = 0; liB < liId; liB++)
                    lOGrown[liA, liB] = msBefore[liA, liB];

            msBefore = lOGrown;
        }

        if (!msFrame.Contains(liId))
            msFrame.Add(liId);
    }

    private static void fCloseFrame()
    {
        if (msFrame.Count == 0)
            return;

        miFrames++;

        for (int liA = 0; liA < msFrame.Count; liA++)
        {
            msSeen[msFrame[liA]]++;

            for (int liB = liA + 1; liB < msFrame.Count; liB++)
                msBefore[msFrame[liA], msFrame[liB]]++;
        }

        msFrame.Clear();
    }

    /// <summary>
    /// Ends the recording. pbOneOrder: no two loops were ever seen both ways round. The text is then the order (a loop
    /// before every loop it was seen before; two loops never seen in one frame stand as they were first met), each with
    /// the number of frames it ran in; else the pairs that disagree with their counts.
    /// </summary>
    public static string End(out bool pbOneOrder, out int piFrames)
    {
        fCloseFrame();
        Recording = false;
        piFrames = miFrames;

        int liCount = msNames.Count;
        StringBuilder lOText = new StringBuilder();

        pbOneOrder = true;

        for (int liA = 0; liA < liCount; liA++)
        {
            for (int liB = liA + 1; liB < liCount; liB++)
            {
                if (msBefore[liA, liB] == 0 || msBefore[liB, liA] == 0)
                    continue;

                pbOneOrder = false;

                if (lOText.Length > 0)
                    lOText.Append("; ");

                lOText.Append(msNames[liA]).Append(" before ").Append(msNames[liB]).Append(" in ").Append(msBefore[liA, liB])
                    .Append(" frames, after it in ").Append(msBefore[liB, liA]);
            }
        }

        if (!pbOneOrder)
            return lOText.ToString();

        // One order: again and again the first loop met that no loop left stands before.
        List<int> lOLeft = new List<int>();

        for (int liId = 0; liId < liCount; liId++)
            lOLeft.Add(liId);

        while (lOLeft.Count > 0)
        {
            int liNext = -1;

            foreach (int liCandidate in lOLeft)
            {
                bool lbFree = true;

                foreach (int liOther in lOLeft)
                {
                    if (liOther != liCandidate && msBefore[liOther, liCandidate] > 0)
                    {
                        lbFree = false;

                        break;
                    }
                }

                if (lbFree)
                {
                    liNext = liCandidate;

                    break;
                }
            }

            // A ring through three or more loops, none of its pairs seen both ways: told, not sorted.
            if (liNext < 0)
            {
                pbOneOrder = false;

                return "the loops' order makes a ring without a pair seen both ways round";
            }

            lOLeft.Remove(liNext);

            if (lOText.Length > 0)
                lOText.Append(", ");

            lOText.Append(msNames[liNext]).Append(" (").Append(msSeen[liNext]).Append(')');
        }

        return lOText.ToString();
    }
}
