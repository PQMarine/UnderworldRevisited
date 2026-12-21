using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE PLAYER'S BLOW ON THE SECOND GAME (UW2 plan phase 4): the first game's button, wind-up, charge and
/// resolution (UWPlayerAttackState, UWPlayerAttack.ResolveMelee) over the second game's player, as UWPlayerMelee and
/// the first game's seat does over Interaction, which does not run here. Classic: Fight chosen, the right button in the
/// view; the pointer's ninth picks the kind and the height. Modern: the attack button, the view's pitch picks it. The
/// blow itself is UWPlayerMelee's, this class its host: the target, the wall, the wear, the blood and the eyes. A bow
/// or sling in the hand does not charge: the idle steps to the hold, the gem at once full and the aiming pointer, and
/// a release in the view shoots (player_attack's fire_mode, UWPlayerMissiles). The special weapons' powers fire after a
/// hit (WeaponPowerOnHit).
/// </summary>
public sealed class UWAttackUw2 : MonoBehaviour, IUWLookHost, IUWTickLoop
{
    public static UWAttackUw2 Current { get; private set; }

    /// <summary>This game's seat at the session's attack (UWAttackScene over this class's Seat; cleanup plan 2 G-f3d-2 - the
    /// attack itself, UWSessionAttack, and its hand, UWSessionPlayer.StepsUw2, are the session's; UWPlayerAttackHost ran it
    /// here since E5d, this class's loop before).</summary>
    private UWAttackScene mOAttack;

    /// <summary>The attack's state (press, kind, charge, the pending blow): the current session player's
    /// (UWSessionPlayer.Attack, G-e3; this component's own until then). Read by the smoke run's swing (E5-0).</summary>
    public UWPlayerAttackState AttackState => UWSessionPlayer.Current.Attack;

    private UWPlayerMelee mOMelee;

    private UWPlayerMissiles mOMissiles;

    private UWHitFeedback mOFeedback;

    /// <summary>The look, the first game's over this host.</summary>
    public UWLookService Look { get; private set; }

    private void Awake()
    {
        Current = this;
        mOFeedback = new UWHitFeedback(this);
        mOMelee = new UWPlayerMelee(this, mOFeedback);
        mOMissiles = new UWPlayerMissiles(this);
        mOAttack = new UWAttackScene(new Seat(this), mOMelee, this);
        mOPending = new UWPendingSpell(new SpellSeat(this));
        Look = new UWLookService(this);
    }

    private void OnDestroy()
    {
        mOAttack?.Leave();

        if (Current == this)
            Current = null;
    }

    // ------------------------------------------------- IUWMeleeHost

    public DataImport GameData => UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null;

    public UWLevelLoader LevelLoader => UWScene.LevelLoader;

    /// <summary>The view's transform: the ray of a look or a use without the pointer.</summary>
    private Transform ViewFacing => UWViewpoint.Current != null ? UWViewpoint.Current.transform : transform;

    private Camera ViewCamera => UWViewpoint.Current;

    public Ray InteractionRay()
    {
        return new Ray(ViewFacing.position, ViewFacing.forward);
    }

    public UWPlayerVitals MeleeVitals => UWSessionPlayer.CurrentVitals;

    public UWInventoryModel MeleeInventory => UWSessionControllerUw2.Current.Inventory;

    public int MeleeAttackBonus => UWPlayerPolicyUw2.Current != null ? UWPlayerPolicyUw2.Current.Valor : 0;

    public int PoisonWeaponShare => UWPlayerPolicyUw2.Current != null ? UWPlayerPolicyUw2.Current.PoisonWeaponShare : 0;

    public void AddMessage(string psMessage)
    {
        UWGameScreenUw2.Say(psMessage);
    }

    public void EquipmentWorn()
    {
        UWSessionPlayer.Current?.Host?.RefreshStatus();
    }

    public bool ShowsFoeCondition => UWGameScreenUw2.Current != null;

