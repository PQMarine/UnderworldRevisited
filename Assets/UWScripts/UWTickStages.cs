using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// A rule loop of the game tick (cleanup plan 2, phase E step E4-11): its part before a stage's rule (the work of a loop
/// the engine still owns; the gates and reads of a moved one - true when it goes on to the rule) and after it (the
/// picture of what the rule did, with the rule's answer).
/// </summary>
public interface IUWTickLoop
{
    bool BeforeRule(UWTickStage peStage);

    void AfterRule(UWTickStage peStage, bool pbResult);
}

/// <summary>
/// THE LOOPS OF EACH STAGE OF THE GAME TICK (phase E step E4-11, 2026-12-07; the engine's IUWTickStages): every rule loop
/// joins its stages as it starts, and the session's tick (UWGameSession.Tick, LateTick, driven by UWGameTickDriver) asks
/// here, stage by stage in the recorded order, whether a loop of it runs - one whose Update the engine would call: started,
/// its object active and itself enabled - and lets each run its part. Several loops of a stage (the flights, the rocks, the
/// animations) each run their parts, the rule once, in the order they joined (D27).
/// </summary>
public sealed class UWTickStages : IUWTickStages
{
    private static readonly int StageCount = Enum.GetValues(typeof(UWTickStage)).Length;

    // After StageCount: the static fields are set in their order.
    public static readonly UWTickStages Instance = new UWTickStages();

    private readonly List<MonoBehaviour>[] mOLoops = new List<MonoBehaviour>[StageCount];

    /// <summary>Per stage, the loops that went on to its rule in the last Before.</summary>
    private readonly List<MonoBehaviour>[] mOWent = new List<MonoBehaviour>[StageCount];

    private readonly List<MonoBehaviour> mOSnapshot = new List<MonoBehaviour>();

    private UWTickStages()
    {
        for (int liStage = 0; liStage < StageCount; liStage++)
        {
            mOLoops[liStage] = new List<MonoBehaviour>();
            mOWent[liStage] = new List<MonoBehaviour>();
        }
    }

    /// <summary>A loop joins its stages (from its Start: the engine calls no Update before it).</summary>
    public static void Join(MonoBehaviour pOLoop, params UWTickStage[] paStages)
    {
        foreach (UWTickStage leStage in paStages)
        {
            List<MonoBehaviour> lOLoops = Instance.mOLoops[(int)leStage];

            if (!lOLoops.Contains(pOLoop))
                lOLoops.Add(pOLoop);
        }
    }

    public bool Has(UWTickStage peStage)
    {
        List<MonoBehaviour> lOLoops = mOLoops[(int)peStage];

        for (int liAt = 0; liAt < lOLoops.Count; liAt++)
        {
            MonoBehaviour lOLoop = lOLoops[liAt];

            // A destroyed loop leaves.
            if (lOLoop == null)
            {
                lOLoops.RemoveAt(liAt--);

                continue;
            }

            if (lOLoop.isActiveAndEnabled)
                return true;
        }

        return false;
    }

    public bool Before(UWTickStage peStage)
    {
        List<MonoBehaviour> lOWent = mOWent[(int)peStage];

        lOWent.Clear();
        mOSnapshot.Clear();
        mOSnapshot.AddRange(mOLoops[(int)peStage]);

        // A loop an earlier one's part ended or disabled runs no more, as the engine would call its Update no more.
        foreach (MonoBehaviour lOLoop in mOSnapshot)
        {
            if (lOLoop != null && lOLoop.isActiveAndEnabled && ((IUWTickLoop)lOLoop).BeforeRule(peStage))
                lOWent.Add(lOLoop);
        }

        return lOWent.Count > 0;
    }

    public void After(UWTickStage peStage, bool pbResult)
    {
        foreach (MonoBehaviour lOLoop in mOWent[(int)peStage])
        {
            if (lOLoop != null)
                ((IUWTickLoop)lOLoop).AfterRule(peStage, pbResult);
        }
    }
}
