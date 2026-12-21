using UnityEngine;
using System.Collections;
using UWDataImport.UWData;
using UWDataImport;

// Before the movement: the frame moves with this frame's abilities (UWUpdateOrder, cleanup 4.7).
[DefaultExecutionOrder(UWUpdateOrder.Character)]
/// <summary>
/// THE FIRST GAME'S PLAYER AS THE SCENE SHOWS HIM: the weapon hand, the paper doll, the flasks, the flash and the music of
/// a hit, the shake's drawer, the lines, Roaming Sight's view (IUWPlayerPresenter). The vitals, the host and the rules of
/// their events are the session's player's since cleanup plan 2, phase G step G-f2 (2026-12-18: UWSessionPlayer,
/// UWPlayerPolicyUw1); this component made and ran them until then.
/// </summary>
public class UWCharacter : MonoBehaviour, IUWPlayerPresenter, IUWTickLoop
{
    public FilterMode TextureFilterMode = FilterMode.Point;

    public int CharIndex = 9;

    public bool IsMale
    {
        get { return CharIndex < 5 ? true : false; }
    }


    /// <summary>
    /// The weapon hand and the power gem in the view window (UWWeaponView, its swing engine-free
    /// in UWWeaponSwing) - part of this class until cleanup step 4.6 (2026-10-18).
    /// </summary>
    public UWWeaponView Weapon => mOWeapon;

    /// <summary>clear_fight_state: a swing or an aimed shot under way ends, the weapon ready (a level change).</summary>
    public void ClearFight()
    {
        if (mInteraction != null)
            mInteraction.ClearFight();
    }

    private readonly UWWeaponView mOWeapon = new UWWeaponView();

    /// <summary>
    /// The paper doll - the body and the five armour slots (UWPaperdollView, the pictures chosen by
    /// UWPaperdollRules) - part of this class until cleanup step 4.6 (2026-10-18).
    /// </summary>
    public UWPaperdollView Paperdoll => mOPaperdoll;

    private readonly UWPaperdollView mOPaperdoll = new UWPaperdollView();

    private DataImport mOUWData;
    private Interaction mInteraction;
    private UWInventory mInventory;

    /// <summary>
    /// The health and mana flasks (UWFlaskView, the shown levels and the bubbling in the engine-free
    /// UWFlaskGauge) - part of this class until cleanup step 4.6 (2026-10-18).
    /// </summary>
    public UWFlaskView Flasks => mOFlasks;

    private readonly UWFlaskView mOFlasks = new UWFlaskView();

    /// <summary>The session's player host (G-f2), null before Init.</summary>
    private static UWPlayerHost fHost => UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Host : null;

    /// <summary>IUWPlayerPresenter: the world the player is in.</summary>
    public IUWWorld World => UWGameSession.Current.World.LevelWorld;

    /// <summary>
    /// A hit's flash (the critical blow's red, drowning's blue, and 0xA8 when a curse, a backfire or the leeches struck -
    /// backfire flashes for the player whoever called it, UnderworldExhumed SPELLS.C).
    /// </summary>
    public void FlashWindow(int piPaletteColour, float pfSeconds)
    {
        fPresentation.FlashWindow(piPaletteColour, pfSeconds);
    }

    /// <summary>The combat music hears of a creature's blow or missile, or of his own missile (UWMusic, hit or not; his own
    /// since 2026-10-19, UWDamageMusic). The killing blow changes no music (uw1 critter/AI.C:1490-1495; G6, 2026-11-27).</summary>
    public void TellMusicPlayerDamaged(int piHitPoints, int piMaxHitPoints, bool pbOwnMissile)
    {
        UWAudioService.MusicUw1?.PlayerDamaged(piHitPoints, piMaxHitPoints, pbOwnMissile);
    }

    /// <summary>What the vitals show and say (cleanup step 3.1, 2026-10-17): the lines go to this
    /// character's Interaction, or nowhere without one, as AddMessage did; the curse flash and the
    /// unsteady shake go through it too.</summary>
    private IUWPresentation fPresentation => UWPresentation.For(UWScene.World, mInteraction);

