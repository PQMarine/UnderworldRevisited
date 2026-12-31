using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The frame tick of the mobile objects (seg034_2F89_406 and ProcessMobileObjects, spec
    /// 1.1-1.2): once per frame the level's creature clock (UWGameSession.CritterClock) advances by the
    /// frame's PIT ticks - the session clock's (UWSessionClock.FrameTicks: measured once as the frame begins, none for a
    /// frame that began held or in a conversation) - halved under the player's Speed enchantment,
    /// and then every creature runs as many updates as it is due (UWCritter.RunDueUpdates), and
    /// after them the flying objects (UWMobileWorld.RunDue).
    ///
    /// FREEZE TIME: the frame's units are
    /// consumed but ProcessMobileObjects is not called (115082), so the world clock C4 stands
    /// still and everything resumes in step when the freeze ends.
    ///
    /// THE EASY MOVE (seg034_2F89_334, 114747-114800): every step and turn of the arrows under the
    /// compass gives the world 64 ticks, four units, halved under Speed as in the frame
    /// (StepWorld); the real time between the steps counts on top, as in the original.
    ///
    /// A conversation is a modal loop in the original: nothing moves meanwhile, so the walk is
    /// skipped there too (the clock hold already stops the frame time).
    ///
    /// It also advances the session's world scheduler (UWWorldScheduler) once per
    /// frame, after the walk. The first game's victory check is a stage of its own
    /// (UWGameSession.StepVictory).
    ///
    /// Attached to the level object (UWFrontEndUw1.BeforeWorld, UWWorldViewUw2).
    /// </summary>
    public class UWCritterDriver : UWSceneBehaviour, IUWTickLoop
    {
        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.Creatures);
        }

        /// <summary>
        /// THE CREATURES' STAGE OF THE GAME TICK: the session runs the creatures' step (a
        /// conversation opened since the frame began holds them, UWClockHolds.IsTalking), then the world's scheduler on the
        /// session clock's ticks. The first game's check_victory is its own stage.
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return true;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool worldRuns)
        {
        }

    }
}
