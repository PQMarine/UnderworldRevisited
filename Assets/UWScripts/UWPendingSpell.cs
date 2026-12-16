using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// WHERE THE PLAYER SITS, for a spell waiting in the hand (cleanup plan 2 phase E2 step E6b, 2026-12-10): what is each
/// game's own around the one waiting spell - which click aims it, where a missile's aim comes from, who shoots, the
/// reach of a target (D37: per game until E7's one reach service), the strings, and the cast on the target. The first
/// game's is UWSpellSeatUw1 over Interaction, the second game's UWAttackUw2's.
/// </summary>
public interface IUWSpellSeat
{
    /// <summary>The game's screens hold the world: a waiting spell takes no click (the second game's conversation, map,
    /// options, questions, pages, paralysis; the first game's Interaction does not tick it then).</summary>
    bool IsBusy { get; }

    /// <summary>The click that aims the waiting spell, and the ray it goes along: the classic right button in the view,
    /// the modern left button under the free pointer (not on a window) or the attack button through the crosshair.
    /// False without such a click this frame.</summary>
    bool TryReadClick(out Ray pORay);

    /// <summary>Whether the modern aim is the crosshair now (a missile flies at once after its cast, AfterModernCast).</summary>
    bool AimIsLocked { get; }

    /// <summary>The missile's heading and pitch: the classic pointer in the view window, else along pOAim (the click's
    /// ray), else along the view.</summary>
    void AimMissile(Ray? pOAim, int piSpeedByte, out int piHeading, out int piPitch);

    /// <summary>Who shoots the missile and hears its lines.</summary>
    IUWMissileHost Shooter { get; }

    /// <summary>"There is not enough room to release that spell." in this game's block 1.</summary>
    int NoRoomString { get; }

    /// <summary>"You cannot reach that." in this game's block 1.</summary>
    int CannotReachString { get; }

    /// <summary>A target under the click that the spell may take at all (the second game asks for its record).</summary>
    bool Accepts(UWEntityInfo pOTarget);

    /// <summary>The taken target spell on its target: the game's handlers (the first game's class 11 or 7, the second
    /// game's study monster, target_spells and obj_spells, its held mana paid when the handler took). pOEntity is null for
    /// a carried thing.</summary>
    void CastOnTarget(int piMinor, int piMajor, int piHeldMana, IUWSpellHost pIHost, UWObject pOTarget, UWEntityInfo pOEntity,
        bool pbCarried);
}

/// <summary>
/// A SPELL WAITING FOR ITS TARGET, ONCE FOR BOTH GAMES (cleanup step 5.14, 2026-10-22: out of Interaction; cleanup plan 2
/// phase E2 step E6b, 2026-12-10: the second game's copy in UWAttackUw2 onto it): the waiting state (the core's
/// UWPendingSpellState), the click that gives a projectile its direction or a target spell its object, the release with
/// the mana paid only when the missile found room, the target take with the reach, the cast on a thing clicked in the
/// inventory (B17's one rule, UWPendingSpellState.InventoryPolicy), the modern scheme's prompt or flight after a cast,
/// the target pointer, and Escape. What is each game's own is its seat (IUWSpellSeat). The first game's Interaction ticks
/// UpdateTargeting in its Update's order (after the use mode, before the compass), the second game's UWAttackUw2 at its
/// attack stage.
/// </summary>
public sealed class UWPendingSpell
{
    private readonly IUWSpellSeat mISeat;

    private readonly UWPendingSpellState mOState = new UWPendingSpellState();

    /// <summary>The frame a spell began to wait: the click that cast it does not release it too.</summary>
    private int miBeganFrame = -1;

    /// <summary>The frame a click released or spent the waiting spell: no blow and no look start from it.</summary>
    private int miClickFrame = -1;

    public UWPendingSpell(IUWSpellSeat pISeat)
    {
        mISeat = pISeat;
    }

    /// <summary>The running game's waiting spell: the second game's attack host's, the first game's Interaction's; null
    /// without a world.</summary>
    public static UWPendingSpell Current
    {
        get
        {
            if (UWGameSession.Current != null && UWGameSession.Current.Game.Game == UWGame.Uw2)
                return UWAttackUw2.Current != null ? UWAttackUw2.Current.PendingSpell : null;

            Interaction lOInteraction = UWScene.Interaction;

            return lOInteraction != null ? lOInteraction.PendingSpell : null;
        }
    }

    /// <summary>The waiting state, for the self-checks' view of it.</summary>
    public UWPendingSpellState State => mOState;

    /// <summary>Is a spell currently waiting for its target? This applies to both kinds: a projectile waits for the
    /// DIRECTION, a target spell for a clicked OBJECT.</summary>
    public bool IsTargeting => mOState.IsTargeting;

    /// <summary>A missile waits for its aim (do_spell's GameInputMode 3 with the aiming pointer).</summary>
    public bool IsProjectileWaiting => mOState.ProjectileId >= 0;

    /// <summary>Is a spell waiting for an object instead of a direction? The cursor is a different one then.</summary>
    public bool IsTargetSpellPending => mOState.IsTargetSpellPending;