    /// <summary>For maze navigation, which recolours the level geometry.</summary>
    private UWLevelLoader mOLevelLoaderForStatus;

    /// <summary>The host made the status anew: the maze navigation takes it. (The light is the session's player's, which
    /// hears the host itself - phase E step E3g; the motion's abilities are read from the status by the movement's step,
    /// E4-10.) Not delivered while the loader is not there yet: the status is stale until it is. Until G-f2 a movement that
    /// was never found marked it stale too, so the status was made anew every frame.</summary>
    public bool ShowStatus(UWArmourProtection.Status pOStatus)
    {
        if (mOLevelLoaderForStatus == null)
            mOLevelLoaderForStatus = UWScene.LevelLoader;

        if (mOLevelLoaderForStatus == null)
            return false;

        mOLevelLoaderForStatus.SetMazeNavigation(pOStatus.HasMazeNavigation);

        return true;
    }

    // The switch for the original's dead resistance nibble (UWArmourProtection.ResistBlowsAddsArmour)
    // was pushed here from UWSettings once per game until cleanup phase 10 (2026-10-26); it is the
    // rule set's combat.resistBlowsAddsArmour now, which the session's rules.json sets at its start.

    /// <summary>An inventory change: every one except opening, closing and scrolling a container
    /// and a light that only burned down a point is a status pass in the original (pick up,
    /// drop, equip, move, use up - UWInventoryModel.IsQuietChange).</summary>
    private void fOnInventoryChangedForStatusPass()
    {
        // Every change may touch what is worn - the quiet ones are no status pass of the
        // original, but the per-frame refresh saw them too (cleanup step 4.6).
        UWPlayerHost lOHost = fHost;

        if (lOHost == null)
            return;

        lOHost.MarkStatusStale();

        if (mInventory != null && !mInventory.Model.IsQuietChange)
            lOHost.RequestStatusPass();
    }

    // THE CURSE STRIKES ON THE ORIGINAL'S STATUS PASS (UnderworldExhumed PLAYDATA.C FixPlayerEquips ->
    // player_affected_by class 9 -> SPELLS.C backfire, per user's decision of 2026-10-12): whenever the original runs
    // it - equipping, picking up, dropping, any move in the inventory, using something up, a spell beginning or ending,
    // a light going out, the mushroom, sleep, a mantra, a level change or load -, and then every time, with the 0xA8
    // flash. Standing still with a cursed crown costs nothing. Until 2026-10-12 ours struck on every player tick (21 s)
    // and on equipping only. Both games' host since phase E step E3c (UWPlayerHost.RunStatusPass, once a frame).