    /// <summary>
    /// THE SPECIAL WEAPONS' POWERS (player_attack, UnderworldExhumed uw2 combat/COMBAT.C:790; per user 2026-11-19): after a
    /// hit that fires (UWCombatVariantUw2.PowerFires). Powers 1 to 4 need a creature (IsMobElem; tx is its square): 1 heals
    /// the player by the damage done (only with tx > 0), 2 sp_ward_undead, 3 a fireball on its square (tx > 0), 4 sp_hold -
    /// the spells with the player as caster. 5 and 6 on a door: the Open spell's pick, then OpenDoor.
    /// </summary>
    public void WeaponPowerOnHit(int piPower, UWEntityInfo pOTarget, int piDamageDone)
    {
        UWObject lOTarget = pOTarget != null ? pOTarget.ObjectData : null;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWWorld lOWorld = lOLoader != null ? UWWorld.Of(lOLoader) : null;

        if (lOTarget == null || lOWorld == null)
            return;

        UWCritter lOCritter = pOTarget.GetComponentInParent<UWCritter>();
        bool lbCreature = lOCritter != null;
        int liTileX = lOTarget.TileX;
        UWCombatLog lOLog = UWCombatLog.Recording;
        UWCombatParty lOParty = lOLog == null ? UWCombatParty.None
            : lbCreature ? UWCombatLog.PartyOf(((IUWCombatLogged)lOCritter).LoggedActor) : UWCombatLog.ThingParty(lOTarget.ID);

        switch (piPower)
        {
            case UWCombatVariantUw2.HealPower:
                if (lbCreature && liTileX > 0 && MeleeVitals != null)
                {
                    int liBefore = MeleeVitals.CurrentHP;

                    MeleeVitals.Heal(piDamageDone);
                    lOLog?.WeaponPower(piPower, lOParty, MeleeVitals.CurrentHP - liBefore);
                }

                break;

            case UWCombatVariantUw2.WardUndeadPower:
            case UWCombatVariantUw2.HoldPower:
                IUWSpellHost lIHost = lbCreature ? fPowerSpellHost(lOWorld) : null;

                if (lIHost != null
                    && UWTargetSpellRulesUw2.Cast(piPower == UWCombatVariantUw2.HoldPower ? UWTargetSpellRulesUw2.Paralyze : UWTargetSpellRulesUw2.SmiteUndead,
                        lOTarget, lIHost))
                    lOLog?.WeaponPower(piPower, lOParty);

                break;

            case UWCombatVariantUw2.FireballPower:
                if (lbCreature && liTileX > 0 && lOLoader.CurrentLevel != null)
                {
                    lOLog?.WeaponPower(piPower, lOParty);
                    UWAreaSpellRulesUw2.WeaponFireball(lOWorld, lOLoader.CurrentLevel.GetTile(liTileX, lOTarget.TileY));
                }

                break;

            case UWCombatVariantUw2.OpenDoorPower:
            case UWCombatVariantUw2.EveryHitPower:
                UWDoor lODoor = pOTarget.IsDoor ? pOTarget.GetComponentInParent<UWDoor>() : null;

                if (lODoor == null)
                    break;

                UWObjectSpellUw2.OpenByWeapon(lOTarget, pOTarget, lOLoader.CurrentLevel, this);
                lODoor.Open(UWTrapRules.Setter.Player);
                lOLog?.WeaponPower(piPower, lOParty);

                break;
        }
    }

    /// <summary>The player as the caster of a power's spell (sp_ward_undead and sp_hold with src 1).</summary>
    private static IUWSpellHost fPowerSpellHost(UWWorld pOWorld)
    {
        return UWPlayerCasting.Host;
    }

    public void ShowFoeCondition(int piHitPoints, int piTableHitPoints, string psName)
    {
        UWGameScreenUw2.Current.ShowEyes(piHitPoints, piTableHitPoints, psName);
    }

    // ------------------------------------------------- IUWMissileHost

    /// <summary>player_settr in the classic scheme; the modern one shoots where the free pointer points, else
    /// along the crosshair, as on the first game.</summary>
    public void AimMissile(int piSpeedByte, out int piHeading, out int piPitch)
    {
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        if (!UWGameScreenUw2.IsModernScheme && lOScreen != null)
        {
            lOScreen.PointerInMissileWindow(UWPointer.Position, out int liX, out int liY);
            UWPlayerThrow.GetMissileAimUw2(liX, liY, out piHeading, out piPitch);

            return;
        }

        // Free is out of the look (UWPointer.IsLookLocked): the system pointer stays captured in the running game, ours
        // is the pointer.
        Ray lORay = !UWPointer.IsLookLocked && UWPointer.HasMouse && ViewCamera != null
            ? ViewCamera.ScreenPointToRay(UWPointer.Position) : InteractionRay();

        UWMissiles.AimFromDirection(lORay.direction, piSpeedByte, out piHeading, out piPitch);
    }