    /// <summary>The click belongs to the waiting spell: while one waits, and in the frame a click released or spent it.</summary>
    public bool TookClick => IsTargeting || miClickFrame == Time.frameCount;

    /// <summary>The original's pointer while a spell waits: the target pointer for an object, the aiming pointer for a
    /// direction. A drawn launcher shows the aiming one too, which is the callers' business.</summary>
    public int Cursor => mOState.IsTargetSpellPending ? UWHudRunes.TargetSpellCursor : UWHudRunes.SpellTargetCursor;

    /// <summary>
    /// Remembers the spell until the player clicks the direction.
    ///
    /// THE TABLE VALUE IS THE BASE VALUE FOR THE ROLL, not the damage - for the fireball twenty-eight, so fifteen on
    /// average: a projectile hit goes through the same calculation as a sword swing (missile_thwack -> do_damage rolls it,
    /// UWAttackResolution.Missile, with charge 0x80, since cleanup step 4.9b, 2026-10-18). The mana a rune-cast projectile
    /// costs is paid only when it is released (Release).
    /// </summary>
    public void BeginProjectile(int piProjectileId, int piBaseDamage, int piSpeedByte, int piManaCost)
    {
        mOState.BeginProjectile(piProjectileId, piBaseDamage, piSpeedByte, piManaCost);
        miBeganFrame = Time.frameCount;
    }

    /// <summary>Remembers a target spell until the player clicks its target: major class 7 targets creatures, 11 things
    /// and doors; the second game's holds its mana (nail_1area, mspell_mused) and the host that casts it.</summary>
    public void BeginTarget(int piMajorClass, int piMinorClass, int piHeldMana = 0, IUWSpellHost pIHost = null)
    {
        mOState.BeginTarget(piMajorClass, piMinorClass, piHeldMana, pIHost);
        miBeganFrame = Time.frameCount;
    }

    /// <summary>
    /// THE MODERN SCHEME'S AIM (per user, 2026-10-04: the right button frees the pointer, the left gives the target)
    /// when the player's spell begins to wait (UWPlayerSpellHost's begins, both games since
    /// cleanup plan 2 E6d, D39 (a); the first game asked after the cast until then, from the runes, the action bar and a
    /// wand from the bags, so its debug list and item spells outside the bags waited for a click): a projectile with the
    /// aim locked flies at once along the crosshair - one aims with the view already; free, or a target spell (Open,
    /// Remove Trap, Name Enchantment, on the world or a bag slot), says "choose a target" and waits for the click, the
    /// original's target pointer showing (duplication audit G11: the second game said nothing until 2026-11-26). Where
    /// the scheme's cast waits for the click that aims it (the classic one, UWUiSchemePolicy), nothing happens here - the
    /// original has its pointer for it. Escape lets either go.
    /// </summary>
    public void AfterModernCast()
    {
        if (!UWControlScheme.Ui.Policy.ProjectileFliesWhenPointerLocked || !IsTargeting)
            return;

        if (IsTargetSpellPending || !mISeat.AimIsLocked)
            mISeat.Shooter.AddMessage(UWText.T("prompt.choose_target"));
        else
            Fire();
    }

    /// <summary>Sends a waiting projectile spell off at once along the view - for wands, whose click already gave the
    /// direction, and the modern locked aim.</summary>
    public void Fire()
    {
        if (IsProjectileWaiting)
            fRelease(null);
    }

    /// <summary>Escape: a waiting spell is let go - a projectile's mana unpaid, a target spell's held mana unpaid (the
    /// first game's target spell paid at its cast).</summary>
    public void Cancel()
    {
        mOState.Cancel();
    }

    /// <summary>The waiting missile alone is let go, its mana unpaid - Escape on the second game's missile.</summary>
    public void CancelProjectile()
    {
        mOState.CancelProjectile();
    }

    /// <summary>The waiting target spell alone is let go, its held mana unpaid.</summary>
    public void CancelTarget()
    {
        mOState.CancelTarget();
    }

    /// <summary>The OBJECTS.DAT tables, for a spell projectile's damage type.</summary>
    private UWObjectProperties fObjectProperties => mISeat.Shooter.GameData != null ? mISeat.Shooter.GameData.ObjectProperties : null;

    /// <summary>
    /// The click that aims or spends the waiting spell, once a frame at the game's place for it. True as long as a spell
    /// waits (the click is the spell's, also when it is not given yet); the seat's screens may hold it, and the frame the
    /// spell began to wait gives it no click.
    /// </summary>
    public bool UpdateTargeting()
    {
        if (!IsTargeting)
            return false;

        if (mISeat.IsBusy || miBeganFrame == Time.frameCount || !mISeat.TryReadClick(out Ray lORay))
            return true;

        if (mOState.IsTargetSpellPending)
            fApplyTargetAlong(lORay);
        else
            fRelease(lORay);

        return true;
    }