    public void Init(DataImport pOUWData)
    {
        mOUWData = pOUWData;

        // THE FIRST GAME'S PLAYER (phase E step E2a): the loader calls this for the first game alone (fInitialiseUi), after
        // its session became current. The second game's world takes this component out of its scene
        // (UWLevelLoader.fRemoveFirstGameCharacter, step E2d). The vitals, their host and the rows of their events are the
        // session player's (G-f2); this component shows them.
        UWSessionPlayer lOPlayer = UWGameSession.Current.PlayerState;

        lOPlayer.UsePresenter(this);

        // A game's start began them on the session (UWSessionStart.StartFirstGame, G-f4a), with their numbers; the launch's
        // main menu has no start, and they begin here.
        bool lbBegun = lOPlayer.Vitals != null;
        UWPlayerVitals lOVitals = lbBegun ? lOPlayer.Vitals : lOPlayer.BeginFirstGame(mOUWData);

        // The debug overlay's stamp of the last hit.
        lOVitals.DamageRecorded += OnDamageRecorded;

        // The session's hand shown (UWWeaponView, cleanup step 4.6); the session began it sheathed with the axe, the
        // scene's start weapon until cleanup plan 2 G-f4c-2 (UWSessionPlayer.UseGameData).
        mOWeapon.Init(mOUWData, TextureFilterMode);

        // The body picture from the save game, if one is loaded (UWPaperdollRules.GetBodyIndex);
        // the Inspector's value otherwise.
        CharIndex = UWPaperdollRules.GetBodyIndex(mOUWData != null ? mOUWData.Session.PlayerState.Record.CharacterUw1 : null, CharIndex);

        // No manual wiring in the scene needed - same self-creation pattern
        // as UWInventory in Interaction.Awake().
        mInventory = GetComponent<UWInventory>();

        if (mInventory == null)
            mInventory = gameObject.AddComponent<UWInventory>();

        mInventory.TakeSessionModel();

        // The paper doll follows the inventory (UWPaperdollView, cleanup step 4.6).
        mOPaperdoll.Init(mOUWData, CharIndex, TextureFilterMode, mInventory);

        mInventory.InventoryChanged += fOnInventoryChangedForStatusPass;

        // After the inventory is the session's: seeding the active spells runs the status pass, which needs it - the same
        // place the health, mana and spells were set before P3. The numbers from the player data (a save game, a created
        // character or PLAYER.DAT); the Inspector's test values went with G-f2 (D139 (a)).
        mInventory.HandToSession();
        lOVitals.LogExperience = UnderworldRevisited.UWSettings.Instance != null && UnderworldRevisited.UWSettings.Instance.LogExperience;

        if (!lbBegun)
            lOVitals.Initialise(mOUWData, UWPlayerVitals.StartValues.Default);

        mOFlasks.Init(pOUWData.Flasks, TextureFilterMode, lOVitals);

        mInteraction = GetComponentInParent<Interaction>();
    }

    /// <summary>The defender's critical hit (UWPlayerDefender.WearOnCriticalHit): the piece of the part wears by 2d4.</summary>
    public void WearOnCriticalHit(int piPart)
    {
        Interaction lOWearer = UWScene.Interaction;

        if (lOWearer != null)
            lOWearer.WearOnCriticalHit(piPart);
    }

    private void OnDestroy()
    {
        UWSessionPlayer.Current?.LeavePresenter(this);
        mOPaperdoll.Detach();
        mOPaperdoll.Release();
    }

    public float LastDamageTime { get; private set; } = -1f;

    /// <summary>The vitals' DamageRecorded: a hit or a curse was recorded - stamp the time.</summary>
    public void OnDamageRecorded()
    {
        LastDamageTime = Time.time;
    }

    /// <summary>The level of the last combat shake (0 to 3) and when it came, for the F1
    /// overlay - so a test can see whether a hit shook and how hard (2026-10-19: the user saw no
    /// shake from a trap's arrow and the overlay showed no level).</summary>
    public int LastShakeLevel { get; private set; } = -1;

    public float LastShakeTime { get; private set; } = -1f;

    /// <summary>A shake began on the session's rounds (the policy started them, G-f2): the camera's drawer is made, and a
    /// blow's level stamped for the overlay.</summary>
    public void ShowShake(int piCombatLevel)
    {
        if (piCombatLevel >= 0)
        {
            LastShakeLevel = piCombatLevel;
            LastShakeTime = Time.time;
        }

        UWScreenShake.Ensure();
    }

    /// <summary>A message for the scroll (the level-up line).</summary>
    public void ShowMessage(string psMessage)
    {
        fPresentation.AddMessage(psMessage);
    }

    /// <summary>Health, mana or poison changed: the flasks show it. Before Init has handed over the flask pictures there is
    /// nothing to draw yet.</summary>
    public void ShowVitals()
    {
        mOFlasks.Refresh();
    }

    /// <summary>The vitals' KillRewarded: a creature was slain. A dragon nods and the victory fanfare plays for every
    /// creature, with or without a reward (uw1 combat/COMBAT.C:836 player_killed_a sets MUSIC_VICTORY before the
    /// experience is worked out; cleanup plan 2, G5, 2026-11-27 - until then only with a reward, after the
    /// reference's AwardXPKill; the second game always played it).</summary>
    public void ShowKill(bool pbRewarded)
    {
        UWHudDragons.Request(UWHudDragons.NodAnimation);
        UWAudioService.MusicUw1?.Request(UWMusicSelector.FanfareTheme);
    }