    public void AddGeneralMessage(int piIndex)
    {
        AddMessage(UWText.Block(GameData, 1, piIndex, string.Empty));
    }

    // ------------------------------------------------- The spell waiting in the hand (UWPendingSpell, E6b)

    /// <summary>release_missile's "There is not enough room to release that spell." (string 0x10F of block 1).</summary>
    private const int NoRoomForSpellString = 0x10F + 1;

    /// <summary>The second game's waiting spell, a missile for its aim or a target spell for its target: both games'
    /// UWPendingSpell over this class's SpellSeat (cleanup plan 2 phase E2 step E6b, 2026-12-10; this class's own copy of
    /// the state, the click, the release and the take until then).</summary>
    private UWPendingSpell mOPending;

    public UWPendingSpell PendingSpell => mOPending;

    /// <summary>The click belongs to the waiting spell or the waiting use: while one waits, and in the frame its click
    /// released or spent it - no blow and no look start from that click.</summary>
    public bool SpellTookClick => (mOPending != null && mOPending.TookClick) || fUseOn.IsOnPointer || fUseOn.TookClickThisFrame;

    /// <summary>The frame a right press put the thing on the pointer into the world.</summary>
    private int miDropFrame = -1;

    /// <summary>
    /// THE PRESS THAT PUTS THE POINTER'S THING DOWN IS NO BLOW (per user 2026-11-18: with the fight mode on, ours wound
    /// up the weapon as well): mous_in_3d with GameInputMode 1 hands the press to DoSpecialActions(0x17) and waits for
    /// the button to come up (mouse_release), player_3dattack never sees it. The view drops the thing in its Update,
    /// so a later Update here found the pointer empty and aimed.
    /// </summary>
    public void TakeDropPress()
    {
        miDropFrame = Time.frameCount;
    }

    // ------------------------------------------------- A target spell waiting for its target (UW2 plan G1 part D)

    /// <summary>"You cannot reach that." (string 0x6B of block 1, mous_in_3d's target mode).</summary>
    public const int CannotReachString = 0x6B + 1;

    /// <summary>nail_1area's target mode (GameInputMode 2, force_mouse_cursor(0x1076)): a class 7 spell waits for the
    /// clicked thing - or a carried thing used on another on this game's pointer (UseThing, UWPlayerUseOn), the same
    /// input mode.</summary>
    public bool IsTargetSpellWaiting => (mOPending != null && mOPending.IsTargetSpellPending) || fUseOn.IsOnPointer;

    // ------------------------------------------------- A carried thing used on another (UW2 plan G4 part A)

    /// <summary>
    /// UseThing's wait (uw2 obj/OBJUSE.C) is UWPlayerUseOn's since cleanup plan 2's E7d, for both games: the thing, the
    /// question, the click's sequence and the end. Here what this game's pointer reads of it: its click (fUpdateSpellAim,
    /// ApplyWaitingUseOn, ApplyTargetToItem); the reach is UWPlayerReach's (E7f). In the modern scheme the bag
    /// windows hold the thing and read its click (UWModernBagDrag), and nothing of it waits here.
    /// </summary>
    private static UWPlayerUseOn fUseOn => UWPlayerUseOn.Current;

    /// <summary>A missile or a target spell waits, or a carried thing for what it is used on.</summary>
    public bool IsAnySpellWaiting => (mOPending != null && mOPending.IsTargeting) || fUseOn.IsOnPointer;

    /// <summary>Escape lets a waiting target spell go, its mana unpaid, and a waiting use-on ends.</summary>
    public void CancelSpellTarget()
    {
        mOPending.CancelTarget();

        if (fUseOn.IsOnPointer)
            fUseOn.Cancel();
    }

