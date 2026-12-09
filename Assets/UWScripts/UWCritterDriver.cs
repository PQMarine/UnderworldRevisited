using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The frame tick of the mobile objects (seg034_2F89_406 and ProcessMobileObjects, spec
/// 1.1-1.2): once per frame the level's creature clock (UWScene.CritterClock) advances by the
/// frame's PIT ticks - the session clock's (UWSessionClock.FrameTicks, since phase E step E1a,
/// 2026-12-04: measured once as the frame begins, none for a frame that began held or in a
/// conversation; until then this class converted the scaled frame time itself, with a fraction
/// of its own) - halved under the player's Speed enchantment,
/// and then every creature runs as many updates as it is due (UWCritter.RunDueUpdates), and
/// after them the flying objects (UWMotionHost.RunDue).
///
/// FREEZE TIME (since stage 2 of the motion rework, 2026-10-05): the frame's units are
/// consumed but ProcessMobileObjects is not called (115082), so the world clock C4 stands
/// still and everything resumes in step when the freeze ends. Until then our clock went on
/// and only the walk was skipped: after the spell the creatures that had been passed ran a
/// burst of updates and the rest waited for the wrap, up to a second.
///
/// THE EASY MOVE (seg034_2F89_334, 114747-114800): every step and turn of the arrows under the
/// compass gives the world 64 ticks, four units, halved under Speed as in the frame
/// (StepWorld); the real time between the steps counts on top, as in the original.
///
/// A conversation is a modal loop in the original: nothing moves meanwhile, so the walk is
/// skipped there too (the clock hold already stops the frame time).
///
/// SINCE 2026-10-17 it also advances the session's world scheduler (UWWorldScheduler) once per
/// frame, after the walk; since 2026-10-18 it then runs the victory check (UWEndgame.CheckVictory).
///
/// Attached to the level object (UWLevelLoader.Start).
/// </summary>
public class UWCritterDriver : MonoBehaviour, IUWTickLoop
{
    public static UWCritterDriver Instance { get; private set; }

    /// <summary>Whether the player's Speed enchantment halved the world's slot advances this
    /// frame (114998-115008). UWCritter reads it for the picture's interpolation time. The session's since step E4-4
    /// (UWGameSession.PlayerHasSpeed, set as its creatures' step begins, before the creatures and flights read it).</summary>
    public static bool PlayerHasSpeed => UWGameSession.Current.PlayerHasSpeed;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Creatures);
    }

    /// <summary>
    /// THE CREATURES' STAGE OF THE GAME TICK (phase E step E4-11): the session runs the creatures' step (E4-4; a
    /// conversation opened since the frame began holds them, UWEngineTickHost.IsTalking), then the world's scheduler on the
    /// session clock's ticks (E4-5). The first game's check_victory was part of it until E4b-8 (its own stage since).
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbWorldRuns)
    {
    }

}
