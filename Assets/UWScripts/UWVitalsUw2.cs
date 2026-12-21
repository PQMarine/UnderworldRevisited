using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S PLAYER AS THE SCENE SHOWS HIM (IUWPlayerPresenterUw2): the flash and the music of a hit, the shake's
/// drawer, the lines, Roaming Sight's view and the rune icons, and the scene's services the rules ask for - the schedules
/// and the Void's punt. The vitals, their host and the second game's rules (UWPlayerPolicyUw2: the record as the save's
/// truth, the saved time, the paralysis, Killorn's countdown, the day's step) are the session's player's since cleanup plan
/// 2, phase G step G-f2 (2026-12-18); this component made and ran them until then (UW2 plan phase 4 step 1). The
/// session's step begins them from its data (UWGameSession.StepVitalsUw2, G-f3d-1). Death is UWDeathUw2's.
/// </summary>
public sealed class UWVitalsUw2 : MonoBehaviour, IUWPlayerPresenterUw2, IUWTickLoop
{
    /// <summary>The scene's component, for Roaming Sight's start from a cast without a spell (BeginRoamingSightWithoutSpell).</summary>
    private static UWVitalsUw2 msOCurrent;

    /// <summary>Whether the scene's presenter is there (awake): the session trace's sign that the second game's world is up,
    /// as UWVitalsUw2.Current was until G-f2. The policy begins at its first stage after it (BeforeRule).</summary>
    public static bool IsPresent => msOCurrent != null;

    private void Awake()
    {
        msOCurrent = this;
    }

    private void OnDestroy()
    {
        if (msOCurrent == this)
            msOCurrent = null;

        UWSessionPlayer.Current?.LeavePresenter(this);
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.VitalsUw2);
    }

    /// <summary>
    /// The vitals' stage of the game tick (phase E step E4-11): this component shows the session's player once the record,
    /// the loader and the data are there. The vitals' begin (UWSessionPlayer.IsSecondGameStartDue, the store's Replaced
    /// since step E3e) and the player's step are the session's (UWGameSession.StepVitalsUw2 since cleanup plan 2 G-f3d-1,
    /// from the session's data; this loop began them from the loader's data until then).
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        UWSessionPlayer lOPlayer = UWSessionPlayer.Current;
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOPlayer == null || lOPlayer.Record.FileUw2 == null || lOLoader == null || lOLoader.UWDataImporter == null)
            return false;

        if (!ReferenceEquals(lOPlayer.Presenter, this))
            lOPlayer.UsePresenter(this);

        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    // ------------------------------------------------- IUWPlayerPresenter

    /// <summary>The world the player is in.</summary>
    public IUWWorld World => UWGameSession.Current.World.LevelWorld;

    /// <summary>The flasks read the record, which the host writes.</summary>
    public void ShowVitals()
    {
    }

    public void FlashWindow(int piPaletteColour, float pfSeconds)
    {
        IUWWorld lOWorld = UWGameSession.Current.World.LevelWorld;

        if (lOWorld != null)
            lOWorld.Presentation.FlashWindow(piPaletteColour, pfSeconds);
    }

    /// <summary>The danger or combat theme - not when it killed him (crit_die returns first, AI.C:1505).</summary>
    public void TellMusicPlayerDamaged(int piHitPoints, int piMaxHitPoints, bool pbOwnMissile)
    {
        UWAudioService.MusicUw2?.PlayerDamaged(piHitPoints, piMaxHitPoints, false);
    }

    /// <summary>The camera's drawer of the session's shake.</summary>
    public void ShowShake(int piCombatLevel)
    {
        UWScreenShake.Ensure();
    }

    public void ShowMessage(string psMessage)
    {
        UWGameScreenUw2.Say(psMessage);
    }

    /// <summary>player_killed_a: the victory theme for every creature the player kills, reward or not.</summary>
    public void ShowKill(bool pbRewarded)
    {
        UWAudioService.MusicUw2?.Request(UWMusicSelectorUw2.VictoryTheme);
    }

    /// <summary>The view follows the effect, as UWCharacter's on the first game - every ending (its time, its icon, the night,
    /// a load) comes through here - and the rune icons follow.</summary>
    public void ShowSpells(bool pbRoamingSight)
    {
        if (pbRoamingSight)
            fBeginRoamingSight(false);
        else
            UWRoamingSight.StopOn(gameObject);

        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.ShowRuneState();
    }

    /// <summary>The motion spells (Leap, Slow Fall, Levitate, Water Walk, Fly, Bouncing) are read from the status by the
    /// movement's step (E4-10), the light by the session's player (E3g): nothing of the status is this component's.</summary>
    public bool ShowStatus(UWArmourProtection.Status pOStatus)
    {
        return true;
    }

    /// <summary>The defender's critical hit (UWPlayerDefender.WearOnCriticalHit): the piece of the part wears by 2d4
    /// (UWPlayerMelee.WearOnCriticalHit through the attack host).</summary>
    public void WearOnCriticalHit(int piPart)
    {
        if (UWAttackUw2.Current != null)
            UWAttackUw2.Current.WearOnCriticalHit(piPart);
    }

    /// <summary>Killorn Keep crashes: every schedule runs (UWSessionScheduleHost.RunAll).</summary>
    public void RunAllSchedules()
    {
        UWSessionScheduleHost.RunAll(UWGameSession.Current);
    }

    public void StepScheduleDay()
    {
        UWSessionScheduleHost.StepDay(UWGameSession.Current);
    }

    public void WakeFromVoid()
    {
        UWSleepUw2.WakeFromVoid();
    }

    // ------------------------------------------------- Roaming Sight

    /// <summary>
    /// ROAMING SIGHT CAST WITH ALL SLOTS TAKEN (UW2 plan G1 part D3): nothing in the spells ends it. Escape (modern) and a
    /// level change end the effect.
    /// </summary>
    public static void BeginRoamingSightWithoutSpell()
    {
        if (msOCurrent != null)
            msOCurrent.fBeginRoamingSight(true);
    }

    /// <summary>xt_spells' home_cam(0) and attach_eye(-1) - the view rises from the player's spot and facing (UWRoamingSight,
    /// the first game's), the body stays. One start for both games (UWRoamingSight.Start, one player host H3); this game's
    /// pointer cell.</summary>
    private void fBeginRoamingSight(bool pbWithoutSpell)
    {
        UWRoamingSight.Start(gameObject, pbWithoutSpell, fRoamingPointerCell);
    }

    /// <summary>move_cam(0)'s thirds: the left button held in the classic view window (mous_in_3d's player_mous_move).</summary>
    private static bool fRoamingPointerCell(out int piColumn, out int piRow)
    {
        piColumn = 1;
        piRow = 1;

        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        if (lOScreen == null || !UWPointer.HasMouse || !UWPointer.LeftHeld || !lOScreen.IsInViewWindow(UWPointer.Position))
            return false;

        piColumn = Mathf.Clamp(Mathf.FloorToInt(lOScreen.ViewAcrossOf(UWPointer.Position) * 3f), 0, 2);
        piRow = Mathf.Clamp(Mathf.FloorToInt((1f - lOScreen.ViewHeightOf(UWPointer.Position)) * 3f), 0, 2);

        return true;
    }
}