    /// <summary>
    /// mous_in_inv's case 2 (uw2 ui/INTERACT.C): the waiting spell or use on a thing in the inventory, clicked on the
    /// classic page or in the modern bags - no reach to test. A creature spell finds no creature there and ends unpaid; the
    /// thing spells work on it as in the world (UWObjectSpellUw2, carried); a waiting use goes to its actor. False when
    /// neither waits.
    /// </summary>
    public bool ApplyTargetToItem(UWObject pOItem)
    {
        if (pOItem == null)
            return false;

        if (fUseOn.IsOnPointer)
        {
            fUseOn.ApplyOnCarried(pOItem);

            return true;
        }

        return mOPending.ResolveInInventory(pOItem, UWPendingSpellState.InventoryPolicy.Modern)
            == UWPendingSpellState.InventoryClickOutcome.CastOnItem;
    }

    /// <summary>target_spells (minors 0 to 7) or obj_spells (8 to 15) on the thing (the spell taken by UWPendingSpell); the
    /// held mana is paid when the handler took.</summary>
    private void fCastTargetOn(int piMinor, int piHeldMana, IUWSpellHost pIHost, UWObject pOTarget, UWEntityInfo pOEntity,
        bool pbCarried)
    {
        bool lbTook;

        if (piMinor == UWObjectSpellRulesUw2.StudyMonster)
            lbTook = fStudyMonster(pOTarget, pIHost);
        else if (piMinor < UWTargetSpellRulesUw2.LastCreatureSpell)
            lbTook = UWTargetSpellRulesUw2.Cast(piMinor, pOTarget, pIHost);
        else
            lbTook = UWObjectSpellUw2.Cast(piMinor, pOTarget, pOEntity, pbCarried, this, pIHost);

        if (lbTook && piHeldMana > 0 && pIHost != null)
            pIHost.SpendMana(piHeldMana);
    }

    /// <summary>The modern use key with a key or a lockpick waiting on this game's pointer: it goes on what the crosshair
    /// or the free pointer shows, as the click would (per user 2026-11-13: in the modern scheme E said "not yet"). False
    /// when none waits.</summary>
    public bool ApplyWaitingUseOn()
    {
        if (!fUseOn.IsOnPointer || fBusy || fUseOn.BeganThisFrame)
            return false;

        fApplyUseOnWherePointed();

        return true;
    }

    /// <summary>The waiting use's click goes where the waiting spell's does (fSpellRay): the classic pointer in the view,
    /// the modern free pointer, or the crosshair in the look.</summary>
    private void fApplyUseOnWherePointed()
    {
        if (!UWGameScreenUw2.IsModernScheme || (!UWPointer.IsLookLocked && UWPointer.HasMouse))
            fUseOn.ApplyAt(UWPointer.Position);
        else
            fUseOn.ApplyAtCrosshair();
    }

    /// <summary>sp_study_monster: its lines on a creature, a skull or a wisp (UWObjectSpellRulesUw2.StudyLines); anything
    /// else and it does not take.</summary>
    private bool fStudyMonster(UWObject pOTarget, IUWSpellHost pIHost)
    {
        int liHitPoints = pIHost != null && pIHost.World != null && UWObjectIds.Major(pOTarget.ID) == UWObjectIds.CreatureMajorClass
            ? pIHost.World.CreatureHitPoints(UWWorldCreatures.IndexOf(pIHost.World, pOTarget)) : 0;
        System.Collections.Generic.List<string> lOLines = UWObjectSpellRulesUw2.StudyLines(GameData, pOTarget, liHitPoints);

        if (lOLines == null)
            return false;

        foreach (string lsLine in lOLines)
            AddMessage(lsLine);

        return true;
    }

    /// <summary>The ray the waiting spell's click goes along: the classic pointer in the view, the modern free pointer, or
    /// the crosshair in the look.</summary>
    private Ray fSpellRay()
    {
        Camera lOCamera = ViewCamera;

        if (lOCamera == null)
            return InteractionRay();

        if (!UWGameScreenUw2.IsModernScheme || (!UWPointer.IsLookLocked && UWPointer.HasMouse))
            return lOCamera.ScreenPointToRay(UWPointer.Position);

        return InteractionRay();
    }

    /// <summary>The click that aims the waiting spell (UWPendingSpell.UpdateTargeting), or the waiting use's: the classic
    /// right button in the view, the modern left button under the free pointer (not on a window) or the attack button
    /// through the crosshair.</summary>
    private void fUpdateSpellAim()
    {
        if (!fUseOn.IsOnPointer)
        {
            mOPending.UpdateTargeting();

            return;
        }

        if (!fBusy && !fUseOn.BeganThisFrame && fTryReadSpellClick(out Ray _))
            fApplyUseOnWherePointed();
    }