    // ------------------------------------------------- Active spells

    // Freeze Time is the session's player's (UWSessionPlayer.IsTimeFrozen, phase E step E3f).

    /// <summary>The active spells changed (the policy refreshes the status after): Roaming Sight's view. SPEED does not make
    /// the player walk faster - UWPlayerPolicyUw1.OnActiveSpellsChanged.</summary>
    public void ShowSpells(bool pbRoamingSight)
    {
        fApplyRoamingSight(pbRoamingSight);
    }

    /// <summary>
    /// Applies or withdraws the detached view of Roaming Sight.
    ///
    /// HERE AND ONLY HERE, because all endings converge in the vitals' spell pass: expiry,
    /// clicking the icon away, sleep and loading a save game. So there can be
    /// no state in which the spell is still running and the camera is already back.
    ///
    /// The component sits on THIS object, i.e. on the player camera. The world position
    /// of the view, however, comes from the BODY: UWCharacter itself hangs on the camera and moves
    /// with its pitch motion.
    /// </summary>
    private void fApplyRoamingSight(bool pbActive)
    {
        // One start for both games (UWRoamingSight.Start, one player host H3); the classic screen's pointer cell.
        if (pbActive)
            UWRoamingSight.Start(gameObject, false, null);
        else
            UWRoamingSight.StopOn(gameObject);
    }

    /// <summary>The feet in zpos steps - the height the original keeps in the player object,
    /// from the motion core since cleanup 4.1 (2026-10-18, UWPlayerMovement.FeetZPos: the params'
    /// height over eight, as phys_affect_player writes it); until then the bottom of the
    /// player capsule's bounds, rounded. The rules that count on the tile grid measure from
    /// here (UWReachRules, UWArmourProtection.PickBodyPart).</summary>
    public int GetFeetZPos()
    {
        UWPlayerMovement lOMovement = UWScene.PlayerMovement;

        return lOMovement != null ? lOMovement.FeetZPos : UWUnits.WorldToZPos(transform.position.y);
    }

    /// <summary>The body's height in zpos steps, from COMOBJ.DAT for the adventurer (23) - what
    /// the original adds to the feet for the top of the body.</summary>
    public int GetBodyHeightZ()
    {
        return UWGameSession.Current != null ? UWGameSession.Current.World.Creatures.PlayerBodyHeightZ : 0;
    }


    // ---------- The game tick

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Character, UWTickStage.Weapon, UWTickStage.WeaponSteps);
    }

    /// <summary>
    /// THE CHARACTER'S STAGE OF THE GAME TICK (phase E step E4-11). Not initialised: no game data was found and the setup
    /// screen is up (UWSetupMenu; every frame threw a NullReferenceException further down, per user, 2026-09-17). Then the
    /// session's player step (UWGameSession.StepPlayer, E4-2): the status when stale, the game clock, the player ticks, the
    /// status pass and the noise, both games' host (step E3c). The weapon is a stage of its own after the physics since
    /// E4b-3 (the original's player_attack in display_scr, after check_physics).
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return mInteraction != null;
    }

    /// <summary>After the player's step the flasks; after the hand's step its pictures (the attack and the hand's steps
    /// are the session's since cleanup plan 2 G-f3d-2: UWSessionAttack.Run, UWGameSession.StepWeaponSteps; this loop ran
    /// them until then, held by the conversation and the modal screens, which the attack's seat answers now).</summary>
    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
        if (peStage == UWTickStage.Weapon)
            return;

        if (peStage == UWTickStage.WeaponSteps)
        {
            mOWeapon.Sync();

            return;
        }

        // The flasks: the redraw of what the session's step moved (UWGameSession.StepFlasks, cleanup plan 2 G-f4c-2) and
        // of the fill (UWFlaskView, cleanup step 4.6).
        mOFlasks.Tick();

        // Until 2026-08-29 a debug counter ran here that raised the hit points by one every
        // second and reset them to 0 on overflow - only so that the flask
        // in the UI moved. It thereby overwrote every real value, which is why
        // damage and the fountain effect had no effect.
    }
}
