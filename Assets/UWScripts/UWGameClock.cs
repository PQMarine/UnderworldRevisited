using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The one owner of Time.timeScale. Until 2026-09-18 it was written at twenty places in eight
/// files: every screen set it to zero when it opened and to one when it closed, two of them
/// remembered "what it was before" so as not to trample another pause, and UWLevelLoader.Start
/// had to force it back to one because whoever left it at zero before a scene rebuild froze
/// the new scene (per user, 2026-09-11).
///
/// Every pause is a named hold. SINCE G-d1 (cleanup plan 2, 2026-12-18, D126 (a)) THE SET IS THE
/// CORE'S (UWClockHolds): this class forwards every Hold and Release there and lets the engine's
/// time scale follow - the world's pictures stand while the set holds. A scene start releases all
/// holds at once: the statics survive the scene reload, the screens that held them do not. The
/// screens run on the unscaled clock, as before.
/// </summary>
public static class UWGameClock
{
    public const string PagingHold = UWClockHolds.PagingHold;

    public const string OptionsHold = UWClockHolds.OptionsHold;

    public const string MainMenuHold = UWClockHolds.MainMenuHold;

    public const string CharacterCreationHold = UWClockHolds.CharacterCreationHold;

    public const string DeathHold = UWClockHolds.DeathHold;

    public const string VictoryHold = UWClockHolds.VictoryHold;

    public const string ConversationHold = UWClockHolds.ConversationHold;

    public const string NoWorldHold = UWClockHolds.NoWorldHold;

    public const string MapHold = UWClockHolds.MapHold;

    public const string TravelHold = UWClockHolds.TravelHold;

    public const string NightHold = UWClockHolds.NightHold;

    public static bool IsHeld => UWClockHolds.IsHeld;

    /// <summary>Whether this hold stands (the smoke run asks for a prompt's own hold).</summary>
    internal static bool IsHeldBy(string psReason)
    {
        return UWClockHolds.IsHeldBy(psReason);
    }

    /// <summary>Whether this hold and no other stands (the night's black lets a move it carries go on, UWLevelLoader).</summary>
    public static bool IsHeldOnlyBy(string psReason)
    {
        return UWClockHolds.IsHeldOnlyBy(psReason);
    }

    /// <summary>The holds standing, for a report.</summary>
    internal static string HoldsText => UWClockHolds.HoldsText;

    /// <summary>UWClockHolds.IsOutsideTheWorld.</summary>
    public static bool IsOutsideTheWorld => UWClockHolds.IsOutsideTheWorld;

    public static void Hold(string psReason)
    {
        UWClockHolds.Hold(psReason);
    }

    public static void Release(string psReason)
    {
        UWClockHolds.Release(psReason);
    }

    /// <summary>A fresh start: the scene is rebuilt or a game begins, nothing from before
    /// may keep the world frozen.</summary>
    public static void ReleaseAll()
    {
        UWClockHolds.ReleaseAll();
    }

    /// <summary>The time scale follows every hold, also the core's own (the session's black holds the night itself since
    /// G-f3a).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void fFollowHolds()
    {
        UWClockHolds.Changed -= fApply;
        UWClockHolds.Changed += fApply;
    }

    private static void fApply()
    {
        Time.timeScale = UWClockHolds.IsHeld ? 0f : 1f;
    }
}