    /// <summary>The waiting spell's or use's click this frame and its ray (fSpellRay).</summary>
    private bool fTryReadSpellClick(out Ray pORay)
    {
        pORay = default(Ray);

        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        if (lOScreen == null)
            return false;

        if (UWGameScreenUw2.IsModernScheme)
        {
            // THE LEFT BUTTON UNDER THE FREE POINTER, as on the first game (UWModernUiScheme.TryGetSpellTargetPoint; per
            // user 2026-11-12: cast from the hollow with the runes open, the click did not release it - the runes and the
            // bags hold the world's attack button) - or the attack button in the look. On a window the window has the
            // click: the rune page and the hollow, the bags, the bar.
            bool lbFree = !UWPointer.IsLookLocked && UWPointer.HasMouse;
            bool lbPressed = lbFree ? UWMouseButtons.LeftPressed : fModernAttack != null && UWMouseButtons.PressedFree(fModernAttack);

            if (!lbPressed || (lbFree && lOScreen.IsOverModernWindow(UWPointer.Position)))
                return false;

            pORay = fSpellRay();

            return true;
        }

        Mouse lOMouse = UWMouseButtons.GameMouse;

        if (lOMouse == null || !UWPointer.Pressed(lOMouse.rightButton) || !lOScreen.IsInView(UWPointer.Position))
            return false;

        pORay = fSpellRay();

        return true;
    }

    public void ReportSpellHit(UWEntityInfo pOTarget, UWDamageable pODamageable, Vector3 pOPoint)
    {
        mOFeedback.ReportSpellHit(pOTarget, pODamageable, pOPoint);
    }

    public int GetThrownMissileBaseDamage(int piObjectId)
    {
        return mOMissiles.GetThrownMissileBaseDamage(piObjectId);
    }

    public int GetThrownMissileDamageType(int piObjectId)
    {
        return mOMissiles.GetThrownMissileDamageType(piObjectId);
    }

    // ------------------------------------------------- IUWLookHost

    public void AddLookLine(string psLine)
    {
        AddMessage(psLine);
    }

    public string GetGeneralMessage(int piIndex)
    {
        return UWText.Block(GameData, 1, piIndex, string.Empty);
    }

    public void ShowPagedText(string psText, params string[] psLeading)
    {
        foreach (string lsLine in psLeading)
        {
            if (!string.IsNullOrEmpty(lsLine))
                AddMessage(lsLine);
        }

        AddMessage(psText);
    }

    /// <summary>A critical hit on the player wears the piece of the part.</summary>
    public void WearOnCriticalHit(int piPart)
    {
        mOMelee.WearOnCriticalHit(piPart);
    }

    /// <summary>The bow is drawn: the aiming pointer, and a release shoots.</summary>
    public bool IsAiming => mOAttack != null && UWGameSession.Current.Attack.IsAiming;

    private static bool fModal => UWGameScreenUw2.IsModalOpen;

