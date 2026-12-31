using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A SPELL WAITING FOR ITS TARGET, ONCE FOR BOTH GAMES: the waiting state (the core's
    /// UWPendingSpellState), the click that gives a projectile its direction or a target spell its object, the release with
    /// the mana paid only when the missile found room, the target take with the reach, the cast on a thing clicked in the
    /// inventory (one rule, UWPendingSpellState.InventoryPolicy), the modern scheme's prompt or flight after a cast,
    /// the target pointer, and Escape. One per session, its cast port's (UWCastPort), which answers what is each game's own. The
    /// spell itself begins in the core (UWPlayerCaster). The first game ticks
    /// UpdateTargeting in the frame's input order (UWWorldInputGameUw1: after the use mode, before the compass), the second game's world view at the
    /// attack's stage (UWWaitingClickUw2).
    /// </summary>
    public sealed class UWPendingSpell
    {
        private UWInput Input => _scene.Input;

        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        private readonly UWCastPort _port;

        /// <summary>The frame a spell began to wait: the click that cast it does not release it too.</summary>
        private int _beganFrame = -1;

        /// <summary>The frame a click released or spent the waiting spell: no blow and no look start from it.</summary>
        private int _clickFrame = -1;

        public UWPendingSpell(UWGameSession session, UWSceneObjects scene, UWCastPort port)
        {
            _session = session;
            _scene = scene;
            _port = port;
        }

        /// <summary>A game's waiting spell, its session's cast port's.</summary>
        public static UWPendingSpell Of(UWGameSession session) => ((UWCastPort)session.Ports.Cast).PendingSpell;

        /// <summary>The waiting state: the session player's (UWSessionPlayer.PendingSpell).</summary>
        public UWPendingSpellState State => _session.PlayerState.PendingSpell;

        /// <summary>Is a spell currently waiting for its target? This applies to both kinds: a projectile waits for the
        /// DIRECTION, a target spell for a clicked OBJECT.</summary>
        public bool IsTargeting => State.IsTargeting;

        /// <summary>A missile waits for its aim (do_spell's GameInputMode 3 with the aiming pointer).</summary>
        public bool IsProjectileWaiting => State.ProjectileId >= 0;

        /// <summary>Is a spell waiting for an object instead of a direction? The cursor is a different one then.</summary>
        public bool IsTargetSpellPending => State.IsTargetSpellPending;

        /// <summary>The click belongs to the waiting spell: while one waits, and in the frame a click released or spent it.</summary>
        public bool TookClick => IsTargeting || _clickFrame == Time.frameCount;

        /// <summary>The original's pointer while a spell waits: the target pointer for an object, the aiming pointer for a
        /// direction. A drawn launcher shows the aiming one too, which is the callers' business.</summary>
        public int Cursor => State.IsTargetSpellPending ? UWHudRunes.TargetSpellCursor : UWHudRunes.SpellTargetCursor;

        /// <summary>
        /// The player's spell began to wait (UWPlayerCaster's begins): the click that cast it gives it no aim, and
        /// THE MODERN SCHEME'S AIM follows (the right button frees the pointer, the left gives the target): a projectile with the
        /// aim locked flies at once along the crosshair - one aims with the view already; free, or a target spell (Open,
        /// Remove Trap, Name Enchantment, on the world or a bag slot), says "choose a target" and waits for the click, the
        /// original's target pointer showing. Where the scheme's cast waits for the click that aims it (the classic one,
        /// UWUiSchemePolicy), nothing more happens here - the original has its pointer for it. Escape lets either go.
        /// </summary>
        public void Begin()
        {
            _beganFrame = Time.frameCount;

            if (!_scene.UiScheme.Policy.ProjectileFliesWhenPointerLocked || !IsTargeting)
                return;

            if (IsTargetSpellPending || !_port.AimIsLocked)
                _session.Presentation.AddMessage(UWText.T("prompt.choose_target"));
            else
                Fire();
        }

        /// <summary>Sends a waiting projectile spell off at once along the view - for wands, whose click already gave the
        /// direction, and the modern locked aim.</summary>
        public void Fire()
        {
            if (IsProjectileWaiting)
                Release(null);
        }

        /// <summary>Escape: a waiting spell is let go - a projectile's mana unpaid, a target spell's held mana unpaid (the
        /// first game's target spell paid at its cast).</summary>
        public void Cancel()
        {
            State.Cancel();
        }

        /// <summary>The waiting target spell alone is let go, its held mana unpaid.</summary>
        public void CancelTarget()
        {
            State.CancelTarget();
        }

        /// <summary>
        /// The click that aims or spends the waiting spell, once a frame at the game's place for it. True as long as a spell
        /// waits (the click is the spell's, also when it is not given yet); the game's screens may hold it, and the frame the
        /// spell began to wait gives it no click.
        /// </summary>
        public bool UpdateTargeting()
        {
            if (!IsTargeting)
                return false;

            if (_port.IsBusy || _beganFrame == Time.frameCount || !_port.TryReadClick(out Ray ray))
                return true;

            if (State.IsTargetSpellPending)
                ApplyTargetAlong(ray);
            else
                Release(ray);

            return true;
        }

        /// <summary>
        /// THE TARGET MODE (mous_in_3d's GameInputMode 2, INTERACT.C in both games): the thing under the click (pick_3d; ours
        /// UWWorldPicker's spell target, the pickable thing first - behind a blood pool if need be -, else whatever the look
        /// hits) - nothing there and the spell keeps waiting; out of the reach (InPickRange, UWPlayerReach) "You cannot reach
        /// that." and it keeps waiting; else the spell is spent on it and the game's handler prints its own outcome.
        /// </summary>
        private void ApplyTargetAlong(Ray ray)
        {
            // The classic scheme's ray goes through the pointer, and pick_3d searches round it.
            UWWorldPicker.Measurement measured = _scene.UiScheme.Policy.AimSource == UWAimSource.PointerInView
                ? _scene.Sight.MeasureAt(Input.Pointer.Position) : UWWorldPicker.Measure(ray);
            UWEntityInfo target = measured.SpellTarget;

            if (target == null || !_port.Accepts(target))
                return;

            // InPickRange and BlockingTerrain for a target spell's target: the use reach, which Telekinesis lifts, the same
            // in both games (UWPlayerReach).
            if (UWReachMeasure.ForUse(_session, target, false) != UWPlayerReach.Result.Reached)
            {
                _session.Presentation.AddGeneralMessage(_session.Game.Facts.Objects.CannotReachToTakeString);

                return;
            }

            _clickFrame = Time.frameCount;

            // A door's frame has its words and no record (UWObjectSpawner.SpawnDoorFrames): Name Enchantment looks at it, and no
            // other spell finds a thing there.
            if (target.ObjectData == null && State.TargetMajor == UWMiscSpellRules.MajorClass
                && State.TargetMinor == UWMiscSpellRules.NameEnchantmentSpell)
                UWLookService.Of(_session).SayPlainLook(target);

            _session.Casting.CastOnTarget(target.ObjectData, false);
        }

        /// <summary>
        /// A click into the inventory while a target spell waits - the one rule (UWPendingSpellState.DecideInventoryClick)
        /// with the policy of the inventory that was clicked: the classic page loses the spell on no thing (both games'
        /// originals), the modern bags keep it waiting. On a thing the game's handler takes it as carried (Name Enchantment
        /// identifies what you carry; a miss there says nothing, and the click still does what it
        /// otherwise does - the caller's).
        /// </summary>
        public UWPendingSpellState.InventoryClickOutcome ResolveInInventory(UWObject item, UWPendingSpellState.InventoryPolicy policy)
        {
            UWPendingSpellState.InventoryClickOutcome outcome = UWPendingSpellState.DecideInventoryClick(policy,
                State.IsTargetSpellPending, item != null);

            if (outcome == UWPendingSpellState.InventoryClickOutcome.Lost)
                State.CancelTarget();
            else if (outcome == UWPendingSpellState.InventoryClickOutcome.CastOnItem)
            {
                _clickFrame = Time.frameCount;
                _session.Casting.CastOnTarget(item, true);
            }

            return outcome;
        }

        /// <summary>
        /// release_missile for the player (both games' MISSILE.C spell_fire): the missile leaves along the port's aim - the
        /// classic pointer in the view window (player_settr), the modern click's ray or the view - from the start radii + 4
        /// eighths ahead of the feet, five sixths of the height up; no room there means no spell, its string, and nothing paid
        /// (in a narrow corridor one has to aim nearer the middle in the original). Only a missile that
        /// flies pays the mana the cast held (Class5ProjectileSpells keeps it in SpellManaCost). Either way the spell no longer
        /// waits. The launch sound is the game's (IUWCombatVariant.SpellMissileLaunchSound).
        /// </summary>
        private void Release(Ray? aim)
        {
            _clickFrame = Time.frameCount;

            UWDataImport.DataImport data = _session.World.Data;

            if (data == null)
            {
                State.ForgetProjectile();

                return;
            }

            _port.AimMissile(aim, State.ProjectileSpeedByte, out int heading, out int pitch);

            // The release is the core's (UWPendingSpellState.Release): the launch from the player's feet, the mana.
            UWFlight flight = State.Release(_session.World.Motion?.Missiles, heading, pitch, data.GameData.ObjectProperties,
                _session.Game.Combat, _session.PlayerState.Vitals);

            if (flight == null)
                _session.Presentation.AddGeneralMessage(_session.Game.Facts.Magic.NoRoomToReleaseString);
        }
    }
}
