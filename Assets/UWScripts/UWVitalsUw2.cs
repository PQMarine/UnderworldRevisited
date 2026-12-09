using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S PLAYER ON THE CLOCK (UW2 plan phase 4 step 1): UWPlayerVitals, the first game's rule class, runs
/// here from the character in the record (UWPlayerData.FromSecondGame), its tick on the same clock. The record stays
/// the save's truth: after every tick the numbers go into it, so the flasks, the conversations and the save read
/// them as before, and what a conversation wrote there comes back before the next tick. It is also the player as the
/// creatures meet him (UWCreatureWorld): his body, his armour by the first game's status pass over the
/// inventory, the defender of a blow, and his noise: creatures hear before they see. Death is UWDeathUw2's.
/// </summary>
public sealed class UWVitalsUw2 : MonoBehaviour, IUWVitalsHost, IUWPlayerHostPolicy, IUWTickLoop
{
    public static UWVitalsUw2 Current { get; private set; }

    /// <summary>The PIT ticks handed to the player tick so far, for the smoke run's check against the clock: the host's
    /// count (phase E step E3c) of the second game's player tick, 20 seconds (UWPlayerVariantUw2.TickLength; uw2
    /// ui/INTERACT.C:116-118; until 2026-11-26 the first game's 21, duplication audit G1).</summary>
    internal long PlayerTickFed => mOHost.TicksFed;

    /// <summary>
    /// The frames' game time comes through this (2026-12-04), not from the frame's own ticks: this component is added by
    /// the world view, which the loader adds, and its first Update can fall into the frame after the one the session's
    /// clock was first fed in. That frame's ticks were lost to the saved time, the paralysis and the player tick
    /// (UWRunTicksReader has the story).
    /// </summary>
    private readonly UWRunTicksReader mOFrameTime = new UWRunTicksReader();

    /// <summary>The game time of frames this was not there for and took afterwards, for the smoke run's report.</summary>
    internal long FrameTimeCaughtUp => mOFrameTime.CaughtUp;

    private UWPlayerVitals mOVitals;

    private UWPlayerFile mOFile;

    private DataImport mOData;

    /// <summary>The player's host (phase E step E3c): the status and its pass, one for both games. Not stale at the start:
    /// the first status waits for the screen's inventory (mbFirstStatusDone).</summary>
    private readonly UWPlayerHost mOHost = new UWPlayerHost(false, UWPlayerVariantUw2.TickPitTicks);

    /// <summary>What he wears and has cast, as the host made it last.</summary>
    private UWArmourProtection.Status mOStatus => mOHost.Status;

    /// <summary>IUWPlayerHostPolicy: the screen's inventory, null before the screen has it.</summary>
    public UWInventoryModel WornInventory => UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.Inventory : null;

    /// <summary>IUWPlayerHostPolicy: the game's data, from the first frame on.</summary>
    public DataImport Data => mOData;

    /// <summary>The player as a blow's defender, his status refreshed first: the session's player's (UWPlayerDefender,
    /// both games' since phase E step E3a; a class nested here until then).</summary>
    public IUWAttackDefender Combatant
    {
        get
        {
            fRefreshStatus();

            return UWGameSession.Current.PlayerState.Defender;
        }
    }

    /// <summary>What he wears and has cast, as the first game's status pass reads it. The numbers, and the stealth of the
    /// worn things at once with the pass (duplication audit G4, 2026-11-26: here it came only with the next tick): both
    /// games' host (UWPlayerHost, phase E step E3c; nothing without vitals), which tells fOnStatusRefreshed.</summary>
    private void fRefreshStatus()
    {
        mOHost.RefreshStatus();
    }

    /// <summary>The host made the status anew. THE MOTION SPELLS (per user, 2026-11-06: Bouncing did nothing): Leap, Slow
    /// Fall, Levitate, Water Walk, Fly and Bouncing are read from the status by the movement's step since phase E step
    /// E4-10 (handed to the movement here until then); the light is the session's player's, which hears the host itself
    /// (step E3g).</summary>
    private void fOnStatusRefreshed(UWArmourProtection.Status pOStatus)
    {
    }