    /// <summary>The attack waits; the modern game menu and its layout editor hold the world as for the first game's
    /// Interaction (UWControlScheme.IsWorldInputBlocked; per user at the test of 198, 2026-11-24).</summary>
    private static bool fBusy => UWConversationScreenUw2.IsOpen || UWMapScreenUw2.IsOpen || UWGameScreenUw2.IsOptionsOpen || UWGameScreenUw2.IsAskingCount
        || (UWControlScheme.Shared != null && UWControlScheme.Shared.IsWorldInputBlocked)
        || UWGameScreenUw2.IsAskingYesNo || UWGameScreenUw2.IsWaitingForPage
        || UWRoamingSight.IsAnyRunning || UWSessionPlayer.CurrentParalysedUw2 || UWSessionPlayer.CurrentAsleepInVoidUw2;

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.AttackUw2);
    }

    /// <summary>The attack's stage of the game tick (phase E step E4-11): before the session's attack (UWSessionAttack.Run,
    /// cleanup plan 2 G-f3d-2 - this loop ran it until then) the waiting spell's or use's click, under the same holds.</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        fRunLoop();

        return false;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    private void fRunLoop()
    {
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;
        UWPlayerPolicyUw2 lOVitals = UWPlayerPolicyUw2.Current;

        if (lOScreen == null || lOVitals == null || lOVitals.Vitals == null)
            return;

        // A SCREEN OF ITS OWN STOPS THE BLOW WHERE IT IS (per user 2026-11-18: spoken to with the weapon drawn back,
        // ours let the blow go during the talk; the original strikes only after it): player_attack does not run while
        // a conversation, the map, the options or a prompt has the game - nothing charges, nothing is released, and
        // afterwards the button as it is then decides. Until then the open screen counted as a let-go button.
        if (fModal)
            return;

        fUpdateSpellAim();
    }

    /// <summary>The attack's holds (Seat.HoldsAttack): a screen of its own, and no screen or no vitals yet.</summary>
    private static bool fHoldsAttack
    {
        get
        {
            UWPlayerPolicyUw2 lOVitals = UWPlayerPolicyUw2.Current;

            return fModal || UWGameScreenUw2.Current == null || lOVitals == null || lOVitals.Vitals == null;
        }
    }

    // ------------------------------------------------- The seat at the waiting spell (IUWSpellSeat, E6b)

    /// <summary>
    /// THE SECOND GAME'S SEAT AT THE WAITING SPELL (cleanup plan 2 E6b): the click (fTryReadSpellClick) while the game's
    /// screens leave the world (fBusy), the aim (AimMissile: player_settr in the classic scheme, the free pointer or the
    /// crosshair in the modern one), a
    /// target with its record, and study monster, target_spells and obj_spells with the held mana.
    /// </summary>
    private sealed class SpellSeat : IUWSpellSeat
    {
        private readonly UWAttackUw2 mOOwner;

        public SpellSeat(UWAttackUw2 pOOwner)
        {
            mOOwner = pOOwner;
        }

        public bool IsBusy => fBusy;

        public bool TryReadClick(out Ray pORay)
        {
            return mOOwner.fTryReadSpellClick(out pORay);
        }

        public bool AimIsLocked => UWPointer.IsLookLocked;

        /// <summary>player_settr's aim, the click's ray aside: the classic pointer in the missile window, the modern free
        /// pointer or the crosshair (the click's own ray in both).</summary>
        public void AimMissile(Ray? pOAim, int piSpeedByte, out int piHeading, out int piPitch)
        {
            mOOwner.AimMissile(piSpeedByte, out piHeading, out piPitch);
        }

        public IUWMissileHost Shooter => mOOwner;

        public int NoRoomString => NoRoomForSpellString;

        public int CannotReachString => UWAttackUw2.CannotReachString;

        public bool Accepts(UWEntityInfo pOTarget)
        {
            return pOTarget.ObjectData != null;
        }

        public void CastOnTarget(int piMinor, int piMajor, int piHeldMana, IUWSpellHost pIHost, UWObject pOTarget,
            UWEntityInfo pOEntity, bool pbCarried)
        {
            mOOwner.fCastTargetOn(piMinor, piHeldMana, pIHost, pOTarget, pOEntity, pbCarried);
        }
    }

    // ------------------------------------------------- The seat (IUWAttackSeat, E5d)

    /// <summary>
    /// THE SECOND GAME'S SEAT AT THE ATTACK (cleanup plan 2 E5d; this class's IUWAttackHost in E5c): the fight button -
    /// the modern attack action, the classic right button -, where its press aims, the pointer in the classic view, the
    /// screens that keep the button up (fBusy), what else may take the press (a waiting spell, a drop, the fight command
    /// off), the hand's fight command and modal screens. player_weapon's kind at the begin and the status before the blow
    /// are the session's attack's since G-f3d-2.
    /// </summary>
    private sealed class Seat : IUWAttackSeat
    {
        private readonly UWAttackUw2 mOOwner;

        public Seat(UWAttackUw2 pOOwner)
        {
            mOOwner = pOOwner;
        }

        public bool HoldsWeapon => false;

        /// <summary>A screen of its own stops the blow where it is (fRunLoop); without the screen or the vitals the attack
        /// does not run.</summary>
        public bool HoldsAttack => fHoldsAttack;

        /// <summary>The hand's fight command: the modern scheme has no fight icon (R chooses the command there); a modern
        /// conversation puts the weapon away while it is open (the screen's fUpdateWeapon until G-f3d-2).</summary>
        public bool FightCommand => UWSessionControllerUw2.Current.Command == UWCommandMode.Fight
            && !(UWGameScreenUw2.IsModernScheme && UWConversationScreenUw2.IsOpen);

        public bool IsModal => UWGameScreenUw2.IsModalOpen;

        public bool IsBusy => fBusy;

        public UWAttackFrameInput ReadDevices()
        {
            return fReadDevices(UWGameScreenUw2.Current);
        }

        public float UpInView(Vector2 pOPointer)
        {
            return UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.ViewHeightOf(pOPointer) : 0.5f;
        }

        public float AcrossInView(Vector2 pOPointer)
        {
            return UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.ViewAcrossOf(pOPointer) : 0.5f;
        }

        /// <summary>A classic press counts with the fight command on (player_attack's swing comes from the 3D view's fight
        /// mode); not the click a spell or a drop took.</summary>
        public bool PressFree(in UWAttackFrameInput pOFrame)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            return !mOOwner.SpellTookClick && mOOwner.miDropFrame != Time.frameCount && lOScreen != null && fCanAim(lOScreen)
                && (UWGameScreenUw2.IsModernScheme || (UWSessionPlayer.Current != null && UWSessionPlayer.Current.IsWeaponDrawn));
        }

        public bool CanBegin(in UWAttackFrameInput pOFrame)
        {
            return UWGameScreenUw2.Current != null && fCanAim(UWGameScreenUw2.Current);
        }

        public void OnLetGo()
        {
        }
    }

    /// <summary>clear_fight_state: a blow under way ends here.</summary>
    public void ClearFight()
    {
        UWGameSession.Current.Attack.Clear();
    }

    private static bool fCanAim(UWGameScreenUw2 pOScreen)
    {
        return !fBusy && UWSessionControllerUw2.Current.Inventory != null && UWSessionControllerUw2.Current.Inventory.CursorItem == null;
    }

    private static InputAction fModernAttack => UWControlScheme.SharedControls != null ? UWControlScheme.SharedControls[UWAct.ModernAttack] : null;

    /// <summary>
    /// The fight button from the devices (UWAttackFrameInput; E5-0): its press and hold - the modern attack action, the
    /// classic right button -, where the press aims (the modern world and not one of its windows, or the classic view),
    /// where a shot may go off (the modern world and not one of its windows - E5 candidate 5, 2026-12-09, as the first
    /// game's; anywhere until then -, the classic view; the pad wherever). The kind is the attack's (E5d).
    /// </summary>
    private static UWAttackFrameInput fReadDevices(UWGameScreenUw2 pOScreen)
    {
        bool lbModern = UWGameScreenUw2.IsModernScheme;
        bool lbInView = pOScreen != null && pOScreen.IsInView(UWPointer.Position);
        bool lbModernWorld = UWModernUi.Session == null || UWModernUi.Session.World.IsMouseInWorld;
        UWAttackFrameInput lOFrame = new UWAttackFrameInput
        {
            WentDown = fWentDown(),
            Held = fHeld(),
            PointerAimsAtWorld = lbModern ? lbModernWorld : lbInView,
            Column = UWAttackFrameInput.NoColumn
        };

        if (lOFrame.WentDown)
        {
            // THE MODERN BLOW AIMS AT THE WORLD, as the first game's (UWModernUiScheme.PressAimsAtWorld: a click on a
            // window with the free pointer does not strike; per user 2026-11-23, "the same mechanisms as UW1").
            lOFrame.FromPad = lbModern && fModernAttack != null && UWGamepad.IsFromGamepad(fModernAttack);
            lOFrame.AimsAtWorld = lbModern
                ? lOFrame.FromPad || lbModernWorld
                : lbInView;
        }

        lOFrame.PointerInWorld = lOFrame.AimsAtWorld;

        return lOFrame;
    }

    private static bool fWentDown()
    {
        if (UWGameScreenUw2.IsModernScheme)
            return fModernAttack != null && UWMouseButtons.PressedFree(fModernAttack);

        return UWMouseButtons.GameMouse != null && UWPointer.Pressed(UWMouseButtons.GameMouse.rightButton);
    }

    private static bool fHeld()
    {
        if (UWGameScreenUw2.IsModernScheme)
            return fModernAttack != null && fModernAttack.IsPressed();

        return UWPointer.HasMouse && UWPointer.RightHeld;
    }

}
