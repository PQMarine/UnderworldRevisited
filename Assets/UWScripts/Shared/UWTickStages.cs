using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A rule loop of the game tick: its part before a stage's rule (the work of a loop the engine still owns; the gates
    /// and reads of a moved one - true when it goes on to the rule) and after it (the picture of what the rule did, with
    /// the rule's answer).
    /// </summary>
    public interface IUWTickLoop
    {
        bool BeforeRule(UWTickStage stage);

        void AfterRule(UWTickStage stage, bool result);
    }

    /// <summary>
    /// THE LOOPS OF EACH STAGE OF THE GAME TICK (the engine's IUWStagesPort): every rule loop joins its stages as it
    /// starts, and the session's tick (UWGameSession.Tick, LateTick, driven by UWGameTickDriver) asks here, stage by
    /// stage in the recorded order, whether a loop of it runs - one whose Update the engine would call: started, its
    /// object active and itself enabled - and lets each run its part. Several loops of a stage (the flights, the rocks,
    /// the animations) each run their parts, the rule once, in the order they joined.
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Stages): a loop leaves by being destroyed.
    /// </summary>
    public sealed class UWTickStages : IUWStagesPort
    {
        private static readonly int s_stageCount = Enum.GetValues(typeof(UWTickStage)).Length;

        private readonly List<MonoBehaviour>[] _loops = new List<MonoBehaviour>[s_stageCount];

        /// <summary>Per stage, the loops that went on to its rule in the last Before.</summary>
        private readonly List<MonoBehaviour>[] _went = new List<MonoBehaviour>[s_stageCount];

        private readonly List<MonoBehaviour> _snapshot = new List<MonoBehaviour>();

        public UWTickStages()
        {
            for (int stage = 0; stage < s_stageCount; stage++)
            {
                _loops[stage] = new List<MonoBehaviour>();
                _went[stage] = new List<MonoBehaviour>();
            }
        }

        /// <summary>A loop joins its stages (from its Start: the engine calls no Update before it).</summary>
        public void Join(MonoBehaviour loop, params UWTickStage[] stages)
        {
            foreach (UWTickStage stage in stages)
            {
                List<MonoBehaviour> loops = _loops[(int)stage];

                if (!loops.Contains(loop))
                    loops.Add(loop);
            }
        }

        public bool Has(UWTickStage stage)
        {
            List<MonoBehaviour> loops = _loops[(int)stage];

            for (int at = 0; at < loops.Count; at++)
            {
                MonoBehaviour loop = loops[at];

                // A destroyed loop leaves.
                if (loop == null)
                {
                    loops.RemoveAt(at--);

                    continue;
                }

                if (loop.isActiveAndEnabled)
                    return true;
            }

            return false;
        }

        public bool Before(UWTickStage stage)
        {
            List<MonoBehaviour> went = _went[(int)stage];

            went.Clear();
            _snapshot.Clear();
            _snapshot.AddRange(_loops[(int)stage]);

            // A loop an earlier one's part ended or disabled runs no more, as the engine would call its Update no more.
            foreach (MonoBehaviour loop in _snapshot)
            {
                if (loop != null && loop.isActiveAndEnabled && ((IUWTickLoop)loop).BeforeRule(stage))
                    went.Add(loop);
            }

            return went.Count > 0;
        }

        public void After(UWTickStage stage, bool result)
        {
            foreach (MonoBehaviour loop in _went[(int)stage])
            {
                if (loop != null)
                    ((IUWTickLoop)loop).AfterRule(stage, result);
            }
        }
    }
}