    /// <summary>
    /// THE TARGET MODE (mous_in_3d's GameInputMode 2, INTERACT.C in both games): the thing under the click (pick_3d; ours
    /// UWWorldPicker's spell target, the pickable thing first - behind a blood pool if need be -, else whatever the look
    /// hits) - nothing there and the spell keeps waiting; out of the reach (InPickRange, UWPlayerReach) "You cannot reach
    /// that." and it keeps waiting; else the spell is spent on it and the game's handler prints its own outcome. Until
    /// 2026-10-12 the first game spent it on every click, from as far as one could look.
    /// </summary>
    private void fApplyTargetAlong(Ray pORay)
    {
        UWEntityInfo lOTarget = UWWorldPicker.Measure(pORay).SpellTarget;

        if (lOTarget == null || !mISeat.Accepts(lOTarget))
            return;

        // InPickRange and BlockingTerrain for a target spell's target: the use reach, which Telekinesis lifts, the same
        // in both games (UWPlayerReach, E7f; the seat's row until then).
        if (UWReachMeasure.ForUse(lOTarget, false) != UWPlayerReach.Result.Reached)
        {
            mISeat.Shooter.AddGeneralMessage(mISeat.CannotReachString);

            return;
        }

        miClickFrame = Time.frameCount;
        mOState.TakeTarget(out int liMinor, out int liMajor, out int liHeld, out IUWSpellHost lIHost);
        mISeat.CastOnTarget(liMinor, liMajor, liHeld, lIHost, lOTarget.ObjectData, lOTarget, false);
    }

    /// <summary>
    /// A click into the inventory while a target spell waits - B17's one rule (UWPendingSpellState.DecideInventoryClick)
    /// with the policy of the inventory that was clicked: the classic page loses the spell on no thing (both games'
    /// originals), the modern bags keep it waiting. On a thing the game's handler takes it as carried (Name Enchantment
    /// identifies what you carry; per user 2026-09-10 a miss there says nothing, and the click still does what it
    /// otherwise does - the caller's).
    /// </summary>
    public UWPendingSpellState.InventoryClickOutcome ResolveInInventory(UWObject pOItem, UWPendingSpellState.InventoryPolicy pePolicy)
    {
        UWPendingSpellState.InventoryClickOutcome leOutcome = UWPendingSpellState.DecideInventoryClick(pePolicy,
            mOState.IsTargetSpellPending, pOItem != null);

        if (leOutcome == UWPendingSpellState.InventoryClickOutcome.Lost)
            mOState.CancelTarget();
        else if (leOutcome == UWPendingSpellState.InventoryClickOutcome.CastOnItem)
        {
            miClickFrame = Time.frameCount;
            mOState.TakeTarget(out int liMinor, out int liMajor, out int liHeld, out IUWSpellHost lIHost);
            mISeat.CastOnTarget(liMinor, liMajor, liHeld, lIHost, pOItem, null, true);
        }

        return leOutcome;
    }

    /// <summary>
    /// release_missile for the player (both games' MISSILE.C spell_fire): the missile leaves along the seat's aim - the
    /// classic pointer in the view window (player_settr), the modern click's ray or the view - from the start radii + 4
    /// eighths ahead of the feet, five sixths of the height up; no room there means no spell, its string, and nothing paid
    /// (per user 2026-09-24: in a narrow corridor one has to aim nearer the middle in the original). Only a missile that
    /// flies pays the mana the cast held (Class5ProjectileSpells keeps it in SpellManaCost). Either way the spell no longer
    /// waits. The launch sound is the game's (IUWCombatVariant.SpellMissileLaunchSound).
    /// </summary>
    private void fRelease(Ray? pOAim)
    {
        IUWMissileHost lIShooter = mISeat.Shooter;
        UWLevelLoader lOLoader = lIShooter.LevelLoader;
        int liProjectile = mOState.ProjectileId;

        miClickFrame = Time.frameCount;

        if (lOLoader == null || lIShooter.GameData == null)
        {
            mOState.ForgetProjectile();

            return;
        }

        mISeat.AimMissile(pOAim, mOState.ProjectileSpeedByte, out int liHeading, out int liPitch);

        int liSound = UWGameSession.Current != null ? UWGameSession.Current.Game.Combat.SpellMissileLaunchSound(liProjectile)
            : UWSoundEffectId.Miss;

        UWProjectileFlight lOFlight = UWMissiles.Ensure(lOLoader).LaunchFromPlayer(null, liProjectile, liHeading, liPitch,
            mOState.ProjectileSpeedByte, mOState.ProjectileBaseDamage,
            UWRunicMagic.GetProjectileDamageType(liProjectile, fObjectProperties), UWRunicMagic.GetProjectileImpactId(liProjectile),
            lIShooter, 0x3F, liSound);

        mOState.ForgetProjectile();

        if (lOFlight == null)
        {
            lIShooter.AddGeneralMessage(mISeat.NoRoomString);

            return;
        }

        int liManaCost = mOState.TakeManaCost();
        UWPlayerVitals lOVitals = lIShooter.MeleeVitals;

        if (liManaCost > 0 && lOVitals != null)
            lOVitals.SpendMana(liManaCost);
    }
}