    public int FeetZPos => UWScene.PlayerMovement != null ? UWScene.PlayerMovement.FeetZPos : 0;


    private bool mbSpellsChanged;

    /// <summary>The active spells hold Roaming Sight (the vitals' ActiveSpellsChanged).</summary>
    private bool mbRoaming;

    private UWRoamingSight mORoamingSight;

    /// <summary>Paralysed (the game's counter); a cast waits for it.</summary>
    public bool IsParalysed => mOFile != null && UWPlayerRecordUw2.Paralysis(mOFile) != 0;

    /// <summary>
    /// THE SECOND GAME'S PARALYSIS (part E2, the tym rune): do_player_input gives no speed (PHYSICS.C:662), the view
    /// (mous_in_3d) and the right panel (mous_in_panel) take no click, fight cannot be chosen and no rune cast begins
    /// (RUNES.C:174). For the shared walk, the attack and the screen; false on the first game.
    /// </summary>
    public static bool PlayerParalysed => Current != null && Current.IsParalysed;

    /// <summary>sleepbits and in_void (G6, the Void): the panel, the inventory and the fight are shut.</summary>
    public static bool PlayerAsleepInVoid => UWVoidRulesUw2.IsAsleepInVoid(UWPlayerStore.CurrentFileUw2);

    /// <summary>Freeze Time is on (TimeStop): Killorn's countdown holds.</summary>
    private bool mbTimeFrozen;

    /// <summary>The PIT ticks toward the next step down of the paralysis, 256 a second.</summary>
    private int miParalysisTicks;

    /// <summary>
    /// The frame loop takes the counter down by one whenever the clock's second changes (INTERACT.C:111-121: the
    /// game_clock >> 8, 256 units a real second) - so 4 to 19 seconds for the tym rune. Not while the options panel
    /// stands: the original's clock does not run there. piFrameTicks: the frame's game time (UWSessionClock.FrameTicks,
    /// since phase E step E1b; the engine's scaled seconds until then). The original's own second is the saved game
    /// clock's, which the easy steps move too - step E1c's.
    /// </summary>
    private void fTickParalysis(int piFrameTicks)
    {
        int liLeft = UWPlayerRecordUw2.Paralysis(mOFile);

        if (liLeft <= 0 || UWGameScreenUw2.IsOptionsOpen)
        {
            if (liLeft <= 0)
                miParalysisTicks = 0;

            return;
        }

        miParalysisTicks += piFrameTicks;

        while (miParalysisTicks >= UWPlayerTick.PitTicksPerSecond && liLeft > 0)
        {
            miParalysisTicks -= UWPlayerTick.PitTicksPerSecond;
            liLeft--;
        }

        UWPlayerRecordUw2.SetParalysis(mOFile, liLeft);
    }

    /// <summary>The vitals, null before the first frame.</summary>
    public UWPlayerVitals Vitals => mOVitals;

    /// <summary>
    /// AN EASY STEP OR TURN (player_simple_move, uw2 PLAYMOVE.C:297: game_clock += 0x40): the step's noise and the clock's
    /// 0x40 in the vitals, and the same 0x40 on the record's clock at once. Until phase E step E1c (2026-12-04) only the
    /// vitals got it, and the same frame's fTakeFromRecord took the record's older clock back - the second game's easy
    /// steps never reached the saved time (measured: 0 of 640 over ten steps).
    /// </summary>
    public void ReportEasyMovementStep()
    {
        if (mOVitals == null || mOFile == null)
            return;

        mOVitals.ReportEasyMovementStep();
        UWPlayerRecordUw2.SetGameClock(mOFile, UWPlayerRecordUw2.GameClock(mOFile) + UWEasyMovement.ClockAdvance);
    }

    private void Awake()
    {
        Current = this;
        mOHost.Use(this);
        mOHost.StatusRefreshed += fOnStatusRefreshed;
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;

        fWatch(null);
    }

    /// <summary>The store whose record the vitals were made from, or wait for (step E3e).</summary>
    private UWPlayerStore mOStore;

    /// <summary>The store announced another record (or a session's store was first seen): the vitals start anew at the
    /// next frame the loader's data is there.</summary>
    private bool mbStartDue;

    /// <summary>Listens to a session's store: a new session brings a new store, and with it a new record.</summary>
    private void fWatch(UWPlayerStore pOStore)
    {
        if (mOStore != null)
            mOStore.Replaced -= fOnRecordReplaced;

        mOStore = pOStore;
        mbStartDue = true;

        if (mOStore != null)
            mOStore.Replaced += fOnRecordReplaced;
    }

    private void fOnRecordReplaced()
    {
        mbStartDue = true;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.VitalsUw2);
    }

    /// <summary>The vitals' stage of the game tick (phase E step E4-11): the record's watch and the start; the session runs
    /// the player's step once the record, the loader and the data are there.</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        // THE RECORD'S REPLACEMENT IS ANNOUNCED (step E3e): the session's store says when its record is another; until
        // then the record was compared with the last one every frame.
        UWPlayerStore lOStore = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Record : null;

        if (lOStore != mOStore)
            fWatch(lOStore);

        UWPlayerFile lOFile = lOStore != null ? lOStore.FileUw2 : null;
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOFile == null || lOLoader == null || lOLoader.UWDataImporter == null)
            return false;

        if (mbStartDue)
            fStart(lOFile, lOLoader.UWDataImporter);

        // The record's guard, the game clock, paralysis, the player ticks with the lights (duration_check, PLAYTIME.C:88),
        // the status pass and the noise: both games' host (step E3c), this game's parts below - the session's player step
        // (UWGameSession.StepPlayer, E4-2), which the tick runs now.
        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    // ------------------------------------------------- The second game's part of the host's frame (IUWPlayerHostPolicy)

    /// <summary>The frame's game time, measured once as the frame began: none while the game is held or a conversation is
    /// open. With it whatever the session's clock ran in frames this did not update in - the frame this was made in.</summary>
    public int TakeFrameTicks(UWSessionClock pOClock)
    {
        return mOFrameTime.Take(pOClock);
    }

    /// <summary>The record's guard (step E3d) before anything reads the vitals.</summary>
    public void OnFrameStart()
    {
        fGuardRecord();
    }

    /// <summary>THE SAVED GAME TIME RUNS WITH THE CLOCK (step E1c): the vitals' clock into the record at once - the watch,
    /// the conversations, the schedules and the save read it there; then the paralysis on the frame's time.</summary>
    public void OnClockAdvanced(int piFrameTicks)
    {
        if (piFrameTicks > 0)
            UWPlayerRecordUw2.SetGameClock(mOFile, mOVitals.ClockValue);

        fTickParalysis(piFrameTicks);
    }

    /// <summary>
    /// THE STATUS AT ONCE AFTER A LOAD (per user, 2026-11-07: the debug overlay showed no armour until a piece was moved):
    /// as soon as the screen has the inventory, not at the first tick - worn light and motion from the start.
    /// RefreshStatus only, without the curse's strike.
    /// </summary>
    public void OnTicksCounted(int piTicks)
    {
        if (!mbFirstStatusDone && WornInventory != null)
        {
            mbFirstStatusDone = true;
            fRefreshStatus();
        }
    }

    /// <summary>The spells that began or ended into the record and the views, and after a tick the status anew and the
    /// numbers into the record.</summary>
    public void OnTicksRun(int piTicks)
    {
        // A spell began or ended, by its time or in the night: the record and the icons follow.
        if (mbSpellsChanged)
        {
            mbSpellsChanged = false;
            UWPlayerRecordUw2.WriteActiveSpells(mOFile, mOVitals.ActiveSpells);

            // The view follows the effect, as UWCharacter.fApplyRoamingSight on the first game: every ending - its
            // time, its icon, the night, a load - goes through here.
            if (mbRoaming)
                BeginRoamingSight(false);
            else if (mORoamingSight != null)
                mORoamingSight.Stop();

            // WizEye lights the view at level 6 (uw2 game/PLAYDATA.C:413, FixPlayerEquips): the session's player's
            // light hears the vitals' active spells itself, in both games (phase E step E3g; duplication audit G2,
            // 2026-11-26, had the line here).

            if (UWGameScreenUw2.Current != null)
                UWGameScreenUw2.Current.ShowRuneState();
        }

        if (piTicks > 0)
        {
            fRefreshStatus();
            mOVitals.StealthBonus = mOStatus.StealthBonus;
            WriteToRecord();
        }
    }

    private void fStart(UWPlayerFile pOFile, DataImport pOData)
    {
        mbStartDue = false;
        mOFile = pOFile;
        mOData = pOData;
        mOVitals = new UWPlayerVitals(this);
        mbFirstStatusDone = false;

        // The second game's player to the session (phase E step E2a): new vitals whenever the record is another.
        UWGameSession.Current.PlayerState.TakeVitals(mOVitals, mOStatus);
        UWGameSession.Current.PlayerState.TakeHost(mOHost);

        // The piece of a critically struck part wears down the second game's way (its attack host, step E3a).
        UWGameSession.Current.PlayerState.Defender.WearOnCriticalHit = fWearOnCriticalHit;
        mOVitals.MessageDue += UWGameScreenUw2.Say;

        // At once: a blow lands between the ticks, and the record is what the flasks read and what comes back
        // before the next tick (fTakeFromRecord).
        mOVitals.VitalsChanged += WriteToRecord;
        mOVitals.ExperienceChanged += fExperienceChanged;
        mOVitals.CombatShakeDue += UWScreenShake.ShakeOnDamage;
        mOVitals.UnsteadyShakeDue += fShakeUnsteady;
        mOVitals.DayStepDue += fStepDay;
        mOVitals.StatusPassDue += fRequestStatusPass;

        // The view's flash of a landed request (a creature's critical, the curse, the leech, drowning), as UWCharacter
        // shows it in the first game (per user, 2026-11-17: no red flash when hit), and the combat music (phase 5 part B).
        mOVitals.Damaged += fOnDamaged;

        // A creature the player killed: the victory theme (player_killed_a, COMBAT.C:940; UW2 plan phase 5 part B).
        mOVitals.KillRewarded += fOnKill;

        // G3 part H5: the level's share of the 30-tick block (duration_check, uw2 PLAYTIME.C:139) - the wandering
        // monsters' one-in-four roll (DoWanderingMonsters(1), out of the player's reach) and yearly_checkup.
        mOVitals.FiveMinuteBlockDue += fOnFiveMinuteBlock;

        // G2: the swimming check on the player tick, the first game's (the session's since phase E step E4-9).
        mOVitals.SwimCheckDue += () =>
        {
            UWGameSession.Current.RunSwimCheck(UWProgramRun.Current.TickHost);

            // duration_check's next two (G6): Killorn's countdown and the Void's sleep.
            fKillornCountdown();

            if (UWVoidRulesUw2.TickSleep(mOFile))
                UWSleepUw2.WakeFromVoid();
        };
        // Lore rose: the level's lore tries are cleared, as on the first game (uw2 game/SKILLS.C:180-184; duplication
        // audit G3, 2026-11-26 - it was never subscribed here).
        mOVitals.IdentificationReset += UWCharacter.ResetWorldIdentification;

        mOVitals.ActiveSpellsChanged += (pbHastened, pbRoamingSight, pbTimeFrozen, pbTelekinesis) =>
        {
            mbSpellsChanged = true;
            mbRoaming = pbRoamingSight;
            mbTimeFrozen = pbTimeFrozen;
        };
        // The poisonous blow's roll reads the armour through the rules' host (phase C step 6).
        UWEngineGameHost.Instance.Vitals = this;
        mOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default, mOStore.ReadCharacter());
    }

    /// <summary>The second game's block: the wandering monsters' roll, then the creatures' checkup (the first game's
    /// UWCharacter.OnFiveMinuteBlock, in duration_check's order).</summary>
    private void fOnFiveMinuteBlock()
    {
        UWPlayerHostRules.FiveMinuteBlock(UWScene.World);
    }

    /// <summary>The defender's critical hit (UWPlayerDefender.WearOnCriticalHit): the piece of the part wears by 2d4
    /// (UWPlayerMelee.WearOnCriticalHit through the attack host).</summary>
    private static void fWearOnCriticalHit(int piPart)
    {
        if (UWAttackUw2.Current != null)
            UWAttackUw2.Current.WearOnCriticalHit(piPart);
    }

    /// <summary>
    /// ROAMING SIGHT (UW2 plan G1 part D3): xt_spells' home_cam(0) and attach_eye(-1) - the view rises from the
    /// player's spot and facing (UWRoamingSight, the first game's), the body stays. pbWithoutSpell: cast with all
    /// slots taken, nothing in the spells ends it. Escape (modern) and a level change end the effect here.
    /// </summary>
    public void BeginRoamingSight(bool pbWithoutSpell)
    {
        if (mORoamingSight == null)
        {
            mORoamingSight = gameObject.GetComponent<UWRoamingSight>();

            if (mORoamingSight == null)
                mORoamingSight = gameObject.AddComponent<UWRoamingSight>();

            mORoamingSight.SpellEnder = () =>
            {
                if (mOVitals != null)
                    mOVitals.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor);
            };
            mORoamingSight.PointerCell = fRoamingPointerCell;
        }

        Transform lOBody = UWScene.Player != null ? UWScene.Player.transform : null;
        Camera lOView = Camera.main;
        Vector3 lOFrom = lOBody != null ? lOBody.position : lOView != null ? lOView.transform.position : Vector3.zero;
        float lfYaw = lOView != null ? lOView.transform.eulerAngles.y : 0f;

        mORoamingSight.Begin(lOFrom, lfYaw, pbWithoutSpell);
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

    private void fOnDamaged(UWDamageRequest pORequest, UWDamageOutcome pOOutcome)
    {
        // damage_critter on the player by someone (a creature's blow, a miss's 0 included, or a missile, his own too):
        // the danger or combat theme - not when it killed him (crit_die returns first, AI.C:1505).
        if (pORequest.TellsMusic && !pOOutcome.Died)
            UWAudioService.MusicUw2?.PlayerDamaged(mOVitals.CurrentHP, mOVitals.MaxHP, false);

        if (!pOOutcome.Landed || pORequest.FlashColour == UWDamageRequest.NoFlash)
            return;

        UWWorld lOWorld = UWWorld.Of(UWScene.LevelLoader);

        if (lOWorld != null)
            lOWorld.Presentation.FlashWindow(pORequest.FlashColour, pORequest.FlashSeconds);
    }

    /// <summary>player_killed_a: the victory theme for every creature the player kills, reward or not.</summary>
    private void fOnKill(bool pbRewarded)
    {
        UWAudioService.MusicUw2?.Request(UWMusicSelectorUw2.VictoryTheme);
    }

    /// <summary>Killorn's countdown (UWVoidRulesUw2.KillornCountdown): the shake each check, at the end the crash, the
    /// schedules and 0xFF to the player.</summary>
    private void fKillornCountdown()
    {
        UWVoidRulesUw2.CountdownEnum leStep = UWVoidRulesUw2.KillornCountdown(mOFile, mbTimeFrozen);

        if (leStep == UWVoidRulesUw2.CountdownEnum.None)
            return;

        UWScreenShake lOShake = UWScreenShake.Ensure();

        if (lOShake != null)
            lOShake.Shake(UWScreenShake.LargeChannel, UWVoidRulesUw2.CountdownShake);

        if (leStep != UWVoidRulesUw2.CountdownEnum.Crash)
            return;

        Debug.Log("[Session] Killorn Keep crashes.");
        UWScheduleHostUw2.RunAll();

        UWWorld lOWorld = UWWorld.Of(UWScene.LevelLoader);

        if (lOWorld != null)
            lOWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(UWVoidRulesUw2.CrashDamage, UWDamageTypes.None)));
    }

    /// <summary>The hour: X clock 0 one step on, and block 0 of the schedules run up to it (PLAYTIME.C:155, G6 part 1).</summary>
    private void fStepDay()
    {
        UWPlayerRecordUw2.StepDayClock(mOFile);
        UWScheduleHostUw2.StepDay();
    }

    /// <summary>A failed sip, or waking from the drink.</summary>
    private void fShakeUnsteady(int piDuration)
    {
        UWScreenShake lOShake = UWScreenShake.Ensure();

        if (lOShake != null)
            lOShake.Shake(UWScreenShake.LargeChannel, piDuration);
    }

    /// <summary>Written at once as well (per user, 2026-11-01: a kill gave nothing until the next tick, as the
    /// sum comes after KillRewarded). A level's maxima only then: the record's may have moved in a conversation.</summary>
    private void fExperienceChanged(bool pbLevel)
    {
        if (pbLevel)
            UWPlayerRecordVitals.WriteMaxima(mOFile, mOVitals.MaxHP, mOVitals.MaxMana);

        WriteToRecord();
    }

    /// <summary>
    /// THE RECORD'S VITALS AND GAME CLOCK INTO THE VITALS, AT A NAMED MOMENT (cleanup plan 2, phase E step E3d,
    /// 2026-12-04): a rule wrote hunger, hit points, mana, poison or the clock into the record, and the vitals take
    /// them now - the conversation's hand-back (UWConversationHostUw2.ApplyConversationValues). The other writers hand
    /// the vitals their values themselves (x_clock 0 in the conversation, the jail's night and the repair's hours take
    /// the clock; the death's spare and the resurrection set the vitals and write them). Until that step this ran in
    /// every frame, whoever had written. Returns whether the record held anything the vitals did not have.
    /// </summary>
    public bool TakeFromRecord()
    {
        return fTakeFromRecord(out _);
    }

    /// <summary>The core's take over the second game's layout (UWPlayerRecordVitals.Take, phase E step E11a-4).</summary>
    private bool fTakeFromRecord(out string psTaken)
    {
        return UWPlayerRecordVitals.Take(mOFile, mOVitals, out psTaken);
    }

    /// <summary>
    /// THE GUARD OF THE NAMED MOMENTS (step E3d): the record is still compared with the vitals at the frame's start, and
    /// what they had not taken is taken as before - but counted and told, since a writer that hands the vitals nothing
    /// is one the step missed. The smoke run's step 'record at named moments' wants none. It goes once the count stayed
    /// at none long enough.
    /// </summary>
    private void fGuardRecord()
    {
        if (!fTakeFromRecord(out string lsTaken))
            return;

        RecordTakesUnasked++;

        if (RecordFirstUnasked == null)
        {
            RecordFirstUnasked = lsTaken;
            Debug.Log("[Vitals] The record held what the vitals had not taken at a named moment (cleanup step E3d's guard): " + lsTaken);
        }
    }

    /// <summary>The frames in which the guard took something from the record over the run (fGuardRecord).</summary>
    internal static int RecordTakesUnasked;

    /// <summary>What the guard took the first time, null while it took nothing.</summary>
    internal static string RecordFirstUnasked;

    /// <summary>The numbers as they stand into the record (before a save too) - the core's one writer over the second
    /// game's layout (UWPlayerRecordVitals.Write, phase E step E11a-4).</summary>
    public void WriteToRecord()
    {
        UWPlayerRecordVitals.Write(mOFile, mOVitals);
    }

    /// <summary>A skill raised in a conversation (x_skills, G5 part 1): the twenty skills, the maxima player_compute gave
    /// and the skill points into the record, which the save, the panel and the next conversation read.</summary>
    public void WriteSkillsToRecord()
    {
        if (mOFile == null || mOVitals == null)
            return;

        UWPlayerRecordUw2.WriteSkills(mOFile, mOVitals.GetSkillByNumber);
        UWPlayerRecordVitals.WriteMaxima(mOFile, mOVitals.MaxHP, mOVitals.MaxMana);
        WriteToRecord();
    }

    // ------------------------------------------------- IUWVitalsHost

    public int DungeonLevelIndex => UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex : -1;

    /// <summary>The player's tile column for the Academy's mana, the motion core's (UWLevelLoader.PlayerTileColumn; the
    /// session's eye until 2026-12-04), -1 without a level.</summary>
    public int PlayerTileX => UWScene.LevelLoader != null ? UWScene.LevelLoader.PlayerTileColumn : -1;

    public int WornRegeneration => mOStatus.RegenerationBits;

    public bool IsMoving => UWScene.PlayerMovement != null && UWScene.PlayerMovement.IsMoving;

    public float MovementFraction => UWScene.PlayerMovement != null ? UWScene.PlayerMovement.MomentumFraction : 0f;

    /// <summary>
    /// The original's motion_state is not zero (PLAYMOVE.C set_sound adds four for it): swimming, on lava, floating
    /// with Levitate or Fly, or the view shaking - as UWCharacter.IsInMotionState, from the movement's own contact
    /// (G0 of the 2026-11-06 sweep: always false, the player too quiet).
    /// </summary>
    public bool IsInMotionState
    {
        get
        {
            UWPlayerMovement lOMovement = UWScene.PlayerMovement;

            if (lOMovement != null && (lOMovement.IsOnLava || lOMovement.IsHovering
                || (lOMovement.IsInWater && (lOMovement.MagicalMotionAbilities & UWPlayerVitals.WaterWalkBit) == 0)))
                return true;

            UWScreenShake lOShake = UWScreenShake.Ensure();

            return lOShake != null && lOShake.IsShaking;
        }
    }

    /// <summary>The status computed once since the save was taken up (Update).</summary>
    private bool mbFirstStatusDone;

    /// <summary>The original runs FixPlayerEquips now (the vitals' StatusPassDue, an inventory change): at the frame's end,
    /// once however often it was asked - the host's (UWPlayerHost.RequestStatusPass).</summary>
    private void fRequestStatusPass()
    {
        mOHost.RequestStatusPass();
    }

    // THE STATUS PASS AND THE WORN CURSE (G0 of the 2026-11-06 sweep): the status anew and the worn curses' summed dice
    // through the damage pipeline (player_affected_by class 9 to backfire, uw2 PLAYDATA.C); until then the curse dice were
    // worked out and never dealt. Both games' host since phase E step E3c (UWPlayerHost.RunStatusPass, in its frame).

    public bool IsChargingAttack => false;

    public int GetArmourAt(int piPart)
    {
        return piPart >= 0 && piPart < mOStatus.Armour.Length ? mOStatus.Armour[piPart] : 0;
    }

    public int DamageTypeProof => mOStatus.DamageTypeProof;

    /// <summary>The status as the last status pass left it - the session's player's (UWSessionPlayer.Status), which the
    /// smoke run compares it with in every frame (UWSmokeRun, the session's player).</summary>
    public UWArmourProtection.Status WornStatus => mOStatus;

    /// <summary>The Valor spell's bonus to the attack score, 10 + Casting / 5 (uw2 PLAYDATA.C:222).</summary>
    public int Valor => mOStatus.HasValor && mOVitals != null ? ValorBase + (mOVitals.GetSkill(UWPlayerData.Skill.Casting) / ValorCastingDivisor) : 0;

    /// <summary>Poison Weapon's share of the damage in fortieths, Casting + 30 (COMBAT.C:325).</summary>
    public int PoisonWeaponShare => mOStatus.HasPoisonWeapon && mOVitals != null ? mOVitals.GetSkill(UWPlayerData.Skill.Casting) + PoisonWeaponBase : 0;

    private const int ValorBase = 10;

    private const int ValorCastingDivisor = 5;

    private const int PoisonWeaponBase = 30;
}
